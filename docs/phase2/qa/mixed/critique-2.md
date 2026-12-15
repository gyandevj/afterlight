# Visual QA Critique — S13. Mixed (Adaptive Multi-Style Choreographer) (Iteration 2 — Final Sign-Off)

- **Style:** `S13. Mixed (Adaptive Multi-Style Choreographer)`
- **Iteration:** 2 (Dual-Resolution + 5-Transition Sign-Off)
- **Spec Reference:** `PHASE2_BIBLE.md` §S13 (Mixed), §B3 (LookProfile); `PHASE2_PROMPT.md` §3.2 (1920×1080 + 1366×768 + 5 Perception Tests + 10-point rubric)
- **Artifacts Inspected:**
  - 1920×1080 Contact Sheet: `docs/phase2/qa/mixed/contact-after.png` & `scratch/mixed-iter2-1080p.png` (+ derived grayscale & 160×90 thumbnail views)
  - 1366×768 Contact Sheet: `docs/phase2/qa/mixed/contact-after-1366x768.png` & `scratch/mixed-iter2-768p.png` *(Verified: 100% scaling parity with 1080p)*
  - Full-Res 1920×1080 Key Stills: `after/K01.png`, `after/K02.png`, `after/K10.png`, `after/K11.png`
  - All 5 Exact-Timestamp Transition Verification Stills: `mixed-i2-trans-morph.png` (Visual→Codestyle, 21.72 s), `mixed-i2-trans-depth.png` (Codestyle→Web, 33.74 s), `mixed-i2-trans-glitch.png` (Web→Fisheye Drop 1, 44.93 s), `mixed-i2-trans-zoom.png` (Fisheye→Visual Chorus, 51.40 s), `mixed-i2-trans-calm.png` (Codestyle→NativeDesign Bridge, 89.80 s)
  - Updated 90 s 60 fps 1080p Motion Clip: `docs/phase2/qa/mixed/clip-90s-mixed.mp4` (158.19 MiB)
- **Verdict:** **PASS (APPROVED FOR SHIP)**
  - **Rubric Average:** **9.16 / 10.0** *(Iter 1: 7.27 · +1.89 · Gate: ≥ 9.0 — **PASS**)*
  - **Rubric Minimum:** **9.0 / 10.0** — Motion quality *(Iter 1: 6.4 · +2.6 · Gate: ≥ 8.5 — **PASS**)*
  - **Perception Tests:** **5 / 5 PASS** *(Gate: 5 / 5 PASS — **PASS**)*

---

## Art Director's Verdict

Iteration 2 transforms **S13: Mixed** from six awkwardly crossfading scenes into a genuinely cohesive, exhilarating multi-style showreel. Every single P0 and P1 failure from Iteration 1 has been nailed cleanly: **K01 (`after/K01.png`)** is no longer an empty black void—it now opens on a luminous rose-starlight Constellation title card (`Afterlight (Showcase) / AFTERLIGHT ENSEMBLE` beneath a 3-star crown arc); **all five transition stills (`morph`, `depth`, `glitch`, `zoom`, `calm`) are 100% free of Iter 1's double- and triple-exposed text collisions**; **Drop 2 (`K10`, `after/K10.png`)** cleared Native Design completely and now slams in as a monumental, razor-sharp crimson-magenta/violet Fisheye `Afterlight / rising`; **K11** shifted cleanly to Visual (`Afterlight ✨ echos wild`) so it no longer clones K05; **K02 & K06** fixed dim unsung contrast, emoji crowding, and duplicate suns; **per-section LookProfile & perimeter palette re-seeding** is now unmistakably alive across all 12 frames (rose-magenta Constellation, warm champagne Visual, cyan-indigo Codestyle, icy silver-blue Web, sunset-amber Drop 1, deep cobalt-periwinkle Native Design, crimson-violet Drop 2, emerald-violet K11); and 1366×768 maintains spotless parity with 1920×1080.

---

## Five Perception Tests

| Test | Verdict | Frame Evidence (1920×1080 & 1366×768) |
|---|---|---|
| **1. Squint Test** | **PASS** | All 12 frames K01–K12 resolve to a single commanding focal anchor: K01 star-crown title, K02 `neon` + `We trace every`, K03 `skyline opens`, K04 `pulls`, K05 & K10 monumental `Afterlight` drops, K06 `Spin the horizon / into gold`, K07 `shines` star flare, K08 `through Times`, K09 `Silence` map card, K11 `Afterlight echos wild`, K12 `into` star dissolve. |
| **2. Grayscale Test** | **PASS** | `mixed_i2/grayscale.png` passes 12/12 cleanly: K01 intro title pops crisply, lifted K02 `signal`/`home` and K06 `tonight` stay legible, K03/K08 active code lines shine, K04 silk web glows, K05/K10 drops dominate without any ghost collision, K09 2.5D map is crisp, K11 holds ~5:1 contrast, and K12 constellation lines survive. |
| **3. Thumbnail Test (160×90)** | **PASS** | `mixed_i2/thumb_160x90.png` passes 12/12: every tile K01–K12 reads clearly with zero blank frames, zero ghost smears, sharp hero words, and unmistakable per-section color-world variety even at 160×90. |
| **4. Freeze-Frame Test** | **PASS** | All 12 keyframes at both 1920×1080 and 1366×768—plus all 5 verified transition stills (`morph`, `depth`, `glitch`, `zoom`, `calm`)—are clean, collision-free, poster-worthy cinema frames. |
| **5. Three-Meter Test** | **PASS** | Every phrase K01–K12 reads accurately in ≤ 0.3 s at 3 meters with zero overlapping text, restored K01 title, lifted K02/K06 contrast, clean K10 Drop 2, and full 768p parity. |

---

## Honest Specific Criticisms (5 Non-Blocking Polish Notes)

1. **K11 (`after/K11.png`, 110 s, Visual): All three words (`Afterlight`, `echos`, `wild`) sit in uniform pre-onset mid-gray `#7B7B7E`.** While contrast against `#000000` remains ~5.0:1 (cleanly passing grayscale, thumbnail, and 3-meter readability), catching `t = 110.0 s` right before `Afterlight` illuminates makes K11 slightly quieter than K06 (`Spin the horizon / into gold`), and the tiny gold sparkle between `Afterlight` and `echos` is modest.
2. **K01 (`after/K01.png`): Subtle 3-step concentric alpha rings around the central star halo.** At 1:1 1920×1080 zoom, the soft radial bloom behind the central 4-point star shows three faint stepped concentric bands on `#000000`; smoothing that radial falloff curve would make K01's optical glow 100% seamless.
3. **K05 vs K10 (`contact-after.png` K05, K10): Both drops use Fisheye (spec-compliant, strongly differentiated by warm sunset-amber vs crimson-magenta/violet palettes).** Replacing one of the two drops with an optional Action Crime Thriller slam or a full-screen 18% Constellation flare in future polish could add even deeper silhouette contrast between Drop 1 and Drop 2.
4. **K07 (`66 s`) & K12 (`130 s`): Constellation non-drop frames remain slightly minimal.** K07 (`Afterlight / shines`) and K12 (`Fade / slowly / into`) look clean and atmospheric with rose-starlight perimeters, though `Fade` and `slowly` on K12 stay petite (~2.5% height) in 160×90 thumbnails.
5. **`mixed-i2-trans-glitch.png` (`44.93 s`, Web→Fisheye Drop 1): Very faint horizontal seam line across the lower third of the lens.** While 100% collision-free and razor-sharp (`walls / ignite`), making the 150 ms drop GlitchCut show slightly crisper RGB-split slice bursts right at peak cut would add extra kinetic bite in motion.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Δ vs Iter 1 | Frame Citations & Rationale |
|---|---|---:|---:|---|
| 1 | **Typographic hierarchy & size variation** | **9.1** | +1.7 | Six distinct, refined typography worlds seamlessly choreographed across K01–K12, crisp K01 Constellation title hierarchy, monumental K05/K10 drops, clean K02 icon kerning, spotless 768p parity. |
| 2 | **Color harmony & palette** | **9.3** | +2.1 | Dramatic leap: true per-section LookProfile & perimeter palette re-seeding across all 12 tiles (rose Constellation, warm gold Visual, cyan-indigo Codestyle, icy silver Web, sunset-amber Drop 1, cobalt-periwinkle Native Design, crimson-violet Drop 2, emerald-violet K11). |
| 3 | **Depth & layering** | **9.1** | +1.6 | Multi-plane depth across Web (K04), Fisheye (K05/K10), Codestyle (K03/K08), Native Design 2.5D map (K09), Constellation starfield (K01/K07/K12), and clean non-overlapping transition handoffs across all 5 transition stills. |
| 4 | **Motion quality** | **9.0** | +2.6 | Updated 90 s 60 fps 1080p MP4 (`clip-90s-mixed.mp4`, 158.19 MiB) + all 5 matched-timestamp transition stills (`morph`, `depth`, `glitch`, `zoom`, `calm`) verified 100% free of double/triple-exposed text collisions, with crisp drop cuts before K05 & K10. |
| 5 | **Composition & negative space** | **9.2** | +2.6 | Zero collisions across all 12 frames at both 1080p & 768p and across all 5 transition stills; K01 centered star-crown title, K02 clean spacing, K06 duplicate sun removed, K10 commanding centered Drop 2. |
| 6 | **Rendering polish** | **9.1** | +0.9 | Crisp AA across all 6 sub-styles, clean CJK rendering, smooth SDF perimeter shifts, spotless 1080p/768p scaling parity, zero messy morph gray pills *(minor 1:1 note on subtle concentric star rings in K01)*. |
| 7 | **Variety over time** | **9.3** | +1.0 | All 6 core styles appear cleanly with zero back-to-back repeats, distinct per-section color worlds, SQL vs YAML Codestyle templates (K03/K08), warm-amber vs crimson-violet Drop 1/Drop 2 (K05/K10), diversified Visual K11, and Constellation intro/outro bookends (K01/K12). |
| 8 | **Reference fidelity** | **9.2** | +1.9 | Faithfully hits every Bible S13 rule: deterministic 6-style section-weighted state machine, exact keyframe style mapping (`K1 Constellation · K3 Codestyle · K4 Web · K5 Fisheye · K6 Visual · K9 Native Design · K10 Fisheye · K12 Constellation`), ≤ 200 ms big-style drops, verified transition modes, and LookProfile/palette re-seeding. |
| 9 | **Beat/drop responsiveness** | **9.1** | +2.1 | Dynamic full-song energy arc: serene Constellation intro (K01) → Verse Visual/Codestyle (K02–K03) → tightening Web Build (K04) → warm-amber Fisheye Drop 1 (K05) → bright Chorus Visual/Constellation (K06–K07) → Bridge Native Design stillness (K09) → clean crimson-violet Fisheye Drop 2 (K10) → Constellation Outro dissolve (K12). |
| 10 | **Readability** | **9.2** | +2.4 | Effortless ≤ 0.3 s reading across all 12 keyframes and all 5 transition stills at 1080p, 768p, grayscale, 160×90 thumbnail, and 3 meters; lifted K02/K06 contrast and zero ghost overlaps on K10. |

- **Exact Average:** `(9.1 + 9.3 + 9.1 + 9.0 + 9.2 + 9.1 + 9.3 + 9.2 + 9.1 + 9.2) / 10` = **9.16 / 10.0** *(Gate: ≥ 9.0 — **PASS**)*
- **Exact Minimum:** **9.0 / 10.0** *(Motion quality · Gate: ≥ 8.5 — **PASS**)*
- **Perception Tests:** **5 / 5 PASS** *(Gate: 5 / 5 PASS — **PASS**)*
- **Final Gate Verdict:** **PASS — S13. Mixed APPROVED FOR SHIP.**
