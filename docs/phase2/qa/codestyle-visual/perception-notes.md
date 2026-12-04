# Perception Test Notes — S6 Codestyle Visual

## Iteration 1 Summary (All 5 FAIL — Avg 4.85, Min 3.0)
- **Squint:** FAIL — Heavy 45°-mitered coral border overpowered dark box; K1/K5/K10/K11 lacked an inner focal point.
- **Grayscale:** FAIL — Outer border brightest mass; syntax boilerplate matched lyric size/luminance; flat black background.
- **Thumbnail (160×90):** FAIL — ~3.5% monospace collapsed into unreadable streaks; identical dark boxes across all 12 frames.
- **Freeze-frame:** FAIL — Severe right/bottom overflow, viewport clipping (`K4, K5, K8`), filename collisions (`K5, K8`), blank active lines on drops (`K5, K10, K11`).
- **Three-meter:** FAIL — No lyrics on K5/K10/K11, edge-clipped lyric in K8, undersized lyrics drowned in syntax chrome.

---

## Iteration 2 Detailed Notes (2 PASS / 3 FAIL — Avg 7.68, Min 7.0)

### 1. Squint Test — **PASS (marginal)**
- **Observation:** Heavily blurred, the smooth orbiting perimeter light now recedes gracefully into soft warm lobes and dark breathing troughs instead of screaming like a picture frame. Inside every card (`K01–K12`), the bright glowing lyric + red block caret reads as a single clear focal center.
- **Remaining gap:** `K05` (Drop 1) lacks the unmistakable luminous energy peak that `K10` (Drop 2) achieves with its teal compile sweep, and `K11`'s 4-letter fragment (`"Afte|`) creates a weak, narrow focal mass compared to `K03`, `K07`, or `K09`.

### 2. Grayscale Test — **PASS**
- **Observation:** Desaturated to pure luminance, the bright white active lyric strings cleanly outrank dimmed syntax boilerplate (`from cue in stage`, `SELECT lyric FROM stage`, `float4 MainPS`) and blurred P0 distant lines, while the perimeter glow stays balanced in mid-gray values.
- **Remaining gap:** Because the S6 reactive aurora backdrop is still nearly invisible outside the frosted card, the dark card exterior (`#0A0C14`) barely separates tonally from the `#000000` background on non-K10 frames.

### 3. Thumbnail Test (160×90) — **FAIL**
- **Observation:** `K01` (`stage.ready`), `K05` (`Afterligh`), `K09` (`Silence`), and `K10` (`Afterligh`) are marginally distinguishable at 160×90. However, verse and chorus frames (`K02, K03, K04, K06, K08, K11, K12`) use slightly smaller active type (~4.2–4.8% height) that still collapses below clean readability at thumbnail size, and `K02–K12` share an identical large dark window rectangle silhouette.
- **Target fix:** Unify active lyric size at 5.6–6.6% height across `K02–K12`, add IDE ghost-autocomplete completion for mid-typed words, and vary card scale/aurora glow by section (`K09` compact Zen card, `K05/K10` bold compile sweeps).

### 4. Freeze-Frame Test — **FAIL**
- **Observation:** Zero overflow or clipping bugs remain, and `K01`, `K09`, and `K10` are close to poster-worthy. However, freezing on `K05` (`"Afterligh|`), `K06` (`"into gold toni|`), `K10` (`"Afterligh|`), or `K11` (`"Afte|`) exposes broken mid-word fragments, and P0 lines at the top of `K03–K12` suffer visible vertical half-slicing under the titlebar divider plus raw mid-word ellipses (`walls i...`, `into go...`, `us cl...`).
- **Target fix:** Show IDE ghost-autocomplete text ahead of the red caret, apply a 56 px vertical alpha-fade mask at top/bottom of the code body, and snap P0 ellipsis truncation to whole words.

### 5. Three-Meter Test (0.3 s at 1080p viewed small) — **FAIL (marginal)**
- **Observation:** `K01`, `K03`, `K07`, `K09`, and `K12` are crisp and readable in ~0.3 s. However, mid-word cutoffs (`"Afte|` in `K11`, `"Afterligh|` in `K05/K10`, `"into gold toni|` in `K06`) stall instant 0.3 s comprehension, slightly smaller verse type (`K02, K04, K08`) reduces distance punch, and tight inner white bloom slightly softens monospace vertical stems (`f/r/l/i` in `K05`).
- **Target fix:** Ghost-complete active words, standardize 5.6–6.6% lyric cap height, and tighten inner white bloom radius ~25% while keeping outer colored halation.

---

## Iteration 3 Detailed Notes (5/5 PASS — Avg 8.79, Min 8.2; Narrow Gate Fail on K05 Sweep & 1080p Chip Bug)

### 1. Squint Test — **PASS**
- **Observation:** Heavily blurred, every single frame (`K01–K12`) resolves into one clean central bright focal word + red caret inside a centered frosted card surrounded by smooth, organic orbiting perimeter lobes. Section card scale changes (`K01`, `K09`, `K12` compact vs `K02–K08, K10–K11` expansive) are unmistakable even under heavy blur.

### 2. Grayscale Test — **PASS**
- **Observation:** Desaturated, luminance hierarchy is clear and confident across all 12 frames: glowing active lyrics lead cleanly over dimmed syntax boilerplate, soft IDE ghost-autocomplete text (`ght";` `K06`, `light` `K11`), and optically blurred P0 context lines. The directional 1 px top-left specular rim and outer aurora halos (`K01, K09, K10`) separate the floating frosted glass from `#000000`.

### 3. Thumbnail Test (160×90) — **PASS (marginal)**
- **Observation:** Active focal words (`stage.ready`, `We trace every`, `skyline opens`, `Afterlight`, `Afterlight shines`, `Silence`) remain legible and visually inviting at 160×90, and varied card sizes (`K01, K09, K12` vs `K02–K08`) eliminate the monotonous grid silhouette seen in Iterations 1–2. Minor caveat: `K11` (`After|light`) and dimmed `K12` soften slightly at 160×90.

### 4. Freeze-Frame Test — **PASS**
- **Observation:** `K03.png`, `K07.png`, `K09.png`, `K01`, and `K10` are poster-worthy title frames: zero overflow, zero viewport clipping, zero half-sliced P0 lines, silky hardware GaussianBlur depth, and complete words via IDE ghost-autocomplete. Remaining blemishes are surgical: 1080p contact-sheet tiles drop inline hint chips (`K03, K06, K07, K08, K10, K12`) that render cleanly in 768p singles, `echo` chips lack icons (`K04, K11`), and `K05`'s compile sweep hairline at x≈78% mimics a minimap divider.

### 5. Three-Meter Test (0.3 s at 1080p viewed small) — **PASS**
- **Observation:** All active lyrics across `K01–K11` read cleanly as whole words in < 0.3 s at >10:1 local contrast—including previously broken `K05` (`Afterlight`), `K06` (`into gold tonight`), `K10` (`Afterlight`), and `K11` (`Afterlight`). Minor caveat: `K12` outro (`Fade slowly into`) dims to ~45% contrast, slightly soft from three meters.

---

## Iteration 4 Detailed Notes (5/5 PASS — Avg 9.13, Min 9.0; GATE PASS)

### 1. Squint Test — **PASS**
- **Observation:** Heavily blurred, every single tile (`K01–K12`) resolves into one crisp central focal mass inside a centered frosted card, with both Drop 1 (`K05`, warm rose-gold vertical light curtain) and Drop 2 (`K10`, electric cyan light curtain) reading unmistakably as energetic peaks balanced by smooth orbiting perimeter lobes.

### 2. Grayscale Test — **PASS**
- **Observation:** Desaturated to pure luminance, the typographic hierarchy holds decisively across all 12 frames (`active lyric > syntax boilerplate > IDE ghost-autocomplete > hardware-blurred P0`), while the directional 1 px specular card bevel and luminous vertical compile sweeps (`K05, K10`) separate cleanly from `#000000`.

### 3. Thumbnail Test (160×90) — **PASS**
- **Observation:** Active focal words (`stage.ready`, `We trace every`, `skyline opens`, `Afterlight`, `Afterlight shines`, `Silence`) remain legible at 160×90, both drops (`K05, K10`) stand out immediately as bright sweeping events, and compact (`K01, K09, K12`) vs. expansive (`K02–K08, K10–K11`) card geometry creates lively rhythm across the 4×3 sheet.

### 4. Freeze-Frame Test — **PASS**
- **Observation:** `K01`, `K03.png`, `K05_iter4.png`, `K07.png`, `K09.png`, `K10`, and `K12` are all genuinely poster-worthy frames: zero overflow, zero edge clipping, zero half-sliced P0 lines, silky GaussianBlur P0 depth, complete words via IDE ghost-autocomplete + closing delimiters, restored inline chips on 9/10 lyric frames, and a clean closing `}` + fading caret on `K12`.

### 5. Three-Meter Test (0.3 s at 1080p viewed small) — **PASS**
- **Observation:** All 12 frames (`K01–K12`)—now including lifted `K12` outro contrast (`≥65%`) with fading `#FF3B4E` caret and complete ghost-previewed words (`K05, K06, K10, K11`)—read cleanly in < 0.3 s at >10:1 local contrast.
