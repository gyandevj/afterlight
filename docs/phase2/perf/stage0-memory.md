# Stage 0 Baseline Memory Measurements

Measured on `Afterlight.exe` (Release `win-x64`, `.NET 10.0.404`) with an isolated `--profile-dir`.

| Scenario | Sample 1 (WS / Private) | Sample 2 (WS / Private) | Sample 3 (WS / Private) | Notes |
|---|---|---|---|---|
| **Studio Open (idle demo)** | 234.4 MB / 192.2 MB | 235.1 MB / 192.6 MB | 235.1 MB / 192.6 MB | Confirms P-08 (~235 MB working set, ~192 MB private bytes). |
| **Close (`WM_CLOSE`)** | Process exited | — | — | In Phase 1, closing `StudioWindow` exits the process instead of unloading WPF/previews and staying alive in the system tray (P-08). |

Target for Stage 1B (tray idle, Studio unloaded): **35–60 MB**.
