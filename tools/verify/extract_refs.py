"""Extract exact timestamped reference PNG frames from Afterlight reference reels.

Usage:
    python tools/verify/extract_refs.py
    python tools/verify/extract_refs.py --video <path> --out-dir <dir> --prefix <name> --times 1.0 2.5 5.0
"""

from __future__ import annotations

import argparse
from pathlib import Path
import sys

import cv2


REPO_ROOT = Path(__file__).resolve().parents[2]
REF_DIR = REPO_ROOT / "references"
DEFAULT_OUT_DIR = REPO_ROOT / "artifacts" / "ref_frames"

REFERENCE_SPECS: list[tuple[str, str, list[float]]] = [
    (
        "snapgram.io_403725866744.mp4",
        "constellation_reel",
        [2.8, 3.6, 4.5, 5.5, 6.8, 8.0, 8.8, 9.6, 10.5],
    ),
    (
        "snapgram.io_yy54ppdsj2zr.mp4",
        "thread_reel",
        [3.4, 4.2, 5.6, 6.6, 7.3, 8.8, 10.2, 11.4, 11.9],
    ),
    (
        "lumn-hero.mp4",
        "lumn_hero",
        [1.4, 2.7, 4.2, 6.5, 12.0, 18.5],
    ),
]


def extract_video_frames(video_path: Path, out_dir: Path, prefix: str, timestamps: list[float]) -> list[Path]:
    out_dir.mkdir(parents=True, exist_ok=True)
    cap = cv2.VideoCapture(str(video_path))
    if not cap.isOpened():
        raise RuntimeError(f"Failed to open video: {video_path}")

    fps = cap.get(cv2.CAP_PROP_FPS) or 30.0
    frame_count = int(cap.get(cv2.CAP_PROP_FRAME_COUNT) or 0)
    width = int(cap.get(cv2.CAP_PROP_FRAME_WIDTH) or 0)
    height = int(cap.get(cv2.CAP_PROP_FRAME_HEIGHT) or 0)
    duration = frame_count / fps if fps > 0 else 0.0
    print(f"[{prefix}] {video_path.name}: {width}x{height} @ {fps:.3f} fps, {frame_count} frames ({duration:.2f}s)")

    saved: list[Path] = []
    # Decode sequentially for frame-accurate timestamp matching (avoids GOP seek inaccuracy)
    targets = sorted((t, idx) for idx, t in enumerate(timestamps))
    target_frame_indices = [(max(0, min(frame_count - 1, round(t * fps))), t) for t, _ in targets]

    current_idx = 0
    ptr = 0
    max_needed = max(f_idx for f_idx, _ in target_frame_indices) if target_frame_indices else -1

    while ptr < len(target_frame_indices) and current_idx <= max_needed:
        ok, frame = cap.read()
        if not ok:
            break
        while ptr < len(target_frame_indices) and target_frame_indices[ptr][0] == current_idx:
            _, t_sec = target_frame_indices[ptr]
            out_name = f"{prefix}_{t_sec:05.2f}s.png"
            out_path = out_dir / out_name
            cv2.imwrite(str(out_path), frame)
            saved.append(out_path)
            print(f"  -> saved {out_name} (frame #{current_idx}, actual {current_idx / fps:.3f}s)")
            ptr += 1
        current_idx += 1

    cap.release()
    return saved


def main() -> int:
    parser = argparse.ArgumentParser(description="Extract exact timestamped frames from MP4 videos.")
    parser.add_argument("--video", type=Path, help="Optional single video path to extract from.")
    parser.add_argument("--out-dir", type=Path, default=DEFAULT_OUT_DIR, help="Output directory for PNGs.")
    parser.add_argument("--prefix", type=str, default="capture", help="Filename prefix when --video is used.")
    parser.add_argument("--times", type=float, nargs="*", help="Timestamps in seconds when --video is used.")
    args = parser.parse_args()

    if args.video is not None:
        if not args.times:
            print("Error: --times required when --video is specified.", file=sys.stderr)
            return 1
        extract_video_frames(args.video, args.out_dir, args.prefix, args.times)
        return 0

    for filename, prefix, times in REFERENCE_SPECS:
        video_path = REF_DIR / filename
        extract_video_frames(video_path, args.out_dir, prefix, times)

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
