# AFTERLIGHT PHASE 2: THE ART, STYLE AND UI BIBLE
### Companion to `PHASE2_PROMPT.md`. Read both completely before writing any code.

This file defines **what "beautiful" means** for Afterlight: the art direction, the exact look of all 13 styles, the perimeter light, and the complete Studio UI design system. `PHASE2_PROMPT.md` defines the process, quality gates and stages. Where this file says **MUST**, it is a gate. Section IDs (B1…, S1…, U1…) are referenced from the master prompt.

> The reference material in `references/` (Verci/Lumn reels, the Constellation frame, the Native Design message-thread video) is ground truth for mood and motion. Where this document and a reference disagree on *feel*, the reference wins; where they disagree on *numbers*, this document wins.

---

# PART I: ART DIRECTION

## B1. North star and the twelve commandments

**North star:** *a premium film-title sequence that happens to be driven by a song.* Think prestige-thriller main titles, a flagship keynote, a high-end lyric video, and spatial-computing UI: calm, dark, confident, and cinematic. (These are mood references only; never copy any specific work.)

1. **Scale is drama.** In kinetic styles the hero word is **≥ 6×** the body word height. Uniform sizing is a defect.
2. **Black is a color.** True `#000000` base with *tinted* shadows (indigo, teal, wine). Never mid-gray backgrounds.
3. **Light is a material.** Glows are additive, layered (core / near / far / haze), tone-mapped and dithered. They bloom, they don't clip.
4. **One focal point per moment.** The eye always knows where to look.
5. **Restraint in hue.** Two hues plus neutrals per scene. A third only as a tiny accent.
6. **Everything has depth.** At least three planes (background / mid / foreground) with parallax, blur and luminance falloff.
7. **Motion has weight.** Anticipation → overshoot → settle. No linear tweens, ever.
8. **Rhythm, not randomness.** Variation is *seeded and musical* (follows phrase cadence), never jitter.
9. **Reward close viewing.** Hairlines, grain, halation, micro-particles and tiny typography details at 100 % zoom.
10. **Readable first.** Lyrics must be legible in 0.3 s from three meters.
11. **Silence is design.** Calm, sparse moments make drops hit harder. Do not fill every frame.
12. **Every frame is a poster.** Pause at any random frame: it should look intentional and frameable.

## B2. Anti-patterns (instant fail in review)
Uniform font size · same layout twice in a row · strict left-right-left alternation · hard-edged discs or rings used as "glow" · flat saturated primaries (`#FF00FF`, `#00FFFF`) · pure-white hero text with no bloom on black · text over busy imagery without local darkening · linear lerps · drop shadows pretending to be glow · banded gradients · aliased hairlines · text clipped at edges · emoji at inconsistent sizes or baselines · glitch effects used constantly (they must be rare and meaningful) · smeary motion blur · everything bouncing at once · rainbow gradients without reason · tiny code text · gray low-contrast UI text on black · truncated UI labels · gray (`#888`) panels · system-default WPF controls visible anywhere.

## B3. LookProfile and the cinematic grade

Every style ships a `LookProfile` (a record in `Contracts`). The post chain (master §4.4) applies it. Fields:

```
LookProfile {
  BloomThreshold (0..1, linear)   BloomIntensity   BloomRadiusPct (of display height)
  HalationColor   HalationAmount (warm/rose fringe around bright highlights)
  GrainAmount (0..0.06)   GrainSizePx   GrainHz (24)
  VignetteAmount   VignetteRoundness
  ChromaticAberrationPx (hero layer only)
  Tonemap { Curve = AcesLite, Exposure, Knee }
  SplitTone { ShadowColor, ShadowAmount, HighlightColor, HighlightAmount }
  Contrast  Saturation  BlackLift (0 = true black)  Sharpen
}
```

**Grade math (apply in linear light, then encode to sRGB):**
- Tonemap (AcesLite): `T(x) = (x·(2.51x + 0.03)) / (x·(2.43x + 0.59) + 0.14)`, applied to the *glow/bloom accumulation* only, so text and UI stay crisp while glows keep their hue instead of clipping to flat white-pink.
- Split-tone: `c = lerp(c, c · shadowColor·k, (1 − luma)² · shadowAmount)`, then `c = lerp(c, c · highlightColor·k, luma² · highlightAmount)`.
- Halation: blur the bright-pass (radius 2–4 % of height), tint with `HalationColor`, add at `HalationAmount`.
- Dither: add blue-noise of ±0.5/255 just before output to kill banding.

**Per-style LookProfiles (starting values; tune by looking):**

| Style | Bloom thr / int | Halation | Grain | Vignette | CA px | Shadow tint → highlight tint |
|---|---|---|---|---|---|---|
| Ship | .65 / .50 | none | .030 | .30 | .3 | `#0A0A10` → `#FFF1DD` |
| Fisheye | .60 / .70 | `#FFB27A` .12 | .020 | .25 | .8 (rim) | `#08080C` → `#FFF4E8` |
| Visual | .60 / .60 | `#FFA0B0` .10 | .020 | .15 | .3 | `#000000` → warm |
| Fisheye Visual | .60 / .70 | `#FFB27A` .12 | .020 | .25 | .8 (rim) | `#08080C` → `#FFF4E8` |
| Codestyle | .50 / .80 | `#7A6BFF` .15 | .025 | .30 | .2 | `#05060C` → `#E6F0FF` |
| Codestyle Visual | .55 / .80 | `#7A6BFF` .18 | .025 | .30 | .3 | `#05060C` → `#E6F0FF` |
| Branches | theme-defined (S7) | theme | .030 | .35 | .2 | theme |
| Web | .55 / .70 | `#BFD0FF` .10 | .030 | .35 | .2 | `#05070D` → `#F2F6FF` |
| Constellation | .55 / .90 | `#FF9CB8` .22 | .025 | .35 | .6 | `#070812` → `#FFE6F0` |
| Action Crime Thriller | .70 / .90 | `#FF2A2A` .25 | .050 | .45 | 1.4 | `#000000` → `#F0EBDD` |
| Native Design / Money | .85 / .25 | none | 0 | 0 | 0 | clean (UI must be crisp) |
| Mixed | interpolates between the active styles' profiles over each transition | | | | | |

## B4. Typography bible

**Font pack (all OFL; bundle TTF/OTF; record in `THIRD_PARTY_NOTICES.md`):** Inter, Inter Tight, Anton, Bebas Neue, Playfair Display, DM Serif Display, Instrument Serif, Fraunces, Space Grotesk, Syne, Unbounded, Bricolage Grotesque, JetBrains Mono, Nunito. *(If a family is unavailable or its license differs, substitute the closest OFL face and log it in `DECISIONS.md`.)*

**Pairings (display + text + accent):**

| Style | Display (hero/large) | Text (medium/small) | Accent / meta |
|---|---|---|---|
| Constellation | Inter Tight 800 | Inter Tight 500 | Instrument Serif *Italic* for occasional emphasized words |
| Visual | Bricolage Grotesque 800 | Nunito 700 | n/a |
| Fisheye / Fisheye Visual | Syne 800 | Inter Tight 500 | n/a |
| Codestyle / Visual | JetBrains Mono 600 | JetBrains Mono 400 | Space Grotesk 600 (gutter labels) |
| Branches | Fraunces *Italic* 600 | Inter Tight 400 | n/a |
| Ship | Anton (poster) | Inter Tight 500 | Playfair Display *Italic* |
| Web | Instrument Serif | Inter Tight 500 | n/a |
| Action Crime Thriller | Anton or Bebas Neue | Inter Tight 600 | JetBrains Mono (metadata) |
| Native Design | Inter 600 | Inter 400 | tabular figures for timestamps |
| Native Design Money | Space Grotesk 700 (amounts) | Inter 400/500 | n/a |
| Mixed | per active section | | |

**Size tiers (percent of display height; scaled by the user's Text Size):**

| Tier | Size | Weight | Tracking | Use |
|---|---|---|---|---|
| T0 Micro | 1.5–2.2 % | 500 | +0.08 em | labels, metadata, passed-word tags |
| T1 Small | 3–4 % | 400–500 | +0.01 em | stopwords, connectives |
| T2 Medium | 5.5–7 % | 600 | 0 | ordinary words |
| T3 Large | 9–12 % | 700–800 | −0.02 em | important words |
| T4 Hero | 15–22 % | 800–900 | −0.04 em | the single most important word (max 1; 2 on a drop) |

Rules: adjacent tiers differ by **≥ 1.5×**; each phrase of ≥ 4 words uses **≥ 3 tiers**; the hero word is chosen by the importance score (master §4.1) with a **hero-rotation rule** (do not pick a line-final word as hero more than 3 phrases in a row unless its importance is clearly dominant); every size has safe-width clamping (never exceed 86 % of display width, never clip).

**OpenType and variable fonts:** enable `kern`, `liga`, `calt`; `case` for all-caps; `tnum` for timestamps and amounts; optional `ss01` where the face has a nicer alternate. If DirectWrite variable-font axis control is available (`IDWriteTextFormat3` / font axis values), **animate the weight axis** across each word's onset (e.g. 300 → 800), otherwise crossfade two static weights.

**Per-word choreography (all kinetic styles share these phases; times relative to the word's start `t0` and end `t1`):**
1. **Pre-roll (−120 ms → 0):** ghost brightens 34 % → 44 %, tracking loosens +0.5 %.
2. **Onset (0 → 180 ms):** scale 0.92 → 1.06 (`backOut`), blur 4 px → 0, y +6 px → 0, glow rises.
3. **Sustain (t0 → t1):** **karaoke wipe**: a soft-edged (8 % width) horizontal gradient mask moves across the word as it is sung; sung part at full ink/accent, unsung part at the ghost level.
4. **Release (t1 → t1 + 180 ms):** scale 1.06 → 1.0, glow decays to rest.
5. **Rest:** fully sung words sit at 82 % opacity (or shrink to T0 in styles that tag passed words).

**Text rendering quality (MUST):** DirectWrite with grayscale anti-aliasing on transparent/overlay surfaces (no ClearType fringes); cache `IDWriteTextLayout` per phrase; **never scale a cached bitmap by more than ±8 %**: re-layout (or re-rasterize at 2×) beyond that so text never blurs; sub-pixel positioning for animated text, pixel-snapping only for static small text; per-glyph and per-word animation via glyph-run splitting; wipe masks via `PushLayer` with an opacity gradient brush.

## B5. Color bible

**Extraction:** median-cut/k-means on the album art (ignore near-black and near-white), convert to **OKLCH**, cluster by hue, pick a **harmony** (1 dominant hue → analogous ±25–40°; 2 → complementary or split-complement; scattered → fall back to the style's signature palette).

**Role bands (OKLCH; gamut-map to sRGB by reducing chroma, never clipping channels):**

| Role | L | C | Notes |
|---|---|---|---|
| `bg` | 0.05–0.12 | ≤ 0.04 | near-black tinted toward the dominant hue; the base canvas stays true `#000000` where the style says so |
| `ink` | 0.95–0.99 | ≤ 0.03 | warm or cool white |
| `accent1` | 0.72–0.86 | 0.12–0.22 | hero/highlight |
| `accent2` | 0.60–0.78 | 0.10–0.20 | harmony partner |
| `glow1/glow2` | accent + 0.05 L | accent C | for additive light |
| `signal` | 0.62–0.70 | 0.20–0.26 | rare alerts/flashes |

**Blend with style signature (default 70 % signature / 30 % album).** The user's "Match album" slider moves this 0–100 %. Crossfade palettes over **900 ms** on track change. Never output a single flat color across a song: sampled accent hue must vary within the allowed band across phrases (master §3.6).
**Contrast:** hero text ≥ 7:1 against its local background (add soft local darkening, never a box). Never encode meaning by color alone in the Studio.

## B6. Motion bible

**Spring presets (stiffness / damping, mass 1):** `snappy` 520/34 · `smooth` 260/30 · `bouncy` 380/17 · `heavy` 140/26 · `whip` 700/40.
**Durations:** micro 90–140 ms · small 180–240 · medium 320–420 · large 600–900 · cinematic 1200–2400.
**Easings:** `expoOut(t) = 1 − 2^(−10t)` · `backOut` (c1 = 1.70158) · `quartInOut` · `sineInOut`.
**Stagger:** 16–40 ms per word; 8–18 ms per letter.
**Camera rig:** slow dolly-in 0.4–1.2 %/s in verses; handheld micro-sway ±0.15° roll and ±3 px; punch-zoom 1.0 → 1.08–1.14 decaying over 350–500 ms; **shake** `A·e^(−t/τ)·noise` (A ≤ 1.2 % of height, τ ≈ 160 ms); **hit-stop** 60–100 ms on drops.
**Anticipation before a drop (280–600 ms "inhale"):** scale 1 → 0.97, brightness −15 %, vignette +10 %, perimeter light narrows, then the hit.
**Tempo coupling:** motion speed scales with line tempo (words/second); fast lines get snappier springs, slow lines heavier ones.
**No linear motion** anywhere (a test greps for un-eased interpolation).

## B7. The perimeter light bible

The light is the **signature of the product**. It must look like a living, physical light source wrapped around the screen.

**Layers (additive, in linear light):**
1. **Core line:** 1–3 px, brightest, hue-pure.
2. **Near bloom:** 12–40 px falloff.
3. **Far bloom:** 80–220 px falloff (scales with display height).
4. **Haze:** 300–500 px very faint fill (≤ 4 % opacity) for atmosphere.
5. **Corner flares:** extra intensity (+25 %) and a soft anamorphic streak at the four corners.
6. **Shimmer:** fbm noise along arc length, ±6 % brightness, drifting slowly.

**Implementation (recommended):** a **D3D11 HLSL pixel-shader pass** over the whole surface (precompiled `.cso`, fallback to the D2D effect path if shader creation fails). Per pixel: signed distance `d = sdRoundBox(p − c, halfSize, cornerRadius)`; inward glow = `exp(−|d| / depth)` summed over the layers above; **arc-length `s`** of the nearest boundary point, computed piecewise (inner rectangle `I = [−h + r, h − r]`, `c = clamp(p, I)`: if `p` differs from `c` in one axis it is on a straight edge and `s = edgeStart + coordinate`; if in both it is on a corner arc, `θ = atan2(p − c)` and `s = cornerStart + r·(θ − θ0)`). Lobe `k` center `s_k(t) = (s0_k + dir·(P/T_rev)·t) mod P`; wrapped distance `Δ = min(|s − s_k|, P − |s − s_k|)`; lobe `= a_k·exp(−Δ²/(2σ_k²))`, multiplied by the multi-harmonic term `(1 + 0.25·sin(2π·3s/P + φ_k) + 0.12·sin(2π·7s/P + ψ_k))`. Color = palette sampled by `(s/P + t·drift)` with the first color repeated at the end for a seamless loop. Output through tone-map and dither.

**Modes:** *Orbit* (default; 3–6 lobes circling) · *Pulse* (Music Sync: bass → thickness/glow, mids → hue drift, highs → shimmer, beat → traveling kick) · *Chase* (a single bright comet with a long tail) · *Breathe* · *Static* · *Cinematic* (very slow, large lobes + heavy haze).
**Defaults:** 4 lobes, **12 s per revolution**, clockwise, σ = 6–14 % of the perimeter, depth 140 px @1080p, intensity 1.0.
**Drop / build / beat** (see master §4.5): drop surge `×(1 + 1.2·D)` amplitude, `×(1 + 0.8·D)` depth, `×(1 + 3·D)` speed plus a one-shot shockwave sweep; build narrows lobes and raises speed ×`(1 + 0.6·B)`; beat adds a small traveling kick.

**Presets (thumbnails in Studio):**
| Preset | Palette |
|---|---|
| Aurora | `#5FFFD0` → `#8A6BFF` → `#FF8FD0` |
| Neon Rim | `#FF4FD8` → `#4F7BFF` |
| Sunset | `#FFB36B` → `#FF6B8E` → `#7B5BFF` |
| Ice | `#8EE8FF` → `#DDF3FF` → `#5B6BFF` |
| Ember | `#FF3B2E` → `#FF8A2E` → `#FFD27A` |
| Prism | full OKLCH hue ramp at L 0.78, C 0.15 (subtle) |
| Album | auto from the cover (default) |

**Match test:** side-by-side with the reel frames in `references/`: lobe width, corner wrap, softness and color richness must be at least as good.

## B8. Depth and camera bible
**Planes:** P0 background (parallax 0.15–0.25, blur 6–14 px, luminance ×0.25) · P1 midground (0.55–0.7, blur 0–3 px) · P2 foreground (1.0, sharp) · P3 near-foreground bokeh (1.3–1.6, blur 14–30 px, α .15, rare). **Depth of field:** the hero's plane is in focus; other planes blur by `|z − z_focus|·k`. Camera moves per section: Verse = slow dolly + sway; Build = push-in + roll tighten; Drop = punch + shake + whip; Chorus = wider, brighter, slight orbit; Bridge = near-still; Outro = slow pull-out.

---

# PART II: THE 13 STYLES

> **Canonical QA timestamps** (defined by Demo Fixture v2, master §4.7): K1 4 s intro · K2 14 s early verse · K3 26 s dense verse line · K4 38 s build · K5 45.2 s **drop** · K6 52 s chorus start · K7 66 s hook repeat · K8 80 s verse 2 · K9 95 s breakdown (quiet) · K10 101.2 s **drop 2** · K11 110 s final chorus · K12 130 s outro. Each style lists what these frames **must show**.

## S1. Ship
**Feel:** a poster wall in 3D, a typographic editorial that drifts through space.
**Layers:** P0 faint oversized ghost words (blur 10, α .08) · P1 mid words (smaller, α .6) · P2 active words sharp · P3 rare bokeh specks.
**Type:** Anton (hero/large), Inter Tight (medium/small), Playfair Display *Italic* for occasional accent words. Importance-driven T1–T4.
**Layout archetypes** (phrase-seeded, never the same twice in a row): *Diagonal Cascade* (words step down-right at 12–18°), *Editorial Split* (hero left half, small text right column), *Staggered Depth Stack* (words at different z, front ones huge), *Poster Grid* (3×2 cells, one giant), *Center Burst* (hero center, words radiate), *Vertical Column* (rotated 90° hero with horizontal text).
**Choreography:** words land from z +140 → 0 with `backOut`, 280 ms, blur 6 → 0; older words recede and dim to P1/P0; camera drifts on a slow dolly with yaw/pitch sway ±4°; each new phrase glides the camera to a fresh wall region. **Drop:** the focal word punches forward (scale 1.35 → 1.0, 2-frame flash), wall camera lunges, grain spikes.
**Key frames:** K1 faint ghost title only · K3 dense multi-tier layout (≥ 4 tiers) · K5 hero slam + flash · K9 sparse, near-still · K12 words dissolving back into the wall.
**Never:** alternating left-right, same archetype consecutively, uniform sizes.

## S2. Fisheye
**Feel:** reading lyrics through a glass sphere; the focused word is gigantic, the rest curve away.
**Layers:** P0 curved faint context words · P1 neighbors on the lens arc · P2 focus word.
**Type:** Syne 800 (focus), Inter Tight 500 (neighbors).
**Behavior:** the focus word **swells to 15–22 % of display height** (importance and drop scaled, width-clamped to ≤ 86 %); neighbors follow `s(i) = e^(−0.55·|i|^1.3)` with y-compression, perspective `rotateX`, opacity and blur falloff; previous/next words form a **curved arc**, not a flat column. Barrel distortion `r' = r(1 + k·r²)`, `k` animated 0.35–0.6 with the vocal rhythm; chromatic aberration at the rim only. Spring scroll (300/28). **Drop:** lens punches inward, focus word overshoots to the max tier, rim flares.
**Key frames:** K2 clear 4-word arc with a huge focus word · K5 max-size focus + rim flare · K9 a single large word on a calm lens.
**Never:** a flat vertical stack; uniform neighbor sizes.

## S3. Visual (big words + emoji)
**Feel:** a joyful, loud, confident title card.
**Layers:** P0 soft color wash (album-tinted, α .06) · P1 oversized ghost emoji (α .05) · P2 the stack.
**Type:** Bricolage Grotesque 800 (T3/T4), Nunito 700 (T1/T2). **Importance-driven sizes: not uniform.**
**Layout:** pack words into rows (2–4 per row) with rows centered; hero word 15–22 % of height; emoji slot beside each word that has one (0.92× cap height; leads the word on alternate rows; single-word lines put the emoji above at 1.4×).
**Icon styles:** *Fluent 3D* (default, bundled MIT PNGs), *Color emoji* (DirectWrite Segoe UI Emoji with `EnableColorFont`), *Cute vector* (original Direct2D set). Family-friendly filter on by default.
**Choreography:** emoji pops (0.4 → 1.15 → 1, ±8°, spring 420/18), idles with a ±2 px bob (phase seeded by word), ghosted (α .14, grayscale) before it is sung; staggered line exit (24 ms/word: rise 14 px, blur, fade); faint next-line peek. **Drop:** all emoji pop together, hero word slams to 22 %.
**Key frames:** K3 rows with ≥ 3 tiers and emoji beside nouns · K5 slam · K6 vibrant palette shift · K9 one huge word + one huge emoji.
**Never:** same-size words, emoji on stopwords, emoji at mixed baselines.

## S4. Fisheye Visual
Fisheye (S2) with S3's icons inside the distorted layer: icons scale with their word, bulge with the lens, and keep crisp edges via 2× rasterization. Palette and Look as Fisheye plus the Visual wash. **Key frames** as S2 with icons visible on every noun/verb.

## S5. Codestyle
**Feel:** a grand, cinematic code editor projected in the dark.
**Layers:** P0 faint distant lines (blurred, α .12) · P1 lines near the cursor · P2 active line · gutter + caret.
**Type:** JetBrains Mono at **4.5–7 % of display height** (never tiny); line numbers T0.
**Templates (≥ 8, deterministic per phrase, never back-to-back):** async pipeline · shader pass (`float4 MainPS`) · `struct Constellation` · event stream · LINQ/lambda chain · Python decorator · Rust `match` · SQL query · JSON/YAML config · Haskell/Lisp expression. Lyric words are string literals typed in sync (character-by-character within each word's duration). Indentation, bracket style and comment text vary with the template.
**Look:** "Obsidian Aurora" syntax palette (master §4.2), subtle luminance glow on keywords, soft **active-line aura**, blinking **red block caret** (`#FF3B4E`, 530 ms), camera-focus scroll with depth-of-field blur on distant lines, line-number gutter, minimal minimap on the right at α .15.
**Drop:** caret flashes, active line pulses, a brief "compile" accent sweep across the canvas, perimeter light surges.
**Key frames:** K2 template A · K3 template B (visibly different structure) · K5 compile sweep · K7 a *third* distinct template · K9 near-empty editor with a blinking caret · K12 a closing `}` and caret fade.
**Never:** the same snippet shape twice in a row; small text; a gray background.

## S6. Codestyle Visual
S5 plus: a **vibrant emoji/glyph gutter** (icon per token or line using the chosen Icon Style), a floating frosted code frame with a 1 px specular edge, and a reactive aurora backdrop (two slow-moving radial blobs in `accent1/accent2` at α .10). Icons sit as inline "hint chips" at the end of tokens. **Key frames** as S5 with icons visible and the frame legible against the aurora.

## S7. Branches
**Feel:** a mystical forest from a fantasy film; branches *write* the lyrics.
**Growth:** recursive with tapering thickness (trunk 3 % → twig 0.15 % of height), curvature noise, phototropism, per-phrase seed; words sit on branches and light at their sung time; blossoms/leaves **bloom with a spring** at word nodes. Three planes: blurred foreground branches (α .5, blur 10), the main tree, faint fog-hazed background trees.
**Themes (selectable; "Auto" picks by song seed):**

| Theme | Palette | Particles and signature |
|---|---|---|
| Sakura | bg `#08050A`; bark `#2A1A1F`→`#4B2B32`; blossoms `#FFC9DA` `#FF9DBB` `#FFE3EC` | Petals drift with flutter (3-axis skew), slow fall, gusts on drops |
| White Rainforest | bg `#05080A`; ivory `#F2F4EE`; silver `#C9CFC8`; emerald `#5FE3B0` | Layered mist, light shafts, floating pollen |
| Magical Glowy | bg `#04030C`; cyan `#6AE9FF`; violet `#9B6BFF` | Bioluminescent pulses travel along branches; floating spores |
| Golden | bg `#0A0703`; bark `#6B4A12`→`#FFD27A` `#FFB347` | Warm dust motes, gilded highlights |
| On Fire | bg `#0A0503`; charred `#1A0D0A`; embers `#FF5A1F` `#FFB347` | Rising sparks with flicker, heat-shimmer displacement |
| Moonlit Silver | bg `#03060D`; `#DDE6F5` `#8FA3C4` | Cool moon halo, faint fireflies, silver rim light |

**Type:** Fraunces *Italic* 600 (sung word labels, tiers T2–T4), Inter Tight 400 (T0 labels).
**Drop:** a wind gust and a bloom burst (petals/spores/embers surge, branches sway 2×). **Key frames:** K2 a single young branch · K3 a full, lit branch with ≥ 3 type tiers · K5 particle burst · K9 a still, silent tree · K12 particles settling.
**Never:** identical trees, uniform label size, fully static particles.

## S8. Web
**Feel:** delicate silk in moonlight.
**Structure:** **Verlet strands** with tension and wind sway; irregular spoke angles and lengths; a **spiral capture thread** (not perfect rings) with catenary sag; dew-drop nodes with glints; a few out-of-focus background threads.
**Type:** Instrument Serif (hero/large), Inter Tight 500 (small); words follow their strand's angle.
**Choreography:** as a word is sung its strand **pulls tight** (damped-sine vibration), lights up, and a **light pulse travels** along it to the web; per-phrase variation in spoke count (5–11), angular spread, ring sag and center offset. Line end: the web slackens and drifts away. **Drop:** a shockwave ripple crosses the whole web, all dew drops flash.
**Key frames:** K2 a 6-spoke web · K3 a larger irregular web · K5 ripple · K9 a lone strand with one dew drop.
**Never:** perfect symmetry, identical webs, rigid straight lines.

## S9. Constellation
**Ground truth:** the reference frame (hero "stars" + ringed sparkle + tiny labeled stars + hairline links), **upgraded**.
**Active node:** a razor-sharp 4-point luminous star (long thin cardinal spikes, short diagonal micro-spikes) with a **multi-stop dusty-rose fairy aura** (radial gradient: core `#FFFFFF` → `#FFD6E3` → `#FFB3C7` α .55 → `#E8869F` α .18 → transparent), additive, breathing ±8 % over 2.6 s, with **drifting stardust particles** orbiting and rising from it. **No hard ring, no opaque disc.**
**Connector with afterglow:** the 1 px hairline (white ~35 %) draws with `expoOut`; a luminous head travels its length leaving a **fading rose-tinted trail** (~400 ms decay, 6–10 % peak).
**Type:** Inter Tight 800 hero (T3/T4, 15–22 % or per importance) with white/rose bloom and a faint chromatic fringe, anchored ≤ 0.4× cap-height from its star on the side opposite the line's travel direction; occasional Instrument Serif *Italic* for emphasized words; past words shrink to T0 labels beside small gray stars. Line end: hold ~600 ms then twinkle-out dissolve.
**Layout:** Poisson-disc seeded; each phrase uses a **different constellation shape** from a deterministic set (zig-zag, arc, "W", spiral-ish, cross, fan).
**Background:** two or three parallax layers of ultra-faint twinkling dust and a 2–3 % album-tinted nebula wash.
**Drop:** every star flares once, trails brighten, aura swells 1.6×, then settle.
**Key frames:** K1 sparse dust and a tiny title · K2 two stars and the first trace · K3 an 8-word constellation, hero ≥ 15 % · K4 stars tighten, aura swells · K5 flare and bright trails · K7 hook repeat with a *different* shape · K9 an almost empty sky with one word · K12 dissolve to dust.
**Never:** hard circles, flat pink fills, identical shapes, small hero text.

## S10. Action Crime Thriller (flagship, 10× effort)
**Feel:** a noir/tactical thriller title sequence. Tension from design, framing and rhythm: **no weapon imagery, no gore**.
**Palette:** bg `#000000`; off-white `#ECE9E1`; signal red `#FF2A2A`; amber `#FFB020`; steel `#7A8CA5`.
**Type:** Anton/Bebas Neue (hero, T3/T4), Inter Tight 600 (small), JetBrains Mono (metadata).
**Layers:**
- **Background:** slow-parallax dossier grid, thin red/amber **target-lock reticles** that acquire and release, directional light streaks, dust in beams, faint scanlines, drifting redaction bars.
- **Midground:** high-contrast callout cards (`EXHIBIT 0417`, `CAM 03`, `REC ●`, timestamps ticking with the song clock, fake coordinates, `CLASSIFIED` stamps), **kinetic framing brackets** snapping around the active word, thin leader lines.
- **Foreground:** razor-sharp kinetic type with an **impact slam** (scale 1.35 → 1.0 overshoot, 2-frame white flash, decaying camera shake, chromatic split).
**Shots (≥ 8; chosen by seed + section; never the same twice in a row):** Target Lock · Evidence Board (pins with string connections between words) · Surveillance Feed (timestamp, noise) · Case-File Stamp · Timeline Scrub (ticks + playhead) · Coordinates Ping (radar sweep) · Heat Signature (thermal-gradient words) · Redaction Reveal (black bars wipe off the word).
**Sections:** *Verse* investigative cut-ins, slow push · *Build* vignette tightens, heartbeat pulse, reticles close in with `BuildAmount` · *Drop* **freeze-frame hit (~80 ms)**, punch-zoom, shockwave ring, red/amber flash, perimeter surge · *Chorus* full three-layer intensity · *Bridge* near-still, a single redaction reveal · *Outro* fade to a redacted file.
**Key frames:** K2 Target Lock · K3 Evidence Board · K4 tightening reticles · K5 freeze-frame slam · K7 a different shot than K6 · K9 Redaction Reveal · K10 slam #2 · K12 stamped file.
**Never:** weapons, gore, constant glitch, unreadable lyrics, flashes faster than 3 Hz.

## S11. Native Design (Messages)
**Feel:** a beautiful, original dark message thread with real depth.
**Palette:** bg `#000000`; incoming `#26252A`; outgoing periwinkle gradient `#7B93FF` → `#3F6BF5`; text `#F2F2F7`; secondary `#8E8E93`. Inter 400/600.
**Depth (spring physics):** L0 active bubble (scale 1, α 1, slight tilt parallax) · L1 previous (scale .94, blur 2 px, α .7) · L2 (scale .88, blur 5 px, α .4) · L3 (scale .80, blur 10 px, α .2); subtle beat-driven parallax tilt.
**Behavior:** typing-indicator bubble morphs into the line; words light bold as sung; cream text for the singer and cool blue-gray replies for backing vocals; reactions pop on repeated hooks; timestamps and "Delivered/Read"; a location card as in the reference video.
**Rich card transitions (rate-limited: ≤ 1 payment sheet, 1–2 game cards, 1–2 map pins per song; triggered by section changes, instrumental gaps and place names):**
- **Payment sheet (original, no Apple branding):** a bottom sheet springs up with original card artwork, an amount from the line hash, a face-scan-style pulse, a ring-drawn ✓ "Done", then collapses into a "Payment sent" bubble.
- **Game card (original, no GamePigeon branding/art):** an inline "Game" bubble with original illustrations (a pool table with racked balls, a cup triangle, a letter grid) that **expands into a mini-screen** for 2–3 s (balls roll, a ball lands in a cup, a path traces **lyric words** through a letter grid) then collapses into a "You won" bubble.
- **Map pin (procedural, fictional, dark, 2.5D):** a bubble morphs into a mini-map card, a pin drops with squash-and-bounce, the camera eases in, an ETA chip counts down, then it returns to the thread.
**Key frames:** K2 two bubbles with visible depth layers · K4 typing indicator · K6 payment sheet or game card · K7 reactions on the hook · K9 map pin card · K12 "Read".
**Never:** flat single-layer bubbles, Apple logos/marks, GamePigeon names or art.

## S12. Native Design Money
Same depth model and Inter/Space Grotesk typography. Palette: bg `#000000`; green `#2FE07A`; ink `#F5F7F6`; card `#101412`. A payment-feed list: avatar/emoji, "You paid *Artist*", amount from the line hash, memo = lyric with word lighting; green ✓ micro-animation; a **running total that counts up** with tabular figures; depth-stacked history; a payment-sheet moment on the first chorus. **Key frames:** K3 stacked rows with depth · K6 sheet · K11 a large running total.

## S13. Mixed (adaptive multi-style)
A deterministic, **song-seeded state machine** orchestrating Fisheye, Visual, Codestyle, Web, Constellation, Native Design (optionally Action Crime Thriller on drops).
**Section → style weights:** Intro → Constellation/Web · Verse → Codestyle/Native Design/Visual · Pre-chorus/Build → Web/Fisheye (tightening) · Drop/Chorus → Fisheye/Constellation/Visual (big, bold) · Bridge → Native Design/Codestyle · Outro → Constellation.
**Rules:** min dwell 6 s, max 20 s; never repeat a style consecutively; all six styles appear in a typical 3-minute song; a drop forces a "big" style within ≤ 200 ms; deterministic from `(songSeed, sectionIndex)`.
**Transitions:** shared-element morph (a word flies from its position in style A to its slot in style B) where possible; otherwise a depth push (outgoing scales back and blurs while incoming scales up), a zoom-through, or a glitch-cut on drops. A plain fade only for calm sections. Mixed interpolates LookProfiles during each transition and re-seeds palette emphasis per section.
**Key frames:** K1 Constellation · K3 Codestyle · K4 Web tightening · K5 Fisheye slam · K6 Visual · K9 Native Design · K10 Fisheye/Constellation · K12 Constellation.

---

# PART III: THE STUDIO UI DESIGN SYSTEM (WPF)

**Goal:** the Studio must feel like Lumn/Verci: dark, atmospheric, calm and precise. *No default WPF control may be visible anywhere.*

## U1. Design tokens (`Themes/Tokens.xaml`, a single ResourceDictionary)
**Color:** `Bg0 #050608` (frame) · `Bg1 #0A0B0F` · `Bg2 #10121A` · `Glass rgba(255,255,255,.045)` · `GlassHi rgba(255,255,255,.075)` · `GlassPop rgba(18,19,26,.86)` · `Stroke rgba(255,255,255,.08)` · `StrokeHi rgba(255,255,255,.16)` · `Text1 rgba(255,255,255,.94)` · `Text2 rgba(255,255,255,.64)` · `Text3 rgba(255,255,255,.40)` · `Accent` (live from palette; default gradient `#FF8FA8` → `#8A7BFF`) · `Ok #5BE3A1` · `Warn #FFC857` · `Err #FF6B6B`.
**Radii:** 8 / 12 / 16 / 20 / pill. **Spacing:** 4-pt grid (4, 8, 12, 16, 24, 32). **Elevation:** no heavy shadows; use a 1 px inner top highlight (`rgba(255,255,255,.07)`) + hairline stroke; floating panels get one soft `0 24 60 rgba(0,0,0,.55)`.
**Type:** Inter (UI): 11 / 12 / 13 / 15 / 20 / 28; section labels 11 px uppercase +0.08 em `Text3`; a display wordmark in Instrument Serif. Sentence-case, calm microcopy, no exclamation marks.
**Motion:** durations 120 / 180 / 260 / 420 ms; spring-like easing via `ExponentialEase`/custom `SpringEase` and `CompositionTarget.Rendering` for physics-driven controls; reduced-motion respected.

## U2. Window, canvas and layout
- Custom chrome (`WindowChrome`), 20 px outer radius, deep-obsidian `Bg0`, optional DWM Mica/Acrylic backdrop where available (flat fallback).
- **Design canvas: 1280 × 720 DIP** (this is 1366×768 @ 100 % minus the taskbar *and* 1920×1080 @ 150 %). **Everything must fit with no clipping.** Default window 1120 × 700, minimum 960 × 600. A compact breakpoint (< 1040 DIP wide) turns the inspector into a slide-over drawer.
- **Ambient light spill:** behind the preview and softly across the window: a slow, drifting, **pre-rendered, blurred, low-res album-tinted bitmap** (not a live `BlurEffect`), crossfading over 900 ms on track change. Panels sit on top as semi-transparent glass so they always have something rich to "blur".

```
┌ TOP BAR 48 ───────────────────────────────────────────────────────────────┐
│ ◐ afterlight    ● Spotify · Neon Orchard — Demo Artist   [Show lyrics ◉] [⛶ Fullscreen]  – ▢ × │
├──────────────────────────────────────────────┬────────────────────────────┤
│ PREVIEW STAGE  (16:9, radius 20, ambient)    │ INSPECTOR  340             │
│   ◀   Constellation   ▶     [Select] [Pin]    │ Style · Type · Color ·     │
│                                              │ Light · Screens · Looks     │
├──────────────────────────────────────────────┤ ┌ contextual controls ┐     │
│ STYLE RAIL (13 cards, snap, full names)       │ │ …                    │     │
├──────────────────────────────────────────────┴────────────────────────────┤
│ NOW PLAYING 64:  [art] title / artist   ⏮ ⏯ ⏭   ━━━●━━━━  1:42 / 3:21      │
└───────────────────────────────────────────────────────────────────────────┘
```

## U3. Component specs
Build every component as a styled custom control (own `ControlTemplate`, no system chrome), with keyboard support, UI Automation names, visible 2 px accent focus rings (offset 2 px), and states: default / hover / pressed / focus / disabled / loading. Provide a dev-only **Component Gallery** window (`--gallery`) showing all of them, screenshot-tested at 100 % and 150 %.

| Component | Spec |
|---|---|
| **GlassPanel** | `GlassPop` fill, `Stroke` hairline, 1 px inner top highlight, radius 16–20, padding 16. |
| **PillButton** | Heights 28/36/44; variants `Primary` (white fill, black text), `Glass`, `Ghost`, `Danger`; icon + label; loading spinner without width change. |
| **IconButton** | 36 px circle, `Glass`, 18 px icon, active = accent ring + brighter fill, tooltip with optional key chip. |
| **FullscreenButton** | Pill with ⛶ icon + "Fullscreen", sits right of **Show lyrics**; tooltip "F11". |
| **ToggleSwitch** | 44×26, 22 px glass thumb, on = accent (or blue), spring slide; `ToggleRow` (label + description + switch). |
| **SliderPlus** | 3 px track, 18 px glass thumb, filled part in accent, live value bubble while dragging, end icons (e.g. small→large sun), double-click to reset, log-scale option (for seconds-per-revolution). |
| **Stepper** | `−  value  +` with 28 px dark circular buttons; clamps; label slides on change. |
| **Dropdown** | Pill showing value + chevrons; glass popup list with ✓ on active, hover highlight pill, type-ahead, Esc to close. |
| **SegmentedControl** | Glass track with a sliding highlight pill. |
| **TabStrip** | Inspector tabs with a sliding underline/pill indicator, `Ctrl+1…6`. |
| **StyleCard** | 176 × 128: live mini-preview (16:10), name under it, **full name never truncated** (wraps to 2 lines), selected ring in accent, pinned/“On screen” badges, hover lift 2 px / 160 ms. |
| **StylePreviewStage** | 20 px radius black stage hosting the live renderer, ◀ ▶ arrows (slide + crossfade), caption + one-line description. |
| **ColorWheel + ColorWell** | Smooth 60 fps HSV/OKLCH wheel 176 px with ring-thumb, brightness slider (small-sun → big-sun), hex input, album swatches, recent colors. |
| **PaletteStrip** | Seven role swatches (`bg, ink, accent1, accent2, glow1, glow2, signal`) with hover tooltips, live from the current song. |
| **LightPresetCard** | Thumbnail (a looping mini orbit) + name; selected ring. |
| **WeightSplit** | Two-ended bar with a draggable divider and live percentages. |
| **MonitorMap** | Scaled diagram of the real display arrangement with number badges, "Primary" tag, click to toggle routing, hover **Identify** (flashes a large number on the real display for 1.5 s). |
| **LevelMeter + DropLamp** | Live FFT bar-meter, plus a lamp that glows when a drop is detected (for tuning Drop Emphasis). |
| **SeekBar** | 4 px bar growing to 6 px on hover, accent thumb on hover, time bubble, click-to-seek. |
| **TransportControls** | ⏮ · −15 s · ⏯ (56 px, icon morph) · +15 s · ⏭. |
| **StatusDot / Badge / Kbd / Tooltip / Toast / Dialog / Skeleton / EmptyState** | Per the glass recipe; toasts bottom-center (e.g. "Style: Constellation"); empty state = a drifting dot constellation + calm copy. |

## U4. Inspector tabs
- **Style:** Select / Pin, style option strip (contextual): *Branches → Branch Theme (thumbnail grid + Auto)*; *Visual family → Icon Style (Fluent 3D / Color emoji / Cute vector), Density, Family-friendly*; *Codestyle → Language/Template variety*; *Constellation → Star density, Line brightness*; *Native Design → Show reactions, Show rich cards, Card frequency*; *Mixed → Transition style, Allowed styles*.
- **Type:** Size (50–200 %), hero scale (0.8–1.2×), weight contrast, font pairing override (per-style default / alternatives), reset.
- **Color:** Match album (0–100 %), PaletteStrip, custom Lyric / Highlight / Secondary wells, Reset colors.
- **Light:** master switch · preset cards · **Mode** dropdown · **Rotation** switch · **Seconds per revolution** (3–60 s, log) · **Direction** segmented · **Lobes** stepper (1–6) · Thickness · Glow · Intensity · **Drop Emphasis 0–200 %** · **Drop timing offset** (−150…+150 ms) · Build response · Palette source · LevelMeter + DropLamp · **Flash safety** switch.
- **Screens:** MonitorMap with per-display routing, auto-routing indicator, docking state (3 → 1 → 3), Position (Center / Lower third / Left / Right) + Margin, Keep awake, **Fullscreen**.
- **Looks:** save/apply/rename/delete named presets (style + options + type + color + light), with thumbnails; import/export JSON.

## U5. Fullscreen and its HUD
Enter instantly (F11 or the button) into an opaque `#000000` stage on the chosen display. **The HUD is drawn by Direct2D on the same surface** (or a `WS_EX_NOACTIVATE` topmost layered window), never by a WPF child (airspace issues). A glass bottom bar (art, title/artist, transport, seek, style chips, light toggle, **Exit**) fades in on mouse move and out after **2.5 s**; the cursor hides with it. A one-time hint "Esc to exit" appears for 3 s on first use. **Esc** exits cleanly and restores the previous routing state.

## U6. Tray flyout and menu
Restyle the tray menu to match: a custom, glass, 260 px flyout with a pulsing glyph while lyrics are live; sections *Open Studio · Styles (pinned) · Show lyrics · Fullscreen · Lighting (on/off, preset) · Keep awake · Start minimized · Quit*. ↑ ↓ Enter Esc navigable. Opening the Studio from the tray lazily creates a fresh window (master Stage 1B).

## U7. UI motion
Tab indicator slides (260 ms); inspector content crossfades with a 6 px rise; preview stage style-change = slide + crossfade (320 ms); card hover lift 2 px (160 ms); selection ring travels between cards (spring `smooth`); ambient spill crossfades (900 ms); toasts rise 12 px and fade; skeleton shimmer 1.4 s. Nothing animates `Width/Height` per frame on large layouts; prefer `RenderTransform`/opacity.

## U8. UI performance and accessibility
- **RAM/CPU:** one shared preview renderer round-robins StyleCard updates at 12 fps, paused for off-screen cards, **all released on Studio close**; no live `BlurEffect`/`DropShadowEffect` on frequently updating content (use pre-rendered bitmaps); freeze brushes; virtualize long lists.
- **A11y:** every control has a UIA name/role; full keyboard navigation (Tab order matches visual order); focus rings; text ≥ 11 px with ≥ 4.5:1 contrast; Windows High Contrast and reduced-motion honored; no information by color alone.

## U9. Microcopy
Short, calm, specific: "Show lyrics", "Fullscreen", "Seconds per revolution", "Drop emphasis", "Match album", "Looks". Hints: "Higher values make drops hit harder." Empty state: "Play something in Spotify." Errors say what to do next.

---

# PART IV: SHOWCASE ASSETS

## R1. Showreel and README visuals
After the final stage, produce a **45 s, 1080p60 showreel** (`docs/showreel/afterlight-showreel.mp4`, uploaded as a Release asset, not committed): 0–5 s perimeter-light orbit over black with the wordmark; 5–35 s fast cuts through Constellation, Action Crime Thriller, Fisheye, Native Design, Branches (Sakura), Visual and Mixed on their key moments including a drop; 35–45 s Studio walkthrough (style rail, light tab) and Fullscreen entry. Also: a **1280 × 640 social-preview PNG**, a hero screenshot, a style gallery grid, and 3 short MP4 clips for the README (small, hosted as Release assets). All visuals are rendered from the app itself via the CLI.
