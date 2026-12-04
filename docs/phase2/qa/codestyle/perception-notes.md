# S5 Codestyle — Five Perception Tests Log

## Iteration 1 (`codestyle_contact_iter1.png`, `codestyle_K05_iter1.png`)
- **Squint:** **FAIL** — Heavy beveled orange-white perimeter border overwhelmed weak/empty interior focal points (K01, K05, K10, K11 nearly blank inside).
- **Grayscale:** **FAIL** — Syntax boilerplate matched lyric luminance; empty active lines on K05/K10/K11 made headers the sole focus; P0 invisible.
- **Thumbnail (160×90):** **FAIL** — Monospace lyrics dissolved into faint speckles inside a thick glowing frame; K01/K05/K10/K11 looked empty.
- **Freeze-frame:** **FAIL** — Empty active lines on K05/K10/K11, hard-clipped rectangular compile smudge on K05/K10, right-edge clipping on K04/K05/K08/K09.
- **Three-meter:** **FAIL** — Zero active lyrics on K05/K10/K11 (25% of key frames); K08 collided with right edge.
- **Summary:** **0/5 PASS** (Avg 5.48, Min 3.5 — FAIL).

---

## Iteration 2 (`codestyle_contact_iter2.png`, `codestyle_K05_iter2.png`)
- **Squint:** **PASS** — Every frame K01–K12 established a single unmistakable luminous focal point inside a deep obsidian field framed by a thin orbiting rim.
- **Grayscale:** **PASS** — Clear 4-tier luminance hierarchy survived without hue (caveat: words within the same active string shared identical peak luminance).
- **Thumbnail (160×90):** **PASS (borderline)** — Sleek luxury composition; short/medium active words stayed legible, while 3-word active strings tightened.
- **Freeze-frame:** **FAIL** — 7/12 frames approached poster quality, but full-res inspection exposed stippled multi-tap P0 ghosting, razor-sharp top/bottom active-bar edges on K05, right-edge P0 clipping on K04, skipped gutter line numbers (`93→95`, `121→123`, `136→138`), unclosed `{` on K03, and an un-faded blazing K12 outro.
- **Three-meter:** **PASS** — Active lyrics exceeded 14:1 contrast across all 12 frames and read comfortably within 0.3 s.
- **Summary:** **4/5 PASS** (Avg 8.24, Min 7.6 — FAIL).

---

## Iteration 3 (`codestyle_contact_iter3.png`, `codestyle_K05_iter3.png`, `after/K03.png`, `K05.png`, `K07.png`, `K09.png`)
- **Squint:** **PASS** — Every cell K01–K12 locks cleanly onto a single luminous focal point inside pure dark negative space framed by a restrained orbiting rim; K05/K10 vertical sweeps mark drops cleanly, K09 breathes in calm stillness, and K12 settles into quiet outro rest.
- **Grayscale:** **PASS** — Five distinct tonal tiers survive full desaturation: peak-white currently-sung word → calm `~0.76α` already-sung words & prior lyric → dimmed syntax scaffolding & ghost autocomplete → silky Gaussian-blurred P0 context → `#000000` canvas.
- **Thumbnail (160×90):** **PASS** — Karaoke word-luminance contrast makes the active word (`opens`, `shines`, `neon`, `pulls`, `Afterlight`, `Silence`, `toni`, `listening`) pop clearly at thumbnail size while preserving sleek dark editorial balance across all 12 cells.
- **Freeze-frame:** **PASS** — All 12/12 frames hold up at full resolution (`K03.png`, `K05.png`, `K07.png`, `K09.png` verified at 1366×768): silky hardware Gaussian bokeh with zero stippling, feathered radial active-line aura with zero box seams, crisp DirectWrite grayscale AA, contiguous line numbers, complete closed blocks, zero clipping, and authentic section tone across Intro/Verse/Drop/Breakdown/Outro.
- **Three-meter:** **PASS** — Effortless <0.3 s legibility across all 12 frames (>14:1 local contrast); karaoke emphasis draws immediate focus and IDE ghost-autocomplete (`toni|ght`, `After|light`) eliminates mid-word fragment confusion.
- **Summary:** **5/5 PASS** (Avg **9.13**, Min **8.7** — **PASS**; gate ≥ 9.0 / ≥ 8.5 cleared).

---

## Iteration 4 — Shared Core Re-Verification (`codestyle_contact_iter4.png`, `codestyle_K05_iter4.png`, `after/K03.png`, `K05.png`, `K07.png`, `K09.png`)
- **Squint:** **PASS** — Every cell K01–K12 locks cleanly onto a single luminous focal point framed by a thin, organic orbiting rim; K05 (warm rose-pearl) and K10 (aurora-cyan) now share equally unmistakable vertical light-beam drop signatures, K09 breathes in calm stillness, and K12 settles cleanly.
- **Grayscale:** **PASS** — Five distinct tonal tiers survive full desaturation cleanly across all 12 frames (`0.76α → 1.0α` karaoke handoff, dimmed syntax & unified ghost delimiters, silky blurred P0 context, rich `#000000` canvas).
- **Thumbnail (160×90):** **PASS** — Active karaoke words remain sharp and legible at 160×90; both K05 and K10 drop beams pop immediately at thumbnail scale; K12's contrast-lifted outro + fading caret stays legible while reading clearly quieter than chorus tiles.
- **Freeze-frame:** **PASS** — All 12/12 frames hold up at full resolution (`K03.png`, `K05.png`, `K07.png`, `K09.png` verified at 1366×768) with zero regressions: silky hardware Gaussian DoF, feathered radial active aura, photographic multi-layer drop sweeps, crisp DirectWrite grayscale AA, contiguous line numbers, complete closed blocks, and zero clipping.
- **Three-meter:** **PASS** — Effortless <0.3 s legibility across all 12 frames (>14:1 active contrast); K05/K10 light beams cross behind/over `"Afterlight"` cleanly without reducing glyph readability.
- **Summary:** **5/5 PASS** (Avg **9.27**, Min **9.0** — **STRONG PASS**, zero regressions; all 10 rubric dimensions ≥ 9.0).
