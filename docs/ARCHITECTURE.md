# Afterlight Architecture (v0.2.0 — Phase 2)

## Solution Layout

| Project | Role |
|---|---|
| `src/Afterlight.Core` | Pure domain contracts (`StyleId` 13 canonical styles, `SceneFrameState`, `LyricDocument`, `PalettePreset`, `LookProfile`), deterministic RNG (`SeedHelper`, `DeterministicRng`), `DemoFixture` & 135 s `DemoFixtureV2`, `MotionMath` springs/easings, `CameraRig`, `WordImportanceScorer` (`T0–T4`), `OklchColorEngine`, `FlashLimiter`, `QualityGovernor`, `StyleIdMigration`. |
| `src/Afterlight.Rendering` | Native D3D11 + Direct2D 1 + DirectWrite + DXGI rendering engine: `GpuRenderDevice` (`ID3D11Multithread` + WARP fallback), `StageCompositor`, `PostChainRenderer` (HLSL bloom/halation/AcesLite/split-tone/vignette/24 Hz grain/CA/IGN dither), `PerimeterLightShader` + `PerimeterLightRenderer` (HLSL SDF orbiting edge light + smooth-min corners + D2D fallback), `BundledFontRegistry` (15 OFL fonts / 14 families), `TextLayoutCache`, `KineticWordChoreographer`, `DepthPlaneCompositor`, `ParticleSystem`, `IconDictionary` + `RichIconRenderer` (63 MIT Fluent Emoji 3D PNGs + ColorEmoji + CuteVector), `ProceduralMapRenderer`, `StyleTransitionController`, and all 13 `ISceneRenderer` implementations. |
| `src/Afterlight.Media` | Windows `GSMTC` session discovery (`WindowsMediaSessionService`), drift-free `MediaClock`, `LyricResolver` (Enhanced LRC / TTML + public LRCLIB API with edition matching & caching), `WasapiLoopbackAnalyzer` + `LoopbackSignalProcessor` (multi-band IIR build/drop detector + no-audio fallback), `ArtworkPaletteExtractor`, `DemoAudioController`. |
| `src/Afterlight.Display` | Hardware-stable monitor topology (`WindowsDisplayEnumerator`, EDID/device path `StableId`), `DisplayRoutingController` (`1 ↔ 3` docking & undock fallback), `StudioWindowPlacementPolicy` (mixed-DPI clamping & offscreen rescue), `UserSettingsStore` (atomic `%LOCALAPPDATA%\Afterlight\` JSON store, SchemaVersion 2 with automatic legacy style migration + `SavedLookPreset` persistence). |
| `src/Afterlight.Studio` | WPF dark-glass Studio UI (`Themes/Tokens.xaml`, `StudioTheme`, `StudioControls` U3 library, `StudioWindow` 1280×720 DIP layout + compact drawer, `StudioInspectorFactory` 6 tabs, `TrayFlyoutWindow` 260 px glass flyout, `ComponentGalleryWindow` `--gallery`, `SceneLabWindow` `--lab`, `Direct2DPreviewRenderer` with 12 fps round-robin card budget and full teardown on close). |
| `src/Afterlight.Host` | Runtime coordinator (`AfterlightApplicationHost`, `StudioHostBridge`), per-monitor `DirectCompositionOutputSurface` (transparent click-through overlay + `#000000` Fullscreen + pure Direct2D `DrawImmersiveHudBar` auto-hiding HUD), `MultiMonitorStageHost`, `SystemTrayService`, `GlobalShortcutService`, `PowerAndSessionGuard`, `IdleStageController`, `SingleInstanceCoordinator`. |
| `src/Afterlight.App` | WinExe entry point (`Program.cs`): interactive desktop app, `--tray`, `--lab`, `--gallery`, `--capture-studio-qa`, `--render-frame`, `--render-video`, `--contact-sheet`, `--smoke-stage`, `--smoke-launch`. |
| `src/Afterlight.Installer` | Zero-UAC per-user Windows installer & uninstaller (`Afterlight-Setup-win-x64.exe`). |

---

## Rendering & Composition Pipeline

```
LyricDocument + MediaClock + AudioFrameMetrics (Loopback or Demo v2)
        │
        ▼
  SceneFrameState (seeded, stateless, OKLCH Palette + QualityTier + FlashSafety)
        │
        ▼
  StageCompositor.RenderFrame()
   ├── 1. Scene Pass (ID2D1Bitmap1 offscreen target)
   │      └── Active ISceneRenderer (or MixedSceneRenderer + IDynamicLookSceneRenderer)
   │          ├── BundledFontRegistry + TextLayoutCache (grayscale AA, ±8% scale reuse)
   │          ├── WordImportanceScorer (T0–T4) + KineticWordChoreographer
   │          ├── MotionMath + CameraRig + ParticleSystem + RichIconRenderer
   │          └── OklchColorEngine (gamut-mapped role bands, ≥ 7:1 contrast)
   ├── 2. HLSL PostChainRenderer (driven by LookProfile; lerped live in Mixed)
   │      └── BrightPass → 2-pass Bloom → Halation → AcesLite ToneMap →
   │          SplitTone → Vignette → 24 Hz Grain → Chromatic Aberration → IGN Dither
   ├── 3. HLSL SDF PerimeterLightRenderer (or dynamic per-section palette in Mixed)
   │      └── sdRoundBox + smooth-min corners + 1–6 orbiting lobes + Drop/Build surge
   └── 4. (ImmersiveFullscreen only) Pure Direct2D DrawImmersiveHudBar (2.5 s auto-hide)
        │
        ▼
  DirectComposition SwapChain (Premultiplied Alpha) / Offscreen PNG / H.264 MP4
```

## Determinism, Safety & Memory Invariants
- **Stateless Determinism:** All motion, particles, layouts, and style choreography are pure functions of `(songSeed, phraseSeed, timeSeconds)`. All 13 styles pass 0-pixel backward-seek determinism tests on D2D1 hardware GPU.
- **Photosensitivity Guard:** `FlashLimiter` caps large-area flashes to `≤ 3 Hz`; `ReduceFlashing` eliminates large-area luminance flashes (`0/s` verified by pixel luminance analyzer).
- **Low-RAM Tray Residency:** Closing `StudioWindow` disposes/nulls all WPF thumbnails, preview targets, and visual trees, trimming working set to `~40–56 MB` while live DirectComposition overlays continue uninterrupted.
