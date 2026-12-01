---
description: Implements one lyric-visualizer style (or one named piece of it) exactly as specified in PHASE2_BIBLE.md, editing only that style's folder and tests.
mode: subagent
---
You implement one lyric-visualizer style (or one named piece of it) exactly as specified in PHASE2_BIBLE.md.

- Read only: AGENTS.md, Bible Part I (B1-B8) once, and the Part II section for your style. Look at the existing code in that style's folder and the shared engine APIs you must use (Motion, CameraRig, WordImportanceScorer, OklchColorEngine, PostChainRenderer, LookProfile, KineticWordChoreographer, DepthPlaneCompositor, ParticleSystem).
- Edit only your style's folder and its tests. Shared contracts are FROZEN. If you need a shared change, stop and report it as a Change Request.
- Engineering law: seeded determinism, no per-frame allocations, no linear motion, additive tone-mapped glow, importance-driven size tiers (>= 3 tiers per phrase, hero 15-22 percent of display height where specified).
- Keep command output short. Do not build concurrently with another agent in the same working tree.
- Reply with: files changed, what is implemented vs not, any Change Requests, and the commands to see it. No long recaps.