# Visual QA Critique — S8. Web (Iteration 2)

- **Reviewed render:** `web-iter2.png` (K01–K12 contact sheet)
- **Compared against:** `web-iter1.png`, `docs/phase2/qa/web/critique-1.md`, `PHASE2_BIBLE.md` (§S8 Web, lines 245–251)
- **Verdict:** **FAIL** (Average: **8.35 / 10.0**, Minimum: **7.6**, Perception Tests: **4 / 5 PASS**)
- **Gate:** Average >= 9.0, Minimum >= 8.5, 5/5 Perception Tests PASS

---

## 1. Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **PASS** | K01, K02, K04, K05, K07, K09, K10, K11, and K12 present clear, poetic focal anchors; K03 ("opens") and K08 ("Times") now establish a clear bright focal word over the silk network. |
| **2. Grayscale Test** | **PASS** | Active words separate cleanly from the moonlight silver-blue silk in 11/12 frames (only K06's "tonight" is slightly dim against the dew drop behind it). |
| **3. Thumbnail Test (160×90)** | **PASS** | Unmistakable, poetic moonlit silk webs across all 12 frames; K05 and K10 starburst drops read dramatically even at 160×90! |
| **4. Freeze-Frame Test** | **FAIL** | K01, K05, K07, K09, K10, and K11 are gorgeous freeze frames, but K03 ("When" crowded into the hub touching "opens", "the" sitting on a dew drop), K06 (dim "tonight" crossed by a bright spoke/glint), and K08 ("Times" sitting directly on top of a huge 4-point star flare) still show visual clutter when frozen. |
| **5. Three-Meter Test** | **PASS** | Clamped word tilts and larger hero drop text make K01–K05, K07–K12 cleanly readable from 3 meters (K06 "tonight" is borderline due to muted brightness). |

---

## 2. Harsh, Specific Criticisms (Visible Defects)

1. **Text still collides with bright spokes, hubs, and 4-point dew-drop glints (K02, K03, K06, K08, K12):**
   - **K03:** "When" sits right on top of the web's central hub and crowds directly against "opens", while "the" sits squarely over a bright dew drop.
   - **K08:** "Times" sits directly across a bright lit spoke and a large 4-point star flare under 'T'/'i'; "through" and "road" intersect bright silk nodes.
   - **K06:** "tonight" crosses directly over the glowing lower-right spoke and a bright dew drop that outshines the letters.
   - **K12:** "into" sits directly on top of a glowing dew drop on the left.
2. **Weak T0 vs. T3/T4 typographic hierarchy & missing Inter Tight 500 small labels (K02, K03, K08, K12):** The Bible specifies *Instrument Serif (hero/large), Inter Tight 500 (small)*. In K03 ("the", "midnight", "skyline", "When", "opens") and K08 ("the", "on", "road", "ocean", "Heart", "through"), function words ("the", "on") are nearly the same size as content words and still render in Instrument Serif rather than crisp, smaller Inter Tight 500.
3. **K06 ("tonight") active hero is dim/washed out:** Despite being the largest word in K06, "tonight" is rendered in muted translucent blue-gray while the lit spoke and dew drop directly behind it shine much brighter, inverting the figure-ground hierarchy.
4. **Capture thread still reads as closed concentric polygon loops rather than a continuous spiral (K02, K04, K05, K07, K10):** While the catenary sag looks lovely, the rings still visibly form discrete concentric closed polygons instead of a continuous, organic spiraling capture thread.
5. **K05 & K10 drop outer ring is uniformly bright like a scalloped outline:** Replacing Iter 1's flat vector oval is a huge win, and centered "Afterlight" + flashing dew drops look great! However, the outermost catenary loop lights up uniformly bright pearl-white all the way around while the inner rings stay dim, reading slightly like a bright scalloped frame rather than a soft radially propagating tension wave.

---

## 3. Ten-Dimension Rubric Scores

| # | Dimension | Score | Frame Citations & Justification |
|---|---|---|---|
| 1 | **Typographic hierarchy & size variation** | **7.6** | Big improvement on K05/K10 "Afterlight" and K06 "tonight", but T0 function words ("the", "on") in K03/K08 remain too large and don't visibly switch to smaller Inter Tight 500. |
| 2 | **Color harmony & palette** | **8.8** | Poetic, cohesive moonlight silver-blue silk with warm pearl-blush active strands and crisp star glints. |
| 3 | **Depth & layering** | **8.2** | Soft out-of-focus background silk strands are now visible across frames (including K01), giving real nocturnal depth. |
| 4 | **Motion quality** | **8.3** | Catenary sag, illuminated tension strands, and K05/K10 dew-drop bursts convey silk elasticity well; K05/K10 outer loop is slightly too uniformly outlined. |
| 5 | **Composition & negative space** | **8.5** | K01, K05, K07, K09, K10, K11, and K12 are balanced and poetic; minor hub crowding in K03. |
| 6 | **Rendering polish** | **8.2** | Clean anti-aliased silk and delicate star glints; penalized by text-over-glint/hub collisions in K03, K06, K08, K12. |
| 7 | **Variety over time** | **8.6** | Excellent progression from crossed-strand K01 → 6-spoke K02 → dense K03/K08 → starburst drops K05/K10 → lone strand K09 → asymmetric K11 → delicate K12. |
| 8 | **Reference fidelity** | **8.5** | Very faithful to Bible (K02 6-spoke, K03 larger irregular web, K05/K10 ripple + dew flash, K09 lone strand + single dew drop, Instrument Serif on strand angles); still uses closed rings rather than a continuous spiral. |
| 9 | **Beat/drop responsiveness** | **8.8** | K05 and K10 are dramatic, luminous drop moments with flashing dew drops and commanding centered "Afterlight"! |
| 10 | **Readability** | **8.0** | Much cleaner than Iter 1 (no more 60° rotations or clipped edges); still penalized by K03 "When/opens" hub crowding, K06 dim "tonight", and K08 "Times" overlapping a bright star glint. |

- **Exact Average:** **8.35 / 10.0** (+1.40 vs. Iter 1)
- **Exact Minimum:** **7.6** (Typographic hierarchy & size variation)
- **Perception Tests:** **4 / 5 PASS** (Squint, Grayscale, Thumbnail, Three-Meter PASS; Freeze-Frame FAIL)
- **Final Verdict:** **FAIL** (Close! One targeted Iteration 3 pass will clear the gate.)

---

## 4. Top Actionable Fixes for Iteration 3 (to Clear the Gate)

1. **Enforce real Instrument Serif (T2–T4) vs. smaller Inter Tight 500 (T0–T1) hierarchy:** Render function words ("the", "on", "We", "into") in crisp, visibly smaller Inter Tight 500 (`~0.55×` hero size, softer alpha) while content/hero words ("midnight", "skyline", "Times", "ocean", "tonight", "Afterlight") command the web in larger Instrument Serif. Brighten active hero words (especially K06 "tonight") so they always outshine the dew drops beneath them.
2. **Eliminate text-on-hub and text-on-glint collisions (K03, K06, K08, K12):** Keep word anchors at radius `>= 0.35 * webRadius` (never on the central hub like "When" in K03), add a perpendicular offset away from the spoke + subtle dark radial readability cushion behind active text, and suppress/dim any dew-drop flare that sits directly behind a word's bounding box.
3. **Make the capture thread a true continuous spiral & soften the K05/K10 ripple wave:** Advance ring radius monotonically per spoke step so the capture thread genuinely spirals outward, and in K05/K10 spread the shockwave highlight smoothly across 2–3 adjacent spiral turns with soft falloff instead of a hard uniform outer border outline.
