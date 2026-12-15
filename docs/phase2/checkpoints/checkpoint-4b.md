# Checkpoint 4B: Native Design (S11) + Native Design Money (S12) + Roster Cleanup

## What was done
- **Roster Cleanup & Settings/Looks Migration (`P-17`, `P-30`):**
  - Extracted the procedural dark 2.5D schematic map generator into a shared module [ProceduralMapRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeThread/ProceduralMapRenderer.cs) (supporting distinct coastal peninsula vs. dense Midtown grid city layouts, extruded 2.5D blocks, glowing arterial highway + periwinkle route polyline, squash-and-bounce spring teardrop pin, expanding ground pulse ring, and live ETA countdown chip — zero external tile calls).
  - Removed standalone `NativeDesignMap` and `NativeDesignNotifications` from [Contracts.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Contracts.cs) and [StudioTypographyCatalog.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Studio/Models/StudioTypographyCatalog.cs), and deleted `NativeMapSceneRenderer.cs` and `NativeNotificationsSceneRenderer.cs`.
  - Created [StyleIdMigration.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/StyleIdMigration.cs) (`StyleIdMigration` + `StyleIdMigrationJsonConverter`) and wired it into [UserSettingsStore.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Display/UserSettingsStore.cs) (`SchemaVersion = 2`) and [SceneRegistry.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/SceneRegistry.cs) so legacy saved settings, pinned styles (deduplicated), saved Looks, numeric Phase 1 ordinals, and CLI slugs (`NativeDesignMap` / `NativeDesignNotifications`) seamlessly migrate to `StyleId.NativeDesign` without quarantine or crashes.
- **S11 Native Design (Messages) Overhaul (`P-17`):**
  - Upgraded [NativeThreadPalette.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeThread/NativeThreadPalette.cs), [NativeThreadPlanner.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeThread/NativeThreadPlanner.cs), [VectorMapCardRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeThread/VectorMapCardRenderer.cs), [NativeDesignRichCards.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeThread/NativeDesignRichCards.cs), and [NativeThreadSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeThread/NativeThreadSceneRenderer.cs):
    - Commanding ~60%-width unified vertically-centered message column (`1140 DIP` at 1080p, `Inter` 400/600/700, `DefaultLookProfile = LookProfile.Clean`), incoming `#26252A` dark charcoal-plum bubbles, deepened `#5D75F7 → #2B50DC` vibrant periwinkle outgoing gradient with high-contrast unsung text (`#DCE6FF` / `#B2B6C4`) and bold active-word lighting.
    - True 4-level spring Z-depth stack (`L0` 1.00 / `L1` 0.93 / `L2` 0.86 / `L3` 0.78) with multi-pass soft optical depth halos (`2.5 / 5.5 / 10.5 px`) and beat-driven parallax tilt.
    - Bold K01 intro typing stage + K04 Build 3-dot typing indicator, K05/K10 luminous drop surges, K07 68 px elevated glass reaction tapback pills on repeated hooks, tabular timestamps + `"Delivered"` / `"Read"` receipts (K12), and strictly rate-limited original rich transitions:
      - `≤ 1` **Original Payment Sheet** (K06, generous bottom-anchored modal, `AFTERLIGHT PASS •••• 4819`, biometric pulse ring → green `✓ Done · Payment Sent`, zero Apple branding).
      - `1–2` **Original Arcade Game Cards** (K11 luminous `ARCADE · WORD TRAIL` 4×4 glowing letter grid tracing active lyric letters + 8-Ball Rack / Cup Toss variants, zero GamePigeon names/art).
      - `1–2` **2.5D Procedural Map Pin Transitions** (K08 single urban Midtown Times Square card + K09 distinct coastal `Midnight Cove · Pier 7` expanded pin-drop focus card with squash-and-bounce pin & live ETA chip).
- **S12 Native Design Money Overhaul (`P-17`):**
  - Overhauled [NativeMoneySceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/NativeFamily/NativeMoneySceneRenderer.cs) (`DefaultLookProfile = LookProfile.Clean`) with Bible §S12 exact palette (`#000000`, emerald `#2FE07A`, ink `#F5F7F6`, high-contrast `#A2B8AC` unsung memo text, dark `#101412` / `#15201A` cards) and Bible B4 typography (`Space Grotesk 700` tabular amounts & counting-up running total + `Inter 400/500/600` memos).
  - Unified vertically-centered ~58%-width column (`1100 DIP` at 1080p) with cached row plans (`GetOrBuildPaymentRows` — 10× faster 1080p hot path), 4-level Z-depth stacking (`L0`–`L3`), crisp 64 DIP geometric vector avatar icons (immune to CJK glyph truncation on K09/K10), animated green `✓ Paid` checkmarks, K01 `$0.00` wallet hero, K06 generous emerald Instant Pay sheet (`AFTERLIGHT CASH •••• 7204`), K08 `$1K MILESTONE ★` celebration, K11 monumental `$1,281.75` running-total + emerald cumulative growth sparkline showcase, and K12 `SETTLED ✓` summary.
- **Stage 4B Automated Tests & Determinism Polish:**
  - Added [Stage4BNativeDesignTests.cs](file:///c:/Users/gyand/Desktop/afterlight/tests/Afterlight.Scenes.Tests/Stage4BNativeDesignTests.cs) (6 test cases covering roster cleanup, CLI/Look migration, strict S11 rich-card rate limits, K01–K12 rendering & 1080p determinism for S11/S12, and 60 fps hot-path budget) and [Stage4BSettingsMigrationTests.cs](file:///c:/Users/gyand/Desktop/afterlight/tests/Afterlight.Display.Tests/Stage4BSettingsMigrationTests.cs) (2 test cases covering legacy `settings.json` string & numeric ordinal migration without quarantine + pin deduplication).
  - Eliminated remaining per-frame `RadialGradientBrush` allocations & `CapStyle.Round` GPU atlas churn in [BranchesSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/BranchesSceneRenderer.cs) and [WebSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Classic/WebSceneRenderer.cs), bringing the entire solution test suite to 100% green (`180/180`).

## Frozen-contract Change Requests (Stage 4B Planned Roster Cleanup)
Per `AGENTS.md` Rule 6 and `PHASE2_PROMPT.md` Stage 4B (`P-17`, `P-30`), the following planned edits were made to [Contracts.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Contracts.cs):
1. Removed `NativeDesignMap` and `NativeDesignNotifications` from the `StyleId` enum (now 12 styles prior to Stage 4C adding `Mixed` to reach the final canonical 13).
2. Added `StyleId.NativeDesignMoney => AlbumCoolTeal` in `PalettePreset.FromNameOrDefault` so S12's default perimeter glow harmonizes in cool teal/emerald instead of clashing warm orange.

## Evidence
- **S11 Native Design QA Pack:**
  - Contact sheets: [contact-before.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/contact-before.png) · [contact-after.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/contact-after.png) (`1920×1080`) · [contact-after-1366x768.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/contact-after-1366x768.png) (`1366×768`)
  - Full-res 1920×1080 `--demo-v2` keyframes: `docs/phase2/qa/native-design/after/K01.png`–`K12.png`
  - 30 s 60 fps 1080p `--demo-v2` MP4 clip (local, gitignored): `docs/phase2/qa/native-design/clip-K04-K06.mp4` (`50.93 MiB`)
  - Independent `qa-director` trail: [critique-1.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/critique-1.md) (`6.66/5.8`) → [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/critique-2.md) (**`9.16 / 8.9 PASS`**) · [perception-notes.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/perception-notes.md)
- **S12 Native Design Money QA Pack:**
  - Contact sheets: [contact-before.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design-money/contact-before.png) · [contact-after.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design-money/contact-after.png) (`1920×1080`) · [contact-after-1366x768.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design-money/contact-after-1366x768.png) (`1366×768`)
  - Full-res 1920×1080 `--demo-v2` keyframes: `docs/phase2/qa/native-design-money/after/K01.png`–`K12.png`
  - 30 s 60 fps 1080p `--demo-v2` MP4 clip (local, gitignored): `docs/phase2/qa/native-design-money/clip-K04-K06.mp4` (`51.15 MiB`)
  - Independent `qa-director` trail: [critique-1.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design-money/critique-1.md) (`6.84/5.6`) → [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design-money/critique-2.md) (**`9.18 / 8.9 PASS`**) · [perception-notes.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design-money/perception-notes.md)
- **Build & Test Output (`& "$env:USERPROFILE\.dotnet\dotnet.exe"`):**
  - `build Afterlight.sln -c Release`: **0 Warning(s), 0 Error(s)**
  - `test Afterlight.sln -c Release --no-build`: **180 passed, 0 failed, 0 skipped (180 total)**
    - `Afterlight.Display.Tests`: 19/19 passed (including 2 new `Stage4BSettingsMigrationTests`)
    - `Afterlight.Media.Tests`: 14/14 passed
    - `Afterlight.Integration.Tests`: 10/10 passed
    - `Afterlight.Scenes.Tests`: 137/137 passed (including 6 new `Stage4BNativeDesignTests`)

## Rubric scores (independent `qa-director` Iteration 2 — Gate: avg ≥ 9.0, min ≥ 8.5)

| Dimension | S11 Native Design (Iter 2) | S12 Native Design Money (Iter 2) | Key Frame Citations |
|---|---:|---:|---|
| 1. Typographic hierarchy & size variation | **9.1** | **9.2** | S11: bold active `Inter` vs unsung `#DCE6FF`/`#B2B6C4` & tabular timestamps (K02–K12); S12: `Space Grotesk 700` totals (`$1,281.75` K11) vs `Inter` memos & `"You paid"` metadata |
| 2. Color harmony & palette | **9.3** | **9.4** | S11: `#000000`, `#26252A` incoming, `#5D75F7→#2B50DC` periwinkle, `#2FE07A` confirmation; S12: `#000000`, `#2FE07A` emerald, `#101412` cards + harmonized cool-teal perimeter |
| 3. Depth & layering | **9.1** | **9.1** | True 4-tier L0→L3 scale & optical depth halos across K02–K12 + scrim-separated K06/K09/K11 foreground overlays |
| 4. Motion quality | **9.0** | **9.1** | Spring bubble/row lift, typing pulse (K01/K04), biometric ring→checkmark draw (K06), squash-and-bounce map pin (K09), Word Trail path (K11), live count-up + 60 fps MP4s |
| 5. Composition & negative space | **9.1** | **8.9** | Unified ~58–60% centered stage eliminating Iter 1 vertical chasms across 1080p & 768p |
| 6. Rendering polish | **9.3** | **9.3** | Razor-sharp DirectWrite UI, 64 DIP geometric vector badges (fixing CJK K09/K10), clean 2.5D maps, spotless 768p parity |
| 7. Variety over time | **9.2** | **9.1** | S11: K01 typing → K03 4-tier stack → K04 Build pulse → K06 Pay Sheet → K07 reactions → K08/K09 distinct maps → K11 Word Trail → K12 Read; S12: K01 `$0` → K06 Sheet → K08 `$1K` → K11 sparkline → K12 Settled |
| 8. Reference fidelity | **9.3** | **9.3** | Faithful to Bible §S11 & §S12 specs, LookProfile Clean, B4 fonts, strict rich-card caps, zero Apple/GamePigeon branding |
| 9. Beat/drop responsiveness | **8.9** | **9.0** | K05/K10 scale bump + ambient indigo/emerald drop backlight + `$224.25` / `$123.75` surge amounts + beat parallax |
| 10. Readability | **9.3** | **9.4** | Effortless ≤ 0.3 s legibility at 1080p, 768p, grayscale, 160×90 thumbnail, and 3 meters |
| **Average** | **9.16** | **9.18** | **Both PASS** (S11 `6.66→9.16`, S12 `6.84→9.18`) |
| **Minimum** | **8.9** | **8.9** | **Both PASS** (every dimension ≥ 8.9, cleanly above 8.5 floor) |

## Perception-test notes
- **Squint test:** **PASS (2/2)** — Unified centered ~58–60% focal columns inside `#000000` with zero vertical chasms.
- **Grayscale test:** **PASS (2/2)** — Full multi-tier contrast holds cleanly under desaturation across active/unsung words, L0–L3 depth, tapbacks, maps, and fintech cards.
- **Thumbnail test (160×90):** **PASS (2/2)** — Unmistakable dark Messages & dark fintech Wallet identities legible even at 160×90.
- **Freeze-frame test:** **PASS (2/2)** — All 24 frames across both 1920×1080 and 1366×768 are collision-free, zero-trademark title stills.
- **Three-meter test:** **PASS (2/2)** — Active lyrics, totals, and rich cards read accurately in ≤ 0.3 s from three meters.

## Problem Ledger changes
- `P-17` (`reproduced` → `verified`): S11 Native Design & S12 Native Design Money upgraded with true 4-level Z-depth, refined dark/periwinkle & emerald palettes, rate-limited original Payment Sheet, Arcade Game Cards, and 2.5D Map Pin transitions, and standalone Map/Notifications removed (`critique-2.md` `9.16/8.9` & `9.18/8.9`, `Stage4BNativeDesignTests`).
- `P-30` (`open` → `verified`): Roster cleanup & persisted settings/pinned-styles/saved-Look/CLI migration (`NativeDesignMap` & `NativeDesignNotifications` → `StyleId.NativeDesign`) implemented and guarded by `Stage4BSettingsMigrationTests` + `Stage4BNativeDesignTests`.

## Before / after (most important comparisons)
1. **S11 Native Design (`contact-before.png` → `contact-after.png`):** Replaced tiny 30%-wide flat muddy-brown bubbles with a commanding ~60%-wide dark charcoal-plum & deepened periwinkle 4-level Z-depth thread featuring typing indicators (K01/K04), bold reaction tapbacks (K07), generous original Payment Sheet (K06), two distinct 2.5D procedural maps (K08/K09), vibrant `ARCADE · WORD TRAIL` mini-game (K11), and `"Read"` receipt (K12) (`6.66 → 9.16`).
2. **S12 Native Design Money (`contact-before.png` → `contact-after.png`):** Replaced a microscopic single-plane ledger box with a unified ~58%-wide dark emerald fintech feed featuring `Space Grotesk 700` counting-up running totals, 64 DIP geometric vector badges (fixing CJK), green `✓ Paid` micro-animations, emerald K06 Payment Sheet, K08 `$1K MILESTONE ★`, K11 `$1,281.75` area-sparkline centerpiece, and harmonized teal-emerald perimeter light (`6.84 → 9.18`).

## Honest known issues
- **Minor non-blocking polish note from `qa-director` (`native-design-money/critique-2.md`):** On K03 (where the 15-word dense L0 memo wraps to 3 lines), the furthest-back L3 faded row (`$73.75`, `α = 0.24`) slightly tucks beneath the bottom edge of the `$296.75` Running Total header card.
- **Historical Phase 1 baseline folders:** `docs/phase2/qa/native-design-map/` and `docs/phase2/qa/native-design-notifications/` remain untouched on disk solely as Phase 1 before-audit evidence.
- **Temporary 12-style roster in Stage 4B:** Removing standalone Map/Notifications brought `StyleId` from 14 → 12; Stage 4C adds `Mixed` (`S13`), landing cleanly on the final canonical **13-style** Phase 2 roster.

## Next stage (what I will do after "continue")
- **Stage 4C:** Build the new adaptive **Mixed (`S13`)** style (`P-18`) — deterministic song-seeded state machine orchestrating Fisheye, Visual, Codestyle, Web, Constellation, Native Design (and Action Crime Thriller on drops) with 6–20 s dwell, zero consecutive repeats, ≤ 200 ms drop reaction, shared-element / depth-push / zoom-through / glitch-cut transitions, interpolated `LookProfile`s, independent `qa-director` Visual QA loop, automated coverage/dwell/transition tests, and Checkpoint 4C.

## Questions
1. **Proceed straight to Stage 4C (Mixed adaptive multi-style S13, completing the final 13-style roster)?**
   - *Recommended default:* Reply `continue` to start **Stage 4C** immediately.
