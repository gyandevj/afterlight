# Visual QA Critique — S7. Branches (Iteration 3)

- **Reviewed render:** `branches-iter3.png` (K01–K12 contact sheet)
- **Compared against:** `branches-iter2.png`, `docs/phase2/qa/branches/critique-2.md`, `PHASE2_BIBLE.md` (§S7 Branches, lines 227–243)
- **Verdict:** **FAIL** (Average: **7.42 / 10.0**, Minimum: **5.5**, Perception Tests: **3 / 5 PASS**)
- **Gate:** Average >= 9.0, Minimum >= 8.5, 5/5 Perception Tests PASS

---

## 1. Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **PASS** | Active words and glowing 5-petal blossoms create clear focal hotspots across K01–K12 (including brightened K11 "Afterlight"). |
| **2. Grayscale Test** | **PASS** | Active Fraunces Italic words cleanly separate in luminance from background and secondary words across K01–K12. |
| **3. Thumbnail Test (160×90)** | **FAIL** | Even at 160×90, the floating disconnected canopies (K03, K11), broken zigzag trunks (K05, K07, K09, K10), and detached words pushed far into the corners look fractured rather than a cohesive mystical forest. |
| **4. Freeze-Frame Test** | **FAIL** | Unacceptable **word-on-word collisions** in K03 (`midnight`/`When`) and K06 (`gold`/`horizon`), combined with glaring literal black gaps breaking the main trunks in K03, K06, K07, K09, and K11, immediately fail freeze-frame inspection. |
| **5. Three-Meter Test** | **PASS** | Active Fraunces Italic words ("neon", "opens", "pulls", "Afterlight", "tonight", "shines", "Times", "Silence", "into") are sharp and legible from 3 meters. |

---

## 2. Harsh, Specific Criticisms (Visible Defects)

1. **CRITICAL: Broken/disconnected trunk gaps are STILL present in almost every frame (K03, K05, K06, K07, K09, K10, K11):**
   - **K03:** A wide literal black gap severs the bottom trunk stub from the entire floating upper canopy (`x≈60%, y≈65%`).
   - **K06, K07, K11:** Glaring black gaps break the main trunk into disconnected floating pieces.
   - **K09 ("Silence"):** The straight gray-blue vertical trunk STILL has a sharp lightning-bolt crack/gap near the bottom (`y≈93%`) AND a disconnect between the top of the stump and the twigs.
   - **K05 & K10:** Visible jagged crack/break in the lower trunk directly beneath "Afterlight".
   - *Root cause:* Trunk/branch segments appear to be rendered as separate non-overlapping tapered quads/segments whose endpoints separate when curved/swayed instead of a single continuous filled spline/ribbon or round-capped overlapping stroke path.
2. **CRITICAL REGRESSION: Direct word-on-word text collisions in K03 and K06:**
   - **K03 (bottom-left):** `"midnight"` and `"When"` are printed **directly on top of each other** (`x=5–25%, y=80–90%`).
   - **K06 (bottom-left):** `"gold"` and `"horizon"` are printed **directly on top of each other** (`x=5–25%, y=80–90%`).
   - *(Also in K08 bottom-left, `"through"` and `"ocean"` are cramped very close and `"on"` appears missing/clipped.)*
3. **Words pushed too far away from twigs — floating detached in corners (K02, K03, K04, K07, K12):** Pushing words aggressively away from blossoms solved blossom collisions (good!), but went too far: `"neon"`, `"trace"`, `"every"`, `"We"` (K02), `"opens"`, `"skyline"` (K03), `"pulls"`, `"Every"` (K04), `"shines"` (K07), and `"Fade"` (K12) now float far out in empty corners completely detached from the tree, violating *"branches write the lyrics; words sit on branches"*.
4. **K05 & K10 drop canopies look overly minimal/symmetrical:** Both drop frames show just two identical glowing blossoms on two thin curved twigs sticking up above "Afterlight" (resembling glowing antennae), rather than a lush blooming canopy surging in the wind.
5. **Blurred foreground framing branches (`α .5, blur 10`) are still missing (K01–K12):** While the new soft golden dust motes + gentle fluttering petals in calm frames (K01–K04, K06–K08, K11–K12) are a HUGE upgrade over Iter 2's rain needles, the Bible's foreground blurred branch plane is still absent.

---

## 3. Ten-Dimension Rubric Scores

| # | Dimension | Score | Frame Citations & Justification |
|---|---|---|---|
| 1 | **Typographic hierarchy & size variation** | **8.0** | Fraunces Italic 600 + Inter Tight 400 T0 ("We", "the") works well, with strong hero sizing in K05, K06, K10, K11. |
| 2 | **Color harmony & palette** | **8.2** | Warm golden motes, rich amber blossoms, and cool Moonlit Silver K09 feel cohesive and atmospheric. |
| 3 | **Depth & layering** | **7.4** | Soft golden motes + fluttering petals + fog-hazed background silhouette trunks are a big improvement over Iter 2; blurred foreground framing branches (`α .5, blur 10`) remain missing. |
| 4 | **Motion quality** | **8.0** | Major improvement: calm frames now feature soft drifting motes/petals while K05/K10 unleash directional wind-gust streaks. |
| 5 | **Composition & negative space** | **6.8** | Penalized by words pushed far into detached corners (K02, K03, K04, K07, K12) and bottom-left word pileups (K03, K06). |
| 6 | **Rendering polish** | **5.5** | Remains the primary blocker: literal black gaps severing trunks (K03, K06, K07, K09, K11), jagged cracks (K05, K10), and NEW word-on-word collisions in K03 (`midnight`/`When`) and K06 (`gold`/`horizon`). |
| 7 | **Variety over time** | **7.8** | Good tree/mood variety across K02–K12, though K05 & K10 share the same sparse two-blossom antenna silhouette. |
| 8 | **Reference fidelity** | **7.2** | Matches Fraunces/Inter Tight, 5-petal blossoms, gentle motes + drop gusts; fails continuous organic tapering branches, words sitting *on* branches, and 3-plane foreground blur. |
| 9 | **Beat/drop responsiveness** | **8.3** | K05 and K10 deliver strong hero "Afterlight", warm radial glow, and surging gusts (canopy itself could be fuller). |
| 10 | **Readability** | **7.0** | Active words are crisp and blossom-free, but K03 (`midnight`/`When`) and K06 (`gold`/`horizon`) direct word-on-word collisions are severe readability regressions. |

- **Exact Average:** **7.42 / 10.0** (+0.11 vs. Iter 2)
- **Exact Minimum:** **5.5** (Rendering polish)
- **Perception Tests:** **3 / 5 PASS** (Squint, Grayscale, Three-Meter PASS; Thumbnail, Freeze-Frame FAIL)
- **Final Verdict:** **FAIL** (Blocked on two concrete, easily fixable geometry/layout bugs!)

---

## 4. Concrete Fixes Required to Clear the Gate (Iteration 4)

1. **Fix the disconnected trunk/branch segment geometry (CRITICAL):** Do NOT draw branch segments as separate unjoined trapezoids/quads. Instead, either:
   - Build a single continuous `ID2D1PathGeometry` silhouette polygon per branch (offsetting left/right normals smoothly along subdivided Catmull-Rom / cubic Bezier points with continuous tapering `r(t)`) and fill it as one unbroken shape + stroke one continuous rim-highlight spline; OR
   - Draw overlapping round-capped segments (`CapStyle = Round`, `LineJoin = Round`) where every segment starts at the exact previous joint point with matching radius.
   Verify zero black cracks/gaps in K03, K05, K06, K07, K09, K10, K11, and curve K09's trunk organically instead of a vertical straight pillar.
2. **Fix K03/K06 word-on-word collisions & anchor words cleanly near their twig tips:** Replace the aggressive corner-push with a moderate twig-tip offset (`blossomRadius + 14px`) PLUS a greedy 2D bounding-box collision resolver (nudging overlapping word rects vertically/outward until `minGap >= 12px` and clamping inside safe margins so `"midnight"`/`"When"` in K03 and `"gold"`/`"horizon"` in K06 NEVER overlap, and every word stays visually tethered to its twig).
3. **Add blurred foreground framing branches (`α .5, blur 10`) & enrich K05/K10 drop canopies:** Add 2–3 subtle out-of-focus foreground boughs in the outer bottom/top corners for true 3-plane fantasy-forest depth, and give K05/K10 a fuller 5–7 blossom blooming canopy surging behind "Afterlight".
