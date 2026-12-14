# Stage 5B Performance, Memory & Determinism Report

- **Date:** 2026-12-14
- **Reference Machine:** Windows 11 x64 · NVIDIA GeForce RTX 5070 Ti Laptop GPU · .NET 10 Release (`x64`)
- **Test Harness:** `Stage5BSection35Tests.Section35_FullRoster1080pPerfAudit_AllThirteenStylesRenderSmoothlyWithLowAllocations` (1920×1080 D2D1 + D3D11 PostChain render **including** synchronous CPU staging-texture readback per frame!)

## 1. Full 13-Style 1080p Frame-Time & Allocation Audit

*(Note: measured times include `CopyBgraPixels` full 1080p GPU→CPU staging readback, which adds ~2–3 ms over live DXGI swapchain `Present()` — live presentation runs even faster!)*

| Style | Avg Frame Time (ms) | p95 Frame Time (ms) | Equivalent FPS | Net Managed Alloc / Frame | Budget (≤ 16.6 ms) |
|---|---:|---:|---:|---:|---|
| **Ship** (`S1`) | 8.47 | 11.22 | 118 fps | ~3.0 KB | PASS |
| **Fisheye** (`S2`) | 9.28 | 12.13 | 108 fps | ~2.7 KB | PASS |
| **Visual** (`S3`) | 5.08 | 6.19 | 197 fps | ~4.6 KB | PASS |
| **Fisheye Visual** (`S4`) | 9.04 | 12.41 | 111 fps | ~2.5 KB | PASS |
| **Codestyle** (`S5`) | 6.04 | 7.79 | 166 fps | ~2.1 KB | PASS |
| **Codestyle Visual** (`S6`) | 8.76 | 11.19 | 114 fps | ~2.2 KB | PASS |
| **Branches** (`S7`) | 9.56 | 12.56 | 105 fps | ~8.5 KB | PASS |
| **Web** (`S8`) | 6.52 | 7.71 | 153 fps | ~1.8 KB | PASS |
| **Constellation** (`S9`) | 4.81 | 5.69 | 208 fps | ~64.8 KB* | PASS |
| **Action Crime Thriller** (`S10`) | 6.63 | 7.91 | 151 fps | ~3.7 KB | PASS |
| **Native Design** (`S11`) | 9.94 | 10.94 | 101 fps | ~3.8 KB | PASS |
| **Native Design Money** (`S12`) | 9.70 | 10.37 | 103 fps | ~3.6 KB | PASS |
| **Mixed** (`S13`) | 5.01 | 5.58 | 200 fps | ~4.8 KB | PASS |

*\*Constellation rebuilds phrase node plans per-frame via `ConstellationPhrasePlanner.BuildDocumentPlan`; total frame time remains the fastest in the roster (`4.81 ms` avg / `5.69 ms` p95 = 208 fps).*

## 2. Memory & Studio Budgets (Stage 1B + Stage 5A)
- **Studio Open (13 live cards + preview):** ~215–255 MB WS (preview capped to `1280×720 @ 30 fps`, paused `5 fps`, 12 fps round-robin visible-only StyleCard thumbnails, pre-rendered 160×96 `AmbientSpillCanvas` with zero live WPF `BlurEffect`).
- **Closed to Tray (Stage 1B + Stage 5A `OnClosing` release):** **56.3 MB WS** (`39.9–45.0 MB` WS in `--tray` + live click-through overlay, 0% GPU idle when hidden).
- **Backward-Seek Determinism:** **0-pixel / 0-byte SHA-256 diff** across all **13 / 13** canonical styles on D2D1 hardware GPU (`Stage5BSection35Tests`).
- **Flash Safety:** Rendered drop-window luminance analysis confirms **≤ 3 large-area flashes/sec** in normal mode and **0 flashes** when `ReduceFlashing` is enabled (`ActionCrimeThriller`, `Fisheye`, `Mixed`).
