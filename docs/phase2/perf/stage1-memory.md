# Stage 1 Memory & GPU Measurements

Measured on `Afterlight.exe` (Release `win-x64`, `.NET 10.0.404`) with isolated `--profile-dir` profiles (3 samples, 1 s apart after settle).

| Scenario | Sample 1 (WS / Private) | Sample 2 (WS / Private) | Sample 3 (WS / Private) | Notes |
|---|---|---|---|---|
| **(a) `--tray` idle (no music)** | 68.4 MB / 104.7 MB | 68.4 MB / 104.7 MB | 68.8 MB / 104.9 MB | Studio & 13 thumbnails never created (`deferUiResources: true`). |
| **(b) Tray with overlay active** | 39.9 MB / 198.6 MB | 39.9 MB / 198.6 MB | 45.0 MB / 198.6 MB | Studio closed to tray; **GPU Engine Sum = 0%** on test host. |
| **(c) Studio open** | 250.0 MB / 203.6 MB | 254.9 MB / 208.9 MB | 255.2 MB / 209.1 MB | WPF tree + 13 thumbnails + 1280×720 30 fps preview active. |
| **(c2) Studio closed to tray** | 56.0 MB / 202.6 MB | 56.3 MB / 200.6 MB | 56.3 MB / 198.7 MB | `StudioWindow` disposed, thumbnails/targets released, working set trimmed. |
| **(d) Studio reopened** | 159.5 MB / 233.0 MB | 160.9 MB / 230.4 MB | 161.5 MB / 230.5 MB | Lazy fresh `StudioWindow` created via second-instance activation (`FoundWindow=True`). |

## Honest Engineering Note on Working Set vs Private Bytes
- Physical **Working Set** in tray mode drops to **39.9–56.3 MB** (meeting the 35–60 MB target after closing Studio) and **68.4 MB** on `--tray` cold start.
- **Private Bytes** remain ~105 MB (`--tray`) to ~199 MB (after WPF + D3D11/D2D/MediaFoundation initialization) because loaded native GPU driver heaps and .NET/WPF runtime segments stay reserved/committed in virtual memory even after `GC.Collect(2, Forced)` and `SetProcessWorkingSetSize(-1, -1)`.
