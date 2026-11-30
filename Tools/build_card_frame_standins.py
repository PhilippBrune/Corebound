"""Stand-ins for the two repainted card frames (REWARD_SHOP_READABILITY_2026-10-19, P1-1 / P5-1).

The rarity colour language is grey / blue / violet / amber-gold, but the Rare frame has gold trim and
the Legendary frame is blue-violet. Until the painted repaints (Assets 08b and 10b) are delivered,
this recolours the existing frames: Rare's gold accents become blue (#4FA3FF), Legendary's
blue-violet gems and lines become amber-gold (#FFB347). The cream card face and the steel stay as
they are - only saturated pixels in the source hue band move.

    python Tools/build_card_frame_standins.py           # writes the files that do not exist yet
    python Tools/build_card_frame_standins.py --force   # overwrites them (never a delivered repaint!)

Run Heartforge > Validate Art Pipeline (or "sync" in ArtPipelineRequest.txt) afterwards, so the
StreamingAssets mirror carries them.
"""
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Art', 'Cards', 'Frames')

# source, target, hue band (degrees), target hue, saturation floor for bright / dark pixels, saturation gain
JOBS = [
    ('card_frame_rare.png', 'card_frame_rare_blue.png', (25, 65), 212, (0.38, 0.38), 1.0, 1.0),
    ('card_frame_legendary.png', 'card_frame_legendary_amber.png', (195, 320), 38, (0.05, 0.32), 1.45, 1.08),
]


def rgb_to_hsv(rgb):
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    high = rgb.max(-1)
    low = rgb.min(-1)
    delta = high - low
    hue = np.zeros_like(high)
    has = delta > 1e-6
    red = has & (high == r)
    green = has & (high == g) & ~red
    blue = has & ~red & ~green
    hue[red] = ((g - b)[red] / delta[red]) % 6
    hue[green] = ((b - r)[green] / delta[green]) + 2
    hue[blue] = ((r - g)[blue] / delta[blue]) + 4
    saturation = np.where(high > 1e-6, delta / np.maximum(high, 1e-6), 0)
    return hue / 6.0, saturation, high


def hsv_to_rgb(hue, saturation, value):
    sector = np.floor(hue * 6).astype(int) % 6
    fraction = hue * 6 - np.floor(hue * 6)
    p = value * (1 - saturation)
    q = value * (1 - fraction * saturation)
    t = value * (1 - (1 - fraction) * saturation)
    r = np.choose(sector, [value, q, p, p, t, value])
    g = np.choose(sector, [t, value, value, q, p, p])
    b = np.choose(sector, [p, p, t, value, value, q])
    return np.stack([r, g, b], -1)


def recolour(source, band, target_hue, saturation_floor, saturation_gain, value_gain):
    pixels = np.asarray(Image.open(source).convert('RGBA')).astype(np.float32) / 255.0
    hue, saturation, value = rgb_to_hsv(pixels[..., :3])
    low, high = band[0] / 360.0, band[1] / 360.0
    bright_floor, dark_floor = saturation_floor
    floor = np.where(value > 0.55, bright_floor, dark_floor)
    selected = (hue >= low) & (hue <= high) & (saturation >= floor) & (pixels[..., 3] > 0.05)
    weight = np.clip((saturation - floor) / 0.12, 0, 1) * selected
    new_hue = np.where(selected, target_hue / 360.0 + (hue - (low + high) / 2) * 0.35, hue) % 1.0
    new_rgb = hsv_to_rgb(new_hue, np.clip(saturation * saturation_gain, 0, 1), np.clip(value * value_gain, 0, 1))
    mixed = pixels[..., :3] * (1 - weight[..., None]) + new_rgb * weight[..., None]
    result = np.concatenate([mixed, pixels[..., 3:]], -1)
    return Image.fromarray((result * 255).round().astype(np.uint8), 'RGBA'), int(selected.sum())


def main():
    force = '--force' in sys.argv

    for source_name, target_name, band, target_hue, floor, gain, value_gain in JOBS:
        target = os.path.join(ROOT, target_name)

        if os.path.exists(target) and not force:
            print('kept     ', target_name, '(exists; --force to overwrite)')
            continue

        image, changed = recolour(os.path.join(ROOT, source_name), band, target_hue, floor, gain, value_gain)
        image.save(target)
        print('written  ', target_name, image.size, changed, 'pixels recoloured')


if __name__ == '__main__':
    main()
