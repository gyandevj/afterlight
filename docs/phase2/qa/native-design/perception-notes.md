# Perception Tests — S11. Native Design (Stage 4B)

Evaluated across `contact-after.png` (1920×1080), `contact-after-1366x768.png` (1366×768), full-resolution 1080p keyframes `after/K01.png`–`K12.png`, and 30 s 60 fps 1080p motion clip `clip-K04-K06.mp4` (`50.93 MiB`, local gitignored). Verified independently by `qa-director` in [critique-2.md](file:///c:/Users/gyand/Desktop/afterlight/docs/phase2/qa/native-design/critique-2.md).

## 1. Squint Test — PASS
- Every frame K01–K12 resolves to one unified, centered ~60%-width focal column inside `#000000` obsidian with zero dead vertical voids across both 1920×1080 and 1366×768.
- K06's bottom-anchored Payment Sheet, K09's coastal 2.5D Map Pin card, and K11's luminous Arcade Word Trail card each dominate center stage cleanly over recessed backdrop scrims.

## 2. Grayscale Test — PASS
- Desaturating K01–K12 preserves full multi-tier luminance hierarchy: crisp `#FFFFFF`/`#FFF8EB` active bold words, readable `#DCE6FF`/`#B2B6C4` unsung words, distinct L0 → L1 → L2 → L3 Z-depth recession, elevated 68 px reaction tapbacks (K07), 2.5D extruded map blocks & pins (K08/K09), and crisp 4×4 Word Trail letter tiles (K11).

## 3. Thumbnail Test (160×90) — PASS
- Scaling up the thread column (~60% width) and Inter display text (`50 DIP` at 1080p) makes active lyrics, periwinkle vs. dark charcoal bubble alternation, typing indicator (K01/K04), Payment Sheet (`$21.50` + green `✓`), 2.5D map pin, and Word Trail grid unmistakably recognizable at 160×90.

## 4. Freeze-Frame Test — PASS
- All 12 canonical keyframes at **both** 1920×1080 and 1366×768 stand up as refined prestige dark-UI motion stills with zero collisions, zero clipped captions, zero duplicate bubbles behind K09, zero Apple logos/marks, and zero GamePigeon names/art.

## 5. Three-Meter Test — PASS
- All 12 phrases K01–K12 read effortlessly in ≤ 0.3 s from three meters with clear bold active-word emphasis, high-contrast unsung text, readable `"Delivered"` / `"Read"` receipts, and unmistakable `"Silence"` (K09) and `"Afterlight echos wild"` (K11) headlines.
