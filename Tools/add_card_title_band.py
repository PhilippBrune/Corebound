"""Paints a dark title band onto the Gemini Rare/Legendary card frames (owner 2026-12-05).

Their top plate is narrower than the stand-ins', so the white title (CardFaceBuilder, card y 0.85-0.955)
sat half on cream parchment. The band covers only parchment-coloured pixels in the title strip, so the
filigree plate and the side bars stay untouched. Reads the be_*_gemini_build.png sources it writes on the
first run, so it can be re-run with other values without stacking bands.

Usage: python Tools/add_card_title_band.py
"""
import os
import shutil
import numpy as np
from PIL import Image

FRAMES = "Assets/Art/Cards/Frames"
MIRROR = "Assets/StreamingAssets/Art/Cards/Frames"
BAND_TOP, BAND_BOTTOM, FEATHER = 80, 106, 3   # texture rows from the top (title is rows 54-112)
X_MIN, X_MAX = 380, 760
JOBS = {
    "card_frame_rare_blue.png": ((34, 40, 54), (79, 163, 255)),
    "card_frame_legendary_amber.png": ((40, 34, 40), (255, 179, 71)),
}


def parchment_mask(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    light = (r > 175) & (g > 150) & (b > 105)
    warm = (r >= b + 10) & (np.abs(r - g) < 70)
    return light & warm


def band(name, steel, accent):
    path = os.path.join(FRAMES, name)
    source = os.path.join(FRAMES, "be_" + name.replace(".png", "_gemini_build.png"))
    if not os.path.exists(source):
        shutil.copyfile(path, source)
    image = np.asarray(Image.open(source).convert("RGBA")).astype(np.float32)
    rgb = image[..., :3]
    height = image.shape[0]
    rows = np.arange(height, dtype=np.float32)[:, None]
    profile = np.clip(np.minimum(rows - BAND_TOP, BAND_BOTTOM - rows) / FEATHER, 0, 1)
    columns = np.zeros((1, image.shape[1]), dtype=np.float32)
    columns[0, X_MIN:X_MAX] = 1
    alpha = parchment_mask(rgb) * profile * columns * 0.93
    line = ((rows >= BAND_BOTTOM - 3) & (rows < BAND_BOTTOM - 1)) * columns * parchment_mask(rgb) * 0.75
    out = rgb * (1 - alpha[..., None]) + np.array(steel, np.float32) * alpha[..., None]
    out = out * (1 - line[..., None]) + np.array(accent, np.float32) * line[..., None]
    image[..., :3] = out
    result = Image.fromarray(np.clip(image, 0, 255).astype(np.uint8), "RGBA")
    result.save(path)
    shutil.copyfile(path, os.path.join(MIRROR, name))
    assert result.size == (1113, 607), result.size
    return path


if __name__ == "__main__":
    for frame, (steel_colour, accent_colour) in JOBS.items():
        print("banded", band(frame, steel_colour, accent_colour))
