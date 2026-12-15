using System.Runtime.InteropServices;
using Afterlight.Core;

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

    // Stage 2C: Multi-band + Build/Drop detector state (allocation-free)
    private float _lpBassState;
    private float _lpMidState;
    private float _prevSubBassRms;
    private float _shortTermRms;
    private float _longTermRms;
    private float _prevLongTermRms;
    private float _longTermTrend;
    private float _smoothedBass;
    private float _smoothedMid;
    private float _smoothedHigh;
    private float _smoothedBeat;
    private float _buildAmount;
    private float _dropIntensity;
    private float _dropCooldownRemaining;
    private float _dropEmphasis = 1.0f;

    public float DropEmphasis
    {
        get => _dropEmphasis;
        set => _dropEmphasis = Math.Clamp(value, 0f, 2f);
    }

    public float ProcessInterleavedFloat32(
        ReadOnlySpan<float> samples,
        int channels,
        double deltaTimeSeconds,
        bool isSilentFlag = false,
        bool reducedMotion = false,
        int sampleRateHz = 48000)
    {
        if (isSilentFlag || samples.IsEmpty || channels <= 0)
        {
            return ApplyInstantBands(0f, 0f, 0f, 0f, deltaTimeSeconds, reducedMotion).Envelope;
        }

        int frameCount = samples.Length / channels;
        if (frameCount <= 0)
        {
            return ApplyInstantBands(0f, 0f, 0f, 0f, deltaTimeSeconds, reducedMotion).Envelope;
        }

        double sr = Math.Clamp(sampleRateHz, 8000, 192000);
        float aBass = 1f - MathF.Exp(-2f * MathF.PI * 95f / (float)sr);
        float aMid = 1f - MathF.Exp(-2f * MathF.PI * 2400f / (float)sr);

        double sumSq = 0.0;
        double sumBassSq = 0.0;
        double sumMidSq = 0.0;
        double sumHighSq = 0.0;

        for (int f = 0; f < frameCount; f++)
        {
            double mono = 0.0;
            int baseIdx = f * channels;
            for (int c = 0; c < channels; c++)
            {
                float v = samples[baseIdx + c];
                if (float.IsFinite(v))
                {
                    mono += v;
                }
            }
            float x = (float)(mono / channels);
            _lpBassState += aBass * (x - _lpBassState);
            _lpMidState += aMid * (x - _lpMidState);
            float bass = _lpBassState;
            float mid = _lpMidState - _lpBassState;
            float high = x - _lpMidState;

            sumSq += x * x;
            sumBassSq += bass * bass;
            sumMidSq += mid * mid;
            sumHighSq += high * high;
        }

        float invN = 1f / frameCount;
        float rms = MathF.Sqrt((float)(sumSq * invN));
        float bassRms = MathF.Sqrt((float)(sumBassSq * invN));
        float midRms = MathF.Sqrt((float)(sumMidSq * invN));
        float highRms = MathF.Sqrt((float)(sumHighSq * invN));
        return ApplyInstantBands(rms, bassRms, midRms, highRms, deltaTimeSeconds, reducedMotion).Envelope;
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
            return ApplyInstantBands(0f, 0f, 0f, 0f, deltaTimeSeconds, reducedMotion).Envelope;
        }

        double sumSq = 0.0;
        for (int i = 0; i < samples.Length; i++)
        {
            float norm = samples[i] / 32768f;
            sumSq += norm * norm;
        }

        float rms = MathF.Sqrt((float)(sumSq / samples.Length));
        return ApplyInstantBands(rms, rms * 0.65f, rms * 0.60f, rms * 0.35f, deltaTimeSeconds, reducedMotion).Envelope;
    }

    public (float Envelope, float Transient) CurrentMetrics => (_smoothedEnvelope, _smoothedTransient);

    public AudioFrameMetrics CurrentRichMetrics => new(
        Bass: _smoothedBass,
        Mid: _smoothedMid,
        High: _smoothedHigh,
        Rms: _smoothedEnvelope,
        Beat: _smoothedBeat,
        BuildAmount: _buildAmount,
        DropIntensity: _dropIntensity,
        IsDropActive: _dropIntensity > 0.12f,
        Section: _dropIntensity > 0.12f ? SongSection.Chorus : (_buildAmount > 0.35f ? SongSection.PreChorus : SongSection.Verse),
        SectionProgress: 0.5f,
        Envelope: _smoothedEnvelope,
        Transient: _smoothedTransient);

    public static AudioFrameMetrics InferNoAudioFallback(LyricDocument? doc, double timeSeconds, float dropEmphasis = 1.0f)
    {
        if (doc is null || doc.Lines.Count == 0)
        {
            return new AudioFrameMetrics(0.1f, 0.1f, 0.08f, 0.1f, 0f, 0f, 0f, false, SongSection.Intro, 0f, 0.1f, 0f);
        }

        if (string.Equals(doc.TrackId, DemoFixtureV2.TrackId, StringComparison.OrdinalIgnoreCase))
        {
            return DemoFixtureV2.EvaluateAudioMetrics(timeSeconds, dropEmphasis);
        }

        // Heuristic: detect chorus via repeated line text or after >1.5s gap
        float drop = 0f;
        SongSection section = SongSection.Verse;
        for (int i = 0; i < doc.Lines.Count; i++)
        {
            LyricLine line = doc.Lines[i];
            if (timeSeconds >= line.StartSeconds && timeSeconds <= line.EndSeconds)
            {
                bool hasGapBefore = i > 0 && (line.StartSeconds - doc.Lines[i - 1].EndSeconds) > 1.5;
                if (hasGapBefore)
                {
                    section = SongSection.Chorus;
                    double dt = timeSeconds - line.StartSeconds;
                    if (dt >= 0 && dt < 1.2)
                    {
                        drop = Math.Clamp(MathF.Exp(-(float)dt / 0.42f) * dropEmphasis, 0f, 1f);
                    }
                }
                break;
            }
        }

        return new AudioFrameMetrics(
            Bass: 0.35f + drop * 0.45f,
            Mid: 0.40f,
            High: 0.25f,
            Rms: 0.38f + drop * 0.25f,
            Beat: drop * 0.8f,
            BuildAmount: 0f,
            DropIntensity: drop,
            IsDropActive: drop > 0.12f,
            Section: section,
            SectionProgress: 0.5f,
            Envelope: 0.38f + drop * 0.25f,
            Transient: drop);
    }

    public void Reset()
    {
        _smoothedEnvelope = 0f;
        _previousInstantRms = 0f;
        _smoothedTransient = 0f;
        _adaptivePeak = 0.18f;
        _lpBassState = 0f;
        _lpMidState = 0f;
        _prevSubBassRms = 0f;
        _shortTermRms = 0f;
        _longTermRms = 0f;
        _prevLongTermRms = 0f;
        _longTermTrend = 0f;
        _smoothedBass = 0f;
        _smoothedMid = 0f;
        _smoothedHigh = 0f;
        _smoothedBeat = 0f;
        _buildAmount = 0f;
        _dropIntensity = 0f;
        _dropCooldownRemaining = 0f;
    }

    private (float Envelope, float Transient) ApplyInstantBands(
        float rawRms,
        float rawBass,
        float rawMid,
        float rawHigh,
        double dtSeconds,
        bool reducedMotion)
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
        float normBass = Math.Clamp(rawBass / _adaptivePeak, 0f, 1f);
        float normMid = Math.Clamp(rawMid / _adaptivePeak, 0f, 1f);
        float normHigh = Math.Clamp(rawHigh / _adaptivePeak, 0f, 1f);

        // Fast attack (~25ms), smooth release (~185ms)
        float tau = normalizedRms > _smoothedEnvelope ? 0.025f : 0.185f;
        float alpha = 1f - MathF.Exp(-dt / tau);
        _smoothedEnvelope = Math.Clamp(_smoothedEnvelope + ((normalizedRms - _smoothedEnvelope) * alpha), 0f, 1f);

        // Band smoothing
        float aBand = 1f - MathF.Exp(-dt / 0.055f);
        _smoothedBass += (normBass - _smoothedBass) * aBand;
        _smoothedMid += (normMid - _smoothedMid) * aBand;
        _smoothedHigh += (normHigh - _smoothedHigh) * aBand;

        // Short-term (~80ms) vs long-term (~3s) energy ratio R
        if (_longTermRms <= 1e-5f && normalizedRms > 0.01f)
        {
            _longTermRms = normalizedRms;
            _shortTermRms = normalizedRms;
            _prevLongTermRms = normalizedRms;
        }

        float aShort = 1f - MathF.Exp(-dt / 0.080f);
        float aLong = 1f - MathF.Exp(-dt / 3.0f);
        _shortTermRms += (normalizedRms - _shortTermRms) * aShort;
        _prevLongTermRms = _longTermRms;
        _longTermRms += (normalizedRms - _longTermRms) * aLong;

        float ratioR = _shortTermRms / MathF.Max(_longTermRms, 0.03f);
        float longSlope = (_longTermRms - _prevLongTermRms) / dt;
        _longTermTrend += (longSlope - _longTermTrend) * (1f - MathF.Exp(-dt / 0.35f));

        // Build: rising long-window energy + high-band riser energy
        float highRatio = _smoothedHigh / MathF.Max(_smoothedBass + _smoothedMid + _smoothedHigh, 0.05f);
        float buildTarget = Math.Clamp((_longTermTrend * 6.5f) + Math.Max(0f, highRatio - 0.28f) * 1.4f, 0f, 1f);
        _buildAmount += (buildTarget - _buildAmount) * (1f - MathF.Exp(-dt / 0.25f));

        // Sub-bass flux (using smoothed bass to reject single-window phase aliasing) & Drop detector (1.5s cooldown)
        float subBassFlux = Math.Max(0f, _smoothedBass - _prevSubBassRms);
        _prevSubBassRms = _smoothedBass;

        _dropCooldownRemaining = Math.Max(0f, _dropCooldownRemaining - dt);
        float sens = Math.Clamp(_dropEmphasis, 0.0f, 2.0f);
        float fluxThreshold = sens > 0.01f ? (0.14f / Math.Clamp(sens, 0.25f, 2.0f)) : 99f;
        float ratioThreshold = sens > 0.01f ? (1.42f / Math.Clamp(0.75f + 0.25f * sens, 0.5f, 1.5f)) : 99f;

        bool afterBuildOrBreakdown = _buildAmount > 0.18f || _longTermRms < 0.22f;
        bool isMassiveImpact = subBassFlux > fluxThreshold * 1.55f && ratioR > ratioThreshold * 1.15f;
        bool triggerDrop = _dropCooldownRemaining <= 0f &&
                           sens > 0.01f &&
                           ((subBassFlux > fluxThreshold && ratioR > ratioThreshold && afterBuildOrBreakdown) || isMassiveImpact);

        if (triggerDrop)
        {
            float rawDrop = Math.Clamp((subBassFlux * 2.2f + (ratioR - 1.0f) * 0.45f) * sens, 0.55f, 1.0f);
            _dropIntensity = MathF.Max(_dropIntensity, rawDrop);
            _dropCooldownRemaining = 1.5f;
        }
        else
        {
            // ~500ms exponential release
            _dropIntensity *= MathF.Exp(-dt / 0.45f);
            if (_dropIntensity < 0.005f) _dropIntensity = 0f;
        }

        // Positive energy flux transient / beat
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

        float beatPulse = Math.Clamp(subBassFlux * 3.8f, 0f, 1f);
        _smoothedBeat = beatPulse > _smoothedBeat ? beatPulse : _smoothedBeat * MathF.Exp(-dt / 0.12f);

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
