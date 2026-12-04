# S2 Fisheye — QA Critique (Iteration 3)

- **Style:** S2 Fisheye
- **Reviewed assets:**
  - Contact sheet (1280px): `fisheye_contact_iter3.png` (K01–K12, labeled 4×3 grid)
  - Full K05 (Drop 1, 45.2s, 1280px): `fisheye_K05_iter3.png`
  - Individual key frames (1366×768): `docs/phase2/qa/fisheye/after/K03.png`, `K07.png`, `K09.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Spec benchmark:** `PHASE2_BIBLE.md` Part I (B1–B8) & Part II (S2); `PHASE2_PROMPT.md` §3.1 / §3.3
- **Progress vs Iter 2:** Average **7.00 → 8.84** (+1.84); Minimum **5.5 → 8.4** (+2.90); Perception tests **3/5 → 5/5 PASS**
- **Gate:** Average ≥ 9.0 AND Minimum ≥ 8.5 → **FAIL** (Average **8.84**, Minimum **8.4** — 0.16 avg / 0.10 min shy)

---

## Verified Fixes Since Iteration 2
- **Zero glyph collisions & full lens containment:** Cumulative magnified glyph advances completely eliminated the `A-f`/`h-t` kerning crashes on `"Afterlight"` (K05, K10, K11) and tightened letter counters cleanly (`e`, `g`, `h`, `o`, `p`, `s`). Every hero word across K01–K12 now sits cleanly *inside* the widened elliptical glass sphere.
- **Zero P2–P1 and P1–P0 text collisions:** All four Iteration 2 collision frames (K03 `Hold the breath`/`wide`, K04 `shadow`/`pulls` & `us`/`Higher`, K06 `gold`/`tonight`, K08 `Square`/`Phone`) are 100% resolved with generous breathing room.
- **Hardware `GaussianBlur` on P0:** Text stippling is gone; P0 phrases (`Higher until the`, `Spin the horizon`, `Breathe`, `Rain on Shibuya`) render with silky optical bokeh.
- **Single tapered Fresnel rim & rim-only CA:** Twin-line rim stroke artifacts at 12/5 o'clock are gone; replaced by one clean tapered specular highlight. Center P1 text (`falls`, `skyline`, `Afterlight`, `forever`) is razor-sharp with zero CA bleed.
- **Section dynamics & K12 outro:** K09 (`Silence`) is serene and uncluttered, K10 Drop 2 surges dramatically in radiant rose-amber right after K09, and K12 (`into`) is cleanly dimmed for the outro.

---

## 1. Five Perception Tests (§3.3)

| Test | Result | Evidence & Reason |
|---|---|---|
| **Squint test** | **PASS** | Every single tile K01–K12 isolates one unmistakable central focal point inside deep obsidian space with a restrained orbiting edge glow. All K04/K06 merging blobs are gone. |
| **Grayscale test** | **PASS** | Desaturated, all 12 frames maintain clean 4-step luminance hierarchy: luminous P2 hero (softened on K12 outro) → clean mid-gray P1 → silky blurred P0 → delicate Fresnel glass rim and restrained edge light. |
| **Thumbnail test (160×90)** | **PASS** | All 12 hero words read immediately at 160×90 with zero collisions, sleek glass-lens framing, and a cohesive cool → violet → amber → teal → steel → rose → indigo palette journey. |
| **Freeze-frame test** | **PASS** | Full-res K03 (`opens`), K05 (`Afterlight`), K07 (`shines`), and K09 (`Silence`) all stand up as clean, frameable dark-editorial title cards with sharp AA, velvety bokeh, and balanced negative space. |
| **Three-meter test** | **PASS** | All 12 hero lyrics read effortlessly in < 0.3 s at distance (> 10:1 contrast on K01–K11, clean muted ~7–8:1 on K12 outro) with zero glyph jamming or clutter. |

*(Logged in `docs/phase2/qa/fisheye/perception-notes.md`.)*

---

## 2. Harsh, Specific Criticisms (Frame-Cited with Measurable Fixes)

1. **The "Fisheye" curved arc on P1 neighbors is still far too shy — reads mostly as a centered vertical column (K02, K04, K06, K07, K08, K12):**
   - *Observed:* While K03 (`midnight`/`skyline`/`opens`/`wide`/`above`) hints at a slight leftward bend at the bottom, K02 (`every`/`neon`/`signal`), K04 (`Every`/`shadow`/`pulls`/`us`), K06 (`into`/`gold`/`tonight`), K07 (`Afterlight`/`shines`/`forever`), K08 (`road`/`through`/`Times`/`Square`), and K12 (`Fade`/`slowly`/`into`/`night`) keep `|i|=1` neighbors within ~2–4% of the horizontal center axis. At contact-sheet scale, 7 of 10 multi-word frames still read as a nearly vertical centered stack rather than words sweeping along a convex glass arc (Bible S2: *"previous/next words form a curved arc, not a flat column"*).
   - *Measurable fix:* Increase P1 C-arc horizontal displacement from ~2–4% to **8–13% of display width** on `|i|=1` and **14–20%** on `|i|=2` (alternating seeded left/right concave sweep per phrase), paired with visible `rotateX` vertical foreshortening (`scaleY` 0.75–0.85 at `|i|=1`, 0.58–0.70 at `|i|=2`) so the spherical arc is unmistakable at first glance.

2. **Hero barrel curvature & rim chromatic dispersion are too conservative on wide words (K05, K07, K09):**
   - *Observed:* Removing the glyph-overlap bug made `"Afterlight"` (K05), `"shines"` (K07), and `"Silence"` (K09) super clean, **but** the optical barrel distortion itself now looks very timid (~8–10% center-vs-edge vertical bulge, nearly flat baseline). On K07 (`after/K07.png`) and K09 (`after/K09.png`), the hero reads mostly like regular flat Syne inside an oval frame rather than optically magnified text curving across a glass sphere, and rim-only chromatic aberration is barely perceptible even at 100% zoom on K05 (`fisheye_K05_iter3.png`).
   - *Measurable fix:* Increase center-to-rim radial magnification curve by +25% (e.g., center glyphs 1.18× → outer glyphs 0.86× with subtle smooth parabolic baseline arch/bowl and slight radial outer-glyph slant ±2–3°, preserving cumulative advance spacing so zero collisions recur), and make rim-only RGB chromatic dispersion clearly visible (2–3.5 px split strictly outside `r > 0.70`, peaking on K05/K10 drops).

3. **P0 blurred context phrases still straddle across the sharp Fresnel glass rim into the outer void (K03, K05, K07, K10):**
   - *Observed:* In `fisheye_K05_iter3.png`, `"Higher until the"` (top-left) starts outside the dark glass oval and crosses straight across the crisp upper-left Fresnel rim; `"Spin the horizon"` (bottom-right) cuts across the lower-right golden rim. The same rim-straddling occurs on `after/K03.png` (`Breathe`, `Hold the breath`), `after/K07.png` (`(never let go)`, `Rain on Shibuya`), and K10 (`Break every frame`). Crossing the sharp lens edge breaks the illusion that P0 lies submerged *behind* the glass.
   - *Measurable fix:* Constrain P0 placement ~6–10% further inward or apply a radial elliptical opacity clip/mask (`smoothstep` falloff from `r = 0.82` to `r = 0.96` of lens radius) so P0 words dissolve gracefully *inside* the glass sphere instead of crossing over the Fresnel edge.

4. **Abrupt depth-of-field jump between razor-sharp P1 and heavy-blur P0, plus tiny pinprick `|i|≥3` specks (K02, K03, K08):**
   - *Observed:* In `after/K03.png`, `skyline` and `wide` (`|i|=1`) and even `midnight`/`above`/`the` (`|i|=2..3`) are rendered completely sharp (0 px DoF blur), causing distant words like `the` (top/bottom of K03) and `trace`/`home` (K02) to read as tiny ~10 px sharp gray specks rather than soft optically defocused glass-horizon typography, while P0 jumps straight to heavy ~8 px blur.
   - *Measurable fix:* Apply progressive DoF blur to P1 neighbors (`0.8–1.5 px` at `|i|=1`, `2.5–4.0 px` at `|i|≥2`, or drop opacity smoothly below `0.18` for `|i|≥3`) so depth falls off smoothly across P2 → P1 → P0 per Bible B8/S2.

5. **Drop 1 (K05) interior lens punch vs Final Chorus (K11) needs one stronger optical flare, and K12 stopword `"into"` is slightly bulky:**
   - *Observed:* K10 (Drop 2) hits hard visually right after K09 Breakdown thanks to its luminous rose-amber surge, whereas K05 (Drop 1, `fisheye_K05_iter3.png`) still looks fairly close to K11 (Final Chorus) inside the lens—missing an unmistakable optical drop rim-flare burst (Bible S2: *"K5 max-size focus + rim flare"*). Meanwhile in K12 (130s Outro), `"into"` is nicely dimmed in brightness/bloom, yet its bounding height (~15% of frame) still feels slightly chunky for a fading outro preposition.
   - *Measurable fix:* On Drops (K05, K10), add a focused anamorphic specular rim flare along the Fresnel arc (+35% rim highlight peak, subtle +5% lens punch expansion, and +30% barrel `k` spike) so K05 pops unmistakably over K07/K11; reduce K12 outro stopword scale ~18% (to ~11–12% height) to let the outro breathe smoothly toward silence.

---

## 3. 10-Point Rubric Scorecard (§3.1)

| # | Dimension | Score | Frame-Cited Justification |
|---|---|---:|---|
| 1 | Typographic hierarchy & size variation | **8.8** | Crisp Syne 800 + Inter Tight 500 across 3–4 tiers (K02, K03, K04, K08), zero kerning collisions (K05/K10/K11 fixed); minor trim needed on `|i|=1` scale contrast (K03/K04/K08) and chunky K12 stopword `"into"`. |
| 2 | Color harmony & palette | **9.3** | Rich obsidian center + disciplined 2-hue OKLCH section journey across K01–K12 (cyan → violet → amber → teal → steel → rose → indigo) with non-clipping additive bloom. |
| 3 | Depth & layering | **8.5** | Hardware Gaussian-blurred P0, single tapered Fresnel glass rim, and full hero containment inside the sphere; held at 8.5 because P0 straddles the rim edge (K03/K05/K07) and P1 lacks progressive DoF blur (sharp `the`/`above` specks in K03). |
| 4 | Motion quality | **8.4** | Clean collision-free optical bulge and smooth orbiting perimeter lobes, **but** P1 curved arc sweep is too timid (K02/K04/K06/K07/K08 read nearly vertical) and hero barrel curvature on K05/K07/K09 is overly conservative. |
| 5 | Composition & negative space | **9.0** | Zero text collisions across all 12 frames (K03/K04/K06/K08 100% resolved), generous obsidian negative space, clean lens containment; slight asymmetry gain available from bolder curved P1 arc. |
| 6 | Rendering polish | **9.2** | Razor-sharp DirectWrite AA, velvety hardware Gaussian P0 blur, seamless single tapered Fresnel rim, smooth orbiting edge light, crisp letter counters (`e`/`g`/`h`/`o`), rim-only CA with zero center bleed. |
| 7 | Variety over time | **8.5** | Strong OKLCH palette shifts, orbiting perimeter positions, K01/K09/K12 calm contrast, and K11 P0 diagonal flip; spatial centered oval and K05/K10/K11 silhouettes still share similar structure. |
| 8 | Reference fidelity | **8.5** | Nails `references/image(20261127-033236).png` obsidian void + delicate orbiting edge glow; slightly timid against Bible S2's unmistakable curved-arc and convex glass-sphere distortion spec. |
| 9 | Beat/drop responsiveness | **8.7** | Crisp K01 intro, serene K09 breakdown, strong K09→K10 rose-amber Drop 2 explosion, and dimmed K12 outro; K05 Drop 1 interior rim flare/punch could separate more decisively from K11 Final Chorus. |
| 10 | Readability | **9.5** | Effortless < 0.3 s legibility across all 12 frames (> 10:1 hero contrast K01–K11, clean muted K12), zero collisions, zero glyph jamming. |

- **Exact Average:** `(8.8 + 9.3 + 8.5 + 8.4 + 9.0 + 9.2 + 8.5 + 8.5 + 8.7 + 9.5) / 10` = **8.84**
- **Minimum:** **8.4** (Motion quality)
- **Gate Result:** **FAIL** (requires Average ≥ 9.0 AND Minimum ≥ 8.5 — misses by 0.16 avg / 0.10 min)

---

## 4. Art Director's Verdict

Iteration 3 is an impressive engineering and visual cleanup (+1.84 average, +2.90 minimum, **5/5 perception tests passing**): every single collision and kerning crash from Iteration 2 is completely eradicated, the hardware Gaussian P0 blur and single tapered Fresnel rim look genuinely refined, the OKLCH palette journey is cohesive, and frames like K07 (`shines`) and K09 (`Silence`) already look frameable. The *only* reason this stays at **8.84 (min 8.4)** instead of clearing the 9.0/8.5 gate is that the **signature S2 Fisheye optical geometry got too cautious**: P1 neighbors still sit almost vertically centered on K02/K04/K06/K07/K08/K12 instead of sweeping along a bold spherical C-arc, hero barrel magnification is slightly shy on K05/K07/K09, P0 phrases still cross over the sharp glass rim edge, and K05 Drop 1 lacks an unmistakable rim-flare hit over K11. One focused polish pass committing to bolder curved-arc optics, radial P0 rim containment, progressive P1 DoF softness, and a sharper K05/K10 rim flare will push S2 Fisheye comfortably past 9.1 / 8.8.

---

## 5. Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Commit to unmistakable Fisheye curved-arc & barrel optics (Fixes #1, #2 — lifts Motion 8.4 → 9.1+, Ref Fidelity 8.5 → 9.2+, Variety 8.5 → 9.0+):**
   Increase P1 C-arc horizontal sweep to 8–13% of width on `|i|=1` and 14–20% on `|i|=2` (alternating seeded left/right concave sweep per phrase) with visible `rotateX` vertical compression (`scaleY` 0.75–0.85); boost hero center-to-rim barrel bulge +25% (preserving collision-free cumulative glyph advances) and render crisp 2–3.5 px rim-only CA outside `r > 0.70`.
2. **Mask P0 inside the glass sphere & add progressive P1 DoF blur (Fixes #3, #4 — lifts Depth 8.5 → 9.2+):**
   Apply a smooth elliptical alpha falloff inside the lens rim (`r = 0.82..0.96`) so P0 phrases stay submerged behind the glass instead of straddling the Fresnel edge (K03/K05/K07/K10); add progressive DoF blur to P1 (`0.8–1.5 px` at `|i|=1`, `2.5–4.0 px` at `|i|≥2`) so distant `the`/`above` words soften organically instead of reading as sharp specks.
3. **Add decisive K05/K10 optical rim flare & refine K12 outro stopword scale (Fix #5 — lifts Beat/Drop 8.7 → 9.3+, Typography 8.8 → 9.2+):**
   Add a bright tapered anamorphic specular flare along the Fresnel rim (+35% highlight peak + subtle lens punch expansion + stronger `k`) on K05/K10 drops so Drop 1 pops unmistakably over K11; trim K12 outro stopword `"into"` scale ~18%.
