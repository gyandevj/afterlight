# Perception Notes — S13. Mixed (Adaptive Multi-Style Choreographer)

- **Final QA Pass:** Iteration 2 (`critique-2.md`) — **PASS (APPROVED FOR SHIP)**
- **Rubric Score:** **9.16 / 10.0** average · **9.0 / 10.0** minimum (`Motion quality`)
- **Dual-Resolution Parity:** Verified across `1920×1080` (`contact-after.png`, `after/K01.png`–`K12.png`) and `1366×768` (`contact-after-1366x768.png`), plus 90 s 60 fps 1080p `--demo-v2` motion clip (`clip-90s-mixed.mp4`, 158.19 MiB, local gitignored) and all 5 transition stills (`SharedElementMorph`, `DepthPush`, `GlitchCut`, `ZoomThrough`, `CalmFade`).

## Five Perception Tests (All 5 PASS)

1. **Squint Test — PASS:**
   - Every tile K01–K12 exhibits one unmistakable primary silhouette and distinct style-native color world: K01 Constellation starlight crest (`Afterlight (Showcase)`), K02 Visual golden poster, K03 Codestyle indigo SQL, K04 Web silver-blue tension, K05 Fisheye amber Drop 1 slam, K06 Visual gold chorus, K07 Constellation rose-lavender `shines`, K08 Codestyle cyan-indigo YAML, K09 Native Design cobalt coastal map card, K10 Fisheye crimson-magenta Drop 2 slam, K11 Visual emerald-rose final chorus, K12 Constellation twilight outro.
2. **Grayscale Test — PASS:**
   - All 12 frames maintain clear luminance hierarchy without relying on hue alone. Unsung Visual words (`signal`, `home` on K02; `tonight` on K06) and past Constellation words (`Afterlight` on K07; `Fade`, `slowly` on K12) clear ≥ 4.5:1 contrast while remaining clearly subordinate to active heroes.
3. **Thumbnail Test (160×90) — PASS:**
   - Every tile reads cleanly as its distinct style archetype at 160×90 with zero empty tiles, zero ghosted collision bars, and clear visual progression from quiet Constellation intro through builds, two distinct drops (K05 warm amber vs K10 crimson-magenta), breakdown map (K09), and starlight outro (K12).
4. **Freeze-Frame Test — PASS:**
   - All 12 canonical timestamps (K01–K12) and all 5 matched-timestamp mid-transition captures (`morph`, `depth`, `glitch`, `zoom`, `calm`) stand as clean, intentional frames with zero double/triple-exposed text collisions.
5. **Three-Meter Test — PASS:**
   - Active hero phrases across all 6 orchestrated styles read effortlessly in ≤ 0.3 s at distance, with clean K02 icon-to-word horizontal spacing and zero K10 drop ghosting.

## Iteration Progression
- **Iteration 1 (`critique-1.md` — FAIL, 7.27 avg / 6.4 min, 0/5 PASS):** Flagged blank K01 Constellation intro, double/triple-exposed text collisions in `SharedElementMorph`/`ZoomThrough`/`CalmFade`, lingering Native Design chat bubbles behind K10 Drop 2, static salmon-orange perimeter glow across all 12 tiles, dim unsung Visual words & tight K02 icon spacing, duplicate K06 sun icons, and duplicate K05/K11 Fisheye framing.
- **Iteration 2 (`critique-2.md` — PASS, 9.16 avg / 9.0 min, 5/5 PASS):** Added K01 Constellation Starlight Intro Title Crest, rewrote all 5 transition envelopes as clean non-overlapping cinema handoffs (`150 ms` `GlitchCut` drops finishing ≥ 200 ms before K05/K10), wired `IDynamicLookSceneRenderer.ResolvePerimeterPalette` into `StageCompositor` for true per-section perimeter & OKLCH palette morphing, differentiated K10 Drop 2 into crimson-magenta Fisheye and K11 into emerald-rose Visual, and lifted Visual/Constellation contrast and icon spacing.
