# S2 Fisheye — QA Critique (Iteration 2)

- **Style:** S2 Fisheye
- **Reviewed assets:**
  - Contact sheet (1280px): `fisheye_contact_iter2.png` (K01–K12, labeled 4×3 grid)
  - Full key frame K05 (Drop 1, 45.2s): `fisheye_K05_iter2.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Spec benchmark:** `PHASE2_BIBLE.md` Part I (B1–B8) & Part II (S2); `PHASE2_PROMPT.md` §3.1 / §3.3
- **Progress vs Iter 1:** Average **4.90 → 7.00** (+2.10); Minimum **3.5 → 5.5** (+2.00)
- **Gate:** Average ≥ 9.0 AND Minimum ≥ 8.5 → **FAIL** (Average **7.00**, Minimum **5.5**)

---

## What Improved Since Iteration 1
- **Perimeter light:** The ugly 45° beveled picture frame is gone—replaced by a smooth, organic, rounded-corner orbiting light closely matching `references/image(20261127-033236).png` with visible dimming in calm sections (K01, K09, K12) and surges on drops (K05, K10).
- **Color evolution:** Strong OKLCH palette journey across the 135 s song (cool cyan K02–K03 → twilight violet K04 → warm amber-bronze K05–K07 → emerald teal K08 → muted steel-blue K09 → warm rose-amber K10–K11 → indigo K12).
- **K01 & K08 fixed:** K01 (`Afterlight (Showcase)`) now has crisp > 8:1 contrast on obsidian; K08 (`Times`) is properly lit with full white ink and bloom.
- **P0 depth blur & labeled sheet:** P0 context text now has real DoF blur and clean accent tinting; K01–K12 timestamp labels are restored.

---

## 1. Five Perception Tests (§3.3)

| Test | Result | Evidence & Reason |
|---|---|---|
| **Squint test** | **FAIL (10/12 pass; K04 & K06 fail)** | The perimeter light no longer steals focus, so 10 frames isolate one clear focal point. However, on **K04** (`shadow` overlapping `pulls`) and **K06** (`gold` buried behind `tonight`), the colliding neighbor merges with the hero into a single lumpy focal blob. |
| **Grayscale test** | **PASS (caveat: K04/K06 overlap)** | Luminance hierarchy now survives desaturation across all 12 frames (including K01 and K08): hero white cleanly outranks mid-gray P1, soft P0, subtle glass rim, and restrained edge light. Only K04/K06 physical overlaps muddy local separation. |
| **Thumbnail test (160×90)** | **PASS (caveat: K06 overlap)** | Every hero word is immediately readable at 160×90, the orbiting edge glow frames each tile cleanly, and the section-by-section color shift looks cohesive. K06 (`gold` poking out behind `tonight`) and the fused `ht` on K05/K10/K11 remain visible blemishes. |
| **Freeze-frame test** | **FAIL** | Full-res K05 (`fisheye_K05_iter2.png`) is not poster-worthy: glyphs inside `"Afterlight"` smash into one another (`A` into `f`, `h` fused into `t`) with erratic vertical baseline jumps (`l`/`i` shooting above `e`/`r`), and both ends protrude outside the glass circle. K03, K04, K06, and K08 all exhibit blatant word-on-word collisions. |
| **Three-meter test** | **PASS (11/12; K06 impeded)** | Hero lyrics read in < 0.3 s on 11/12 frames (K01 and K08 are fully fixed). K06 readability is cluttered by `"gold"` sitting behind `"tonight"`, and fused `"ht"` in K05/K10/K11 adds slight split-second friction. |

*(Detailed notes logged in `docs/phase2/qa/fisheye/perception-notes.md`.)*

---

## 2. Harsh, Specific Criticisms (Frame-Cited with Measurable Fixes)

1. **Catastrophic P2–P1 and P1–P0 text collisions across 4 key frames (K03, K04, K06, K08):**
   - *Observed:*
     - **K06 (52s):** `"gold"` (P1) collides directly behind `"tonight"` (P2), with `"tonight"` slicing across the lower half of `"gold"`.
     - **K04 (38s):** `"shadow"` (P1) overlaps the top edge/bloom of `"pulls"` (P2), AND `"us"` (P1) collides directly with `"Higher until the"` (P0) at bottom-right.
     - **K03 (26s):** `"Hold the breath"` (P0) collides head-on with `"wide"` (P1) at bottom-left (`"Hold the breathwide"`), while `"skyline"` nearly grazes `"opens"`.
     - **K08 (80s):** `"Square"` (P1) touches `"Phone glows like"` (P0) at bottom-right.
   - *Measurable fix:* Compute vertical neighbor positions dynamically from the actual rendered hero height (`|y_1| ≥ heroHeight * 0.58 + neighborHeight * 0.65 + 16 px` at 1080p) so P1 never touches P2 regardless of word height/font ascenders; enforce a non-overlapping bounding-box exclusion zone (≥ 24 px margin) pushing P0 context lines to clear outer lens quadrants away from all active P1 words.

2. **Broken per-glyph fisheye warp causes severe glyph collisions and ransom-note baseline jumps (K05, K06, K07, K10, K11):**
   - *Observed:* At 100% zoom in `fisheye_K05_iter2.png`, `"Afterlight"` has smashed, overlapping glyphs: the right leg of `A` cuts into `f`, `f-t` and `e-r` jam together, and `h` + `t` fuse completely into an unreadable white blob at the right end. Simultaneously, the baseline jumps unevenly (`l`/`i` launch upward above `e`/`r`, `A` and `t` dip small and jagged with slight edge stair-stepping), and milky hero bloom fills interior letter counters (`e`, `g`, `h`). The same jamming appears in K10/K11 (`Afterlight`), K06 (`tonight`), and K07 (`shines`).
   - *Measurable fix:* Replace independent per-glyph box scaling with either (a) a **true continuous 2D pixel-shader barrel warp** (`r' = r(1 + k·r²)`) over a 2× oversampled clean DirectWrite text layer so stems and kerning curve organically with zero glyph collisions and razor-clean anti-aliasing, OR (b) cumulative magnified-advance layout (`x += adv_i * scale_i * 1.04`) on a smooth continuous baseline arc so adjacent glyph bounding boxes maintain ≥ 2 px separation; tighten hero bloom radius/threshold so letter counters stay crisp.

3. **Focus words protrude outside the glass sphere & lens rim has double-stroke artifacts (K02–K12, full-res K05):**
   - *Observed:* In `fisheye_K05_iter2.png`, `"Afterlight"` (`A`, `f` on left; `t` on right) extends straight beyond the circular lens boundary without clipping or edge refraction, breaking the optical glass-sphere illusion. The same overhang occurs in K03 (`opens`), K07 (`shines`), K08 (`Times`), K09 (`Silence`), K10, and K11. Additionally, the top (12 o'clock) and bottom-right (5 o'clock) lens rim shows an offset twin-line double-stroke artifact, while the lens interior still holds a slightly flat murky brown fill.
   - *Measurable fix:* Enlarge the glass lens diameter horizontally (or clamp hero text width to ≤ 88% of the inner lens diameter, e.g., lens width ~78–84% of canvas width) so the hero word sits *inside* the glass sphere; replace the twin-stroke ellipse with one seamlessly tapered Fresnel specular rim + deeper obsidian interior tint (`L ≤ 0.08`) + genuine rim-only RGB chromatic split (2–4 px strictly outside `r > 0.68`).

4. **Neighbors still form a vertical stack rather than a curved spherical arc with `rotateX` and DoF blur (K02, K03, K04, K06, K07, K08, K12):**
   - *Observed:* Across K02–K08 and K12, P1 neighbors (`every`/`signal`, `midnight`/`skyline`, `Every`/`shadow`, `into`/`gold`, `Afterlight`/`forever`, `road`/`through`/`Square`, `slowly`/`night`) remain stacked nearly vertically down the center column with negligible x-curvature, zero perspective `rotateX` vertical compression, and zero distance-based DoF blur—violating Bible S2 (*"previous/next words form a curved arc, not a flat column... perspective rotateX, opacity and blur falloff"*).
   - *Measurable fix:* Position P1 neighbors along a seeded spherical arc (`x_arc = ±(0.09..0.15 * W) * sin(i * 0.72)` alternating arc sweep per phrase), apply perspective vertical foreshortening (`scaleY = cos(|i| * 0.38)`), steepen exponential height decay (`exp(-0.55·|i|^1.3)` so `|i|=1` sits at ~22–28% of hero cap height), and add progressive 1.5–4 px Gaussian DoF blur by distance `|i|`.

5. **Drops (K05, K10) still lack unmistakable optical punch vs Final Chorus (K11), while K09 Breakdown and K12 Outro run too hot:**
   - *Observed:* While the perimeter light and rim glow do brighten on K05 and K10, the interior hero (`"Afterlight"`) looks almost identical in energy and scale to K11 (`"Afterlight"`), lacking a dramatic drop signature (lens punch-inward magnification, anamorphic specular rim flare, rim chromatic burst). Conversely, K09 (`"Silence"` at 95s breakdown) still blazes at full 100% chorus-level white bloom, and K12 (`"into"` at 130s outro) blasts a stopword at ~18% height and full verse brightness 5 seconds before song end.
   - *Measurable fix:* On Drops (K05, K10), punch lens curvature `k` up +35%, expand lens radius +6%, add a crisp horizontal/arc anamorphic specular rim flare and 3.5 px rim chromatic aberration; on K09 Breakdown, soften hero luminance/bloom by ~25% (keeping contrast > 10:1) for serene restraint; on K12 Outro, cap stopword scale (≤ 12% height) and attenuate overall opacity/glow by 40% to visually convey outro decay.

6. **P0 context lines slice straight across the curved lens boundary (K05, K06, K07, K10):**
   - *Observed:* In `fisheye_K05_iter2.png`, `"Spin the horizon"` and `"Higher until the"` are straight tilted bars cutting directly over the curved rim edge (same for `"Break every frame"` in K10 and `"Rain on Shibuya"` in K07).
   - *Measurable fix:* Softly mask/fade P0 context words at the outer lens radius (`smoothstep` radial alpha fade) and apply subtle arc curvature so they read as submerged inside the glass sphere rather than floating stickers on top of it.

---

## 3. 10-Point Rubric Scorecard (§3.1)

| # | Dimension | Score | Frame-Cited Justification |
|---|---|---:|---|
| 1 | Typographic hierarchy & size variation | **6.5** | Strong hero scale (15–20% on K02–K09/K12) and fixed K01/K08, held back by severe per-glyph kerning collisions (`A-f`, `h-t` in K05/K10/K11), uneven baselines, and K12 inflating stopword `"into"` taller than Drop 1. |
| 2 | Color harmony & palette | **8.5** | Clean OKLCH section evolution (cyan → violet → amber → teal → steel → rose-amber → indigo) over true `#000000` black; minor deduction for slightly murky warm-brown lens fill in K05/K06/K10. |
| 3 | Depth & layering | **7.0** | Real P0 DoF blur and crisp glass rim arcs add depth over Iter 1, but P1 lacks DoF blur and `rotateX` foreshortening, hero ends stick outside the glass circle (K05/K07–K11), and P0 straight lines slice across the rim. |
| 4 | Motion quality | **6.5** | Orbiting perimeter lobes and optical bulge intent are visible, but per-glyph barrel warp breaks down into jittery/colliding glyph tiles (`Afterlight` K05/K10/K11) and P1 neighbors lack curved-arc trajectory. |
| 5 | Composition & negative space | **5.5** | Clean negative space restored by fixing the border, **severely penalized** by direct text collisions on 4 frames: K06 (`gold`/`tonight`), K04 (`shadow`/`pulls` & `us`/`Higher`), K03 (`Hold the breath`/`wide`), K08 (`Square`/`Phone`), plus vertical neighbor stacking. |
| 6 | Rendering polish | **7.0** | Perimeter light is smooth and seam-free (huge fix!), P0 blur is clean; penalized by fused/jagged warped glyphs (`A`, `ht` in K05), over-thick hero bloom filling counters (`e`, `g`, `h`), and double-stroke rim at 12/5 o'clock. |
| 7 | Variety over time | **7.5** | Strong color and perimeter lobe variation across K01–K12 plus P0 corner flip on K11; spatial lens radius, vertical neighbor column, and K05/K10/K11 silhouettes still repeat too predictably. |
| 8 | Reference fidelity | **7.2** | Perimeter glow and obsidian atmosphere now track `references/image(20261127-033236).png` well; still misses Bible S2's continuous optical refraction, curved arc, lens containment, and crisp rim-only CA. |
| 9 | Beat/drop responsiveness | **7.0** | Perimeter/rim dimming on K01/K09 and surges on K05/K10 are now clearly visible, but K05/K10 hero/lens lacks unmistakable drop punch vs K11, K09 `"Silence"` blazes too hot, and K12 Outro doesn't fade. |
| 10 | Readability | **7.3** | K01 and K08 are fully fixed with > 7:1 contrast across all 12 hero words; pulled down by K06 `"gold"` colliding behind `"tonight"`, K04/K03 collisions, and fused `"ht"` in K05/K10/K11. |

- **Exact Average:** `(6.5 + 8.5 + 7.0 + 6.5 + 5.5 + 7.0 + 7.5 + 7.2 + 7.0 + 7.3) / 10` = **7.00**
- **Minimum:** **5.5** (Composition & negative space)
- **Gate Result:** **FAIL** (requires Average ≥ 9.0 AND Minimum ≥ 8.5)

---

## 4. Art Director's Verdict

Iteration 2 is a **night-and-day leap** from Iteration 1 (+2.10 average): the hideous beveled border is gone, the orbiting perimeter light finally breathes like the reference mood, the OKLCH color journey across sections is genuinely tasteful, and both K01 and K08 are fixed. However, **you cannot ship a lyric visualizer with letters smashing into each other and lyric words colliding on screen.** At 100% zoom in K05, `"Afterlight"` looks like a mangled per-glyph transform where `h` and `t` fuse into a blob and `l`/`i` hop vertically off the baseline, while both ends poke outside the glass sphere; worse, K06 (`gold` buried behind `tonight`), K04 (`shadow` crashing into `pulls` + `us` hitting P0), K03 (`Hold the breathwide`), and K08 (`Square`/`Phone`) suffer blatant text collisions. Fix the continuous barrel-warp math (zero glyph collision, contained inside the glass sphere), enforce collision-free curved-arc spacing for P1/P0 with real `rotateX` + DoF blur, and dial in unmistakable drop flare / breakdown restraint—and Iteration 3 has a genuine shot at clearing the 9.0 / 8.5 gate.

---

## 5. Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Fix the fisheye barrel warp & contain the hero cleanly inside the glass sphere (Fixes #2, #3):**
   Replace colliding per-glyph scaling with a smooth continuous barrel warp (2× oversampled pixel displacement or cumulative magnified-advance layout on a smooth baseline arc) so `"Afterlight"` (K05/K10/K11) has zero glyph overlap (`A-f`, `h-t`) and razor-sharp counters; widen the lens / clamp hero width to ≤ 88% of lens diameter so text stays inside the sphere, clean up the twin-line rim stroke into one tapered Fresnel specular highlight, and add crisp 2–4 px rim-only CA (`r > 0.68`).
2. **Eliminate all text collisions (K03, K04, K06, K08) & curve P1 neighbors on a real spherical arc (Fixes #1, #4, #6):**
   Compute P1 vertical spacing dynamically from actual rendered hero height (`≥ heroH*0.58 + neighborH*0.65 + 16 px`) and enforce P0/P1 bounding-box exclusion zones so zero words ever touch; sweep P1 along a seeded curved arc (`x = ±9–15% W * sin(i*0.72)`) with `rotateX` vertical compression and progressive 1.5–4 px DoF blur; softly mask P0 inside the sphere rim.
3. **Sharpen section dynamics: unmistakable K05/K10 drop flare, serene K09 breakdown, decaying K12 outro (Fix #5):**
   Add a dramatic optical drop punch on K05/K10 (lens radius +6%, barrel `k` spike, anamorphic rim flare, rim CA burst), calm K09 `"Silence"` bloom/luminance by ~25%, and scale down/fade K12 Outro (`"into"` ≤ 12% height, −40% glow/opacity).
