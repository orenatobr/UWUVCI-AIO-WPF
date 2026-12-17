"""Measure the black bars inside the 4:3 area of Cemu window captures.

Prints, per capture, the black rows (top, bottom) and columns (left, right) in units of
the engine's 640 x 480 picture, the unit of n64-picture-clips.txt.

usage: python3 black-bars.py <capture.png> ...   (captures of tools/cemu-test.sh; needs numpy and Pillow)
"""
import sys

import numpy as np
from PIL import Image

BLACK = 14  # a channel above this is picture, not bar


def area_4x3(path: str) -> np.ndarray:
    """Returns the pixels of the 4:3 frame pane inside a screencapture of a 16:9 Cemu window."""
    rgba = np.array(Image.open(path).convert("RGBA"))
    solid = rgba[:, :, 3] == 255
    rows = np.where(solid.sum(axis=1) > solid.shape[1] // 2)[0]
    cols = np.where(solid.sum(axis=0) > solid.shape[0] // 2)[0]
    left, right, bottom = cols[0], cols[-1] + 1, rows[-1] + 1
    height = round((right - left) * 9 / 16)
    pane = round(height * 4 / 3)
    x0 = left + (right - left - pane) // 2
    return rgba[bottom - height : bottom, x0 : x0 + pane, :3]


def bars(img: np.ndarray) -> tuple[int, int, int, int]:
    """Black top, bottom, left and right bands of the pane, in 640 x 480 units."""
    lit = img.max(axis=2) > BLACK
    # ignore the outermost two pixels (window corners and scaling seams)
    lit = lit[2:-2, 2:-2]
    h, w = lit.shape
    rows = np.where(lit.sum(axis=1) > w * 0.02)[0]
    cols = np.where(lit.sum(axis=0) > h * 0.02)[0]
    if len(rows) == 0:
        return (480, 480, 640, 640)
    return (
        round(rows[0] * 480 / h),
        round((h - 1 - rows[-1]) * 480 / h),
        round(cols[0] * 640 / w),
        round((w - 1 - cols[-1]) * 640 / w),
    )


if __name__ == "__main__":
    for p in sys.argv[1:]:
        t, b, l, r = bars(area_4x3(p))
        print(f"{'/'.join(p.split('/')[-2:]):22s} top={t:3d} bottom={b:3d} left={l:3d} right={r:3d}")
