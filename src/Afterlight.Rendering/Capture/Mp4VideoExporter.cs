using System.Threading.Tasks;
using Afterlight.Core;
using Afterlight.Rendering.Lighting;
using Afterlight.Rendering.Platform;
using Vortice.MediaFoundation;

namespace Afterlight.Rendering.Capture;

/// <summary>
/// Native Windows MediaFoundation H.264 MP4 SinkWriter encoder.
/// Converts rendered top-down BGRA frames directly into top-down BT.709 NV12 samples so
/// 60fps MP4 captures have exact vertical orientation and clean dark-scene gradients without external ffmpeg.
/// </summary>
public static class Mp4VideoExporter
{
    public static void RenderClip(
        GpuRenderDevice gpu,
        StageCompositor compositor,
        ISceneRenderer? sceneRenderer,
        LyricDocument document,
        PalettePreset palette,
        string outputPath,
        int widthPx,
        int heightPx,
        int fps,
        double startSeconds,
        double durationSeconds,
        float dpiScale = 1f,
        float textSizeScale = 1f,
        string fontFamilyName = Text.TextLayoutCache.DefaultFontFamily,
        bool reducedMotion = false,
        uint deterministicSeed = DemoFixture.DefaultDeterministicSeed,
        StageLayerMode layerMode = StageLayerMode.Together,
        PerimeterLightOptions lightOptions = default)
    {
        // H.264 NV12 requires even dimensions
        int alignedW = Math.Max(64, widthPx & ~1);
        int alignedH = Math.Max(64, heightPx & ~1);
        int safeFps = Math.Clamp(fps, 1, 120);
        int totalFrames = Math.Max(1, (int)Math.Round(durationSeconds * safeFps));

        string fullPath = Path.GetFullPath(outputPath);
        string? dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        MediaFactory.MFStartup().CheckError();
        try
        {
            using IMFAttributes writerAttrs = MediaFactory.MFCreateAttributes(2);
            writerAttrs.Set(SinkWriterAttributeKeys.ReadwriteEnableHardwareTransforms, 1u);

            using IMFSinkWriter sinkWriter = MediaFactory.MFCreateSinkWriterFromURL(fullPath, null, writerAttrs);

            uint bitrate = (uint)Math.Clamp((long)alignedW * alignedH * safeFps / 8, 4_000_000L, 24_000_000L);

            using IMFMediaType outType = MediaFactory.MFCreateMediaType();
            outType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            outType.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.H264);
            outType.Set(MediaTypeAttributeKeys.AvgBitrate, bitrate);
            outType.Set(MediaTypeAttributeKeys.InterlaceMode, (uint)VideoInterlaceMode.Progressive);
            MediaFactory.MFSetAttributeSize(outType, MediaTypeAttributeKeys.FrameSize, (uint)alignedW, (uint)alignedH);
            MediaFactory.MFSetAttributeRatio(outType, MediaTypeAttributeKeys.FrameRate, (uint)safeFps, 1u);
            MediaFactory.MFSetAttributeRatio(outType, MediaTypeAttributeKeys.PixelAspectRatio, 1u, 1u);

            int streamIndex = sinkWriter.AddStream(outType);

            using IMFMediaType inType = MediaFactory.MFCreateMediaType();
            inType.Set(MediaTypeAttributeKeys.MajorType, MediaTypeGuids.Video);
            inType.Set(MediaTypeAttributeKeys.Subtype, VideoFormatGuids.NV12);
            inType.Set(MediaTypeAttributeKeys.InterlaceMode, (uint)VideoInterlaceMode.Progressive);
            inType.Set(MediaTypeAttributeKeys.DefaultStride, (uint)alignedW);
            MediaFactory.MFSetAttributeSize(inType, MediaTypeAttributeKeys.FrameSize, (uint)alignedW, (uint)alignedH);
            MediaFactory.MFSetAttributeRatio(inType, MediaTypeAttributeKeys.FrameRate, (uint)safeFps, 1u);
            MediaFactory.MFSetAttributeRatio(inType, MediaTypeAttributeKeys.PixelAspectRatio, 1u, 1u);

            sinkWriter.SetInputMediaType(streamIndex, inType, null);
            sinkWriter.BeginWriting();

            using OffscreenRenderTarget target = new(gpu, alignedW, alignedH, dpiScale);
            byte[] bgraBuffer = new byte[alignedW * alignedH * 4];
            int nv12Size = alignedW * alignedH + (alignedW * (alignedH / 2));
            byte[] nv12Buffer = new byte[nv12Size];

            long frameDuration100Ns = 10_000_000L / safeFps;
            bool isDemo = string.Equals(document.TrackId, DemoFixture.DemoTrackId, StringComparison.Ordinal);
            bool isDemoV2 = string.Equals(document.TrackId, DemoFixtureV2.TrackId, StringComparison.Ordinal);

            for (int frameIdx = 0; frameIdx < totalFrames; frameIdx++)
            {
                double t = startSeconds + (double)frameIdx / safeFps;
                if ((isDemo || isDemoV2) && document.DurationSeconds > 0.0 && t >= document.DurationSeconds)
                {
                    t %= document.DurationSeconds;
                }

                AudioFrameMetrics metrics = isDemoV2
                    ? DemoFixtureV2.EvaluateAudioMetrics(t, lightOptions.DropEmphasis)
                    : isDemo
                        ? new AudioFrameMetrics(0f, 0f, 0f, 0f, 0f, 0f, 0f, false, SongSection.Verse, 0f,
                            DemoFixture.EvaluateDemoAudioMetrics(t).Envelope,
                            DemoFixture.EvaluateDemoAudioMetrics(t).Transient)
                        : default;

                SceneFrameState frameState = new(
                    Document: document,
                    TimeSeconds: t,
                    IsPaused: false,
                    WidthDip: target.WidthDip,
                    HeightDip: target.HeightDip,
                    DpiScale: dpiScale,
                    TextSizeScale: textSizeScale,
                    FontFamilyName: fontFamilyName,
                    Palette: palette,
                    ReducedMotion: reducedMotion,
                    DeterministicSeed: deterministicSeed,
                    AudioEnvelope: metrics.Envelope,
                    AudioTransient: metrics.Transient,
                    Bass: metrics.Bass,
                    Mid: metrics.Mid,
                    High: metrics.High,
                    Rms: metrics.Rms,
                    Beat: metrics.Beat,
                    BuildAmount: metrics.BuildAmount,
                    DropIntensity: metrics.DropIntensity,
                    IsDropActive: metrics.IsDropActive,
                    Section: metrics.Section,
                    SectionProgress: metrics.SectionProgress);

                compositor.RenderFrame(
                    target.TargetBitmap,
                    sceneRenderer,
                    in frameState,
                    layerMode,
                    StageBackgroundMode.OpaqueStage,
                    in lightOptions);

                target.CopyBgraPixels(bgraBuffer);
                ConvertBgraToNv12Bt709(bgraBuffer, nv12Buffer, alignedW, alignedH);

                using IMFMediaBuffer mediaBuffer = MediaFactory.MFCreateMemoryBuffer(nv12Size);
                mediaBuffer.Lock(out IntPtr bufferPtr, out _, out _);
                try
                {
                    System.Runtime.InteropServices.Marshal.Copy(nv12Buffer, 0, bufferPtr, nv12Size);
                }
                finally
                {
                    mediaBuffer.Unlock();
                }
                mediaBuffer.CurrentLength = nv12Size;

                using IMFSample sample = MediaFactory.MFCreateSample();
                sample.AddBuffer(mediaBuffer);
                sample.SampleTime = frameIdx * frameDuration100Ns;
                sample.SampleDuration = frameDuration100Ns;

                sinkWriter.WriteSample(streamIndex, sample);
            }

            sinkWriter.Finalize();
        }
        finally
        {
            MediaFactory.MFShutdown();
        }
    }

    private static void ConvertBgraToNv12Bt709(byte[] bgra, byte[] nv12, int width, int height)
    {
        int uvPlaneOffset = width * height;
        int halfHeight = height / 2;

        Parallel.For(0, halfHeight, pairY =>
        {
            int y0 = pairY * 2;
            int y1 = y0 + 1;

            int bgraRow0 = y0 * width * 4;
            int bgraRow1 = y1 * width * 4;
            int lumaRow0 = y0 * width;
            int lumaRow1 = y1 * width;
            int uvRow = uvPlaneOffset + pairY * width;

            for (int x = 0; x < width; x += 2)
            {
                int i00 = bgraRow0 + x * 4;
                int i01 = i00 + 4;
                int i10 = bgraRow1 + x * 4;
                int i11 = i10 + 4;

                int b00 = bgra[i00], g00 = bgra[i00 + 1], r00 = bgra[i00 + 2];
                int b01 = bgra[i01], g01 = bgra[i01 + 1], r01 = bgra[i01 + 2];
                int b10 = bgra[i10], g10 = bgra[i10 + 1], r10 = bgra[i10 + 2];
                int b11 = bgra[i11], g11 = bgra[i11 + 1], r11 = bgra[i11 + 2];

                // BT.709 studio-swing Y in [16..235], UV in [16..240]
                nv12[lumaRow0 + x] = (byte)Math.Clamp(((47 * r00 + 157 * g00 + 16 * b00 + 128) >> 8) + 16, 16, 235);
                nv12[lumaRow0 + x + 1] = (byte)Math.Clamp(((47 * r01 + 157 * g01 + 16 * b01 + 128) >> 8) + 16, 16, 235);
                nv12[lumaRow1 + x] = (byte)Math.Clamp(((47 * r10 + 157 * g10 + 16 * b10 + 128) >> 8) + 16, 16, 235);
                nv12[lumaRow1 + x + 1] = (byte)Math.Clamp(((47 * r11 + 157 * g11 + 16 * b11 + 128) >> 8) + 16, 16, 235);

                int rAvg = (r00 + r01 + r10 + r11 + 2) >> 2;
                int gAvg = (g00 + g01 + g10 + g11 + 2) >> 2;
                int bAvg = (b00 + b01 + b10 + b11 + 2) >> 2;

                int u = ((-26 * rAvg - 87 * gAvg + 112 * bAvg + 128) >> 8) + 128;
                int v = ((112 * rAvg - 102 * gAvg - 10 * bAvg + 128) >> 8) + 128;

                nv12[uvRow + x] = (byte)Math.Clamp(u, 16, 240);
                nv12[uvRow + x + 1] = (byte)Math.Clamp(v, 16, 240);
            }
        });
    }
}
