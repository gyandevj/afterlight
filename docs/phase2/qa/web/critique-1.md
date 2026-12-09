# Visual QA Critique — S8. Web (Iteration 1)

- **Reviewed render:** `web-iter1.png` (K01–K12 contact sheet)
- **Compared against:** `docs/phase2/qa/web/contact-before.png`, `PHASE2_BIBLE.md` (§S8 Web, lines 245–251)
- **Verdict:** **FAIL** (Average: **6.95 / 10.0**, Minimum: **5.8**, Perception Tests: **1 / 5 PASS**)
- **Gate:** Average >= 9.0, Minimum >= 8.5, 5/5 Perception Tests PASS

---

## 1. Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **FAIL** | K01 and K09 have an immediately clear, poetic focal mass, and K05/K10 establish strong starburst energy. However, in K03, K06, and K08 the words blend into the cluttered mid-gray spoke network with no dominant typographic focal point, and K11 has no text. |
| **2. Grayscale Test** | **FAIL** | The silk web and dew glints survive grayscale gracefully in K01, K02, K04, K07, and K09, but in K03, K06, and K08 the lyric words share nearly the same luminance value as the web spokes and dew drops directly behind them, causing figure-ground collapse. |
| **3. Thumbnail Test (160×90)** | **PASS** | Best silhouette of the three Stage 3D styles: at 160×90, the glowing moonlit webs (K02–K08, K10–K12) and lone dew-drop strands (K01, K09) read instantaneously and unmistakably as delicate spiderwebs (caveat: K03/K08 text is too small and K11 lacks text). |
| **4. Freeze-Frame Test** | **FAIL** | K01 and K09 are genuine freeze-frame winners. However, K05 and K10 are spoiled by an artificial flat vector oval drawn as the "shockwave ripple" and corner-crammed "Afterlight"; K03, K06, and K08 have messy text-over-spoke collisions and steep unreadable word tilts; K11 has no lyrics. |
| **5. Three-Meter Test** | **FAIL** | K01 ("Afterlight (Showcase)") and K09 ("Silence") are effortlessly readable from 3 meters, but K02, K03, K04, K06, K08, and K12 have thin, small, steeply angled serif text intersecting bright silk strands that becomes illegible at 3m, and K11 is empty of text. |

---

## 2. Harsh, Specific Criticisms (Visible Defects)

1. **Text collides with bright spokes/dew-drop glints and uses awkward steep angles (K03, K05, K06, K08, K10):** Because words sit directly *on top* of bright radial spokes and star glints without sufficient perpendicular offset or backdrop contrast, legibility suffers badly. In K08, "ocean" is tilted ~60° downward, "road" is steeply skewed, and "the" sits squarely over a spoke. In K06, "into" is tilted ~55° and nearly clipped by the top frame edge, while "gold" sits directly over the center rings. In K03, "opens" sits right over the glowing active strand and a bright dew-drop flare.
2. **Flat, sterile geometric oval ring for the K05/K10 drop shockwave (K05, K10):** Look closely at K05 (45.2s) and K10 (101.2s): the drop "shockwave ripple" is rendered as a smooth, rigid, low-alpha gray ellipse floating over the web! It looks like an artificial vector overlay rather than an organic Verlet tension ripple displacing the silk strands outward. Meanwhile, the drop hero word "Afterlight" is medium-small and jammed into the upper-left corner (K05) or lower-right corner (K10) instead of commanding the composition.
3. **Weak typographic hierarchy — function words equal content words (K02, K03, K04, K08, K12):** The Bible specifies *Instrument Serif (hero/large), Inter Tight 500 (small)*. Yet in K02 ("We", "trace", "every", "neon"), K03 ("When", "the", "midnight", "skyline", "opens"), and K08 ("Times", "through", "road", "ocean", "the", "Heart", "on"), function words like "the" and "on" are nearly the same size as hero nouns ("midnight", "ocean", "Times"). Even in K06 where "tonight" is larger, it is rendered dim gray while the dew drop underneath it steals all the luminance!
4. **K11 (110s final chorus) has zero lyric text:** K11 renders a delicate web with one glowing spoke and dew glint, but zero words on screen during the final chorus. (Same K11 gap observed across Branches and Ship — check Demo Fixture v2 timing or phrase-window logic at 110s.)
5. **Capture thread still reads as concentric closed rings rather than an organic spiral (K02, K04, K05, K07, K10):** The Bible explicitly calls for *a spiral capture thread (not perfect rings) with catenary sag* and *irregular spoke angles and lengths*. While there is nice catenary sag, the threads still form closed concentric polygon rings with fairly regular 360° spoke spacing in K04, K05, K07, and K08.
6. **Pitch-black backdrop lacks moonlight atmosphere and visible out-of-focus background silk (K01–K12):** The feel is *"delicate silk in moonlight"* with *"a few out-of-focus background threads"*. Currently the background is near-pure black `#000000` with barely discernible blurred arcs; adding a very subtle midnight-blue moonlight radial haze (`#050A14 → #020408`) and slightly clearer soft-focus background silk strands will unlock real depth without hurting the dark aesthetic.

---

## 3. Ten-Dimension Rubric Scores

| # | Dimension | Score | Frame Citations & Justification |
|---|---|---|---|
| 1 | **Typographic hierarchy & size variation** | **5.8** | Instrument Serif has lovely elegance, but size hierarchy between T0 function words ("the", "on", "We") and T3/T4 hero words ("midnight", "ocean", "Afterlight") is far too flat in K02, K03, K08, K12. |
| 2 | **Color harmony & palette** | **8.0** | Strongest palette of the three styles: moonlight silver-blue silk with warm pearl/blush active strand and crisp glints feels cohesive and refined; would benefit from a subtle moonlit midnight gradient backdrop. |
| 3 | **Depth & layering** | **6.8** | Crisp foreground silk + dew glints work well, but out-of-focus background threads are too faint to register in most frames (K02, K04, K06, K07, K09, K12) and atmospheric moonlight depth is missing. |
| 4 | **Motion quality** | **7.0** | Catenary sag, illuminated tension strands, and flashing dew drops convey elasticity well; hurt by the rigid flat vector oval ring in K05/K10 instead of a true silk-displacing wave. |
| 5 | **Composition & negative space** | **6.8** | K01 and K09 are poetic and beautifully balanced; K02/K04/K07 breathe well; penalized by corner-crammed "Afterlight" in K05/K10 and top-edge clipping of "into" in K06. |
| 6 | **Rendering polish** | **7.2** | Razor-sharp anti-aliased silk curves and lovely 4-point dew glints; dragged down by text overlapping bright spokes/glints (K03, K05, K06, K08, K10) and the artificial oval in K05/K10. |
| 7 | **Variety over time** | **7.5** | Good progression from 6-spoke K02 to dense K03/K08, lone strand K09, and delicate K12; penalized by missing text in K11 and slight similarity between K01 and K09. |
| 8 | **Reference fidelity** | **7.4** | Closest of the three to its Bible spec (nails K02 6-spoke, K03 larger web, K09 lone strand + single dew drop, Instrument Serif on strand angles); misses true spiral capture thread, organic drop ripple, and hero/small type split. |
| 9 | **Beat/drop responsiveness** | **6.8** | All dew drops flashing in K05/K10 looks great, but the flat oval ring feels cheap and "Afterlight" doesn't surge in scale/presence on the drops. |
| 10 | **Readability** | **6.2** | K01, K07, and K09 are crisp and clear, but steep word rotations (K06, K08), spoke/glint collisions (K03, K05, K06, K08, K10), and missing K11 text drag legibility down. |

- **Exact Average:** **6.95 / 10.0**
- **Exact Minimum:** **5.8** (Typographic hierarchy & size variation)
- **Perception Tests:** **1 / 5 PASS** (Thumbnail PASS; Squint, Grayscale, Freeze-Frame, Three-Meter FAIL)
- **Final Verdict:** **FAIL**

---

## 4. Top Actionable Fixes for Iteration 2

1. **Clamp word tilt angles, offset text cleanly off strands, and enforce T0–T4 scale hierarchy:** Clamp word rotation to `±28°` (readable upright orientation; never near-vertical or upside-down like "ocean"/"into" in K08/K06), offset word baselines perpendicular to their spoke with a subtle dark soft halo behind active words so text never fights bright spokes/dew glints, and enforce clear Instrument Serif (hero/large T3–T4, 2.5×–3.5× larger) vs. Inter Tight 500 (small T0–T1 function words). Ensure active hero words (like "tonight" in K06, "Afterlight" in K05/K10) are brighter than the dew drops beneath them.
2. **Replace the flat oval shockwave ring in K05/K10 with an organic silk-displacing ripple:** Remove the smooth vector ellipse overlay. Instead, propagate a radial Verlet displacement wave along the actual spiral capture threads and spokes (briefly brightening each spiral segment as the wave crosses it) + flash all dew drops + scale/illuminate "Afterlight" as a commanding hero focal point safely inside the frame margins.
3. **Convert concentric rings into a true continuous spiral capture thread with irregular spoke asymmetry:** Advance radius monotonically around each turn so the capture thread genuinely spirals outward with organic catenary sag, and increase spoke-angle and spoke-length irregularity so webs never look like regular polygons.
4. **Add subtle moonlight atmosphere & clearer out-of-focus background silk:** Introduce a very soft nocturnal radial moonlight gradient (`#060C18 → #020307`) and raise the visibility of 2–4 soft-blurred background silk strands (especially in K01 to differentiate it from K09's stark breakdown).
5. **Audit K11 (110s) empty frame:** Ensure K11 renders the final chorus lyrics instead of an unlabelled web.
