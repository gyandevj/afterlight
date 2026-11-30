using System.Runtime.InteropServices;

namespace Afterlight.Media;

public enum LoopbackAnalyzerState
{
    Stopped,
    RunningActiveOutput,
    FallbackIdle
}

public readonly record struct AudioLoopbackSample(
    float AmplitudeEnvelope,
    float TransientStrength,
    LoopbackAnalyzerState State,
    string? ActiveEndpointId,
    string? FallbackIdleReason);

/// <summary>
/// Deterministic attack/release RMS envelope + spectral-energy flux transient processor used by
/// <see cref="WasapiLoopbackAnalyzer"/> (kept stateless-free of COM so signal math is directly unit-testable).
/// </summary>
public sealed class LoopbackSignalProcessor
{
    private float _smoothedEnvelope;
    private float _previousInstantRms;
    private float _smoothedTransient;
    private float _adaptivePeak = 0.18f;

    public float ProcessInterleavedFloat32(
        ReadOnlySpan<float> samples,
        int channels,
        double deltaTimeSeconds,
        bool isSilentFlag = false,
        bool reducedMotion = false)
    {
        if (isSilentFlag || samples.IsEmpty || channels <= 0)
        {
            return ApplyInstantRms(0f, deltaTimeSeconds, reducedMotion).Envelope;
        }

        double sumSq = 0.0;
        int frameCount = samples.Length / channels;
        if (frameCount <= 0)
        {
            return ApplyInstantRms(0f, deltaTimeSeconds, reducedMotion).Envelope;
        }

        for (int i = 0; i < samples.Length; i++)
        {
            float v = samples[i];
            if (float.IsFinite(v))
            {
                sumSq += v * v;
            }
        }

        float rms = MathF.Sqrt((float)(sumSq / samples.Length));
        return ApplyInstantRms(rms, deltaTimeSeconds, reducedMotion).Envelope;
    }

    public float ProcessInterleavedPcm16(
        ReadOnlySpan<short> samples,
        int channels,
        double deltaTimeSeconds,
        bool isSilentFlag = false,
        bool reducedMotion = false)
    {
        if (isSilentFlag || samples.IsEmpty || channels <= 0)
        {
            return ApplyInstantRms(0f, deltaTimeSeconds, reducedMotion).Envelope;
        }

        double sumSq = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            float norm = samples[i] / 32768f;
            sumSq += norm * norm;
        }

        float rms = MathF.Sqrt((float)(sumSq / samples.Length));
        return ApplyInstantRms(rms, deltaTimeSeconds, reducedMotion).Envelope;
    }

    public (float Envelope, float Transient) CurrentMetrics => (_smoothedEnvelope, _smoothedTransient);

    public void Reset()
    {
        _smoothedEnvelope = 0f;
        _previousInstantRms = 0f;
        _smoothedTransient = 0f;
        _adaptivePeak = 0.18f;
    }

    private (float Envelope, float Transient) ApplyInstantRms(float rawRms, double dtSeconds, bool reducedMotion)
    {
        float dt = (float)Math.Clamp(dtSeconds, 0.001, 0.25);

        // Adaptive ceiling so quiet desktop listening and full-scale tracks both map cleanly into [0..1].
        if (rawRms > _adaptivePeak)
        {
            _adaptivePeak = Math.Clamp(rawRms, 0.08f, 1.0f);
        }
        else
        {
            _adaptivePeak = Math.Max(0.12f, _adaptivePeak * MathF.Exp(-dt * 0.25f));
        }

        float normalizedRms = Math.Clamp(rawRms / _adaptivePeak, 0f, 1f);

        // Fast attack (~25ms), smooth release (~185ms)
        float tau = normalizedRms > _smoothedEnvelope ? 0.025f : 0.185f;
        float alpha = 1f - MathF.Exp(-dt / tau);
        _smoothedEnvelope = Math.Clamp(_smoothedEnvelope + ((normalizedRms - _smoothedEnvelope) * alpha), 0f, 1f);

        // Positive energy flux transient
        float positiveDelta = Math.Max(0f, normalizedRms - _previousInstantRms);
        _previousInstantRms = normalizedRms;

        float rawImpulse = Math.Clamp(positiveDelta * 2.6f, 0f, 1f);
        if (reducedMotion)
        {
            rawImpulse *= 0.35f;
        }

        if (rawImpulse > _smoothedTransient)
        {
            _smoothedTransient = rawImpulse;
        }
        else
        {
            _smoothedTransient *= MathF.Exp(-dt / 0.11f);
        }

        if (_smoothedEnvelope < 0.001f) _smoothedEnvelope = 0f;
        if (_smoothedTransient < 0.001f) _smoothedTransient = 0f;

        return (_smoothedEnvelope, _smoothedTransient);
    }
}

/// <summary>
/// Strictly opt-in Windows CoreAudio WASAPI output loopback analyzer (<c>eRender</c> + <c>AUDCLNT_STREAMFLAGS_LOOPBACK</c>).
/// Never accesses any microphone (<c>eCapture</c>), never stores or saves audio, keeps only short-lived analysis packets,
/// rebinds automatically when the default output device changes, and falls back cleanly to <c>Idle</c> with a clear reason
/// whenever loopback capture is unavailable.
/// </summary>
public sealed class WasapiLoopbackAnalyzer : IDisposable
{
    public const string AccurateScopeDescription =
        "System output mix (Windows default audio output loopback — responds to active desktop audio; microphone is never accessed and audio is never saved).";

    private const int EDataFlow_eRender = 0; // Strictly render output ONLY; eCapture (1) is never used!
    private const int ERole_eConsole = 0;
    private const uint CLSCTX_ALL = 23u;
    private const int AUDCLNT_SHAREMODE_SHARED = 0;
    private const uint AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000u;
    private const uint AUDCLNT_BUFFERFLAGS_SILENT = 0x00000002u;
    private const ushort WAVE_FORMAT_PCM = 1;
    private const ushort WAVE_FORMAT_IEEE_FLOAT = 3;
    private const ushort WAVE_FORMAT_EXTENSIBLE = 0xFFFE;

    private static readonly Guid CLSID_MMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
    private static readonly Guid IID_IMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
    private static readonly Guid IID_IAudioClient = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
    private static readonly Guid IID_IAudioCaptureClient = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317");
    private static readonly Guid KSDATAFORMAT_SUBTYPE_PCM = new("00000001-0000-0010-8000-00AA00389B71");
    private static readonly Guid KSDATAFORMAT_SUBTYPE_IEEE_FLOAT = new("00000003-0000-0010-8000-00AA00389B71");

    private readonly object _gate = new();
    private readonly LoopbackSignalProcessor _processor = new();

    private CancellationTokenSource? _workerCts;
    private Task? _workerTask;
    private LoopbackAnalyzerState _state = LoopbackAnalyzerState.Stopped;
    private string? _activeEndpointId;
    private string? _fallbackReason;
    private bool _reducedMotion;
    private bool _disposed;

    public bool ReducedMotion
    {
        get { lock (_gate) return _reducedMotion; }
        set { lock (_gate) _reducedMotion = value; }
    }

    public LoopbackAnalyzerState State
    {
        get { lock (_gate) return _state; }
    }

    public AudioLoopbackSample Sample()
    {
        lock (_gate)
        {
            (float env, float trans) = _processor.CurrentMetrics;
            return new AudioLoopbackSample(
                AmplitudeEnvelope: env,
                TransientStrength: trans,
                State: _state,
                ActiveEndpointId: _activeEndpointId,
                FallbackIdleReason: _fallbackReason);
        }
    }

    /// <summary>
    /// Starts opt-in WASAPI output loopback analysis on a dedicated MTA background thread.
    /// </summary>
    public void Start()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_workerCts is not null)
            {
                return;
            }

            _processor.Reset();
            _fallbackReason = null;
            _workerCts = new CancellationTokenSource();
            CancellationToken ct = _workerCts.Token;

            _workerTask = Task.Factory.StartNew(
                () => RunCaptureLoop(ct),
                ct,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default);
        }
    }

    public void Stop()
    {
        CancellationTokenSource? cts;
        Task? task;

        lock (_gate)
        {
            cts = _workerCts;
            task = _workerTask;
            _workerCts = null;
            _workerTask = null;
            _state = LoopbackAnalyzerState.Stopped;
            _activeEndpointId = null;
            _fallbackReason = null;
            _processor.Reset();
        }

        if (cts is not null)
        {
            try { cts.Cancel(); } catch { }
            if (task is not null)
            {
                try { task.Wait(TimeSpan.FromMilliseconds(500)); } catch { }
            }
            cts.Dispose();
        }
    }

    /// <summary>
    /// Performs a fast synchronous probe of the default Windows audio output endpoint to verify whether
    /// WASAPI loopback is available on the current machine (or explain why Idle fallback will be used).
    /// </summary>
    public static (bool IsAvailable, string? EndpointId, int SampleRate, int Channels, string? UnavailableReason) ProbeDefaultOutputLoopback()
    {
        int coInitHr = CoInitializeEx(IntPtr.Zero, 0 /* COINIT_MULTITHREADED */);
        bool shouldUninit = coInitHr is 0 or 1;

        IntPtr enumerator = IntPtr.Zero;
        IntPtr device = IntPtr.Zero;
        IntPtr audioClient = IntPtr.Zero;
        IntPtr mixFormatPtr = IntPtr.Zero;

        try
        {
            Guid clsid = CLSID_MMDeviceEnumerator;
            Guid iidEnum = IID_IMMDeviceEnumerator;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL, ref iidEnum, out enumerator);
            if (hr < 0 || enumerator == IntPtr.Zero)
            {
                return (false, null, 0, 0, $"CoreAudio device enumerator unavailable (HRESULT 0x{hr:X8}); using Idle motion.");
            }

            hr = GetDefaultAudioEndpointCom(enumerator, EDataFlow_eRender, ERole_eConsole, out device);
            if (hr < 0 || device == IntPtr.Zero)
            {
                return (false, null, 0, 0, "No active Windows audio output device detected; using Idle motion.");
            }

            string? endpointId = GetEndpointIdCom(device);
            Guid iidClient = IID_IAudioClient;
            hr = ActivateAudioClientCom(device, ref iidClient, out audioClient);
            if (hr < 0 || audioClient == IntPtr.Zero)
            {
                return (false, endpointId, 0, 0, $"Audio output client unavailable (HRESULT 0x{hr:X8}); using Idle motion.");
            }

            hr = GetMixFormatCom(audioClient, out mixFormatPtr);
            if (hr < 0 || mixFormatPtr == IntPtr.Zero)
            {
                return (false, endpointId, 0, 0, "Unable to read audio output mix format; using Idle motion.");
            }

            unsafe
            {
                WAVEFORMATEX* fmt = (WAVEFORMATEX*)mixFormatPtr;
                int rate = (int)fmt->nSamplesPerSec;
                int ch = fmt->nChannels;

                // Verify shared-mode loopback initialization succeeds (50ms short buffer).
                hr = InitializeAudioClientCom(audioClient, AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_LOOPBACK, 500_000L, 0L, mixFormatPtr);
                if (hr < 0)
                {
                    return (false, endpointId, rate, ch, $"Output device rejected shared loopback capture (HRESULT 0x{hr:X8}); using Idle motion.");
                }

                return (true, endpointId, rate, ch, null);
            }
        }
        finally
        {
            if (mixFormatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFormatPtr);
            ReleaseCom(ref audioClient);
            ReleaseCom(ref device);
            ReleaseCom(ref enumerator);
            if (shouldUninit) CoUninitialize();
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        Stop();
        _disposed = true;
    }

    private unsafe void RunCaptureLoop(CancellationToken ct)
    {
        int coInitHr = CoInitializeEx(IntPtr.Zero, 0 /* COINIT_MULTITHREADED */);
        bool shouldUninit = coInitHr is 0 or 1;

        IntPtr enumerator = IntPtr.Zero;
        try
        {
            Guid clsid = CLSID_MMDeviceEnumerator;
            Guid iidEnum = IID_IMMDeviceEnumerator;
            int hr = CoCreateInstance(ref clsid, IntPtr.Zero, CLSCTX_ALL, ref iidEnum, out enumerator);
            if (hr < 0 || enumerator == IntPtr.Zero)
            {
                SetFallbackIdle($"CoreAudio unavailable (0x{hr:X8}); using Idle motion.");
                return;
            }

            while (!ct.IsCancellationRequested)
            {
                bool needsDelayBeforeRetry = !RunSingleEndpointSession(enumerator, ct);
                if (needsDelayBeforeRetry && !ct.IsCancellationRequested)
                {
                    ct.WaitHandle.WaitOne(750);
                }
            }
        }
        finally
        {
            ReleaseCom(ref enumerator);
            if (shouldUninit) CoUninitialize();
        }
    }

    private unsafe bool RunSingleEndpointSession(IntPtr enumerator, CancellationToken ct)
    {
        IntPtr device = IntPtr.Zero;
        IntPtr audioClient = IntPtr.Zero;
        IntPtr captureClient = IntPtr.Zero;
        IntPtr mixFormatPtr = IntPtr.Zero;
        bool started = false;

        try
        {
            int hr = GetDefaultAudioEndpointCom(enumerator, EDataFlow_eRender, ERole_eConsole, out device);
            if (hr < 0 || device == IntPtr.Zero)
            {
                SetFallbackIdle("No active Windows audio output device available; using Idle motion.");
                return false;
            }

            string? endpointId = GetEndpointIdCom(device);
            Guid iidClient = IID_IAudioClient;
            hr = ActivateAudioClientCom(device, ref iidClient, out audioClient);
            if (hr < 0 || audioClient == IntPtr.Zero)
            {
                SetFallbackIdle($"Output loopback unavailable (0x{hr:X8}); using Idle motion.");
                return false;
            }

            hr = GetMixFormatCom(audioClient, out mixFormatPtr);
            if (hr < 0 || mixFormatPtr == IntPtr.Zero)
            {
                SetFallbackIdle("Output mix format unavailable; using Idle motion.");
                return false;
            }

            WAVEFORMATEX* wfx = (WAVEFORMATEX*)mixFormatPtr;
            int channels = wfx->nChannels;
            int sampleRate = (int)wfx->nSamplesPerSec;
            int blockAlign = wfx->nBlockAlign;
            bool isFloat32 = IsFloat32Format(wfx);
            bool isPcm16 = IsPcm16Format(wfx);

            if (!isFloat32 && !isPcm16)
            {
                SetFallbackIdle("Unsupported output PCM format; using Idle motion.");
                return false;
            }

            // 40 ms shared-mode buffer — strictly transient, never saved!
            hr = InitializeAudioClientCom(audioClient, AUDCLNT_SHAREMODE_SHARED, AUDCLNT_STREAMFLAGS_LOOPBACK, 400_000L, 0L, mixFormatPtr);
            if (hr < 0)
            {
                SetFallbackIdle($"Output device rejected loopback (0x{hr:X8}); using Idle motion.");
                return false;
            }

            Guid iidCap = IID_IAudioCaptureClient;
            hr = GetAudioServiceCom(audioClient, ref iidCap, out captureClient);
            if (hr < 0 || captureClient == IntPtr.Zero)
            {
                SetFallbackIdle("Audio capture service unavailable; using Idle motion.");
                return false;
            }

            hr = StartAudioClientCom(audioClient);
            if (hr < 0)
            {
                SetFallbackIdle($"Failed starting output loopback (0x{hr:X8}); using Idle motion.");
                return false;
            }
            started = true;

            lock (_gate)
            {
                _state = LoopbackAnalyzerState.RunningActiveOutput;
                _activeEndpointId = endpointId;
                _fallbackReason = null;
            }

            long lastEndpointCheckTicks = Environment.TickCount64;

            while (!ct.IsCancellationRequested)
            {
                // Check every ~600ms if Windows switched the default audio output device (e.g. headphones plugged in).
                long nowMs = Environment.TickCount64;
                if (nowMs - lastEndpointCheckTicks >= 600)
                {
                    lastEndpointCheckTicks = nowMs;
                    string? currentDefaultId = QueryDefaultEndpointId(enumerator);
                    if (!string.Equals(currentDefaultId, endpointId, StringComparison.OrdinalIgnoreCase))
                    {
                        // Rebind immediately on the next outer loop iteration without sleeping 750ms!
                        return true;
                    }
                }

                hr = GetNextPacketSizeCom(captureClient, out uint packetFrames);
                if (hr < 0)
                {
                    // AUDCLNT_E_DEVICE_INVALIDATED or stream reset -> rebind!
                    return false;
                }

                if (packetFrames == 0)
                {
                    lock (_gate)
                    {
                        _processor.ProcessInterleavedFloat32(ReadOnlySpan<float>.Empty, channels, 0.016, isSilentFlag: true, _reducedMotion);
                    }
                    ct.WaitHandle.WaitOne(16);
                    continue;
                }

                while (packetFrames > 0 && !ct.IsCancellationRequested)
                {
                    hr = GetBufferCom(captureClient, out IntPtr dataPtr, out uint framesToRead, out uint flags);
                    if (hr < 0)
                    {
                        return false;
                    }

                    try
                    {
                        bool silent = (flags & AUDCLNT_BUFFERFLAGS_SILENT) != 0 || dataPtr == IntPtr.Zero || framesToRead == 0;
                        double dt = sampleRate > 0 ? (double)framesToRead / sampleRate : 0.010;
                        int totalSamples = (int)framesToRead * channels;

                        lock (_gate)
                        {
                            if (silent)
                            {
                                _processor.ProcessInterleavedFloat32(ReadOnlySpan<float>.Empty, channels, dt, isSilentFlag: true, _reducedMotion);
                            }
                            else if (isFloat32)
                            {
                                var span = new ReadOnlySpan<float>((void*)dataPtr, totalSamples);
                                _processor.ProcessInterleavedFloat32(span, channels, dt, isSilentFlag: false, _reducedMotion);
                            }
                            else if (isPcm16 && blockAlign == channels * 2)
                            {
                                var span = new ReadOnlySpan<short>((void*)dataPtr, totalSamples);
                                _processor.ProcessInterleavedPcm16(span, channels, dt, isSilentFlag: false, _reducedMotion);
                            }
                        }
                    }
                    finally
                    {
                        _ = ReleaseBufferCom(captureClient, framesToRead);
                    }

                    if (GetNextPacketSizeCom(captureClient, out packetFrames) < 0)
                    {
                        return false;
                    }
                }

                ct.WaitHandle.WaitOne(12);
            }

            return true;
        }
        finally
        {
            if (started && audioClient != IntPtr.Zero)
            {
                try { _ = StopAudioClientCom(audioClient); } catch { }
            }
            if (mixFormatPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(mixFormatPtr);
            ReleaseCom(ref captureClient);
            ReleaseCom(ref audioClient);
            ReleaseCom(ref device);
        }
    }

    private void SetFallbackIdle(string reason)
    {
        lock (_gate)
        {
            if (_workerCts is null)
            {
                return;
            }

            _state = LoopbackAnalyzerState.FallbackIdle;
            _activeEndpointId = null;
            _fallbackReason = reason;
            _processor.Reset();
        }
    }

    private static string? QueryDefaultEndpointId(IntPtr enumerator)
    {
        IntPtr dev = IntPtr.Zero;
        try
        {
            if (GetDefaultAudioEndpointCom(enumerator, EDataFlow_eRender, ERole_eConsole, out dev) >= 0 && dev != IntPtr.Zero)
            {
                return GetEndpointIdCom(dev);
            }
            return null;
        }
        finally
        {
            ReleaseCom(ref dev);
        }
    }

    private static unsafe bool IsFloat32Format(WAVEFORMATEX* wfx)
    {
        if (wfx->wFormatTag == WAVE_FORMAT_IEEE_FLOAT && wfx->wBitsPerSample == 32)
        {
            return true;
        }

        if (wfx->wFormatTag == WAVE_FORMAT_EXTENSIBLE && wfx->cbSize >= 22 && wfx->wBitsPerSample == 32)
        {
            WAVEFORMATEXTENSIBLE* ext = (WAVEFORMATEXTENSIBLE*)wfx;
            return ext->SubFormat == KSDATAFORMAT_SUBTYPE_IEEE_FLOAT;
        }

        return false;
    }

    private static unsafe bool IsPcm16Format(WAVEFORMATEX* wfx)
    {
        if (wfx->wFormatTag == WAVE_FORMAT_PCM && wfx->wBitsPerSample == 16)
        {
            return true;
        }

        if (wfx->wFormatTag == WAVE_FORMAT_EXTENSIBLE && wfx->cbSize >= 22 && wfx->wBitsPerSample == 16)
        {
            WAVEFORMATEXTENSIBLE* ext = (WAVEFORMATEXTENSIBLE*)wfx;
            return ext->SubFormat == KSDATAFORMAT_SUBTYPE_PCM;
        }

        return false;
    }

    // --- Direct x64 CoreAudio COM vtable helpers ---

    private static unsafe int GetDefaultAudioEndpointCom(IntPtr enumerator, int dataFlow, int role, out IntPtr endpoint)
    {
        IntPtr ep = IntPtr.Zero;
        void** vtbl = *(void***)enumerator;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)vtbl[4];
        int hr = fn(enumerator, dataFlow, role, &ep);
        endpoint = ep;
        return hr;
    }

    private static unsafe string? GetEndpointIdCom(IntPtr device)
    {
        IntPtr strPtr = IntPtr.Zero;
        void** vtbl = *(void***)device;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)vtbl[5];
        int hr = fn(device, &strPtr);
        if (hr < 0 || strPtr == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUni(strPtr);
        }
        finally
        {
            Marshal.FreeCoTaskMem(strPtr);
        }
    }

    private static unsafe int ActivateAudioClientCom(IntPtr device, ref Guid iid, out IntPtr audioClient)
    {
        IntPtr client = IntPtr.Zero;
        void** vtbl = *(void***)device;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, uint, IntPtr, IntPtr*, int>)vtbl[3];
        fixed (Guid* pIid = &iid)
        {
            int hr = fn(device, pIid, CLSCTX_ALL, IntPtr.Zero, &client);
            audioClient = client;
            return hr;
        }
    }

    private static unsafe int GetMixFormatCom(IntPtr audioClient, out IntPtr formatPtr)
    {
        IntPtr pFmt = IntPtr.Zero;
        void** vtbl = *(void***)audioClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)vtbl[8];
        int hr = fn(audioClient, &pFmt);
        formatPtr = pFmt;
        return hr;
    }

    private static unsafe int InitializeAudioClientCom(
        IntPtr audioClient,
        int shareMode,
        uint streamFlags,
        long bufferDuration,
        long periodicity,
        IntPtr formatPtr)
    {
        void** vtbl = *(void***)audioClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, int, uint, long, long, IntPtr, IntPtr, int>)vtbl[3];
        return fn(audioClient, shareMode, streamFlags, bufferDuration, periodicity, formatPtr, IntPtr.Zero);
    }

    private static unsafe int StartAudioClientCom(IntPtr audioClient)
    {
        void** vtbl = *(void***)audioClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, int>)vtbl[10];
        return fn(audioClient);
    }

    private static unsafe int StopAudioClientCom(IntPtr audioClient)
    {
        void** vtbl = *(void***)audioClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, int>)vtbl[11];
        return fn(audioClient);
    }

    private static unsafe int GetAudioServiceCom(IntPtr audioClient, ref Guid iid, out IntPtr service)
    {
        IntPtr svc = IntPtr.Zero;
        void** vtbl = *(void***)audioClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)vtbl[14];
        fixed (Guid* pIid = &iid)
        {
            int hr = fn(audioClient, pIid, &svc);
            service = svc;
            return hr;
        }
    }

    private static unsafe int GetBufferCom(IntPtr captureClient, out IntPtr dataPtr, out uint framesToRead, out uint flags)
    {
        IntPtr pData = IntPtr.Zero;
        uint frames = 0;
        uint dwFlags = 0;
        ulong devPos = 0;
        ulong qpcPos = 0;
        void** vtbl = *(void***)captureClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, uint*, uint*, ulong*, ulong*, int>)vtbl[3];
        int hr = fn(captureClient, &pData, &frames, &dwFlags, &devPos, &qpcPos);
        dataPtr = pData;
        framesToRead = frames;
        flags = dwFlags;
        return hr;
    }

    private static unsafe int ReleaseBufferCom(IntPtr captureClient, uint framesRead)
    {
        void** vtbl = *(void***)captureClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, uint, int>)vtbl[4];
        return fn(captureClient, framesRead);
    }

    private static unsafe int GetNextPacketSizeCom(IntPtr captureClient, out uint nextPacketFrames)
    {
        uint frames = 0;
        void** vtbl = *(void***)captureClient;
        var fn = (delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)vtbl[5];
        int hr = fn(captureClient, &frames);
        nextPacketFrames = frames;
        return hr;
    }

    private static unsafe void ReleaseCom(ref IntPtr comPtr)
    {
        IntPtr p = comPtr;
        comPtr = IntPtr.Zero;
        if (p != IntPtr.Zero)
        {
            void** vtbl = *(void***)p;
            var release = (delegate* unmanaged[Stdcall]<IntPtr, uint>)vtbl[2];
            release(p);
        }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WAVEFORMATEX
    {
        public ushort wFormatTag;
        public ushort nChannels;
        public uint nSamplesPerSec;
        public uint nAvgBytesPerSec;
        public ushort nBlockAlign;
        public ushort wBitsPerSample;
        public ushort cbSize;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct WAVEFORMATEXTENSIBLE
    {
        public WAVEFORMATEX Format;
        public ushort wValidBitsPerSample;
        public uint dwChannelMask;
        public Guid SubFormat;
    }

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoInitializeEx(IntPtr pvReserved, uint dwCoInit);

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern void CoUninitialize();

    [DllImport("ole32.dll", ExactSpelling = true)]
    private static extern int CoCreateInstance(
        ref Guid rclsid,
        IntPtr pUnkOuter,
        uint dwClsContext,
        ref Guid riid,
        out IntPtr ppv);
}
