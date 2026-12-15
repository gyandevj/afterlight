# Checkpoint 3D: Branches (S7) + Ship (S1) + Web (S8)

## What was done
- **S7 Branches (`P-14`):**
  - Created [BranchesThemeSpec.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/BranchesThemeSpec.cs) with all 6 selectable mystical botanical themes (`Sakura`, `WhiteRainforest`, `MagicalGlowy`, `Golden`, `OnFire`, `MoonlitSilver`) plus deterministic song-seeded `Auto` mode (with serene `MoonlitSilver` bridge resonance) and `BranchesTreePlanner` (recursive tapering trees from `3%` trunk → `0.15%` twig height, phototropic S-curve trunks, per-phrase variation, P0 background silhouette trees, and P3 foreground framing boughs).
  - Overhauled [BranchesSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/BranchesSceneRenderer.cs) (`DefaultLookProfile = LookProfile.ForStyle(StyleId.Branches)`) with smooth continuous tapered polygon ribbons (consistent normal orientation + rounded joint caps + continuous spatial wind-field sway guaranteeing zero joint tears), dynamic `Fraunces` Italic 600 + `Inter Tight` 400 typography, organic 5-petal spring-blooming blossoms (`Spring(380/17)`), 2D spiral collision-free label placement (zero word-on-word or blossom-on-word overlaps), isolated P0/P3 hardware `GaussianBlur` depth planes (100% SHA-256 GPU deterministic), calm fluttering petals/golden motes vs. K05/K10 7-blossom blooming drop canopies with directional wind-gust streaks, and a graceful curved Moonlit Silver tree in K09.
- **S1 Ship (`P-15`):**
  - Created [ShipLayoutPlanner.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/ShipLayoutPlanner.cs) implementing all 6 deterministic Fisher-Yates rotating editorial archetypes (`DiagonalCascade`, `EditorialSplit`, `StaggeredDepthStack`, `PosterGrid`, `CenterBurst`, `VerticalColumn`) with guaranteed zero consecutive repeats and ≥ 4 distinct type tiers on dense phrases.
  - Overhauled [ShipSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/ShipSceneRenderer.cs) (`DefaultLookProfile = LookProfile.ForStyle(StyleId.Ship)`) with `Anton` + `Inter Tight` 500 + `Playfair Display` Italic typography, collision-free placement + visible-hero slot promotion (zero empty split halves), true hardware `GaussianBlur` P0 oversized ghost wall (`10 px`, α ~`0.10`), `z +140 → 0` `BackOut` word landings, 3D dolly yaw/pitch sway (`±4°`), dead-center monumental K05 (champagne-gold) & K10 (electric ice-cyan) drop hero slams with anamorphic flash, K09 sparse editorial stillness, K12 outro ghost dissolve, and rare P3 drifting bokeh specks.
- **S8 Web (`P-15`):**
  - Created [WebPhysicsPlanner.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/WebPhysicsPlanner.cs) with Verlet-style flexible silk strands (catenary gravity sag, gentle wind sway, damped-sine plucked vibration, radial drop shockwave ripple), per-phrase irregular spoke counts (`5–11`, K02 6-spoke, K03 larger irregular web, K09 lone strand + single dew drop), off-center hub variation, and stopword-aware `Instrument Serif` vs. `Inter Tight` 500 tiering.
  - Overhauled [WebSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/WebSceneRenderer.cs) (`DefaultLookProfile = LookProfile.ForStyle(StyleId.Web)`) with continuous organic catenary spiral capture threads, traveling light pulses along active strands, translucent specular dew drops with 4-point diamond star-glints (automatically dimmed behind text labels), multi-pass soft-focus P0 moonlit background silk (100% SHA-256 GPU deterministic), hub keep-out + perpendicular spoke clearance, and gently angled (`±18°`) high-contrast typography.
- **Stage 3D Automated Tests:**
  - Added [Stage3DStyleTests.cs](file:///c:/Users/gyand/Desktop/afterlight/tests/Afterlight.Scenes.Tests/Stage3DStyleTests.cs) (14 test cases covering all 6 Branches themes & determinism, Ship 6-archetype non-repetition & determinism, section contrast across K02/K03/K05/K09/K11, `DefaultLookProfile` & backward-seek SHA-256 determinism, 3-cover palette matrix at K05, and 1080p 60 fps hot-path frame-time budget).

## Evidence
- **S7 Branches QA Pack:**
  - Contact sheets: [contact-before.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/contact-before.png) · [contact-after.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/contact-after.png) (1920×1080) · [contact-after-1366x768.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/contact-after-1366x768.png) (1366×768)
  - Full-res 1920×1080 keyframes: `docs/phase2/qa/branches/after/K01.png`–`K12.png`
  - 30 s 60 fps 1080p MP4 clip (local, gitignored): `docs/phase2/qa/branches/clip-K04-K06.mp4` (55.39 MiB)
  - Independent `qa-director` trail: [critique-1.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/critique-1.md) → [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/critique-2.md) → [critique-3.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/critique-3.md) → [critique-4.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/critique-4.md) · [perception-notes.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/branches/perception-notes.md)
- **S1 Ship QA Pack:**
  - Contact sheets: [contact-before.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/ship/contact-before.png) · [contact-after.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/ship/contact-after.png) (1920×1080) · [contact-after-1366x768.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/ship/contact-after-1366x768.png) (1366×768)
  - Full-res 1920×1080 keyframes: `docs/phase2/qa/ship/after/K01.png`–`K12.png`
  - 30 s 60 fps 1080p MP4 clip (local, gitignored): `docs/phase2/qa/ship/clip-K04-K06.mp4` (54.65 MiB)
  - Independent `qa-director` trail: [critique-1.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/ship/critique-1.md) → [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/ship/critique-2.md) · [perception-notes.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/ship/perception-notes.md)
- **S8 Web QA Pack:**
  - Contact sheets: [contact-before.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/contact-before.png) · [contact-after.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/contact-after.png) (1920×1080) · [contact-after-1366x768.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/contact-after-1366x768.png) (1366×768)
  - Full-res 1920×1080 keyframes: `docs/phase2/qa/web/after/K01.png`–`K12.png`
  - 30 s 60 fps 1080p MP4 clip (local, gitignored): `docs/phase2/qa/web/clip-K04-K06.mp4` (55.69 MiB)
  - Independent `qa-director` trail: [critique-1.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/critique-1.md) → [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/critique-2.md) → [critique-3.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/critique-3.md) · [perception-notes.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/web/perception-notes.md)
- **Build & Test Output (`& "$env:USERPROFILE\.dotnet\dotnet.exe"`):**
  - `build Afterlight.sln -c Release`: **0 Warning(s), 0 Error(s)**
  - `test Afterlight.sln -c Release --no-build`: **174 passed, 0 failed, 0 skipped (174 total)**
    - `Afterlight.Display.Tests`: 17/17 passed
    - `Afterlight.Media.Tests`: 14/14 passed
    - `Afterlight.Scenes.Tests`: 133/133 passed (including 14/14 new `Stage3DStyleTests`)
    - `Afterlight.Integration.Tests`: 10/10 passed

## Rubric scores (independent `qa-director` passing iterations — Gate: avg ≥ 9.0, min ≥ 8.5)

| Dimension | S7 Branches (Iter 4) | S1 Ship (Iter 2) | S8 Web (Iter 3) | Key Frame Citations |
|---|---:|---:|---:|---|
| 1. Typographic hierarchy & size variation | 9.0 | 9.4 | 8.8 | S7: Fraunces Italic 600 + Inter Tight 400 (K02–K12); S1: Anton + Inter Tight + Playfair Italic 4×–6× tiers (K02–K08); S8: Instrument Serif + smaller Inter Tight 500 (K03/K06/K08) |
| 2. Color harmony & palette | 9.2 | 8.8 | 9.2 | S7: gilded amber bark + K09 Moonlit Silver shift; S1: charcoal/ivory/champagne editorial; S8: nocturnal silver-blue silk + pearl-blush active tension |
| 3. Depth & layering | 8.6 | 8.6 | 8.8 | S7: fog-hazed P0 silhouettes + main tree + P3 framing; S1: P0 blurred ghosts + P1 recession + P2 sharp + P3 bokeh; S8: soft-focus P0 threads + foreground web + dew glints |
| 4. Motion quality | 9.0 | 8.7 | 8.9 | S7: calm motes/petals vs. K05/K10 wind-gust bloom bursts; S1: backOut z-landings + archetype shifts + drop slams; S8: catenary sag + plucked vibration + K05/K10 ripples |
| 5. Composition & negative space | 8.9 | 9.0 | 9.2 | Zero collisions across all 36 frames; Swiss poster confidence (S1), poetic web asymmetry (S8), balanced blooming trees (S7) |
| 6. Rendering polish | 8.7 | 8.9 | 9.1 | Smooth continuous tapered ribbons (S7), razor-sharp DirectWrite type (S1), anti-aliased catenary silk & dimmed text-behind glints (S8) |
| 7. Variety over time | 8.9 | 9.0 | 9.0 | S7: K01 sprout → K03/K08 canopies → K05/K10 drops → K09 silver stillness; S1: 6 rotating archetypes; S8: K01 crossed → K02 6-spoke → K03/K08 dense → K09 lone strand |
| 8. Reference fidelity | 9.0 | 8.9 | 8.9 | Matches Bible S7/S1/S8 fonts, depth layers, keyframe beats (K01, K02, K03, K05, K09, K10, K12), and pure `#000000` obsidian void |
| 9. Beat/drop responsiveness | 9.3 | 9.2 | 9.3 | S7: 7-blossom blooming canopies + gust streaks (K05/K10); S1: monumental edge-to-edge hero slams + flash; S8: multi-ring silk illumination + diamond dew flashes |
| 10. Readability | 9.4 | 9.5 | 9.1 | Effortless < 0.3 s legibility across all 36 frames with zero text collisions and > 10:1 active contrast |
| **Average** | **9.00** | **9.00** | **9.03** | **All 3 PASS** (S7 `6.16→9.00`, S1 `6.43→9.00`, S8 `6.95→9.03`) |
| **Minimum** | **8.6** | **8.6** | **8.8** | **All 3 PASS** (≥ 8.5 floor cleared on every dimension) |

## Perception-test notes
- **Squint test:** **PASS (3/3)** — Every frame K01–K12 across all three styles resolves to a single unmistakable central focal mass inside `#000000`.
- **Grayscale test:** **PASS (3/3)** — Full multi-tier luminance hierarchy holds cleanly under desaturation without hue reliance.
- **Thumbnail test (160×90):** **PASS (3/3)** — Botanical trees, Swiss editorial posters, and moonlit webs remain instantly distinct and legible at 160×90.
- **Freeze-frame test:** **PASS (3/3)** — Every keyframe stands up as a curated film-title still with zero collisions, zero blank K11 frames, and smooth geometry.
- **Three-meter test:** **PASS (3/3)** — Active words read effortlessly in < 0.3 s from three meters across all 36 frames.

## Problem Ledger changes
- `P-14` (`reproduced` → `verified`): S7 Branches now ships 6 selectable mystical themes + song-seeded `Auto`, smooth continuous tapering branches (`3% → 0.15%`), 5-petal spring-blooming blossoms, directional particles, and 3-plane depth (`Stage3DStyleTests` + `critique-4.md` `9.00 / 8.6`).
- `P-15` (`reproduced` → `verified`): S1 Ship now rotates 6 distinct Swiss-editorial layout archetypes (`critique-2.md` `9.00 / 8.6`), and S8 Web now renders Verlet-style irregular catenary silk webs with 5–11 varying spokes, off-center hubs, specular dew drops, and a K09 lone strand (`critique-3.md` `9.03 / 8.8`, guarded by `Stage3DStyleTests`).

## Before / after (3 most important comparisons)
1. **S7 Branches (`contact-before.png` → `contact-after.png`):** Replaced thin uniform grey stick-lines and tiny Segoe UI labels with smooth continuous tapered botanical trunks (`3% → 0.15%`), 6 selectable mystical themes, `Fraunces` Italic 600 + `Inter Tight` 400 hierarchy, 5-petal spring blossoms, 7-blossom K05/K10 blooming drop canopies, and a serene Moonlit Silver K09 tree (`6.16 → 9.00`).
2. **S1 Ship (`contact-before.png` → `contact-after.png`):** Replaced repetitive stacked words with chunky pink highlight boxes into a 6-archetype 3D Swiss-editorial poster wall (`EditorialSplit`, `DiagonalCascade`, `StaggeredDepthStack`, `PosterGrid`, `CenterBurst`, `VerticalColumn`), `Anton` + `Inter Tight` + `Playfair Display` Italic hierarchy, blurred P0 ghost depth, and monumental K05/K10 drop slams (`6.43 → 9.00`).
3. **S8 Web (`contact-before.png` → `contact-after.png`):** Replaced rigid dark straight-line webs with luminous moonlit Verlet catenary silk, irregular 5–11 spoke angles & off-center hubs, diamond-glinting specular dew drops, multi-ring K05/K10 drop ripples, an iconic K09 lone strand with a single dew drop, and strand-aligned `Instrument Serif` typography (`6.95 → 9.03`).

## Honest known issues
- **Minor optional post-gate polish notes logged by `qa-director` (non-blocking):**
  - S7 Branches: K03's small trunk-to-canopy step noted in `critique-4.md` was fixed via `fork = (i == 0) ? firstFork : ...` before rendering the final QA packs; K05/K10 7-blossom arc could be slightly more asymmetric and P3 foreground corner blur slightly stronger in a future polish pass.
  - S1 Ship: K04 top horizontal hairline lightly touches `"Every"`, K10 has a tiny top-left editorial dash, and K12 could dissolve further into blur.
  - S8 Web: Capture thread rings still read somewhat concentric on K02/K04/K07, and K01 crossed intro strands are slightly straighter than K09's organic sagging lone strand.

## Deviations from the prompt (and why)
- **4 visual QA iterations on S7 Branches (2 on S1 Ship, 3 on S8 Web):** Ship cleared at Iteration 2 and Web cleared at Iteration 3; Branches was at `7.42 / 5.5` at Iteration 3 due to the spatial sway joint-gap bug and K03/K06 bottom-edge label collisions, so a single targeted Iteration 4 was executed per `AGENTS.md` ("cap at 3 iterations unless it is still failing"), bringing Branches cleanly over gate (`9.00 / 8.6`).

## Next stage (what I will do after "continue")
- **Stage 4A:** Build the new flagship **Action Crime Thriller (`S10`)** style (`P-16`) — 10× craft, multi-layer cinematic thriller shots with shot rotation, `FlashLimiter` safety, drop-reactive kinetic impact, independent `qa-director` visual QA loop, automated tests, and Checkpoint 4A.

## Questions
1. **Proceed straight to Stage 4A (Action Crime Thriller S10 flagship)?**
   - *Recommended default:* Reply `continue` to start **Stage 4A** immediately.
