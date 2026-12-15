# Changelog

## [0.2.0 — Phase 2 Complete (Stages 0–6)] - 2026-12-14
### Added
- **Showcase & Release Packaging (`P-42`, Stage 6):** Added reproducible showreel & gallery pipeline (`scripts/phase2/build-showreel.ps1`) generating the 45 s `1080p60` showreel (`docs/showreel/afterlight-showreel.mp4`), 3 `720p60` README Release clips, `docs/screenshots/style-gallery-grid.png` (all 13 canonical styles), and `docs/screenshots/social-preview.png` (`1280×640`). Stamped `v0.2.0` assembly/file versions in `Directory.Build.props` and verified self-contained `Afterlight-Portable-win-x64.zip` + `Afterlight-Setup-win-x64.exe` via clean-room isolated-profile smoke testing (`209/209` tests green).
- **Flagship S10 Action Crime Thriller (`P-16`):** 3-layer tactical noir title sequence with 8 rotating shots, drop freeze-frame slam, and `FlashLimiter` safety (`9.25` avg / `9.1` min QA).
- **S13 Mixed Adaptive Multi-Style Choreographer (`P-18`):** Deterministic song-seeded director orchestrating all 6 core styles (plus optional Action Crime Thriller on drops) with 6–20 s dwell, 5 zero-collision transitions (`SharedElementMorph`, `DepthPush`, `ZoomThrough`, `150 ms GlitchCut`, `CalmFade`), live `LookProfile` interpolation, and per-section perimeter palette morphing (`9.16` avg / `9.0` min QA).
- **Lumn/Verci Studio UI Redesign (`P-19`, `P-38`, `P-39`, `P-40`):** Single `Themes/Tokens.xaml` dark glass system, full Part III U3 custom component library + `--gallery` Component Gallery, 1280×720 DIP Studio window (`1366×768 @ 100%`, `1920×1080 @ 150%`, `< 1040 DIP` smoked-glass slide-over drawer), 13 untruncated StyleCards with 12 fps round-robin visible-only preview budget, 6-tab Inspector (`Style · Type · Color · Light · Screens · Looks` with persisted JSON Looks), pure Direct2D auto-hiding Fullscreen HUD (`2.5 s` + 3 s Esc hint), and restyled 260 px glass Tray Flyout (`↑↓Enter/Esc`).
- **Section 3.5 Full-Roster Verification (`P-01..P-03`, `P-23`, `P-31`):** Added `Stage5BSection35Tests` covering type tiers, 3-album OKLCH palette matrix, 13-style anti-monotony & 0-pixel backward-seek determinism, rendered-pixel WCAG flash safety, ±50 ms sync accuracy, and 1080p performance (`4.81–9.94 ms` avg across all 13 styles); refreshed Stage 3B QA sheets and regenerated `docs/screenshots/`, `README.md`, `docs/ARCHITECTURE.md`, and `docs/STYLES.md`.

### Changed
- **Native Design Roster Consolidation (`P-17`, `P-30`):** Extracted shared `ProceduralMapRenderer.cs`, removed standalone `NativeDesignMap` and `NativeDesignNotifications` to reach the final canonical **13-style** roster, added `StyleIdMigration` (`UserSettingsStore` SchemaVersion 2) migrating legacy settings/pins/Looks/CLI names to `NativeDesign`, and overhauled **S11 Native Design** (`9.16 / 8.9`) and **S12 Native Design Money** (`9.18 / 8.9`).
- **Overhauled Core Styles (`P-05`, `P-10..P-15`):** Overhauled S1 Ship (`9.00/8.6`), S2 Fisheye (`9.13/8.8`), S3 Visual + S4 Fisheye Visual (63 bundled MIT Fluent Emoji 3D PNGs + 180+ lexicon + 3 icon styles), S5 Codestyle (`9.27/9.0`, 10 templates), S6 Codestyle Visual (`9.13/9.0`), S7 Branches (`9.00/8.6`, 6 mystical themes), S8 Web (`9.03/8.8`, Verlet silk), and S9 Constellation (dusty-rose fairy aura + afterglow trails).

### Fixed
- **Concurrent Direct2D1/D3D11 Thread Safety:** Added `GpuRenderDevice.RenderSyncRoot` serialization across `GpuRenderDevice`, `StageCompositor`, `OffscreenRenderTarget`, and `StageOutputSurface` (with regression test `SharedGpu_ConcurrentStudioAndStageRendering_IsThreadSafe`) to prevent `0xC0000005` races when WPF Studio previews and `MultiMonitorStageHost` overlays render concurrently.
- **Smoke-Launch Shutdown & GPU Test Serialization:** Captured Studio window bounds prior to `wpfApp.Shutdown()` in `Program.ExecuteSmokeLaunch`, and serialized intra-assembly GPU tests in `Afterlight.Scenes.Tests` with WARP-aware CI ceilings.
- **Hardware GPU Determinism:** Eliminated D2D1 per-frame `CreateRadialGradientBrush`, `CapStyle.Round`, and stroked `PathGeometry` tessellation jitter across `Branches`, `Web`, and `NativeDesign` for 0-byte SHA-256 backward-seek determinism across all 13 styles.

---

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
