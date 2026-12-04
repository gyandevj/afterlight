# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: feat(stage-3c): overhaul Fisheye (S2), Codestyle (S5), and Codestyle Visual (S6) (parent: 391b054, pushed to origin/phase2)
current_stage: 3D   (not started; waiting for user "continue" after Checkpoint 3C)
completed_stages: 0, 1, 2, 3A, 3B, 3C
last_updated: 2026-12-03

## What is done (details live in docs/phase2/checkpoints/)
- Stage 0: baseline pushed to GitHub, audit written, fullscreen hang reproduced.
- Stage 1: fullscreen fix + F11/button, low-RAM tray mode.
- Stage 2: Demo Fixture v2, rotating perimeter light, drop detector.
- Stage 3A (commit 02ce6b0): 14 OFL font families + BundledFontRegistry, SeedHelper, LookProfile, OklchColorEngine, WordImportanceScorer, Motion, CameraRig, QualityGovernor, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem, PostChainRenderer/StageCompositor, Scene Lab, --contact-sheet CLI. 141/141 tests passing.
- Stage 3B (commit 2f39c8c): icon system (63 Fluent Emoji 3D PNGs, IconDictionary 180+ entries, RichIconRenderer with Fluent3D / ColorEmoji / CuteVector), StyleTransitionController (320 ms depth push), Constellation (S9), Visual (S3), Fisheye Visual (S4).
- OpenCode handoff kit (commit 960d97e): added `.opencode/` agents/commands and `scripts/phase2/downscale.ps1`.
- Verification blocker resolved (commit 391b054): fixed `NativeDesign` `LocationMap` hardware GPU determinism via offscreen `ID2D1Bitmap1` slot pool; 148/148 green.
- **Stage 3C (Checkpoint 3C complete):**
  - Overhauled **S2 Fisheye** (`FisheyeLensCore.cs`, `FisheyeSceneRenderer.cs`), **S5 Codestyle** (`CodestyleTemplatePlanner.cs`, `CodestyleSceneRenderer.cs`), and **S6 Codestyle Visual** (`CodestyleVisualSceneRenderer.cs`).
  - Fixed pre-existing `CS8602` bug in `RichIconRenderer.cs:63` (`wicFactory` → `wf`, restoring real MIT Fluent Emoji 3D PNG preloading), fixed `PerimeterLightShader.cs` smooth-min corners + proportional border depth + orbiting lobes, and added `K01 (4s)`–`K12 (130s)` contact-sheet labels in `Program.cs`.
  - Independent `qa-director` Visual QA Loop passed gate (avg ≥ 9.0, min ≥ 8.5, 5/5 perception tests PASS) on all 3 styles at Iteration 4:
    - **S2 Fisheye:** **9.13 avg / 8.8 min** (`docs/phase2/qa/fisheye/critique-4.md`)
    - **S5 Codestyle:** **9.27 avg / 9.0 min** (`docs/phase2/qa/codestyle/critique-4.md`)
    - **S6 Codestyle Visual:** **9.13 avg / 9.0 min** (`docs/phase2/qa/codestyle-visual/critique-4.md`)
  - Generated full final QA packs for all 3 styles (1920×1080 & 1366×768 contact sheets, 12 full-res 1080p keyframes `after/K01..K12.png`, and local 30 s 60 fps 1080p MP4 clips `clip-K04-K06.mp4`).
  - Added `tests/Afterlight.Scenes.Tests/Stage3CStyleTests.cs` (12 tests).
  - Full Release build (`--no-incremental`): **0 Warning(s), 0 Error(s)**. Full test suite: **160 passed, 0 failed, 0 skipped** (`Display` 17, `Media` 14, `Scenes` 119, `Integration` 10).
  - Checkpoint report: `docs/phase2/checkpoints/checkpoint-3c.md`.
- Ledger verified so far: P-04, P-05, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-21, P-22, P-25, P-26, P-27, P-28, P-29, P-32, P-33, P-34, P-35, P-36, P-37, P-41, P-43.

## Next action (exact)
1. **STOP and wait for the user to say "continue"** (Checkpoint 3C gate).
2. After "continue": begin **Stage 3D** — overhaul Branches (`S7`), Ship (`S1`), and Web (`S8`) per `PHASE2_BIBLE.md` and `PHASE2_PROMPT.md` with independent `qa-director` critique, automated tests, and Checkpoint 3D.

## In-flight / WIP
(none)

## Open issues and decisions
- Stage 3B QA sheets (`constellation`, `visual`, `fisheye-visual`) predate the `RichIconRenderer.cs:63` + `PerimeterLightShader.cs` + `FisheyeLensCore.cs` improvements and will be refreshed in Stage 5B full-roster QA unless the user asks to refresh them before Stage 3D.
- Minor non-blocking post-gate micro-polish items for S2/S5/S6 are logged in `docs/phase2/checkpoints/checkpoint-3c.md` and each style's `critique-4.md`.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Release builds output to `bin/x64/Release/net10.0-windows10.0.22621.0/`.
- Never call nested `context.CreateCompatibleRenderTarget(...).BeginDraw()` while `context.BeginDraw()` is open — use an isolated secondary `ID2D1DeviceContext` + `ID2D1Bitmap1` for hardware `GaussianBlur` to keep 100% SHA-256 GPU determinism on NVIDIA RTX 5070 Ti.
- Preserve untracked user docs in root (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
- Shared contracts are frozen (see `AGENTS.md`).
