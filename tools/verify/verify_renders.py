"""Automated pixel, determinism, black-level, and contact-sheet verifier for Afterlight Phase 1."""

from __future__ import annotations

import argparse
import hashlib
from pathlib import Path
import sys

import cv2
import numpy as np
from PIL import Image, ImageDraw


REPO_ROOT = Path(__file__).resolve().parents[2]


def sha256_pixels(path: Path) -> tuple[str, tuple[int, int]]:
    im = Image.open(path).convert("RGBA")
    arr = np.asarray(im)
    return hashlib.sha256(arr.tobytes()).hexdigest(), (im.width, im.height)


def check_determinism(path_a: Path, path_b: Path) -> dict[str, object]:
    im_a = np.asarray(Image.open(path_a).convert("RGBA"), dtype=np.int16)
    im_b = np.asarray(Image.open(path_b).convert("RGBA"), dtype=np.int16)
    if im_a.shape != im_b.shape:
        return {"identical": False, "reason": f"shape mismatch {im_a.shape} vs {im_b.shape}"}
    diff = np.abs(im_a - im_b)
    max_diff = int(diff.max())
    nonzero_px = int(np.any(diff > 0, axis=2).sum())
    return {
        "identical": max_diff == 0,
        "max_channel_diff": max_diff,
        "differing_pixels": nonzero_px,
        "total_pixels": int(im_a.shape[0] * im_a.shape[1]),
    }


def analyze_frame_metrics(path: Path) -> dict[str, object]:
    arr = np.asarray(Image.open(path).convert("RGBA"), dtype=np.uint8)
    h, w, _ = arr.shape
    rgb = arr[:, :, :3]
    max_ch = rgb.max(axis=2)

    exact_black_frac = float((max_ch == 0).sum() / (h * w))
    near_black_frac = float((max_ch <= 2).sum() / (h * w))

    # Central 75% area -> inset 6.7% on each side (~0.866 * 0.866 = 0.75 area)
    ix0, ix1 = int(round(w * 0.067)), int(round(w * 0.933))
    iy0, iy1 = int(round(h * 0.067)), int(round(h * 0.933))
    center_max = max_ch[iy0:iy1, ix0:ix1]
    center_exact_black = float((center_max == 0).sum() / center_max.size)

    # Outer 4px rim check (for Blackout mode: rim must be disabled -> 0)
    top_rim = int(max_ch[:4, :].max())
    bot_rim = int(max_ch[-4:, :].max())
    left_rim = int(max_ch[:, :4].max())
    right_rim = int(max_ch[:, -4:].max())
    rim_max = max(top_rim, bot_rim, left_rim, right_rim)

    # Perimeter selectivity: sample 2px inset around all 4 edges, check fraction that is dark (<=4) vs lit (>20)
    perim_samples = np.concatenate([
        max_ch[1, :],
        max_ch[h - 2, :],
        max_ch[:, 1],
        max_ch[:, w - 2],
    ])
    perim_dark_frac = float((perim_samples <= 6).sum() / perim_samples.size)
    perim_lit_frac = float((perim_samples >= 25).sum() / perim_samples.size)

    return {
        "file": path.name,
        "size": f"{w}x{h}",
        "exact_black_pct": round(exact_black_frac * 100, 2),
        "near_black_le2_pct": round(near_black_frac * 100, 2),
        "central_75pct_exact_black_pct": round(center_exact_black * 100, 2),
        "outer_4px_rim_max_rgb": rim_max,
        "perim_dark_le6_pct": round(perim_dark_frac * 100, 2),
        "perim_lit_ge25_pct": round(perim_lit_frac * 100, 2),
    }


def make_side_by_side(left_path: Path, right_path: Path, out_path: Path, left_label: str, right_label: str) -> None:
    out_path.parent.mkdir(parents=True, exist_ok=True)
    im_l = Image.open(left_path).convert("RGB")
    im_r = Image.open(right_path).convert("RGB")
    target_h = 720
    wl = int(round(im_l.width * (target_h / im_l.height)))
    wr = int(round(im_r.width * (target_h / im_r.height)))
    im_l = im_l.resize((wl, target_h), Image.Resampling.LANCZOS)
    im_r = im_r.resize((wr, target_h), Image.Resampling.LANCZOS)

    canvas = Image.new("RGB", (wl + wr + 16, target_h + 36), (12, 12, 16))
    canvas.paste(im_l, (0, 36))
    canvas.paste(im_r, (wl + 16, 36))
    draw = ImageDraw.Draw(canvas)
    draw.text((12, 10), left_label, fill=(230, 230, 240))
    draw.text((wl + 28, 10), right_label, fill=(230, 230, 240))
    canvas.save(out_path)


def inspect_video(video_path: Path, sample_times: list[float], out_dir: Path, prefix: str) -> dict[str, object]:
    out_dir.mkdir(parents=True, exist_ok=True)
    cap = cv2.VideoCapture(str(video_path))
    if not cap.isOpened():
        raise RuntimeError(f"Cannot open video {video_path}")
    fps = cap.get(cv2.CAP_PROP_FPS) or 0.0
    frames = int(cap.get(cv2.CAP_PROP_FRAME_COUNT) or 0)
    w = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH) or 0)
    h = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT) or 0)
    dur = frames / fps if fps > 0 else 0.0

    targets = sorted({max(0, min(frames - 1, round(t * fps))): t for t in sample_times}.items())
    idx = 0
    ptr = 0
    saved = []
    max_f = targets[-1][0] if targets else -1
    while ptr < len(targets) and idx <= max_f:
        ok, frame = cap.read()
        if not ok:
            break
        if idx == targets[ptr][0]:
            t_val = targets[ptr][1]
            out_file = out_dir / f"{prefix}_{t_val:05.2f}s.png"
            cv2.imwrite(str(out_file), frame)
            saved.append(str(out_file))
            ptr += 1
        idx += 1
    cap.release()
    return {
        "video": video_path.name,
        "resolution": f"{w}x{h}",
        "fps": round(fps, 3),
        "frames": frames,
        "duration_sec": round(dur, 3),
        "extracted": saved,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--metrics", type=Path, nargs="*", help="PNG paths to analyze.")
    parser.add_argument("--compare", type=Path, nargs=2, help="Two PNGs to check pixel-exact determinism.")
    args = parser.parse_args()

    if args.compare:
        res = check_determinism(args.compare[0], args.compare[1])
        print("Determinism:", res)
    if args.metrics:
        for p in args.metrics:
            print("Metrics:", analyze_frame_metrics(p))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
