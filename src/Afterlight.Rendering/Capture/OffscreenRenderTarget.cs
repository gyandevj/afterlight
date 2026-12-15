using System.Runtime.InteropServices;
using Afterlight.Core;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.WIC;

namespace Afterlight.Rendering.Capture;

/// <summary>
/// Renders deterministic offscreen frames on the exact Direct2D1 + DirectWrite GPU path
/// and exports lossless 32-bit BGRA PNGs or CPU pixel buffers.
/// </summary>
public sealed class OffscreenRenderTarget : IDisposable
{
    private readonly GpuRenderDevice _gpu;
    private readonly int _widthPx;
    private readonly int _heightPx;
    private readonly float _dpiScale;

    private ID3D11Texture2D _renderTexture;
    private ID3D11Texture2D _stagingTexture;
    private IDXGISurface _dxgiSurface;
    private ID2D1Bitmap1 _d2dTarget;
    private bool _disposed;

    public OffscreenRenderTarget(GpuRenderDevice gpu, int widthPx, int heightPx, float dpiScale = 1f)
    {
        _gpu = gpu ?? throw new ArgumentNullException(nameof(gpu));
        _widthPx = Math.Max(16, widthPx);
        _heightPx = Math.Max(16, heightPx);
        _dpiScale = dpiScale > 0.05f ? dpiScale : 1f;

        Texture2DDescription rtDesc = new()
        {
            Width = (uint)_widthPx,
            Height = (uint)_heightPx,
            MipLevels = 1,
            ArraySize = 1,
            Format = Format.B8G8R8A8_UNorm,
            SampleDescription = new SampleDescription(1, 0),
            Usage = ResourceUsage.Default,
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
            CPUAccessFlags = CpuAccessFlags.None,
            MiscFlags = ResourceOptionFlags.None
        };

        Texture2DDescription stagingDesc = rtDesc with
        {
            Usage = ResourceUsage.Staging,
            BindFlags = BindFlags.None,
            CPUAccessFlags = CpuAccessFlags.Read
        };

        lock (_gpu.RenderSyncRoot)
        {
            _renderTexture = _gpu.D3DDevice.CreateTexture2D(rtDesc);
            _stagingTexture = _gpu.D3DDevice.CreateTexture2D(stagingDesc);
            _dxgiSurface = _renderTexture.QueryInterface<IDXGISurface>();

            float dpi = 96f * _dpiScale;
            BitmapProperties1 bmpProps = new(
                new Vortice.DCommon.PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied),
                dpi,
                dpi,
                BitmapOptions.Target | BitmapOptions.CannotDraw);

            _d2dTarget = _gpu.D2DContext.CreateBitmapFromDxgiSurface(_dxgiSurface, bmpProps);
        }
    }

    public int WidthPx => _widthPx;
    public int HeightPx => _heightPx;
    public float WidthDip => _widthPx / _dpiScale;
    public float HeightDip => _heightPx / _dpiScale;
    public float DpiScale => _dpiScale;
    public ID2D1Bitmap1 TargetBitmap => _d2dTarget;

    public unsafe void CopyBgraPixels(Span<byte> destination)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        int rowBytes = _widthPx * 4;
        int required = rowBytes * _heightPx;
        if (destination.Length < required)
        {
            throw new ArgumentException($"Destination buffer too small ({destination.Length} < {required}).", nameof(destination));
        }

        lock (_gpu.RenderSyncRoot)
        {
            _gpu.D3DContext.CopyResource(_stagingTexture, _renderTexture);
            MappedSubresource mapped = _gpu.D3DContext.Map(_stagingTexture, 0, MapMode.Read, Vortice.Direct3D11.MapFlags.None);
            try
            {
                byte* srcBase = (byte*)mapped.DataPointer;
                int srcPitch = (int)mapped.RowPitch;
                for (int y = 0; y < _heightPx; y++)
                {
                    ReadOnlySpan<byte> srcRow = new(srcBase + y * srcPitch, rowBytes);
                    srcRow.CopyTo(destination.Slice(y * rowBytes, rowBytes));
                }
            }
            finally
            {
                _gpu.D3DContext.Unmap(_stagingTexture, 0);
            }
        }
    }

    public unsafe void SavePng(string outputPath, bool preserveAlpha = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        string fullPath = Path.GetFullPath(outputPath);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        int stride = _widthPx * 4;
        byte[] pixels = new byte[stride * _heightPx];
        CopyBgraPixels(pixels);

        if (!preserveAlpha)
        {
            for (int i = 3; i < pixels.Length; i += 4)
            {
                pixels[i] = 255;
            }
        }

        Guid wicPixelFormat = preserveAlpha
            ? Vortice.WIC.PixelFormat.Format32bppPBGRA
            : Vortice.WIC.PixelFormat.Format32bppBGRA;

        using IWICStream stream = _gpu.WicFactory.CreateStream(fullPath, FileAccess.Write);
        using IWICBitmapEncoder encoder = _gpu.WicFactory.CreateEncoder(ContainerFormat.Png);
        encoder.Initialize(stream, BitmapEncoderCacheOption.NoCache);

        using IWICBitmapFrameEncode frame = encoder.CreateNewFrame(out _);
        frame.Initialize();
        frame.SetSize((uint)_widthPx, (uint)_heightPx);
        frame.SetResolution(96.0 * _dpiScale, 96.0 * _dpiScale);

        Guid targetFormat = wicPixelFormat;
        frame.SetPixelFormat(ref targetFormat);
        frame.WritePixels((uint)_heightPx, (uint)stride, pixels);

        frame.Commit();
        encoder.Commit();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        lock (_gpu.RenderSyncRoot)
        {
            _d2dTarget.Dispose();
            _dxgiSurface.Dispose();
            _stagingTexture.Dispose();
            _renderTexture.Dispose();
        }
    }
}
