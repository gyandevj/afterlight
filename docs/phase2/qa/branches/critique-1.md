# Visual QA Critique — S7. Branches (Iteration 1)

- **Reviewed render:** `branches-iter1.png` (K01–K12 contact sheet)
- **Compared against:** `docs/phase2/qa/branches/contact-before.png`, `PHASE2_BIBLE.md` (§S7 Branches, lines 227–243)
- **Verdict:** **FAIL** (Average: **6.16 / 10.0**, Minimum: **5.5**, Perception Tests: **0 / 5 PASS**)
- **Gate:** Average >= 9.0, Minimum >= 8.5, 5/5 Perception Tests PASS

---

## 1. Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **FAIL** | In K03, K06, K08, and K12, the muddy dark-brown bark dissolves into the dark background and uniform-size words blur into scattered mid-tone smudges with no dominant focal mass. K11 has no focal mass at all. Only K05, K07, K09, and K10 establish a single bright hotspot. |
| **2. Grayscale Test** | **FAIL** | Stripped of warm amber vs. dark brown hue contrast, the branches nearly disappear into the dark backdrop. Active vs. inactive words in K03 ("When / opens / skyline / the / midnight") and K08 ("Times / through / road / ocean / the / Heart / on") lack both luminance and scale separation. |
| **3. Thumbnail Test (160×90)** | **FAIL** | At 160×90, K02, K03, K04, K06, and K08 read as floating orange bokeh dots around dim disconnected labels — the tree silhouette is largely unreadable. K05 and K10 look bottom-heavy, and K11 reads as a blank frame. |
| **4. Freeze-Frame Test** | **FAIL** | None of K01–K12 yet pass as a film still from a mystical fantasy sequence. Dashed/segmented branch rendering artifacts (K02, K03, K07, K08, K12), blunt disconnected stump geometry (K09), X-blossom collisions with text (K02, K05, K07, K09, K12), and an empty K11 break immersion immediately. |
| **5. Three-Meter Test** | **FAIL** | K05, K07, K09, and K10 are legible from 3 meters, but K03, K06, K08, and K12 have small, dim, evenly-sized labels that vanish at distance, and K11 has no lyrics at all. |

---

## 2. Harsh, Specific Criticisms (Visible Defects)

1. **Broken, dashed/segmented branch strokes and detached words (K02, K03, K04, K06, K07, K08, K09, K12):** Instead of continuous, organic, smoothly tapering branches (trunk 3% → twig 0.15% of frame height), lit branch curves show visible red-orange dashed gaps and beaded segments (glaring in K02 below "neon", K03 under "opens", K07 along the vertical stem right of "shines", K08 on the trunk, K12 under "into"). Worse, words like "When" (K03), "pulls" (K04), and "tonight" (K06) float completely detached in midair with no visible twig supporting them. In K09 ("Silence"), a thick, blunt, un-tapered blue stump sits awkwardly at bottom center (`y≈90%`) completely severed from the floating word.
2. **Wrong typeface — reads as generic sans-serif italic, NOT Fraunces Italic 600 (K01–K12):** The Bible mandates *Fraunces Italic 600* for sung word labels (T2–T4) and *Inter Tight 400* for T0 labels. Across K01 ("Afterlight (Showcase)"), K02 ("neon"), K05 ("Afterlight"), and K09 ("Silence"), the typography is a plain sans-serif italic lacking Fraunces' soft-serif organic curves and high-contrast calligraphic charm.
3. **Flat typographic hierarchy — violates "Never: uniform label size" (K02, K03, K06, K08, K12):** K03 is required to show a full lit branch with ≥ 3 type tiers, yet "When", "opens", "skyline", "the", and "midnight" are nearly identical in size. In K08, function words "the" and "on" are almost the same size as content words "Times", "road", and "ocean". Only brightness differentiates active words.
4. **Crude 4-petal "+" / "×" blossoms colliding directly with letters (K02, K05, K07, K09, K10, K12):** The blossoms at word nodes read as tiny symmetrical 4-dot geometric crosses rather than lush, spring-blooming organic petals/leaves, and they overlap text glyphs directly — e.g., on the 'n' of "neon" (K02), under "Afterlight" (K05), against 's' of "shines" (K07), and straight across the 'e' of "Silence" (K09).
5. **Underwhelming, bottom-cramped drops (K05, K10):** At K05 (45.2s drop) and K10 (101.2s drop 2), the branch is a tiny stub shoved into the bottom 15% of the frame (`y=85–100%`), and "Afterlight" sits low in the bottom third at medium scale instead of commanding the composition with a dramatic canopy sway, wind-gust directional streaks, and a hero bloom burst.
6. **K11 (110s final chorus) is completely blank:** K11 displays only ambient bokeh circles with zero branches and zero lyric text during the song's final chorus. (Verify whether Demo Fixture v2 has a lyric gap at 110s or if branch/lyric phrase-windowing is prematurely clearing the tree.)
7. **Missing 3-plane depth and particle variety (K01–K12):** Particles are almost exclusively flat round bokeh circles; there are no fluttering 3-axis-skewed petals, rising flickering embers, or bioluminescent branch pulses. The Bible's blurred foreground branch plane (`α .5, blur 10`) is completely absent, and background fog-hazed trees are barely visible faint vertical stripes.

---

## 3. Ten-Dimension Rubric Scores

| # | Dimension | Score | Frame Citations & Justification |
|---|---|---|---|
| 1 | **Typographic hierarchy & size variation** | **5.5** | Nearly uniform label sizing in K02, K03, K06, K08; wrong font family (sans italic instead of Fraunces Italic 600 + Inter Tight 400); weak T0 vs. T4 contrast. |
| 2 | **Color harmony & palette** | **7.2** | Warm golden-amber glow is inviting and K09's Moonlit Silver shift is evocative, but dark muddy bark lacks figure-ground separation against `#0A0703` and the red-dashed segment tint feels accidental. |
| 3 | **Depth & layering** | **6.0** | Soft bokeh and faint background trunks add some atmosphere, but the required blurred foreground branch plane (`α .5, blur 10`) is missing and fog-hazed background trees are too faint. |
| 4 | **Motion quality** | **6.5** | Particle density increases on K05/K10 and calms on K09, but K05/K10 lack directional wind-gust sway/streaks and K11 drops out completely. |
| 5 | **Composition & negative space** | **5.5** | K05 and K10 are cramped at the bottom edge; K09's blunt bottom stump clashes with floating "Silence"; K03/K04/K06 have floating detached words; K11 is empty. |
| 6 | **Rendering polish** | **5.5** | Dashed/broken branch strokes in K02, K03, K07, K08, K12; blunt un-tapered stump in K09; crude 4-dot X-blossoms overlapping letters in K02, K05, K07, K09, K12. |
| 7 | **Variety over time** | **6.8** | Branching silhouettes vary nicely across K02, K03, K06, K08 and K09 shifts mood cleanly, but K05 and K10 are nearly identical and K11 is blank. |
| 8 | **Reference fidelity** | **5.8** | Misses Fraunces Italic 600, continuous recursive tapering, 3-plane depth with foreground blur, fluttering petals/spores, and K3/K5/K9/K11 keyframe targets. |
| 9 | **Beat/drop responsiveness** | **6.0** | K05 and K10 boost glow and bokeh count, but the focal word isn't hero-scaled and there is no visible 2× branch sway or bloom-burst surge. |
| 10 | **Readability** | **6.8** | Active words in K02, K05, K07, K09, K10 are readable, but blossom-on-glyph collisions (K02, K09, K12) and dim inactive words (K03, K06, K08) hurt legibility. |

- **Exact Average:** **6.16 / 10.0**
- **Exact Minimum:** **5.5** (Composition & negative space, Rendering polish, Typographic hierarchy)
- **Perception Tests:** **0 / 5 PASS**
- **Final Verdict:** **FAIL**

---

## 4. Top Actionable Fixes for Iteration 2

1. **Fix continuous tapered branch rendering & word anchoring:** Replace the segmented/dashed lit-branch stroke with continuous, smooth Bezier/Catmull-Rom tapered geometry (`trunk 3% → twig 0.15%` height) with rim-lit golden/moonlit bark highlights so branches read cleanly against the dark background. Guarantee every visible word is anchored to an actual rendered twig tip (offset cleanly away from the node so text NEVER collides with blossoms), and fix K09's severed stump into a graceful, still, full-frame moonlit tree.
2. **Load and apply true Fraunces Italic 600 + enforce 3–4× T0–T4 scale hierarchy:** Use Fraunces Italic 600 for T2–T4 sung words and Inter Tight 400 (smaller, lower alpha) for T0 function words ("the", "on", "We", "into"). Make K03 clearly display ≥ 3 distinct typographic tiers and make K05/K10 hero words large and commanding (centered/upper-mid, not trapped at the bottom).
3. **Replace 4-dot X-blossoms with organic multi-petal blossoms/leaves + fluttering particles:** Draw varied 5-petal asymmetric blossoms/leaf clusters with soft radial inner glow and spring-bloom scale, offset cleanly from word baselines. Add directional wind-gust petal/ember/spore silhouettes (not just round bokeh circles) that surge dramatically on K05/K10 drops.
4. **Add the 3-plane depth stack:** Render blurred foreground framing branches (`α .5, blur 10`) in the lower/side corners and subtle fog-hazed silhouette trees in the background so every frame feels like a 3D fantasy forest.
5. **Audit K11 (110s) empty frame:** Ensure the final chorus at 110s renders a lush, full canopy with active lyrics (or verify Demo Fixture v2 lyric timing at 110s so K11 is never blank).
