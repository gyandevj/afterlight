# S5 Codestyle — Visual QA Critique (Iteration 1)

- **Style:** `Codestyle` (S5)
- **Reviewed assets:**
  - Contact sheet (Iter 1, K1–K12): `codestyle_contact_iter1.png`
  - Full key frame K05 (Drop 1, 45.2 s): `codestyle_K05_iter1.png`
  - Phase 1 baseline: `docs/phase2/qa/codestyle/contact-before.png`
  - Reference mood: `references/image(20261127-033236).png`
- **Rubric Gate:** Average ≥ 9.0 AND Minimum ≥ 8.5
- **Result:** **FAIL** — **Average: 5.48 / 10.0** · **Minimum: 3.5 / 10.0**

---

## Progress vs. Before Baseline
Compared to `contact-before.png` (microscopic ~1.5% height `We.fold(...)` text repeating identically with no gutter or hierarchy), Iteration 1 establishes a real foundation: JetBrains Mono is scaled to a readable ~4.5–5.5% height, 8+ distinct code templates rotate without back-to-back repeats (Lisp K2, C# async K3, Python K4, LINQ K5, C# struct K6, SQL K7/K12, HLSL K8/K10, Rust match K11), the gutter/caret/active-word glow exist, and non-Latin text (K9) and Unicode emoji (K8) pass through. However, critical visual and timing defects prevent this from reading as a cinematic product.

---

## Five Perception Tests (Contact Sheet K1–K12)

| Test | Verdict | Concrete Observation |
|---|---|---|
| **Squint** | **FAIL** | Heavy, bright, beveled orange-white perimeter bands dominate ~25% of every cell and pull focus away from the code. Inside the void, K1/K5/K10/K11 have almost no focal luminance at all; K2–K4/K6–K8 smear into a low-contrast horizontal strip where boilerplate competes with the lyric. |
| **Grayscale** | **FAIL** | Without syntax hue, boilerplate keywords (`SELECT`, `float4 MainPS`, `async Task`, `from cue in afterlight`) collapse to nearly the same brightness as lyric strings. On K5/K10/K11, the active line is empty, so boilerplate headers become the sole focal point. P0 context lines disappear into black. |
| **Thumbnail (160×90)** | **FAIL** | Even at ~320×180 per cell, K3/K4/K8/K12 strain legibility and K1/K5/K10/K11 look empty. At 160×90, the ~4.5% monospace words dissolve into unreadable speckles inside a thick glowing picture frame; only `Silence` (K9) and `cue` (K5) survive weakly. |
| **Freeze-frame** | **FAIL** | Random freeze hits broken frames too often: K5/K10/K11 show empty active lines, K5/K10 display a hard-cropped dark rectangle artifact, and K4/K5/K8/K9 clip text off the right edge. Even clean frames (K2, K6, K7) look like bare 2–3 line snippets floating in dead `#000000` rather than a grand projected editor. |
| **Three-meter** | **FAIL** | On K5, K10, and K11 (25% of key frames, including both drops), there is **zero lyric text** on the active line to read. On K8, the active lyric collides with the right perimeter glow. Elsewhere, dimmer unsung/sung string words sit visually tangled inside equally sized syntax boilerplate, slowing 0.3 s reading. |

---

## Harsh, Specific Criticisms (Frame-Cited)

1. **Blank active lines and missing caret on BOTH drops and final chorus (K5, K10, K11) — CRITICAL.**
   - In `codestyle_K05_iter1.png` (K5, 45.2 s Drop 1), active line `65` is completely blank with no lyric text and no caret; only boilerplate header `64 from cue in afterlight` is lit, while the actual lyric is buried in an unreadable dark ghost line. The exact same failure repeats on **K10 (101.2 s Drop 2, line 131)** and **K11 (110 s Final Chorus, line 143)**.
   - **Measurable fix:** Ensure active lyric typing begins immediately at phrase/drop onset (`t >= phrase.StartMs`, with ≥ 1–3 leading words or the full opening token already visible by +200 ms on drop frames) and never leaves the active highlighted line empty; keep the `#FF3B4E` caret visible and flashing at 100% brightness throughout drop impact windows (`DropIntensity > 0.15`).

2. **Compile sweep on K5 and K10 is a hard-clipped, muddy rectangle artifact.**
   - In `codestyle_K05_iter1.png` (`x ≈ 68%–91%, y ≈ 30%–68%`) and K10, the drop "compile sweep" is cropped cleanly to the bounding box of the 4-line code block, creating razor-sharp horizontal cutoffs and a dim muddy plum smear instead of a luminous sweep. Both drops look *dimmer and emptier* than verse frames K2–K4.
   - **Measurable fix:** Render the compile sweep across the **full editor/viewport height** (soft vertical feathering or full-height vertical light beam, never a hard-edged rect), tinted in bright Obsidian Aurora cyan/violet (`accent1`/`glow1`, additive + tone-mapped) with a bright leading hairline (2–3 px) + 120–200 px trailing aurora falloff, paired with active-line pulse (+40% aura intensity), brief caret white-hot flash, and camera punch-zoom (`1.0 → 1.06`).

3. **Right-edge text clipping and minimap/perimeter collision (K4, K5, K8, K9) — Bible B2 instant fail.**
   - In `codestyle_K05_iter1.png`, the upper P0 ghost line `float3 prev = sample("Higher until the walls ign` is literally truncated mid-word at the right edge of the frame. The same right-edge clipping appears on **K4** (bottom ghost line), **K9** (bottom ghost line), and **K8** (active line 108 `float3 bloom = sample("road through Times|` collides directly with the minimap and the right perimeter border).
   - **Measurable fix:** Enforce Bible B4's safe-width clamp (`maxContentRight <= 82%` of viewport width, leaving a clean safe zone before the minimap at `85%–89%` and perimeter glow at `90%–100%`). Auto-wrap long code strings onto an indented continuation line or dynamically step font size down (within 4.5–6.5% height) before text can ever exceed `x = 82%`. Apply identical wrapping/truncation with ellipsis to P0 ghost lines.

4. **Zero depth-of-field blur and dead `#000000` background lacking P0 depth plane (K1–K12).**
   - Bible S5 mandates *"P0 faint distant lines (blurred, α .12) · P1 lines near the cursor · P2 active line"* and *"depth-of-field blur on distant lines"*. Inspecting `codestyle_K05_iter1.png` at 100% zoom proves P0 lines (`float3 prev...`, `// Spin the horizon...`) are **razor-sharp with 0 px blur** and rendered at ~4–5% opacity (virtually invisible), while the upper 30% and lower 32% of the canvas are completely empty black void.
   - **Measurable fix:** Populate P0 with 4–6 receding ancestor/upcoming code lines above and below the active block at `α = 0.12–0.18` with true Gaussian DoF blur (`6–12 px` scaling with `|lineDelta|`) and `0.25×` vertical scroll parallax; add a subtle Obsidian Aurora radial depth tint (`#05060C → #0A0D1A`, ≤ 6% luminance) behind the active code plane plus faint `#7A6BFF` halation per B3.

5. **Boilerplate code overwhelms lyric strings and fails typographic hierarchy (K2–K8, K10–K12).**
   - Syntax scaffolding (`async Task EmitAsync(Signal cue)`, `float4 MainPS(VSOut uv) : SV_Target`, `SELECT lyric, aura FROM stage`) is rendered at identical font size (~5%) and high saturation, competing head-to-head with the lyric string. Only the single active word glows white, while already-sung lyric words drop back to dim off-white.
   - **Measurable fix:** Create unmistakable lyric-over-code hierarchy: dim non-lyric boilerplate lines (P1) to `α = 0.45–0.58` with lower chroma, bump the active lyric line (P2) by `+15–22%` scale (up to `6.5–7.0%` height) and heavier weight (`JetBrains Mono 600` vs `400` for scaffolding), keep sung words in the active phrase luminous (`α = 0.90`), and give the active word a soft additive aurora bloom + subtle weight/scale pop (`1.0 → 1.05`).

6. **K12 outro and K9 breakdown violate S5 key-frame contracts.**
   - Bible S5 requires **K9** to show a *"near-empty editor with a blinking caret"* and **K12** to show *"a closing `}` and caret fade"*. Instead, **K9** has no visible caret and a clipped `float3 prev` ghost line beneath `emit("Silence");`, while **K12** renders a full, bright, mid-typing SQL query (`SELECT ... WHERE cue = "Fade slowly into|`) with zero closing `}` and zero outro fade.
   - **Measurable fix:** Wire section-aware templates for `Bridge/Breakdown` (K9: single minimal line, no noisy P0 ghost clutter, prominent breathing red block caret) and `Outro` (K12: render a receding closing `}` line with gentle dim-out and fading caret opacity tied to `SectionProgress`).

7. **Broken/unfinished snippets with empty trailing gutter lines and monotonous static framing (K2–K12).**
   - Unclosed opening braces `{` appear in K3, K8, K10, and K11 followed by 1–4 completely empty numbered lines (e.g., K3 lines `43–46`, K8 `109–110`), making the code look truncated. Furthermore, K2–K12 lock the gutter to the exact same `x ≈ 22%` and vertical middle strip (`y ≈ 38%–56%`), creating visual monotony across the contact sheet despite good template variety.
   - **Measurable fix:** Always render matching closing syntax (`}`, `);`, `end`) on P1 below the active line so blocks read as complete, authentic code; eliminate blank numbered padding lines; introduce subtle seeded camera/composition shifts (`±4%` horizontal anchor, gentle camera dolly/tilt per section, and varied vertical focus offsets).

8. **Perimeter light visually overpowers the scene and collides with the right-side minimap (K1–K12).**
   - Compared to `references/image(20261127-033236).png` (thin, organic luminous rim leaving >90% pure dark stage), the rendered perimeter light forms a thick, muddy, beveled rectangular corridor with visible 45° miter creases at all four corners. Its bright inner falloff overlaps the right-side minimap in every frame K2–K12, reducing the minimap to an illegible pink smudge.
   - **Measurable fix:** Pull the minimap inward to `x = 85%–88%` (inside the dark safe zone) with crisp `2 px` micro-bars at `α = 0.18–0.28` and a bright active viewport indicator; coordinate with the shared perimeter light pass / LookProfile so Codestyle's cool obsidian-indigo atmosphere isn't drowned out by a thick warm frame.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Frame-Cited Justification |
|---|---|---|---|
| 1 | Typographic hierarchy & size variation | **6.5** | Font size (~5%) fixes Phase 1's tiny text, but syntax boilerplate equals lyric size/weight (K2–K8), line numbers are barely legible, and K5/K10/K11 lack active lyric type entirely. |
| 2 | Color harmony & palette | **6.8** | Obsidian Aurora syntax hues (K2–K8) are tasteful, but dead `#000000` lacks `#05060C` shadow tint and `#7A6BFF` halation (B3), and the muddy plum active bar/sweep clashes with the heavy orange perimeter. |
| 3 | Depth & layering | **4.5** | K5 full-res proves P0 distant lines have 0 px DoF blur and ~5% visibility; >60% of the canvas is empty void with no blurred P0 code depth or multi-plane parallax (K1–K12). |
| 4 | Motion quality | **5.5** | Mid-word character sync reads nicely on K2/K3/K6/K8, but phrase-onset timing stalls on blank lines at K5/K10/K11 and the compile sweep clips abruptly at the code-block box. |
| 5 | Composition & negative space | **4.5** | Instant-fail right-edge text clipping on K4, K5 (`walls ign`), K8 (`Times|`), K9 (`Afterlight`); minimap collides with perimeter light (K2–K12); unclosed `{` + empty numbered lines (K3, K8, K10, K11). |
| 6 | Rendering polish | **5.5** | DirectWrite JetBrains Mono AA is crisp (K5), but the hard-cropped rectangular compile sweep (K5/K10), missing grain/halation, and 45° beveled perimeter creases break cinematic polish. |
| 7 | Variety over time | **7.8** | Strongest area: 8+ distinct code templates across K2–K11 with no consecutive repeats; docked for identical static framing, missing K12 outro `}`, and repeated empty-line breaks. |
| 8 | Reference fidelity | **5.0** | Misses S5 key-frame specs on K5 (broken sweep), K9 (no caret), and K12 (no closing `}` fade), and falls far short of `references/image(20261127-033236).png`'s clean, luminous midnight minimalism. |
| 9 | Beat/drop responsiveness | **3.5** | Severe failure: K5 (Drop 1) and K10 (Drop 2) are dimmer, emptier, and less energetic than verse frames, with blank active lines, no caret flash, and a muddy clipped box sweep. |
| 10 | Readability | **5.2** | Active words have good contrast when present (K2, K6, K7), but 3 of 12 key frames (K5, K10, K11) show zero active lyrics, K4/K5/K8/K9 clip at edges, and P0 lines are near-invisible. |

- **Exact Average:** `(6.5 + 6.8 + 4.5 + 5.5 + 4.5 + 5.5 + 7.8 + 5.0 + 3.5 + 5.2) / 10` = **5.48 / 10.0**
- **Minimum:** **3.5 / 10.0** (Beat/drop responsiveness)
- **Gate Status:** **FAIL** (needs Avg ≥ 9.0 and Min ≥ 8.5)

---

## Art Director's Verdict
Iteration 1 proves the template engine works — moving from Phase 1's microscopic single-snippet text to readable JetBrains Mono across eight genuinely distinct programming languages is a real architectural step forward — yet visually this still reads as a buggy prototype rather than a flagship cinematic visualizer. The dealbreaker is that your biggest musical moments collapse on screen: both Drop 1 (K5) and Drop 2 (K10), plus the final chorus (K11), land on completely empty active lines with no lyrics, no caret, and a hard-cropped muddy rectangle masquerading as a compile sweep. Layered on top of right-edge text clipping (K4, K5, K8, K9), zero depth-of-field blur on P0 lines, unclosed code blocks with blank gutter padding, and an un-faded SQL query on the K12 outro, the style fails every single perception test. Fix the drop/onset timing and full-canvas compile sweep first, enforce strict safe-width wrapping, add genuine blurred multi-plane P0 depth with clear lyric-over-boilerplate contrast, and this foundation can climb into the 9s quickly.

---

## Top 3 Fixes (Ranked by Visual Impact per Effort)

1. **Fix blank active lines at phrase/drop onset + rebuild the full-canvas Compile Sweep (fixes K5, K10, K11 — lifts Beat/Drop, Readability, Motion, Polish).**
   - Start typing active lyric characters immediately on phrase entry (never stall on an empty body line at +200 ms on drops), keep the `#FF3B4E` caret flashing brightly on drops, and replace the cropped code-box rectangle with a full-height additive Obsidian Aurora cyan/violet light sweep + active-line glow pulse + punch-zoom.
2. **Enforce safe-width wrapping (`≤ 82%` width), complete code blocks, and move minimap inside the dark safe zone (fixes K3, K4, K5, K8, K9, K12 — lifts Composition, Readability, Reference Fidelity).**
   - Wrap/clamp both active and P0 ghost lines so zero glyphs ever clip at the right edge or touch the minimap; close open `{` blocks cleanly instead of printing empty numbered padding lines; wire K9's minimal blinking-caret breakdown and K12's closing `}` outro fade.
3. **Add real blurred P0 depth planes + stronger lyric-over-boilerplate typographic hierarchy (fixes K1–K12 — lifts Depth, Hierarchy, Color, Squint/Grayscale tests).**
   - Render 4–6 receding upper/lower P0 code lines at `α = 0.12–0.18` with true Gaussian DoF blur (`6–12 px`), dim P1 boilerplate to `α ≈ 0.50`, elevate the active P2 lyric line (`JetBrains Mono 600`, `+18%` scale, soft additive aurora glow + `#7A6BFF` halation), and add a subtle `#05060C` radial backdrop lift so the canvas feels deep rather than flat black.
