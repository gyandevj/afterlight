# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: fix(rendering): eliminate NativeDesign LocationMap PushLayer GPU non-determinism (parent: 960d97e, pushed to origin/phase2)
current_stage: 3C   (not started)
completed_stages: 0, 1, 2, 3A, 3B
last_updated: 2026-12-02

## What is done (details live in docs/phase2/checkpoints/)
- Stage 0: baseline pushed to GitHub, audit written, fullscreen hang reproduced.
- Stage 1: fullscreen fix + F11/button, low-RAM tray mode.
- Stage 2: Demo Fixture v2, rotating perimeter light, drop detector.
- Stage 3A (commit 02ce6b0): 14 OFL font families + BundledFontRegistry, SeedHelper, LookProfile, OklchColorEngine, WordImportanceScorer, Motion, CameraRig, QualityGovernor, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem, PostChainRenderer/StageCompositor, Scene Lab, --contact-sheet CLI. 141/141 tests passing.
- Stage 3B (commit 2f39c8c): icon system (63 Fluent Emoji 3D PNGs, IconDictionary 180+ entries, RichIconRenderer with Fluent3D / ColorEmoji / CuteVector), StyleTransitionController (320 ms depth push), Constellation (S9), Visual (S3), Fisheye Visual (S4). Agent self-scores: Constellation 9.36, Visual 9.19, Fisheye Visual 9.28. The USER HAS NOT independently confirmed these scores.
- OpenCode handoff kit (commit 960d97e): added `.opencode/` agents/commands and `scripts/phase2/downscale.ps1`.
- Verification blocker resolved (2026-12-02):
  - Reproduced `EdgeCase7_StatelessBackwardSeek_ReducedMotion_And_PausedFreeze_AreBitExactAt1080p(styleId: NativeDesign)` failing at `AllThirteenScenesEdgeCaseTests.cs:392` (consecutive 1080p renders at `t=10.8s` differed in SHA-256).
  - Root cause: on hardware GPU (`NVIDIA GeForce RTX 5070 Ti Laptop GPU`; 0/29 flips on WARP), `VectorMapCardRenderer.RenderAttachmentCard` used `context.PushLayer(GeometricMask, null!)`, causing 1–2 interior antialiased map pixels (`(952, 476)` and `(958, 482)`) to jitter by ±1 LSB across identical frames (14/15 timestamps in `[8.2s..12.0s]`, up to 25/30 flips on static `ReducedMotion` frames).
  - Fix: replaced card `PushLayer(GeometricMask)` with a reusable integer-pixel-snapped offscreen `ID2D1Bitmap1` + secondary `ID2D1DeviceContext` slot pool (`NativeThreadCardSurfaceCache`) composited via `FillRoundedRectangle(BitmapBrush)` in `VectorMapCardRenderer.cs` / `NativeThreadSceneRenderer.cs`, skipped empty older-item `PushLayer`s, and added regression test `EdgeCase7B_NativeDesign_LocationMapCard_IsBitExactAcrossRepeatedRendersAndSeeks`.
  - Verification (`& "$env:USERPROFILE\.dotnet\dotnet.exe"`): `build Afterlight.sln -c Release --no-incremental` succeeded (0 errors, 1 pre-existing warning `CS8602` at `RichIconRenderer.cs:63:55`); full suite **148 passed, 0 failed, 0 skipped (148 total)** (`Display` 17, `Media` 14, `Scenes` 107, `Integration` 10); 15-timestamp × 10-repeat sweep confirmed 0/15 timestamps with flips; vision check passed on `docs/phase2/qa/constellation/contact-after.png` and `docs/phase2/qa/constellation/after/K05.png`.
- Ledger verified so far includes: P-10, P-11, P-25, P-27, P-28, P-29, P-32, P-34, P-35, P-37, P-41.

## Next action (exact)
1. Wait for the user to say "continue" (and decide whether to fix `RichIconRenderer.cs:63` + re-QA Stage 3B Visual/Fisheye Visual first or proceed straight to Stage 3C).
2. Then Stage 3C: Fisheye (S2), Codestyle (S5), Codestyle Visual (S6) per `PHASE2_BIBLE.md` and `PHASE2_PROMPT.md` with independent `qa-director` critique.

## In-flight / WIP
(none)

## Open issues and decisions
- `CS8602` at `src/Afterlight.Rendering/Icons/RichIconRenderer.cs:63:55`: `wicFactory.CreateFormatConverter()` should be `wf.CreateFormatConverter()`. Because `VisualSceneRenderer.WicFactory` and `FisheyeVisualSceneRenderer.WicFactory` are never assigned (`null`), `EnsurePreloaded` currently catches `NullReferenceException` on all 63 Fluent3D PNGs and silently falls back to `ColorEmoji`. Left untouched in this verification fix because changing it alters Stage 3B visuals (`Visual` and `Fisheye Visual`) and requires a full Visual QA loop.
- Stage 3B visual QA observation (from vision check): `docs/phase2/qa/constellation/after/K05.png` (45.2s drop) shows a blank black interior with no visible lyric text and a full-perimeter amber/magenta/violet edge glow; `contact-after.png` shows lyrics on 11/12 cells with some tight star-to-word overlap on dense phrases (e.g., "through"/"Times"). Stage 3B self-scores remain unverified by the user.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Release builds output to `bin/x64/Release/net10.0-windows10.0.22621.0/`.
- Preserve untracked user docs in root (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
- Shared contracts are frozen (see `AGENTS.md`).
