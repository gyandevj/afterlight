# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: feat(stage-3d): overhaul Branches (S7), Ship (S1), and Web (S8) (parent: c34a7be, pushed to origin/phase2)
current_stage: 4A   (not started; waiting for user "continue" after Checkpoint 3D)
completed_stages: 0, 1, 2, 3A, 3B, 3C, 3D
last_updated: 2026-12-09

## What is done (details live in docs/phase2/checkpoints/)
- Stage 0: baseline pushed to GitHub, audit written, fullscreen hang reproduced.
- Stage 1: fullscreen fix + F11/button, low-RAM tray mode.
- Stage 2: Demo Fixture v2, rotating perimeter light, drop detector.
- Stage 3A (commit 02ce6b0): 14 OFL font families + BundledFontRegistry, SeedHelper, LookProfile, OklchColorEngine, WordImportanceScorer, Motion, CameraRig, QualityGovernor, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem, PostChainRenderer/StageCompositor, Scene Lab, --contact-sheet CLI. 141/141 tests passing.
- Stage 3B (commit 2f39c8c): icon system (63 Fluent Emoji 3D PNGs, IconDictionary 180+ entries, RichIconRenderer with Fluent3D / ColorEmoji / CuteVector), StyleTransitionController (320 ms depth push), Constellation (S9), Visual (S3), Fisheye Visual (S4).
- OpenCode handoff kit (commit 960d97e): added `.opencode/` agents/commands and `scripts/phase2/downscale.ps1`.
- Verification blocker resolved (commit 391b054): fixed `NativeDesign` `LocationMap` hardware GPU determinism via offscreen `ID2D1Bitmap1` slot pool; 148/148 green.
- Stage 3C (commit c34a7be): overhauled Fisheye (S2, `9.13/8.8`), Codestyle (S5, `9.27/9.0`), and Codestyle Visual (S6, `9.13/9.0`); fixed `RichIconRenderer.cs:63` + `PerimeterLightShader.cs` smooth-min corners + contact-sheet K01–K12 labels; 160/160 green.
- **Stage 3D (Checkpoint 3D complete):**
  - Overhauled **S7 Branches** (`BranchesThemeSpec.cs`, `BranchesSceneRenderer.cs` — 6 selectable themes + Auto, smooth tapered branches `3%→0.15%`, Fraunces Italic 600 + Inter Tight 400, 5-petal spring blossoms, directional particles, 3-plane depth), **S1 Ship** (`ShipLayoutPlanner.cs`, `ShipSceneRenderer.cs` — 6 rotating Swiss-editorial archetypes, Anton + Inter Tight + Playfair Italic, P0 blurred ghost wall, dead-center drop slams), and **S8 Web** (`WebPhysicsPlanner.cs`, `WebSceneRenderer.cs` — Verlet catenary silk, 5–11 irregular spokes, off-center hubs, specular diamond dew drops, K09 lone strand, strand-aligned Instrument Serif).
  - Independent `qa-director` Visual QA Loop passed gate (avg ≥ 9.0, min ≥ 8.5, 5/5 perception tests PASS) on all 3 styles:
    - **S7 Branches:** **9.00 avg / 8.6 min** (`docs/phase2/qa/branches/critique-4.md`)
    - **S1 Ship:** **9.00 avg / 8.6 min** (`docs/phase2/qa/ship/critique-2.md`)
    - **S8 Web:** **9.03 avg / 8.8 min** (`docs/phase2/qa/web/critique-3.md`)
  - Generated full final QA packs for all 3 styles (1920×1080 & 1366×768 contact sheets, 12 full-res 1080p keyframes `after/K01..K12.png`, and local 30 s 60 fps 1080p MP4 clips `clip-K04-K06.mp4`).
  - Added `tests/Afterlight.Scenes.Tests/Stage3DStyleTests.cs` (14 tests).
  - Full Release build: **0 Warning(s), 0 Error(s)**. Full test suite: **174 passed, 0 failed, 0 skipped** (`Display` 17, `Media` 14, `Scenes` 133, `Integration` 10).
  - Checkpoint report: `docs/phase2/checkpoints/checkpoint-3d.md`.
- Ledger verified so far: P-04, P-05, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-14, P-15, P-21, P-22, P-25, P-26, P-27, P-28, P-29, P-32, P-33, P-34, P-35, P-36, P-37, P-41, P-43.

## Next action (exact)
1. **STOP and wait for the user to say "continue"** (Checkpoint 3D gate).
2. After "continue": begin **Stage 4A** — build the new flagship **Action Crime Thriller (`S10`)** style (`P-16`) per `PHASE2_BIBLE.md` and `PHASE2_PROMPT.md` with shot rotation, `FlashLimiter`, independent `qa-director` critique, automated tests, and Checkpoint 4A.

## In-flight / WIP
(none)

## Open issues and decisions
- Stage 3B QA sheets (`constellation`, `visual`, `fisheye-visual`) predate the Stage 3C `RichIconRenderer.cs:63` + `PerimeterLightShader.cs` + `FisheyeLensCore.cs` improvements and will be refreshed in Stage 5B full-roster QA.
- Minor non-blocking post-gate micro-polish items for S7/S1/S8 are logged in `docs/phase2/checkpoints/checkpoint-3d.md`.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Release builds output to `bin/x64/Release/net10.0-windows10.0.22621.0/`.
- Never call nested `context.CreateCompatibleRenderTarget(...).BeginDraw()` while `context.BeginDraw()` is open — use isolated secondary `ID2D1DeviceContext` + `ID2D1Bitmap1` (with `Target = null` after `EndDraw()` and `DrawLine` or `SetInput(0, null, true)` for `GaussianBlur`) to keep 100% SHA-256 GPU determinism on NVIDIA RTX 5070 Ti.
- Preserve untracked user docs in root (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
- Shared contracts are frozen (see `AGENTS.md`).
