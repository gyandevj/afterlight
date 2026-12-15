# Stage 5A Studio UI Visual QA Notes (Part III U1–U9)

- **Scope:** Full Lumn/Verci atmospheric dark glass Studio UI redesign (`P-19`), 12 fps round-robin preview budget & full UI resource teardown on close (`P-38`), Direct2D Fullscreen auto-hide HUD + 3 s Esc hint (`P-39`), and restyled 260 px glass Tray Flyout (`P-40`).
- **Evidence Captured (`Afterlight.exe --capture-studio-qa` + `--gallery`):**
  - Component Gallery: `gallery-100.png` (1280×860 @ 100%) and `gallery-150.png` (1280×860 @ 150%)
  - All 6 Inspector Tabs (`Style`, `Type`, `Color`, `Light`, `Screens`, `Looks`) at **1366×768 @ 100%** (`1280×700` work-area fit) AND **1920×1080 @ 150%** (`1240×660` DIP work-area fit)
  - Compact breakpoint (`< 1040 DIP`): `studio-compact-960x600-closed.png` and `studio-compact-960x600-drawer.png`
  - Restyled 260 px Glass Tray Flyout: `tray-flyout.png`
  - Direct2D Fullscreen HUD + 3 s Esc Hint (1920×1080): `fullscreen-hud.png`
  - Screen-recording walkthrough (local gitignored): `studio-walkthrough.mp4` (`1.03 MB`, 18 s 1080p H.264)

## Visual Inspection & Polish Pass
Inspecting the initial capture surfaced 5 real visual defects — all 5 were fixed, rebuilt, re-tested (`200/200`), and visually re-verified:
1. **`BadgeChip` / `ToastBanner` elliptical corners:** `CornerRadius="999"` rendered football-like curves in WPF when `Width > Height` → tightened to `CornerRadius(9)` / `CornerRadius(16)` for crisp stadium pills.
2. **`MonitorMap` narrow 3-display `Primary`/`ID` touch (`gallery-100.png`):** Moved the `ID` button cleanly to bottom-right so top-row `[1] [Primary]` never collides even inside compact 92 px monitor diagrams.
3. **`TrayFlyoutWindow` row alignment (`tray-flyout.png`):** Bound `PillButton`'s `ContentPresenter.HorizontalAlignment` to `HorizontalContentAlignment` so tray & dropdown rows align flush-left.
4. **Compact slide-over drawer readability (`studio-compact-960x600-drawer.png`):** Increased compact drawer smoked-obsidian backdrop opacity (`alpha = 248`) so underlying stage pills never bleed through.
5. **Deterministic footer clock & topology summary wrapping:** Wired `SyncPlaybackClockReadout` into `RenderDeterministicSnapshotAt` (showing live rose-violet `SeekBar` progress + `0:05 / 0:20`) and enabled `TextWrapping="Wrap"` on `DockingTopologySummary`.

## Verification Checklist
- Zero default WPF chrome visible anywhere; all tokens sourced from `Themes/Tokens.xaml`.
- Zero clipping across 1366×768 @ 100%, 1920×1080 @ 150%, and 960×600 compact drawer.
- All 13 StyleCards display untruncated full names (2-line wrap), live 16:10 thumbnails, `On screen` / `★` badges, and hover lift.
- Direct2D Fullscreen HUD renders directly on the DXGI surface (zero WPF airspace), auto-hides with cursor after `2.5 s`, and shows one-time `"Press Esc to exit fullscreen"` hint for `3.0 s`.
- Restyled 260 px Glass Tray Flyout supports `↑ ↓ Enter Esc` keyboard navigation and lazily recreates `StudioWindow` after tray close.
