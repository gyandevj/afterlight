# Visual QA Critique — S12. Native Design Money (Iteration 1)

- **Style:** `S12. Native Design Money`
- **Iteration:** 1
- **Spec Reference:** `PHASE2_BIBLE.md` §B3 (LookProfile), §B4 (Typography), §S12 (Native Design Money)
- **Artifacts Inspected:**
  - `docs/phase2/qa/native-design-money/contact-after.png` (full-res 1920×1080 4×3 contact sheet, inspected at 1:1 row crops + derived grayscale & 160×90 thumbnail views) & `scratch/money-iter1.png`
  - Phase 1 baseline comparison: `scratch/money-before.png` (`docs/phase2/qa/native-design-money/contact-before.png`)
- **Motion Clip:** No fresh Phase 2 60 fps MP4 yet (`clip-K04-K06.mp4` is the Nov 29 Phase 1 baseline). Fresh K04→K06 MP4 required before final sign-off.
- **Verdict:** **FAIL** *(Huge leap over Phase 1 `before` with great tabular count-up totals and K11 sparkline, but severe split-screen black chasm, tiny lyric scale, dark ~2:1 unsung text contrast, and broken CJK avatars block all 5 perception tests)*
  - **Rubric Average:** **6.84 / 10.0** *(Gate: ≥ 9.0 — **FAIL**)*
  - **Rubric Minimum:** **5.6 / 10.0** — Composition & negative space *(Gate: ≥ 8.5 — **FAIL**)*
  - **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS — **FAIL**)*

---

## Art Director's Verdict

Iteration 1 transforms S12 from Phase 1's tiny gray wallet box (`money-before.png`) into a genuinely promising, original dark fintech lyric feed—with zero trademarks, crisp Space Grotesk tabular totals counting up live (`$0.00` → `$1,433.00`, even caught mid-roll at `$671.39` on K05 and `$1,215.31` on K10!), a sharp K06 payment sheet (`$21.50`), a genuinely exciting K11 expanded running-total sparkline (`$1,281.75`), and a clean K12 `SETTLED ✓` finish. **Yet the layout suffers from a fatal vertical split and miniature scale:** the running-total card is marooned at the top (`y = 6%–17%`) while the narrow ~36%-wide payment feed huddles way down at the bottom (`y = 60%–87%`), carving a massive **40%-tall empty black chasm** straight across the middle of nearly every frame. Because the feed is only ~36% wide, every song lyric memo shrinks to ~1.5% height—**completely illegible at 160×90 thumbnail scale and unreadable at 3 meters**—and unsung words inside active L0 cards drop to ~2:1 dark-gray-on-dark-green so they vanish completely in grayscale (`signal home`, `falls`, `forever`, `rising`, `night` disappear!). Add crushed/broken 14 px Japanese avatar circles (K09/K10), missing optical depth blur on L1–L3, and a warm salmon-red perimeter light clashing with the `#2FE07A` emerald UI, and S12 clearly needs a bold Iteration 2 layout & scale upgrade before it can approach the 9.0/8.5 gate.

---

## Five Perception Tests

| Test | Verdict | Frame Evidence |
|---|---|---|
| **1. Squint Test** | **FAIL** | K02–K05, K07–K10, and K12 split into **two disconnected horizontal bars** separated by a massive ~40%-tall empty black chasm between the top total card (`y=6%–17%`) and bottom feed (`y=60%–87%`); K11 also has a 45% black void above its 2 bottom rows. |
| **2. Grayscale Test** | **FAIL** | In `grayscale.png`, unsung lyric words inside active L0 cards (`signal home` K02, `wide above the harbor...` K03, `us closer now` K04, `falls` K05, `forever` K07, `rising` K10, `night` K12) vanish into the `#101412` card (~2:1 contrast), and `"You paid..."` / `"Paid ✓"` micro-badges disappear. |
| **3. Thumbnail Test (160×90)** | **FAIL** | While the top dollar totals (`$120.75` .. `$1,433.00`, especially K11 `$1,281.75`) remain legible at 160×90, **the song lyrics inside the payment cards are completely illegible across ALL 12 tiles** due to narrow ~36% column width and ~1.5% lyric font height. |
| **4. Freeze-Frame Test** | **FAIL** | K11's expanded sparkline card has strong poster bones, but K01 (tiny lonely `$0.00` box in 92% black void), K06 (small floating modal over unblurred raw rows), and the split-screen black chasm + narrow miniature feed on K02–K05/K07–K10/K12 fall well short of poster quality. |
| **5. Three-Meter Test** | **FAIL** | Dollar totals read quickly, **but the actual lyrics fail 0.3 s readability at 3 meters** due to tiny ~1.5% memo height and ~2:1 dark-on-dark unsung text contrast on K02–K05, K07, K10, and K12. |

---

## Harsh, Specific Criticisms (8 Findings)

1. **[P0] Massive 40%-tall empty black chasm between top running total and narrow ~36%-wide bottom feed destroys composition and shrinks lyrics to ~1.5% height (K02–K05, K07–K12).**
   The running-total card is pinned at `y = 6%–17%` while the payment feed sits cramped down at `y = 60%–87%` in a narrow ~36%-wide column. This leaves a gaping black void across the center of every single frame (especially K02 and K11 where only 2 rows sit at the bottom!) and forces lyric memos down to ~1.5% display height—making lyrics unreadable at thumbnail and 3-meter viewing distances. **Fix:** Widen the unified payment stage to **~56–62% width**, pull the running-total header and stacked feed together into one cohesive centered vertical column (only ~3–5% breathing gap between header and stack!), and increase L0 lyric memo text by **~1.7–2.0×** (~3.0–3.5% height).

2. **[P0] Unsung lyric words inside active L0 payment rows drop to ~2:1 contrast and vanish in grayscale (K02, K03, K04, K05, K07, K10, K12).**
   Look at `contact-after.png` K02 (`signal home`), K03 (`wide above the harbor we remember every promise burning bright`), K04 (`us closer now`), K05 (`falls`), K07 (`forever`), K10 (`rising`), and K12 (`night`): the unsung portion of the active row is rendered in dark muted `#3E4843` on `#101412` card fill—so dark that it completely disappears in `grayscale.png` and `thumb_160x90.png`! Lift unsung active-card lyric text to crisp `#96ADA0` (≥ 5.5:1 contrast on `#101412`) while sung words glow bold `#F5F7F6` with subtle emerald active-word accent.

3. **[P1] Crushed/broken 14 px avatar circles on Japanese lyrics + mechanical 2-letter stop-word initials (`WH`, `EV`, `FA`) instead of rich avatars/emoji (K02–K12, especially K09–K10).**
   Bible S12 calls for **"avatar/emoji"**. Right now every row uses a tiny ~14 px circle filled with the first two letters of the lyric line (`ST`, `WE`, `BR`, `WH`, `HO`, `EV`, `AF`, `FA`)—and on the Japanese lyric line `夜明けの星が揺れている` in **K09 and K10**, the purple avatar circle renders **crushed, illegible miniature CJK glyphs**! Replace tiny 2-letter stop-word initials with larger (~34–42 px at 1080p), crisp original vector icons/emoji badges (from the bundled icon dictionary: sparkle, moon, bolt, note, heart, pin, wave, star) tinted in restrained emerald/teal/mint-slate tones.

4. **[P1] K01 (`4 s`) intro card is tiny in 92% void, and K06 (`52 s`) payment sheet floats small over unblurred raw rows (K01, K06).**
   - **K01 (`4 s`)**: `$0.00` card takes up only ~8% of the screen in pitch black emptiness. Scale it up to a confident ~50%-wide centered fintech launch card with bold Space Grotesk `$0.00`, live status pulse dot, and crisp readable subtitle.
   - **K06 (`52 s`)**: `AFTERLIGHT CASH · INSTANT` (`$21.50`) floats as a small ~22%-wide box over unblurred dimmed feed rows (`Afterlight falls`, `Spin the horizon into gold tonight`) with microscopic ~7 px memo text. Expand K06 into a commanding **~46%-wide bottom/center payment sheet** over a blurred dark scrim with larger green card art, crisp readable lyric memo, face-scan pulse ring, and bold animated ✓ `"Done · Payment Sent"`.

5. **[P1] Missing true optical depth blur (2/5/10 px) on L1–L3 stacked rows (K03–K05, K07–K10, K12).**
   Bible S12 explicitly requires *"Same depth model"* as S11 (`L1 scale .94, blur 2 px, α .7 · L2 scale .88, blur 5 px, α .4 · L3 scale .80, blur 10 px, α .2`). While scale and alpha falloff work cleanly, L1–L3 currently have **zero Gaussian blur**, making the stack feel flatter than its potential 3D depth.

6. **[P1] Warm salmon-orange perimeter light clashes slightly with S12's mint-emerald `#2FE07A` Money palette (K01–K12, especially K05/K10 drops).**
   Across all 12 frames—and sharpest on Drops K05 & K10—the bright salmon-orange/red perimeter edge clashes noticeably against the emerald `#2FE07A` fintech UI (`$224.25` / `$123.75`). Harmonizing S12's scene ambient glow (or steering S12's perimeter accent tint smoothly toward emerald/mint-white) will dramatically improve Color Harmony.

7. **[P1] Monotony across 9 of 12 frames + subdued drop energy on K05/K10 and silent `$1,000.00` milestone on K08 (K02–K05, K07–K10, K12).**
   K06 (sheet), K11 (large `$1,281.75` sparkline), and K12 (`SETTLED ✓`) provide great anchors, **but** K02–K05 and K07–K10 repeat the exact same static narrow feed silhouette. On Drops **K05** and **K10**, add a genuine spring scale punch (+10–14%) on the active row, a glowing green pulse/micro-sparkline surge on the running-total header, and celebrate the **$1,000.00 milestone** on K08 (plus a richer `ALL SETTLED` receipt summary card on K12)!

8. **[P2] Microscopic `"You paid Afterlight Ensemble"` & `"Paid ✓"` micro-labels (~7 px) + no fresh Phase 2 60 fps MP4 yet.**
   Scaling the feed stage up by ~1.6× will restore crisp legibility to `"You paid Afterlight Ensemble"`, timestamps, and the green `✓` badge. Also render a fresh 30 s 60 fps K04→K06 MP4 (current MP4 is Nov 29 Phase 1) to verify count-up odometer fluidity, green ✓ micro-animation, and K06 sheet spring physics directly.

---

## 10-Point Rubric Scores

| # | Dimension | Score | Frame Citations & Rationale |
|---|---|---:|---|
| 1 | **Typographic hierarchy & size variation** | **6.6** | Crisp Space Grotesk tabular totals + bold K11 `$1,281.75` hero expansion; docked hard for tiny ~1.5% lyric memo height, ~2:1 dark-on-dark unsung text contrast (K02–K05, K07, K10, K12), and microscopic ~7 px sub-labels. |
| 2 | **Color harmony & palette** | **7.4** | Clean `#000000` / `#2FE07A` / `#F5F7F6` / `#101412` restraint with crisp green active borders and sparkline; docked for warm salmon-orange perimeter clashing against emerald green (especially K05/K10) and overly dark `#3E4843` unsung ink. |
| 3 | **Depth & layering** | **6.8** | Clean 4-row Z-depth scale/alpha stepping on K03–K05/K07–K10/K12 and subtle green drop aura; docked for missing actual 2/5/10 px optical blur on L1–L3, unblurred raw rows peeking behind K06 sheet, and 75–85% empty canvas. |
| 4 | **Motion quality** | **7.2** | *(Stills only; fresh Phase 2 MP4 pending.)* Mid-roll odometer totals on K05 (`$671.39`) and K10 (`$1,215.31`) prove live smooth count-up animation, alongside K11 sparkline & K06 ✓; needs stronger drop spring punch and verified 60 fps MP4. |
| 5 | **Composition & negative space** | **5.6** | Severe 40%-tall empty black chasm splitting the top total card (`y=6%–17%`) from the narrow ~36%-wide bottom feed (`y=60%–87%`) across K02–K05 and K07–K12; K01 tiny in 92% void; K06 small mid-screen modal. |
| 6 | **Rendering polish** | **7.6** | Clean rounded cards, sharp tabular Space Grotesk figures, crisp K11 sparkline AA, clean green ✓ on K06; docked for crushed/broken 14 px Japanese avatar glyphs (K09/K10), mechanical 2-letter avatars (`WH`, `EV`, `FA`), and tiny ~7 px metadata. |
| 7 | **Variety over time** | **7.0** | Strong anchor variety on K06 (payment sheet), K11 (large `$1,281.75` sparkline), and K12 (`SETTLED ✓`); docked because 9/12 frames repeat the identical narrow bottom-stack silhouette with silent `$1,000` milestone (K08) and modest section contrast. |
| 8 | **Reference fidelity** | **7.4** | Hits nearly all Bible S12 functional deliverables (Space Grotesk amounts, `"You paid Artist"`, hash amounts, lyric memo lighting, green ✓, counting total, K03 stacked rows, K06 sheet, K11 large total, zero trademarks); misses L1–L3 depth blur, rich icon/emoji avatars, and commanding stage scale. |
| 9 | **Beat/drop responsiveness** | **6.8** | Clever green amount spike (`$224.25` K05, `$123.75` K10) + green radial glow + rolling odometer total, but active row scale and running-total header lack unmistakable drop punch. |
| 10 | **Readability** | **6.0** | Dollar totals read crisply, **but song lyrics fail 160×90 thumbnail and 3-meter readability** due to tiny ~1.5% memo height and ~2:1 dark-on-dark unsung text across K02–K05, K07, K10, and K12. |

- **Exact Average:** `(6.6 + 7.4 + 6.8 + 7.2 + 5.6 + 7.6 + 7.0 + 7.4 + 6.8 + 6.0) / 10` = **6.84 / 10.0** *(Gate: ≥ 9.0 — **FAIL**)*
- **Exact Minimum:** **5.6 / 10.0** *(Composition & negative space · Gate: ≥ 8.5 — **FAIL**)*
- **Perception Tests:** **0 / 5 PASS** *(Gate: 5 / 5 PASS — **FAIL**)*

---

## Top Actionable Fixes for Iteration 2 (Priority Order)

1. **[P0] Eliminate the 40% Vertical Chasm — Unify & Scale Up the Money Feed Stage (~56–62% Width, ~1.8× Lyric Size):**
   - Bring the running-total header and depth-stacked payment feed together into one cohesive centered column (`y ≈ 12%–88%`, ~56–62% width, tight ~4% gap between header and stack) so K02–K12 feel like a commanding full-stage fintech showcase—not two tiny separated bars!
   - Boost active L0 lyric memo text to **~3.0–3.5% display height** and scale up `"You paid Afterlight Ensemble"` + `"Paid ✓"` so lyrics and badges read cleanly at 160×90 and 3 meters. Scale up K01's `$0.00` launch card to ~50% width.
2. **[P0] Fix Unsung Lyric Contrast (`≥ 5.5:1`) & Replace Crushed 2-Letter Avatars with Crisp Vector Icons/Emoji:**
   - Lift unsung lyric words inside active L0 cards from dark `#3E4843` (~2:1) to crisp **`#96ADA0` / `#A2B8AC`** (≥ 5.5:1 on `#101412`) while sung words shine bright `#F5F7F6`.
   - Replace tiny 14 px 2-letter initials (and the broken CJK avatar circles on K09/K10!) with larger **34–42 px crisp vector icon/emoji badges** (note, sparkle, star, bolt, moon, heart, pin, wave).
3. **[P1] Upgrade K06 Payment Sheet, Add True L1–L3 Depth Blur (2/5/10 px), and Harmonize Emerald Ambient/Drop Energy:**
   - Expand K06 (`AFTERLIGHT CASH · INSTANT`) into a generous ~46%-wide bottom/center payment sheet over a blurred dark scrim with larger card artwork, readable memo, and face-scan pulse ring.
   - Add genuine optical blur on recessed L1–L3 rows (2/5/10 px) + subtle parallax tilt.
   - Give Drops **K05 & K10** a noticeable active-row scale punch (+12%) + glowing green running-total header pulse, add a subtle celebratory highlight on K08's `$1,000.00` milestone + richer K12 `ALL SETTLED` summary card, and harmonize S12's ambient perimeter/glow accent toward emerald-mint (avoiding harsh orange/green clash).
4. **[P1] Render Fresh Phase 2 60 fps K04→K06 MP4** (and 1366×768 contact sheet) to verify tabular count-up smoothness, ✓ micro-animation, and K06 sheet spring physics directly.
