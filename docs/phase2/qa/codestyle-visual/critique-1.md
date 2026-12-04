# Visual QA Critique — S6 Codestyle Visual (Iteration 1)

- **Style:** `codestyle-visual` (S6 — Codestyle Visual)
- **Iteration:** 1
- **Reviewed Assets:**
  - Contact sheet (K1–K12): `C:\Users\gyand\.gemini\antigravity\brain\c169819f-2c2d-411d-bdbf-135a6b0bdf27\scratch\codestyle-visual_contact_iter1.png`
  - Full key frame K05 (Drop 1, 45.2 s): `C:\Users\gyand\.gemini\antigravity\brain\c169819f-2c2d-411d-bdbf-135a6b0bdf27\scratch\codestyle-visual_K05_iter1.png`
  - Phase 1 baseline: `docs/phase2/qa/codestyle-visual/contact-before.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Rubric Result:** **Average = 4.85 / 10.0 · Minimum = 3.0 / 10.0 · GATE: FAIL** (requires avg ≥ 9.0, min ≥ 8.5)

---

## 1. Five Perception Tests (Contact Sheet K1–K12)

| Test | Verdict | Concrete Observation |
|---|---|---|
| **Squint test** | **FAIL** | Heavy coral-brown miter-seamed border dominates every tile far more than the dark code card inside. K1, K5, K10, and K11 have no bright focal point inside the frame at all; K6 and K8 have broken silhouettes from overflowing text. |
| **Grayscale test** | **FAIL** | Without color, the thick outer perimeter border is the brightest mass on screen. Inside the card, syntax boilerplate (`from cue in afterlight`, `float4 MainPS`, `SELECT`) shares identical size and nearly equal luminance with lyrics, while the missing aurora leaves zero tonal separation between card and `#000000` background. |
| **Thumbnail test (160×90)** | **FAIL** | Code text (~3.5% display height) collapses into unreadable 2–3 px streaks across all 12 frames—not even K9 (`"Silence"`) is legible. Every tile reads identically as a thick brownish picture frame around a dark rectangle with a tiny yellow dot. |
| **Freeze-frame test** | **FAIL** | K5, K10, and K11 pause on a blank active line with colliding metadata (`query.linq` overlapping `until the` in K5). K3, K4, K5, K6, K8, K9, K10, and K12 all exhibit visible text/glow overflow punching straight outside the rounded code card or slicing off the right viewport edge. Not one frame is poster-worthy. |
| **Three-meter test (0.3 s)** | **FAIL** | K5, K10, and K11 display **zero** active lyric text on the highlighted line. K8 clips `"road through Times` at the right edge; K1 (`// Afterlight (Showcase)`) is too dim; undersized monospace lyrics buried inside equal-sized colorful boilerplate cannot be read in 0.3 s from three meters. |

---

## 2. Harsh, Specific Criticisms (Frame-Cited + Measurable Fixes)

1. **Unclipped Text Overflow, Edge Clipping, and Metadata Collisions (`K3, K4, K5, K6, K8, K9, K10, K12`)**
   - **Defect:** Code lines punch straight through the right border of the frosted card in `K3` (`t");`), `K5` (`walls ignit`), `K6` (`into";`), `K8` (`ocean");` and `"road through Times` hard-clipped at the right screen edge), `K9` (`Afterlight`), and `K10` (`_Target {`). P0 distant lines spill above/below the card borders in `K3, K4, K8, K12` and collide directly with the top-right filename label (`query.linq` sits directly on top of `the` in `K5`; `aura.hlsl` collides in `K8`). The active-line highlight aura bleeds ~120 px outside the card's right edge in `K5`, and the minimap floats detached ~8% outside the frame in the black void (`K2–K12`).
   - **Measurable Fix:** Widen and center the frosted card to 78–86% of canvas width with a dedicated 36 px top titlebar zone for the filename. Enforce a strict rounded-rect clip on all code lines, P0 distant lines, and active-line glow bars inside the code body below the titlebar. Move the minimap *inside* the right inner margin (24 px inset, α 0.15) and dynamically wrap or clamp line widths so no character comes within 24 px of the minimap or card edge.

2. **Blank Active Lyric Lines & Total Absence of Drop Choreography (`K5, K10, K11`)**
   - **Defect:** At both canonical drops (`K5` = 45.2 s, `K10` = 101.2 s) and at `K11` (110 s final chorus), the active highlighted line (lines 65, 131, 143) is **completely blank**—no lyric text, no `#FF3B4E` red block caret, no active-line luminance surge, and no "compile" accent sweep. `K5` is visually sparser and less energetic than Verse 1 (`K3`).
   - **Measurable Fix:** Ensure active-line word typing/display is immediately populated at drop onset (never leave the active line empty at `K5`, `K10`, or `K11`). When `DropIntensity > 0.15`, render a bold, unmistakable luminous **compile accent sweep** (18–25% canvas width gradient beam in `accent1`/`glow1` sweeping left→right across card and backdrop), flare the red block caret halo 2×, boost the active-line aura 2.5×, and add a brief camera punch-zoom (1.06×) with hit-stop settle.

3. **Invisible S6 Reactive Aurora Backdrop & Flat Un-Frosted Card (`K1–K12`)**
   - **Defect:** Bible S6 mandates *"a floating frosted code frame with a 1 px specular edge, and a reactive aurora backdrop (two slow-moving radial blobs in `accent1/accent2` at α .10)."* Across all 12 frames and full-res `K5`, the space behind the card is dead flat `#000000`. With no luminance behind it, the card reads as an opaque dark navy box (`#0B0D14`) with a flat dull gray 1 px stroke rather than frosted glass over an aurora.
   - **Measurable Fix:** Render two large, slow-drifting radial aurora blobs (radius 40–55% of display height, `accent1` and `accent2`, effective α 0.12–0.18 in verses, rising to 0.26–0.32 on drops/chorus) behind the card so the backdrop visibly breathes and diffuses through a translucent frosted card fill. Replace the flat gray stroke with a directional **1 px specular edge** (bright `#FFFFFF` α 0.40 along the top/top-left bevel tapering to α 0.08 along the bottom-right, plus a faint inner top sheen).

4. **Undersized Monospace Typography & Inverted Lyric-vs-Boilerplate Hierarchy (`K1–K12`)**
   - **Defect:** In full-res `K5`, code cap height is ~3.5% of display height—below Bible S5's required **4.5–7%** floor. Worse, code boilerplate (`float4 MainPS(VSOut uv) : SV_Target {`, `SELECT lyric, aura FROM stage`, `float3 bloom = sample(`) uses the exact same font size and stronger chromatic saturation than the sung lyric strings (`K3, K6, K7, K8, K10`). Meanwhile, active lyric words (`neon` `K2`, `opens` `K3`, `shines` `K7`, `into` `K12`) have a fuzzy, over-bloomed white smear that hurts glyph crispness, and `K1` (`// Afterlight (Showcase)`) is far too dim.
   - **Measurable Fix:** Increase active lyric monospace size to **5.5–6.8% of display height** (clamping cleanly to ≥ 4.5% only on ≥ 14-word lines with wrapping). Visually subordinate code syntax boilerplate (0.80–0.85× lyric size, 52–60% opacity, muted cool slate/lavender) so the bright sung lyric string (`ink`/`accent1`, local contrast ≥ 10:1) is the undisputed focal point. Tighten active-word bloom radius and tone-map it so characters stay razor-sharp; raise `K1` intro title contrast to ≥ 7:1.

5. **Missing Inline Hint Chips & Repetitive Yellow Star Gutter Fallback (`K1, K2, K3, K5–K8, K10–K12`)**
   - **Defect:** Bible S6 requires a vibrant emoji/glyph gutter and inline *"hint chips" at the end of tokens*. Inline chips are completely missing in 10 of 12 frames (appearing only in `K4`, where the red caret awkwardly wedges between `pulls` and the chip, and `K9`). Meanwhile, 6 of 12 frames (`K5, K6, K7, K10, K11, K12`) repeat the **exact same yellow 6-point star/sun fallback icon** in the gutter.
   - **Measurable Fix:** Wire `IconDictionary` with diverse deterministic semantic fallbacks (rotating across meaningful glyphs rather than defaulting 50% of frames to one yellow star), populate icons on all visible context/active gutter rows, and render crisp pill-styled inline **hint chips** (translucent rounded badge, 0.9× cap-height Fluent 3D icon, positioned cleanly *after* the closing quote/caret so it never collides with typing) across all icon-mapped phrases (`K2–K11`).

6. **Heavy 45°-Mitered Perimeter Border Overpowering the Frame (`K1–K12, K05`)**
   - **Defect:** Compared to `references/image(20261127-033236).png` (a sleek, organic glowing edge with localized lobes and dark breathing troughs), the rendered perimeter light is a heavy ~11%-thick terracotta-brown 3D picture-frame bevel with **sharp 45° diagonal miter creases at all four corners** (plainly visible in full-res `K5`). It shows zero distinct orbiting lobes and stays almost static across all 12 timestamps, clashing with S6's cool Obsidian Aurora syntax palette.
   - **Measurable Fix:** Replace box-edge distance math with true smooth `sdRoundBox` SDF falloff to eliminate the 45° corner miter seams, cut default inward wash depth roughly in half so it hugs the rim gracefully, restore 4 distinct orbiting lobes (σ = 8–12%) with real dark gaps between them, align the default palette with S6's cool indigo/cyan/rose aurora accents, and modulate intensity strongly by section (0.35× Intro/Breakdown → 1.6× Drop surge).

7. **Missing Canonical Section Milestones (`K4, K9, K12`)**
   - **Defect:** Bible S5/S6 specifies `K9` as *"near-empty editor with a blinking caret"* and `K12` as *"a closing `}` and caret fade."* Instead, `K9` shows two full lines plus overflowing P0 text with no visible caret, `K12` displays a mid-phrase SQL `SELECT / WHERE` query (`"Fade slowly into`) with no closing brace or outro fade, and `K4` (build) shows no tightening or rising tension vs `K2/K3`.
   - **Measurable Fix:** Implement explicit section choreography: `K4` build tightens vignette/aurora focus and subtly pushes camera in; `K9` breakdown clears surrounding noise to a single quiet line + calmly blinking `#FF3B4E` caret; `K12` outro renders a dedicated closing `}` / final comment block with fading caret and receding aurora.

---

## 3. 10-Point Rubric Scores

| # | Dimension | Score | Frame-Cited Rationale |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | **5.5** | JetBrains Mono + T0 line numbers work, but ~3.5% code height violates S5's 4.5–7% floor (`K5`), syntax boilerplate rivals lyric size/brightness (`K3, K6, K8`), active bloom smears glyphs (`K2, K7, K12`), and `K5/K10/K11` have no active lyrics. |
| 2 | Color harmony & palette | **6.5** | Syntax palette is restrained and avoids neon primaries, but S6's dual-blob aurora is completely absent (`K1–K12`) and the cool indigo code card clashes heavily with the muddy terracotta perimeter frame. |
| 3 | Depth & layering | **5.0** | P0 distant lines attempt depth (`K3, K4, K5, K8`), but they are unclipped and collide with filenames/card borders; flat `#000000` background has no aurora depth plane and the card lacks translucent glass frost. |
| 4 | Motion quality | **5.5** | Progressive typing and red block caret work on verse frames (`K2, K3, K4, K6, K7`), but `K5, K10, K11` freeze on blank active lines with zero caret or drop energy, and `K9/K12` miss blinking/fading caret cues. |
| 5 | Composition & negative space | **3.5** | Severe layout failures: text overflows the card right border in `K3, K5, K6, K8, K9, K10`, spills outside top/bottom in `K3, K4, K8, K12`, clips off-screen in `K4, K5, K8`, collides with filenames (`K5, K8`), and strands the minimap in empty space. |
| 6 | Rendering polish | **4.5** | Static text AA and Fluent 3D icons are crisp, but 45° diagonal miter seams scar all four corners of the perimeter light (`K5`), active-line aura bleeds 120 px past the card (`K5`), border lacks specular sheen, and active-word bloom smears letters. |
| 7 | Variety over time | **6.0** | Good progress rotating 8+ language templates (`K1–K12` vs flat Phase 1 baseline), but overall silhouette/lighting is monotonous across all 12 frames, the yellow star fallback repeats on 6/12 frames (`K5, K6, K7, K10, K11, K12`), and inline chips appear on only 2/12. |
| 8 | Reference fidelity | **4.5** | Far from `references/image(20261127-033236).png` and Bible S6: heavy mitered picture-frame border instead of delicate orbiting rim light, invisible aurora backdrop, non-frosted box, missing inline hint chips, and missing `K5/K12` milestones. |
| 9 | Beat/drop responsiveness | **3.0** | Complete failure on both canonical drops (`K5`, `K10`) and final chorus (`K11`): blank active lines, zero compile accent sweep, no caret flash, no active-line surge, and no visible build tightening on `K4`. |
| 10 | Readability | **4.5** | Total lyric loss on `K5, K10, K11`; edge-clipped lyric in `K8`; dim intro in `K1`; undersized ~3.5% monospace lyrics drowned out by equal-sized syntax boilerplate across `K2–K12`, failing 3-meter and thumbnail tests. |

- **Exact Average:** `(5.5 + 6.5 + 5.0 + 5.5 + 3.5 + 4.5 + 6.0 + 4.5 + 3.0 + 4.5) / 10` = **4.85 / 10.0**
- **Minimum:** **3.0 / 10.0** (Dimension 9: Beat/drop responsiveness)
- **Gate (avg ≥ 9.0, min ≥ 8.5):** **FAIL**

---

## 4. Art Director's Verdict

Iteration 1 breaks out of Phase 1's single-template monotony by introducing genuine multi-language code templates and crisp Fluent 3D gutter icons, but right now it reads like a broken UI prototype trapped inside a heavy, miter-seamed picture frame rather than a cinematic dark-studio projection. Nothing ruins perceived craft faster than text punching straight through rounded card borders, colliding with filename labels, and getting sliced off the edge of the viewport—and pausing on both musical drops (`K5`, `K10`) to find a completely blank active line with zero compile sweep is a showstopper. Combine that with an invisible aurora backdrop, undersized lyrics fighting equal-sized syntax chrome, and a repetitive yellow star icon on half the contact sheet, and every perception test fails decisively. Fix the card geometry/clipping and lyric scale first, bring the drops and aurora genuinely alive, and S6 has all the right ingredients to jump into the 9+ tier.

---

## 5. Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Fix Frosted Card Layout, Strict Clipping, & Lyric-First Typography (`Criticism #1 + #4`)**
   - Expand and center the frosted card (78–86% width) with a dedicated 36 px filename titlebar, clip all code/P0/aura layers strictly inside the code body, move the minimap inside the right margin, enlarge lyric monospace to **5.5–6.8% height**, and visually subordinate code syntax boilerplate (0.82× size, 55% opacity) with tighter, non-smearing active bloom.
2. **Eliminate Blank Drop Lines (`K5/K10/K11`) & Build Real Compile-Sweep + Section Choreography (`Criticism #2 + #7`)**
   - Guarantee immediate active lyric visibility and blinking `#FF3B4E` caret at drop timestamps (`K5, K10, K11`), add a bold luminous compile accent sweep + caret flash + camera punch on drops, and author distinct `K4` build tightening, `K9` sparse breakdown, and `K12` closing-`}` outro states.
3. **Activate S6 Aurora Backdrop, Specular Frosted Rim, Inline Hint Chips & Smooth Perimeter Light (`Criticism #3 + #5 + #6`)**
   - Bring the dual-blob radial aurora up to α 0.14–0.28 behind a genuine translucent card with a directional 1 px specular edge, diversify gutter icons and render pill-styled inline hint chips cleanly after closing quotes on `K2–K11`, and fix the 45°-mitered perimeter frame into a sleek, smooth `sdRoundBox` orbiting rim aligned with `references/image(20261127-033236).png`.
