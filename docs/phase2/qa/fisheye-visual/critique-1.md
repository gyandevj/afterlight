# S4 Fisheye Visual — Iteration 1 Critique

**Subject:** `docs/phase2/qa/fisheye-visual/contact-after.png` (Iteration 1, 1920×1080)

## Harsh, Frame-Specific Criticisms
1. **Vertical overlap between `d = 0` hero and `d = ±1` neighbors (K02–K08, K10–K12):** `"every"`/`"signal"` overlap `"neon"` (K02), `"skyline"`/`"wide"` overlap `"opens"` (K03), `"shadow"`/`"us"` overlap `"pulls"` (K04), `"falls"` overlaps `"Afterlight"` (K05), `"rising"` overlaps `"Afterlight"` (K10).
2. **Fallback ColorEmoji instead of Fluent 3D:** Same `WicFactory == null` issue prevented `Fluent3D` PNGs from loading, showing flat `Segoe UI Emoji` in K02–K09, K12.
3. **K05/K10/K11 `"Afterlight"` edge tightness:** Wide hero word comes very close to the left/right edges when paired with neighbors.
4. **Steepness of falloff:** `exp(-0.55 * |d|^1.3)` leaves `d = ±1` too large (`~0.58×` hero), contributing to vertical crowding.
5. **K01 (4.0s) dead black:** Intro frame has no subtle ambient presence.

## Rubric Scores (Iteration 1)
| # | Dimension | Score | Notes |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | 8.5 | Strong `Syne` hero, but `d=±1` too close in size |
| 2 | Color harmony & palette | 8.8 | Clean dark stage + warm/cool accents |
| 3 | Depth & layering | 8.5 | Nice CA rim on outer neighbors |
| 4 | Motion quality | 8.5 | Smooth barrel arc |
| 5 | Composition & negative space | 6.5 | Vertical collisions on `d=±1` in 9 of 12 frames |
| 6 | Rendering polish | 8.5 | Crisp AA |
| 7 | Variety over time | 8.5 | Arc alternates per line |
| 8 | Reference fidelity | 8.0 | Needs Fluent 3D icons |
| 9 | Beat/drop responsiveness | 8.5 | K05/K10 surge well |
| 10 | Readability | 7.5 | Hero readable, but `d=±1` collides with hero |

**Average:** **8.18 / 10** (Min: **6.5**) — **FAIL** (Gate: avg ≥ 9.0, min ≥ 8.5).

## Art Director's Verdict
Fisheye Visual is already close to poster-worthy—the `Syne` hero typography and chromatic-aberration outer neighbors feel genuinely editorial. The one glaring flaw is vertical crowding: `d = ±1` neighbors collide with the hero word in almost every frame. Steepen the falloff, add explicit hero vertical clearance, and ensure `Fluent3D` icons load cleanly.
