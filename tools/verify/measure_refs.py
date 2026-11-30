"""Measure RGB hex colors, luminance profiles, and normalized proportions from reference frames."""

from __future__ import annotations

from pathlib import Path
import numpy as np
from PIL import Image


REPO_ROOT = Path(__file__).resolve().parents[2]
REF_DIR = REPO_ROOT / "references"
FRAMES_DIR = REPO_ROOT / "artifacts" / "ref_frames"


def to_hex(rgb: np.ndarray | tuple[float, float, float]) -> str:
    r, g, b = [int(round(float(c))) for c in rgb[:3]]
    return f"#{max(0, min(255, r)):02X}{max(0, min(255, g)):02X}{max(0, min(255, b)):02X}"


def analyze_constellation_png() -> None:
    path = REF_DIR / "image(20261127-033236).png"
    arr = np.asarray(Image.open(path).convert("RGB"), dtype=np.float32)
    h, w, _ = arr.shape
    print(f"=== Constellation Calibration Image ({w}x{h}) ===")

    # Background sample in empty middle-left area
    bg_patch = arr[int(h * 0.20):int(h * 0.28), int(w * 0.35):int(w * 0.50)]
    bg_med = np.median(bg_patch.reshape(-1, 3), axis=0)
    print(f"Camera-recorded dark screen floor: {to_hex(bg_med)} ({bg_med.round(1)})")

    # Active star around (0.23, 0.35) -> search peak around x=[0.18..0.28], y=[0.28..0.40]
    star_roi = arr[int(h * 0.28):int(h * 0.41), int(w * 0.19):int(w * 0.27)]
    lum = star_roi.mean(axis=2)
    py, px = np.unravel_index(np.argmax(lum), lum.shape)
    cy, cx = int(h * 0.28) + py, int(w * 0.19) + px
    print(f"Active star center: px=({cx}, {cy}), norm=({cx/w:.3f}, {cy/h:.3f}), peak={to_hex(arr[cy, cx])}")

    # Radial color samples from active star center
    for r in [0, 2, 4, 6, 9, 12, 16, 20]:
        if cx + r < w:
            c_right = arr[cy, cx + r]
            c_diag = arr[min(h - 1, cy + int(r * 0.7)), min(w - 1, cx + int(r * 0.7))]
            print(f"  r={r:2d}px horiz={to_hex(c_right)} diag(halo/disc)={to_hex(c_diag)}")

    # Hero word "stars" around x=[0.14..0.31], y=[0.43..0.55]
    word_roi = arr[int(h * 0.43):int(h * 0.56), int(w * 0.14):int(w * 0.31)]
    word_lum = word_roi.mean(axis=2)
    p98 = np.percentile(word_lum, 98)
    bright_word_px = word_roi[word_lum >= p98 * 0.9]
    word_rgb = np.median(bright_word_px, axis=0)
    rows_active = np.where(word_lum.max(axis=1) > (bg_med.mean() + 60))[0]
    word_h_px = (rows_active[-1] - rows_active[0] + 1) if len(rows_active) else 0
    print(f"Hero word 'stars': median bright RGB={to_hex(word_rgb)}, height={word_h_px}px ({word_h_px/h*100:.1f}% of H)")

    # Small label "we" around x=[0.42..0.48], y=[0.43..0.49]
    small_roi = arr[int(h * 0.43):int(h * 0.49), int(w * 0.42):int(w * 0.48)]
    small_lum = small_roi.mean(axis=2)
    rows_small = np.where(small_lum.max(axis=1) > (bg_med.mean() + 35))[0]
    small_h_px = (rows_small[-1] - rows_small[0] + 1) if len(rows_small) else 0
    small_bright = small_roi[small_lum >= np.percentile(small_lum, 96)]
    print(f"Small label 'we': bright RGB={to_hex(np.median(small_bright, axis=0))}, height={small_h_px}px ({small_h_px/h*100:.2f}% of H)")

    # Long upper connector line between x=0.30..0.60 around y=0.33..0.42
    conn_cols = []
    for x in range(int(w * 0.32), int(w * 0.60), 4):
        col_slice = arr[int(h * 0.33):int(h * 0.42), x]
        idx = np.argmax(col_slice.mean(axis=1))
        conn_cols.append(col_slice[idx])
    conn_med = np.median(np.array(conn_cols), axis=0)
    delta = np.clip(conn_med - bg_med, 0, 255)
    est_alpha = float(delta.mean() / max(1.0, (word_rgb.mean() - bg_med.mean())))
    print(f"Upper hairline connector: raw RGB={to_hex(conn_med)}, above-bg delta={delta.round(1)}, effective alpha vs text ~{est_alpha:.2f}")

    # Bottom ember rim around y=[0.90..0.98], x=[0.30..0.60]
    rim_roi = arr[int(h * 0.90):int(h * 0.98), int(w * 0.30):int(w * 0.60)]
    rim_lum = rim_roi.mean(axis=2)
    rim_peak = rim_roi[rim_lum >= np.percentile(rim_lum, 98)]
    rim_mid = rim_roi[(rim_lum >= np.percentile(rim_lum, 80)) & (rim_lum <= np.percentile(rim_lum, 90))]
    print(f"Ember rim core peak={to_hex(np.median(rim_peak, axis=0))}, mid glow={to_hex(np.median(rim_mid, axis=0))}")


def analyze_lumn_hero() -> None:
    print("\n=== Lumn Hero Direct Screen Capture Perimeter Glow ===")
    for name in ["lumn_hero_01.40s.png", "lumn_hero_06.50s.png", "lumn_hero_12.00s.png", "lumn_hero_18.50s.png"]:
        p = FRAMES_DIR / name
        if not p.exists():
            continue
        arr = np.asarray(Image.open(p).convert("RGB"), dtype=np.float32)
        h, w, _ = arr.shape
        # Measure bottom edge inward profile at x = 0.25*w, 0.50*w, 0.75*w and right edge inward profile at y = 0.50*h
        right_strip = arr[int(h * 0.65), ::-1][:60]  # 0..59 px from right edge
        bottom_strip = arr[::-1, int(w * 0.80)][:60]  # 0..59 px from bottom edge
        r_lums = right_strip.max(axis=1)
        b_lums = bottom_strip.max(axis=1)
        r_dist_10 = int(np.sum(r_lums > 10))
        b_dist_10 = int(np.sum(b_lums > 10))
        print(f"{name} ({w}x{h}):")
        print(f"  Right-edge (y=0.65H) px 0,2,5,10,18,28: {[to_hex(right_strip[i]) for i in [0,2,5,10,18,28] if i < len(right_strip)]} (>10 lum width={r_dist_10}px)")
        print(f"  Bottom-edge (x=0.80W) px 0,2,5,10,18,28: {[to_hex(bottom_strip[i]) for i in [0,2,5,10,18,28] if i < len(bottom_strip)]} (>10 lum width={b_dist_10}px)")


def analyze_thread_frames() -> None:
    print("\n=== Native Design Thread Reel Measurements ===")
    for name in ["thread_reel_04.20s.png", "thread_reel_06.60s.png", "thread_reel_10.20s.png", "thread_reel_11.90s.png"]:
        p = FRAMES_DIR / name
        if not p.exists():
            continue
        arr = np.asarray(Image.open(p).convert("RGB"), dtype=np.float32)
        h, w, _ = arr.shape
        # Find pink monitor perimeter bounds in this frame (magenta R>100, B>80, R>G*1.5)
        pink_mask = (arr[:, :, 0] > 90) & (arr[:, :, 2] > 60) & (arr[:, :, 0] > arr[:, :, 1] * 1.6)
        # Restrict to upper/middle monitor (y < 0.72*h, x < 0.75*w to exclude secondary laptop on bottom-right)
        mon_mask = pink_mask.copy()
        mon_mask[int(h * 0.68):, :] = False
        mon_mask[:, int(w * 0.72):] = False
        ys, xs = np.where(mon_mask)
        if len(xs) == 0:
            continue
        x0, x1 = int(np.percentile(xs, 1)), int(np.percentile(xs, 99))
        y0, y1 = int(np.percentile(ys, 1)), int(np.percentile(ys, 99))
        mw, mh = max(1, x1 - x0), max(1, y1 - y0)
        pink_px = arr[mon_mask]
        pink_peak = np.percentile(pink_px, 95, axis=0)
        print(f"{name} ({w}x{h}) -> monitor box=({x0},{y0})-({x1},{y1}) [{mw}x{mh}], pink rim 95p={to_hex(pink_peak)}")

        # Crop inside monitor interior (inset 12% from monitor edges)
        ix0, ix1 = x0 + int(mw * 0.15), x1 - int(mw * 0.15)
        iy0, iy1 = y0 + int(mh * 0.18), y1 - int(mh * 0.15)
        interior = arr[iy0:iy1, ix0:ix1]
        bg_floor = np.percentile(interior.reshape(-1, 3), 10, axis=0)

        # Non-black content bounding width inside monitor
        content_mask = (interior.max(axis=2) - bg_floor.max()) > 16
        c_ys, c_xs = np.where(content_mask)
        if len(c_xs) > 20:
            cx0, cx1 = int(np.percentile(c_xs, 2)), int(np.percentile(c_xs, 98))
            col_w_frac = (cx1 - cx0) / mw
            print(f"  Interior bg floor={to_hex(bg_floor)}, thread content width={(cx1-cx0)}px ({col_w_frac*100:.1f}% of monitor width)")

        # Classify warm amber fill pixels (R > G > B, moderate luminance)
        r, g, b = interior[:, :, 0], interior[:, :, 1], interior[:, :, 2]
        amber_fill = (r > bg_floor[0] + 15) & (r < 120) & (r > b + 10) & (r >= g + 4)
        if np.sum(amber_fill) > 30:
            med_raw = np.median(interior[amber_fill], axis=0)
            med_sub = np.clip(med_raw - bg_floor, 0, 255)
            print(f"  Amber/warm card fill: raw={to_hex(med_raw)}, black-floor-corrected={to_hex(med_sub)} (n={int(np.sum(amber_fill))})")

        # Classify blue/periwinkle outgoing bubble pixels (B > R + 15, B > 80)
        blue_fill = (b > 80) & (b > r + 15) & (b < 225)
        if np.sum(blue_fill) > 30:
            med_raw = np.median(interior[blue_fill], axis=0)
            med_sub = np.clip(med_raw - bg_floor, 0, 255)
            print(f"  Outgoing blue/periwinkle fill: raw={to_hex(med_raw)}, black-floor-corrected={to_hex(med_sub)} (n={int(np.sum(blue_fill))})")

        # Classify cool dark slate map header pixels (B >= R, low-mid lum 25..90)
        slate_fill = (b > bg_floor[2] + 12) & (b < 95) & (b >= r + 4)
        if np.sum(slate_fill) > 30:
            med_raw = np.median(interior[slate_fill], axis=0)
            med_sub = np.clip(med_raw - bg_floor, 0, 255)
            print(f"  Map slate/navy header fill: raw={to_hex(med_raw)}, black-floor-corrected={to_hex(med_sub)} (n={int(np.sum(slate_fill))})")

        # Bright text inside thread
        bright_txt = interior.mean(axis=2) > 155
        if np.sum(bright_txt) > 10:
            print(f"  Bright lyric text 85p={to_hex(np.percentile(interior[bright_txt], 85, axis=0))}")


if __name__ == "__main__":
    analyze_constellation_png()
    analyze_lumn_hero()
    analyze_thread_frames()
