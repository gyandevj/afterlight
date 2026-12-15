# Checkpoint 3A: Core Engine Foundations

## What was done
- **OFL Font Pack & Registry (`P-28`):** Bundled 15 OFL font files (14 families) under `src/Afterlight.Rendering/Assets/Fonts/`, recorded all licenses in [THIRD_PARTY_NOTICES.md](file:///c:/Users/gyand/Desktop/afterlight/THIRD_PARTY_NOTICES.md), and implemented [BundledFontRegistry.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Text/BundledFontRegistry.cs) + [TextLayoutCache.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Text/TextLayoutCache.cs).
- **Core Foundations (`src/Afterlight.Core/`):**
  - [SeedHelper.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/SeedHelper.cs) (`ComputeSongSeed`, `ComputePhraseSeed`)
  - [LookProfile.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/LookProfile.cs) (all Bible B3 profiles + `Lerp`)
  - [OklchColorEngine.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Color/OklchColorEngine.cs) (OKLCH conversions, chroma-reduction gamut mapping, album extraction, role bands, 900 ms crossfade, ≥ 7:1 contrast)
  - [WordImportanceScorer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Typography/WordImportanceScorer.cs) (`T0–T4`, stopword cap, hero rotation)
  - [Motion.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Motion/Motion.cs) & [CameraRig.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/Motion/CameraRig.cs)
  - [QualityGovernor.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Core/QualityGovernor.cs) (`Ultra`/`High`/`Balanced`/`Low` hysteresis)
- **Rendering Foundations (`src/Afterlight.Rendering/`):**
  - [StyleFontPairings.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Text/StyleFontPairings.cs) & [KineticWordChoreographer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Text/KineticWordChoreographer.cs)
  - [DepthPlaneCompositor.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Foundations/DepthPlaneCompositor.cs) (`P0–P3` + DoF blur)
  - [ParticleSystem.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Foundations/ParticleSystem.cs) (pooled, deterministic, 3-axis flutter)
  - [PostChainRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Foundations/PostChainRenderer.cs) & [StageCompositor.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/StageCompositor.cs)
- **Diagnostics, CLI & Scene Lab:**
  - [FoundationsShowcaseRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Diagnostics/FoundationsShowcaseRenderer.cs), [PaletteSamplerRenderer.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Rendering/Scenes/Diagnostics/PaletteSamplerRenderer.cs), [SceneLabWindow.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.Studio/Views/SceneLabWindow.cs) (`--lab`), and `--contact-sheet` / `--out` in [Program.cs](file:///c:/Users/gyand/Desktop/afterlight/src/Afterlight.App/Program.cs).

## Evidence
- **Tiers & OFL Font Pairings:** [tiers-and-pairings.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/foundations/tiers-and-pairings.png)
- **Palette Sampler (Sunset / Teal / Mono):** [palette-sampler-3covers.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/foundations/palette-sampler-3covers.png)
- **Glow Tone-Map Comparison (AcesLite OFF vs ON):** [glow-tonemap-comparison.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/foundations/glow-tonemap-comparison.png)
- **Depth Planes & Particles:** [particles-and-dof.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/foundations/particles-and-dof.png)
- **CLI `--contact-sheet` Smoke Test:** [cli-contact-sheet-smoke.png](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/foundations/cli-contact-sheet-smoke.png)
- **Automated Tests (`141/141` passing, `dotnet test Afterlight.sln -c Release --no-build`):**
  - `Afterlight.Display.Tests`: 17/17
  - `Afterlight.Media.Tests`: 14/14
  - `Afterlight.Scenes.Tests`: 100/100 (`FoundationsEngineTests` included)
  - `Afterlight.Integration.Tests`: 10/10

## Problem Ledger changes
- `P-25`, `P-27`, `P-28`, `P-32`, `P-34`, `P-35`, `P-37` → `verified`

## Honest known issues
- Existing 13 scene renderers still use their Phase 1 implementations until Stages 3B–4C migrate each style onto these foundations.

## Next stage (after you reply "continue")
- Shared contracts (`Contracts.cs`, `SceneFrameState`, `MotionMath`, `WordImportanceScorer`, `OklchColorEngine`, `PostChainRenderer`, `LookProfile`) are ready to freeze for **Stage 3B: Constellation (S9) + Visual (S3) + Fisheye Visual (S4) + Icon System (Fluent 3D / Color Emoji / Cute Vector, 150+ lexicon)**.

## Questions
- None blocking. Ready for `"continue"` to begin Stage 3B.
