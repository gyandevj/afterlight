# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: feat(stage-5a): redesign Studio UI, Component Gallery, D2D Fullscreen HUD, and glass Tray flyout (parent: a19810a, pushed to origin/phase2)
current_stage: 5B   (waiting for user "continue" after Checkpoint 5A)
completed_stages: 0, 1, 2, 3A, 3B, 3C, 3D, 4A, 4B, 4C, 5A
last_updated: 2026-12-14

## What is done (details live in docs/phase2/checkpoints/)
- Stage 0: baseline pushed to GitHub, audit written, fullscreen hang reproduced.
- Stage 1: fullscreen fix + F11/button, low-RAM tray mode.
- Stage 2: Demo Fixture v2, rotating perimeter light, drop detector.
- Stage 3A (commit 02ce6b0): 14 OFL font families + BundledFontRegistry, SeedHelper, LookProfile, OklchColorEngine, WordImportanceScorer, Motion, CameraRig, QualityGovernor, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem, PostChainRenderer/StageCompositor, Scene Lab, --contact-sheet CLI. 141/141 tests passing.
- Stage 3B (commit 2f39c8c): icon system (63 Fluent Emoji 3D PNGs, IconDictionary 180+ entries, RichIconRenderer with Fluent3D / ColorEmoji / CuteVector), StyleTransitionController (320 ms depth push), Constellation (S9), Visual (S3), Fisheye Visual (S4).
- OpenCode handoff kit (commit 960d97e): added `.opencode/` agents/commands and `scripts/phase2/downscale.ps1`.
- Verification blocker resolved (commit 391b054): fixed `NativeDesign` `LocationMap` hardware GPU determinism via offscreen `ID2D1Bitmap1` slot pool; 148/148 green.
- Stage 3C (commit c34a7be): overhauled Fisheye (S2, `9.13/8.8`), Codestyle (S5, `9.27/9.0`), and Codestyle Visual (S6, `9.13/9.0`); fixed `RichIconRenderer.cs:63` + `PerimeterLightShader.cs` smooth-min corners + contact-sheet K01–K12 labels; 160/160 green.
- Stage 3D (commit f55be0c): overhauled Branches (S7, `9.00/8.6`), Ship (S1, `9.00/8.6`), and Web (S8, `9.03/8.8`); 174/174 green.
- Stage 4A (commit 61b16c4): built flagship Action Crime Thriller (S10, `9.25/9.1`, 5/5 perception PASS, `P-16` verified); 186/186 green.
- Stage 4B (commit c7b17e9): extracted shared `ProceduralMapRenderer.cs`, removed standalone `NativeDesignMap` & `NativeDesignNotifications` with full `StyleIdMigration` (`UserSettingsStore` SchemaVersion=2), overhauled Native Design (S11, `9.16/8.9`, 5/5 PASS) and Native Design Money (S12, `9.18/8.9`, 5/5 PASS); `P-17` & `P-30` verified; 180/180 green.
- Stage 4C (commit a19810a): implemented adaptive Mixed (`S13`, `9.16/9.0`, 5/5 perception PASS, `P-18` verified), completing the final canonical **13-style** roster; 196/196 green.
- **Stage 5A (Checkpoint 5A complete — Studio UI Redesign, `P-19`, `P-38`, `P-39`, `P-40` verified):**
  - **Tokens & Custom Controls:** Added `Themes/Tokens.xaml`, upgraded `StudioTheme.cs` (pre-rendered 160×96 `AmbientSpillCanvas`, zero live `BlurEffect`, frozen brushes, bundled `Inter`/`Instrument Serif`/`JetBrains Mono`), built full U3 custom control library (`StudioControls.cs`) and `--gallery` `ComponentGalleryWindow`.
  - **StudioWindow & 6-Tab Inspector:** Redesigned `StudioWindow.cs` to the Part III 1280×720 DIP layout (48 px Top Bar, 16:9 live Preview Stage with 320 ms crossfade + Toast, 13 untruncated StyleCards updating round-robin at 12 fps and released on close, 340 px 6-tab glass Inspector collapsing to a smoked-glass slide-over drawer `< 1040 DIP`, 64 px Now Playing footer), wired full U4 tabs in `StudioInspectorFactory.cs`, `StudioViewModel.Stage5A.cs`, and `SavedLookPreset` persistence/JSON export-import in `UserSettingsStore.cs`.
  - **D2D Fullscreen HUD & Glass Tray Flyout:** Upgraded `DirectCompositionOutputSurface.DrawImmersiveHudBar` (pure Direct2D glass bottom HUD bar, 2.5 s auto-hide + cursor hide + 3.0 s one-time Esc hint), built `TrayFlyoutWindow.cs` (260 px glass flyout, `↑↓Enter/Esc` navigation, pulsing status dot) wired into `SystemTrayService` & `StudioHostBridge`.
  - **Visual QA Pack (`docs/phase2/qa/studio/`):** Captured & visually verified Component Gallery (100% & 150%), all 6 Inspector tabs at 1366×768@100% and 1920×1080@150%, compact 960×600 drawer, Tray Flyout, Direct2D Fullscreen HUD, and local 18 s 1080p walkthrough MP4 (`studio-walkthrough.mp4`). Fixed 5 visual polish items on inspection.
  - Added `Stage5AStudioRedesignTests.cs` (4 tests).
  - Full Release build: **0 Warning(s), 0 Error(s)**. Full test suite: **200 passed, 0 failed, 0 skipped** (`Display` 19, `Media` 14, `Integration` 14, `Scenes` 153).
  - Checkpoint report: `docs/phase2/checkpoints/checkpoint-5a.md`.
- Ledger verified so far: P-04, P-05, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-14, P-15, P-16, P-17, P-18, P-19, P-21, P-22, P-25, P-26, P-27, P-28, P-29, P-30, P-32, P-33, P-34, P-35, P-36, P-37, P-38, P-39, P-40, P-41, P-43.

## Next action (exact)
1. **STOP and wait for the user to say "continue"** (Checkpoint 5A gate).
2. After "continue": begin **Stage 5B — Final Verification** (`P-01..P-03`, `P-23`, `P-31`): add/verify Section 3.5 automated tests (anti-monotony, type tiers, palette matrix across all 13 styles), refresh Stage 3B QA sheets (`constellation`, `visual`, `fisheye-visual`), verify full test suite green, regenerate `docs/screenshots/`, and update `ARCHITECTURE.md`, `STYLES.md`, `CHANGELOG.md`, and `README.md`.

## In-flight / WIP
(none)

## Open issues and decisions
- Stage 3B QA sheets (`constellation`, `visual`, `fisheye-visual`) will be refreshed in Stage 5B full-roster verification.
- Run `dotnet test Afterlight.sln -c Release --no-build -m:1` to avoid concurrent D3D11/WPF contention between `Scenes.Tests` and `Integration.Tests` on the same GPU.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Release builds output to `bin/x64/Release/net10.0-windows10.0.22621.0/`.
- Always pass `--demo-v2` to `--render-frame` and `--render-video` (`--contact-sheet` enables v2 automatically, but frame/video default to v1).
- Use `Start-Process -Wait -PassThru -NoNewWindow` when invoking `Afterlight.exe` from PowerShell (WinExe does not block by default).
- Preserve untracked user docs in root (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
- Shared contracts are frozen (see `AGENTS.md`).
