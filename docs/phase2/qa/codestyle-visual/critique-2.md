# Visual QA Critique — S6 Codestyle Visual (Iteration 2)

- **Style:** `codestyle-visual` (S6 — Codestyle Visual)
- **Iteration:** 2 (Delta vs Iteration 1: Avg `4.85 → 7.68` [+2.83], Min `3.0 → 7.0` [+4.0])
- **Reviewed Assets:**
  - Contact sheet (K01–K12): `C:\Users\gyand\.gemini\antigravity\brain\c169819f-2c2d-411d-bdbf-135a6b0bdf27\scratch\codestyle-visual_contact_iter2.png`
  - Full key frame K05 (Drop 1, 45.2 s): `C:\Users\gyand\.gemini\antigravity\brain\c169819f-2c2d-411d-bdbf-135a6b0bdf27\scratch\codestyle-visual_K05_iter2.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Rubric Result:** **Average = 7.68 / 10.0 · Minimum = 7.0 / 10.0 · GATE: FAIL** (requires avg ≥ 9.0, min ≥ 8.5)

---

## 1. Five Perception Tests (Contact Sheet K01–K12)

*(Full test-by-test breakdown also recorded in `docs/phase2/qa/codestyle-visual/perception-notes.md`.)*

| Test | Verdict | Concrete Observation |
|---|---|---|
| **Squint test** | **PASS (marginal)** | Major turnaround: the smooth orbiting perimeter rim no longer overpowers the center, and the glowing white lyric + red caret inside the card forms one clear focal point on K01–K12. Caveat: K05 lacks K10's compile sweep glow, and K11's `"Afte|` focal cluster is too narrow. |
| **Grayscale test** | **PASS** | Active lyric words clearly dominate luminance hierarchy over dimmed syntax boilerplate and blurred P0 lines, while the perimeter rim stays balanced in mid-gray lobes/troughs. Caveat: dark card exterior barely separates from `#000000` without a visible aurora behind it. |
| **Thumbnail test (160×90)** | **FAIL** | K01, K05, K09, and K10 are marginally readable, but verse/chorus frames (`K02, K04, K06, K08, K11, K12`) drop below clean legibility at 160×90 (~4.2–4.8% height), and K02–K12 share an identical large dark window silhouette. |
| **Freeze-frame test** | **FAIL** | Overflow/clipping bugs are gone and K01/K09/K10 are close to poster-grade, but pausing on `K05` (`"Afterligh|`), `K06` (`"into gold toni|`), `K10` (`"Afterligh|`), or `K11` (`"Afte|`) catches broken mid-word fragments, and P0 lines at the top of `K03–K12` are vertically half-sliced with ugly mid-word ellipses (`i...`, `go...`). |
| **Three-meter test (0.3 s)** | **FAIL (marginal)** | K01, K03, K07, K09, K12 read cleanly, but broken mid-word fragments (`"Afte|` in K11, `"Afterligh|` in K05/K10, `"into gold toni|` in K06) force cognitive autocompletion past 0.3 s, and verse text (`K02, K04, K08`) is noticeably smaller than K05/K09. |

---

## 2. Harsh, Specific Criticisms (Frame-Cited + Measurable Fixes)

1. **K05 (Drop 1) Misses the Compile Sweep That K10 (Drop 2) Nailed (`K05, K10, K04, K11`)**
   - **Defect:** In `K10` (101.2 s), a bright cyan-teal compile sweep illuminates the top specular rim, washes across the frosted glass behind `"Afterligh`, and lights the right divider. Yet in full-res `K05` (45.2 s — the song's **primary drop**), there is **no visible compile beam**, no top-edge specular flash, and no camera punch-zoom; only a dim mauve haze sits behind line 56, making Drop 1 look flatter than Drop 2. `K04` (Build) also shows zero visual tightening, and `K11` (Final chorus) looks flat and dim.
   - **Measurable Fix:** Fix the compile-sweep phase/timing alignment so `K05` (45.2 s) hits right in the peak of its sweeping luminous beam (warm rose-gold/violet beam 20–26% card width crossing behind `"Afterlight"`, top specular rim flaring to α 0.85, active-line aura boosting 2×, and camera punch-zoom 1.05×), while keeping `K10`'s distinct cyan-teal compile sweep for section variety. Add subtle aurora/vignette tightening on `K04` and elevated chorus energy on `K11`.

2. **Mid-Word Cutoffs Without Ghost Autocomplete Break Freeze-Frame & 3-Meter Legibility (`K05, K06, K10, K11`)**
   - **Defect:** Character-by-character typing with zero preview of the active word leaves half-spelled fragments right on hero key frames: `K05` (`"Afterligh|`), `K06` (`"into gold toni|`), `K10` (`"Afterligh|`), and most glaringly `K11` (`Rise => "Afte|`, only 4 letters—unreadable as a word!).
   - **Measurable Fix:** Render the untyped remainder of the active word (plus closing quote `"` and punctuation) immediately ahead of the `#FF3B4E` red block caret as authentic **IDE ghost-autocomplete text** (α 0.34–0.40, subtle cool slate tint), OR front-load word typing so the full word finishes by 45% of its sung duration. Every single freeze-frame (`K05, K06, K10, K11`) will then read as a complete, intentional word in < 0.3 s.

3. **S6 Reactive Aurora Backdrop Is Still Nearly Invisible Outside the Card (`K01–K12`)**
   - **Defect:** Outside the frosted code card (between card border and perimeter rim), the canvas remains essentially dead `#000000` across all 12 frames (`K01–K12`). Only `K10` shows a noticeable teal tint inside the card. Without two visible slow-drifting radial aurora blobs (`accent1/accent2`) glowing *behind and past* the card edges, the card reads more as a dark modal window than *"a floating frosted code frame with a 1 px specular edge, and a reactive aurora backdrop"* (Bible S6).
   - **Measurable Fix:** Render two large, soft radial aurora blobs (radius 42–58% of display height, `accent1` and `accent2`, peak α 0.14–0.20 in verses, surging to 0.28 on drops/chorus) positioned so their soft color halos visibly spill 60–140 px beyond the card's outer edges and subtly brighten the frosted glass interior. Add a persistent directional **1 px top-left specular edge gradient** (α 0.40 top-left tapering to α 0.10 bottom-right) on all frames `K01–K12`.

4. **P0 Distant Ghost Lines Vertically Sliced at Top Titlebar & Ugly Mid-Word Ellipses (`K02–K06, K08, K10, K12`)**
   - **Defect:** In full-res `K05` (and `K03, K04, K06, K08, K10, K12`), the topmost P0 blurred line (`Phase::Echo => "Hold the breath before t...`) is **hard-sliced horizontally in half** by the titlebar divider clip edge. Worse, P0 preview strings truncate right in the middle of words (`walls i...`, `us cl...`, `into go...`, `before t...`, `until d...`), looking sloppy at 100% zoom.
   - **Measurable Fix:** Apply a smooth 48–64 px vertical alpha-fade mask at the top and bottom inside the code body so P0 distant lines dissolve cleanly into depth instead of slicing abruptly against the titlebar/bottom border. Snap all P0 preview truncations to whole word boundaries (never leaving single-letter stubs like `i...` or `t...`).

5. **Left-Shifted Card Offset & Monotonous Fixed Window Dimensions Across K02–K12 (`K02–K12`)**
   - **Defect:** In full-res `K05` (and visibly across `K02–K12`), the frosted card is noticeably off-center to the left (~7.2% left margin vs ~10.8% right margin). Furthermore, while `K01` uses a tasteful compact intro card, all 11 subsequent frames (`K02–K12`) lock to the **exact same ~82%×78% giant window rectangle**—so even 1-word quiet breakdown `K09` (`emit("Silence");`) floats inside a cavernous mostly-empty frame.
   - **Measurable Fix:** Horizontally center the frosted card precisely (equal ~8.5% left/right margins, with only subtle seeded camera sway ±12 px). Vary card height/scale musically by section: compact Zen frame (~64%×46%) for `K09` breakdown, gentle scale push (+4%) on `K04` build and drops (`K05, K10`), and a calm receding compact frame on `K12` outro with a clearly emphasized closing `}` and dimmed fading caret (α ~0.35).

6. **Duplicate Identical Emoji in Gutter + Inline Hint Chip & Slight Active-Glyph Over-Bloom (`K02, K05, K06, K08, K09`)**
   - **Defect:** On `K05` (Rocket in gutter + exact same Rocket in pill chip), `K02` (Wave+Wave, City+City), `K06` (Sun+Sun, Sparkles+Sparkles), `K08` (Heart+Heart, Wave+Wave, Sun+Sun), and `K09` (Moon+Moon), duplicating the identical icon verbatim on both ends of the same line feels redundant instead of purposeful. Additionally, in full-res `K05`, the inner white bloom on `"Afterligh` softens the stems of `f/r/l/i`, verse lyric sizes (`K02, K04, K06, K08, K11`) sit slightly small (~4.4%) for thumbnails, and the right minimap only spans ~6 tiny lines in a tall empty column.
   - **Measurable Fix:** Differentiate gutter vs. inline hint chip: keep the vibrant Fluent 3D word icon in the gutter and either pair the inline pill chip with a distinct secondary/context icon + micro semantic tag (e.g., `🚀 drop` / `🌙 silence` / `✨ neon`) or reserve the inline chip for distinct secondary noun tokens so no line blindly clones one emoji twice. Raise verse/chorus active lyric size consistently to **5.6–6.6% height**, tighten inner white bloom radius by 25% (preserving colored rose/violet halation), and populate faint P0 minimap strokes vertically across 55–70% of the right minimap rail.

---

## 3. 10-Point Rubric Scores

| # | Dimension | Score | Frame-Cited Rationale |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | **7.8** | Bold glowing active lyrics separate well from dimmed boilerplate and T0 line numbers (`K01–K12`), but mid-word cutoffs (`K05, K06, K10, K11`), smaller ~4.4% verse text (`K02, K04, K08`), and slight inner bloom softness (`K05`) hold it below 9. |
| 2 | Color harmony & palette | **8.0** | Smooth coral-rose rim light now harmonizes well with obsidian-indigo glass and restrained syntax (`K10` teal wash is lovely), but S6's dual-blob aurora backdrop is nearly invisible outside the card on `K01–K09, K11–K12`. |
| 3 | Depth & layering | **7.5** | Clear 3-plane P0/P1/P2 depth inside the editor (`K02–K12`), but P0 lines slice sharply at the titlebar edge (`K03–K12`), background outside the card stays flat `#000000` with no aurora parallax, and non-K10 borders lack specular glass sheen. |
| 4 | Motion quality | **7.6** | Crisp typing progression, glowing red caret, and orbiting rim lobes convey live flow (`K01–K12`), but `K05` lacks a compile-sweep motion streak/punch, card geometry stays static across `K02–K12`, and `K12` outro lacks caret fade. |
| 5 | Composition & negative space | **7.8** | Major fix—zero overflow, clipping, or label collisions, clean titlebar and interior minimap (`K01–K12`); docked for noticeable left-shifted card offset (`K05` ~7.2% vs ~10.8% margins), fixed giant box on `K09`, and clipped top P0 text. |
| 6 | Rendering polish | **8.0** | 45° perimeter miter seams completely fixed; crisp AA, Fluent 3D icons, and pill chips (`K01–K12`); docked for half-sliced top P0 text (`K05`), flat non-specular border outside `K10`, slight active-glyph bloom fuzz, and sparse minimap rail. |
| 7 | Variety over time | **7.8** | Strong rotation of 9+ templates (`K01–K12`) and rich diverse Fluent 3D icons (no yellow-star repetition); held back by identical giant card silhouette across `K02–K12`, uniform dark interior hue outside `K10`, and cloned gutter/chip emojis (`K02, K05, K06, K08, K09`). |
| 8 | Reference fidelity | **7.7** | Orbiting rim light now closely matches `references/image(20261127-033236).png`'s soft warm lobes; docked for invisible outer aurora blobs (Bible S6), missing `K05` compile sweep, uniform non-specular rim, and non-fading `K12` outro. |
| 9 | Beat/drop responsiveness | **7.0** | `K10` (Drop 2) hits nicely with a vivid teal compile sweep and rim flare, and `K05/K11` are no longer blank—but `K05` (primary Drop 1!) misses its compile sweep and punch-zoom, `K04` shows no build tightening, and `K11` feels flat. |
| 10 | Readability | **7.6** | High local contrast (>10:1) and zero edge clipping across `K01–K12`; docked for broken mid-word fragments (`"Afte|` in `K11`, `"Afterligh|` in `K05/K10`, `"into gold toni|` in `K06`), slightly small verse type for thumbnails, and tight inner bloom softening stems. |

- **Exact Average:** `(7.8 + 8.0 + 7.5 + 7.6 + 7.8 + 8.0 + 7.8 + 7.7 + 7.0 + 7.6) / 10` = **7.68 / 10.0**
- **Minimum:** **7.0 / 10.0** (Dimension 9: Beat/drop responsiveness)
- **Gate (avg ≥ 9.0, min ≥ 8.5):** **FAIL**

---

## 4. Art Director's Verdict

Iteration 2 is a night-and-day leap (+2.83 points average, +4.0 minimum): the broken overflows, label collisions, blank drop lines, repetitive fallback icons, and ugly 45°-mitered perimeter frame are all gone, and `K10` proves just how cinematic this style looks when the compile sweep and top specular rim actually fire. What keeps Iteration 2 at **7.68** instead of **9.2+** is a set of clear, surgical finish gaps: primary Drop 1 (`K05`) completely missed the compile sweep that `K10` nailed; freezing mid-word without IDE ghost-autocomplete leaves awkward `"Afte|` / `"Afterligh|` fragments; the S6 aurora backdrop still hides invisibly behind an off-center card whose P0 lines get sliced in half at the titlebar; and K02–K12 lock into one static giant box with cloned gutter/chip emojis. One focused Iteration 3 polish pass fixing those exact items will comfortably clear the 9.0/8.5 gate.

---

## 5. Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Add IDE Ghost-Autocomplete Remainder + Unify Larger, Crisper Active Type (`Criticism #2 + #6`)**
   - Render the untyped remainder of the active word + closing quote ahead of the red caret at α 0.36 (eliminating broken `"Afte|` / `"Afterligh|` / `"into gold toni|` freeze-frames), lift verse/chorus active lyric size to **5.6–6.6% height**, and tighten inner white bloom radius ~25% for razor-sharp stems.
2. **Fire Full Compile Sweep on K05 (Drop 1) + Activate Visible Outer Aurora & Specular Rim (`Criticism #1 + #3`)**
   - Synchronize `K05` (45.2 s) so a bold warm rose-gold/violet compile beam, bright top-edge specular flare, and 1.05× camera punch-zoom visibly fire (matching `K10`'s teal drop energy), raise the dual radial aurora blobs (`accent1/accent2`, α 0.14–0.28) so they visibly glow beyond the card edges on `K01–K12`, and apply a persistent 1 px directional top-left specular rim on every frame.
3. **Center Card, Soft-Fade P0 Borders, Vary Section Card Geometry & De-Duplicate Chips (`Criticism #4 + #5 + #6`)**
   - Center the card horizontally (equal ~8.5% margins), add a 56 px top/bottom vertical alpha-fade mask on P0 lines with word-boundary truncation, use a compact Zen frame for `K09` breakdown and a dimmed closing-`}` fade for `K12` outro, enrich the minimap column vertically, and pair inline hint chips with concise micro-labels or distinct secondary icons rather than cloning the gutter icon verbatim.
