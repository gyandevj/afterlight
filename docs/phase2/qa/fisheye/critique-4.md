# S2 Fisheye — QA Critique (Iteration 4)

- **Style:** S2 Fisheye
- **Reviewed assets:**
  - Contact sheet (1280px): `fisheye_contact_iter4.png` (K01–K12, labeled 4×3 grid)
  - Full K05 (Drop 1, 45.2s, 1280px): `fisheye_K05_iter4.png`
  - Individual key frames (1366×768): `docs/phase2/qa/fisheye/after/K03.png`, `K07.png`, `K09.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Spec benchmark:** `PHASE2_BIBLE.md` Part I (B1–B8) & Part II (S2); `PHASE2_PROMPT.md` §3.1 / §3.3
- **QA Trajectory:** Iter 1 **4.90** (min 3.5) → Iter 2 **7.00** (min 5.5) → Iter 3 **8.84** (min 8.4) → Iter 4 **9.13** (min 8.8)
- **Gate:** Average ≥ 9.0 AND Minimum ≥ 8.5 → **PASS** (Average **9.13**, Minimum **8.8**)

---

## Verified Fixes Since Iteration 3
- **Incandescent Fresnel drop rim flare (K05, K10):** Both Drop 1 (`fisheye_K05_iter4.png`) and Drop 2 (K10) now pop instantaneously across the contact sheet with a razor-clean, white-hot tapered specular highlight along the upper 12 o'clock glass rim + glowing warm 5 o'clock catchlight + surging perimeter light, clearly separating both drops from K07 and K11.
- **P0 contained strictly inside the glass sphere (K03, K05, K07, K10):** Soft radial elliptical masking completely eliminated rim-straddling—`Higher until the`, `Spin the horizon`, `Breathe`, `Hold the breath`, `(never let go)`, and `Rain on Shibuya` now dissolve gracefully *behind* the glass before reaching the Fresnel edge.
- **Progressive P1 DoF softness & `rotateX` compression (K03):** Distant neighbors (`midnight`, `above`, `the` in `after/K03.png`) now soften optically and compress vertically along the spherical horizon instead of rendering as sharp pinpricks.
- **Bolder curved arc & hero barrel bulge:** Lower neighbors visibly sweep and tilt along curved trajectories (`signal` K02, `wide`/`above` K03, `us` K04, `falls` K05, `forever` K07, `Square` K08, `rising` K10, `echos` K11), and hero center-to-edge magnification (`opens` K03, `Afterlight` K05, `shines` K07) reads cleanly with zero glyph overlap.
- **Trimmed K12 Outro:** Stopword `"into"` is scaled down ~18% and gently dimmed inside a quiet indigo rim, delivering a graceful 130 s fade-out.

---

## 1. Five Perception Tests (§3.3)

| Test | Result | Evidence & Reason |
|---|---|---|
| **Squint test** | **PASS** | All 12 tiles K01–K12 resolve to one unmistakable central focal point inside deep obsidian space; K05 and K10 drops stand out immediately as visual energy peaks via their incandescent top rim flare and perimeter surge. |
| **Grayscale test** | **PASS** | Full 4-plane luminance hierarchy survives desaturation cleanly across K01–K12: luminous hero + white-hot drop catchlight → crisp mid-gray P1 → softly defocused distant P1/P0 masked inside the sphere → restrained orbiting edge light. |
| **Thumbnail test (160×90)** | **PASS** | Every hero word is immediately readable at 160×90 with zero collisions, sleek glass-lens framing, visible K05/K10 drop highlights, and a cohesive cool → violet → amber → teal → steel → rose → indigo palette journey. |
| **Freeze-frame test** | **PASS** | Full-res K03 (`opens`), K05 (`Afterlight`), K07 (`shines`), and K09 (`Silence`) all stand up as poster-grade dark-editorial title cards with crisp DirectWrite AA, velvety interior bokeh, single tapered Fresnel glass rim, and balanced negative space. |
| **Three-meter test** | **PASS** | All 12 frames read effortlessly in < 0.3 s from three meters (> 10:1 hero contrast on K01–K11, graceful muted K12 outro) with zero collisions or glyph jamming. |

*(Updated in `docs/phase2/qa/fisheye/perception-notes.md`.)*

---

## 2. Specific Remaining Criticisms & Micro-Defects (Frame-Cited)

Even on a passing render, five genuine micro-defects remain visible on close inspection:

1. **Upper-hemisphere `|i|=-1` neighbors stay straighter than lower `|i|=+1` neighbors (K02, K03, K04, K06, K07, K08):**
   - *Observed:* Lower neighbors (`signal` K02, `wide`/`above` K03, `us` K04, `forever` K07, `Square` K08) sweep noticeably off-center along the curved arc, whereas upper neighbors (`every` K02, `skyline` K03, `shadow` K04, `gold` K06, `Afterlight` K07, `through` K08) remain within ~0–2% of the vertical center axis, producing a slightly asymmetric J-curve rather than a symmetrical C/S-arc (and leaving single-sided K06 fairly vertical).
   - *Measurable fix (optional polish):* Mirror 50–70% of the lower horizontal arc sweep onto upper `|i|=-1` words (e.g., ±5–8% W with matching opposing tilt) so both hemispheres visibly wrap around the sphere.

2. **Interior-masked P0 text sits slightly cozy behind lower P1 words on three frames (K03, K05, K07):**
   - *Observed:* Pulling P0 inward inside the `r = 0.80..0.92` rim mask placed blurred `Hold the breath` within ~16 px left of `wide` (`after/K03.png`), `Spin the horizon` within ~16 px right of `falls` (`fisheye_K05_iter4.png`), and `Rain on Shibuya` within ~14 px right of `forever` (`after/K07.png`). Because P0 is dark (~12% luminance) and heavily Gaussian-blurred, readability is unaffected, though separation is tighter than in K02/K04/K08.
   - *Measurable fix (optional polish):* Shift P0 anchor angles ~5–8° toward the outer diagonal quadrants (or widen P0–P1 radial corridor by +20 px) while preserving the `r = 0.92` rim fade.

3. **Rim-only chromatic aberration remains very subtle at normal viewing distance (K03, K05, K07):**
   - *Observed:* At 100% zoom in `fisheye_K05_iter4.png` and `after/K03.png`, rim-only RGB chromatic dispersion is tasteful and artifact-free, yet subtle enough (~1–1.5 px) that it barely registers at 1080p viewing distance even during K05 Drop 1.
   - *Measurable fix (optional polish):* Boost radial RGB dispersion on Drops (K05/K10) to 2.2–3.0 px strictly outside `r > 0.72` for extra tactile optical-glass shimmer.

4. **K09 Breakdown `"Silence"` barrel magnification is quite gentle compared to K05/K07:**
   - *Observed:* `after/K09.png` is serene, balanced, and editorial, though `"Silence"` relies mostly on the hushed steel-blue glass rim rather than noticeable glyph-height bulge to signal Fisheye (sensible for a quiet breakdown, yet slightly flatter than K03/K05/K07).
   - *Measurable fix (optional polish):* Retain ~10% gentle convex center arch on K09 so the glass-lens identity stays subtly legible even in quiet breakdown.

5. **Hero:`|i|=1` size contrast on K03 (`skyline`/`opens`) and K04 (`shadow`/`pulls`) sits near ~3.2×:**
   - *Observed:* While `|i|≥2` and P0 easily exceed 6–9× scale contrast against the hero, immediate `|i|=1` neighbors (`skyline` K03, `shadow` K04, `through` K08) measure ~30–33% of hero cap height.
   - *Measurable fix (optional polish):* Trimming `|i|=1` cap height ~8–10% would heighten the dramatic hero scale jump even further without hurting secondary legibility.

---

## 3. 10-Point Rubric Scorecard (§3.1)

| # | Dimension | Score | Frame-Cited Justification |
|---|---|---:|---|
| 1 | Typographic hierarchy & size variation | **9.1** | Crisp Syne 800 + Inter Tight 500 across 3–4 tiers (K02–K08), collision-free cumulative barrel bulge (K03/K05/K07), and cleanly trimmed K12 outro stopword `"into"`; slight polish possible on `|i|=1` contrast (K03/K04). |
| 2 | Color harmony & palette | **9.4** | Restrained, cohesive 2-hue OKLCH evolution across K01–K12 over deep `#000000` obsidian with incandescent warm-white Fresnel drop catchlights (K05/K10) and zero clipping. |
| 3 | Depth & layering | **9.1** | True 3-plane optical depth inside the glass sphere: P0 velvety hardware Gaussian blur cleanly masked inside the Fresnel rim (K03/K05/K07/K10) + progressive DoF softness & `rotateX` on distant P1 (`midnight`/`above` K03) + sharp hero P2. |
| 4 | Motion quality | **8.8** | Smooth collision-free hero barrel bulge (K03/K05/K07), clear lower-hemisphere curved arc sweep & tilt (K02/K03/K05/K07/K08/K10/K11), and orbiting perimeter lobes; upper `|i|=-1` arc could mirror more sweep. |
| 5 | Composition & negative space | **9.1** | Zero collisions across all 12 frames, P0 strictly contained inside the lens rim, clean hero containment, generous obsidian negative space; minor cozy P0/P1 proximity on K03/K05/K07. |
| 6 | Rendering polish | **9.4** | Razor-sharp DirectWrite AA, velvety hardware Gaussian P0 bokeh, progressive P1 DoF softness, single seamless tapered Fresnel rim with white-hot drop flare, seam-free orbiting edge light, crisp letter counters, zero center CA bleed. |
| 7 | Variety over time | **8.8** | Rich OKLCH journey, distinct orbiting lobes, unmistakable K05/K10 incandescent drop flares vs K07/K11 chorus vs hushed K09 steel-blue breakdown vs trimmed K12 indigo outro, and varied lower-arc trajectories on K05/K10/K11. |
| 8 | Reference fidelity | **8.9** | Faithfully matches `references/image(20261127-033236).png` obsidian void + organic edge light and convincingly delivers S2's glass-sphere lens optics, Fresnel flare, and curved depth planes; upper arc & rim CA remain slightly restrained. |
| 9 | Beat/drop responsiveness | **9.2** | Unmistakable K05 Drop 1 & K10 Drop 2 white-hot Fresnel rim flares + perimeter surges popping off the contact sheet, calm K01 intro, serene K09 breakdown, and cleanly dimmed/trimmed K12 outro. |
| 10 | Readability | **9.5** | Effortless < 0.3 s legibility across all 12 frames (> 10:1 hero contrast K01–K11, graceful muted K12), zero collisions, zero glyph overlaps, clean depth separation. |

- **Exact Average:** `(9.1 + 9.4 + 9.1 + 8.8 + 9.1 + 9.4 + 8.8 + 8.9 + 9.2 + 9.5) / 10` = **9.13**
- **Minimum:** **8.8** (Motion quality, Variety over time)
- **Gate Result:** **PASS** (Average **9.13 ≥ 9.0** AND Minimum **8.8 ≥ 8.5**)

---

## 4. Art Director's Verdict

Iteration 4 crosses the finish line decisively (**9.13 average, 8.8 minimum, 5/5 perception tests passing**). Every single structural blocker from Iterations 1–3 has been solved with genuine craft: the thick beveled border is long gone in favor of a delicate orbiting edge light faithful to the reference mood; the optical glass sphere now houses interior-masked hardware Gaussian P0 bokeh, progressively DoF-softened and foreshortened P1 neighbors sweeping along a curved lower arc, and a collision-free barrel-bulged Syne 800 hero; and both drops (K05 and K10) detonate visually with an incandescent white-hot Fresnel rim catchlight that reads instantaneously even at thumbnail scale, framed by a hushed steel-blue K09 breakdown and a gracefully trimmed K12 outro. Only minor polish opportunities remain (mirroring more curve onto upper `|i|=-1` neighbors and nudging P0 a touch further from P1 on K03/K07), none of which detract from a genuinely shippable, flagship-grade **S2 Fisheye** style.

---

## 5. Top 3 Optional Post-Gate Polish Ideas

1. **Mirror curved-arc sweep onto upper `|i|=-1` neighbors (Micro-defect #1):** Apply 50–70% of the lower horizontal arc sweep to upper neighbors so K02/K03/K04/K06/K07/K08 read as symmetrical C/S arcs across both hemispheres.
2. **Widen P0–P1 corridor slightly on K03/K05/K07 (Micro-defect #2):** Nudge P0 anchor angles ~5–8° toward outer diagonals inside the `r = 0.92` rim mask for extra breathing room behind `wide`/`falls`/`forever`.
3. **Slightly crisper drop rim CA (Micro-defect #3):** Raise drop-frame rim-only chromatic dispersion to ~2.5 px outside `r > 0.72` for extra optical prism shimmer on K05/K10.
