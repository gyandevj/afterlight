# Checkpoint 1: Stability, Fullscreen & Low-RAM Tray

## What was done
- **Fullscreen fix (`P-07`, `P-22`):**
  - Enabled `ID3D11Multithread.SetMultithreadProtected(true)` in [GpuRenderDevice.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Platform/GpuRenderDevice.cs#L121-L125).
  - Fixed `SwapChainDescription1.AlphaMode` to `Premultiplied` for DirectComposition, added `WM_ERASEBKGND` / `WM_PAINT` / `WM_SETCURSOR` (cursor hide with HUD), set `ImmersiveHudHideDelaySeconds = 2.5`, and added `F11` exit in [StageOutputSurface.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Host/Stage/StageOutputSurface.cs#L63-L595).
  - Decoupled `MultiMonitorStageHost` rendering (`_renderGate`) from `_gate` so UI-thread surface transitions never block on `Present()` or `Dispose()` in [MultiMonitorStageHost.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Host/Stage/MultiMonitorStageHost.cs#L36-L490).
  - Added **Fullscreen** button next to **Show lyrics** and `F11`/`Esc` shortcuts in [StudioWindow.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Studio/Views/StudioWindow.cs#L283-L293) and [StudioViewModel.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Studio/ViewModels/StudioViewModel.cs#L1154-L1190).
- **Low-RAM tray (`P-08`) & GPU pacing (`P-U01`):**
  - Closing `StudioWindow` now truly disposes the WPF window, releases all 13 gallery thumbnails and `Direct2DPreviewRenderer` offscreen targets, and trims working set (`SetProcessWorkingSetSize(-1, -1)`), while `StudioHostBridge` lazily creates a fresh `StudioWindow` on reopen ([StudioHostBridge.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Host/StudioHostBridge.cs#L150-L235)).
  - Added `--tray` CLI flag ([Program.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.App/Program.cs#L148-L162)) and `StartMinimizedInTray` setting ([UserSettingsStore.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Display/UserSettingsStore.cs#L41-L43)).
  - Capped Studio preview to `1280×720` @ `30 fps` (`5 fps` when paused), skipping minimized/hidden renders.

## Evidence
- Memory & GPU report: [stage1-memory.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/perf/stage1-memory.md)
  - `--tray` idle: **68.4–68.8 MB WS** (104.7–104.9 MB Private)
  - Tray with overlay active: **39.9–45.0 MB WS** (198.6 MB Private), **0% GPU**
  - Studio open → closed to tray: **255.2 MB → 56.0–56.3 MB WS** (`HasExited=False`), reopened cleanly (`FoundWindow=True`)
- Live UIA Fullscreen test: `Responding=True` on both enter and exit (no hang/grey-out/crash).
- Test suite: `129/129` passing (`dotnet test Afterlight.sln -c Release`): `17` Display, `10` Media, `92` Scenes, `10` Integration (including `Stage1C_FullscreenEnterAndExit_WithActiveRenderLoop_CompletesWithin250Ms` and `Stage1C_MixedDpiAndSurfaceMode_RenderSanity`).

## Rubric scores
- Stability / infrastructure stage (no style render changes yet; style rubric scoring resumes in Stage 2/3).

## Perception-test notes
- N/A for Stage 1 (infrastructure/stability).

## Problem Ledger changes
- `P-07`, `P-08`, `P-22`, `P-43` → `verified`
- `P-U01` → `fixed` (Studio preview capped; Stage 3A/5A adds quality governor & 12 fps card round-robin)

## Before / after
- **Fullscreen:** `>10,000 ms` UI-thread stall → `MultiMonitorStageHost` transitions in `< 250 ms` (`Responding=True` in live UIA test).
- **Tray RAM:** Process exited or held `~235 MB` WS → unloads cleanly to **39.9–56.3 MB WS** in tray and lazily reopens.
- **Studio Preview GPU:** `2560×1440` @ `60 fps` (even when paused) → `1280×720` @ `30 fps` (`5 fps` paused, skipped when minimized).

## Honest known issues
- Physical Working Set drops to `39.9–56.3 MB` in tray, while Private Bytes remain `~105–199 MB` due to initialized .NET/WPF/D3D11/D2D native driver heaps.
- The Fullscreen mouse-reveal HUD uses the Phase 1 strip layout; its glass polish per Bible U5 is scheduled for Stage 5A.

## Deviations from the prompt
- None.

## Next stage (after you reply "continue")
- **Stage 2: Demo Fixture v2, rotating perimeter light, drop emphasis:**
  1. Implement the 135 s **Demo Fixture v2** (`Intro → Verse 1 → Build → Drop 1 @ 45.0s → Chorus → Verse 2 → Breakdown → Drop 2 @ 101.0s → Final Chorus → Outro`) with 3 album-cover fixtures.
  2. Implement the **D3D11 HLSL SDF perimeter light shader** (with D2D fallback), arc-length parameterization, **seconds-per-revolution (3–60 s, default 12 s)**, CW/CCW, 6 modes, 7 presets, corner wrap, and drop surge/build narrowing.
  3. Implement `LoopbackSignalProcessor` build/drop detector + `SceneFrameState` additions + `FlashLimiter` stub, render a 45 s verification MP4 of the orbiting light over black, and run unit tests.

## Questions
- None blocking. Ready for `"continue"` to begin Stage 2.
