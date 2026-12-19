using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Afterlight.Rendering.Platform;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace Afterlight.Rendering.Lighting;

/// <summary>
/// D3D11 HLSL SDF pixel-shader pass for the orbiting perimeter light (Bible B7).
/// Compiles via system d3dcompiler_47.dll once per device, renders into a cached DXGI texture
/// exposed as an ID2D1Bitmap1, and composites additively in StageCompositor.
/// </summary>
internal sealed class PerimeterLightShader : IDisposable
{
    private const uint D3DCOMPILE_OPTIMIZATION_LEVEL3 = 1u << 15;

    [StructLayout(LayoutKind.Sequential, Pack = 16)]
    private struct LightCBuffer
    {
        public Vector4 ResolutionAndCorner; // xy = widthPx, heightPx; z = cornerRadiusPx; w = timeSec
        public Vector4 MotionParams;        // x = speedDir (rad/lap per sec * P), y = lobes, z = sigmaFrac, w = depthPx
        public Vector4 AudioParams;         // x = bass, y = mid, z = high, w = beat
        public Vector4 DropBuildParams;     // x = buildAmount, y = dropIntensity, z = intensity, w = thickness
        public Vector4 ModeFlags;           // x = mode (0..5), y = enableRotation, z = glow, w = ditherPhase
        public Vector4 Color0;
        public Vector4 Color1;
        public Vector4 Color2;
    }

    private const int MaxPooledTargets = 4;

    private sealed class TargetSlot : IDisposable
    {
        public int W;
        public int H;
        public float Dpi;
        public long LastUsedStamp;
        public ID3D11Texture2D? Tex;
        public ID3D11RenderTargetView? Rtv;
        public ID2D1Bitmap1? D2DBitmap;

        public void Dispose()
        {
            D2DBitmap?.Dispose();
            Rtv?.Dispose();
            Tex?.Dispose();
        }
    }

    private ID3D11VertexShader? _vs;
    private ID3D11PixelShader? _ps;
    private ID3D11Buffer? _cb;
    private readonly List<TargetSlot> _targetPool = new(MaxPooledTargets);
    private long _stampCounter;
    private bool _initAttempted;
    private bool _available;
    private bool _disposed;

    public bool IsAvailable => _available;
    public int TargetAllocationsForDiagnostics { get; private set; }

    public bool TryRenderToBitmap(
        GpuRenderDevice gpu,
        int widthPx,
        int heightPx,
        float dpiScale,
        double timeSeconds,
        float cornerRadiusPx,
        int lobes,
        float secondsPerRevolution,
        int direction,
        bool enableRotation,
        int modeIndex,
        float thickness,
        float glow,
        float intensity,
        float bass,
        float mid,
        float high,
        float beat,
        float buildAmount,
        float dropIntensity,
        Vector4 color0,
        Vector4 color1,
        Vector4 color2,
        out ID2D1Bitmap1? bitmap)
    {
        bitmap = null;
        if (_disposed || widthPx < 4 || heightPx < 4)
        {
            return false;
        }

        if (!_initAttempted)
        {
            _initAttempted = true;
            _available = TryInitializeShaders(gpu);
        }

        if (!_available || _vs is null || _ps is null || _cb is null)
        {
            return false;
        }

        TargetSlot slot = EnsureRenderTarget(gpu, widthPx, heightPx, dpiScale);
        if (slot.Rtv is null || slot.D2DBitmap is null)
        {
            return false;
        }

        float dir = direction >= 0 ? 1f : -1f;
        float tRev = Math.Clamp(secondsPerRevolution, 1.5f, 120f);
        float speedScale = (1f + 0.6f * buildAmount) * (1f + 3.0f * dropIntensity);
        float revPerSec = enableRotation ? (dir * speedScale / tRev) : 0f;

        // Sigma narrows during build, swells on drop
        float baseSigma = modeIndex == 5 ? 0.14f : (modeIndex == 2 ? 0.08f : 0.105f);
        float sigmaFrac = Math.Clamp(baseSigma * (1f - 0.35f * buildAmount) * (1f + 0.35f * dropIntensity), 0.04f, 0.22f);
        float baseDepth = (140f * (heightPx / 1080f)) * Math.Clamp(glow, 0.2f, 2.2f);
        float depthPx = Math.Clamp(baseDepth * (1f + 0.8f * dropIntensity), 28f, 480f);

        var cbData = new LightCBuffer
        {
            ResolutionAndCorner = new Vector4(widthPx, heightPx, cornerRadiusPx, (float)(timeSeconds % 3600.0)),
            MotionParams = new Vector4(revPerSec, Math.Clamp(lobes, 1, 6), sigmaFrac, depthPx),
            AudioParams = new Vector4(bass, mid, high, beat),
            DropBuildParams = new Vector4(buildAmount, dropIntensity, intensity, thickness),
            ModeFlags = new Vector4(modeIndex, enableRotation ? 1f : 0f, glow, (float)((timeSeconds * 24.0) % 100.0)),
            Color0 = color0,
            Color1 = color1,
            Color2 = color2
        };

        ID3D11DeviceContext d3d = gpu.D3DContext;
        d3d.UpdateSubresource(in cbData, _cb);

        d3d.OMSetRenderTargets(slot.Rtv);
        d3d.ClearRenderTargetView(slot.Rtv, new Color4(0f, 0f, 0f, 0f));
        d3d.RSSetViewport(new Viewport(0, 0, widthPx, heightPx, 0f, 1f));
        d3d.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        d3d.IASetInputLayout(null);
        d3d.VSSetShader(_vs);
        d3d.PSSetShader(_ps);
        d3d.PSSetConstantBuffer(0, _cb);
        d3d.Draw(3, 0);
        d3d.OMSetRenderTargets((ID3D11RenderTargetView)null!);

        bitmap = slot.D2DBitmap;
        return true;
    }

    private TargetSlot EnsureRenderTarget(GpuRenderDevice gpu, int w, int h, float dpiScale)
    {
        float safeDpi = dpiScale > 0.1f ? dpiScale : 1f;
        long stamp = ++_stampCounter;
        for (int i = 0; i < _targetPool.Count; i++)
        {
            TargetSlot existing = _targetPool[i];
            if (existing.W == w && existing.H == h && MathF.Abs(existing.Dpi - safeDpi) < 0.01f)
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

        var desc = new Texture2DDescription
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

        var slot = new TargetSlot { W = w, H = h, Dpi = safeDpi, LastUsedStamp = stamp };
        slot.Tex = gpu.D3DDevice.CreateTexture2D(desc);
        slot.Rtv = gpu.D3DDevice.CreateRenderTargetView(slot.Tex);

        using IDXGISurface surface = slot.Tex.QueryInterface<IDXGISurface>();
        float dpi = 96f * safeDpi;
        var bmpProps = new BitmapProperties1(
            new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
            dpi,
            dpi,
            BitmapOptions.None);
        slot.D2DBitmap = gpu.D2DContext.CreateBitmapFromDxgiSurface(surface, bmpProps);

        TargetAllocationsForDiagnostics++;
        _targetPool.Add(slot);
        return slot;
    }

    private bool TryInitializeShaders(GpuRenderDevice gpu)
    {
        try
        {
            byte[] vsBytes = CompileHlsl(VertexShaderHlsl, "MainVS", "vs_5_0");
            byte[] psBytes = CompileHlsl(PixelShaderHlsl, "MainPS", "ps_5_0");
            _vs = gpu.D3DDevice.CreateVertexShader(vsBytes);
            _ps = gpu.D3DDevice.CreatePixelShader(psBytes);

            var cbDesc = new BufferDescription
            {
                ByteWidth = (uint)Marshal.SizeOf<LightCBuffer>(),
                Usage = ResourceUsage.Default,
                BindFlags = BindFlags.ConstantBuffer
            };
            _cb = gpu.D3DDevice.CreateBuffer(cbDesc);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] CompileHlsl(string source, string entryPoint, string target)
    {
        byte[] srcBytes = Encoding.UTF8.GetBytes(source);
        int hr = D3DCompile(
            srcBytes,
            (nuint)srcBytes.Length,
            "PerimeterLight.hlsl",
            IntPtr.Zero,
            IntPtr.Zero,
            entryPoint,
            target,
            D3DCOMPILE_OPTIMIZATION_LEVEL3,
            0,
            out IntPtr codeBlob,
            out IntPtr errorBlob);

        try
        {
            if (hr < 0 || codeBlob == IntPtr.Zero)
            {
                string err = errorBlob != IntPtr.Zero ? ReadBlobString(errorBlob) : $"hr=0x{hr:X8}";
                throw new InvalidOperationException($"HLSL compile failed ({entryPoint}): {err}");
            }

            IntPtr ptr = GetBufferPointer(codeBlob);
            nuint size = GetBufferSize(codeBlob);
            byte[] bytecode = new byte[(int)size];
            Marshal.Copy(ptr, bytecode, 0, bytecode.Length);
            return bytecode;
        }
        finally
        {
            if (codeBlob != IntPtr.Zero) Marshal.Release(codeBlob);
            if (errorBlob != IntPtr.Zero) Marshal.Release(errorBlob);
        }
    }

    private static string ReadBlobString(IntPtr blob)
    {
        IntPtr ptr = GetBufferPointer(blob);
        nuint size = GetBufferSize(blob);
        return ptr != IntPtr.Zero && size > 0 ? Marshal.PtrToStringAnsi(ptr, (int)size) ?? string.Empty : string.Empty;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate IntPtr GetBufferPointerDel(IntPtr thisPtr);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate nuint GetBufferSizeDel(IntPtr thisPtr);

    private static IntPtr GetBufferPointer(IntPtr blob)
    {
        IntPtr vtbl = Marshal.ReadIntPtr(blob);
        var fn = Marshal.GetDelegateForFunctionPointer<GetBufferPointerDel>(Marshal.ReadIntPtr(vtbl, 3 * IntPtr.Size));
        return fn(blob);
    }

    private static nuint GetBufferSize(IntPtr blob)
    {
        IntPtr vtbl = Marshal.ReadIntPtr(blob);
        var fn = Marshal.GetDelegateForFunctionPointer<GetBufferSizeDel>(Marshal.ReadIntPtr(vtbl, 4 * IntPtr.Size));
        return fn(blob);
    }

    [DllImport("d3dcompiler_47.dll", CallingConvention = CallingConvention.StdCall, PreserveSig = true)]
    private static extern int D3DCompile(
        byte[] pSrcData,
        nuint srcDataSize,
        [MarshalAs(UnmanagedType.LPStr)] string? pSourceName,
        IntPtr pDefines,
        IntPtr pInclude,
        [MarshalAs(UnmanagedType.LPStr)] string pEntrypoint,
        [MarshalAs(UnmanagedType.LPStr)] string pTarget,
        uint flags1,
        uint flags2,
        out IntPtr ppCode,
        out IntPtr ppErrorMsgs);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        for (int i = 0; i < _targetPool.Count; i++)
        {
            _targetPool[i].Dispose();
        }
        _targetPool.Clear();
        _cb?.Dispose();
        _ps?.Dispose();
        _vs?.Dispose();
    }

    private const string VertexShaderHlsl = """
        struct VSOut {
            float4 pos : SV_Position;
            float2 uv  : TEXCOORD0;
        };

        VSOut MainVS(uint vid : SV_VertexID) {
            VSOut o;
            float2 uv = float2((vid << 1) & 2, vid & 2);
            o.uv = uv;
            o.pos = float4(uv.x * 2.0 - 1.0, 1.0 - uv.y * 2.0, 0.0, 1.0);
            return o;
        }
        """;

    private const string PixelShaderHlsl = """
        cbuffer LightParams : register(b0) {
            float4 uResCorner;   // x=w, y=h, z=cornerR, w=time
            float4 uMotion;      // x=revPerSec, y=lobes, z=sigmaFrac, w=depthPx
            float4 uAudio;       // x=bass, y=mid, z=high, w=beat
            float4 uDropBuild;   // x=build, y=drop, z=intensity, w=thickness
            float4 uModeFlags;   // x=mode, y=enableRot, z=glow, w=ditherPhase
            float4 uColor0;
            float4 uColor1;
            float4 uColor2;
        };

        static const float PI = 3.14159265359;
        static const float TWO_PI = 6.28318530718;

        float hash12(float2 p) {
            float3 p3 = frac(float3(p.xyx) * 0.1031);
            p3 += dot(p3, p3.yzx + 33.33);
            return frac((p3.x + p3.y) * p3.z);
        }

        float noise1D(float x) {
            float i = floor(x);
            float f = frac(x);
            float u = f * f * (3.0 - 2.0 * f);
            return lerp(hash12(float2(i, 1.0)), hash12(float2(i + 1.0, 1.0)), u);
        }

        float fbm1D(float x) {
            float v = 0.0;
            v += 0.55 * noise1D(x);
            v += 0.30 * noise1D(x * 2.13 + 7.1);
            v += 0.15 * noise1D(x * 4.37 + 19.3);
            return v;
        }

        float sdRoundBox(float2 p, float2 b, float r) {
            float2 q = abs(p) - b + r;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
        }

        // Smooth interior distance to screen perimeter (eliminates 45-degree corner miter creases)
        float smoothInwardDist(float2 p, float2 halfSize, float cornerR) {
            float dx = max(0.0, halfSize.x - abs(p.x));
            float dy = max(0.0, halfSize.y - abs(p.y));
            float k = max(cornerR * 2.6, 14.0);
            float h = clamp(0.5 + 0.5 * (dy - dx) / k, 0.0, 1.0);
            return max(0.0, lerp(dy, dx, h) - k * h * (1.0 - h));
        }

        float mapSmoothAngleU(float2 p, float2 halfSize) {
            float2 normP = p / max(halfSize, 1.0);
            float ang = atan2(normP.y, normP.x); // [-PI, PI], smooth everywhere (zero diagonal creases)
            return frac(ang / TWO_PI + 1.0);
        }

        float3 samplePalette(float u) {
            float t = frac(u);
            float s = t * 3.0;
            if (s < 1.0) return lerp(uColor0.rgb, uColor1.rgb, smoothstep(0.0, 1.0, s));
            if (s < 2.0) return lerp(uColor1.rgb, uColor2.rgb, smoothstep(0.0, 1.0, s - 1.0));
            return lerp(uColor2.rgb, uColor0.rgb, smoothstep(0.0, 1.0, s - 2.0));
        }

        float3 acesLite(float3 x) {
            return (x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14);
        }

        float4 MainPS(float4 pos : SV_Position, float2 uv : TEXCOORD0) : SV_Target {
            float2 res = uResCorner.xy;
            float cornerR = uResCorner.z;
            float t = uResCorner.w;
            float2 p = pos.xy - 0.5 * res;
            float2 halfSize = 0.5 * res;

            float inward = smoothInwardDist(p, halfSize, cornerR);

            float totalP = 2.0 * (res.x + res.y - 4.0 * cornerR) + TWO_PI * cornerR;
            float uArc = mapSmoothAngleU(p, halfSize);
            float s = uArc * totalP;

            int mode = (int)(uModeFlags.x + 0.5);
            float bass = uAudio.x;
            float mid = uAudio.y;
            float high = uAudio.z;
            float beat = uAudio.w;
            float build = uDropBuild.x;
            float drop = uDropBuild.y;
            float intensity = uDropBuild.z;
            float thick = max(0.35, uDropBuild.w);

            // Selective asymmetric orbiting lobes leaving ~40-50% of the perimeter pure #000000 (matching Lumn/Verci ref)
            float lobeSum = 0.0;
            int K = (mode == 2) ? 1 : (int)clamp(uMotion.y, 1.0, 6.0);
            float speedP = uMotion.x * totalP;
            float sigmaS = uMotion.z * totalP * 0.58;

            if (mode == 3 || mode == 4) {
                float breathe = (mode == 3) ? (0.58 + 0.36 * sin(t * 1.4)) : 0.85;
                float selective = smoothstep(0.15, 0.92, 0.5 + 0.5 * sin(TWO_PI * 2.0 * uArc + t * 0.35));
                lobeSum = breathe * selective;
            } else {
                // Asymmetric phase offsets so lobes cluster organically with clean dark breathing troughs
                for (int k = 0; k < K; k++) {
                    float kf = (float)k;
                    float jitter = 0.08 * sin(kf * 3.17 + 0.7);
                    float s0 = frac((kf / (float)K) + jitter) * totalP;
                    float sk = fmod(s0 + speedP * t, totalP);
                    if (sk < 0.0) sk += totalP;
                    float d = abs(s - sk);
                    float wrapD = min(d, totalP - d);

                    float localSigma = sigmaS * (0.85 + 0.30 * sin(kf * 2.17));
                    float g;
                    if (mode == 2) {
                        float signedD = s - sk;
                        if (signedD > 0.5 * totalP) signedD -= totalP;
                        if (signedD < -0.5 * totalP) signedD += totalP;
                        float tailScale = (signedD * (uMotion.x >= 0.0 ? -1.0 : 1.0) > 0.0) ? 2.4 : 0.55;
                        g = exp(-(wrapD * wrapD) / (2.0 * localSigma * tailScale * localSigma * tailScale));
                    } else {
                        g = exp(-(wrapD * wrapD) / (2.0 * localSigma * localSigma));
                    }

                    // Alternate lobe weights so 1-2 lobes dominate while opposite edges rest dark
                    float amp = (0.45 + 0.55 * (0.5 + 0.5 * cos(kf * 1.9 + t * 0.38)));
                    float harm = 1.0 + 0.20 * sin(TWO_PI * 3.0 * uArc + kf * 1.7 + t * 0.35);
                    lobeSum += amp * g * max(0.35, harm);
                }
                // Carve crisp obsidian troughs between lobes (zero constant floor)
                lobeSum = smoothstep(0.18, 1.15, lobeSum) * (1.0 + 0.35 * drop);
            }

            // Section & audio energy envelope (quiet calm intro/breakdown -> bold chorus/drop surge)
            float energyScale = clamp(0.42 + 0.58 * clamp(bass * 0.85 + mid * 0.35, 0.0, 1.0), 0.38, 1.05);
            float pulseBoost = (mode == 1) ? (0.72 + 0.65 * bass + 0.45 * beat) : (energyScale * (1.0 + 0.26 * beat));

            float shockwave = 0.0;
            if (drop > 0.02) {
                float waveU = frac(t * 1.65);
                float wd = abs(uArc - waveU);
                wd = min(wd, 1.0 - wd);
                shockwave = drop * 1.45 * exp(-(wd * wd) / (2.0 * 0.055 * 0.055));
            }

            float dropAmp = 1.0 + 1.35 * drop;
            float env = (pow(lobeSum, 1.25) + shockwave) * pulseBoost * dropAmp * intensity;

            // Subtle shimmer along arc length
            float shimmer = 1.0 + (0.05 + 0.05 * high) * (fbm1D(uArc * 28.0 + t * 0.75) * 2.0 - 1.0);
            env *= shimmer;

            // Gentle corner glow wrap (+18% at corners, smooth radial distance)
            float2 cornerDist = abs(p) - (halfSize - cornerR * 1.1);
            float cornerProx = smoothstep(cornerR * 2.8, 0.0, length(max(cornerDist, 0.0)));
            env *= (1.0 + 0.18 * cornerProx);

            // Resolution-proportional sleek rim lighting (leaves >90% of interior pure obsidian #000000)
            float resScale = min(res.x, res.y) / 1080.0;
            float glowScale = clamp(uModeFlags.z, 0.2, 2.2);
            float coreW    = max(0.80, 2.0 * thick * resScale);
            float nearW    = max(2.8, 13.5 * thick * resScale * glowScale);
            float farW     = max(8.0, 44.0 * thick * resScale * glowScale * (1.0 + 0.65 * drop));
            float maxReach = max(22.0, 96.0 * thick * resScale * glowScale * (1.0 + 0.75 * drop));
            float reachMask = smoothstep(maxReach, 0.0, inward);

            float gCore = exp(-inward / coreW) * 1.45;
            float gNear = exp(-inward / nearW) * 0.42 * reachMask;
            float gFar  = exp(-inward / farW)  * 0.10 * reachMask * reachMask;
            float gHaze = (mode == 5 ? 0.012 : 0.003) * exp(-inward / maxReach) * reachMask * reachMask;

            float totalGlow = (gCore + gNear + gFar + gHaze) * env;

            float hueDrift = t * 0.045 + mid * 0.08;
            float3 palCol = samplePalette(uArc + hueDrift);
            float3 linCol = pow(max(palCol, 0.0), 2.2);
            float3 accum = linCol * totalGlow;
            accum += float3(1.0, 0.97, 0.94) * (gCore * env * 0.24);

            float3 mapped = acesLite(accum);
            float3 srgb = pow(saturate(mapped), 1.0 / 2.2);

            // Interleaved gradient noise dither (+/- 0.5 / 255) to eliminate 8-bit banding
            float ign = frac(52.9829189 * frac(dot(pos.xy + uModeFlags.w, float2(0.06711056, 0.00583715))));
            srgb = saturate(srgb + (ign - 0.5) / 255.0);

            float alpha = saturate(max(srgb.r, max(srgb.g, srgb.b)));
            return float4(srgb, alpha);
        }
        """;
}
