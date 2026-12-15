# Afterlight for Windows

**Afterlight** is a native x64 Windows desktop lyric studio, transparent DirectComposition overlay, and orbiting HLSL SDF perimeter-light stage. Double-click `Afterlight.exe` to explore all **13 cinematic lyric styles** immediately offline on the built-in 135-second showcase track, or play music in **Spotify**, **Apple Music**, or any Windows media session to project live word- and line-timed typography and sound-reactive edge lighting across any combination of displays.

![Afterlight Studio](docs/screenshots/studio-hero.png)

---

## Highlights (v0.2.0 — Phase 2)

- **13 Cinema-Grade Lyric Styles:** Ship, Fisheye, Visual, Fisheye Visual, Codestyle, Codestyle Visual, Branches (6 mystical botanical themes), Web (Verlet silk physics), Constellation (fairy aura + trails), **Action Crime Thriller** (flagship 3-layer tactical dossier), Native Design (4-level Z-depth dark thread with payment sheet, arcade game cards & 2.5D map pins), Native Design Money (emerald ledger + area sparkline), and **Mixed** (adaptive song-seeded multi-style director). See [docs/STYLES.md](docs/STYLES.md).
- **Orbiting HLSL SDF Perimeter Light & Drop Detector:** Continuous arc-length orbiting glow (`3–60 s/rev`, 1–6 lobes, CW/CCW, 6 modes, 7 presets, AcesLite tone-map + IGN dither) paired with real-time multi-band build/drop detection (`0–200%` Drop Emphasis, `−150..+150 ms` timing offset, `FlashLimiter` ≤ 3 Hz safety + `Reduce flashing` mode).
- **Lumn/Verci Dark Glass Studio:** Custom `WindowChrome`, `Tokens.xaml`, 1280×720 DIP layout fitting `1366×768 @ 100%` and `1920×1080 @ 150%` with zero clipping (plus slide-over drawer `< 1040 DIP`), 13 untruncated live StyleCards updating round-robin at 12 fps, 6-tab Inspector (`Style · Type · Color · Light · Screens · Looks` with JSON preset import/export), Component Gallery (`--gallery`), and a restyled 260 px glass tray flyout.
- **Instant Fullscreen (`F11`) & Low-RAM Tray (`--tray`):** Pure Direct2D auto-hiding glass HUD (`2.5 s` + cursor hide + one-time `3 s` Esc hint) on an opaque `#000000` OLED stage, zero hang/grey-out, and closing Studio to the system tray releases WPF/UI previews (`~40–56 MB` WS in tray).

| Action Crime Thriller (`S10`) | Constellation (`S9`) |
|---|---|
| ![Action Crime Thriller](docs/screenshots/hero-action-crime-thriller.png) | ![Constellation](docs/screenshots/hero-constellation.png) |

| Native Design (`S11`) | Branches (`S7`) |
|---|---|
| ![Native Design](docs/screenshots/hero-native-design.png) | ![Branches](docs/screenshots/hero-branches.png) |

| Mixed Adaptive (`S13`, K01–K12) | Direct2D Fullscreen HUD |
|---|---|
| ![Mixed Contact Sheet](docs/screenshots/mixed-contact-sheet.png) | ![Fullscreen HUD](docs/screenshots/fullscreen-hud.png) |

### All 13 Canonical Styles

![Afterlight 13-Style Gallery](docs/screenshots/style-gallery-grid.png)

> **Showreel & Motion Clips:** The full 45-second 1080p60 showreel (`afterlight-showreel.mp4`) and 3 short 720p60 motion clips (`clip-action-crime-thriller-drop.mp4`, `clip-mixed-choreographer.mp4`, `clip-perimeter-light-and-studio.mp4`) are attached directly to the [GitHub `v0.2.0` Release](https://github.com/gyandevj/afterlight/releases/tag/v0.2.0) (no video binaries are committed to git).

---

## System Requirements & Signing Status

- **Operating System:** Windows 10 version 22H2 (Build `19045` / SDK `22621`) or Windows 11 (`x64`).
- **Graphics:** Direct3D 11 + Direct2D 1 + DirectWrite + DirectComposition GPU (automatic Microsoft WARP fallback if hardware acceleration is unavailable).
- **Runtime Prerequisites:** **None.** Both the Portable ZIP and the Per-User Setup EXE are 100% self-contained (`net10.0-windows10.0.22621.0`, `win-x64`) — no .NET SDK, Node.js, Python, or Administrator/UAC privileges are required.
- **Code Signing & Update Channel:** **Unsigned local/open-source build** (`Local build` update status; automatic remote update checks are disabled unless a feed URL is configured).

---

## Installation & Per-User State Isolation

### Option A — Shareable Portable Archive (`Afterlight-Portable-win-x64.zip`)
1. Extract `Afterlight-Portable-win-x64.zip` to any folder (keep `Afterlight.exe` alongside its runtime files and `Assets/`).
2. Double-click **`Afterlight.exe`** (or run `Afterlight.exe --tray` to start minimized in the system tray).
3. All user settings, hardware-stable monitor assignments (`StableId`), saved Looks, and lyric caches live strictly under `%LOCALAPPDATA%\Afterlight\` — never inside the portable directory.

### Option B — Per-User Installer (`Afterlight-Setup-win-x64.exe`)
1. Run `Afterlight-Setup-win-x64.exe` (supports `--silent`, `--desktop-shortcut`, `--launch`). Installs per-user into `%LOCALAPPDATA%\Programs\Afterlight` with zero UAC prompt.
2. Uninstall from **Windows Settings → Apps → Installed apps**, or run `"$env:LOCALAPPDATA\Programs\Afterlight\Afterlight-Uninstall.exe" --uninstall --silent` (add `--purge-user-data` to remove `%LOCALAPPDATA%\Afterlight\`).

---

## Multi-Monitor Routing, Fullscreen & Shortcuts

- **1-Screen Auto-Mode:** Automatically targets a single display in transparent click-through overlay mode (`WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) so normal desktop apps remain interactive underneath.
- **Independent Multi-Monitor Desk (`1 ↔ 3`):** Toggle **Lyrics** and **Perimeter light** independently per hardware-stable monitor (`StableId`) in the **Screens** tab (`MonitorMap` + **Identify** flash). Live `3 → 1 → 3` undock/redock rescues offscreen Studio bounds and restores exact per-monitor assignments even if Windows swaps `\\.\DISPLAY` numbers.
- **Shortcuts:** `F11` (Fullscreen), `Esc` (exit Fullscreen / close drawer), `Ctrl+1…6` (Inspector tabs), `Ctrl+Alt+L` (global toggle lyrics), `Ctrl+Alt+S` (global reopen Studio).

---

## Playback, Lyric Providers & Audio Loopback Privacy

- **Playback Detection:** Uses Windows `GlobalSystemMediaTransportControlsSessionManager` (`GSMTC`) locally. Never uses private Spotify endpoints, browser cookies, or embedded API secrets.
- **Lyric Sources:** Local Enhanced LRC (`.lrc`) & Lyric TTML (`.ttml`) files (`WordVerified`), plus automatic edition-aware lookup via the public **LRCLIB** API (`https://lrclib.net`) cached under `%LOCALAPPDATA%\Afterlight\cache\lyrics-v1\`.
- **Sound-Reactive Perimeter Light:** Opt-in Windows CoreAudio **WASAPI output loopback** (`eRender` + `AUDCLNT_STREAMFLAGS_LOOPBACK`) processed locally in memory. **No microphone (`eCapture`) is ever accessed, and no audio is ever recorded or saved.**

---

## Build, Test & Developer CLI

See [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) for module layout and rendering internals.

```powershell
# Build Release & run all 4 xUnit suites (208 tests):
& "$env:USERPROFILE\.dotnet\dotnet.exe" build Afterlight.sln -c Release
& "$env:USERPROFILE\.dotnet\dotnet.exe" test Afterlight.sln -c Release --no-build -m:1

# Full portable ZIP + Setup EXE release build:
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-release.ps1

# Developer CLI tools (run from Release output folder):
Afterlight.exe --help
Afterlight.exe --lab                                           # Interactive Scene Lab & perf HUD
Afterlight.exe --gallery                                       # Part III Component Gallery window
Afterlight.exe --contact-sheet --style mixed --out mixed.png   # 4x3 K01-K12 QA sheet (Demo v2)
Afterlight.exe --render-frame --style constellation --demo-v2 --time 66 --size 1920x1080 --out frame.png
Afterlight.exe --render-video --style mixed --demo-v2 --start 15 --duration 90 --fps 60 --size 1920x1080 --out clip.mp4
Afterlight.exe --tray                                          # Start minimized in system tray
```
