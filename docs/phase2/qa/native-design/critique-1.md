# Visual QA Critique — S11. Native Design (Messages) (Iteration 1)

- **Style:** `S11. Native Design (Messages)`
- **Iteration:** 1
- **Spec Reference:** `PHASE2_BIBLE.md` §B3 (LookProfile), §B4 (Typography), §S11 (Native Design — Messages)
- **Artifacts Inspected:**
  - `docs/phase2/qa/native-design/contact-after.png` (full-res 1920×1080 4×3 contact sheet, inspected at 1:1 row crops + derived grayscale & 160×90 thumbnail views) & `scratch/native-iter1.png`
  - Phase 1 baseline comparison: `scratch/native-before.png` (`docs/phase2/qa/native-design/contact-before.png`)
- **Motion Clip:** No fresh Phase 2 60 fps MP4 yet (`clip-K04-K06.mp4` is the Nov 29 Phase 1 baseline). Fresh K04→K06 MP4 required before final sign-off.
- **Verdict:** **FAIL** *(Huge structural jump over Phase 1 `before`, but severe scale, contrast, K11 visibility, map-duplication, and reaction-sizing defects block all 5 perception tests)*
  - **Rubric Average:** **6.66 / 10.0** *(Gate: ≥ 9.0 — **FAIL**)*
  - **Rubric Minimum:** **5.8 / 10.0** — Composition & negative space / Readability *(Gate: ≥ 8.5 — **FAIL**)*
  - **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS — **FAIL**)*

---

## Art Director's Verdict

Compared against the cramped brown Phase 1 pills in `native-before.png`, Iteration 1 is a genuine architectural leap: the dark `#000000` / `#26252A` / periwinkle `#7B93FF → #3F6BF5` palette feels authentic and original (zero Apple logos, zero GamePigeon art), Z-depth stepping across L0→L3 works structurally, Japanese and emoji glyphs render cleanly (K10), and all three rich-card concepts (payment sheet K06, 2.5D maps K08–K09, word-trail game K11) are wired in. **However, visually this still reads as a miniature phone widget stranded in an ocean of pitch black.** The entire chat thread sits cramped in ~36–40% width at the bottom third of the screen with a 50%-tall empty black gulf below a tiny detached header bar—rendering song lyrics completely illegible at 160×90 thumbnail scale and failing 3-meter reading. Worse: **K11's `ARCADE · WORD TRAIL` game card renders at ~8% dark-on-black opacity** (effectively invisible!), **K07's hook reactions are microscopic ~8 px smudges**, unsung words on bright periwinkle bubbles drop below 2:1 contrast into unreadable mush (K02/K03/K07), **three identical map cards** pile up across K08–K09 (violating the 1–2 map rate limit and stamping stale `"Times Square, New York"` onto the lyric `"Silence"`!), and L1–L3 lack the Bible's optical Gaussian depth blur (2/5/10 px). Scale the viewport up to ~58–62% center-stage width with bold cinema-grade bubble typography, fix K11/K07/K09/periwinkle contrast, add real L1–L3 blur, and this style will transform overnight.

---

## Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **FAIL** | K01 is a microscopic typing dot in 98% empty void; **K11 has zero focal point** (ghostly ~8% dark game grid + dimmed bottom bubble); **K08 splits focus evenly** across two identical stacked dark map cards. |
| **2. Grayscale Test** | **FAIL** | In `grayscale.png`, **K11 vanishes into pure black**; unsung words on bright periwinkle outgoing bubbles (`K02`, `K03`, `K05`, `K07`) collapse to ~1.8:1 unreadable gray-on-gray; K07 hook reaction badges disappear completely; K01 is barely visible. |
| **3. Thumbnail Test (160×90)** | **FAIL** | Because the chat column is only ~36–40% wide (~1.6–1.8% text height), **lyrics are completely illegible at 160×90 on 10 of 12 tiles** (K01–K05, K07–K08, K10–K12); K01 looks blank and K11 looks like a black error frame. |
| **4. Freeze-Frame Test** | **FAIL** | K01 (98% empty void), K06 (tiny mid-air square modal with raw dimmed bubble poking out underneath), K08 (2 identical duplicate maps stacked together), K09 (stale "Times Square" map stamped over `"Silence"` with duplicate bubble peeking below), and K11 (invisible ~8% ghost game card) are not poster-worthy. |
| **5. Three-Meter Test** | **FAIL** | Tiny ~1.6% bubble text height, washed-out unsung words on periwinkle (K02 `signal home`, K03 `wide above the harbor...`, K07 `forever`), dim unsung text on dark incoming bubbles (K04, K10, K12), and invisible K11 prevent effortless 0.3 s reading at 3 meters. |

---

## Harsh, Specific Criticisms (8 Findings)

1. **[P0] K11 (`110 s`) Game Card (`ARCADE · WORD TRAIL`) renders at ~8% dark-on-black opacity—leaving K11 a dead black hole (K11).**
   Zooming into `contact-after.png` K11 shows a 4×4 letter grid (`A F R L / W T E I / X C H O / R N T W`), **but** the entire expanded game mini-screen is faded so dark (~8–12% alpha on `#000000`) while `Break every frame across the sky` sits dimmed underneath that K11 has **zero bright active L0 focal element** and fails every single perception test. An expanded mini-game card must be bold, luminous, high-contrast (`#161A24` card plate, bright tile borders, glowing traced lyric path, crisp score/title header) — never an invisible ghost!

2. **[P0] Thread viewport and typography are far too small (~36–40% width, ~1.6% text height), leaving 75–85% empty black void (K01–K05, K07, K10, K12).**
   The entire message conversation is squished into the lower third (`y = 60%–82%`, `x = 30%–68%`), separated from a microscopic top header pill (`y = 6%`) by a giant 50%-tall empty black void. On **K01 (`4 s`)**, a tiny 4%-wide `•••` typing pill and microscopic ~7 px gray subtitle float in 98% emptiness. Scaling the message stage to **~58–64% width**, bringing the header cleanly closer to the active thread (`y ≈ 11%`), and boosting L0 bubble font size by **~1.7–2.0×** (~3.2–3.8% display height) will make lyrics effortlessly legible in thumbnails and from 3 meters.

3. **[P0] Unsung lyric words on periwinkle outgoing bubbles wash out below 2.0:1 contrast, AND K07 hook reactions are microscopic ~8 px smudges (K02, K03, K05, K07).**
   - On outgoing periwinkle bubbles (`We trace every neon signal home` K02, `When the midnight skyline opens wide above the harbor...` K03, `Afterlight falls` K05, `Afterlight shines forever` K07), unsung translucent text sits on bright `#7B93FF` lavender-blue at ~1.6–2.0:1 contrast and disappears completely in grayscale! Deepen the periwinkle gradient slightly (`#5E76F7 → #2E54DF`), keep sung words razor-sharp pure `#FFFFFF` (Inter 600), and lift unsung words to crisp `#DCE4FF` (≥ 4.5:1 contrast).
   - Bible S11 specifies *"K7 reactions on the hook"*, yet in K07 (`Afterlight burns through`, `Afterlight shines forever`) the reaction tapbacks are tiny dark ~8×8 px specks completely invisible at normal viewing distance! Make reaction tapbacks bold, elevated high-contrast pills (~32–38 px diameter at 1080p with crisp heart/fire/sparkle/exclamation icons + bright badge border) straddling the upper bubble corners.

4. **[P1] K08–K09 violate Bible S11's 1–2 map-pin rate limit, reuse identical map art 3×, and attach stale `"Times Square, New York"` to `"Silence"` (K08, K09).**
   - **K08 (`80 s`)** stacks **two** giant dark map cards back-to-back (`Shibuya Crossing` and `Times Square`) with the **exact same single diagonal yellow highway & blue route geometry**.
   - **K09 (`95 s`)** then fires a **third** identical map card for the Bridge lyric `"Silence"`, falsely labeled `"Pinned Location · Times Square, New York"` while a dimmed duplicate `Silence` bubble pokes awkwardly underneath!
   - Enforce the Bible's **1–2 map pins max per song** (trigger on true place names or one curated Bridge/Verse reveal, NOT 3 maps in 15 seconds!), vary procedural 2.5D street blocks/intersections/buildings per location seed, and ensure K09 displays a clean, intentional single map card (or clean Bridge message focus) with zero duplicate bubble bleeding underneath.

5. **[P1] K06 (`52 s`) Payment Sheet floats as a small square modal mid-screen instead of springing up cleanly as a bottom sheet (K06).**
   Bible S11 specifies *"a bottom sheet springs up with original card artwork, an amount from the line hash, a face-scan-style pulse, a ring-drawn ✓ 'Done'"*. In K06, `AFTERLIGHT PASS · PAY` (`$21.50`) is a small ~22%-wide square floating in mid-air while raw dimmed bubbles (`Spin the horizon into gold tonight`) poke awkwardly out behind its bottom-right corner, and the lyric memo is microscopic ~7 px text. Anchor it cleanly as a bold, generous **~44–48%-wide bottom sheet** with a darkened/blurred backdrop scrim, richer card artwork, crisp readable memo, and subtle face-scan pulse ring around the green ✓.

6. **[P1] Missing true optical depth blur (2/5/10 px) on L1–L3 and subtle beat-driven parallax tilt (K03, K04, K05, K07, K12).**
   L1, L2, and L3 step down cleanly in scale and opacity (big improvement over Phase 1), **but** L1–L3 remain razor-sharp rather than receding softly out of focus per Bible S11 (*"L1 blur 2 px · L2 blur 5 px · L3 blur 10 px; subtle beat-driven parallax tilt"*). Adding genuine optical blur on recessed history layers plus subtle ±1–2° beat-driven parallax tilt will immediately elevate depth from 6.6 to 9.0+.

7. **[P1] Weak beat/drop punch on K05 (`45.2 s`) and K10 (`101.2 s`) + dim unsung incoming text (K04, K05, K10, K12).**
   On drops K05 (`Afterlight falls`) and K10 (`Afterlight rising`), the active bubbles look small and subdued compared to Verse K03—give drop bubbles a noticeable spring scale punch (+12–15%), stronger glow/tilt kick, and punchy reaction pop. Also lift unsung text on `#26252A` dark incoming bubbles (`us closer now` K04, `rising` K10, `night` K12) from dim ~2.8:1 gray to crisp `#9DA0AA` (≥ 5:1 contrast), and scale up K04's tiny `•••` typing bubble so it is unmistakably readable per *"K4 typing indicator"*.

8. **[P2] No fresh Phase 2 60 fps K04→K06 MP4 yet for motion verification.**
   The existing `clip-K04-K06.mp4` dates from Nov 29 (Phase 1). A fresh 30 s 60 fps MP4 covering K04→K06 (typing-indicator morph → Drop 1 spring punch → K06 payment sheet spring-up & collapse) is required before final gate sign-off.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Frame Citations & Rationale |
|---|---|---:|---|
| 1 | **Typographic hierarchy & size variation** | **6.0** | Clean Inter 400/600 bold active-word highlight and CJK/emoji support (K10), but entire chat text is too tiny (~1.6–1.8% height), K01 subtitle & K06 memo are microscopic, and unsung periwinkle text washes out (K02, K03, K07). |
| 2 | **Color harmony & palette** | **7.6** | Authentic dark `#000000` / `#26252A` / periwinkle gradient harmonizing well with the purple-magenta perimeter light and zero Apple/GamePigeon trademarks; docked for ~1.8:1 unsung text on periwinkle (K02/K03/K07) and ~8% invisible K11 game card. |
| 3 | **Depth & layering** | **6.6** | Genuine L0→L3 scale & alpha stepping on K03/K04/K05/K07/K12 (major leap from Phase 1), plus soft center aura on drops; docked for missing actual 2/5/10 px Gaussian blur on L1–L3, missing parallax tilt, raw bubbles peeking behind K06/K09/K11, and 80% empty black canvas. |
| 4 | **Motion quality** | **6.8** | *(Stills only; fresh Phase 2 MP4 pending.)* Typing indicator (K01/K04), progressive word lighting, payment ✓ (K06), and map pins (K08–K09) imply solid transitions, but K11 game card appears stuck at ~8% black and drops K05/K10 lack kinetic scale punch. |
| 5 | **Composition & negative space** | **5.8** | Cramped ~36–40%-wide thread marooned in the lower third under a 50%-tall empty void; K01 is 98% black emptiness; K06 floats mid-air instead of anchoring as a bottom sheet; K08 stacks two identical map cards; K09 overlaps a duplicate `Silence` bubble. |
| 6 | **Rendering polish** | **7.5** | Crisp rounded bubbles, clean tails, sharp payment sheet & 2.5D map vector AA, smooth SDF perimeter light, clean Japanese + emoji rendering (K10); docked for invisible K11 grid, microscopic K07 reaction smudges, and copy-pasted map road geometry across K08/K09. |
| 7 | **Variety over time** | **7.2** | Good structural variety (messages, typing indicator, payment sheet, maps, word-trail game), but docked for 3 identical map cards across K08–K09 (exceeding 1–2 limit + wrong location on K09 `"Silence"`) and invisible K11 game card. |
| 8 | **Reference fidelity** | **6.8** | Zero Apple/GamePigeon branding and authentic dark periwinkle thread mood; misses Bible S11's visible K07 hook reactions, 2/5/10 px L1–L3 blur, bottom-anchored payment sheet (K06), vibrant expanded game mini-screen (K11), and 1–2 rate-limited varied maps. |
| 9 | **Beat/drop responsiveness** | **6.5** | Subtle perimeter & radial backlight lift on K05/K10, but drop bubbles (`Afterlight falls`, `Afterlight rising`) lack scale/energy punch and K07 hook reactions are virtually invisible. |
| 10 | **Readability** | **5.8** | Fails 160×90 thumbnail and 3-meter tests due to tiny ~1.6% text scale, ~1.8:1 unsung periwinkle contrast (K02/K03/K05/K07), dim unsung incoming text (K04/K10/K12), and unreadable ~8% dark K11 game/lyric frame. |

- **Exact Average:** `(6.0 + 7.6 + 6.6 + 6.8 + 5.8 + 7.5 + 7.2 + 6.8 + 6.5 + 5.8) / 10` = **6.66 / 10.0** *(Gate: ≥ 9.0 — **FAIL**)*
- **Exact Minimum:** **5.8 / 10.0** *(Composition & negative space, Readability · Gate: ≥ 8.5 — **FAIL**)*
- **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS — **FAIL**)*

---

## Top Actionable Fixes for Iteration 2 (Priority Order)

1. **[P0] Scale Up the Entire Chat Viewport (~58–64% Width) & Boost Bubble Typography (~1.8×):**
   - Bring the thread up into the visual heart of the canvas (`y ≈ 18%–86%`), pull the contact header cleanly to `y ≈ 9%` with larger crisp avatar/title, and increase active L0 lyric size to **~3.2–3.8% of display height** so every tile reads cleanly in 160×90 thumbnails and at 3 meters. Give K01 a bold, inviting centered typing-indicator entrance (`•••` clearly legible at 160×90).
2. **[P0] Fix K11 Game Card Visibility, K07 Hook Reactions, and Periwinkle/Incoming Text Contrast:**
   - **K11 (`ARCADE · WORD TRAIL`):** Render the expanded mini-game card at full luminous L0 foreground contrast (bright dark-slate `#171C28` plate, crisp grid tiles, vibrant glowing traced word path highlighting lyric letters, clear `ARCADE · WORD TRAIL` header + dimmed backdrop scrim).
   - **K07 (`Hook Reactions`):** Scale reaction tapback pills up to **32–38 px** at 1080p with high-contrast elevated pill fill, crisp border, and bold vector heart/fire/sparkle icons overlapping the upper bubble corners.
   - **Contrast:** Deepen outgoing periwinkle gradient slightly (`#5E76F7 → #2E54DF`) with crisp `#FFFFFF` sung words and `#DCE4FF` unsung words (≥ 4.5:1); lift unsung text on dark `#26252A` incoming bubbles to `#A2A6B2`.
3. **[P1] Enforce Bible S11 Map Rate-Limit (1–2 Maps), Vary 2.5D Map Geometry, and Fix K09 `"Silence"`:**
   - Never stack two identical map cards in K08 + a third in K09! Cap map cards to **1–2 per song** with seeded procedural street/block/building variation, a clean glowing pin bounce + readable ETA chip, and ensure K09 has no duplicate `Silence` bubble peeking behind the card (and only displays a matching location or intentional Bridge focal state).
4. **[P1] Upgrade K06 Payment Sheet to a Generous Spring-Up Bottom Sheet + Add Real L1–L3 Depth Blur & Drop Punch:**
   - Anchor K06 as a **~44–48%-wide bottom sheet** over a clean dark blurred backdrop scrim (no raw bubble poking out behind its corner), with larger original card art, crisp readable memo, face-scan pulse ring, and bold green ✓ "Done".
   - Add real optical blur to L1/L2/L3 (2 / 5 / 10 px) + subtle beat-driven parallax tilt, boost K04's typing indicator pill size, add a crisp +12% spring scale punch on K05/K10 drops, and render a fresh 30 s 60 fps K04→K06 MP4 for Iteration 2 review.
