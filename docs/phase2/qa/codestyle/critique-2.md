# S5 Codestyle — Visual QA Critique (Iteration 2)

- **Style:** `Codestyle` (S5)
- **Reviewed assets:**
  - Contact sheet (Iter 2, K01–K12): `codestyle_contact_iter2.png`
  - Full key frame K05 (Drop 1, 45.2 s): `codestyle_K05_iter2.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Previous Iteration (Iter 1):** Avg 5.48 / Min 3.5 — FAIL
- **Rubric Gate:** Average ≥ 9.0 AND Minimum ≥ 8.5
- **Result:** **FAIL** — **Average: 8.24 / 10.0** · **Minimum: 7.6 / 10.0** *(+2.76 avg / +4.1 min jump; one surgical polish pass from gate)*

---

## Major Wins Since Iteration 1
- **Zero blank active lines:** K05 (`select "Afterligh|`), K10 (`vec3 glow = mix("Afterligh|`), and K11 (`Rise => "Afte|`) all now render active lyrics and glowing red carets cleanly.
- **Night-and-day hierarchy & readability:** Glowing bold active lyric strings cleanly separate from dimmed syntax scaffolding across all 12 frames.
- **Perimeter light & safe-zone minimap:** The perimeter rim now matches `references/image(20261127-033236).png` (thin, organic, warm orbiting glow), and the minimap sits cleanly inside the dark safe zone without colliding with the border.
- **Strong template & palette variety:** 9+ distinct code constructs across K01–K12 (including `finally { fade(...) }` on K12 and minimal `emit("Silence|");` on K09) with alternating cyan/violet aurora accents, plus an awesome teal compile sweep on K10.

---

## Five Perception Tests (Contact Sheet K01–K12)
*(Full perception log in `docs/phase2/qa/codestyle/perception-notes.md`.)*

| Test | Verdict | Concrete Observation |
|---|---|---|
| **Squint** | **PASS** | Every cell K01–K12 now holds a single unmistakable luminous focal point in the dark canvas, framed by a restrained orbiting rim rather than an overpowering beveled border. |
| **Grayscale** | **PASS** | Four distinct luminance steps survive desaturation: glowing active string → mid-gray active bar & prior lyric/scaffolding → dim blurred P0 context → `#000000` canvas. *(Caveat: words within an active string share identical white luminance.)* |
| **Thumbnail (160×90)** | **PASS (borderline)** | Short/medium active lyrics (`neon`, `pulls`, `Afterligh`, `Silence`, `listening`) remain legible and the composition looks sleek and iconic; 3-word active strings (`into gold toni`, `Fade slowly into`) tighten at 160×90 due to uniform word sizing. |
| **Freeze-frame** | **FAIL** | 7/12 frames hold up well (especially K02, K06, K07, K09, K10), but 100% zoom exposes technical seams: stippled multi-tap P0 ghosting + hard horizontal active-line box edges on K05, right-edge P0 clipping on K04, awkward `"Afte|` + skipped line numbers on K11, and an un-faded blazing white K12 outro. |
| **Three-meter** | **PASS** | High-contrast (>14:1) active lyrics read in <0.3 s across all 12 frames with zero active-line edge collisions. |

---

## Harsh, Specific Criticisms (Frame-Cited)

1. **P0 "blur" shows visible multi-tap stippled/crosshatch ghosting at 100% zoom (K05 full-res, K02–K08, K10–K12).**
   - Inspecting `codestyle_K05_iter2.png` at full resolution reveals that the blurred P0 lines (`Phase::Echo => "Hold the breath before t..."`, `;; (emit "Afterlight burns through")`) are NOT smoothly blurred — discrete horizontal/diagonal offset stamps create a rough plaid double-vision texture on every glyph, failing Bible B1 #9 (*"Reward close viewing"*).
   - **Measurable fix:** Render the P0 layer into an offscreen intermediate (or D2D `GaussianBlurEffect` layer per depth band: `stdDev = 2.5 px` for ±1 lines, `5.5 px` for ±2, `9.0 px` for ±3) so distant lines melt into silky optical bokeh with zero multi-tap stippling.

2. **Drop 1 (K05) compile sweep is far too weak compared to Drop 2 (K10), and Build (K04) shows no tightening.**
   - In `codestyle_K05_iter2.png`, the Drop 1 compile sweep at `x ≈ 82.5%` is a faint thin line with an ~8% muddy violet smudge — visually weaker than K10's luminous teal beam and barely distinguishable from verse frames K04/K06/K07. Furthermore, K05 shows minimal camera punch-zoom or caret flash surge, and K04 (Build, 38 s) shows no visible tightening vs K03.
   - **Measurable fix:** Match and exceed K10's luminous compile-sweep intensity on K05 (Drop 1): crisp bright core line (`2–3 px`, `α = 0.85`), rich additive aurora trail (`160–220 px` soft horizontal exponential decay in `glow1/accent1` at `α = 0.45`), active-line aura surge (`×1.6` luminance), caret white-hot flash core (`#FFFFFF` center inside `#FF3B4E` halo), and `1.0 → 1.07` camera punch-zoom on drops (`DropIntensity > 0.2`), plus subtle `1.0 → 1.03` push-in on K04 Build.

3. **Active-line highlight has hard razor-sharp top/bottom box edges instead of a soft feathered aura (K05 full-res, K02–K12).**
   - In `codestyle_K05_iter2.png`, line 56's purple highlight band terminates in razor-sharp horizontal edges (`y ≈ 47.5%` and `y ≈ 57.5%`) and a flat translucent fill, looking like an IDE selection rectangle rather than Bible S5's *"soft active-line aura"*.
   - **Measurable fix:** Replace the flat rectangle with a vertically feathered linear/radial gradient (`0% → 18% → 0%` alpha extending ±35% beyond line height) layered with a tighter soft inner glow behind the active string, so there are zero hard horizontal box lines.

4. **Right-edge P0 clipping persists on K04, and P0/active lines crowd the right margin on K05 and K08.**
   - In **K04**, upper P0 line `Phase::Echo => "Hold the breath before` and lower P0 line `vec3 c = sample("Higher until the walls` extend all the way to `x ≈ 98%` and clip directly into the right perimeter border without ellipsis. In **K05** (`codestyle_K05_iter2.png`), P0 line `vec3 c = sample("Higher until the walls i...");` crosses straight across the vertical compile-sweep line (`x ≈ 82.5%`). In **K08**, active line `93` (`through Times|`) crowds within ~1% of the minimap.
   - **Measurable fix:** Enforce a single strict right-bound clamp (`maxX ≤ 78%` for P0 lines with clean `...` ellipsis truncation, `maxX ≤ 80%` for P1/P2 active lines via continuation wrap or slight font step-down) so zero text ever approaches the minimap (`85%–89%`) or perimeter rim (`91%–100%`).

5. **K12 Outro violates S5's *"closing `}` and caret fade"* contract by blazing at full chorus brightness.**
   - While K12 nicely uses a `finally { // fade out` block with a closing `}`, line `136 fade("Fade slowly into");` renders at **100% peak white bloom** surrounded by 6 full P0 lines — identical visual density and luminance to chorus frames K06/K07, destroying the outro silence/decay mood.
   - **Measurable fix:** In `Outro` (`SectionProgress > 0.35`, K12 = 130 s), drop P0 opacity to near-zero (`α ≤ 0.04`, max 1–2 lines), dim completed `fade("Fade slowly into");` down to calm rested ink (`α ≈ 0.48`, minimal bloom), and make the closing `137 }` + softly fading red block caret (`α ≈ 0.35–0.45`) the poetic final focus.

6. **Skipped gutter line numbers (K08, K11, K12) and missing closing brace on K03 break code authenticity.**
   - Look at the gutter numbering: **K08** jumps `93 → 95` (blank unnumbered line 94), **K11** jumps `121 → 123` (blank unnumbered line 122), and **K12** jumps `136 → 138` (blank unnumbered line 137). Meanwhile **K03** (`35 async Emit(cue) {`) still omits its closing `}` line below line 37.
   - **Measurable fix:** Place closing statements (`}`, `return tone(glow); }`) immediately on `activeLine + 1` with strictly consecutive gutter numbers (matching K06 `60–63` and K10 `110–112`), and add the closing `}` line to K03's async template.

7. **Uniform peak-white bloom across all words in multi-word active strings weakens karaoke focus (K03, K06, K07, K08, K12).**
   - In K03 (`"skyline opens|`), K06 (`"into gold toni|`), K07 (`"Afterlight shines|`), K08 (`"through Times|`), and K12 (`"Fade slowly into"`), every word inside the active string glows at identical 100% white brightness — removing the crisp contrast between the *currently-sung word* (and important hero words) vs already-sung words/stopwords (`into`, `through`). Also, keywords (`from`, `select`, `struct`, `WHERE`) lack S5's subtle luminance glow.
   - **Measurable fix:** Keep already-sung words in the active string at luminous warm-white (`α = 0.78`, light bloom) while pushing the **currently-sung active word** to `α = 1.0`, `+4%` weight/scale pop, and full aurora bloom (`#FFFFFF` + `#7A6BFF`/`accent1` halation); add a subtle `α = 0.12` luminance halo on syntax keywords so they feel projected rather than flat.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Frame-Cited Justification |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | **8.3** | Strong 4-step separation (P2 lyric > P1 code > P0 blurred > T0 gutter) across K02–K12; docked for uniform peak-white weight across multi-word active strings (K03/K06/K07/K08/K12) and skipped line numbers (K08/K11/K12). |
| 2 | Color harmony & palette | **8.6** | Restrained Obsidian Aurora hues harmonize cleanly with thin warm rim (K02–K10); docked for K05's muddy faint sweep tint, flat keyword fills, and dull sharp-edged active bar. |
| 3 | Depth & layering | **8.0** | Genuine 3-plane layering (P0/P1/P2 + safe minimap) reads across K02–K12; docked because K05 full-res shows stippled multi-tap pseudo-blur ghosting instead of true Gaussian DoF. |
| 4 | Motion quality | **8.2** | Clean typing sync across all 12 frames (zero stalled blank lines) and crisp K10 sweep; docked for weak K05 drop energy/punch-zoom, static K04 build, and un-faded K12 outro. |
| 5 | Composition & negative space | **7.8** | Safe-zone minimap and K01/K09 negative space excel; docked for right-edge P0 clipping on K04, unclosed `{` on K03, skipped blank lines on K08/K11/K12, and fixed identical anchor across K02–K12. |
| 6 | Rendering polish | **7.8** | Crisp DirectWrite AA and lush active text bloom; docked for visible stippled P0 ghosting and razor-sharp top/bottom active-bar edges at 100% zoom (`codestyle_K05_iter2.png`). |
| 7 | Variety over time | **8.8** | 9+ distinct authentic templates with zero consecutive repeats and cyan/violet accent rotation (K01–K12); only held back from 9.5 by identical static framing anchor on K02–K12. |
| 8 | Reference fidelity | **8.4** | Clean rim, deep obsidian canvas, and glowing hero type closely match `references/image(20261127-033236).png`; docked for K12 missing true outro decay/closing-brace focus and K05 weak sweep. |
| 9 | Beat/drop responsiveness | **7.6** | K10 Drop 2 teal compile beam is strong, but K05 Drop 1 sweep is barely visible (~8% smudge) with weak drop punch, K04 Build doesn't tighten, and K12 Outro stays at chorus energy. |
| 10 | Readability | **8.9** | All 12 frames read in <0.3 s at >14:1 active contrast with zero active-line collisions; slight deduction for uniform word luminance inside 3-word strings and K04 clipped P0 text. |

- **Exact Average:** `(8.3 + 8.6 + 8.0 + 8.2 + 7.8 + 7.8 + 8.8 + 8.4 + 7.6 + 8.9) / 10` = **8.24 / 10.0**
- **Minimum:** **7.6 / 10.0** (Beat/drop responsiveness)
- **Gate Status:** **FAIL** *(needs Avg ≥ 9.0 and Min ≥ 8.5)*

---

## Art Director's Verdict
Iteration 2 is a massive turnaround — jumping nearly three full rubric points from a broken prototype (5.48) to an unmistakably sleek, readable, cinematic code visualizer (8.24). The perimeter light now evokes the reference's quiet luxury, all twelve frames display legible blooming lyrics with zero blank-line stalls, the minimap sits cleanly inside the dark safe zone, and K10's teal compile sweep proves how good this style can look when everything clicks. What keeps it below the 9.0/8.5 sign-off gate are close-inspection polish seams and section-energy imbalances: at 100% zoom, the P0 blur reveals rough multi-tap crosshatch ghosting and the active-line aura exposes hard rectangular top/bottom edges; K04 still clips P0 text at the right border; K05 (Drop 1) whispers where K10 roars; K08/K11/K12 skip gutter line numbers; and K12 blasts full-brightness white text instead of dissolving into a closing `}` outro fade. Fix these targeted seams in Iteration 3 and S5 Codestyle will clear the 9.0/8.5 bar decisively.

---

## Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Upgrade P0 to true Gaussian DoF blur + feather the active-line aura vertically (fixes K05 full-res, K02–K12 — lifts Rendering Polish, Depth, Freeze-frame test to ≥ 9.0).**
   - Replace the multi-tap stippled P0 text approximation with a true D2D Gaussian blur pass per depth tier (`2.5 / 5.5 / 9.0 px`) and replace the hard-edged active-line rectangle with a smoothly feathered vertical aurora gradient + subtle keyword glow.
2. **Boost Drop 1 (K05) compile sweep/punch + implement true K12 Outro decay & K04 Build push-in (fixes K04, K05, K12 — lifts Beat/Drop from 7.6 → 9.0+, Reference Fidelity, Motion).**
   - Give K05 the same bold luminous compile beam + additive trailing aurora glow as K10 (plus white-hot caret flash and `1.0 → 1.07` punch-zoom), add subtle build push-in on K04, and dim K12's completed line/P0 clutter so the closing `}` + fading caret carry the quiet outro.
3. **Clamp P0 right margin (`≤ 78%`), fix consecutive line numbers + K03 closing `}`, and differentiate active-word vs sung-word luminance (fixes K03, K04, K06–K08, K11–K12 — lifts Composition, Hierarchy, Readability to ≥ 9.0).**
   - Strictly truncate P0 lines at `x ≤ 78%` with `...` (eliminating K04 edge clipping and K05 sweep overlap), remove unnumbered blank gaps before `}` (`93→94`, `121→122`, `136→137`) + close K03's `{`, and dim already-sung words inside the active string to `α ≈ 0.78` so the currently-sung word pops with unmistakable karaoke focus.
