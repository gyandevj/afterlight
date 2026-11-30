# Phase 2 Stage 0 Audit (`AUDIT.md`)

**Baseline commit (`main`):** Phase 1 baseline (`124/124` tests passing)  
**References inspected:** `references/image(20261127-033236).png`, `references/image(20261127-033355).png`, `artifacts/ref_frames/*` (extracted from `lumn-hero.mp4`, `snapgram.io_403725866744.mp4`, `snapgram.io_yy54ppdsj2zr.mp4`)

---

## 1. Baseline Measurements

- **Memory (`docs/phase2/perf/stage0-memory.md`):**
  - Studio Open (idle demo, 3 samples): **234.4–235.1 MB Working Set / 192.2–192.6 MB Private Bytes** (confirms **P-08**).
  - Closing Studio (`WM_CLOSE` via UIA): exits the process instead of unloading WPF/previews and staying alive in the system tray (confirms **P-08**).
- **Fullscreen Hang Reproduction (`docs/phase2/perf/stage0-fullscreen-repro.md`):**
  - Clicking `Screen selection and overlay routing` → `Fullscreen (#000000)` via UIA stalled the WPF UI thread for **>10 seconds** before returning (confirms **P-07**, **P-22**).
  - `--smoke-stage --immersive --duration 2` exited cleanly in `2382 ms`, indicating the hang occurs during the live `MultiMonitorStageHost` / `StudioWindow` surface transition rather than standalone immersive startup.
- **GPU Usage (`P-U01`):**
  - User reported **~50% GPU** on RTX 5070 Ti during live desktop use (likely 240 Hz unthrottled stage + live 13-card Studio previews).
  - Baseline idle Studio measurement on this test environment: **3.16% GPU Engine sum** (with Studio open on single display, lyrics off).
- **Render CLI & Test Baseline (`docs/phase2/perf/stage0-frametimes.csv`):**
  - `124/124` xUnit tests pass (`17` Display, `10` Media, `5` Integration, `92` Scenes).
  - All 13 Phase 1 styles rendered `K01..K12` at `1920x1080` + 30 s 60 fps MP4 clips (`docs/phase2/qa/<style>/`).

---

## 2. Honest Phase 1 Rubric Audit (13 Styles)

Rubric dimensions (1–10): **1. Type Hierarchy**, **2. Color Harmony**, **3. Depth/Layering**, **4. Motion**, **5. Composition**, **6. Rendering Polish**, **7. Variety**, **8. Reference Fidelity**, **9. Beat/Drop**, **10. Readability**.  
Gate target in Phase 2: **avg ≥ 9.0, min ≥ 8.5**.

| Style | 1 Type | 2 Color | 3 Depth | 4 Motion | 5 Comp | 6 Polish | 7 Variety | 8 Ref | 9 Drop | 10 Read | **Avg** | Key Visual Evidence (`contact-before.png`) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---|
| **Ship** | 2.5 | 3.0 | 2.0 | 3.5 | 3.0 | 3.0 | 2.0 | 2.5 | 2.0 | 7.0 | **3.45** | `K03–K05`: alternating L/R word stairs with flat pink box behind active word; near-uniform sizing; zero 3D depth planes. |
| **Fisheye** | 3.0 | 3.5 | 2.0 | 3.5 | 4.0 | 3.5 | 2.0 | 2.5 | 2.0 | 7.5 | **3.75** | `K02–K05`: flat vertical stack (`We/fold/the`), no curved lens arc, no 15–22% hero swell, no barrel distortion or rim CA. |
| **Visual** | 2.5 | 3.0 | 1.5 | 3.0 | 3.5 | 2.5 | 2.5 | 2.0 | 2.0 | 6.5 | **3.20** | `K03–K08`: monochrome outline icons in dark circles instead of color emojis; flat size hierarchy. |
| **Fisheye Visual** | 3.0 | 3.0 | 2.0 | 3.5 | 4.0 | 3.0 | 2.0 | 2.0 | 2.0 | 7.0 | **3.45** | Same vertical stack defect as Fisheye + monochrome circle icons; lacks lens warp and color icons. |
| **Codestyle** | 2.0 | 3.5 | 1.5 | 3.0 | 3.0 | 3.5 | 1.0 | 2.5 | 2.0 | 6.5 | **3.05** | `K02–K12`: repeats the exact same `Word.word( a => b, "c")` snippet centered in tiny text; zero gutter/minimap/DoF. |
| **Codestyle Visual** | 2.0 | 3.5 | 1.5 | 3.0 | 3.0 | 3.5 | 1.0 | 2.5 | 2.0 | 6.5 | **3.05** | Identical repetitive snippet to Codestyle with 3 tiny monochrome gutter glyphs; no aurora backdrop or hint chips. |
| **Branches** | 2.5 | 3.0 | 2.0 | 3.0 | 4.0 | 3.0 | 2.0 | 2.5 | 2.0 | 6.0 | **3.20** | `K03–K09`: thin brown/pink stick line with no blossoms/leaves/particles, no theme system, no foreground/background depth. |
| **Web** | 2.5 | 3.0 | 2.0 | 3.5 | 4.0 | 3.0 | 2.0 | 2.5 | 2.0 | 6.0 | **3.25** | `K02–K09`: rigid symmetric polygon web with uniform spoke counts; lacks Verlet sag, dew glints, and pulse travel. |
| **Constellation** | 3.5 | 4.0 | 2.5 | 4.0 | 4.5 | 3.5 | 2.5 | 4.0 | 2.0 | 7.5 | **3.80** | `K05` vs `references/image(20261127-033236).png`: active star has flat pink disc/ring, `moons` hero is ~5% height (needs 15–22%), no rose trail or stardust. |
| **Native Design** | 5.0 | 4.0 | 2.0 | 4.5 | 5.0 | 4.5 | 3.0 | 4.0 | 2.0 | 6.5 | **4.05** | `K03–K10`: incoming bubbles are muddy brown (`#26252A` tinted poorly), single flat layer without Z-depth blur/scale, no payment/game cards. |
| **Native Design Money** | 4.5 | 4.5 | 2.0 | 4.0 | 4.5 | 4.5 | 2.5 | 3.5 | 2.0 | 6.0 | **3.80** | `K03–K11`: small centered card, faint dim lyric text, lacks depth-stacked history, green check animation, and large running total. |
| **Native Design Map** *(to remove)* | 4.0 | 3.5 | 2.5 | 3.5 | 4.5 | 4.0 | 2.0 | 3.5 | 2.0 | 5.5 | **3.50** | `K07–K12`: static dark map card; will be folded into `NativeDesign` as rate-limited 1–2 map-pin transitions (P-17). |
| **Native Design Notifications** *(to remove)* | 4.0 | 3.5 | 2.5 | 3.5 | 4.0 | 4.0 | 2.0 | 3.0 | 2.0 | 5.5 | **3.40** | `K07–K12`: small stacked banner; scheduled for removal in Stage 4B (P-17, P-30). |

**Overall Phase 1 Average:** **3.46 / 10** — directly explains the user's ~3/10 rating.

---

## 3. Ledger Verification Summary

- **Confirmed (`reproduced`):** `P-01`–`P-05`, `P-07`, `P-08`, `P-10`–`P-15`, `P-17`, `P-21`–`P-23`, `P-27`, `P-28`, `P-32`, `P-33`, `P-36`.
- **Newly Logged:** `P-U01` (high GPU usage ~50% on RTX 5070 Ti reported by user; baseline idle Studio measured at 3.16% on single-screen test host; full multi-monitor/240 Hz pacing fix scheduled in Stage 1B/3A/5A).
- **Perimeter Light Observation:** Across all 13 `contact-before.png` sheets, the perimeter light is a faint, static thin edge smear that fails to orbit or wrap corners with layered bloom (confirming `P-04`, `P-21`, `P-36`).
