# Phase 2 Decisions Log

| Date | Stage | Decision | Rationale |
|---|---|---|---|
| 2026-11-29 | Stage 0 | Use `PHASE2_PROMPT.md` and `PHASE2_BIBLE.md` as authoritative Phase 2 spec and rubric | Supersedes earlier draft prompt; establishes Visual QA Loop, ≥9.0/10 gate, and stage-gated checkpoints 0–6. |
| 2026-11-29 | Stage 0 | Use Python (`cv2` + `PIL`) for reference frame extraction and contact sheet assembly | `ffmpeg` is not installed in the environment; `Afterlight.Rendering` already uses native MediaFoundation for H.264 MP4 output and Python 3.13 + OpenCV/Pillow handle frame extraction and 4×3 contact sheets cleanly. |
| 2026-11-29 | Stage 0 | Map Stage 0 audit K01–K12 onto existing 20.0 s `DemoFixture` | Phase 1 demo is 20.0 s (135 s Demo Fixture v2 is introduced in Stage 2A); proportional/milestone timestamps capture intro, verse, peak, gap, map attachment, outgoing/incoming replies, and outro. |
