# Phase 2 STATE (living resume file)

status: AWAITING_USER_CONTINUE
branch: phase2
last_commit: feat(stage-6): showcase assets, v0.2.0 release build, clean-room verification, and GPU sync fix (parent: 7590ada, pushed to origin/phase2)
current_stage: 6   (Checkpoint 6 complete — waiting for explicit user approval to merge phase2 -> main, tag v0.2.0, and publish GitHub Release)
completed_stages: 0, 1, 2, 3A, 3B, 3C, 3D, 4A, 4B, 4C, 5A, 5B, 6 (pre-release)
last_updated: 2026-12-14

## What is done (details live in docs/phase2/checkpoints/)
- Stage 0–5B (commits through `7590ada`): Full Phase 2 visual & architectural overhaul — 13 canonical lyric styles (all dual-res Visual QA verified `≥ 9.0` avg / `≥ 8.5` min), HLSL SDF orbiting perimeter light + drop detector, Lumn/Verci dark-glass Studio + Fullscreen auto-hide HUD + low-RAM tray (`~40–56 MB`), Section 3.5 verification suite, refreshed screenshots & docs.
- **Stage 6 (Checkpoint 6 complete — Showcase & Pre-Release Verification, `P-42` verified):**
  - Produced all Bible R1 showcase assets directly from the live `Afterlight.exe` CLI via `scripts/phase2/build-showreel.ps1` and visually inspected every output:
    - `docs/showreel/afterlight-showreel.mp4` (45.00 s, 1920×1080 @ 60 fps, 9.73 MB — gitignored Release asset)
    - 3× 720p60 README Release clips in `docs/showreel/` (`0.83 MB`, `0.46 MB`, `0.29 MB` — gitignored Release assets)
    - `docs/screenshots/style-gallery-grid.png` (all 13 canonical styles + centered 16:9 `S13 Mixed`, embedded in `README.md`)
    - `docs/screenshots/social-preview.png` (exact `1280×640` GitHub Social Preview)
  - Set `<Version>0.2.0</Version>` in `Directory.Build.props`, added `*.mp4` / `docs/showreel/**/*.mp4` to `.gitignore`, and ran `scripts/build-release.ps1` end-to-end:
    - Build: **`0 Warning(s), 0 Error(s)`** (`FileVersion: 0.2.0.0`)
    - Tests: **`209 passed, 0 failed, 0 skipped`** (`Display` 19, `Media` 14, `Scenes` 161, `Integration` 15)
    - Artifacts in `dist/`: `Afterlight-Portable-win-x64.zip` (`70.93 MB`), `Afterlight-Setup-win-x64.exe` (`166.47 MB`), `DEPENDENCY_HASHES.txt`, `SHA256SUMS.txt`.
    - Clean-room friend-machine smoke test PASS (`cleanFirstLaunch=True`, `avgMs=2.26`, `60 fps`, `overlayPreservedFocus=True`, strict `%LOCALAPPDATA%` isolation).
  - Caught & fixed 2 real bugs during clean-room verification + CI hardening:
    - `GpuRenderDevice.RenderSyncRoot` serialization across `GpuRenderDevice`, `StageCompositor`, `OffscreenRenderTarget`, and `StageOutputSurface` (fixing `0xC0000005` concurrent D2D1 access between Studio UI & `MultiMonitorStageHost`) + regression test `SharedGpu_ConcurrentStudioAndStageRendering_IsThreadSafe`.
    - `Program.ExecuteSmokeLaunch`: captured `studioWidthDip`/`studioHeightDip` prior to `wpfApp.Shutdown()`.
    - `Afterlight.Scenes.Tests/AssemblyInfo.cs`: serialized intra-assembly GPU tests + WARP-aware CI frame-time ceilings.
  - Drafted release notes: `docs/phase2/RELEASE_NOTES_v0.2.0.md`.
  - Checkpoint report: `docs/phase2/checkpoints/checkpoint-6.md`.
- Ledger status: ALL items `P-01..P-43` & `P-U01` verified except final user-approved `main` merge & GitHub Release (`P-20`, `P-06`).

## Next action (exact)
1. **STOP and wait for explicit user approval** at Checkpoint 6 (never touch `main` until user approves).
2. After user approves release:
   - Merge `phase2` into `main` (`git checkout main && git merge --no-ff phase2`), tag `v0.2.0`, push `main` and `v0.2.0`.
   - Create GitHub Release `v0.2.0` (`gh release create v0.2.0 --title "Afterlight v0.2.0 — Phase 2 Cinematic Overhaul" --notes-file docs/phase2/RELEASE_NOTES_v0.2.0.md ...` attaching `dist/*` + `docs/showreel/*.mp4`).
   - Verify GitHub Actions Windows CI on `main`, mark `P-20` & `P-06` verified in `PROBLEM_LEDGER.md`, and update `STATE.md` to `COMPLETED`.

## In-flight / WIP
(none)

## Open issues and decisions
- Awaiting explicit user approval to merge `phase2 → main`, tag `v0.2.0`, and publish the GitHub Release (`gh` is authenticated as `gyandevj`).
- Interactive Spotify desktop playback smoke check on user's live audio/monitors recommended before/alongside final release.

## Notes for the next agent
- Use `& "$env:USERPROFILE\.dotnet\dotnet.exe"` (PATH `dotnet` has no SDK).
- Never commit `dist/`, `*.mp4`, `*.zip`, or untracked root docs (`OPENCODE_GUIDE.md`, `OPENCODE_KICKOFF_PROMPT.md`, `RESUME_BRIEF.md`).
