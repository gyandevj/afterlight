using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Afterlight.Core;
using Afterlight.Rendering.Platform;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Foundations;

/// <summary>
/// Pre-allocated D3D11 HLSL post-processing chain (Bible B3, §4.4):
/// Scene intermediate -> BrightPass -> Downsampled Bloom H/V -> AcesLite tone-mapped bloom + Halation
/// + SplitTone + Vignette + 24Hz Grain + Chromatic Aberration + IGN Dither.
/// Zero per-frame heap allocations.
/// </summary>
public sealed class PostChainRenderer : IDisposable
{
    private const uint D3DCOMPILE_OPTIMIZATION_LEVEL3 = 1u << 15;

    [StructLayout(LayoutKind.Sequential, Pack = 16)]
    private struct PostCBuffer
    {
        public Vector4 ResAndScale;      // x=w, y=h, z=bloomThr, w=bloomInt
        public Vector4 GradeParams;      // x=halationAmt, y=grainAmt, z=vignetteAmt, w=caPx
        public Vector4 ToneParams;       // x=contrast, y=saturation, z=blackLift, w=enableTonemap (1 or 0)
        public Vector4 TimeAndSplit;     // x=grainPhase, y=shadowAmt, z=highlightAmt, w=blurStepPx
        public Vector4 HalationColor;
        public Vector4 ShadowColor;
        public Vector4 HighlightColor;
    }

    private const int MaxPooledTargets = 4;

    private sealed class TargetSlot : IDisposable
    {
        public int W;
        public int H;
        public int Bw;
        public int Bh;
        public float Dpi;
        public long LastUsedStamp;

        public ID3D11Texture2D? SceneTex;
        public ID3D11ShaderResourceView? SceneSrv;
        public ID2D1Bitmap1? SceneD2DBitmap;

        public ID3D11Texture2D? BloomTexA;
        public ID3D11RenderTargetView? BloomRtvA;
        public ID3D11ShaderResourceView? BloomSrvA;

        public ID3D11Texture2D? BloomTexB;
        public ID3D11RenderTargetView? BloomRtvB;
        public ID3D11ShaderResourceView? BloomSrvB;

        public ID3D11Texture2D? OutTex;
        public ID3D11RenderTargetView? OutRtv;
        public ID2D1Bitmap1? OutD2DBitmap;

        public void Dispose()
        {
            OutD2DBitmap?.Dispose(); OutRtv?.Dispose(); OutTex?.Dispose();
            BloomSrvA?.Dispose(); BloomRtvA?.Dispose(); BloomTexA?.Dispose();
            BloomSrvB?.Dispose(); BloomRtvB?.Dispose(); BloomTexB?.Dispose();
            SceneD2DBitmap?.Dispose(); SceneSrv?.Dispose(); SceneTex?.Dispose();
        }
    }

    private ID3D11VertexShader? _vs;
    private ID3D11PixelShader? _psBright;
    private ID3D11PixelShader? _psBlur;
    private ID3D11PixelShader? _psComposite;
    private ID3D11SamplerState? _linearSampler;
    private ID3D11Buffer? _cb;

    private readonly List<TargetSlot> _targetPool = new(MaxPooledTargets);
    private TargetSlot? _activeSlot;
    private long _stampCounter;

    private bool _initAttempted;
    private bool _available;
    private bool _disposed;

    public bool EnableTonemap { get; set; } = true;
    public int TargetAllocationsForDiagnostics { get; private set; }

    public bool TryBeginSceneTarget(
        GpuRenderDevice gpu,
        int widthPx,
        int heightPx,
        float dpiScale,
        float bloomScale,
        out ID2D1Bitmap1? sceneTarget)
    {
        sceneTarget = null;
        if (_disposed || widthPx < 8 || heightPx < 8) return false;

        if (!_initAttempted)
        {
            _initAttempted = true;
            _available = TryInit(gpu);
        }
        if (!_available) return false;

        _activeSlot = EnsureTargets(gpu, widthPx, heightPx, dpiScale, bloomScale);
        sceneTarget = _activeSlot?.SceneD2DBitmap;
        return sceneTarget is not null;
    }

    public ID2D1Bitmap1? ExecutePostChain(
        GpuRenderDevice gpu,
        in LookProfile look,
        double timeSeconds,
        QualityTier quality)
    {
        TargetSlot? slot = _activeSlot;
        if (!_available || slot is null || slot.SceneSrv is null || slot.BloomRtvA is null || slot.BloomRtvB is null || slot.OutRtv is null || slot.OutD2DBitmap is null)
        {
            return null;
        }

        ID3D11DeviceContext d3d = gpu.D3DContext;
        bool allowHalationCa = quality >= QualityTier.Balanced;
        float effBloom = MathF.Max(0f, look.BloomIntensity);
        float effHalation = allowHalationCa ? MathF.Max(0f, look.HalationAmount) : 0f;
        bool runBloomPasses = effBloom > 0.001f || effHalation > 0.001f;

        float grainPhase = MathF.Floor((float)(timeSeconds * MathF.Max(1f, look.GrainHz)));
        var cb = new PostCBuffer
        {
            ResAndScale = new Vector4(slot.W, slot.H, look.BloomThreshold, runBloomPasses ? effBloom : 0f),
            GradeParams = new Vector4(runBloomPasses ? effHalation : 0f, look.GrainAmount, look.VignetteAmount, allowHalationCa ? look.ChromaticAberrationPx : 0f),
            ToneParams = new Vector4(look.Contrast, look.Saturation, look.BlackLift, EnableTonemap ? 1f : 0f),
            TimeAndSplit = new Vector4(grainPhase, look.ShadowAmount, look.HighlightAmount, 1.0f),
            HalationColor = new Vector4(look.HalationColor.R, look.HalationColor.G, look.HalationColor.B, 1f),
            ShadowColor = new Vector4(look.ShadowColor.R, look.ShadowColor.G, look.ShadowColor.B, 1f),
            HighlightColor = new Vector4(look.HighlightColor.R, look.HighlightColor.G, look.HighlightColor.B, 1f)
        };

        d3d.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        d3d.IASetInputLayout(null);
        d3d.VSSetShader(_vs);
        d3d.PSSetSampler(0, _linearSampler!);
        d3d.PSSetConstantBuffer(0, _cb!);

        if (runBloomPasses)
        {
            // 1. Bright-pass -> bloomA
            d3d.UpdateSubresource(in cb, _cb!);
            d3d.OMSetRenderTargets(slot.BloomRtvA);
            d3d.RSSetViewport(new Viewport(0, 0, slot.Bw, slot.Bh, 0f, 1f));
            d3d.PSSetShader(_psBright);
            d3d.PSSetShaderResource(0, slot.SceneSrv);
            d3d.Draw(3, 0);

            // 2. Horizontal blur -> bloomB
            cb.TimeAndSplit.W = 1.0f;
            d3d.UpdateSubresource(in cb, _cb!);
            d3d.OMSetRenderTargets(slot.BloomRtvB);
            d3d.PSSetShader(_psBlur);
            d3d.PSSetShaderResource(0, slot.BloomSrvA!);
            d3d.Draw(3, 0);

            // 3. Vertical blur -> bloomA
            cb.TimeAndSplit.W = -1.0f;
            d3d.UpdateSubresource(in cb, _cb!);
            d3d.OMSetRenderTargets(slot.BloomRtvA);
            d3d.PSSetShaderResource(0, slot.BloomSrvB!);
            d3d.Draw(3, 0);
        }
        else
        {
            d3d.UpdateSubresource(in cb, _cb!);
        }

        // 4. Composite & Grade -> outTex (bloomSrvA multiplied by 0 when bloom disabled)
        d3d.OMSetRenderTargets(slot.OutRtv);
        d3d.RSSetViewport(new Viewport(0, 0, slot.W, slot.H, 0f, 1f));
        d3d.PSSetShader(_psComposite);
        d3d.PSSetShaderResource(0, slot.SceneSrv);
        d3d.PSSetShaderResource(1, slot.BloomSrvA!);
        d3d.Draw(3, 0);

        d3d.PSSetShaderResource(0, null!);
        d3d.PSSetShaderResource(1, null!);
        d3d.OMSetRenderTargets((ID3D11RenderTargetView)null!);
        return slot.OutD2DBitmap;
    }

    private TargetSlot EnsureTargets(GpuRenderDevice gpu, int w, int h, float dpiScale, float bloomScale)
    {
        int bw = Math.Max(4, (int)MathF.Round(w * Math.Clamp(bloomScale, 0.25f, 0.5f)));
        int bh = Math.Max(4, (int)MathF.Round(h * Math.Clamp(bloomScale, 0.25f, 0.5f)));
        float safeDpi = dpiScale > 0.1f ? dpiScale : 1f;
        long stamp = ++_stampCounter;

        for (int i = 0; i < _targetPool.Count; i++)
        {
            TargetSlot existing = _targetPool[i];
            if (existing.W == w && existing.H == h && existing.Bw == bw && existing.Bh == bh && MathF.Abs(existing.Dpi - safeDpi) < 0.01f)
            {
                existing.LastUsedStamp = stamp;
                return existing;
            }
        }

        if (_targetPool.Count >= MaxPooledTargets)
        {
            int oldestIdx = 0;
            for (int i = 1; i < _targetPool.Count; i++)
            {
                if (_targetPool[i].LastUsedStamp < _targetPool[oldestIdx].LastUsedStamp)
                {
                    oldestIdx = i;
                }
            }
            _targetPool[oldestIdx].Dispose();
            _targetPool.RemoveAt(oldestIdx);
        }

        var fullDesc = new Texture2DDescription
        {
            Width = (uint)w,
            Height = (uint)h,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource
        };

        var bloomDesc = fullDesc;
        bloomDesc.Width = (uint)bw;
        bloomDesc.Height = (uint)bh;
        bloomDesc.Format = Format.R16G16B16A16_Float;

        var slot = new TargetSlot { W = w, H = h, Bw = bw, Bh = bh, Dpi = safeDpi, LastUsedStamp = stamp };
        slot.SceneTex = gpu.D3DDevice.CreateTexture2D(fullDesc);
        slot.SceneSrv = gpu.D3DDevice.CreateShaderResourceView(slot.SceneTex);
        using (IDXGISurface surf = slot.SceneTex.QueryInterface<IDXGISurface>())
        {
            slot.SceneD2DBitmap = gpu.D2DContext.CreateBitmapFromDxgiSurface(surf, new BitmapProperties1(
                new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                96f * safeDpi, 96f * safeDpi, BitmapOptions.Target));
        }

        slot.BloomTexA = gpu.D3DDevice.CreateTexture2D(bloomDesc);
        slot.BloomRtvA = gpu.D3DDevice.CreateRenderTargetView(slot.BloomTexA);
        slot.BloomSrvA = gpu.D3DDevice.CreateShaderResourceView(slot.BloomTexA);

        slot.BloomTexB = gpu.D3DDevice.CreateTexture2D(bloomDesc);
        slot.BloomRtvB = gpu.D3DDevice.CreateRenderTargetView(slot.BloomTexB);
        slot.BloomSrvB = gpu.D3DDevice.CreateShaderResourceView(slot.BloomTexB);

        slot.OutTex = gpu.D3DDevice.CreateTexture2D(fullDesc);
        slot.OutRtv = gpu.D3DDevice.CreateRenderTargetView(slot.OutTex);
        using (IDXGISurface outSurf = slot.OutTex.QueryInterface<IDXGISurface>())
        {
            slot.OutD2DBitmap = gpu.D2DContext.CreateBitmapFromDxgiSurface(outSurf, new BitmapProperties1(
                new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                96f * safeDpi, 96f * safeDpi, BitmapOptions.None));
        }

        TargetAllocationsForDiagnostics++;
        _targetPool.Add(slot);
        return slot;
    }

    private bool TryInit(GpuRenderDevice gpu)
    {
        try
        {
            _vs = gpu.D3DDevice.CreateVertexShader(CompileHlsl(ShaderHlsl, "MainVS", "vs_5_0"));
            _psBright = gpu.D3DDevice.CreatePixelShader(CompileHlsl(ShaderHlsl, "BrightPassPS", "ps_5_0"));
            _psBlur = gpu.D3DDevice.CreatePixelShader(CompileHlsl(ShaderHlsl, "BlurPS", "ps_5_0"));
            _psComposite = gpu.D3DDevice.CreatePixelShader(CompileHlsl(ShaderHlsl, "CompositePS", "ps_5_0"));

            _linearSampler = gpu.D3DDevice.CreateSamplerState(new SamplerDescription
            {
                Filter = Vortice.Direct3D11.Filter.MinMagMipLinear,
                AddressU = TextureAddressMode.Clamp,
                AddressV = TextureAddressMode.Clamp,
                AddressW = TextureAddressMode.Clamp
            });

            _cb = gpu.D3DDevice.CreateBuffer(new BufferDescription
            {
                ByteWidth = (uint)Marshal.SizeOf<PostCBuffer>(),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ConstantBuffer
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] CompileHlsl(string src, string entry, string target)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(src);
        int hr = D3DCompile(bytes, (nuint)bytes.Length, "PostChain.hlsl", IntPtr.Zero, IntPtr.Zero, entry, target, D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, out IntPtr code, out IntPtr err);
        try
        {
            if (hr < 0 || code == IntPtr.Zero) throw new InvalidOperationException($"PostChain HLSL {entry} failed");
            IntPtr ptr = GetBufPtr(code);
            int sz = (int)GetBufSize(code);
            byte[] res = new byte[sz];
            Marshal.Copy(ptr, res, 0, sz);
            return res;
        }
        finally
        {
            if (code != IntPtr.Zero) Marshal.Release(code);
            if (err != IntPtr.Zero) Marshal.Release(err);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr GetBufPtrDel(IntPtr p);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate nuint GetBufSizeDel(IntPtr p);
    private static IntPtr GetBufPtr(IntPtr b) => Marshal.GetDelegateForFunctionPointer<GetBufPtrDel>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(b), 3 * IntPtr.Size))(b);
    private static nuint GetBufSize(IntPtr b) => Marshal.GetDelegateForFunctionPointer<GetBufSizeDel>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(b), 4 * IntPtr.Size))(b);

    [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall, PreserveSig = true)]
    private static extern int D3DCompile(byte[] pSrc, nuint len, [MarshalAs(UnmanagedType.LPStr)] string name, IntPtr d, IntPtr inc, [MarshalAs(UnmanagedType.LPStr)] string entry, [MarshalAs(UnmanagedType.LPStr)] string target, uint f1, uint f2, out IntPtr code, out IntPtr err);

    private void ReleaseTargets()
    {
        for (int i = 0; i < _targetPool.Count; i++)
        {
            _targetPool[i].Dispose();
        }
        _targetPool.Clear();
        _activeSlot = null;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ReleaseTargets();
        _cb?.Dispose(); _linearSampler?.Dispose();
        _psComposite?.Dispose(); _psBlur?.Dispose(); _psBright?.Dispose(); _vs?.Dispose();
    }

    private const string ShaderHlsl = """
        cbuffer PostCB : register(b0) {
            float4 uRes;       // x=w, y=h, z=bloomThr, w=bloomInt
            float4 uGrade;     // x=halationAmt, y=grainAmt, z=vignetteAmt, w=caPx
            float4 uTone;      // x=contrast, y=saturation, z=blackLift, w=enableTonemap
            float4 uTimeSplit; // x=grainPhase, y=shadowAmt, z=highlightAmt, w=blurDir (+1 H, -1 V)
            float4 uHalCol;
            float4 uShadCol;
            float4 uHighCol;
        };

        Texture2D tex0 : register(t0);
        Texture2D tex1 : register(t1);
        SamplerState samp0 : register(s0);

        struct VSOut { float4 pos : SV_Position; float2 uv : TEXCOORD0; };

        VSOut MainVS(uint vid : SV_VertexID) {
            VSOut o;
            o.uv = float2((vid << 1) & 2, vid & 2);
            o.pos = float4(o.uv.x * 2.0 - 1.0, 1.0 - o.uv.y * 2.0, 0.0, 1.0);
            return o;
        }

        float3 acesLite(float3 x) {
            return (x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14);
        }

        float4 BrightPassPS(VSOut i) : SV_Target {
            float4 c = tex0.Sample(samp0, i.uv);
            float3 lin = pow(max(c.rgb, 0.0), 2.2);
            float luma = dot(lin, float3(0.2126, 0.7152, 0.0722));
            float soft = smoothstep(uRes.z * 0.75, uRes.z + 0.25, luma);
            return float4(lin * soft, c.a);
        }

        float4 BlurPS(VSOut i) : SV_Target {
            float2 dir = (uTimeSplit.w > 0.0) ? float2(1.0 / uRes.x, 0.0) : float2(0.0, 1.0 / uRes.y);
            dir *= 2.5;
            float w[5] = { 0.227027, 0.1945946, 0.1216216, 0.054054, 0.016216 };
            float4 sum = tex0.Sample(samp0, i.uv) * w[0];
            for (int k = 1; k < 5; k++) {
                sum += tex0.Sample(samp0, i.uv + dir * k) * w[k];
                sum += tex0.Sample(samp0, i.uv - dir * k) * w[k];
            }
            return sum;
        }

        float4 CompositePS(VSOut i) : SV_Target {
            if (i.pos.x < 2.0 || i.pos.y < 2.0 || i.pos.x >= uRes.x - 2.0 || i.pos.y >= uRes.y - 2.0) {
                return float4(0.0, 0.0, 0.0, 0.0);
            }
            float2 centered = i.uv - 0.5;
            float ca = uGrade.w / max(uRes.x, 1.0);
            float4 baseC = tex0.Sample(samp0, i.uv);
            float rCh = tex0.Sample(samp0, i.uv + centered * ca).r;
            float bCh = tex0.Sample(samp0, i.uv - centered * ca).b;
            float3 sceneSrgb = float3(rCh, baseC.g, bCh);
            float3 sceneLin = pow(max(sceneSrgb, 0.0), 2.2);

            float3 bloomLin = tex1.Sample(samp0, i.uv).rgb * uRes.w;
            float3 halLin = bloomLin * pow(max(uHalCol.rgb, 0.0), 2.2) * uGrade.x * 2.2;
            float3 glowTotal = bloomLin + halLin;
            if (uTone.w > 0.5) {
                glowTotal = acesLite(glowTotal);
            }

            float3 col = sceneLin + glowTotal;

            // Split-tone
            float luma = saturate(dot(col, float3(0.2126, 0.7152, 0.0722)));
            float3 shad = pow(max(uShadCol.rgb, 0.0), 2.2);
            float3 high = pow(max(uHighCol.rgb, 0.0), 2.2);
            col = lerp(col, col * (shad + 0.5), (1.0 - luma) * (1.0 - luma) * uTimeSplit.y);
            col = lerp(col, col * (high + 0.5), luma * luma * uTimeSplit.z);

            // Vignette
            float dist2 = dot(centered * float2(1.0, 0.85), centered * float2(1.0, 0.85));
            col *= 1.0 - saturate(dist2 * 2.2 * uGrade.z);

            // 24Hz film grain (gated by visible luminance so pure #000000 frames stay pure #000000)
            float grainMask = smoothstep(0.002, 0.03, luma + dot(glowTotal, 0.333));
            float gNoise = frac(52.9829189 * frac(dot(i.pos.xy + uTimeSplit.x * 13.7, float2(0.06711056, 0.00583715))));
            col += (gNoise - 0.5) * uGrade.y * 0.35 * grainMask;

            float3 srgb = pow(saturate(col), 1.0 / 2.2);
            // Blue-noise/IGN dither +/- 0.5/255
            float dither = frac(52.9829189 * frac(dot(i.pos.xy + 3.1, float2(0.06711056, 0.00583715))));
            srgb = saturate(srgb + (dither - 0.5) / 255.0);
            return float4(srgb, baseC.a);
        }
        """;
}
