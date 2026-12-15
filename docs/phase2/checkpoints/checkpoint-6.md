# Checkpoint 6 — Stage 6 Showcase & Release Verification (Final Pre-Release Gate)

- **Branch:** `phase2`
- **Release Version:** `v0.2.0` (`Directory.Build.props` `<Version>0.2.0</Version>`)
- **Status:** `AWAITING_USER_CONTINUE` (Explicit user approval required before merging `phase2 → main`, tagging `v0.2.0`, and publishing the GitHub Release — `main` has **NOT** been touched.)

---

## 1. Showcase Assets Produced (Bible R1 — `P-42` Verified)

All visuals were rendered directly from the live `Afterlight.exe` CLI via [build-showreel.ps1](../../scripts/phase2/build-showreel.ps1) and visually verified:

| Asset | Location | Specs / Size | Git Status |
|---|---|---|---|
| **45 s 1080p60 Showreel** | `docs/showreel/afterlight-showreel.mp4` | `1920×1080`, `60 fps`, `45.00 s` (`2,700` frames), H.264 `+faststart`, `9.73 MB` (`0–5 s` SDF perimeter orbit + Afterlight wordmark, `5–35 s` 7-style cuts incl. Drop 1 & Drop 2, `35–45 s` Studio Style Rail, Light Tab & Fullscreen HUD) | Gitignored (Release asset) |
| **README Clip 1** | `docs/showreel/clip-action-crime-thriller-drop.mp4` | `1280×720 @ 60 fps`, `5.0 s`, `0.83 MB` | Gitignored (Release asset) |
| **README Clip 2** | `docs/showreel/clip-mixed-choreographer.mp4` | `1280×720 @ 60 fps`, `5.0 s`, `0.46 MB` | Gitignored (Release asset) |
| **README Clip 3** | `docs/showreel/clip-perimeter-light-and-studio.mp4` | `1280×720 @ 60 fps`, `6.0 s`, `0.29 MB` | Gitignored (Release asset) |
| **13-Style Gallery Grid** | `docs/screenshots/style-gallery-grid.png` | `1920×1340` PNG (`1.49 MB`), all 13 canonical styles live-rendered + centered 16:9 `S13 Mixed` hero card | Committed & embedded in `README.md` |
| **GitHub Social Preview** | `docs/screenshots/social-preview.png` | `1280×640` PNG (`364 KB`), high-contrast obsidian scrim + Action Crime Thriller K5 + live Studio inset | Committed |

Visual inspection of extracted showreel frames (`2.5 s`, `11.5 s`, `40.0 s`), `style-gallery-grid.png`, and `social-preview.png` caught and fixed 4 polish issues before final export: feathered `PathGradientBrush` intro aura, non-overlapping bottom-left/top-margin glass badges, exact 16:9 `S13 Mixed` gallery tile, and deepened social-preview contrast scrim.

---

## 2. Release Packaging & Clean-Room Verification (`scripts/build-release.ps1`)

Executed `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-release.ps1` end-to-end (`ExitCode = 0`):

- **Solution Release Build:** `0 Warning(s), 0 Error(s)` (`FileVersion: 0.2.0.0`)
- **Automated Test Suites (`209 / 209 passed, 0 failed, 0 skipped`):**
  - `Afterlight.Display.Tests`: `19 / 19` passed (`156 ms`)
  - `Afterlight.Media.Tests`: `14 / 14` passed (`458 ms`)
  - `Afterlight.Scenes.Tests`: `161 / 161` passed (`15 s`)
  - `Afterlight.Integration.Tests`: `15 / 15` passed (`3 s`)
- **Clean-Room Friend-Machine Smoke Test (extracted from `dist\Afterlight-Portable-win-x64.zip` into isolated temp folder + isolated `%LOCALAPPDATA%`):**
  - `--render-frame` (`1280×720`, `Constellation`): **PASS** (`NVIDIA GeForce RTX 5070 Ti Laptop GPU`)
  - `--smoke-launch` (full live WPF Studio + DirectComposition Overlay): **PASS** (`cleanFirstLaunch=True, displays=2, chooseDisplayBannerVisible=True, overlayPreservedFocus=True, studioBoundsDip=1060x680, targetFps=60, frames=69, dropped=1, avgMs=2.26, p95Ms=1.92, p99Ms=2.25, cpuPct=3.66, memMb=245.9, idleStoppedAfterShutdown=True`)
  - Verified `settings.json` written strictly to isolated `%LOCALAPPDATA%\Afterlight\` and zero files polluted the extracted portable directory.

### Shipped Artifacts in `dist/` (Gitignored — Ready for GitHub Release Upload)
| File | Size | SHA-256 |
|---|---|---|
| `Afterlight-Portable-win-x64.zip` | `70.93 MB` | `2fb0dc1339cbee82696084132689e70f8750191df36af2d37a2f7cac519392ac` |
| `Afterlight-Setup-win-x64.exe` | `166.47 MB` | `11dc9d09d0c3cacdc248fad6dbd44d6f27c44f04635e40430d209045ed2e2422` |
| `DEPENDENCY_HASHES.txt` | `1.2 KB` | `42821cc5f3ecde151405aa8834b9086df61186935dabcc5eccabfab624fd86ed` |
| `SHA256SUMS.txt` | `0.3 KB` | *(manifest of the above)* |

---

## 3. Production Bugs Caught & Fixed During Clean-Room Verification

1. **Concurrent Direct2D1/D3D11 Thread Race (`0xC0000005`):** Clean-room `--smoke-launch` exposed a real multithreaded AccessViolation when the WPF Studio UI thread (`Direct2DPreviewRenderer`) and `MultiMonitorStageHost.PacedRenderThreadMain` simultaneously invoked `BeginDraw()/Render()/EndDraw()` on the shared `ID2D1DeviceContext` and shared `ISceneRenderer`. Fixed with a re-entrant `GpuRenderDevice.RenderSyncRoot` lock across `GpuRenderDevice`, `StageCompositor`, `OffscreenRenderTarget`, and `StageOutputSurface`, and permanently guarded by `Stage5AStudioRedesignTests.SharedGpu_ConcurrentStudioAndStageRendering_IsThreadSafe`.
2. **Post-Shutdown Lazy Window Resurrection (`NullReferenceException`):** `Program.ExecuteSmokeLaunch` read `bridge.StudioWindow.Width` after `bridge.RequestFullApplicationShutdown()` + `wpfApp.Shutdown()`, triggering lazy `StudioWindow` creation against a torn-down WPF `DataBindEngine`. Fixed by capturing `studioWidthDip`/`studioHeightDip` prior to shutdown.
3. **GPU Test Parallelization & CI WARP Compatibility:** Added `[assembly: CollectionBehavior(DisableTestParallelization = true)]` to `Afterlight.Scenes.Tests/AssemblyInfo.cs` to prevent intra-assembly GPU thread contention during frame-time tests, and added WARP-aware ceilings (`IsHardwareAdapter`) for headless `windows-latest` GitHub Actions runners while keeping strict `16.6 ms` / `25.0 ms` hardware GPU enforcement.

---

## 4. Release Approval Gate (Next Step After User Approval)

`gh auth status` is verified (`gyandevj`, `repo` + `workflow` scopes). Release notes are drafted in `docs/phase2/RELEASE_NOTES_v0.2.0.md`.

**Awaiting explicit user approval to execute final release actions:**
1. Merge `phase2 → main` (no force-push), tag `v0.2.0`, and push `main` + `v0.2.0` to `origin`.
2. Create GitHub Release **`v0.2.0`** via `gh release create v0.2.0` using `docs/phase2/RELEASE_NOTES_v0.2.0.md` and attaching:
   - `dist/Afterlight-Portable-win-x64.zip`
   - `dist/Afterlight-Setup-win-x64.exe`
   - `dist/SHA256SUMS.txt`
   - `dist/DEPENDENCY_HASHES.txt`
   - `docs/showreel/afterlight-showreel.mp4`
   - `docs/showreel/clip-action-crime-thriller-drop.mp4`
   - `docs/showreel/clip-mixed-choreographer.mp4`
   - `docs/showreel/clip-perimeter-light-and-studio.mp4`
3. Verify GitHub Actions Windows CI workflow on `main` and close `P-20` + `P-06` as `verified`.

### Questions for User (Max 3, with Recommended Defaults)
1. **Approve merging `phase2 → main`, tagging `v0.2.0`, and publishing the GitHub Release with the 8 release assets listed above?** *(Recommended: Yes — say `approve release` or `continue` to execute immediately; or test the live app interactively with Spotify/monitors first and report any tweaks.)*
