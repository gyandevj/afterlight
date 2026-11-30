using System.Buffers.Binary;
using System.Runtime.InteropServices;
using Afterlight.Core;

namespace Afterlight.Media;

/// <summary>
/// Plays the procedural 20-second demo <c>.wav</c> from <see cref="DemoFixture"/> in lockstep with <see cref="MediaClock"/>
/// using Win32 <c>waveOut</c> PCM streaming from arbitrary seek offsets, while automatically muting/stopping
/// whenever an external live media session (such as Spotify) is active so audio is never duplicated.
/// </summary>
public sealed class DemoAudioController : IDisposable
{
    private const int SampleRate = 44100;
    private const int Channels = 2;
    private const int BitsPerSample = 16;
    private const int BytesPerFrame = Channels * (BitsPerSample / 8);
    private const int WavHeaderSize = 44;
    private const uint WAVE_MAPPER = unchecked((uint)-1);
    private const ushort WAVE_FORMAT_PCM = 1;
    private const uint WHDR_PREPARED = 0x00000002u;

    private readonly object _gate = new();
    private readonly MediaClock _clock;
    private readonly bool _enableHardwareAudioOutput;
    private readonly byte[] _pcmBytes;
    private readonly int _totalFrames;

    private IntPtr _hWaveOut = IntPtr.Zero;
    private GCHandle _pinnedPcmHandle;
    private IntPtr _waveHdrPtr = IntPtr.Zero;
    private bool _headerPrepared;
    private bool _isDemoActive;
    private bool _isPlaying;
    private bool _suspendedForExternalLiveSession;
    private float _volume = 0.75f;
    private bool _disposed;

    public DemoAudioController(MediaClock clock, bool enableHardwareAudioOutput = true)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
        _enableHardwareAudioOutput = enableHardwareAudioOutput;

        byte[] fullWav = DemoFixture.GenerateProceduralDemoWavBytes(SampleRate);
        int pcmLen = Math.Max(0, fullWav.Length - WavHeaderSize);
        _pcmBytes = new byte[pcmLen];
        Buffer.BlockCopy(fullWav, WavHeaderSize, _pcmBytes, 0, pcmLen);
        _totalFrames = pcmLen / BytesPerFrame;

        if (_enableHardwareAudioOutput && _pcmBytes.Length > 0)
        {
            _pinnedPcmHandle = GCHandle.Alloc(_pcmBytes, GCHandleType.Pinned);
        }
    }

    public bool IsDemoActive
    {
        get { lock (_gate) return _isDemoActive && !_suspendedForExternalLiveSession; }
    }

    public bool IsPlaying
    {
        get { lock (_gate) return _isDemoActive && _isPlaying && !_suspendedForExternalLiveSession; }
    }

    public bool IsSuspendedForExternalSession
    {
        get { lock (_gate) return _suspendedForExternalLiveSession; }
    }

    public bool IsHardwareAudioAvailable { get; private set; }

    public float Volume
    {
        get { lock (_gate) return _volume; }
        set
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            lock (_gate)
            {
                _volume = clamped;
                ApplyHardwareVolumeLocked();
            }
        }
    }

    public void StartDemo(double initialPositionSeconds = 0.0, bool paused = false)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _isDemoActive = true;
            _isPlaying = !paused;
            _suspendedForExternalLiveSession = false;

            _clock.StartDemo(
                DemoFixture.DemoTrackId,
                DemoFixture.DemoDurationSeconds,
                initialPositionSeconds,
                paused: paused,
                loop: true);

            if (!paused)
            {
                StartHardwareFromOffsetLocked(initialPositionSeconds);
            }
            else
            {
                StopHardwareLocked();
            }
        }
    }

    public void Pause()
    {
        lock (_gate)
        {
            if (!_isDemoActive || !_isPlaying)
            {
                return;
            }

            _isPlaying = false;
            _clock.SetPaused(true);
            StopHardwareLocked();
        }
    }

    public void Resume()
    {
        lock (_gate)
        {
            if (!_isDemoActive || _suspendedForExternalLiveSession || _isPlaying)
            {
                return;
            }

            _isPlaying = true;
            _clock.SetPaused(false);
            double pos = _clock.Sample().RawPositionSeconds;
            StartHardwareFromOffsetLocked(pos);
        }
    }

    public void Seek(double positionSeconds)
    {
        lock (_gate)
        {
            if (!_isDemoActive)
            {
                return;
            }

            double wrapped = WrapDemoTime(positionSeconds);
            _clock.Seek(wrapped);
            if (_isPlaying && !_suspendedForExternalLiveSession)
            {
                StartHardwareFromOffsetLocked(wrapped);
            }
        }
    }

    /// <summary>
    /// Ensures demo audio immediately stops whenever an external live media session (e.g. Spotify) takes over,
    /// guaranteeing zero duplicated audio.
    /// </summary>
    public void SetExternalSessionActive(bool externalLiveActive)
    {
        lock (_gate)
        {
            if (_suspendedForExternalLiveSession == externalLiveActive)
            {
                return;
            }

            _suspendedForExternalLiveSession = externalLiveActive;
            if (externalLiveActive)
            {
                StopHardwareLocked();
            }
            else if (_isDemoActive && _isPlaying)
            {
                StartHardwareFromOffsetLocked(_clock.Sample().RawPositionSeconds);
            }
        }
    }

    public void Stop()
    {
        lock (_gate)
        {
            _isDemoActive = false;
            _isPlaying = false;
            StopHardwareLocked();
        }
    }

    public (float Envelope, float Transient) EvaluateCurrentAudioMetrics()
    {
        MediaClockSnapshot snap = _clock.Sample();
        if (snap.IsPaused || !IsDemoActive)
        {
            return (0f, 0f);
        }

        return DemoFixture.EvaluateDemoAudioMetrics(snap.RawPositionSeconds);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _isDemoActive = false;
            _isPlaying = false;
            CloseHardwareDeviceLocked();

            if (_pinnedPcmHandle.IsAllocated)
            {
                _pinnedPcmHandle.Free();
            }
        }
    }

    private static double WrapDemoTime(double seconds)
    {
        if (!double.IsFinite(seconds))
        {
            return 0.0;
        }

        double wrapped = seconds % DemoFixture.DemoDurationSeconds;
        return wrapped < 0.0 ? wrapped + DemoFixture.DemoDurationSeconds : wrapped;
    }

    private unsafe void StartHardwareFromOffsetLocked(double positionSeconds)
    {
        if (!_enableHardwareAudioOutput || !_pinnedPcmHandle.IsAllocated || _totalFrames <= 0)
        {
            return;
        }

        StopHardwareLocked();

        if (_hWaveOut == IntPtr.Zero)
        {
            var wfx = new WAVEFORMATEX
            {
                wFormatTag = WAVE_FORMAT_PCM,
                nChannels = Channels,
                nSamplesPerSec = SampleRate,
                nAvgBytesPerSec = SampleRate * BytesPerFrame,
                nBlockAlign = BytesPerFrame,
                wBitsPerSample = BitsPerSample,
                cbSize = 0
            };

            int openRes = waveOutOpen(out _hWaveOut, WAVE_MAPPER, ref wfx, IntPtr.Zero, IntPtr.Zero, 0);
            if (openRes != 0 || _hWaveOut == IntPtr.Zero)
            {
                _hWaveOut = IntPtr.Zero;
                IsHardwareAudioAvailable = false;
                return;
            }

            IsHardwareAudioAvailable = true;
            ApplyHardwareVolumeLocked();
        }

        int startFrame = Math.Clamp((int)(WrapDemoTime(positionSeconds) * SampleRate), 0, _totalFrames - 1);
        int byteOffset = startFrame * BytesPerFrame;
        int remainingBytes = _pcmBytes.Length - byteOffset;
        if (remainingBytes <= 0)
        {
            byteOffset = 0;
            remainingBytes = _pcmBytes.Length;
        }

        if (_waveHdrPtr == IntPtr.Zero)
        {
            _waveHdrPtr = Marshal.AllocHGlobal(sizeof(WAVEHDR));
        }

        WAVEHDR* hdr = (WAVEHDR*)_waveHdrPtr;
        *hdr = default;
        hdr->lpData = _pinnedPcmHandle.AddrOfPinnedObject() + byteOffset;
        hdr->dwBufferLength = (uint)remainingBytes;
        hdr->dwFlags = 0;

        if (waveOutPrepareHeader(_hWaveOut, _waveHdrPtr, (uint)sizeof(WAVEHDR)) == 0)
        {
            _headerPrepared = true;
            _ = waveOutWrite(_hWaveOut, _waveHdrPtr, (uint)sizeof(WAVEHDR));
        }
    }

    private unsafe void StopHardwareLocked()
    {
        if (_hWaveOut == IntPtr.Zero)
        {
            return;
        }

        _ = waveOutReset(_hWaveOut);
        if (_headerPrepared && _waveHdrPtr != IntPtr.Zero)
        {
            WAVEHDR* hdr = (WAVEHDR*)_waveHdrPtr;
            if ((hdr->dwFlags & WHDR_PREPARED) != 0)
            {
                _ = waveOutUnprepareHeader(_hWaveOut, _waveHdrPtr, (uint)sizeof(WAVEHDR));
            }
            _headerPrepared = false;
        }
    }

    private void CloseHardwareDeviceLocked()
    {
        StopHardwareLocked();
        if (_hWaveOut != IntPtr.Zero)
        {
            _ = waveOutClose(_hWaveOut);
            _hWaveOut = IntPtr.Zero;
        }

        if (_waveHdrPtr != IntPtr.Zero)
        {
            Marshal.FreeHGlobal(_waveHdrPtr);
            _waveHdrPtr = IntPtr.Zero;
        }
    }

    private void ApplyHardwareVolumeLocked()
    {
        if (_hWaveOut == IntPtr.Zero)
        {
            return;
        }

        ushort chVol = (ushort)Math.Clamp((int)Math.Round(_volume * 65535.0f), 0, 65535);
        uint packed = ((uint)chVol << 16) | chVol;
        _ = waveOutSetVolume(_hWaveOut, packed);
    }

    [StructLayout(LayoutKind.Sequential)]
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

    [StructLayout(LayoutKind.Sequential)]
    private struct WAVEHDR
    {
        public IntPtr lpData;
        public uint dwBufferLength;
        public uint dwBytesRecorded;
        public IntPtr dwUser;
        public uint dwFlags;
        public uint dwLoops;
        public IntPtr lpNext;
        public IntPtr reserved;
    }

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutOpen(
        out IntPtr phwo,
        uint uDeviceID,
        ref WAVEFORMATEX pwfx,
        IntPtr dwCallback,
        IntPtr dwInstance,
        uint fdwOpen);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutReset(IntPtr hwo);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutClose(IntPtr hwo);

    [DllImport("winmm.dll", ExactSpelling = true)]
    private static extern int waveOutSetVolume(IntPtr hwo, uint dwVolume);
}
