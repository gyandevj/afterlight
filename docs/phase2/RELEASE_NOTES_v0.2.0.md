# Afterlight v0.2.0 — Phase 2 Cinematic Overhaul

**Afterlight v0.2.0** is a ground-up cinematic redesign of Afterlight for Windows (`x64`), featuring **13 curated Direct2D/DirectWrite lyric styles**, a **Direct3D 11 HLSL SDF orbiting perimeter-light engine** with real-time WASAPI drop detection, a **Lumn/Verci dark-glass Studio**, instant zero-hang **Fullscreen (`F11`)**, and ultra-light **System Tray residency (`~40–56 MB` RAM)**.

---

## What's New in v0.2.0

### 13 Cinema-Grade Lyric Styles (All Dual-Res Visual QA Verified `≥ 9.0` avg)
- **Flagship — Action Crime Thriller (`S10`):** Multi-layer tactical dossier (`3` parallax planes, volumetric spotlight, evidence redaction bars, Drop 1 thermal breach shockwave, `FlashLimiter` ≤ 3 Hz safety).
- **Adaptive — Mixed (`S13`):** Song-seeded multi-style choreographer dynamically cycling all 13 styles (`6–20 s` section dwell, zero consecutive repeats, live drop overrides, album-palette blending, and 5 transition modes).
- **Refined & Expanded Roster:** `Ship`, `Fisheye`, `Visual`, `Fisheye Visual`, `Codestyle` (10 deterministic syntax templates), `Codestyle Visual`, `Branches` (6 mystical themes including Sakura + drifting particles), `Web` (Verlet silk physics), `Constellation` (fairy aura, trails & hero typography), `Native Design` (4-level Z-depth dark thread with payment sheet, arcade game cards & 2.5D map pins), and `Native Design Money` (emerald financial ledger + live area sparkline).
- **Shared Cinematic Foundations:** 15 bundled OFL fonts, OKLCH perceptual color harmony, 5-tier `WordImportanceScorer` (`T0–T4`), `MotionMath` spring/cubic-bezier choreography, `CameraRig`, `PostChainRenderer` (AcesLite tone-map + IGN dither + bloom/grain/vignette), `QualityGovernor` LOD, and 63 bundled MIT Fluent Emoji 3D icons.

### Orbiting HLSL SDF Perimeter Light & Drop Detector
- Continuous arc-length orbiting glow (`3–60 s/rev`, `1–6` lobes, CW/CCW, `6` modes, `7` presets) rendered via D3D11 HLSL SDF shader with linear-light additive tone-mapping and dithering.
- Real-time multi-band WASAPI output loopback build/drop detection (`0–200%` Drop Emphasis, `−150..+150 ms` timing offset, automatic no-audio fallback). **Zero microphone access; zero audio recorded.**

### Lumn/Verci Dark-Glass Studio, Fullscreen HUD & Low-RAM Tray
- Redesigned custom-chrome `StudioWindow` (`Tokens.xaml`, 1280×720 DIP layout fitting `1366×768 @ 100%` and `1920×1080 @ 150%`, slide-over drawer `< 1040 DIP`, 13 untruncated live StyleCards updating round-robin at 12 fps, 6-tab Inspector + saved Looks JSON import/export, `--gallery` Component Gallery).
- Restyled `260 px` glass System Tray flyout (`--tray`), releasing Studio WPF/thumbnail memory on close (`~40–56 MB` WS in tray).
- One-click **Fullscreen (`F11` / `Esc`)** on an opaque `#000000` OLED stage with pure Direct2D auto-hiding glass HUD (`2.5 s` + cursor hide + one-time `3 s` Esc hint).
- Thread-safe shared GPU rendering (`GpuRenderDevice.RenderSyncRoot`) preventing concurrent Direct2D1 context contention between live Studio previews and DirectComposition overlays.

---

## Downloads & Integrity

Both downloads are **100% self-contained Windows x64 binaries** (`.NET 10`, zero prerequisites, no admin/UAC required, unsigned open-source local build):

| Asset | Description |
|---|---|
| **`Afterlight-Portable-win-x64.zip`** | Shareable portable folder — extract anywhere and run `Afterlight.exe` (all user settings stay strictly in `%LOCALAPPDATA%\Afterlight\`). |
| **`Afterlight-Setup-win-x64.exe`** | Per-user installer into `%LOCALAPPDATA%\Programs\Afterlight` with Start Menu shortcut and clean Settings → Apps uninstaller. |
| **`afterlight-showreel.mp4`** | 45-second `1080p60` showreel rendered directly from the live `Afterlight.exe` CLI. |
| **`clip-*.mp4`** (3 clips) | Compact `720p60` motion clips (`Action Crime Thriller` Drop 1, `Mixed` adaptive choreographer, `Perimeter Light + Studio`). |
| **`SHA256SUMS.txt` & `DEPENDENCY_HASHES.txt`** | SHA-256 artifact checksums and NuGet SHA-512 lock manifest. |

### Verification
- **Build:** `0 Warning(s), 0 Error(s)` (`Afterlight.sln`, `Release | x64`)
- **Automated Tests:** **209 / 209 passed** (`Display` 19, `Media` 14, `Scenes` 161, `Integration` 15)
- **Clean-Room Smoke Test:** Extracted `Afterlight-Portable-win-x64.zip` into an isolated directory with fresh `%LOCALAPPDATA%`; verified deterministic GPU `--render-frame`, live `--smoke-launch` (`avg 2.26 ms`, `60 fps`), zero focus stealing, and strict `%LOCALAPPDATA%` isolation.
