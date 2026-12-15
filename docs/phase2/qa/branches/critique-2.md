# Visual QA Critique — S7. Branches (Iteration 2)

- **Reviewed render:** `branches-iter2.png` (K01–K12 contact sheet)
- **Compared against:** `branches-iter1.png`, `docs/phase2/qa/branches/critique-1.md`, `PHASE2_BIBLE.md` (§S7 Branches, lines 227–243)
- **Verdict:** **FAIL** (Average: **7.31 / 10.0**, Minimum: **5.8**, Perception Tests: **3 / 5 PASS**)
- **Gate:** Average >= 9.0, Minimum >= 8.5, 5/5 Perception Tests PASS

---

## 1. Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **PASS** | Major improvement over Iter 1: K02 ("neon"), K03 ("opens"), K05/K10 ("Afterlight"), K07 ("shines"), K08 ("Times"), K09 ("Silence"), and K12 ("into") now establish clear primary focal hotspots. |
| **2. Grayscale Test** | **PASS** | Active Fraunces Italic words now clearly separate in luminance from muted inactive words, branches, and dark background across K01–K12 (though K11's "Afterlight" is dim). |
| **3. Thumbnail Test (160×90)** | **FAIL** | At 160×90, the broken/disconnected trunk segments (K04, K09's flat-topped vertical flagpole stump, K11's broken stub) and uniform slanted rain-needle particles look stiff and synthetic rather than a mystical fantasy forest; K03 sits too low in the bottom half. |
| **4. Freeze-Frame Test** | **FAIL** | Freezing K04, K07, K09, K11, or K12 immediately exposes disconnected trunk gaps, harsh polygonal bends (K07), a flat-capped rectangular stump (K09), and direct text-on-blossom collisions (K02, K05, K06, K07, K08, K09, K10). |
| **5. Three-Meter Test** | **PASS** | True Fraunces Italic 600 and larger active/drop scale make K01, K02, K05, K06, K07, K09, K10, and K12 cleanly legible from 3 meters. |

---

## 2. Harsh, Specific Criticisms (Visible Defects)

1. **Broken, disconnected trunk gaps & jagged polygonal bends (K04, K05, K07, K09, K10, K11, K12):** The single biggest visual flaw in Iteration 2. In **K09**, the trunk is a rigid, straight, flat-topped vertical gray-blue rectangle with a visible empty black gap between its flat top and the tiny floating twigs behind "Silence" — it reads as a severed pipe/flagpole, not a still silent tree. In **K04** and **K11**, there is a literal black gap separating the bottom trunk stub from the upper branch fork. In **K07**, the main branch bends at harsh 60° polygonal corners like bent wire/cardboard instead of smooth, organic curved wood.
2. **Text still collides directly with 5-petal blossoms across 7 of 12 frames (K02, K05, K06, K07, K08, K09, K10):** Although the new 5-petal blossoms look much nicer than Iter 1's 4-dot crosses, words still overlap them: "trace" sits over its blossom (K02), "Afterlight" covers the left blossom cluster (K05, K10), "into" sits directly on top of a bright blossom (K06), "Afterlight" overlaps the right blossom (K07), "Times" collides with the blossom on 's' (K08), and "Silence" covers the moonlit blossoms/twigs (K09).
3. **Particles read as harsh uniform slanted rain needles in calm/verse frames (K01–K04, K06–K08, K11–K12):** While diagonal wind streaks work well for K05/K10 drops, every non-drop frame is filled with identical sharp, elongated orange dashes tilted at one uniform angle — reading as orange rain rather than warm golden dust motes or fluttering 3-axis-skewed petals.
4. **K03 (26s) sits low in the bottom half & "When" floats detached:** In K03, the entire tree canopy is compressed into the lower 50% of the frame, leaving the top half empty except for rain streaks, and "When" floats at the bottom-left with no visible twig reaching it.
5. **K11 (110s final chorus) is far too sparse and dim:** K11 shows only a tiny broken trunk stub at bottom-center with two short twigs and a muted gray "Afterlight" — reading like a quiet outro rather than a climactic final chorus.
6. **Blurred foreground branch plane (`α .5, blur 10`) is still missing (K01–K12):** Background silhouette trunks are now cleanly visible (great!), but there are still no blurred foreground branches framing the corners for true 3-plane cinematic depth.

---

## 3. Ten-Dimension Rubric Scores

| # | Dimension | Score | Frame Citations & Justification |
|---|---|---|---|
| 1 | **Typographic hierarchy & size variation** | **7.8** | Huge leap: real Fraunces Italic 600 + Inter Tight 400 T0 contrast ("We" K02, "the" K03/K06/K08, "on" K08) and strong hero sizing in K05/K06/K10; K03/K08 range still slightly modest. |
| 2 | **Color harmony & palette** | **7.8** | Warm gilded amber/gold bark and blossoms + cool Moonlit Silver K09 feel rich and cohesive. |
| 3 | **Depth & layering** | **6.8** | Fog-hazed background silhouette trunks are now clear and atmospheric, but the Bible's blurred foreground framing branches (`α .5, blur 10`) are still absent. |
| 4 | **Motion quality** | **7.5** | K05/K10 directional gust streaks convey strong drop momentum; non-drop frames over-rely on uniform rain-needle streaks instead of varied fluttering petals/soft floating dust motes. |
| 5 | **Composition & negative space** | **7.0** | K05/K10 centered hero compositions are dramatically improved; hurt by low-sitting K03 canopy, awkward vertical stump in K09, and sparse K11. |
| 6 | **Rendering polish** | **5.8** | Primary gate blocker: literal gaps/breaks in trunks (K04, K09, K11), harsh polygonal bends (K07, K12), flat-capped rectangular stump (K09), and text-on-blossom overlaps (K02, K05–K10). |
| 7 | **Variety over time** | **7.5** | Good branching variation across K02–K12 and distinct K09 mood, though K05 & K10 are very similar and K11 is too sparse for final chorus. |
| 8 | **Reference fidelity** | **7.2** | Nails Fraunces Italic 600, Inter Tight 400, 5-petal blossoms, and K05/K10 bloom surge; misses smooth organic recursive tapering and 3-plane foreground blur. |
| 9 | **Beat/drop responsiveness** | **8.2** | K05 and K10 are now genuinely dramatic drops with commanding hero "Afterlight", warm radial glow, and surging gusts! |
| 10 | **Readability** | **7.5** | Crisp, legible serif typography across frames; penalized by blossom-on-glyph collisions in K02, K05, K06, K07, K08, K09, K10. |

- **Exact Average:** **7.31 / 10.0** (+1.15 vs. Iter 1)
- **Exact Minimum:** **5.8** (Rendering polish)
- **Perception Tests:** **3 / 5 PASS** (Squint, Grayscale, Three-Meter PASS; Thumbnail, Freeze-Frame FAIL)
- **Final Verdict:** **FAIL**

---

## 4. Top Actionable Fixes for Iteration 3 (to Clear the Gate)

1. **Fix continuous smooth tapered branch geometry (zero gaps, zero polygonal elbows, zero flat-capped stumps):** Render every branch path as a single continuous smooth Catmull-Rom / cubic Bezier tapered ribbon (or overlapping round-capped sub-segments with matching joint radii and continuous rim-highlight stroke) so there are NEVER black gaps at joints (K04, K09, K11) or jagged polygonal bends (K07). Make K09 a graceful, organically curved full moonlit tree with smoothly tapering twigs.
2. **Enforce clean blossom-to-text clearance everywhere:** Offset word bounding boxes cleanly away from blossom centers (`>= blossomRadius + 10px` outward along the twig direction or cleanly above/beside the node) so zero glyphs collide with blossoms in K02, K05–K10.
3. **Replace uniform rain-needle particles in calm frames with soft golden motes & fluttering petals:** Keep directional streaks only on K05/K10 wind-gust drops; in K01–K04, K06–K08, K11–K12 use varied soft circular dust motes + organic 3-axis-skewed petal ellipses drifting at varied angles/sizes.
4. **Add blurred foreground framing branches (`α .5, blur 10`) & enrich K03/K11 canopies:** Frame lower-left/upper-right corners with subtle out-of-focus foreground boughs for true 3-plane parallax, raise K03's canopy to fill 65–75% of the frame with "When" attached to a real twig, and give K11 a lush, lit final-chorus canopy.
