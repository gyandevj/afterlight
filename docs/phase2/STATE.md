# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: feat(stage-4a): implement flagship Action Crime Thriller (S10) and FlashLimiter safety (parent: f55be0c, pushed to origin/phase2)
current_stage: 4B   (waiting for user "continue" after Checkpoint 4A)
completed_stages: 0, 1, 2, 3A, 3B, 3C, 3D, 4A
last_updated: 2026-12-12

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
- **Stage 4A (Checkpoint 4A complete):**
  - Built new 10× flagship **S10 Action Crime Thriller** (`ActionCrimeThrillerShotPlanner.cs`, `ActionCrimeThrillerSceneRenderer.cs`, registered in `Contracts.cs`, `LookProfile.cs`, `SceneRegistry.cs`, `StudioTypographyCatalog.cs`): 3 cinema visual layers (noir volumetric spotlight + dossier grid + dust + scanlines; 8 deterministic non-repeating shots including `TargetLock`, `EvidenceBoard`, `SurveillanceFeed`, `CaseFileStamp`, `TimelineScrub`, `CoordinatesPing`, `HeatSignature`, `RedactionReveal`; condensed `Anton`/`Bebas Neue` + `Inter Tight` 600 + `JetBrains Mono` HUD/SMPTE), ~80 ms drop freeze-frame slam, `FlashLimiter` ≤ 3 Hz + `ReduceFlashing` safety, zero weapons/gore.
  - Independent `qa-director` Visual QA Loop passed dual-resolution gate (1920×1080 & 1366×768): **`9.25` avg / `9.1` min, 5/5 Perception Tests PASS** (`docs/phase2/qa/action-crime-thriller/critique-5.md`).
  - Generated full final QA pack: `contact-after.png` (1920×1080), `contact-after-1366x768.png` (1366×768), 12 full-res 1080p `--demo-v2` stills (`after/K01..K12.png`), local 30 s 60 fps 1080p `--demo-v2` MP4 (`clip-K04-K06.mp4`, 55.59 MiB), `perception-notes.md`, and `critique-1..5.md`.
  - Fixed `BranchesSceneRenderer.DrawBlurredBranchPlane` cross-context `GaussianBlur` GPU cache flake with zero-allocation bit-exact soft-focus bokeh strokes directly on the active device context.
  - Added `tests/Afterlight.Scenes.Tests/Stage4AActionCrimeThrillerTests.cs` (5 tests).
  - Full Release build: **0 Warning(s), 0 Error(s)**. Full test suite: **186 passed, 0 failed, 0 skipped** (`Display` 17, `Media` 14, `Integration` 10, `Scenes` 145).
  - Checkpoint report: `docs/phase2/checkpoints/checkpoint-4a.md`.
- Ledger verified so far: P-04, P-05, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-14, P-15, P-16, P-21, P-22, P-25, P-26, P-27, P-28, P-29, P-32, P-33, P-34, P-35, P-36, P-37, P-41, P-43.

## Next action (exact)
1. **STOP and wait for the user to say "continue"** (Checkpoint 4A gate).
2. After "continue": begin **Stage 4B** — overhaul **Native Design (`S11`)** + **Native Design Money (`S12`)** (`P-17`, `P-30`), remove standalone `NativeDesignMap` & `NativeDesignNotifications` with settings/looks migration, pass independent `qa-director` visual QA, add automated tests, and stop at Checkpoint 4B.

## In-flight / WIP
(none)

## Open issues and decisions
- `StyleId` temporarily has 14 entries in Stage 4A until Stage 4B removes standalone `NativeDesignMap`/`NativeDesignNotifications` and Stage 4C adds `Mixed` (returning cleanly to 13).
- Stage 3B QA sheets (`constellation`, `visual`, `fisheye-visual`) predate the Stage 3C `RichIconRenderer.cs:63` + `PerimeterLightShader.cs` + `FisheyeLensCore.cs` improvements and will be refreshed in Stage 5B full-roster QA.
- Minor non-blocking post-gate polish notes for S10 are logged in `docs/phase2/checkpoints/checkpoint-4a.md`.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Release builds output to `bin/x64/Release/net10.0-windows10.0.22621.0/`.
- Always pass `--demo-v2` to `--render-frame` and `--render-video` (`--contact-sheet` enables v2 automatically, but frame/video default to v1).
- Never use cross-context `ID2D1DeviceContext` + `GaussianBlur` for soft-focus layers when multi-pass soft strokes on the active context achieve the same bokeh — it guarantees 100% SHA-256 GPU determinism on NVIDIA RTX 5070 Ti with zero per-frame allocations.
- Preserve untracked user docs in root (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
- Shared contracts are frozen (see `AGENTS.md`); Stage 4A additive `ActionCrimeThriller` entries are logged in `checkpoint-4a.md`.
