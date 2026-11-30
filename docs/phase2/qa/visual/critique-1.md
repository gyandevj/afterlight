# S3 Visual — Iteration 1 Critique

**Subject:** `docs/phase2/qa/visual/contact-after.png` (Iteration 1, 1920×1080)

## Harsh, Frame-Specific Criticisms
1. **Fallback flat ColorEmoji instead of Fluent 3D:** `VisualSceneRenderer` was constructed with `WicFactory == null`, so `RichIconRenderer` never preloaded the 63 bundled MIT `Fluent3D` PNGs and fell back to `Segoe UI Emoji` across all frames.
2. **100% opaque center icons obscuring lyrics (K02–K12):** Because Direct2D `DrawTextOptions.EnableColorFont` ignores brush alpha without `PushLayer`, the `0.05f` P1 background icon and `0.14f` unsung icons rendered at 100% opacity right on top of the words.
3. **Hard-edged brown circle in background (K02–K12):** `P0` used `FillEllipse` with a `SolidColorBrush`, creating a visible sharp circular cutout behind the lyrics.
4. **Unsung words nearly invisible (`0.16f` alpha):** Words like `"home"` (K02), `"bright"` (K03), `"falls"` (K05), `"tonight"` (K06), and `"forever"` (K07) are too dim to read comfortably.
5. **K09 (95.0s) `"Silence"` collides with moon icon:** The 1-word hero layout places the moon too close to `"Silence"`.

## Rubric Scores (Iteration 1)
| # | Dimension | Score | Notes |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | 8.5 | Good T1–T4 sizing, but obscured |
| 2 | Color harmony & palette | 7.5 | Hard brown P0 circle muddies blacks |
| 3 | Depth & layering | 6.5 | P1 icon sits on top of P2 text at 100% alpha |
| 4 | Motion quality | 8.0 | Good spring/wipe concept |
| 5 | Composition & negative space | 6.0 | Center collisions in K02–K12 |
| 6 | Rendering polish | 7.0 | Hard P0 circle edge |
| 7 | Variety over time | 8.0 | Multi-row packing varies nicely |
| 8 | Reference fidelity | 6.5 | Missing Fluent 3D look |
| 9 | Beat/drop responsiveness | 8.0 | Drop 1/2 scale up |
| 10 | Readability | 5.0 | Center icons block lyrics; unsung words too dim |

**Average:** **7.10 / 10** (Min: **5.0**) — **FAIL** (Gate: avg ≥ 9.0, min ≥ 8.5).

## Art Director's Verdict
The multi-row typographic packing has real energy, but two rendering bugs ruined this pass: `Fluent3D` never loaded, and `EnableColorFont` ignored alpha so giant flat emojis stamped right over the lyrics, compounded by a hard-edged `P0` circle. Self-initialize WIC in `RichIconRenderer`, wrap `ColorEmoji` alpha in `PushLayer`, replace `P0` with a true radial gradient, and brighten unsung words.
