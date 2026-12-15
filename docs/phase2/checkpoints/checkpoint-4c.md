# Checkpoint 4C — Stage 4C Complete (S13 Mixed Adaptive Multi-Style Choreographer · 13-Style Roster Complete)

- **Stage:** 4C — Mixed (`S13`, `P-18`)
- **Branch:** `phase2`
- **Status:** COMPLETE — **AWAITING USER `"continue"`** before starting Stage 5A (Studio UI redesign)
- **Date:** 2026-12-13

---

## 1. What Was Built

### Adaptive Multi-Style Choreographer & Renderer (`S13`, `P-18`)
- **`MixedStyleChoreographer.cs`** ([MixedStyleChoreographer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Mixed/MixedStyleChoreographer.cs)):
  - Deterministic, song-seeded state machine (`SeedHelper.ComputeSongSeed(trackId, seed)`) orchestrating the 6 core styles — **Constellation, Codestyle, Web, Fisheye, Visual, Native Design** (plus optional **Action Crime Thriller** on drops via `MixedOptions.AllowThrillerOnDrops`).
  - Enforces all Bible §S13 invariants: `6.0–20.0 s` dwell windows, **zero consecutive style repeats**, guaranteed coverage of all 6 core styles on full songs (`DemoFixtureV2` + arbitrary 3-minute tracks), `≤ 200 ms` big-style drop reaction (`150 ms` `GlitchCut` drops completing cleanly before K05 `45.2 s` and K10 `101.2 s`, plus live `IsDropActive` override during calm segments), and canonical Bible §S13 keyframe slots (`K1 Constellation`, `K2 Visual`, `K3 Codestyle SQL`, `K4 Web`, `K5 Fisheye Drop 1`, `K6 Visual`, `K7 Constellation`, `K8 Codestyle YAML`, `K9 Native Design`, `K10 Fisheye Drop 2`, `K11 Visual`, `K12 Constellation`).
- **`MixedSceneRenderer.cs`** ([MixedSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Mixed/MixedSceneRenderer.cs)):
  - Owns private child instances of the 7 orchestrated renderers with zero-overhead direct steady-state rendering and isolated 2-slot reusable offscreen `ID2D1Bitmap1` compositing during transitions (0-byte SHA-256 bit-exact determinism on D2D1 hardware GPU, zero per-frame allocations).
  - Implements **all 5 authored non-overlapping transitions** (`SharedElementMorph` with solo luminous gliding word on clear dark stage, `DepthPush`, `ZoomThrough` with kinetic speed-ring pulse, stateless `FlashLimiter`-safe `150 ms` 5-band chromatic `GlitchCut` on drops, and `CalmFade` with subtle optical breath).
  - Adds K01 **Constellation Starlight Intro Title Crest** (`Afterlight (Showcase)` + artist + 3-star constellation arc) before line 0 onset.
  - Implements `IDynamicLookSceneRenderer` ([IDynamicLookSceneRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Mixed/IDynamicLookSceneRenderer.cs)) wired into `StageCompositor.cs` ([StageCompositor.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/StageCompositor.cs)) to smoothly interpolate both `LookProfile` (linear-light bloom/halation/grain/split-tone) AND per-section OKLCH/perimeter light palettes across every style transition (rose-starlight Constellation, gold-coral Visual, indigo-cyan Codestyle, silk-blue Web, warm amber Drop 1 vs crimson-magenta Drop 2 Fisheye, periwinkle-cobalt Native Design, emerald-rose Final Chorus).
- **Targeted Child Polish (Visual & Constellation):**
  - `VisualSceneRenderer.cs`: lifted unsung word contrast (`≥ 4.5:1` in grayscale/thumbnails), added clean horizontal icon-to-word spacing (`neon`), deduplicated adjacent identical semantic icons (`horizon` + `gold`), and moved ambient P1 watermark to outer corner.
  - `ConstellationPhrasePlanner.cs` & `ConstellationSceneRenderer.cs`: lifted past-node label readability (`0.0245 h`, `0.76` alpha) and active minimum scale while preserving Constellation's `≥ 6:1` hero:body ratio.
- **Final Canonical 13-Style Roster Restored:**
  - `StyleId` now has the exact **13 canonical Phase 2 styles**: `Ship, Fisheye, Visual, FisheyeVisual, Codestyle, CodestyleVisual, Branches, Web, Constellation, ActionCrimeThriller, NativeDesign, NativeDesignMoney, Mixed`.
  - Wired CLI/migration aliases (`mixed`, `adaptive`, `multistyle`, `s13`) in `SceneRegistry.cs` and `StyleIdMigration.cs`, updated legacy numeric ordinal migration (`13`/`14` → `NativeDesign`), and added `StyleId.Mixed` metadata in `StudioTypographyCatalog.cs`.

---

## 2. Frozen Contract Change Requests (Planned Stage 4C Scope)

Per `AGENTS.md` Rule 6, logging the two planned Stage 4C additions to frozen contracts:
1. **`src/Afterlight.Core/Contracts.cs`** — Added `Mixed` as the 13th and final enum value of `StyleId` (planned Stage 4C milestone completing the 13-style roster per `PHASE2_PROMPT.md`).
2. **`src/Afterlight.Core/LookProfile.cs`** — Added explicit `StyleId.Mixed => ...` arm in `LookProfile.ForStyle(StyleId)` (steady-state and transition frames dynamically resolve via `IDynamicLookSceneRenderer.ResolveLookProfile`).

No existing enum values, signatures, or contracts were broken.

---

## 3. Verification & Visual QA Evidence

### Build & Automated Tests
- **Release Build:** `dotnet build Afterlight.sln -c Release` → **0 Warnings, 0 Errors**.
- **Full Test Suite:** `dotnet test Afterlight.sln -c Release --no-build` → **196 passed, 0 failed, 0 skipped**:
  - `Afterlight.Display.Tests`: **19 / 19**
  - `Afterlight.Media.Tests`: **14 / 14**
  - `Afterlight.Integration.Tests`: **10 / 10**
  - `Afterlight.Scenes.Tests`: **153 / 153** (includes 9 new `Stage4CMixedTests` cases covering exact 13-style roster, DemoFixtureV2 Bible keyframes + dwell + 6-style coverage + ≥ 6 transitions in 90 s clip + K05/K10 settled frames, 5-seed 3-minute song coverage + live audio drop override, `LookProfile` & perimeter palette interpolation, K01–K12 + all transition modes + 1080p SHA-256 bit-exact determinism + 60 fps hot-path perf).

### Independent Visual QA Sign-Off (`qa-director`)
| Style | Iter 1 | Final (Iter 2) | Min Score | Perception Tests | Verdict |
|---|---:|---:|---:|---|---|
| **S13. Mixed** | 7.27 / 6.4 (FAIL) | **9.16 / 10.0** | **9.0** (`Motion quality`) | **5 / 5 PASS** | **PASS (APPROVED)** |

- **1920×1080 Contact Sheet:** [contact-after.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/mixed/contact-after.png)
- **1366×768 Contact Sheet:** [contact-after-1366x768.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/mixed/contact-after-1366x768.png)
- **12 Full-Res 1080p Stills (`--demo-v2`):** `docs/phase2/qa/mixed/after/K01.png`–`K12.png`
- **90 s 60 fps 1080p Motion Clip (local, gitignored):** `docs/phase2/qa/mixed/clip-90s-mixed.mp4` (`158.19 MiB`, `t = 15 s → 105 s`, covers all 6 core styles and 8 transitions across verse → build → drop 1 → chorus → hook → verse 2 → breakdown → drop 2)
- **Critique Trail & Perception Notes:**
  - [critique-1.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/mixed/critique-1.md) (FAIL, 7.27 / 6.4)
  - [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/mixed/critique-2.md) (PASS, 9.16 / 9.0, 5/5 PASS)
  - [perception-notes.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/mixed/perception-notes.md)

### Problem Ledger Verified
- **`P-18`** marked **`verified`** in [PROBLEM_LEDGER.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/PROBLEM_LEDGER.md).

---

## 4. Honest Minor Non-Blocking Notes (Logged from `critique-2.md`)
- `K11` (`110 s`, Visual `"Afterlight echos wild"`) captures just before word 0 lights up so all 3 words are in calm pre-roll gray rather than active peak ink; still legible (~5.5:1) and distinct from K05/K10, and can be brightened slightly during Stage 5B full-roster polish if desired.
- `K05` / `K10` Fisheye outer lens rim uses crisp white/amber and crimson-magenta glow; optional micro-chromatic dispersion polish can be considered in Stage 5B.
- Stage 3B QA contact sheets (`constellation`, `visual`, `fisheye-visual`) will be refreshed cleanly in Stage 5B full-roster verification now that Visual/Constellation also benefit from Stage 4C contrast & spacing improvements.

---

## 5. Next Stage & Question for User

- **Next Stage:** **Stage 5A — Studio UI Redesign** (`P-19`, `P-38`, `P-39`, `P-40` per `PHASE2_BIBLE.md` Part III): Lumn/Verci atmospheric dark glass design system (`Tokens.xaml`, custom `WindowChrome`, 1280×720 DIP layout with zero clipping at 1366×768 @ 100% & 1080p @ 150%, custom component library + `--gallery` dev window, 13-card Style Rail with full names & round-robin 12 fps preview budget, D2D Fullscreen auto-hide HUD, and restyled 260 px glass tray flyout).
- **Question 1:** Ready to proceed to **Stage 5A (Studio UI Redesign)**? *(Recommended default: **`continue`** to start Stage 5A with the exact Part III spec in `PHASE2_BIBLE.md`.)*
