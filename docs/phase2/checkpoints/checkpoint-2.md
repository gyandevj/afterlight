# Checkpoint 2: Demo Fixture v2, Orbiting Perimeter Light & Drop Emphasis

## What was done
- **2A. Demo Fixture v2 (`P-33`):**
  - Created [DemoFixtureV2.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/DemoFixtureV2.cs) (135 s original showcase song: Intro 0–8 s, Verse 1 8–32 s with >=14-word dense line & 1-word lines, Build 32–44.8 s, Drop 1 @ 45.0 s, Chorus 46–70 s with >=3 hook repeats & parenthetical backing vocals & sustained word >=1.2 s, Verse 2 70–90 s with Shibuya Crossing / Times Square / emoji nouns / literal emoji / Japanese line, Breakdown 90–100 s, Drop 2 @ 101.0 s, Final Chorus 101–125 s, Outro 125–135 s).
  - Added 3 album-cover palette fixtures (`Sunset`, `Teal`, `Mono`) in [Contracts.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Contracts.cs#L195-L228) and wired `--demo-v2` / `--palette` in [Program.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.App/Program.cs#L401-L520) and [Mp4VideoExporter.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Capture/Mp4VideoExporter.cs#L92-L128).
- **2B. HLSL SDF Perimeter Light (`P-04`, `P-21`, `P-36`):**
  - Implemented [PerimeterArcMath.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Lighting/PerimeterArcMath.cs) for piecewise rounded-rect perimeter length, corner mapping, `WrapArcDistance`, and continuous `ComputeLobeCenter`.
  - Implemented [PerimeterLightShader.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Lighting/PerimeterLightShader.cs) (D3D11 HLSL `vs_5_0`/`ps_5_0` compiled via `d3dcompiler_47.dll`) with `sdRoundBox`, smooth angular/arc-length lobe orbit (`3–60 s/rev`, default `12 s`), CW/CCW, 6 modes (`Orbit`, `Pulse`, `Chase`, `Breathe`, `Static`, `Cinematic`), 7 presets (`Album`, `Aurora`, `NeonRim`, `Sunset`, `Ice`, `Ember`, `Prism`), core/near/far/haze layers, corner flares, fbm shimmer, AcesLite tone-map, and IGN dither.
  - Updated [PerimeterLightRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Lighting/PerimeterLightRenderer.cs) and [StageCompositor.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/StageCompositor.cs) with automatic D2D fallback.
- **2C. Drop Detector & Safety (`P-09`, `P-26`):**
  - Extended `SceneFrameState` and added `SongSection` + `AudioFrameMetrics` in [Contracts.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Contracts.cs#L183-L280).
  - Upgraded `LoopbackSignalProcessor` in [WasapiLoopbackAnalyzer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Media/WasapiLoopbackAnalyzer.cs#L23-L315) with multi-band IIR splitting, short/long ratio `R`, build detection, sub-bass flux drop trigger (1.5 s cooldown, 0–200% `DropEmphasis`), and `InferNoAudioFallback`.
  - Added [FlashLimiter.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/FlashLimiter.cs).

## Evidence
- **45 s Orbiting Light MP4 (1920×1080 @ 60 fps):** `docs/phase2/qa/perimeter-light/light-45s.mp4` (covers Verse 15 s → Build 32–44.8 s → Drop 1 @ 45.0 s → Chorus 46–60 s).
- **Inspection Contact Sheet:** [contact-light.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/perimeter-light/contact-light.png) — verified pure `#000000` center, crisp core + layered bloom, smooth corner wrapping without diagonal creases, build narrowing (`t=38–44.5s`), and drop surge + shockwave (`t=45.2s`).
- **Automated Tests (`137/137` passing, `dotnet test Afterlight.sln -c Release`):**
  - `Afterlight.Display.Tests`: 17/17
  - `Afterlight.Media.Tests`: 14/14 (`DropDetectorTests`: Demo v2 structure, synthetic build→drop trigger, steady music zero false triggers, FlashLimiter)
  - `Afterlight.Scenes.Tests`: 96/96 (`PerimeterLightMathAndShaderTests`: corner mapping, wrap distance, phase continuity across wrap, shader frame render)
  - `Afterlight.Integration.Tests`: 10/10

## Problem Ledger changes
- `P-04`, `P-09`, `P-21`, `P-26`, `P-33`, `P-36` → `verified`

## Before / after
- **Perimeter light:** Phase 1 static thin brown edge smear → Stage 2 orbiting multi-lobe HLSL SDF shader with corner wrap, build narrowing, drop surge/shockwave, and pure `#000000` center.
- **Visual QA loop catch:** First shader render exposed a 45° Voronoi corner crease and gamma-amplified center haze; fixed in `PerimeterLightShader.cs` via smooth angular `uArc` and outer reach cutoff before finalizing.

## Honest known issues
- Studio UI Light-tab controls for the new `SecondsPerRevolution`, `Direction`, `Lobes`, `Mode`, `Preset`, `DropEmphasis`, and `BuildResponse` parameters will be surfaced in Stage 5A (currently configured via `PerimeterLightOptions` and CLI).

## Deviations from the prompt
- None.

## Next stage (after you reply "continue")
- **Stage 3A: Core Engine Foundations:**
  1. Typography engine (`WordImportanceScore I ∈ [0,1]`, tiers `T0–T4`, hero-rotation, karaoke wipe masks, glyph-run splitting, variable-font weight animation, bundled OFL font pack).
  2. OKLCH Color engine (album extraction, harmony selection, role bands, gamut mapping, 900 ms palette crossfade, Palette Sampler).
  3. Shared `Motion` springs/easings + `CameraRig` + Depth planes `P0–P3` + `LookProfile` post-chain (bloom, halation, AcesLite, split-tone, vignette, 24 Hz grain, CA, blue-noise dither) + pooled `ParticleEngine` + `QualityGovernor` + `--lab` / `--contact-sheet` CLI.

## Questions
- None blocking. Ready for `"continue"` to begin Stage 3A.
