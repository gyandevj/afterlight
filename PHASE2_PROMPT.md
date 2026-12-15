# AFTERLIGHT: PHASE 2 MASTER PROMPT ("Make It the Best-Looking Lyric App Ever Built")
### Cinematic visuals · a perimeter light that truly orbits · real drop sync · fullscreen fix · low-RAM tray · 13 flagship styles · a Lumn/Verci-grade Studio · GitHub release

> **HOW TO USE (not part of the prompt):**
> 1. Save **both** files in the repo root: `PHASE2_PROMPT.md` (this file: process, quality gates, stages) and `PHASE2_BIBLE.md` (art direction, all 13 style specs, the Studio design system). The agent must read both completely.
> 2. In Antigravity use **Planning mode with review/approval ON**. Run a **single agent** for Stages 0–3A. After 3A is approved, you may use **/swarm** for Stages 3B–4B (Section 6 tells the agent how). Return to a single agent for 4C onward. Skip Teamwork.
> 3. Kickoff message: **"Read PHASE2_PROMPT.md and PHASE2_BIBLE.md completely. Follow Section 0 exactly. Begin with Stage 0 only, then stop at the checkpoint."**
> 4. After every checkpoint, open the contact sheets and MP4s yourself, then reply **"continue"** or give feedback.
> 5. **More problems?** Send a message starting with `NEW PROBLEMS:` (or paste into Section 2.4). The agent must ledger, reproduce, fix, test and report each one with the same rigor.

---

## 0. OPERATING PROTOCOL (read first, obey always)

You are a senior Windows graphics engineer **and** a film-title motion designer, working as one person. Phase 1 of Afterlight shipped with serious problems (Section 2). Phase 2 fixes every one of them and raises the product to a **> 9 / 10** visual and technical standard that I can verify myself. The look is defined in `PHASE2_BIBLE.md`; the process is defined here.

### 0.1 Stage-gated delivery
Work proceeds through the stages in Section 5. **After every stage and every sub-stage marked CHECKPOINT you must stop and wait for me to reply "continue".** Before stopping you MUST:
1. Build in Release, run **all** tests, launch the app for real.
2. Produce the **evidence pack** (Section 3.4) for that stage.
3. Run the **Visual QA Loop** (Section 3.2) on every style or surface you touched, and fix what it finds *before* reporting.
4. Write a **Checkpoint Report** (Appendix C), commit to the `phase2` branch with conventional commits, push, and **stop**.

### 0.2 Anti-stub, anti-hand-wave rules
- No placeholder visuals, no "TODO later", no disabled controls, no fake data presented as real, no silently skipped features.
- **Never claim something works unless you ran it and looked at the output.** "It compiles" is not "it looks right."
- If something cannot reach the quality bar, say so plainly with evidence and propose the closest alternative. Never hide it.
- **Repro-first for bugs:** reproduce, capture evidence (logs, dump, blocked-thread stacks, memory numbers), **confirm the true root cause**, fix that, add a regression test. Causes named in this document are *hypotheses*.

### 0.3 Decisions and questions
No blocking questions mid-stage. Decide, record in `docs/phase2/DECISIONS.md`, move on. Questions go only in the Checkpoint Report (max 3, each with a recommended default).

### 0.4 Be a ruthless art director about your own work
You are bad at judging your own visuals by default. The Visual QA Loop exists to correct that. You must **open the rendered PNGs and actually look at them**, compare side by side with `references/`, write the harshest honest critique you can, and iterate. Phase 1 failed largely because this step was skipped.

### 0.5 Don't break what works
Preserve and regression-test: Studio fit at **1366×768 @ 100 %** and **1920×1080 @ 150 %**; one-screen click-through auto-routing; three-screen independent routing; 3 → 1 → 3 docking; the existing `--render-frame` / `--render-video` CLI; `scripts/build-release.ps1`; `THIRD_PARTY_NOTICES.md`.

### 0.6 Originality and licensing
Take *inspiration* from iMessage-style UI, mini-game cards, Verci, Lumn and film titles, but **do not copy trademarks, logos, brand names or proprietary artwork** (no Apple logo or "Apple Pay" mark, no GamePigeon name/art, no Apple emoji images). Use only open-licensed fonts/assets (OFL, MIT, Apache). Log every bundled asset and license in `THIRD_PARTY_NOTICES.md`. Never bundle copyrighted lyrics: the demo song's lyrics are written by you.

### 0.7 Code quality
Strict nullable/analyzers on, small modules, no dead code, no per-frame allocations in render paths, unit tests for all pure logic, conventional commits, a per-stage entry in `docs/CHANGELOG.md`.

---

## 1. CONTEXT: WHAT EXISTS (verify against the real repo first)

- **Product:** Afterlight, a Windows desktop lyric + ambient-light experience. Repo: `https://github.com/gyandevj/afterlight` (remote set in Stage 0).
- **Stack (verify):** .NET; WPF Studio (`src/Afterlight.Studio/**`); Direct2D / DirectWrite / DXGI / DirectComposition rendering core (Vortice-style bindings: `ID3D11Multithread`, `BitmapProperties1`, `SwapChainDescription1`, `DrawTextOptions`); WASAPI loopback analyzer; scene renderers under `src/Afterlight.Rendering/Scenes/**`; tests `Afterlight.Scenes.Tests` and `Afterlight.Integration.Tests`; packaging `scripts/build-release.ps1` → `dist\Afterlight-Portable-win-x64.zip`.
- **Files named in the plan (confirm real paths):** `StageOutputSurface.cs`, `MultiMonitorStageHost.cs`, `GpuRenderDevice.cs`, `StudioWindow.cs`, `AfterlightApplicationHost.cs`, `StudioViewModel`, `WasapiLoopbackAnalyzer.cs`, `LoopbackSignalProcessor`, `Contracts.cs` (`StyleId`, `SceneFrameState`), `DemoFixture.EvaluateDemoAudioMetrics`, `PerimeterLightRenderer.cs` / `PerimeterLightOptions`, `Scenes/Constellation/**`, `Scenes/Shared/IconDictionary.cs`, and the `*SceneRenderer.cs` files for Visual, FisheyeVisual, Fisheye, Codestyle, CodestyleVisual, Branches, Ship, Web.
- **References:** `references/` is ground truth for mood and motion. Extract frames with ffmpeg and study them before touching code.

---

## 2. PHASE 1 POST-MORTEM: THE PROBLEM LEDGER

Maintain `docs/phase2/PROBLEM_LEDGER.md`: per item record *status* (open / reproduced / fixed / verified), *evidence* (before/after images, numbers) and *the test that guards it*. **"Verified" only when the evidence pack shows it fixed.**

### 2.1 Problems I reported
| ID | Problem |
|---|---|
| P-01 | Overall visuals/aesthetics were not good; nothing feels cinematic or premium. |
| P-02 | **No variation in font sizes** (no typographic hierarchy or drama). |
| P-03 | **Colors were bad** (flat, garish or muddy; poor harmony and contrast). |
| P-04 | **The perimeter light does not travel around the screen.** |
| P-05 | **Codestyle repeats the same snippet** over and over. |
| P-06 | "Way too many problems": more below and in 2.4. |

### 2.2 Problems from my Phase 2 request
| ID | Problem / request |
|---|---|
| P-07 | **Fullscreen hangs/greys out/crashes** (suspected `DirectCompositionOutputSurface` / `MultiMonitorStageHost` lock + DXGI alpha-mode mismatch). Needs **one-click Fullscreen** (F11 + a top-bar button next to "Show lyrics"). |
| P-08 | **RAM too high.** Closing Studio to tray must truly unload it (WPF tree, 13 offscreen gallery thumbnails, preview renderer) → target ~35–60 MB. |
| P-09 | **No drop awareness.** Light and scenes must react in real time to bass/transient drops; user sensitivity 0–200 %. |
| P-10 | **Constellation:** hard circle ring and opaque pink disc → wants a fairy aura, luminous fading trails, soft multi-stop rose bloom, bold hero type. |
| P-11 | **Emojis** not real color → real full-color emojis + cute simple Apple-inspired icons (Visual, Fisheye Visual, Codestyle Visual). |
| P-12 | **Fisheye** lacks dramatic variable sizing and steep perspective compression. |
| P-13 | **Codestyle / Codestyle Visual** repetitive and small → varied constructs, grand atmospheric black canvas. |
| P-14 | **Branches** needs mystical themes (Sakura, White Rainforest, Magical Glowy, Golden, On Fire, Moonlit Silver) with petals/spores/embers. |
| P-15 | **Ship and Web** feel robotic → organic variation, multi-plane depth, natural silk physics. |
| P-16 | **New flagship: Action Crime Thriller** (10× effort, multi-layer, drop-reactive). |
| P-17 | **Native Design** needs true Z-depth, refined iMessage-like dark/periwinkle colors, payment-sheet animation, game-card transitions, 1–2 map-pin transitions. **Remove standalone NativeDesignMap and NativeDesignNotifications.** |
| P-18 | **New "Mixed" adaptive style** (Fisheye, Visual, Codestyle, Web, Constellation, Native Design). |
| P-19 | **Studio redesign** to Lumn/Verci atmospheric polish. |
| P-20 | **GitHub:** push to `https://github.com/gyandevj/afterlight.git`, clean history, verified release. |

### 2.3 Problems I (the assistant) found in the plan and process: fix these too
| ID | Finding |
|---|---|
| P-21 | **Rotation units wrong.** "−2…+2 rev/min" = one lap per ≥ 30 s: looks static. Use **seconds per revolution** (3–60 s, default ≈ 12 s), CW/CCW, drop surges to ≈ 2–3 s. Param by **arc length**, not normalized `u`. |
| P-22 | **Fullscreen root cause unverified.** Reproduce, capture evidence, fix what's real, add a regression test. |
| P-23 | **No objective test for monotony.** Assert variety with tests (Section 3.5). |
| P-24 | **No visual QA process** (the likely root cause of Phase 1's look). Section 3 fixes this. |
| P-25 | **Per-frame allocations / GC stutter** risk. Enforce frame budget and an allocation-free hot path. |
| P-26 | **Drop detection needs build awareness and a no-audio fallback.** |
| P-27 | **Color pipeline:** glows must be additive, tone-mapped and dithered or they clip to flat pink/white and band. |
| P-28 | **Font pack too narrow** for variety. Bible B4. |
| P-29 | **Emoji look differs across Windows versions.** Bundle consistent art; system emoji as fallback. |
| P-30 | **Roster migration:** removing two `StyleId`s must migrate saved settings, Looks and pinned styles (→ `NativeDesign`), with tests. |
| P-31 | **Tests/docs** must reflect the 13-style roster; README screenshots regenerated. |
| P-32 | **No cinematic grade** (no bloom/halation/grain/split-tone/vignette), so renders look flat. Bible B3 `LookProfile`. |
| P-33 | **Demo fixture too thin to showcase styles.** Build Demo Fixture v2 (Section 4.7). |
| P-34 | **No quality governor / LOD**: stutter on weaker GPUs. Section 3.7. |
| P-35 | **Text rendering quality** (grayscale AA on overlays, blur when scaling, OpenType, variable weight). Bible B4. |
| P-36 | **Perimeter light quality:** approximating the glow with CPU/stroke tricks bands and clips. Use an SDF shader pass. Bible B7. |
| P-37 | **Photosensitivity safety:** impact flashes/shake need a limiter and a toggle. Section 3.8. |
| P-38 | **Studio performance:** live previews and WPF effects cost RAM/CPU. Budget + round-robin previews. Bible U8. |
| P-39 | **Fullscreen HUD** missing or intrusive. Bible U5. |
| P-40 | **Tray menu doesn't match the new UI.** Bible U6. |
| P-41 | **Abrupt style switching** (in Studio and on the overlay). Add crossfade/depth transitions. |
| P-42 | **No showreel / README visuals.** Bible R1. |
| P-43 | **HDR / mixed-DPI correctness:** colors must not wash out on HDR-enabled desktops; no seams or misalignment across monitors with different scaling. |

### 2.4 Additional user-reported problems (APPEND HERE)
> *(I will paste more here or send them as `NEW PROBLEMS:`. For each: assign `P-U01`, `P-U02`…, reproduce, fix, evidence, test, report. Equal priority to everything above.)*

---

## 3. THE QUALITY SYSTEM (what Phase 1 was missing)

### 3.1 The 10-point rubric
Score every style/surface 1–10 per dimension. **Gate: average ≥ 9.0 and no dimension below 8.5**, each score citing specific frames.

| # | Dimension | A 9–10 looks like |
|---|---|---|
| 1 | Typographic hierarchy & size variation | ≥ 3 tiers per phrase, hero 15–22 % where specified, weight contrast, optical kerning |
| 2 | Color harmony & palette | restrained 2–3 hues, tonal ramps, glows that bloom not clip, rich blacks |
| 3 | Depth & layering | ≥ 3 planes with parallax, blur, luminance falloff |
| 4 | Motion quality | eased/spring, stagger, anticipation, settle; no linear, no jitter |
| 5 | Composition & negative space | asymmetry, safe margins, one focal point, no collisions or clipping |
| 6 | Rendering polish | crisp AA, bloom, grain, no banding/aliasing/seams |
| 7 | Variety over time | nothing repeats mechanically across a song |
| 8 | Reference fidelity | matches `references/` in mood/motion/detail |
| 9 | Beat/drop responsiveness | musical builds and drops, no false triggers |
| 10 | Readability | hero contrast ≥ 7:1 locally; effects never obscure lyrics |

### 3.2 The Visual QA Loop (mandatory, every style, every stage)
1. **Render** at the **12 canonical timestamps K1–K12** (Section 4.7) at 1920×1080 and 1366×768, plus a **30 s 60 fps MP4** covering K4→K6 (build → drop → chorus).
2. **Contact sheet:** a 4×3 labeled grid; open it; open the matching reference frames beside it.
3. **Run the five perception tests** (Section 3.3) and note failures.
4. **Critique:** write `docs/phase2/qa/<style>/critique-N.md` with **≥ 5 harsh, specific criticisms** ("hero is 2.1× body, needs ≥ 6×", "rose glow clips to flat `#FFD6E0`", "layout identical to previous phrase") and a numeric score per rubric dimension. Include the **"art director's verdict"**: one paragraph a demanding creative director would say.
5. **Fix** the top issues; re-render; repeat until the gate passes (max 6 iterations per style; if still failing, report honestly).
6. **Keep the trail:** `docs/phase2/qa/<style>/before/` and `after/` contact sheets.

### 3.3 The five perception tests (apply to every contact sheet)
- **Squint test:** blur the frame heavily. Is there still exactly one clear focal point and a clear hierarchy?
- **Grayscale test:** desaturate. Does hierarchy survive without color?
- **Thumbnail test:** shrink to 160×90. Is the hero word still legible and the composition still attractive?
- **Freeze-frame test:** is a random frame poster-worthy (Commandment 12)?
- **Three-meter test:** at 1080p viewed small, can the lyric be read in 0.3 s?

### 3.4 Evidence pack (every checkpoint)
Contact sheets (1920×1080 and 1366×768), MP4 clips, rubric scores, critique files, perception-test notes, test output, performance numbers (avg/p95/p99 frame time, allocations per frame, private bytes and working set), the Problem Ledger diff.

### 3.5 Automated tests (must pass in CI and locally)
- **Type tiers:** across Demo v2, each kinetic style uses ≥ 4 distinct size tiers; every phrase of ≥ 4 words uses ≥ 3 tiers; the hero tier is 15–22 % of display height where the Bible says so; hero:body ≥ 6:1 in Constellation, Fisheye, Visual, Ship, Thriller.
- **Template rotation:** Codestyle uses ≥ 8 distinct templates across Demo v2, never the same twice in a row; deterministic per phrase seed.
- **Layout archetypes:** Ship uses ≥ 4 archetypes, no immediate repeat; Web varies spoke count/spread/sag/center; Constellation uses ≥ 5 distinct shapes.
- **Palette variance:** accent hue spread across phrases exceeds a minimum (measured in OKLCH) yet stays within the style's band; a **palette-matrix test** renders K5 for 3 different album covers (warm, cool, monochrome) and asserts palettes adapt without leaving the safe bands.
- **No-linear-motion:** a static check that interpolation goes through the Motion module's easings.
- **Determinism:** same seed + time ⇒ byte-identical frame; backward seeks reproduce earlier frames.
- **Perf:** ≥ 58 fps average at 1080p on the reference machine (record it); **~0 bytes/frame** managed allocation in scene hot paths (`GC.GetAllocatedBytesForCurrentThread()` delta over N frames).
- **Flash safety:** a luminance analyzer over rendered Demo v2 clips asserts no more than 3 large-area flashes in any 1 s window (flash = ≥ 10 % relative-luminance change over ≥ 25 % of the screen); with *Reduce flashing* ON, zero.
- **Sync accuracy:** word lighting within ±50 ms of authored timings on Demo v2.

### 3.6 Variety-within-bounds rule
Randomness is never allowed to look like noise: all variation is **seeded** and **musical** (tied to phrase cadence, section, importance). Colors vary within the style's band; layouts rotate through curated archetypes; nothing uses an unseeded `Random`.

### 3.7 Quality governor (adaptive LOD)
Tiers: **Ultra / High / Balanced / Low**. Auto mode watches p95 frame time over 2 s windows: > 14 ms for two consecutive windows ⇒ step down one tier; < 9 ms for 10 s ⇒ step up (hysteresis, never below Low). Per-tier knobs: bloom buffer scale (½ → ¼), particle counts (×1 → ×0.35), chromatic aberration and halation (on → off), grain resolution, depth-of-field samples, Verlet iteration counts, mini-preview frame rate. Log every change; expose a manual override in Settings. Quality changes must **crossfade** (no popping).

### 3.8 Flash and motion safety
A global `FlashLimiter` wraps impact flashes, strobes and shake: caps large-area luminance transitions to ≤ 3/s, spreads flashes over ≥ 2 frames, and scales shake amplitude. **Reduce flashing** (Settings + Studio, honors the OS "reduce motion" setting) replaces white impact flashes with 30 %-amplitude tinted pulses and disables strobing and shake.

---

## 4. ENGINE FOUNDATIONS (built once in Stage 3A; every style uses them)

### 4.1 Typography engine
- **Word Importance Score `I ∈ [0,1]`** (deterministic, unit-tested): `I = 0.35·isContentWord + 0.20·isLineEnd + 0.15·hasIcon + 0.15·isRepeatedHook + 0.10·isSustained(>600 ms) + 0.15·audioEnergyAtWord + 0.10·hasEmphasisPunctuation`, clamped; stopwords capped at 0.15.
- Map `I` → tier T0–T4 per Bible B4 with hero-rotation, safe-width clamping and per-style pairings. Implement per-word choreography phases (pre-roll / onset / karaoke-wipe sustain / release / rest), glyph-run splitting, wipe masks via `PushLayer` + opacity gradient brush, variable-font weight animation (with static-weight crossfade fallback), cached `IDWriteTextLayout` per phrase, grayscale AA on overlay surfaces, ±8 % scale-reuse rule.
- Bundle the font pack (Bible B4) with license notes.

### 4.2 Color engine
OKLCH extraction → harmony selection → role bands → gamut mapping → style-signature blend → 900 ms palette crossfade (Bible B5). Expose `Palette` (`bg, ink, accent1, accent2, glow1, glow2, signal`) in `SceneFrameState`. **Palette Sampler** debug scene.

### 4.3 Motion and camera
Shared `Motion` module (springs `snappy/smooth/bouncy/heavy/whip`, easings, stagger, anticipation-overshoot-settle helper) and a `CameraRig` (dolly, pan, roll, sway, punch-zoom, decaying shake with hit-stop). Everything a pure function of `(songSeed, phraseSeed, time, SceneFrameState, settings)`.

### 4.4 Depth, post chain and light shader
- **Depth planes** P0–P3 with parallax, blur and luminance falloff (Bible B8) and depth-of-field around the hero plane.
- **Post chain** (built once, cached, never rebuilt per frame): bright-pass → downsampled Gaussian bloom (+ halation) → composite → tone-map (AcesLite on the glow accumulation) → split-tone → vignette → film grain (24 Hz) → chromatic aberration (hero layer) → blue-noise dither. Driven by each style's `LookProfile` (Bible B3), and interpolated by Mixed. Prefer a **float16 linear** intermediate (e.g. `BufferPrecision` 16-bit float on the D2D device context, or an FP16 render target) for glow accumulation; verify device support and fall back to 8-bit with dithering.
- **Perimeter light = D3D11 HLSL SDF pixel-shader pass** (Bible B7) with a D2D-effect fallback; precompile shaders in the build; hot-reload in Scene Lab.
- **Particle engine:** pooled struct-of-arrays, wind fields, 3-axis flutter, lifetimes, depth-based size/blur, deterministic from seed; zero per-frame allocations.
- Allocation-free patterns: pre-allocated brushes/geometries/layouts/effect graphs, no LINQ/closures per frame.

### 4.5 Audio, build and drop model
Extend `SceneFrameState`: `Bass, Mid, High, Rms, Beat, BuildAmount (0..1), DropIntensity (0..1), IsDropActive, Section (Intro/Verse/PreChorus/Chorus/Bridge/Outro), SectionProgress, Palette, LookProfile`.
**Detector (`LoopbackSignalProcessor`, unit-tested on synthetic signals):**
1. Short-term (~80 ms) vs long-term (~3 s) energy ratio `R`.
2. Sub-bass (30–90 Hz) flux + spectral-flux onset score.
3. **Build:** rising long-window energy and high-band content (risers) → `BuildAmount` 0→1.
4. **Drop:** a large positive jump in sub-bass flux and `R` **after** a build/breakdown (or an isolated massive impact) → `DropIntensity` attack ≈ 30 ms, release ≈ 500 ms, **cooldown 1.5 s**, thresholds scaled by **Drop Emphasis 0–200 %**.
5. **No-audio fallback:** infer sections/drops from lyric structure (repeated blocks → chorus; first word of a chorus after a gap → drop candidate) and from Demo v2's authored curve.
6. Compensate WASAPI buffer latency; expose a **drop timing offset** (−150…+150 ms).
**Drops must feel musical:** anticipation ("inhale", Bible B6) → hit (surge, shockwave, punch-zoom, hit-stop) → decaying afterglow.

### 4.6 Scene Lab and CLI
`--lab`: preview any style with a time scrubber, size/palette/LookProfile controls, perf HUD (frame time, allocations, tier) and shader hot-reload. CLI (confirm with `--help`, add what's missing): `--render-frame --style <id> --time <ms> --size WxH --dpi N --palette <fixture> --out <png>` · `--render-video --style <id> --start <ms> --duration <s> --fps 60 --out <mp4>` · `--contact-sheet --style <id> --out <png>` (renders K1–K12) · `--lab` · `--gallery` (Studio Component Gallery) · `--tray` · `--seed <n>`.

### 4.7 Demo Fixture v2 (the showcase song)
Replace the thin demo with a **135 s original song fixture** (agent-written lyrics, procedural album covers, authored audio-metrics curve) with this structure:

| Time | Section | Audio/lyric requirements |
|---|---|---|
| 0–8 s | Intro | no vocals; title card; gentle pad |
| 8–32 s | Verse 1 | medium energy; dense lines incl. one **≥ 14-word line** and some **1-word lines** |
| 32–44.8 s | Build | rising risers, rising high band, tightening |
| **45.0 s** | **Drop 1** | massive sub-bass impact (K5 = 45.2 s) |
| 46–70 s | Chorus | repeated **hook (≥ 3 repeats)**, parenthetical **backing vocals**, a **sustained word ≥ 1.2 s** |
| 70–90 s | Verse 2 | place names (Shibuya Crossing, Times Square…), many emoji-friendly nouns (*moon, rain, heart, fire, road, ocean, phone, crown*), a line containing a literal emoji, one line in a non-Latin script |
| 90–100 s | Breakdown | near silence, a single sustained word |
| **101.0 s** | **Drop 2** | impact (K10 = 101.2 s) |
| 101–125 s | Final chorus | highest energy |
| 125–135 s | Outro | decay to silence |

**Canonical timestamps:** K1 4 s · K2 14 s · K3 26 s · K4 38 s · K5 45.2 s · K6 52 s · K7 66 s · K8 80 s · K9 95 s · K10 101.2 s · K11 110 s · K12 130 s. Provide **three album-cover fixtures** (warm sunset, cool teal, near-monochrome) selectable by `--palette`. The fixture's authored curve provides `Bass/Mid/High/Rms/Beat/Build/Drop/Section` so every style can be tested with no live audio.

### 4.8 Seeds and determinism
`songSeed = hash(trackId)`; `phraseSeed = hash(songSeed, phraseIndex, phraseText)`. No unseeded `Random`. Backward seeks reproduce earlier frames exactly.

---

## 5. THE STAGES

> Create branch `phase2` after Stage 0. Commit per stage (conventional commits), push the branch at every checkpoint. Style specs live in `PHASE2_BIBLE.md` (Part II); implement them **exactly**, then iterate with the QA Loop.

### STAGE 0: GitHub baseline + AUDIT  → **CHECKPOINT 0**
1. Verify `.gitignore` excludes `bin/ obj/ artifacts/ dist/ .vs/`, user-specific files and secrets; keep `README.md`, `THIRD_PARTY_NOTICES.md`, `src/`, `tests/`, `scripts/`, `.github/`. **Never commit binaries or zips** (they go to Releases).
2. Set `origin` to `https://github.com/gyandevj/afterlight.git`, create a clean baseline commit of the Phase 1 state, push `main`. **If authentication fails, stop and tell me; never embed tokens in URLs/files, never force-push.**
3. Create `phase2`. Add a minimal GitHub Actions build+test workflow (`windows-latest`) only if it needs no secrets.
4. **AUDIT:** run the 13 current styles (Phase 1 roster, including the Map and Notifications styles that will be removed), generate K1–K12 contact sheets + 30 s clips using the *existing* demo (approximate the timestamps), write `docs/phase2/AUDIT.md`: honest rubric scores per style, screenshot-backed problems, confirmation/refutation of each ledger item, and **baseline measurements** (tray RAM, Studio RAM, frame times, allocations/frame).
5. **Reproduce the fullscreen hang** and capture evidence.
*Deliverables:* AUDIT.md, ledger initialized, baselines, repro evidence.

### STAGE 1: Stability, Fullscreen, Low-RAM tray  → **CHECKPOINT 1**
**1A. Fullscreen (P-07, P-22, P-39).** Reproduce, capture blocked-thread stacks (dump / `dotnet-stack` / ETW), find the real cause. Candidates to *check* (do not assume): `ID3D11Multithread.SetMultithreadProtected(true)` missing on the shared device in `GpuRenderDevice.cs`; **alpha-mode mismatch** (`BitmapProperties1` pixel format vs `SwapChainDescription1.AlphaMode`: opaque fullscreen uses `Ignore`, the transparent DirectComposition overlay uses `Premultiplied`); fullscreen HWND not handling `WM_ERASEBKGND` (return 1) / `WM_PAINT` (`ValidateRect`); `MultiMonitorStageHost` holding `_gate` across blocking `Present()`/`Dispose()` (move surface create/destroy to a dedicated message-pumped stage thread or a lock-free swap; never hold a lock across a blocking GPU call); non-blocking `ShowWindow` activation; clean **Esc**/**F11**.
**One-click Fullscreen:** a prominent **Fullscreen** button next to **Show lyrics** in the Studio top bar + **F11**. Entry is **instant with zero UI freeze**, opaque `#000000`, with a functional mouse-reveal HUD (Bible U5; polished in 5A) and clean Esc exit that restores prior routing.
**1B. Low-RAM tray (P-08).** Closing the Studio (X) truly closes and disposes it: WPF visual tree, the 13 gallery `BitmapSource`s, the preview renderer and cached effect graphs; then `GC.Collect(2, GCCollectionMode.Optimized)` + `SetProcessWorkingSetSize(-1, -1)`. `AfterlightApplicationHost` + `StudioViewModel` persist; a **fresh** `StudioWindow` is created lazily on *Open Studio* / tray double-click / `Ctrl+Alt+S`. Add **"Start minimized in tray"** and `--tray`. Gallery thumbnails are lazy, visible-only, and released when hidden.
**Measure** (private bytes + working set, 3 samples after 30 s settle): (a) tray idle/no music; (b) tray with overlay; (c) Studio open; (d) Studio reopened. Target (a) ≈ 35–60 MB; report honestly what is achievable and why.
**1C. Regression tests:** fullscreen enter/exit with a watchdog asserting UI-thread responsiveness within 250 ms; close → working-set drop; reopen restores state; 3 → 1 → 3 docking and routing still pass; HDR/mixed-DPI sanity (P-43).

### STAGE 2: Demo Fixture v2, rotating perimeter light, drop emphasis  → **CHECKPOINT 2**
**2A. Demo Fixture v2** (Section 4.7) with authored audio curve and 3 palettes.
**2B. Perimeter light (P-04, P-21, P-36)** per Bible **B7**: SDF shader pass, arc-length parameterization, `K` lobes (default 4), **seconds-per-revolution** (3–60 s, default 12 s, log slider), CW/CCW, multi-harmonic organic lobes, corner wrap, layered core/near/far/haze/flares/shimmer, modes (Orbit/Pulse/Chase/Breathe/Static/Cinematic), presets (Aurora, Neon Rim, Sunset, Ice, Ember, Prism, Album), drop surge / build narrowing / beat kick, rotation-off still breathes. Options model: `EnableRotation, SecondsPerRevolution, Direction, Lobes, Thickness, Glow, Intensity, Mode, Preset, PaletteSource`.
**2C. Drop detector** (Section 4.5), `SceneFrameState` additions, Drop Emphasis 0–200 % + timing offset, `FlashLimiter` stub.
**2D. Verification:** render a 45 s MP4 of the light alone over black with Demo v2's curve; the clip must visibly show continuous orbit, corner wrap, build narrowing, drop surge + shockwave, calm decay. Compare lobe width/softness/corner behavior with the reel frames. Unit tests: phase continuity at wrap, `wrapDist`, drop curve attack/release/cooldown, detector on synthetic build→drop and on steady music (no false triggers), arc-length mapping at corners.

### STAGE 3: Core visual overhaul

#### 3A: Foundations  → **CHECKPOINT 3A**
Implement Section 4 completely (typography engine + importance score + font pack; color engine; Motion + CameraRig; depth planes; post chain with `LookProfile`; particle engine; quality governor; `FlashLimiter`; Scene Lab; CLI additions). *Evidence:* a foundations demo scene with the 5 tiers, all pairings, the Palette Sampler across 3 covers, glow with/without tone-mapping, a particle test and a depth/DoF test. **Freeze shared contracts after approval** (Section 6).

#### 3B: Constellation (S9) + Visual (S3) + Fisheye Visual (S4)  → **CHECKPOINT 3B**
Also build the **icon system** (P-11, P-29): `IconDictionary` with a **150+ word lexicon**, phrase rules, lemmatizer and **direct Unicode-emoji pass-through**; three Icon Styles: **Fluent 3D** (default; bundle Microsoft *Fluent Emoji 3D* PNGs: MIT, verify the LICENSE in the official `microsoft/fluentui-emoji` repo and log it), **Color emoji** (DirectWrite Segoe UI Emoji + `DrawTextOptions.EnableColorFont`), **Cute vector** (original Direct2D set, ~60 icons, soft gradients and highlight, Apple-*inspired in feel* but not copied). Family-friendly filter (default ON), skin-tone option, preloaded atlas. ≥ 200 lexicon test cases.

#### 3C: Fisheye (S2) + Codestyle (S5) + Codestyle Visual (S6)  → **CHECKPOINT 3C**
#### 3D: Branches (S7) + Ship (S1) + Web (S8)  → **CHECKPOINT 3D**

**Stage 3 verification:** the QA Loop for every style in the sub-stage; the automated tests in Section 3.5 for those styles; and **style-switch transitions** (P-41): switching styles in Studio/overlay crossfades with a depth push (320 ms), never pops.

### STAGE 4: New flagship styles, deep Native Design, Mixed

#### 4A: Action Crime Thriller (S10)  → **CHECKPOINT 4A**
Implement S10 completely (3 layers, ≥ 8 shots, section behavior, freeze-frame hit, flash-safe). Fonts per B4.

#### 4B: Native Design (S11) + Native Design Money (S12)  → **CHECKPOINT 4B**
**Roster change first (P-17, P-30):** extract the procedural map generator (and any reusable code) from `NativeDesignMap` into a shared module, then remove `NativeDesignMap` and `NativeDesignNotifications` from `StyleId`, delete their scenes/tests/gallery entries, and **migrate** saved settings, pinned styles and Looks (→ `NativeDesign`) with tests. Final roster (**13**): Ship, Fisheye, Visual, Fisheye Visual, Codestyle, Codestyle Visual, Branches, Web, Constellation, Action Crime Thriller, Native Design, Native Design Money, Mixed. Then implement S11/S12 with true Z-depth, payment-sheet, game-card, map-pin transitions (rate-limited as in the Bible).

#### 4C: Mixed (S13)  → **CHECKPOINT 4C**
Implement S13: section detection, weights, dwell rules, shared-element morph and depth-push transitions, LookProfile interpolation. *Evidence:* a 90 s MP4 from verse → build → drop → chorus → breakdown → drop 2 showing ≥ 6 transitions and all six styles.

### STAGE 5: Studio redesign + verification

#### 5A: Studio UI (P-19, P-38, P-39, P-40)  → **CHECKPOINT 5A**
Implement the Bible's **Part III (U1–U9)** completely: tokens, custom controls, the Component Gallery (`--gallery`), the 1280×720-DIP layout with ambient light spill, all inspector tabs (Style · Type · Color · Light · Screens · Looks), the style rail with **untruncated** 13 cards, Fullscreen button + F11, polished Fullscreen HUD, restyled tray flyout, UI motion, accessibility, and the RAM/CPU budgets. Preserve routing/docking behavior. *Evidence:* screenshots of every tab and popover at **1366×768 @ 100 %** and **1920×1080 @ 150 %**, the Component Gallery sheet, and a screen recording.

#### 5B: Final verification  → **CHECKPOINT 5B**
1. Update `Afterlight.Scenes.Tests` and `Afterlight.Integration.Tests`: 13-style roster; all Section 3.5 automated tests; fullscreen non-hang; tray close/reopen RAM drop; rotation and drop curves; roster migration; palette matrix; flash safety.
2. `& "$env:USERPROFILE\.dotnet\dotnet.exe" test Afterlight.sln -c Release` → **all green**.
3. Final full-roster QA Loop; every style passes the gate (or honest, evidenced exceptions).
4. Manual live test with Spotify: Fullscreen via F11 and button, tray RAM numbers, orbiting light, a real drop, 3-monitor routing.
5. Regenerate `docs/screenshots/`; update `ARCHITECTURE.md`, `STYLES.md`, `CHANGELOG.md`, README.

### STAGE 6: Showcase and release  → **CHECKPOINT 6 (final)**
1. Produce the showreel and README visuals (Bible **R1**) from the app via the CLI.
2. Run `scripts/build-release.ps1`; clean-room test `dist\Afterlight-Portable-win-x64.zip` on a fresh profile.
3. Merge `phase2` → `main` **only after I approve**; tag `v0.2.0`; push; create a **GitHub Release** with the portable zip, showreel and clips attached and release notes. **No binaries in git.**

---

## 6. PARALLEL EXECUTION PLAN (for /swarm; also valid sequentially)

**Preconditions:** Stage 3A approved and merged; shared contracts frozen. Single agent for Stages 0–3A and for 4C, 5A, 5B, 6.

**Workers (one branch each: `phase2/w1` …):**
| Worker | Owns (folders only) | Styles |
|---|---|---|
| W1 | `Scenes/Constellation`, `Scenes/Visual`, `Scenes/FisheyeVisual`, `Icons/**` | S9, S3, S4 (+ icon system) |
| W2 | `Scenes/Fisheye`, `Scenes/Codestyle`, `Scenes/CodestyleVisual` | S2, S5, S6 |
| W3 | `Scenes/Branches`, `Scenes/Ship`, `Scenes/Web` | S7, S1, S8 |
| W4 | `Scenes/ActionCrimeThriller` | S10 |
| W5 | `Scenes/NativeDesign`, `Scenes/NativeDesignMoney`, shared `Map/**` | S11, S12 |
| V | verification agent: tests, anti-monotony, flash safety, perf, evidence packs | all |
| Lead | merges, shared files, board, checkpoint reports | n/a |

**Rules:** (1) Workers edit **only** their own folders and tests. (2) **Frozen shared files** (do not edit): `Contracts.cs`, `SceneFrameState`, `Motion`, `Typography`, `Color`, `PostChain`, `LookProfile`, `IconDictionary` core, Studio. Need a change? Post a **Change Request** on the board; the Lead makes it in a tiny PR and the workers rebase. (3) Each worker runs the **full Visual QA Loop** for each of its styles and attaches the evidence pack. (4) A style is "Done" only when the rubric gate passes and V confirms tests are green. (5) Board columns: *Backlog → In progress → QA loop → Review (V) → Done*. (6) Workers must use the seeded APIs, `LookProfile` and `Motion` module; no private re-implementations. (7) Merge order: W1, W2, W3, W4, W5 with `dotnet test` after each; conflicts are resolved by the Lead. After all merge, **stop at a combined checkpoint** for my review (3B–3D + 4A + 4B).
**Quota note:** swarm consumes quota faster; use it only for the parallel stages.

---

## 7. BUDGETS, ROBUSTNESS, ACCESSIBILITY
- **Frame time:** ≤ 16.6 ms (target ≤ 12 ms) at 1080p on an integrated GPU; report avg/p95/p99; the quality governor protects weaker GPUs.
- **Allocations:** ~0 bytes/frame in scene hot paths.
- **Memory:** per Stage 1B; no growth over a 30-minute soak (200 simulated track changes).
- **Robustness:** survive device-lost (recreate resources), monitor hot-plug, DPI changes, sleep/resume, Spotify restarts, loopback capture failure (authored/heuristic drops + breathing light), HDR-enabled desktops.
- **Accessibility:** reduced-motion mode, *Reduce flashing*, readable contrast, full keyboard navigation and UIA names in the Studio.

---

## 8. DEFINITION OF DONE (every box, with evidence)
- [ ] Every ledger item (P-01 … P-43 and all `P-U##`) is **verified** with before/after evidence and a guarding test
- [ ] Rubric gate passed for all 13 styles (avg ≥ 9.0, none < 8.5) with critique trails, perception-test notes and before/after sheets in `docs/phase2/qa/`
- [ ] Visible **size variation** everywhere (≥ 3 tiers per phrase; hero 15–22 % where specified; hero:body ≥ 6:1 in the dramatic styles)
- [ ] Rich, harmonious color; glows tone-mapped and dithered; palette-matrix test passes
- [ ] Perimeter light **orbits** (default ≈ 12 s/rev), wraps corners, layered bloom/haze, surges on drops, narrows on builds; full Light tab
- [ ] Real-time drop/build detection with 0–200 % sensitivity + timing offset + no-audio fallback
- [ ] Fullscreen (F11 + button) instant, no hang/grey-out, polished HUD, Esc exit; root cause documented; regression-tested
- [ ] Tray mode unloads the Studio; RAM numbers reported; lazy reopen; `--tray` + setting
- [ ] Constellation: no hard ring/disc; fairy aura, afterglow trails, bold hero type, stardust, ≥ 5 shapes
- [ ] Visual / Fisheye Visual / Codestyle Visual: real color emojis (3 Icon Styles), 150+ lexicon + Unicode pass-through
- [ ] Fisheye: dramatic variable sizing + steep compression; Codestyle: ≥ 8 constructs, grand canvas; Branches: 6 themes; Ship: ≥ 4 archetypes + 3 planes; Web: Verlet silk with pulses
- [ ] Action Crime Thriller: 3 layers, ≥ 8 shots, drop/build behavior, flash-safe
- [ ] Native Design: true Z-depth, payment sheet, game card, map-pin transitions; Money upgraded; standalone Map/Notifications removed with migration
- [ ] Mixed: adaptive, all six styles, morph/depth transitions
- [ ] Studio redesigned per Bible Part III; fits both resolutions; untruncated style cards; routing/docking regressions pass; Component Gallery screenshot-tested
- [ ] Quality governor, FlashLimiter and Reduce-flashing working
- [ ] All tests green; ~0 allocations/frame; perf budgets met
- [ ] Showreel, README visuals, GitHub Release `v0.2.0` published (binaries as Release assets only)
- [ ] I reviewed the stills/MP4s and said "approved"

---

## APPENDIX A: EVIDENCE LAYOUT
```
docs/phase2/
  AUDIT.md  DECISIONS.md  PROBLEM_LEDGER.md
  qa/<style>/ before/K01..K12.png  after/K01..K12.png  contact-before.png  contact-after.png
              critique-1.md … critique-N.md  clip-K04-K06.mp4  perception-notes.md
  perf/ <stage>-frametimes.csv  <stage>-memory.md
  checkpoints/ checkpoint-<id>.md
```

## APPENDIX B: THE ART DIRECTOR'S REVIEW PROMPT (use verbatim in each QA Loop)
*"You are a demanding creative director reviewing this contact sheet against the references. List at least five specific, harsh, visible problems (with frame numbers), then score the 10 rubric dimensions. Be harder on yourself than a client would be. If the work would not survive a premium product launch, say so and say exactly why."*

## APPENDIX C: CHECKPOINT REPORT TEMPLATE
```
# Checkpoint <id>: <title>
## What was done (bullets, with file paths)
## Evidence (contact sheets, clips, measurements, test output; paths)
## Rubric scores (per style/surface, per dimension, with frame citations)
## Perception-test notes (squint / grayscale / thumbnail / freeze-frame / three-meter)
## Problem Ledger changes (IDs → status)
## Before / after (the 3 most important comparisons)
## Honest known issues
## Deviations from the prompt (and why)
## Next stage (what I will do after "continue")
## Questions (max 3, each with a recommended default)
```

## APPENDIX D: FIRST ACTION
Read `PHASE2_PROMPT.md` and `PHASE2_BIBLE.md` completely. Produce your plan and task list as artifacts. Then execute **Stage 0 only**: push the baseline, create `phase2`, run the audit (including reproducing the Fullscreen hang and measuring baseline RAM and frame times), write `docs/phase2/AUDIT.md` and the initialized Problem Ledger, and **stop at Checkpoint 0 and wait for me to reply "continue".**
