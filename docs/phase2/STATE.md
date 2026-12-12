# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: feat(stage-4b): overhaul Native Design (S11) and Money (S12) with roster migration (parent: 61b16c4, pushed to origin/phase2)
current_stage: 4C   (waiting for user "continue" after Checkpoint 4B)
completed_stages: 0, 1, 2, 3A, 3B, 3C, 3D, 4A, 4B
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
- Stage 4A (commit 61b16c4): built flagship Action Crime Thriller (S10, `9.25/9.1`, 5/5 perception PASS, `P-16` verified); 186/186 green.
- **Stage 4B (Checkpoint 4B complete):**
  - **Roster cleanup & migration (`P-17`, `P-30`):** Extracted shared 2.5D procedural map generator (`ProceduralMapRenderer.cs`), removed standalone `NativeDesignMap` & `NativeDesignNotifications` from `StyleId`, `StudioTypographyCatalog`, and scene renderers, and added `StyleIdMigration.cs` + `StyleIdMigrationJsonConverter` wired into `UserSettingsStore` (`SchemaVersion = 2`) & `SceneRegistry` (migrating saved settings, pinned styles, saved Looks, numeric ordinals, and CLI names → `StyleId.NativeDesign`).
  - **S11 Native Design (`9.16` avg / `8.9` min, 5/5 perception PASS):** ~60%-wide unified dark thread (`#26252A` incoming, `#5D75F7→#2B50DC` periwinkle outgoing, `Inter` 400/600/700, `LookProfile.Clean`), 4-level spring Z-depth (`L0`–`L3`), typing indicators (K01/K04), 68 px reaction tapbacks (K07), `"Delivered"`/`"Read"` receipts (K12), and rate-limited rich transitions (`≤ 1` original Payment Sheet K06, `1–2` original Arcade Game Cards K11, `1–2` distinct 2.5D Map Pin cards K08/K09). Zero Apple/GamePigeon branding.
  - **S12 Native Design Money (`9.18` avg / `8.9` min, 5/5 perception PASS):** ~58%-wide unified emerald dark wallet feed (`#000000`, `#2FE07A`, `#101412`, `Space Grotesk 700` + `Inter`, `LookProfile.Clean`, harmonized teal-emerald perimeter), 4-level Z-depth, cached row plans, 64 DIP geometric vector avatars (fixing CJK K09/K10), animated green `✓ Paid` badges, K06 emerald Payment Sheet, K08 `$1K MILESTONE ★`, K11 `$1,281.75` area-sparkline hero, and K12 `SETTLED ✓`.
  - Generated full final QA packs for both styles (1920×1080 & 1366×768 contact sheets, 12 full-res 1080p `--demo-v2` stills each, local 30 s 60 fps 1080p MP4 clips, `perception-notes.md`, `critique-1..2.md`).
  - Added `Stage4BNativeDesignTests.cs` (6 tests) and `Stage4BSettingsMigrationTests.cs` (2 tests); removed remaining per-frame `RadialGradientBrush` atlas churn in `BranchesSceneRenderer` & `WebSceneRenderer`.
  - Full Release build: **0 Warning(s), 0 Error(s)**. Full test suite: **180 passed, 0 failed, 0 skipped** (`Display` 19, `Media` 14, `Integration` 10, `Scenes` 137).
  - Checkpoint report: `docs/phase2/checkpoints/checkpoint-4b.md`.
- Ledger verified so far: P-04, P-05, P-07, P-08, P-09, P-10, P-11, P-12, P-13, P-14, P-15, P-16, P-17, P-21, P-22, P-25, P-26, P-27, P-28, P-29, P-30, P-32, P-33, P-34, P-35, P-36, P-37, P-41, P-43.

## Next action (exact)
1. **STOP and wait for the user to say "continue"** (Checkpoint 4B gate).
2. After "continue": begin **Stage 4C** — implement the adaptive **Mixed (`S13`)** style (`P-18`) per `PHASE2_BIBLE.md` §S13 and `PHASE2_PROMPT.md` Stage 4C, returning the roster cleanly to the final canonical 13 styles, with independent `qa-director` Visual QA, automated dwell/transition/coverage tests, and Checkpoint 4C.

## In-flight / WIP
(none)

## Open issues and decisions
- `StyleId` temporarily has 12 entries in Stage 4B after removing standalone Map/Notifications; Stage 4C adds `Mixed` to reach the final canonical 13.
- Stage 3B QA sheets (`constellation`, `visual`, `fisheye-visual`) predate the Stage 3C improvements and will be refreshed in Stage 5B full-roster QA.
- Minor non-blocking polish notes for S11/S12 are logged in `docs/phase2/checkpoints/checkpoint-4b.md`.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Release builds output to `bin/x64/Release/net10.0-windows10.0.22621.0/`.
- Always pass `--demo-v2` to `--render-frame` and `--render-video` (`--contact-sheet` enables v2 automatically, but frame/video default to v1).
- Avoid per-frame `CreateRadialGradientBrush` / `CapStyle.Round` in hot render loops to keep D2D1 hardware rendering 0-byte SHA-256 deterministic on NVIDIA RTX 5070 Ti.
- Preserve untracked user docs in root (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
- Shared contracts are frozen (see `AGENTS.md`); Stage 4B planned `Contracts.cs` changes are logged in `checkpoint-4b.md`.
