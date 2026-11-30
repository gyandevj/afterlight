# S9 Constellation — Iteration 1 Critique

**Subject:** `docs/phase2/qa/constellation/contact-after.png` (Iteration 1, 1920×1080)

## Harsh, Frame-Specific Criticisms
1. **K05 (45.2s) is nearly blank:** At Drop 1 (`t = 45.2s`), `ConstellationSceneRenderer` picked the previous dissipating phrase (`i - 1`) instead of the newly active `"Afterlight falls"` phrase, leaving the center completely empty during the biggest musical impact of the song.
2. **K11 (110.0s) is nearly invisible:** Same forward-loop `activePhrase` bug caused `K11` to render only a faint `"sky"` at the top edge at ~1% alpha instead of `"Afterlight echos wild"`.
3. **K06 (52.0s) hero word overlaps its star:** `"tonight"` (`Inter Tight` 800) is wide enough that `offsetDist` without horizontal box projection places the right side of `"tonight"` directly over the active 4-point star.
4. **K01 (4.0s) is dead black:** During the Intro (`0–8s`), returning early when `activePhrase is null` leaves zero background stardust, making the frame feel static/off.
5. **K10 (101.2s) hero scale:** `"Afterlight"` at Drop 2 is slightly smaller than K06 `"tonight"` and sits high near the top margin.

## Rubric Scores (Iteration 1)
| # | Dimension | Score | Notes |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | 9.0 | Strong 6:1+ contrast in K02–K04, K06–K09 |
| 2 | Color harmony & palette | 9.0 | Clean rose fairy aura + silver-white stars |
| 3 | Depth & layering | 8.0 | K01/K05/K11 missing active plane |
| 4 | Motion quality | 8.5 | Good trails in K07, broken phrase handoff at K05/K11 |
| 5 | Composition & negative space | 7.5 | K06 star/text collision; K05/K11 empty |
| 6 | Rendering polish | 9.0 | No hard ring, crisp AA |
| 7 | Variety over time | 8.5 | 6 shapes visible across K02–K08 |
| 8 | Reference fidelity | 8.0 | Aura matches, but Drop 1 K05 missing |
| 9 | Beat/drop responsiveness | 6.5 | Drop 1 (K05) completely missing |
| 10 | Readability | 7.0 | K05 and K11 unreadable |

**Average:** **8.10 / 10** (Min: **6.5**) — **FAIL** (Gate: avg ≥ 9.0, min ≥ 8.5).

## Art Director's Verdict
The rose fairy aura and 4-point star language are finally on-target, and frames like K03, K07, and K09 look poetic. However, dropping the ball on both Drop 1 (K05) and K11 due to phrase-handoff overlap is unacceptable, and K06's wide hero word colliding with its own star breaks polish. Fix the phrase lookup, add directional box-projection clearance, and keep subtle stardust alive during Intro/gaps.
