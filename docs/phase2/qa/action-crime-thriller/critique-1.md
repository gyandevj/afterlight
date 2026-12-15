# Visual QA Critique — S10. Action Crime Thriller (Iteration 1)

- **Style:** `S10. Action Crime Thriller` (10× Flagship)
- **Iteration:** 1
- **Spec Reference:** `PHASE2_BIBLE.md` §B3 (LookProfile), §B4 (Typography), §S10 (Action Crime Thriller); `references/image(20261127-033236).png`
- **Artifacts Inspected:**
  - `docs/phase2/qa/action-crime-thriller/contact-iter1.png` (full-res 1920×1080 4×3 contact sheet, inspected at 1:1 row crops + derived grayscale & 160×90 thumbnail views)
  - `C:\Users\gyand\.gemini\antigravity\brain\8078a3c1-1978-49a9-9b8b-af06e0b03310\scratch\thriller-iter1.png`
  - `references/image(20261127-033236).png`
- **Motion Clip:** Not yet rendered for Iteration 1 (30 s 60 fps K04→K06 MP4 required before final gate sign-off).
- **Verdict:** **FAIL**
  - **Rubric Average:** **6.21 / 10.0** *(Gate: ≥ 9.0)*
  - **Rubric Minimum:** **5.5 / 10.0** — Composition & negative space *(Gate: ≥ 8.5)*
  - **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS)*

---

## Art Director's Verdict

Right now this reads like a clean 2× wireframe prototype of a tactical UI, not a 10× prestige noir/crime-thriller title sequence. The palette restraint and font pairing are pointed in the right direction—and thankfully there are no weapons, gore, or cheap purple glitches—but nearly every frame collapses into 85% flat black emptiness punctuated by over-bloated white text halos that blur letter counters into soft neon signage instead of razor-sharp cinema typography. Worse, the sequence commits fatal storytelling and editorial blunders: Drop 1 (K05) and Drop 2 (K10) are near-identical clones of a stretched-oval thermal gradient with zero freeze-frame impact slam; K09 literally clips `SILENCE` into `SILENCI` with an invisible black bar; four frames scramble natural English reading order (`We every trace NEON`, `SHADOW Every PULLS`, `THROUGH TIMES road ocean`, `Fade INTO SLOWLY`); and function words like `INTO` and `THROUGH` get promoted to giant display headers while concrete nouns shrink into dim gray dust. To earn the flagship badge, Layer 1 and Layer 2 must wake up with tactile dossier plates, crisp high-contrast callout cards, true circular tactical optics, surgical red film halation instead of hazy white bloom, and two genuinely explosive, visually distinct drop slams.

---

## Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **FAIL** | K03 splits visual weight between `OPENS` (top-right) and `MIDNIGHT` (bottom-left) while `When`/`the`/`skyline` vanish. K06 leaves `INTO`/`HORIZON`/`GOLD` as an undifferentiated mid-gray diagonal clump competing behind `TONIGHT`. K12 has no commanding focal point (`INTO` and `SLOWLY` sit at similar visual mass while `Fade` disappears). |
| **2. Grayscale Test** | **FAIL** | Desaturating `contact-iter1.png` kills almost all tactical genre cues: low-luminance red stamps (`REDACTED` K09, `CASE CLOSED` K12), evidence strings/pins (K03), radar sweep lines (K04), and the timeline playhead (K07) sink to near-black. K05/K10's thermal oval degrades into a muddy gray smudge, and `Fade` (K12) vanishes completely. |
| **3. Thumbnail Test (160×90)** | **FAIL** | K09 unmistakably reads `SILENCI`—appearing as a typo/clipping bug because the black redaction bar is invisible against `#000000`. Over-bloated white bloom smears letter counters on `NEON` (K02), `SHINES` (K07), and `SILENCI` (K09). On K01, K06, K07, K11, and K12, all crime-thriller identity evaporates into generic white/gray text on black. |
| **4. Freeze-Frame Test** | **FAIL** | Fewer than 2 of 12 frames approach poster-worthiness, and none reach 10× prestige title-sequence quality. K05/K10 look like soft PowerPoint ovals rather than cinematic impact slams; K06 is barren black; K09 freezes mid-gibberish (`SILENCI`); K11 tilts a lonely card inside unrotated brackets; K12 is empty void with a dim stamp. |
| **5. Three-Meter Test** | **FAIL** | Reading in ≤ 0.3 s breaks on K09 (`SILENCI` truncated) and fails due to scrambled spatial word order on K02 (`We every trace NEON`), K04 (`SHADOW Every PULLS`), K08 (`THROUGH TIMES road ocean`), and K12 (`Fade INTO SLOWLY`). Low-contrast secondary words (`We` K02, `the` K03, `Fade` K12) drop out at distance, and heavy bloom softens glyph edges on K02/K07. |

---

## Harsh, Specific Criticisms (10 Findings)

1. **Drop 1 (K05) and Drop 2 (K10) are visual clones AND fail the Bible's freeze-frame impact-slam spec (K05, K10, K08).**
   Both K05 (45.2 s) and K10 (101.2 s) fire the exact same `MODE: HEATSIGNATURE` shot with centered `AFTERLIGHT`, the exact same aspect-distorted orange/red oval, the exact same vertical scale bar on the right, and the exact same vertical gradient fill. Worse, K08 (`TIMES`) *also* reuses `HEATSIGNATURE`—putting the weakest shot on 3 of 12 frames (25%). Neither drop delivers Bible S10's **80 ms freeze-frame slam, circular shockwave ring, red/amber impact flash, camera shake cue, or crisp chromatic split**; instead they feel soft, warm, and sleepy.

2. **K09 truncates the lyric to `SILENCI`—a direct violation of "Never: unreadable lyrics" (K09).**
   At 95 s, the redaction wipe is caught covering the final letter `E`, and because the redaction bar is nearly `#000000` against a `#000000` background (only hinted by a 1 px hairline outline), it does not read as a redaction strip at all—it reads as a clipped typo (`SILENCI`). Furthermore, the `REDACTED` stamp is dim muddy red and vanishes in grayscale and thumbnail views.

3. **Active hero typography is ruined by bloated, fuzzy pinkish-white bloom instead of razor-sharp type + tight `#FF2A2A` film halation (K02, K03, K04, K06, K07, K09, K11).**
   Compare the Bible spec (*"razor-sharp kinetic type"*, LookProfile `Bloom thr 0.70 / int 0.90`, `Halation #FF2A2A 0.25`, `CA 1.4 px`) to K02 (`NEON`), K03 (`OPENS`), K04 (`PULLS`), K07 (`SHINES`), and K09 (`SILENCI`): a heavy wide Gaussian halo bleeds directly into the inner counters of `O`, `P`, `E`, `N`, and `S`, making the flagship display face look blurry and cheap rather than surgical and high-contrast.

4. **Spatial layout scrambles natural English reading order on four keyframes (K02, K04, K08, K12).**
   Top-to-bottom / left-to-right scanning produces nonsensical phrases:
   - **K02:** `We` (top-left) → `every` (top-center) → `trace` (bottom-left) → `NEON` (bottom-right) reads *"We every trace NEON"*.
   - **K04:** `SHADOW` is positioned *above* `Every`, reading *"SHADOW Every PULLS"*.
   - **K08:** `THROUGH` (top) → `TIMES` (center) → `road` (lower-right) → `ocean` (lower-left) scrambles phrase order.
   - **K12:** `Fade` (top-left) → `SLOWLY` (mid-right) → `INTO` (bottom-left) reads *"Fade SLOWLY INTO"* or *"Fade INTO SLOWLY"* depending on eye entry.

5. **Word-importance scoring promotes trivial prepositions to display-caps hero/T3 while shrinking concrete nouns (K06, K08, K12).**
   In **K06**, `INTO` is rendered in the exact same large uppercase display font and size as `HORIZON` and `GOLD`. In **K08**, `THROUGH` towers at the top in massive display caps while `ocean` and `road` sit tiny and lowercase below. In **K12**, `INTO` is locked inside the active framing brackets as the hero word while `Fade` nearly disappears at ~18% luminance!

6. **Layer 1 (Background) and Layer 2 (Midground) collapse into flat black void—missing the Bible's high-contrast callout cards and 3-plane depth (K01, K02, K06, K07, K11, K12).**
   Bible S10 specifies *"high-contrast callout cards (`EXHIBIT 0417`, `CAM 03`, `REC ●`, timestamps ticking with the song clock, fake coordinates, `CLASSIFIED` stamps)"*, slow-parallax dossier grid, directional light streaks with dust in beams, and faint scanlines. In Iteration 1, every frame is 80–90% featureless `#000000`. There are **zero** high-contrast midground callout cards—only microscopic ~6–7 px top/bottom HUD strings that sit inside the perimeter glow seam and vanish at normal viewing distance.

7. **Element collisions, broken bracket rotation, and aliased vector artifacts undermine craftsmanship (K03, K04, K05, K08, K10, K11).**
   - **K03:** The `the` evidence card collides with the top border and pin dot of the `MIDNIGHT` card (`EX-0603`), and the `OPENS` card border clashes directly with the yellow kinetic framing brackets.
   - **K11:** `AFTERLIGHT` and its evidence rectangle are rotated ~3° CCW, but the yellow framing brackets stay axis-aligned and slice across the tilted frame corners; worse, it is an `EVIDENCEBOARD` shot with only one word and zero strings.
   - **K04:** The radar sweep wedge above `PULLS` renders as ~12 discrete, aliased thin red radial stripes instead of a smooth volumetric radar cone.
   - **K05, K08, K10:** The thermal rings are drawn in normalized UV space and stretched into wide ~1.6:1 ovals instead of true pixel-space circles.

8. **Shot scheduling violates the "never the same twice in a row" rule and several shots look empty/unbuilt (K01→K02, K06, K12).**
   - **K01 and K02** both use `MODE: TARGETLOCK` consecutively.
   - **K06 (`MODE: SURVEILLANCEFEED`)** during the full-intensity Chorus is practically a blank black canvas—no CCTV scanlines, no visible `● REC` indicator badge, no lens reticle/focus brackets, no security-cam grain or timestamp overlay box.
   - **K12 (`MODE: CASEFILESTAMP`)** fails the Bible's *"fade to a redacted file / K12 stamped file"* brief: there is no dossier sheet, redacted document lines, or folder structure—only three dim words and a tiny low-contrast `CASE CLOSED` stamp floating in empty space.

9. **Build (K04) and Chorus (K06) have flat musical-section energy curves (K04, K06).**
   Bible S10 calls for K04 (*Build*) to tighten the vignette, pulse like a heartbeat, and close reticles in with `BuildAmount`, and K06 (*Chorus*) to hit *"full three-layer intensity"*. Instead, K04 looks no tighter or higher-tension than Verse K02, and K06 immediately collapses in visual density right after Drop 1.

10. **Non-drop hero scale falls short of the 15–22% Bible target, and film grain / chromatic aberration look under-realized (K01–K12).**
    Across K02 (`NEON`), K03 (`OPENS`), K04 (`PULLS`), K07 (`SHINES`), K08 (`TIMES`), and K12 (`INTO`), the hero word height sits around ~10–14% of frame height (below the 15–22% hero tier target). Meanwhile, the LookProfile's signature `Grain 0.050` and `CA 1.4 px` optical bite are barely felt, leaving dark areas looking digital and clinical rather than 35mm noir cinema.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Frame Citations & Rationale |
|---|---|---:|---|
| 1 | **Typographic hierarchy & size variation** | **6.8** | Good Anton/Bebas vs Inter Tight pairing (K02, K03, K04, K08), but crippled by function words (`INTO` K06/K12, `THROUGH` K08) promoted to huge display caps, flat secondary sizing in K06, sub-15% non-drop hero height (K02–K04, K07–K08), and microscopic illegible Mono HUD. |
| 2 | **Color harmony & palette** | **7.5** | Disciplined adherence to noir `#000000` / `#ECE9E1` / `#FF2A2A` / `#FFB020` / `#7A8CA5` palette with zero tacky neon/gore; penalized by blown pinkish-white bloom clipping (K02, K07, K09), muddy brown-orange thermal fill (K05/K08/K10), and low-luminance red elements dying in grayscale (K03, K09, K12). |
| 3 | **Depth & layering** | **5.8** | Three nominal planes exist, and K03 hints at multi-card space, but Background and Midground sit at ~5–12% contrast so K01, K06, K07, K11, K12 read as flat 1-layer voids. Zero high-contrast midground callout cards, zero dust-in-beams depth, and flat borderless dark cards in K03. |
| 4 | **Motion quality** | **6.5** | *(Still-frame evaluation; MP4 not yet supplied.)* Framing brackets track active words (K02, K04, K07) and K07 playhead aligns cleanly, but drops K05/K10 show zero impact-slam physics cues (no shockwave ring, chromatic split, or shake energy), K09 wipe stalls mid-glyph, and K11 brackets fail to follow card rotation. |
| 5 | **Composition & negative space** | **5.5** | Scrambled reading orders on 4 frames (K02, K04, K08, K12), box/pin & bracket collisions in K03 and K11, aspect-squashed ellipses in K05/K08/K10, and dead-center empty framing in K01/K07/K11/K12. |
| 6 | **Rendering polish** | **6.0** | Clean perimeter gradient and crisp straight vector lines, but undermined by heavy blurry bloom filling letter counters (K02, K03, K04, K07, K09), aliased wireframe radar stripes (K04), stretched ellipses (K05/K08/K10), missing 35mm grain/CA crispness, and corner HUD clashing with the perimeter glow seam. |
| 7 | **Variety over time** | **5.6** | All 8 shot names exist in code, yet K05 and K10 are visual clones, `HEATSIGNATURE` eats 3 of 12 frames (K05/K08/K10), `TARGETLOCK` repeats back-to-back (K01→K02), and K06/K11/K12 lack strong visual identity distinct from plain dark text. |
| 8 | **Reference fidelity** | **6.2** | Captures the dark perimeter-glow ambiance of `references/image(20261127-033236).png` and avoids weapons/gore, but misses core S10 Bible deliverables: midground callout cards, tightening K04 build reticles, freeze-frame drop slams (K05/K10), rich Chorus surveillance feed (K06), and stamped redacted dossier Outro (K12). |
| 9 | **Beat/drop responsiveness** | **6.0** | Perimeter light surges cleanly on K05/K10 and hero scale grows on drops, but K04 Build shows almost no tightening reticle/vignette escalation, K05/K10 lack explosive percussive drop impact, and K06 Chorus drops drastically in visual density immediately after the drop. |
| 10 | **Readability** | **6.2** | Strong local hero contrast against black, but fatally docked for K09 clipping `SILENCE` into `SILENCI`, 4 scrambled phrase reading orders (K02, K04, K08, K12), bloom softening interior glyph counters (K02, K07, K09), and near-invisible secondary words (`We` K02, `the` K03, `Fade` K12). |

- **Exact Average:** `(6.8 + 7.5 + 5.8 + 6.5 + 5.5 + 6.0 + 5.6 + 6.2 + 6.0 + 6.2) / 10` = **6.21**
- **Exact Minimum:** **5.5** *(Composition & negative space)*
- **Gate Result:** **FAIL** *(Requires Avg ≥ 9.0, Min ≥ 8.5, and 5/5 Perception Tests PASS)*

---

## Top Actionable Fixes for Iteration 2 (Priority Order)

1. **Fix Typography Polish, Word Importance, and Reading Order (Targets: Readability, Hierarchy, Composition):**
   - **Tame the white bloom / restore razor-sharp edges:** Raise bloom threshold / tighten blur radius on foreground display type so letter counters (`O`, `P`, `E`, `N`, `S`) stay crisp `#ECE9E1`; move the glow energy into tight **signal-red `#FF2A2A` edge halation** and subtle **1.4 px RGB chromatic split** on kinetic impacts.
   - **Enforce monotonic reading order** (strict left-to-right, top-to-bottom progression within asymmetric layouts) so K02, K04, K08, and K12 always read naturally in < 0.3 s.
   - **Fix function-word tier demotion:** Ensure stop-words (`into`, `through`, `the`, `we`, `every`) never receive T3/T4 display-caps hero promotion (`INTO` in K06/K12, `THROUGH` in K08); boost concrete nouns (`ocean`, `road`, `skyline`, `Fade`) and keep non-drop hero heights cleanly in the **15–20%** range while keeping secondary words ≥ 45% luminance (`#8FA2BC`–`#B5C2D4`).

2. **Re-engineer Drops (K05 & K10) and Build (K04) to 10× Cinema Standard (Targets: Beat/Drop, Variety, Polish):**
   - **Ban duplicate drop shots:** Never fire `HEATSIGNATURE` on both drops (and cap `HEATSIGNATURE` to at most 1 frame in K01–K12!). Give **K05 (Drop 1)** and **K10 (Drop 2)** radically distinct layouts/shots (e.g., K05 = Tactical Target-Lock Slam with circular expanding shockwave ring, stark chromatic RGB split, high-contrast red/amber flash strip & perimeter surge; K10 = Classified Red-Alert Split-Screen / Case-File Impact Slam with inverted red-on-cream or amber-strobe callout bars and shockwave burst).
   - **Fix circular optics:** Draw all rings, reticles, radar sweeps, and thermal halos in **true pixel-space circles** (no UV aspect-ratio squashing!), and replace K04's striped wireframe radar wedge with a smooth volumetric sweep gradient + **tightening multi-ring build reticles and closing vignette** scaled by `BuildAmount`.

3. **Build Real Layer 1 & Layer 2 Crime-Thriller Atmosphere & High-Contrast Callout Cards (Targets: Depth, Reference Fidelity, Grayscale/Thumbnail):**
   - Add tangible **midground tactical callout cards** (translucent dark steel `#12161E` plates with bright `#ECE9E1`/`#FFB020`/`#FF2A2A` headers, mini telemetry waveforms/bars, blinking high-contrast `● REC` pill badge, `EXHIBIT 0417` / `CAM 03` tags with crisp leader lines) that survive grayscale and 160×90 thumbnail scale!
   - Lift Layer 1 atmosphere: subtle visible blueprint dossier grid with `+` intersection crosshairs, directional volumetric light beams with drifting dust motes, legible subtle scanlines, and real `0.050` cinema film grain.
   - Bump top/bottom HUD metadata font size to a crisp readable 11–13 px (1080p) and pull it safely inside the perimeter light margin so it never collides with the edge glow.

4. **Fix Shot-Specific Broken Visuals & Scheduler Rules (Targets: Variety, Readability, Freeze-Frame):**
   - **No consecutive shot repeats:** Fix K01 → K02 repeating `TARGETLOCK` (make K01 a bespoke Dossier Briefing Cover / File Open sequence).
   - **K09 (`RedactionReveal`):** Make the redaction bar a visible tactile matte charcoal strip (`#1E222A` with bold red/amber laser scan edge) and tune reveal timing so the full word `SILENCE` is legible (or cleanly decrypted through a semi-transparent scan pass) rather than truncated to `SILENCI`. Boost the `REDACTED` stamp luminance/border weight so it pops in grayscale.
   - **K03 & K11 (`EvidenceBoard`):** Enforce non-overlapping card bounding boxes with subtle drop shadows + pinned photo/index-card texture; rotate framing brackets to match card angle (or lock active hero card level); never trigger `EvidenceBoard` on a 1-word phrase with zero connections (K11).
   - **K06 (`SurveillanceFeed`):** Turn Chorus K06 into full 3-layer CCTV intensity—visible viewfinder reticle, lens frame guides, crisp `● REC` badge, scanline/noise texture, camera telemetry overlay, and bold 3-tier hierarchy.
   - **K12 (`CaseFileStamp`):** Render an actual dark redacted dossier document/folder graphic with redacted text bars, case header, and a bold, high-contrast, textured `CASE CLOSED` stamp across the frame.

5. **Render K04→K06 60 fps MP4 for Iteration 2 QA:**
   - Include the 30 s 60 fps clip covering Build → Drop 1 → Chorus so Motion Quality (eased springs, 80 ms freeze-frame hit, camera shake decay, and < 3 Hz flash safety) can be verified directly rather than inferred from stills.
