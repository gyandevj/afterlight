# Stage 0 Fullscreen Hang Reproduction Evidence (P-07, P-22)

## Observed Reproduction
1. Launched `Afterlight.exe` in Release (`win-x64`) with an isolated `--profile-dir`.
2. Automated UI via `UIAutomationClient`:
   - Clicked `"Screen selection and overlay routing"`
   - Located `"Fullscreen (#000000)"` (`ControlType.Button`)
   - Invoked `InvokePattern.Invoke()`
3. **Result:** The `Invoke()` call stalled for >10 seconds on the WPF UI thread before returning (confirming UI-thread blocking during the transition to `ImmersiveFullscreen`).
4. By contrast, `--smoke-stage --immersive --duration 2` (which starts directly in `ImmersiveOledStage` without an active Studio + `MultiMonitorStageHost` surface transition) exited cleanly in `2382 ms` (`code=0`).

## Candidate Root Causes to Verify & Fix in Stage 1A
From inspection of `MultiMonitorStageHost.cs`, `StageOutputSurface.cs`, and `GpuRenderDevice.cs`:
1. **Lock inversion / UI-thread stall (`MultiMonitorStageHost._gate`):** `PacedRenderThreadMain()` holds `_gate` during `RenderSingleSynchronizedTick()` (including GPU render + DXGI `Present`), while `ReconcileOutputsAndLoopState()` acquires `_gate` on the WPF UI thread to dispose/recreate `DirectCompositionOutputSurface` and its Win32 `HWND`.
2. **SwapChain / D2D AlphaMode mismatch (`StageOutputSurface.cs:447–465`):** `ClickThroughOverlay` creates the swap chain with `AlphaMode.Premultiplied`, whereas `ImmersiveFullscreen` uses `AlphaMode.Ignore` while unconditionally binding `BitmapProperties1(..., AlphaMode.Premultiplied)`.
3. **Missing `ID3D11Multithread.SetMultithreadProtected(true)`** on the shared D3D11 device when accessed from both UI and render threads.
4. **Immersive HWND message handling:** verify `WM_ERASEBKGND` / `WM_PAINT` (`ValidateRect`) and non-blocking `ShowWindow` activation on the fullscreen window.
