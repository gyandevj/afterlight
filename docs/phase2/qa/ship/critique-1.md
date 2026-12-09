# Visual QA Critique — S1. Ship (Iteration 1)

- **Reviewed render:** `ship-iter1.png` (K01–K12 contact sheet)
- **Compared against:** `docs/phase2/qa/ship/contact-before.png`, `PHASE2_BIBLE.md` (§S1 Ship, lines 184–191)
- **Verdict:** **FAIL** (Average: **6.43 / 10.0**, Minimum: **5.2**, Perception Tests: **0 / 5 PASS**)
- **Gate:** Average >= 9.0, Minimum >= 8.5, 5/5 Perception Tests PASS

---

## 1. Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **FAIL** | K06 ("TONIGHT" vertical column) and K09 ("Silence") pass with strong poster structure, but K03 is a muddy collision blob in the upper right, K02 and K08 are lopsided right-heavy with empty left halves, K05/K10 push a small hero off-center, and K11 is empty. |
| **2. Grayscale Test** | **FAIL** | While K01, K04, K06, K09, and K12 hold up in grayscale, K03's overlapping mid-gray words ("When / the / MIDNIGHT / skyline / opens") collapse into an unreadable smudge, and K11 has zero foreground luminance. |
| **3. Thumbnail Test (160×90)** | **FAIL** | K06 and K09 look like intentional editorial posters at 160×90, but K02, K03, K04, K07, K08, K11, and K12 read as tiny gray text scattered across mostly empty black rectangles. |
| **4. Freeze-Frame Test** | **FAIL** | Only K06 and K09 look frame-worthy. K03 has an unacceptable multi-word collision, K02/K08 are missing their left-half hero column, K05/K10 fail to look like drops, and K11 has no lyrics. |
| **5. Three-Meter Test** | **FAIL** | K06 ("TONIGHT"), K09 ("Silence"), and K05/K10 ("AFTERLIGHT") are readable from 3 meters, but K02, K03 (collided cluster), K08 (small right stack), and K11 (blank) fail at 3m distance. |

---

## 2. Harsh, Specific Criticisms (Visible Defects)

1. **Catastrophic multi-word collision in K03 (26s dense verse line):** In K03, "When", "the", "MIDNIGHT", "skyline", and "opens" are all stacked directly on top of one another in the upper-right quadrant (`x=60–75%, y=15–40%`). "the" is buried inside "MIDNIGHT", "skyline" collides with "MIDNIGHT", and "opens" overlaps "skyline". The diagonal hairline implies *Diagonal Cascade*, yet the words never stepped down-right along the diagonal — they bunched into a pileup.
2. **Drops K05 (45.2s) and K10 (101.2s) completely fail the "hero slam + flash" spec:** The Bible mandates *Drop: focal word punches forward (scale 1.35 → 1.0, 2-frame flash), wall camera lunges, grain spikes; K5 hero slam + flash*. Instead, K05 and K10 show a modest-sized "AFTERLIGHT" (~10% frame height) pushed off to the right side of a vertical hairline (K05) or crammed near the right edge (K10), with huge empty black voids on the left and zero dramatic scale punch or flash energy.
3. **Editorial Split (K02, K08) is missing its left-half hero:** The Bible defines *Editorial Split (hero left half, small text right column)*. In both K02 and K08, a vertical divider runs down the middle, small text sits in the right column, and the entire left 50% of the frame is completely empty black space (aside from faint P0 ghosts). Compare that to K06, where the giant vertical "TONIGHT" anchors the left half and instantly makes the composition feel like a real poster!
4. **K11 (110s final chorus) is completely blank of active lyrics:** K11 renders only the faint 3×2 Poster Grid hairlines and blurred P0 background ghosts ("ACROSS / TONIGHT"), with zero P1/P2 lyric words on screen during the final chorus.
5. **Poster Grid (K07, K12) leaves the lower half dead and fails K12 dissolve:** In K07 ("AFTERLIGHT shines") and K12 ("Fade | SLOWLY | into"), words occupy only the top row of the 3×2 grid while the bottom 55% is empty void, and K07 lacks a giant cell hero ("3×2 cells, one giant"). In K12, the words are still crisp rather than visibly dissolving back into the blurred P0 wall.
6. **Reads as flat 2D black slides rather than a 3D drifting poster wall (K01–K12):** The P0 oversized blurred ghosts are a strong foundation, and the font pairing (Anton + Inter Tight + Playfair Display Italic) is genuinely good, but there is no visible 3D perspective skew/camera yaw-pitch sway (`±4°`), minimal P1 mid-depth recession, and barely perceptible P3 bokeh specks. Everything sits flat on a front-facing 2D plane.
7. **Overly timid scale contrast & sterile monochrome palette (K02, K04, K07, K12):** Outside of K06, the ratio between T1 small words and T4 hero words is too conservative (~1.5×–2× instead of 4×–6× editorial poster impact), and the palette is almost entirely flat gray/white on pure black with very little warm/accent tonal layering.

---

## 3. Ten-Dimension Rubric Scores

| # | Dimension | Score | Frame Citations & Justification |
|---|---|---|---|
| 1 | **Typographic hierarchy & size variation** | **7.2** | Genuine Anton + Inter Tight + Playfair Display Italic pairing is a major win, and K06 is strong; dragged down by timid hero scale in K02, K04, K05, K07, K10, K12 and missing left-column hero in K02/K08. |
| 2 | **Color harmony & palette** | **7.0** | Clean, disciplined editorial monochrome with subtle blush accents in K06 and K09, though slightly sterile on flat black without richer tonal separation between P0/P1/P2. |
| 3 | **Depth & layering** | **6.5** | P0 oversized blurred ghosts work nicely as atmospheric wallpaper, but lacks genuine 3D camera yaw/pitch perspective tilt, clear P1 mid-depth planes, and rare P3 foreground bokeh. |
| 4 | **Motion quality** | **6.2** | Archetype transitions are clear, but K05/K10 lack drop lunge/flash impact, K12 doesn't dissolve back into the wall, and K11 is empty. |
| 5 | **Composition & negative space** | **5.5** | K06 and K09 are well-composed; K02/K08 leave the left half blank, K03 piles all words into one corner, K05/K10 misplace the drop hero off-center, and K11 is empty. |
| 6 | **Rendering polish** | **6.2** | Crisp DirectWrite typography and fine hairline rules, severely penalized by the K03 text-collision bug and K11 missing words. |
| 7 | **Variety over time** | **7.5** | Effectively rotates distinct layout archetypes (Editorial Split K02/K08, Diagonal Cascade K03, Rule Split K04, Vertical Column K06, Poster Grid K07/K12, Center Focus K09) without consecutive repeats. |
| 8 | **Reference fidelity** | **6.5** | Matches font spec, P0 ghosts, and archetype list, but fails Editorial Split's left hero, fails Diagonal Cascade spacing in K03, fails K5 hero slam + flash, and fails K12 dissolve. |
| 9 | **Beat/drop responsiveness** | **5.2** | Weakest dimension: K05 and K10 show a medium, off-center "AFTERLIGHT" with no hero scale slam (1.35→1.0), no 2-frame flash, and no camera lunge. |
| 10 | **Readability** | **6.5** | Crisp in K01, K04, K06, K09, K12, but K03 is unreadable due to stacked word overlaps and K11 has no text. |

- **Exact Average:** **6.43 / 10.0**
- **Exact Minimum:** **5.2** (Beat/drop responsiveness)
- **Perception Tests:** **0 / 5 PASS**
- **Final Verdict:** **FAIL**

---

## 4. Top Actionable Fixes for Iteration 2

1. **Fix Diagonal Cascade spacing & add collision-free bounding-box layout (K03):** Ensure *Diagonal Cascade* steps words cleanly down-right at 12–18° across the full frame width with guaranteed bounding-box clearance (zero overlaps), displaying ≥ 4 distinct type tiers in K03.
2. **Make K05 & K10 genuine "hero slam + flash" drops:** Center (or hero-anchor) "AFTERLIGHT" at massive poster scale (25–35% of frame height, punching from 1.35× → 1.0×), add a crisp 2-frame flash / warm atmospheric bloom surge, stronger film grain spike, and visible camera lunge.
3. **Populate the left hero half in Editorial Split (K02, K08) and giant cell in Poster Grid (K07, K12):** In Editorial Split, place the phrase's highest-importance word at giant Anton/Playfair scale on the left half (`x=10–45%`) while smaller supporting words stack cleanly in the right column. In Poster Grid, span the hero word across a giant 2×2 or giant focal cell so the grid feels balanced rather than top-row-only.
4. **Add true 3D poster-wall camera perspective & K12 dissolve:** Apply subtle 3D perspective skew / camera yaw-pitch sway (`±4°`) across the P0/P1/P2 wall planes and distinct P1 receding-word dimming/blur so the wall feels genuinely spatial. In K12, progressively increase blur and reduce alpha so outro words visibly dissolve back into the P0 wall.
5. **Audit K11 (110s) empty frame & refine K01:** Ensure K11 renders the final chorus phrase rather than an empty grid, and soften K01 slightly so it feels closer to a faint, atmospheric ghost title intro.
