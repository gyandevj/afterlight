using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.WIC;

namespace Afterlight.Rendering.Platform;

/// <summary>
/// Manages a single shared Direct3D11 + DXGI + Direct2D1 + DirectWrite + WIC device stack
/// with automatic WARP software-adapter fallback and device-loss recreation.
/// </summary>
public sealed class GpuRenderDevice : IDisposable
{
    private ID3D11Device? _d3dDevice;
    private ID3D11DeviceContext? _d3dContext;
    private IDXGIDevice? _dxgiDevice;
    private ID2D1Factory1? _d2dFactory;
    private ID2D1Device? _d2dDevice;
    private ID2D1DeviceContext? _d2dContext;
    private IDWriteFactory? _writeFactory;
    private IWICImagingFactory? _wicFactory;
    private string _adapterDescription = "Uninitialized";
    private bool _isHardwareAdapter;
    private bool _disposed;

    public GpuRenderDevice(bool forceWarp = false)
    {
        _d2dFactory = D2D1.D2D1CreateFactory<ID2D1Factory1>(Vortice.Direct2D1.FactoryType.MultiThreaded);
        _writeFactory = DWrite.DWriteCreateFactory<IDWriteFactory>(Vortice.DirectWrite.FactoryType.Shared);
        _wicFactory = new IWICImagingFactory();
        InitializeDeviceResources(forceWarp);
    }

    public ID3D11Device D3DDevice => _d3dDevice!;
    public ID3D11DeviceContext D3DContext => _d3dContext!;
    public IDXGIDevice DxgiDevice => _dxgiDevice!;
    public ID2D1Factory1 D2DFactory => _d2dFactory!;
    public ID2D1Device D2DDevice => _d2dDevice!;
    public ID2D1DeviceContext D2DContext => _d2dContext!;
    public IDWriteFactory WriteFactory => _writeFactory!;
    public IWICImagingFactory WicFactory => _wicFactory!;
    public string AdapterDescription => _adapterDescription;
    public bool IsHardwareAdapter => _isHardwareAdapter;

    /// <summary>
    /// Re-entrant synchronization root serializing concurrent access to the shared Direct2D1/D3D11
    /// immediate contexts and shared <see cref="ISceneRenderer"/> instances across the WPF Studio UI
    /// thread and the live <c>MultiMonitorStageHost</c> background render thread.
    /// </summary>
    public object RenderSyncRoot { get; } = new();

    public bool RecoverIfDeviceLost()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        lock (RenderSyncRoot)
        {
            if (_d3dDevice is null)
            {
                InitializeDeviceResources(forceWarp: false);
                return true;
            }

            SharpGen.Runtime.Result reason = _d3dDevice.DeviceRemovedReason;
            if (reason.Success)
            {
                return false;
            }

            ReleaseDeviceResources();
            InitializeDeviceResources(forceWarp: false);
            return true;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        ReleaseDeviceResources();
        _wicFactory?.Dispose();
        _writeFactory?.Dispose();
        _d2dFactory?.Dispose();
        _wicFactory = null;
        _writeFactory = null;
        _d2dFactory = null;
    }

    private void InitializeDeviceResources(bool forceWarp)
    {
        Vortice.Direct3D.FeatureLevel[] featureLevels =
        [
            Vortice.Direct3D.FeatureLevel.Level_11_1,
            Vortice.Direct3D.FeatureLevel.Level_11_0,
            Vortice.Direct3D.FeatureLevel.Level_10_1,
            Vortice.Direct3D.FeatureLevel.Level_10_0
        ];

        DeviceCreationFlags flags = DeviceCreationFlags.BgraSupport;

        if (!forceWarp &&
            D3D11.D3D11CreateDevice(
                adapter: null,
                DriverType.Hardware,
                 flags,
                featureLevels,
                out _d3dDevice,
                out _,
                out _d3dContext).Success)
        {
            _isHardwareAdapter = true;
        }
        else
        {
            D3D11.D3D11CreateDevice(
                adapter: null,
                DriverType.Warp,
                flags,
                featureLevels,
                out _d3dDevice,
                out _,
                out _d3dContext).CheckError();
            _isHardwareAdapter = false;
        }

        using (ID3D11Multithread? multithread = _d3dDevice!.QueryInterfaceOrNull<ID3D11Multithread>())
        {
            multithread?.SetMultithreadProtected(true);
        }

        _dxgiDevice = _d3dDevice!.QueryInterface<IDXGIDevice>();
        using (IDXGIAdapter adapter = _dxgiDevice.GetAdapter())
        {
            _adapterDescription = adapter.Description.Description?.TrimEnd('\0') ?? (_isHardwareAdapter ? "Hardware GPU" : "Microsoft Basic Render Driver (WARP)");
        }

        _d2dDevice = _d2dFactory!.CreateDevice(_dxgiDevice);
        _d2dContext = _d2dDevice.CreateDeviceContext(DeviceContextOptions.EnableMultithreadedOptimizations);
    }

    private void ReleaseDeviceResources()
    {
        _d2dContext?.Dispose();
        _d2dDevice?.Dispose();
        _dxgiDevice?.Dispose();
        _d3dContext?.Dispose();
        _d3dDevice?.Dispose();
        _d2dContext = null;
        _d2dDevice = null;
        _dxgiDevice = null;
        _d3dContext = null;
        _d3dDevice = null;
    }
}
