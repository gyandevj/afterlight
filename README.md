# Afterlight for Windows

**Afterlight** is a native x64 Windows desktop studio, transparent DirectComposition lyric overlay, and selective perimeter-light stage. Double-click `Afterlight.exe` to preview all **13 lyric scenes** immediately offline, or play a song in **Spotify**, **Apple Music**, or any Windows media session to project live word- and line-timed typography and edge lighting onto any combination of displays while using your apps normally underneath.

---

## System Requirements & Signing Status

- **Operating System:** Windows 10 version 22H2 (Build `19045` / SDK `22621`) or Windows 11 (`x64`).
- **Graphics:** Direct3D 11 + Direct2D 1 + DirectWrite + DirectComposition GPU (automatic Microsoft WARP fallback if hardware acceleration is unavailable).
- **Runtime Prerequisites:** **None.** Both the Portable ZIP and the Per-User Setup EXE are 100% self-contained (`net10.0-windows10.0.22621.0`, `win-x64`) — no .NET SDK, Node.js, Python, browser dev server, or Administrator/UAC privileges are required.
- **Code Signing & Update Channel:** **Unsigned local build** (`Local build` update status; automatic remote update checks are disabled unless a release feed URL is explicitly configured). Windows SmartScreen may prompt once on first run for unsigned local binaries.

---

## Installation, Shareable Portable Usage & Uninstallation

### Option A — Shareable Portable Archive (`Afterlight-Portable-win-x64.zip`)
1. Extract `Afterlight-Portable-win-x64.zip` to any folder (keep `Afterlight.exe` alongside its runtime DLLs in the extracted folder).
2. Double-click **`Afterlight.exe`**.
3. **Per-User State Isolation:** All settings, hardware-stable monitor assignments (`StableId`), pinned media-session preferences, and cached lyrics are stored atomically under `%LOCALAPPDATA%\Afterlight\` — **never** inside the portable application folder. Sharing the ZIP with a friend on a 1-screen laptop gives them a 100% clean first launch that automatically targets their laptop display in transparent click-through mode and follows their own local Spotify session.
4. **Uninstall (Portable):** Quit Afterlight from the system tray, delete the extracted folder, and optionally delete `%LOCALAPPDATA%\Afterlight\`.

### Option B — Per-User Installer (`Afterlight-Setup-win-x64.exe`)
1. Run `Afterlight-Setup-win-x64.exe` (or `Afterlight-Setup-win-x64.exe --silent` / `--desktop-shortcut` / `--launch`). Installs per-user into `%LOCALAPPDATA%\Programs\Afterlight` with a Start Menu shortcut and Windows **Installed Apps** entry (zero UAC prompt).
2. **Uninstall:** Uninstall **Afterlight** from **Windows Settings → Apps → Installed apps**, or run:
   ```powershell
   "$env:LOCALAPPDATA\Programs\Afterlight\Afterlight-Uninstall.exe" --uninstall --silent
   ```
   (Pass `--purge-user-data` to also remove `%LOCALAPPDATA%\Afterlight\`.)

---

## Multi-Monitor Routing & Live Docking (`1 <-> 3` Displays)

- **Effortless 1-Screen Mode:** When Windows reports a single active display, Afterlight automatically targets it for both **Lyrics** and **Edge light**, skips the monitor picker, clamps the Studio window cleanly to `1366×768 @ 100%` and `1920×1080 @ 150%` (`1280×672` DIP work area), and defaults to a **transparent click-through overlay** (`WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) so typing, scrolling, and clicking underneath work normally.
- **Independent Multi-Monitor Desk:** Open **Screen** in Studio (or **Displays** in the system tray) to toggle **Lyrics** and **Edge light** independently per hardware-stable monitor identity (`StableId`), flash **Identify** banners, or enter `#000000` **Fullscreen** (`Escape` exits; moving the mouse reveals a temporary 2-second HUD strip). Frame pacing is capped smoothly at **60 fps** (even on 240 Hz monitors) with an optional **30 fps battery mode** and **0% idle loop** when hidden.
- **Live Undock & Reconnect (`3 -> 1 -> 3`):** Unplugging external monitors rescues offscreen Studio bounds onto the laptop work area and continues any external-only active show on the laptop strictly as a temporary **click-through overlay** (never unexpectedly covering the laptop with opaque fullscreen; hidden shows stay hidden). Reconnecting the monitors restores exact saved per-`StableId` routing and removes the temporary fallback with zero duplicate overlays, even when Windows swaps `\\.\DISPLAY1`/`2`/`3` numbers.
- **Global Shortcuts & System Tray:** Press `Ctrl+Alt+L` to toggle/hide the presentation overlay when click-through windows do not hold focus, `Ctrl+Alt+S` (or double-click the tray icon) to reopen Studio, and use **Quit Afterlight** in the tray to tear down all windows, hotkeys, audio buffers, and power requests.

---

## Playback, Lyric Providers & Audio Loopback Compliance

- **Playback Detection:** Uses Windows `GlobalSystemMediaTransportControlsSessionManager` (`GSMTC`) for local session metadata, transport controls, and timeline anchoring (`MediaClock`). Does **not** use the Spotify Web API/SDK for lyric synchronization, collect browser cookies, call private Spotify endpoints, or embed developer secrets.
- **Lyric Sources:**
  1. User-linked local **Enhanced LRC** (`.lrc` with `<mm:ss.xx>` word cues or `[mm:ss.xx]` line cues) and **Lyric TTML** (`.ttml`) files (`WordVerified`).
  2. Automatic lookup via the documented public **LRCLIB** API (`GET https://lrclib.net/api/get` and `/api/search`) with edition-aware matching (`live`, `remastered`, `explicit`, `clean`, `acoustic`, `sped up`, `slowed`, `radio edit`, `instrumental`), descriptive `User-Agent`, rate-limit backoff, rapid-skip request cancellation, and versioned local caching under `%LOCALAPPDATA%\Afterlight\cache\lyrics-v1\`.
  3. Optional **Animate between line timestamps** (`Estimated words`) for line-synced tracks; plain-text lyrics use a manual reading view without inventing fake song timelines. Remote sessions lacking a reliable local timeline report `Unavailable timeline` and never silently substitute demo lyrics.
- **Sound-Reactive Perimeter Light Scope:** Uses opt-in Windows CoreAudio **WASAPI output loopback** (`eRender` + `AUDCLNT_STREAMFLAGS_LOOPBACK`) on short-lived 40 ms memory packets to compute amplitude envelope and transient energy locally. **No microphone (`eCapture`) is ever requested or accessed, and no audio is ever recorded or saved.** Because loopback samples the default Windows output mix, other desktop sounds on that output device can influence reactive lighting.

---

## Reproducible Build, Test & Developer CLI Commands

```powershell
# Build Release, run all 4 xUnit suites, publish self-contained win-x64 ZIP + Setup EXE, and smoke-launch:
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\build-release.ps1

# Run individual xUnit test suites directly:
dotnet test Afterlight.sln -c Release

# Deterministic PNG & 60fps H.264 MP4 capture CLI:
.\dist\Afterlight.exe --render-frame --style constellation --demo --time 5.9 --size 1920x1080 --preset MidnightEmber --output frame.png
.\dist\Afterlight.exe --render-video --style native-design --demo --start 0 --duration 20 --fps 60 --size 1920x1080 --preset VioletThread --output clip.mp4

# Clean-profile interactive host + Studio smoke verification:
.\dist\Afterlight.exe --smoke-launch --profile-dir C:\Temp\CleanAfterlightTest --duration 1.0 --screenshot studio.png
```
