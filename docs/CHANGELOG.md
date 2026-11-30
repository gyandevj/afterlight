# Changelog

## [Phase 2 - Stage 1] - 2026-11-29
### Fixed
- **Fullscreen stability (`P-07`, `P-22`):** Enabled `ID3D11Multithread.SetMultithreadProtected(true)` in `GpuRenderDevice`, aligned DirectComposition swapchain `AlphaMode.Premultiplied`, added `WM_ERASEBKGND`/`WM_PAINT`/`WM_SETCURSOR` handling and 2.5 s HUD auto-hide in `DirectCompositionOutputSurface`, and decoupled `MultiMonitorStageHost` surface disposal from the render lock (`_renderGate`).
- **One-click Fullscreen:** Added `Fullscreen` pill button next to `Show lyrics` in `StudioWindow` plus `F11` and `Esc` shortcuts.
- **Low-RAM tray (`P-08`):** Closing `StudioWindow` now unloads the WPF tree, clears thumbnails and offscreen render targets, trims working set (`39.9–56.3 MB` WS in tray), and lazily recreates `StudioWindow` on reopen; added `--tray` CLI flag and `StartMinimizedInTray` setting.
- **GPU idle/preview load (`P-U01`):** Capped Studio preview render target to `1280×720` at `30 fps` (`5 fps` when paused), skipping renders when minimized/hidden.
- **Tests:** Added `Stage1C_FullscreenEnterAndExit_WithActiveRenderLoop_CompletesWithin250Ms` and `Stage1C_MixedDpiAndSurfaceMode_RenderSanity` (`129/129` passing).
