# S2 Fisheye — QA Critique (Iteration 1)

- **Style:** S2 Fisheye
- **Reviewed assets:**
  - Contact sheet (1280px): `fisheye_contact_iter1.png` (K1–K12, 4×3 grid)
  - Full key frame K05 (Drop 1, 45.2s): `fisheye_K05_iter1.png`
  - Phase 1 baseline: `docs/phase2/qa/fisheye/contact-before.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Spec benchmark:** `PHASE2_BIBLE.md` Part I (B1–B8) & Part II (S2); `PHASE2_PROMPT.md` §3.1 / §3.3
- **Gate:** Average ≥ 9.0 AND Minimum ≥ 8.5 → **FAIL** (Average **4.90**, Minimum **3.5**)

---

## 1. Five Perception Tests (§3.3)

| Test | Result | Evidence & Reason |
|---|---|---|
| **Squint test** | **FAIL** | Blurred heavily, the thick, blazing terracotta-orange beveled border dominates every tile and competes directly with the central white word (completely overpowering K1 and K8). On K3, K4, K6, and K8, medium neighbors merge visually with the hero into a single vertical blur rather than a singular focal point. |
| **Grayscale test** | **FAIL** | Without color, the perimeter frame matches peak hero luminance and steals visual dominance on all 12 frames. K1 (`Afterlight (Showcase)`) nearly vanishes into dark gray; K8 (`Times` vs `through`) loses luminance hierarchy completely; P0 context words disappear into muddy noise. |
| **Thumbnail test (160×90)** | **FAIL** | At 160×90, the thick beveled border consumes ~30% of visual area like a heavy retro bezel. K1 is illegible, K8 is muddy, and K2–K12 collapse into twelve nearly identical brown-framed boxes with a flat white horizontal bar in the middle—no distinctive fisheye lens identity survives. |
| **Freeze-frame test** | **FAIL** | Full-res K05 (`fisheye_K05_iter1.png`) is not poster-worthy: sharp 45° diagonal miter seams cut across all four corners of the border, a murky brown oval smudge sits behind straight un-warped text whose ends poke outside the circle, and two dim brown strings float flatly in the corners. |
| **Three-meter test** | **FAIL (10/12 pass; K1 & K8 fail)** | Hero words on K2–K7 and K9–K12 read within 0.3 s at distance, **but** K1 (`Afterlight (Showcase)`) fails contrast (< 3:1 dark gray on black) and K8 (`Times`) renders as flat unlit gray with weak separation from `through`. |

---

## 2. Harsh, Specific Criticisms (Frame-Cited with Measurable Fixes)

1. **Thick 3D beveled perimeter border with harsh 45° corner miter seams overpowers every frame (K1–K12, full-res K05):**
   - *Observed:* On every tile (and blatantly at 100% zoom in K05), the perimeter light renders as a heavy, opaque-looking brick-orange/pink beveled picture frame (~10–12% of width/height per edge) with sharp 45° diagonal miter creases at all four corners. Even calm frames (K1 Intro, K9 Breakdown) scream at full border brightness. Compare against `references/image(20261127-033236).png`, where the perimeter light is a delicate, asymmetric, softly blooming edge rim hugging obsidian black.
   - *Measurable fix:* Replace/fix the perimeter SDF/gradient falloff so corners wrap smoothly with zero 45° miter seams; tighten the physical light to a 1–3 px luminous core + soft exponential near/far bloom (≤ 5% inner visual bleed at rest, ≤ 35% of hero luminance in calm sections K1/K9), and make orbiting lobe asymmetry visibly evolve across K1–K12.

2. **No genuine fisheye barrel distortion or curved arc — still a flat vertical stack over a muddy brown oval (K2–K12, full-res K05):**
   - *Observed:* In `fisheye_K05_iter1.png`, `"Afterlight"` has dead-straight vertical strokes and a flat horizontal baseline, protruding straight past the left (`A`, `f`) and right (`t`) edges of the circular lens halo with zero curvature. Across K2, K3, K4, K6, K7, K8, and K12, neighbors (`every`/`signal`, `midnight`/`opens`/`wide`, `Every`/`pulls`/`us`, `into`/`tonight`, `road`/`through`/`Square`) sit in a flat centered column—directly violating Bible S2 (*"previous/next words form a curved arc, not a flat column... Never: a flat vertical stack"*). The lens sphere itself reads as a murky brownish-taupe smudge (`~#281A18`) with a faint blurry top-left blob.
   - *Measurable fix:* Apply true spherical barrel distortion (`r' = r(1 + k·r²)`, `k` animated 0.35–0.60, spiking to 0.72 on drops) to the rendered lens layer (P0+P1+P2) so glyphs optically bulge and curve near the lens perimeter; lay P1 neighbors along a genuine curved arc (≥ 6–14% horizontal arc sweep + vertical compression + perspective `rotateX` tilt); replace the murky brown disc with crisp dark glass optics (obsidian center, delicate Fresnel specular rim arc at ≤ 15% opacity, clean lens boundary).

3. **Hero sizing falls short of 15–22% and hero:neighbor contrast violates ≥ 6:1 dramatic hierarchy (K2, K3, K4, K5, K6, K8, K12):**
   - *Observed:* In K5 (`Afterlight`), cap height measures ~13.5% of frame height while `"falls"` sits at ~6.5% (ratio ~2.1:1). In K3 (`skyline` vs `opens`) ratio is ~1.8:1; in K8 (`Times` vs `through`) ratio is ~1.6:1; in K2 (`neon` vs `signal`) ratio is ~2.4:1. Even short 4-letter focus words (`neon` K2, `gold` K6, `into` K12) top out at only ~11–12% of display height rather than swelling to 18–22%.
   - *Measurable fix:* Scale the focus word to 16–22% of display height (letting short/medium words reach 20–22%, width-clamped at 86% only for wide words like `"Afterlight"`), and steepen neighbor decay per Bible S2 (`s(i) = exp(-0.55·|i|^1.3)`) so `|i|=1` neighbors drop to 3.5–5% height (≥ 4–6× smaller than hero) and `|i|≥2` compress to 1.8–2.8% with progressive DoF blur (2–6 px) and luminance falloff.

4. **Zero visible drop impact (K5, K10) and flat section dynamics (K1, K4, K9, K12):**
   - *Observed:* K5 (Drop 1, 45.2s) and K10 (Drop 2, 101.2s) show no lens punch, no rim flare, no scale overshoot, and no perimeter surge—they look practically identical to K11 (Final Chorus) and K7 (Chorus). K4 (Build) shows zero tightening; K9 (Breakdown, 95s) blasts `"Silence"` at full blinding white inside the same loud border as Drop 1; K12 (Outro, 130s) renders a stopword (`"into"`) at full verse energy with zero outro fade.
   - *Measurable fix:* On drops (K5, K10), punch `k` +40%, overshoot hero to max tier (22% height / 86% width), trigger a bright optical rim flare + 3–5 px rim-only chromatic split + perimeter surge; on K4 (Build), tighten lens radius and rim glow; on K9 (Breakdown), dim perimeter glow ≥ 50%, calm `k ≈ 0.25`, isolate `"Silence"` with soft atmospheric glow; on K12 (Outro), decay brightness/glow 40–60% and scale down stopwords appropriately.

5. **Extreme monotony across K1–K12 — single muddy palette and cloned compositions:**
   - *Observed:* Every tile in `fisheye_contact_iter1.png` repeats the exact same muddy orange-terracotta border, murky brown lens circle, and dead-center layout. K5, K10, and K11 are near-identical clones (`Afterlight` + one gray word below). Zero OKLCH hue evolution occurs across the 135 s song (violating Bible B5).
   - *Measurable fix:* Drive seeded phrase-to-phrase OKLCH accent hue drift within Fisheye's safe band (e.g., cool slate-indigo/ice speculars in Verse 1, warm amber-rose flares in Chorus/Drops, deep twilight-violet in Breakdown) and alternate seeded arc sweep/tilt (±8–14° gentle convex/concave bias) so consecutive phrases never clone the same silhouette.

6. **Broken lighting & readability on K1 (Intro) and K8 (Verse 2 `"Times"`):**
   - *Observed:* K1 (`Afterlight (Showcase)`) renders in flat dark gray (`~#555555`) with < 3:1 contrast and zero bloom, directly hitting Bible B2's instant-fail anti-pattern (*"gray low-contrast text on black"*). In K8, the focal word `"Times"` is unlit flat gray (`~#B0B0B0`) with zero bloom while `"through"` matches its luminance—looking like a stuck karaoke wipe or broken focus-state trigger.
   - *Measurable fix:* Lift K1 title luminance to crisp warm-white (≥ 8:1 contrast) with subtle glass bloom on a quiet dark canvas; fix K8 focus-word lighting/karaoke-wipe state so the active word always renders at full ink luminance (`L ≥ 0.96`) with additive halation.

7. **P0 context plane is murky/unblurred and chromatic aberration leaks onto center text (K2–K12, full-res K05):**
   - *Observed:* In `fisheye_K05_iter1.png`, `"Higher until the"` and `"Spin the horizon"` sit at ~6–8% contrast in murky dark brown with sharp pixel edges (0 px DoF blur) and straight baselines—reading as dirty artifacts instead of curved glass-depth planes. Meanwhile RGB chromatic fringing appears on the central `"falls"` neighbor word, contradicting Bible S2 (*"chromatic aberration at the rim only"*).
   - *Measurable fix:* Apply 6–10 px Gaussian DoF blur to P0 words, curve them along the outer spherical meridian at 14–22% opacity tinted to the scene's shadow accent, and mask chromatic aberration radially so it is strictly 0 px inside `r < 0.65` and ramps smoothly toward the lens rim.

8. **Contact sheet omits K01–K12 timestamp labels (QA tooling gap):**
   - *Observed:* Unlike `contact-before.png`, `fisheye_contact_iter1.png` has no `K01 (4.0s)`…`K12 (130.0s)` tile labels required by `PHASE2_PROMPT.md` §3.2 #2.
   - *Measurable fix:* Restore clean corner timestamp labels on the QA contact sheet export.

---

## 3. 10-Point Rubric Scorecard (§3.1)

| # | Dimension | Score | Frame-Cited Justification |
|---|---|---:|---|
| 1 | Typographic hierarchy & size variation | **5.5** | Syne 800 + Inter Tight pairing is right, but hero caps sit at 10–13.5% (K2, K5, K6, K12) instead of 15–22%, hero:neighbor ratio is only 1.6–2.4× (K2, K3, K5, K8), and K12 spotlights stopword `"into"`. |
| 2 | Color harmony & palette | **4.5** | Monotone muddy terracotta/brown across K1–K12 with zero phrase-to-phrase OKLCH hue variation; harsh orange beveled frame clashes with obsidian-dark mood. |
| 3 | Depth & layering | **5.0** | P0/P1/P2 exist on paper, but P0 is murky unblurred brown (K5), P1 lacks DoF blur and `rotateX` foreshortening (K2–K8), and the lens reads as a flat 2D smudge rather than 3D refractive glass. |
| 4 | Motion quality | **5.5** | Subtle neighbor tilt/offset hints at scroll, but frozen frames show rigid vertical stacking, zero dynamic barrel-warp stretch on drops (K5, K10), and a stalled/unlit active wipe on K8 (`Times`). |
| 5 | Composition & negative space | **5.0** | No edge text clipping, but the thick beveled border eats negative space on all 12 frames, K2–K4/K6–K8/K12 repeat a flat vertical column, and K5 `"Afterlight"` pokes past the lens circle. |
| 6 | Rendering polish | **4.5** | Clean DirectWrite AA and working CJK glyphs (K9), ruined by blatant 45° border miter seams (K1–K12, K05), muddy oval banding, milky bloom, and non-rim chromatic fringing on `"falls"` (K5). |
| 7 | Variety over time | **4.0** | All 12 frames look 95% identical in silhouette, border, and color; K5, K10, and K11 are near-clones with no section arc across Intro → Drops → Breakdown → Outro. |
| 8 | Reference fidelity | **4.5** | Thick beveled box wall and flat un-distorted text miss both `references/image(20261127-033236).png` (delicate orbiting edge light in deep obsidian) and Bible S2's glass-sphere distortion spec. |
| 9 | Beat/drop responsiveness | **3.5** | K5 (Drop 1) and K10 (Drop 2) show zero lens punch, rim flare, or scale overshoot vs K7/K11; K4 shows no build tension; K9 Breakdown is as loud as a drop. |
| 10 | Readability | **7.0** | Hero words on K2–K7 and K9–K12 are crisp and collision-free, pulled down by failing low-contrast gray on K1 (`Afterlight (Showcase)`) and unlit gray hero on K8 (`Times`). |

- **Exact Average:** `(5.5 + 4.5 + 5.0 + 5.5 + 5.0 + 4.5 + 4.0 + 4.5 + 3.5 + 7.0) / 10` = **4.90**
- **Minimum:** **3.5** (Beat/drop responsiveness)
- **Gate Result:** **FAIL** (requires Average ≥ 9.0 AND Minimum ≥ 8.5)

---

## 4. Art Director's Verdict

Iteration 1 upgrades the typeface to Syne 800 + Inter Tight and adds a lens backdrop over the bare Phase 1 baseline, yet it completely misses the soul of **S2 Fisheye**. Instead of looking through a crystalline glass sphere floating in obsidian darkness, every frame looks trapped inside a loud, heavy 3D orange beveled picture frame with harsh 45° miter seams at the corners—destroying negative space, killing quiet moments like K1 and K9, and fighting the lyrics for attention. Worse, there is no real fisheye optical warp: `"Afterlight"` in K5 sits dead-flat straight across a muddy brown vignette smudge, neighbors still form a vertical column instead of a curved arc, and Drop 1 (K5) and Drop 2 (K10) are indistinguishable from ordinary chorus frames. Until the beveled perimeter artifact is replaced by a sleek organic edge light, genuine barrel distortion and curved-arc depth planes replace the flat stack, and musical drops/breakdowns actually transform the lens, this style is nowhere near shippable.

---

## 5. Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Fix the perimeter border & implement true spherical fisheye optics + curved arc (Fixes #1, #2, #7):**
   Eliminate the thick 45° mitered border in favor of a delicate, softly blooming orbiting edge light matching `references/image(20261127-033236).png`; apply real barrel distortion (`r' = r(1 + k·r²)`) across the lens layer, arrange P1 neighbors along a curved arc with DoF blur + `rotateX` compression, replace the muddy brown oval with a crisp obsidian glass rim, and restrict chromatic aberration to `r > 0.65`.
2. **Drive real musical section dynamics & OKLCH color evolution across K1–K12 (Fixes #4, #5):**
   Make K5/K10 drops visibly detonate (lens `k` punch, max hero tier, optical rim flare, perimeter surge); make K9 Breakdown genuinely calm and sparse (dimmed border, single glowing `"Silence"`); relax K12 Outro; and vary OKLCH accent hue + seeded arc sweep across phrases so no two sections look like clones.
3. **Hit S2 hero scale (15–22% / ≥ 6:1 ratio) & fix K1/K8 lighting bugs (Fixes #3, #6):**
   Push short/medium focus words to 18–22% of display height with steep exponential neighbor falloff (`exp(-0.55·|i|^1.3)`), fix K8 so `"Times"` lights at full white + additive bloom, and raise K1 intro title contrast to ≥ 8:1.
