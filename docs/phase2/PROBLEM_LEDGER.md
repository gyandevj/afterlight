# Phase 2 Problem Ledger

> Status values: `open` · `reproduced` · `fixed` · `verified`
> **"Verified" only when the evidence pack shows it fixed and guarded by a test.**

| ID | Problem | Status | Evidence | Guarding Test |
|---|---|---|---|---|
| P-01 | Overall visuals/aesthetics were not good; nothing feels cinematic or premium | reproduced | `docs/phase2/qa/*/contact-before.png`, `docs/phase2/AUDIT.md` | Rubric gate (avg ≥ 9.0, min ≥ 8.5) |
| P-02 | No variation in font sizes (no typographic hierarchy or drama) | reproduced | `docs/phase2/qa/ship/contact-before.png`, `fisheye/contact-before.png`, `visual/contact-before.png` | Type tiers automated test (§3.5) |
| P-03 | Colors were bad (flat, garish or muddy; poor harmony and contrast) | reproduced | `docs/phase2/qa/*/contact-before.png` | Palette-matrix & OKLCH band tests (§3.5) |
| P-04 | The perimeter light does not travel around the screen | verified | `docs/phase2/qa/perimeter-light/contact-light.png`, `light-45s.mp4` | `PerimeterLightMathAndShaderTests` (Stage 2D) |
| P-05 | Codestyle repeats the same snippet over and over | verified | `docs/phase2/qa/codestyle/contact-after.png`, `CodestyleTemplatePlanner.cs` (10 deterministic templates, zero repeats) | `CodestyleTemplatePlanner_UsesAtLeastEightTemplates_NeverRepeatsConsecutively_AndIsDeterministic` |
| P-06 | "Way too many problems" (umbrella for P-07..P-43) | open | See P-07..P-43 | Full Definition of Done (§8) |
| P-07 | Fullscreen hangs/greys out/crashes; needs one-click Fullscreen (F11 + top-bar button) | verified | `ID3D11Multithread`, `AlphaMode.Premultiplied`, lock-free `_renderGate`, `WM_PAINT`/`WM_ERASEBKGND`, top-bar `Fullscreen` + F11/Esc | `Stage1C_FullscreenEnterAndExit_WithActiveRenderLoop_CompletesWithin250Ms` |
| P-08 | RAM too high (~215–230 MB); closing Studio to tray must unload WPF/previews | verified | `docs/phase2/perf/stage1-memory.md` (WS 255.2 MB → 56.3 MB closed to tray, 39.9–45.0 MB tray+overlay) | `StudioHostBridge.CloseStudioToTray` + live measurement |
| P-09 | No drop awareness; light & scenes must react to bass/transient drops (0–200%) | verified | `WasapiLoopbackAnalyzer.cs`, `DemoFixtureV2.cs`, `t=45.2s` drop surge in `contact-light.png` | `DropDetectorTests` (Stage 2D) |
| P-10 | Constellation: hard circle ring & opaque pink disc; lacks fairy aura, trails, bold hero type | verified | `docs/phase2/qa/constellation/contact-after.png`, `critique-2.md` | `ConstellationPhrasePlanner_UsesAtLeastFiveShapes_AndHeroToBodyRatioAtLeast6To1` |
| P-11 | Emojis not real color; needs Fluent 3D / Color emoji / Cute vector + 150+ lexicon | verified | `docs/phase2/qa/visual/contact-after.png`, `RichIconRenderer.cs`, `IconDictionary.cs` | `IconDictionary_Lexicon_200PlusCases_StopwordsAndUnicodeEmoji`, `RichIconRenderer_AllThreeStyles_RenderNonEmptyPixels` |
| P-12 | Fisheye lacks dramatic variable sizing and steep perspective compression | verified | `docs/phase2/qa/fisheye/contact-after.png`, `critique-4.md` (9.13 avg / 8.8 min) | `Fisheye_OpticalFalloff_HeroToBodyRatioAtLeast6To1_AndSectionContrast` (Stage 3C) |
| P-13 | Codestyle / Codestyle Visual repetitive and small | verified | `docs/phase2/qa/codestyle/contact-after.png` (9.27/9.0), `codestyle-visual/contact-after.png` (9.13/9.0), `critique-4.md` | `Stage3CStyleTests` (Stage 3C) |
| P-14 | Branches needs 6 mystical themes + particles | verified | `docs/phase2/qa/branches/contact-after.png`, `critique-4.md` (9.00/8.6), `Stage3DStyleTests` | Theme/particle tests & QA (Stage 3D) |
| P-15 | Ship and Web feel robotic | verified | `docs/phase2/qa/ship/contact-after.png` (`critique-2.md` 9.00/8.6), `web/contact-after.png` (`critique-3.md` 9.03/8.8), `Stage3DStyleTests` | Layout archetype / Web variation tests (Stage 3D) |
| P-16 | New flagship: Action Crime Thriller (10× effort, multi-layer, drop-reactive) | verified | `docs/phase2/qa/action-crime-thriller/contact-after.png` (1080p) & `contact-after-1366x768.png` (768p), `critique-5.md` (`9.25` avg / `9.1` min, 5/5 perception PASS), `clip-K04-K06.mp4` | `Stage4AActionCrimeThrillerTests` (shot rotation, 3-layer render, FlashLimiter ≤ 3 Hz + ReduceFlashing, determinism) |
| P-17 | Native Design needs Z-depth, refined colors, payment sheet, game cards, 1–2 map pins; remove standalone Map/Notifications | verified | `docs/phase2/qa/native-design/contact-after.png` (`critique-2.md` `9.16/8.9`), `native-design-money/contact-after.png` (`critique-2.md` `9.18/8.9`), 1080p+768p & 60fps MP4 clips | `Stage4BNativeDesignTests` + `Stage4BSettingsMigrationTests` (Stage 4B) |
| P-18 | New "Mixed" adaptive style | verified | `docs/phase2/qa/mixed/contact-after.png` (1080p), `contact-after-1366x768.png` (768p), `critique-2.md` (`9.16` avg / `9.0` min, 5/5 perception PASS), `clip-90s-mixed.mp4` (90 s 60 fps 1080p) | `Stage4CMixedTests` (13-style roster, 6–20 s dwell, zero repeats, 6-style coverage, live drop override, LookProfile + perimeter palette interpolation, K01–K12 + 5 transition modes + 1080p SHA-256 determinism) |
| P-19 | Studio redesign to Lumn/Verci atmospheric polish | open | Baseline Studio uses Phase 1 theme | Component Gallery + 1366×768 / 1080p@150% QA (Stage 5A) |
| P-20 | GitHub push to `https://github.com/gyandevj/afterlight.git`, clean history, verified release | in_progress | `main` pushed; `phase2` branched | Release `v0.2.0` + CI green (Stage 6) |
| P-21 | Rotation units wrong (rev/min vs seconds per revolution, arc-length param) | verified | `PerimeterLightOptions.SecondsPerRevolution` (3–60 s, default 12 s) + `PerimeterArcMath` | `PerimeterArcMath_ComputeLobeCenter_IsContinuousAcrossPerimeterWrap` |
| P-22 | Fullscreen root cause unverified | verified | Confirmed & fixed: missing `ID3D11Multithread`, `AlphaMode.Ignore` on DComp swapchain, `_gate` lock held during `Present()`, unhandled `WM_PAINT`/`WM_ERASEBKGND` | `Stage1C_FullscreenEnterAndExit_WithActiveRenderLoop_CompletesWithin250Ms` |
| P-23 | No objective test for monotony | reproduced | `AllThirteenScenesEdgeCaseTests.cs` | Anti-monotony suite (§3.5) |
| P-24 | No visual QA process | fixed | `PHASE2_PROMPT.md` §3 + `docs/phase2/qa/` | Visual QA Loop per style |
| P-25 | Per-frame allocations / GC stutter risk | verified | `FoundationsEngineTests.BundledFontRegistry_And_PostChain_RenderDeterministically` (`allocPerFrame < 4096 B`) | `FoundationsEngineTests` (Stage 3A) |
| P-26 | Drop detection needs build awareness and no-audio fallback | verified | `LoopbackSignalProcessor` + `InferNoAudioFallback` + `DemoFixtureV2` | `DropDetectorTests` |
| P-27 | Glows clip/band without additive linear-light tone-map + dither | verified | `PostChainRenderer.cs` (AcesLite + IGN dither) + `glow-tonemap-comparison.png` | `FoundationsEngineTests` |
| P-28 | Font pack too narrow | verified | 15 bundled OFL font files in `Assets/Fonts/` + `BundledFontRegistry.cs` + `THIRD_PARTY_NOTICES.md` | `FoundationsEngineTests` |
| P-29 | Emoji look differs across Windows versions | verified | Bundled 63 MIT Fluent Emoji 3D PNGs in `Assets/FluentEmoji3D/` + `THIRD_PARTY_NOTICES.md` | `RichIconRenderer_AllThreeStyles_RenderNonEmptyPixels` (Stage 3B) |
| P-30 | Roster migration (13 styles, removing Map/Notifications → NativeDesign) | verified | Removed `NativeDesignMap` & `NativeDesignNotifications` from `StyleId`, `SceneRegistry`, `StudioTypographyCatalog`; extracted `ProceduralMapRenderer.cs`; added `StyleIdMigration.cs` & `StyleIdMigrationJsonConverter` in `UserSettingsStore` | `Stage4BNativeDesignTests.RosterCleanup_*` + `Stage4BSettingsMigrationTests` (Stage 4B) |
| P-31 | Tests/docs must reflect 13-style roster; README screenshots regenerated | open | Phase 1 README/tests | `Afterlight.Scenes.Tests` + `Integration.Tests` (Stage 5B) |
| P-32 | No cinematic grade (`LookProfile` bloom/halation/grain/split-tone/vignette) | verified | `LookProfile.cs` + `PostChainRenderer.cs` + `tiers-and-pairings.png` | `FoundationsEngineTests` |
| P-33 | Demo fixture too thin (20 s) to showcase styles | verified | `DemoFixtureV2.cs` (135 s, Drop 1 @ 45 s, Drop 2 @ 101 s, 3 palette fixtures) | `DemoFixtureV2_HasRequiredStructureAndCanonicalDrops` |
| P-34 | No quality governor / LOD | verified | `QualityGovernor.cs` (`Ultra`/`High`/`Balanced`/`Low` hysteresis) | `QualityGovernor_HysteresisStepsDownAndUp` |
| P-35 | Text rendering quality (grayscale AA, ±8% scale reuse, OpenType, var-font weight) | verified | `KineticWordChoreographer.cs` + `TextLayoutCache.cs` + `tiers-and-pairings.png` | `WordImportanceScorer_EnforcesStopwordCapAndThreeTiersPerPhrase` |
| P-36 | Perimeter light quality (CPU/D2D stroke vs HLSL SDF shader pass) | verified | `PerimeterLightShader.cs` (D3D11 HLSL SDF + AcesLite + IGN dither) + `contact-light.png` | `PerimeterLightRenderer_RendersOrbitAndDropFrames_WithoutThrowing` |
| P-37 | Photosensitivity safety (`FlashLimiter` + Reduce flashing toggle) | verified | `FlashLimiter.cs` + `SceneFrameState.ReduceFlashing` | `FlashLimiter_CapsAtThreePerSecondAndHonorsReduceFlashing` |
| P-38 | Studio performance (live previews & WPF effects RAM/CPU) | open | Baseline Studio RAM in `stage0-memory.md` | Round-robin 12 fps preview budget (Stage 5A) |
| P-39 | Fullscreen HUD missing or intrusive | open | Not yet implemented | Direct2D auto-hide HUD (Stage 1A/5A) |
| P-40 | Tray menu doesn't match new UI | open | Win32 popup menu in `SystemTrayService.cs` | Restyled 260 px glass tray flyout (Stage 5A) |
| P-41 | Abrupt style switching | verified | `StyleTransitionController.cs` (320 ms depth-push crossfade) | `StyleTransitionController_BlendsOver320Ms` (Stage 3B) |
| P-42 | No showreel / README visuals | open | Missing `docs/showreel/` | Showreel + README clips (Stage 6) |
| P-43 | HDR / mixed-DPI correctness | verified | `Stage1C_MixedDpiAndSurfaceMode_RenderSanity` across 1.0–2.0× DPI | `Stage1C_MixedDpiAndSurfaceMode_RenderSanity` |
| P-U01 | High GPU usage (~50% GPU on RTX 5070 Ti) when running Studio/stage | fixed | Studio preview capped to 1280×720 @ 30 fps (200 ms when paused), skipped when minimized/hidden; TrayWithOverlay GPU = 0% | `StudioWindow` throttling + Stage 3A/5A governor |
