# Changelog

## [Phase 2 - Stage 3A] - 2026-11-29
### Added
- **Bundled OFL Font Pack (`P-28`):** Bundled 15 OFL font files (14 families) in `Assets/Fonts/`, loaded via `IDWriteFactory5` in `BundledFontRegistry.cs`, and recorded in `THIRD_PARTY_NOTICES.md`.
- **Typography & Color Foundations (`P-02`, `P-03`, `P-35`):** Implemented `WordImportanceScorer.cs` (`T0–T4`, stopword cap, hero rotation), `StyleFontPairings.cs`, `KineticWordChoreographer.cs` (karaoke wipe via `PushLayer`, ±8% scale bucketing), and `OklchColorEngine.cs` (gamut mapping, role bands, 900 ms crossfade, ≥ 7:1 contrast).
- **Motion, Camera, Depth, Particles & Post-Chain (`P-25`, `P-27`, `P-32`, `P-34`):** Implemented `MotionMath` springs/easings, `CameraRig`, `DepthPlaneCompositor` (`P0–P3` + DoF), `ParticleSystem` (pooled, deterministic), `LookProfile`, `PostChainRenderer` (bright-pass, downsampled bloom, AcesLite, halation, split-tone, vignette, 24 Hz grain, CA, IGN dither), and `QualityGovernor`.
- **Diagnostics & CLI:** Added `FoundationsShowcaseRenderer`, `PaletteSamplerRenderer`, `SceneLabWindow` (`--lab`), and `--contact-sheet` / `--out` / `--look` / `--no-tonemap`.
- **Tests:** Added `FoundationsEngineTests` (`141/141` passing).

## [Phase 2 - Stage 2] - 2026-11-29
### Added
- **Demo Fixture v2 (`P-33`):** Added 135 s showcase song (`DemoFixtureV2.cs`) with authored audio/build/drop curve (Drop 1 @ 45.0 s, Drop 2 @ 101.0 s), >=14-word dense line, 1-word lines, >=3 hook repeats, parenthetical backing vocals, sustained words >=1.2 s, place names, emoji nouns, literal emoji, non-Latin script, and 3 album-cover palette fixtures (`sunset`, `teal`, `mono`) via `--demo-v2` and `--palette`.
- **HLSL SDF Perimeter Light (`P-04`, `P-21`, `P-36`):** Implemented `PerimeterLightShader.cs` (D3D11 HLSL pixel shader with `sdRoundBox`, smooth angular/arc-length parameterization, 1–6 lobes, 3–60 s/rev default 12 s, CW/CCW, 6 modes, 7 presets, 4 additive glow layers + corner flares + fbm shimmer, AcesLite tone-map + IGN dither, D2D fallback) and `PerimeterArcMath.cs`.
- **Build & Drop Detector (`P-09`, `P-26`):** Upgraded `LoopbackSignalProcessor` with multi-band IIR splitting, short/long energy ratio `R`, build detection, sub-bass flux drop detection (30 ms attack, 450 ms release, 1.5 s cooldown, 0–200% DropEmphasis), and `InferNoAudioFallback`; added `FlashLimiter.cs` and extended `SceneFrameState`.
- **Tests:** Added `DropDetectorTests` and `PerimeterLightMathAndShaderTests` (`137/137` passing).

## [Phase 2 - Stage 1] - 2026-11-29
### Fixed
- **Fullscreen stability (`P-07`, `P-22`):** Enabled `ID3D11Multithread.SetMultithreadProtected(true)` in `GpuRenderDevice`, aligned DirectComposition swapchain `AlphaMode.Premultiplied`, added `WM_ERASEBKGND`/`WM_PAINT`/`WM_SETCURSOR` handling and 2.5 s HUD auto-hide in `DirectCompositionOutputSurface`, and decoupled `MultiMonitorStageHost` surface disposal from the render lock (`_renderGate`).
- **One-click Fullscreen:** Added `Fullscreen` pill button next to `Show lyrics` in `StudioWindow` plus `F11` and `Esc` shortcuts.
- **Low-RAM tray (`P-08`):** Closing `StudioWindow` now unloads the WPF tree, clears thumbnails and offscreen render targets, trims working set (`39.9–56.3 MB` WS in tray), and lazily recreates `StudioWindow` on reopen; added `--tray` CLI flag and `StartMinimizedInTray` setting.
- **GPU idle/preview load (`P-U01`):** Capped Studio preview render target to `1280×720` at `30 fps` (`5 fps` when paused), skipping renders when minimized/hidden.
- **Tests:** Added `Stage1C_FullscreenEnterAndExit_WithActiveRenderLoop_CompletesWithin250Ms` and `Stage1C_MixedDpiAndSurfaceMode_RenderSanity` (`129/129` passing).
