# S2 Fisheye — Perception Test Notes

Tracks the five mandatory perception tests (`PHASE2_PROMPT.md` §3.3) across QA iterations.

---

## Iteration 1 (Average 4.90, Min 3.5 — FAIL)
- **Squint:** FAIL — Thick terracotta beveled border (~10–12% edge width) competes with and overpowers the hero word (especially K01, K08); P1 neighbors blur into hero on K03/K04/K06/K08.
- **Grayscale:** FAIL — Perimeter frame matches hero peak luminance; K01 vanishes into dark gray; K08 (`Times` vs `through`) collapses in hierarchy.
- **Thumbnail (160×90):** FAIL — Heavy bezel dominates ~30% of frame area; 12 near-identical brown-framed tiles with zero fisheye distinctiveness.
- **Freeze-frame:** FAIL — Full-res K05 shows blatant 45° diagonal miter seams at all four corners, muddy brown oval smudge, straight un-warped text protruding outside the circle, and sharp murky-brown P0 strings.
- **Three-meter:** FAIL (10/12 pass) — K01 (`Afterlight (Showcase)`) contrast < 3:1; K08 (`Times`) renders as unlit flat gray.

---

## Iteration 2 (Average 7.00, Min 5.5 — FAIL)
- **Squint:** FAIL (10/12 pass; K04 & K06 fail) — Fixing the perimeter light restored singular focal clarity on 10 frames, but **K04** (`shadow` colliding with `pulls`) and **K06** (`gold` colliding directly behind `tonight`) fuse into ambiguous overlapping focal blobs.
- **Grayscale:** PASS (caveat: K04/K06 overlaps) — Full luminance stepping now survives desaturation across all 12 frames (including fixed K01 and K08): hero white → P1 mid-gray → blurred P0 → subtle Fresnel rim → restrained edge light.
- **Thumbnail (160×90):** PASS (caveat: K06 overlap & K05 `ht` jam) — All 12 hero words read clearly at 160×90, the smooth orbiting perimeter glow frames each thumbnail attractively, and the section-by-section OKLCH palette journey reads immediately.
- **Freeze-frame:** FAIL — Full-res K05 (`fisheye_K05_iter2.png`) is marred by per-glyph barrel-warp collisions (`A` cutting into `f`, `h` fused into `t`), ragged baseline hops (`l`/`i` jumping above `e`/`r`), hero edges protruding past the glass sphere, and twin-stroke rim artifacts; K03 (`Hold the breathwide`), K04 (`shadow`/`pulls` & `us`/`Higher`), K06 (`gold`/`tonight`), and K08 (`Square`/`Phone`) fail due to text collisions.
- **Three-meter:** PASS (11/12; K06 cluttered) — K01 and K08 are completely fixed; 11/12 hero words read in < 0.3 s at distance, with minor friction on K06 (colliding `"gold"`) and K05/K10/K11 (fused `"ht"`).

---

## Iteration 3 (Average 8.84, Min 8.4 — FAIL, 0.16 shy of gate)
- **Squint:** PASS — All 12 frames isolate one crisp central focal point in deep obsidian with restrained orbiting perimeter glow; all Iter 2 K04/K06 merging blobs are completely resolved.
- **Grayscale:** PASS — Clean 4-step luminance hierarchy survives desaturation across K01–K12 (luminous hero, dimmed K12 outro, mid-gray P1, silky blurred P0, subtle Fresnel rim, restrained edge glow).
- **Thumbnail (160×90):** PASS — All 12 hero words read instantly at 160×90 with zero collisions, full lens containment, and a cohesive cool → violet → amber → teal → steel → rose → indigo palette journey.
- **Freeze-frame:** PASS — Full-res K03 (`opens`), K05 (`Afterlight`), K07 (`shines`), and K09 (`Silence`) look frameable and clean with zero glyph overlaps, razor-sharp AA, velvety hardware Gaussian P0 bokeh, and a single tapered Fresnel rim. (Minor remaining polish: P0 straddles the outer rim edge slightly; fisheye C-arc and barrel curvature are conservative.)
- **Three-meter:** PASS — Effortless < 0.3 s legibility across all 12 frames (> 10:1 contrast K01–K11, clean dimmed K12 outro) with zero collisions or glyph jamming.

---

## Iteration 4 (Average 9.13, Min 8.8 — PASS)
- **Squint:** PASS — All 12 tiles isolate one crisp central focal point inside obsidian black; K05 and K10 drops stand out immediately as energy peaks via incandescent top Fresnel rim flares and perimeter surges.
- **Grayscale:** PASS — Clean 4-plane luminance hierarchy survives desaturation across K01–K12: luminous hero + white-hot drop rim catchlight → crisp mid-gray P1 → progressively blurred distant P1 & interior-masked P0 → restrained orbiting edge light.
- **Thumbnail (160×90):** PASS — All 12 hero words read effortlessly at 160×90 with zero collisions, visible K05/K10 drop flares, and a cohesive cool → violet → amber → teal → steel → rose → indigo palette journey.
- **Freeze-frame:** PASS — Full-res K03 (`opens`), K05 (`Afterlight`), K07 (`shines`), and K09 (`Silence`) hold up as poster-worthy title cards with crisp AA, single tapered Fresnel glass rim, interior-masked hardware Gaussian P0 bokeh, progressive P1 DoF softness, and zero collisions.
- **Three-meter:** PASS — Effortless < 0.3 s legibility across all 12 frames (> 10:1 hero contrast K01–K11, cleanly trimmed/dimmed K12 outro) with zero glyph jamming or clutter.
