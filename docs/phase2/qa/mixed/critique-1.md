# Visual QA Critique — S13. Mixed (Adaptive Multi-Style Choreographer) (Iteration 1)

- **Style:** `S13. Mixed (Adaptive Multi-Style Choreographer)`
- **Iteration:** 1
- **Spec Reference:** `PHASE2_BIBLE.md` §S13 (Mixed), §B3 (LookProfile); `PHASE2_PROMPT.md` §3.2 (1920×1080 + 1366×768 + 5 Perception Tests + 10-point rubric)
- **Artifacts Inspected:**
  - 1920×1080 Contact Sheet: `docs/phase2/qa/mixed/contact-after.png` & `scratch/mixed-iter1-1080p.png` (+ derived grayscale & 160×90 thumbnail views)
  - 1366×768 Contact Sheet: `scratch/mixed-iter1-768p.png` *(Verified: spotless dual-resolution scaling parity with 1080p)*
  - Full-Res 1920×1080 Key Stills: `after/K01.png`, `after/K02.png`, `after/K06.png`, `after/K10.png`
  - Transition Stills: `scratch/mixed-trans-morph.png`, `scratch/mixed-trans-glitch.png`, `scratch/mixed-trans-zoom.png`, `scratch/mixed-trans-calm.png`
  - 90 s Motion Clip present: `docs/phase2/qa/mixed/clip-90s-mixed.mp4` (155.55 MiB)
- **Verdict:** **FAIL** *(Strong deterministic 6-style choreography & clean 768p parity, but blank K01, messy double/triple-exposed text collisions during transitions & K10 Drop 2, static salmon-orange palette across all 12 frames, and undersized K07/K10 Constellation frames hold it well below the 9.0/8.5 gate)*
  - **Rubric Average:** **7.27 / 10.0** *(Gate: ≥ 9.0 — **FAIL**)*
  - **Rubric Minimum:** **6.4 / 10.0** — Motion quality *(Gate: ≥ 8.5 — **FAIL**)*
  - **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS — **FAIL**)*

---

## Art Director's Verdict

The underlying state machine in Iteration 1 is smart and disciplined: all six core styles appear across DemoFixtureV2 with zero back-to-back repeats, every Bible S13 keyframe style assignment lands on target (K01 Constellation, K03 Codestyle SQL, K04 Web, K05 Fisheye, K06 Visual, K08 Codestyle YAML, K09 Native Design, K10 Constellation, K12 Constellation), and 1366×768 scales with 100% parity to 1920×1080. **However, right now S13 feels like six separate styles awkwardly crossfading on top of each other rather than a choreographed cinema sequence.** First, **K01 (`after/K01.png`) is a 100% blank black void** with zero title text. Second, **three of the four transition modes (`morph`, `zoom`, `calm`)—plus canonical Drop 2 `K10` (`after/K10.png`)—produce severe double- and triple-exposed text collisions**: `mixed-trans-morph.png` shows *three* overlapping copies of `tonight` simultaneously; `mixed-trans-zoom.png` smashes giant Fisheye `gold` straight across Visual `gold`; `mixed-trans-calm.png` prints Codestyle Japanese directly across Native Design's Times Square map; and **Drop 2 (`K10`, 101.2 s)** puts a tiny ~7% left-corner Constellation `Afterlight` straight on top of lingering Native Design `Silence / Afterlight rising` chat bubbles! Third, **LookProfile / section palette emphasis isn't shifting visually**—all 12 tiles sit trapped inside the exact same warm salmon-orange perimeter frame regardless of whether cool Codestyle, icy Web, or periwinkle Native Design is active. Clean up the transition timing curves so outgoing text clears cleanly before incoming enters, fix K01 and K10 Drop 2, wire true per-section LookProfile/perimeter color shifts, and S13 will jump straight into the 9.1+ tier.

---

## Five Perception Tests

| Test | Verdict | Frame Evidence (1920×1080 & 1366×768) |
|---|---|---|
| **1. Squint Test** | **FAIL** | **K01 is 100% empty black** with zero focal point; **K10** splits focus awkwardly between a tiny left-edge Constellation `Afterlight` star and large ghosted Native Design chat bubbles filling the canvas; K02's `neon` competes with `trace every` while `home` vanishes. |
| **2. Grayscale Test** | **FAIL** | In `mixed_i1/grayscale.png`, **K01** is pure black; **K02** `signal` and `home` vanish (~2:1 contrast); **K10** reveals cluttered Native Design chat bubbles colliding directly behind Constellation `Afterlight`; **K12** `Fade` and `slowly` drop near-invisible. |
| **3. Thumbnail Test (160×90)** | **FAIL** | In `mixed_i1/thumb_160x90.png`, **K01** looks like a broken empty black tile; **K10** reads as smeared overlapping ghost text behind a tiny left-edge word; **K12** `Fade`/`slowly` disappear completely. |
| **4. Freeze-Frame Test** | **FAIL** | K03, K04, K05, K08, K09, and K11 are strong stills, **but** K01 is completely blank, K10 is frozen mid-collision over lingering chat bubbles, and 3 of 4 transition stills (`morph`, `zoom`, `calm`) are messy double/triple-exposed text collisions. |
| **5. Three-Meter Test** | **FAIL** | **K01** has no title/text at all; **K02** (`signal`, `home`) and **K06** (`tonight`) drop too dim; **K10** double-`Afterlight` collision and mid-transition frames (`morph`, `zoom`, `calm`) fail clean 0.3 s reading. |

---

## Harsh, Specific Criticisms (7 Findings)

1. **[P0] K01 (`4 s`, `after/K01.png`) is a completely blank black frame—zero Constellation intro title, only ~15 sub-pixel dust dots (K01).**
   Bible S9/S13 requires *"K1 Constellation: sparse dust and a tiny title"*. At 1920×1080 (`after/K01.png`), K01 renders **zero text**—leaving tile #1 of both contact sheets completely empty and failing all 5 perception tests immediately.

2. **[P0] Transition modes (`SharedElementMorph`, `ZoomThrough`, `CalmFade`) produce ugly double- and triple-exposed text-on-text collisions instead of clean choreographed handoffs (`morph`, `zoom`, `calm`, `glitch`).**
   - **`mixed-trans-morph.png` (Visual → Codestyle):** Displays **THREE overlapping copies of `tonight` simultaneously**—Visual's giant dark `tonight ✨` below, Codestyle's bright `avenue tonight` on line 28, AND a floating translucent gray `tonight` inside a dark oval pill colliding directly across lines 27–28, while Visual's `Footsteps echo down` crashes across line 25 `async Emit(cue) {`!
   - **`mixed-trans-zoom.png` (actually Fisheye → Visual, NOT NativeDesign → Constellation!):** Giant gray Fisheye `gold` smashes straight through Visual's `Spin the horizon ☀️ / into ☀️ gold ✨ tonight`, producing duplicated overlapping `into`, `gold`, and `tonight` soup!
   - **`mixed-trans-calm.png` (actually Codestyle → NativeDesign, NOT Fisheye → Constellation!):** Codestyle's bright `emit("夜明けの星が揺れている");` prints directly on top of Native Design's `Heart on the ocean road through Times Square` map caption while Native Design repeats `夜明けの星が揺れている` in a blue bubble right below it!
   - **`mixed-trans-glitch.png` (Web → Fisheye, Drop 1):** Readable, but the glitch cut looks timid (mostly two faint horizontal alpha seam bands + a dim ghost italic `Afterlight` behind Fisheye `Afterlight`) rather than a crisp high-energy RGB-sliced drop cut.
   - *(Note also the transition-still timestamp/label mismatch on `zoom` and `calm`—verify the transition choreographer's mode assignments match the intended timestamps!)*

3. **[P0] Canonical Drop 2 (`K10`, `101.2 s`, `after/K10.png`) fails both Drop Impact and Readability—a tiny ~7% left-edge Constellation `Afterlight` collides directly over lingering Native Design chat bubbles (K10).**
   Bible S13 mandates *"Drop/Chorus → Fisheye/Constellation/Visual (**big, bold**) ... a drop forces a 'big' style within ≤ 200 ms."* At `t = 101.2 s`, Native Design's top header (`Today 01:41`) and bubbles (`Phone glows like a crown ✨`, `夜明けの星が揺れている`, `Silence`, `Afterlight rising !!`) are STILL lingering at ~20% opacity across the screen, and Constellation's tiny `Afterlight` (~7% height!) lands literally **on top of `Silence` and `Afterlight rising`** on the far left! Drop 2 needs an instant ≤ 160 ms clean cut/slam (zero ghosted chat bubbles by 101.2 s!) AND a **monumental 16–22% centered/hero drop composition** (e.g., Action Crime Thriller, Fisheye, or an explosive large-scale Constellation flare).

4. **[P0] LookProfile & per-section palette emphasis do NOT shift visually—all 12 tiles stay trapped inside one static salmon-orange perimeter frame (K01–K12).**
   Bible S13 explicitly requires: *"Mixed interpolates LookProfiles during each transition and **re-seeds palette emphasis per section**."* Yet across K01–K12, cool Codestyle (K03, K08), icy violet Web (K04), rose-starlight Constellation (K01, K07, K10, K12), and periwinkle Native Design (K09) are ALL wrapped in the exact same rusty salmon-orange perimeter glow—clashing awkwardly with cool styles like K09 Native Design and K04 Web! Re-seed section accent hue / perimeter tint smoothly per active style's LookProfile band (rose-magenta Constellation, indigo-violet Codestyle, silver-blue Web, warm amber Fisheye, periwinkle-violet Native Design).

5. **[P1] Constellation frames (K07 Chorus Hook, K10 Drop 2, K12 Outro) look sparse and undersized compared to Bible hero targets (K07, K10, K12).**
   - **K07 (`66 s`, Chorus Hook):** Only 2 small words (`Afterlight` tiny, `shines` ~8% height) and 1 star in 94% empty sky—nowhere near Constellation's ≥ 15% hero scale and nebula/starfield richness.
   - **K12 (`130 s`, Outro):** `Fade` and `slowly` shrink to microscopic dots invisible at 160×90 while preposition `into` gets the only glowing star (~8% height).

6. **[P1] Visual frames (K02 `after/K02.png`, K06 `after/K06.png`) show dim unsung words (`signal`, `home`, `tonight`) and tight emoji crowding (`neon`) (K02, K06).**
   - In **`after/K02.png`**, the purple city icon collides with 0 px spacing against the `n` of `neon` (with a faint dark ghost city box underneath), while `signal` and `home` sit at ~2:1 dark gray contrast—vanishing in grayscale and thumbnails.
   - In **`after/K06.png`**, `tonight` is dim (~2.8:1) and two identical yellow sun icons appear back-to-back on `horizon ☀️` and `☀️ gold`.

7. **[P1] K05 (`45.2 s`) and K11 (`110 s`) repeat nearly identical centered Fisheye `Afterlight` frames (K05, K11).**
   Both K05 (`Afterlight / falls`) and K11 (`Afterlight / echos`) render the exact same warm-amber Fisheye oval with centered white `Afterlight`. Giving K11 either a distinct style (e.g. **Visual** or **Action Crime Thriller**!) or a sharply shifted section colorway/camera angle will boost variety over time.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Frame Citations & Rationale |
|---|---|---:|---|
| 1 | **Typographic hierarchy & size variation** | **7.4** | Rich multi-family diversity across the 6 orchestrated styles (K02–K09, K11), spotless 768p parity; docked for blank K01 (no title), undersized ~7–8% Constellation heroes on K07/K10/K12, and K02 emoji touching `neon`. |
| 2 | **Color harmony & palette** | **7.2** | Clean internal palettes per child style, but **LookProfile / section palette emphasis fails to visibly shift**—all 12 tiles remain locked inside one static salmon-orange perimeter glow that clashes with cool Web (K04), Codestyle (K03/K08), and Native Design (K09). |
| 3 | **Depth & layering** | **7.5** | Strong native layering in Web (K04), Fisheye (K05/K11), Codestyle (K03/K08), and Native Design (K09); docked because transitions (`morph`, `zoom`, `calm`, K10) smash outgoing and incoming text onto a flat co-planar alpha overlap instead of clean depth-separated handoffs, and K01 is empty. |
| 4 | **Motion quality** | **6.4** | *(90 s MP4 present + 4 transition stills inspected.)* Docked hard because `SharedElementMorph`, `ZoomThrough`, and `CalmFade` all show severe double/triple-exposed text collisions mid-transition, `GlitchCut` is timid, and Drop 2 (K10) fails to clear Native Design cleanly within 200 ms. |
| 5 | **Composition & negative space** | **6.6** | Clean settled frames on K03/K04/K05/K08/K09/K11 and spotless 768p parity; docked hard for blank K01, K10 Constellation `Afterlight` colliding over Native Design bubbles on the left edge, K02 emoji crowding `neon`, and mid-transition overlaps (`morph`, `zoom`, `calm`). |
| 6 | **Rendering polish** | **8.2** | Crisp AA across all 6 sub-styles, clean CJK glyphs, smooth perimeter SDF glow, and 100% 1080p/768p parity; docked for messy gray pill morph overlay (`morph`), faint horizontal alpha bands (`glitch`), and faint ghost city watermark behind `neon` (K02). |
| 7 | **Variety over time** | **8.3** | All 6 core styles appear cleanly with zero consecutive repeats, matching every Bible S13 keyframe style assignment + SQL/YAML template contrast (K03/K08); docked for blank K01, duplicate centered Fisheye `Afterlight` frames (K05/K11), and static perimeter hue across all 12 frames. |
| 8 | **Reference fidelity** | **7.3** | Faithful section-weighted choreographer and 6-style roster; misses clean non-overlapping shared-element morph, clean ≤ 200 ms big Drop 2 (K10), visible LookProfile/palette interpolation per section, and K01 Constellation intro title. |
| 9 | **Beat/drop responsiveness** | **7.0** | Strong K04 Web build → K05 Fisheye Drop 1 arc; docked hard for **K10 Drop 2**, where a tiny ~7% left-corner Constellation `Afterlight` sits colliding over lingering Native Design chat bubbles instead of a clean, monumental big-style drop! |
| 10 | **Readability** | **6.8** | Crisp on settled K03/K04/K05/K07/K08/K09/K11; docked heavily for blank K01, ~2:1 dim `signal`/`home` (K02) and `tonight` (K06), double-`Afterlight` collision on K10, and unreadable text-on-text collisions in `morph`, `zoom`, and `calm`. |

- **Exact Average:** `(7.4 + 7.2 + 7.5 + 6.4 + 6.6 + 8.2 + 8.3 + 7.3 + 7.0 + 6.8) / 10` = **7.27 / 10.0** *(Gate: ≥ 9.0 — **FAIL**)*
- **Exact Minimum:** **6.4 / 10.0** *(Motion quality · Gate: ≥ 8.5 — **FAIL**)*
- **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS — **FAIL**)*

---

## Concrete P0 / P1 Action Items for Iteration 2

1. **[P0] Fix Transition Envelopes so Outgoing & Incoming Text NEVER Collide Mid-Transition (`morph`, `zoom`, `calm`, `glitch`, `K10`):**
   - **CalmFade / DepthPush / ZoomThrough:** Use a **clean non-overlapping dip envelope** — outgoing scales/blurs out to `α = 0` by `u = 0.42`, brief dark optical breath (`0.42..0.48`), incoming emerges cleanly from `u = 0.48..1.0`! Zero text-on-text double-exposure!
   - **SharedElementMorph:** Fade outgoing non-shared words out quickly (`0.0..0.28`), suppress the shared word in both outgoing and incoming slots while the single morphed hero word flies smoothly cleanly across `[0.12..0.82]` (no dark grey pill behind it, and NEVER 3 copies of `tonight`!), and bring incoming context in cleanly on `[0.55..1.0]`.
   - **GlitchCut (Drops):** Punch up with crisp 2–3 horizontal RGB-split slice bars + 1-frame flash, completing in **≤ 150 ms** so outgoing frames are 100% gone before Drop timestamps K05 (`45.2 s`) and K10 (`101.2 s`).

2. **[P0] Fix K01 Blank Intro & K10 Drop 2 Impact:**
   - **K01 (`4 s`, Constellation):** Render the Constellation intro title (`Afterlight (Showcase)` + subtle artist subline + sparse glowing dust/starlight) so K01 is a crisp, poster-worthy opening still rather than blank black!
   - **K10 (`101.2 s`, Drop 2):** Ensure Native Design is **100% cleared** before `101.2 s` (clean ≤ 150 ms GlitchCut / ZoomThrough!) AND ensure Drop 2 delivers a **big, bold 16–22% centered hero impact** (either boosted Constellation drop-flare hero scale or **Action Crime Thriller** / **Fisheye** slam — note Bible S13 explicitly allows `optionally Action Crime Thriller on drops` or bold Constellation/Fisheye, and making K10 a monumental drop + changing K11 away from duplicate Fisheye will skyrocket Variety and Drop Responsiveness!).

3. **[P0] Wire True Per-Section LookProfile & Perimeter Palette Re-Seeding:**
   - Stop locking all 12 frames into one static warm salmon-orange perimeter! Interpolate both `LookProfile` AND section perimeter/ambient hue smoothly per active style (`#FF9CB8` rose-starlight for Constellation, `#7A6BFF` indigo-violet for Codestyle, `#BFD0FF` cool silk-blue for Web, `#FFB27A` warm amber for Fisheye, `#7B93FF` periwinkle-violet for Native Design, `#FF2A2A` signal-red if Action Crime Thriller fires on a drop).

4. **[P1] Fix K02/K06 Visual Unsung Contrast & Emoji Spacing + Boost K07/K12 Constellation Presence:**
   - Lift unsung Visual words (`signal`, `home` K02; `tonight` K06) to ≥ 4.5:1 contrast, add clean horizontal kerning padding between icons and `neon` (K02), and avoid repeating identical yellow sun icons on consecutive words (K06).
   - Lift Constellation hero/star scale on K07 (Chorus hook) and ensure `Fade`/`slowly` on K12 (Outro) stay cleanly legible in grayscale and 160×90 thumbnails.
   - Verify all 4 transition verification stills (`morph`, `glitch`, `zoom`, `calm`) are captured at exact matching transition midpoints and show zero text-on-text collisions!
