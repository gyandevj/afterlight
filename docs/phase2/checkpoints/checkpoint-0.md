# Checkpoint 0: GitHub Baseline & Stage 0 Audit

## What was done
- Copied `PHASE2_PROMPT.md` and `PHASE2_BIBLE.md` into the repo root (`c:\Users\gyand\Desktop\afterlight\`).
- Verified `.gitignore` excludes `bin/`, `obj/`, `artifacts/`, `dist/`, `.vs/`, and user/local caches.
- Committed the clean Phase 1 baseline to `main` and pushed to `https://github.com/gyandevj/afterlight.git`.
- Created branch `phase2` and committed Phase 2 specification docs, audit, problem ledger, and decisions log.
- Extracted reference frames from `references/` via `tools/verify/extract_refs.py` into `artifacts/ref_frames/`.
- Rendered `K01..K12` (`1920x1080`), 4×3 `contact-before.png` sheets, and 30 s 60 fps MP4 clips for all 13 Phase 1 styles.
- Reproduced the Fullscreen UI-thread stall (`>10 s` block on `Invoke()`) and recorded baseline Studio memory (`234.4–235.1 MB` WS / `192.2–192.6 MB` Private) and GPU engine utilization (`3.16%` idle single-display).
- Logged `P-U01` (user-reported ~50% GPU on RTX 5070 Ti) in `docs/phase2/PROBLEM_LEDGER.md`.

## Evidence
- Audit report: [AUDIT.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/AUDIT.md)
- Problem ledger: [PROBLEM_LEDGER.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/PROBLEM_LEDGER.md)
- Decisions log: [DECISIONS.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/DECISIONS.md)
- Memory baseline: [stage0-memory.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/perf/stage0-memory.md)
- Fullscreen repro: [stage0-fullscreen-repro.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/perf/stage0-fullscreen-repro.md)
- Contact sheets & 30 s clips: `docs/phase2/qa/<style>/contact-before.png` and `clip-K04-K06.mp4` for all 13 Phase 1 styles.
- Test baseline: `124/124` passing (`Afterlight.Display.Tests` 17, `Afterlight.Media.Tests` 10, `Afterlight.Integration.Tests` 5, `Afterlight.Scenes.Tests` 92).

## Rubric scores (Stage 0 baseline)
- **Overall Phase 1 average:** **3.46 / 10** across all 13 styles (range `3.05` Codestyle – `4.05` Native Design). Detailed per-dimension scores and frame citations are in `docs/phase2/AUDIT.md`.

## Perception-test notes
- **Squint / Grayscale:** Hero words fail to separate from body words in `Ship`, `Visual`, `Codestyle`, and `Constellation` (`K03–K05`).
- **Thumbnail (160×90):** `Codestyle`, `Codestyle Visual`, `Native Design Money`, and `Branches` become nearly unreadable due to small type and low-contrast thin strokes.
- **Freeze-frame / Three-meter:** Flat sizing, missing depth planes, and static faint perimeter light keep frames below poster quality.

## Problem Ledger changes
- Initialized `P-01`–`P-43` and added `P-U01`; marked `P-01`–`P-05`, `P-07`, `P-08`, `P-10`–`P-15`, `P-17`, `P-21`–`P-23`, `P-27`, `P-28`, `P-32`, `P-33`, `P-36` as `reproduced`, `P-24` as `fixed`, and `P-20` as `in_progress`.

## Before / after
- Baseline stage only (no code changes yet; Phase 1 `contact-before.png` compared against `references/image(20261127-033236).png`).

## Honest known issues
- `docs/phase2/qa/` contains 13×30s MP4s and PNGs; verify whether you want QA MP4s kept in git or gitignored before Stage 6 (per `PHASE2_PROMPT.md` Stage 0.1, binaries/zips go to Releases, so we will keep only lightweight docs/PNGs or gitignore large MP4s if needed).
- `P-U01` (50% GPU on RTX 5070 Ti) only reproduced at 3.16% on this idle single-display test environment; likely spikes with multi-monitor / 240 Hz active lyrics + live Studio previews, which will be profiled and capped in Stage 1.

## Deviations from the prompt
- Used Python (`cv2` + `PIL`) instead of `ffmpeg` for reference frame extraction and 4×3 contact sheets because `ffmpeg` is not installed (logged in `DECISIONS.md`).
- Mapped Stage 0 `K01–K12` onto the existing 20.0 s `DemoFixture` (Demo Fixture v2 is Stage 2A).

## Next stage (after you reply "continue")
- **Stage 1: Stability, Fullscreen, Low-RAM tray (plus GPU idle/frame-pacing cap for `P-U01`):**
  1. Confirm and fix the Fullscreen UI-thread hang/grey-out (`MultiMonitorStageHost._gate` lock vs GPU `Present`/surface lifecycle, `SwapChainDescription1.AlphaMode`, `ID3D11Multithread`, `WM_ERASEBKGND`/`WM_PAINT`), and add one-click **Fullscreen** button + **F11** + **Esc** exit.
  2. Truly unload `StudioWindow` (WPF tree, thumbnails, preview renderer) on Close to tray targeting 35–60 MB, add `--tray` + "Start minimized in tray", and cap idle/preview GPU frame pacing (`P-U01`).
  3. Add automated regression tests for Fullscreen UI responsiveness (≤ 250 ms), tray close/reopen RAM drop, and 3 → 1 → 3 docking.

## Questions
- None blocking. Ready for `"continue"` to begin Stage 1.
