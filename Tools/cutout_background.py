"""Turn a Gemini image into a game sprite: key out its background, fit it to the target canvas,
write an RGBA PNG to the target and its StreamingAssets mirror, plus a review sheet.

Gemini cannot output alpha. Prompts from Tools/open_art_prompts.py ask for a flat magenta
background (mode `magenta`); when Gemini paints its fake grey checkerboard anyway, mode `checker`
flood-fills it from the border. Opaque tiles (wall strips, floors, side panels) use `opaque`.

    python Tools/cutout_background.py pictures/asset120_x_gemini.png \
        --target Assets/Art/Towers/tower_ballista_base.png --size 1024x1024
    python Tools/cutout_background.py IN --out Temp/GeminiArt/test.png --size 1024x2048 --mode opaque
    python Tools/cutout_background.py --self-test

`--target` writes the target and `Assets/StreamingAssets/Art/...`; `--out` writes only that file
(a dry run). The review sheet (result on magenta | on black) goes next to the output's name in
Temp/GeminiArt/ unless `--preview` names a path.
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = Path(__file__).resolve().parent.parent
ART = "Assets/Art/"
MIRROR = "Assets/StreamingAssets/Art/"

# Magenta key: score = min(R, B) - G. Pure #FF00FF scores 255, a violet glow (#8A4FFF) 59,
# a 50/50 blend of magenta and a dark outline about 125.
KEY_SOLID, KEY_EDGE = 200.0, 100.0


def magenta_alpha(rgb):
    score = np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1]
    return np.clip((KEY_SOLID - score) / (KEY_SOLID - KEY_EDGE), 0.0, 1.0)


def checker_alpha(rgb):
    """Flood from the border through grey, checkerboard-like pixels; enclosed grey stays opaque.
    The grey range comes from the border itself, so light and dark checkerboards both work and
    JPEG noise is tolerated."""
    sat = rgb.max(axis=2) - rgb.min(axis=2)
    val = rgb.mean(axis=2)
    border = np.concatenate([val[0], val[-1], val[:, 0], val[:, -1]])
    lo, hi = np.percentile(border, 2) - 12, np.percentile(border, 98) + 12
    grey = (sat < 18) & (val >= lo) & (val <= hi)
    labels, _ = ndimage.label(grey)
    edge_labels = np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))
    background = np.isin(labels, edge_labels[edge_labels > 0])
    # Soften by one pixel so the cut edge is not stair-stepped.
    soft = ndimage.uniform_filter(background.astype(np.float32), size=3)
    return 1.0 - np.maximum(background, soft)


def cut_out(image, mode):
    rgb = np.asarray(image.convert("RGB"), dtype=np.float32)
    if mode == "opaque":
        return Image.fromarray(rgb.astype(np.uint8), "RGB").convert("RGBA")
    alpha = magenta_alpha(rgb) if mode == "magenta" else checker_alpha(rgb)
    if mode == "magenta":
        key = np.array([255.0, 0.0, 255.0])
        # Un-mix the key colour from semi-transparent edge pixels (despill).
        partial = (alpha > 0.02)[..., None]
        rgb = np.where(partial, (rgb - (1.0 - alpha[..., None]) * key) / np.maximum(alpha[..., None], 0.02), rgb)
        rgb = np.clip(rgb, 0, 255)
        # Any magenta cast left on opaque pixels: pull R and B down to G plus a little.
        excess = np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1]
        cast = np.clip(excess - 40.0, 0, None)[..., None] * np.array([1.0, 0.0, 1.0])
        rgb = rgb - cast * (alpha[..., None] < 0.999)
    # Defringe: shrink the visible edge by one pixel, where the leftover key colour sits.
    alpha = ndimage.minimum_filter(alpha, size=3)
    rgba = np.dstack([rgb, alpha * 255.0]).round().clip(0, 255).astype(np.uint8)
    rgba[alpha <= 0.0, :3] = 0
    return Image.fromarray(rgba, "RGBA")


def fit(image, size, mode):
    """Transparent art is scaled whole (not trimmed: towers turn around the canvas centre) and
    centred with transparent padding; opaque tiles are scaled to cover and centre-cropped."""
    w, h = size
    if mode == "opaque":
        scale = max(w / image.width, h / image.height)
        scaled = image.resize((round(image.width * scale), round(image.height * scale)), Image.LANCZOS)
        left, top = (scaled.width - w) // 2, (scaled.height - h) // 2
        return scaled.crop((left, top, left + w, top + h))
    scale = min(w / image.width, h / image.height)
    scaled = image.resize((round(image.width * scale), round(image.height * scale)), Image.LANCZOS)
    canvas = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    canvas.paste(scaled, ((w - scaled.width) // 2, (h - scaled.height) // 2))
    return canvas


def review_sheet(image):
    """The result on magenta and on black, side by side, so leftover fringe or holes show."""
    sheet = Image.new("RGBA", (image.width * 2 + 16, image.height), (40, 40, 40, 255))
    for i, colour in enumerate([(255, 0, 255, 255), (0, 0, 0, 255)]):
        tile = Image.new("RGBA", image.size, colour)
        tile.alpha_composite(image)
        sheet.paste(tile, (i * (image.width + 16), 0))
    sheet.thumbnail((1600, 1600))
    return sheet.convert("RGB")


def mirror_of(target):
    rel = target.replace("\\", "/")
    if not rel.startswith(ART):
        raise SystemExit(f"target must lie under {ART}: {target}")
    return MIRROR + rel[len(ART):]


def self_test():
    img = np.zeros((64, 64, 3), np.uint8)
    img[:] = (255, 0, 255)
    img[16:48, 16:48] = (60, 90, 140)            # steel-blue subject
    img[28:36, 28:36] = (255, 0, 255)            # enclosed magenta gap: must be keyed out
    img[20:24, 20:24] = (138, 79, 255)           # violet glow: must stay
    out = np.asarray(cut_out(Image.fromarray(img), "magenta"))
    assert out[2, 2, 3] == 0 and out[32, 32, 3] == 0, "background or gap kept"
    assert out[40, 40, 3] == 255 and out[21, 21, 3] == 255, "subject or violet keyed out"
    checker = np.zeros((64, 64, 3), np.uint8)
    yy, xx = np.mgrid[:64, :64]
    checker[:] = np.where(((yy // 8 + xx // 8) % 2)[..., None] == 0, 255, 204)
    checker[16:48, 16:48] = (60, 90, 140)
    checker[28:36, 28:36] = 230                  # grey inside the subject: enclosed, stays opaque
    out = np.asarray(cut_out(Image.fromarray(checker), "checker"))
    assert out[2, 2, 3] == 0 and out[60, 30, 3] == 0, "checkerboard kept"
    assert out[32, 32, 3] == 255 and out[40, 40, 3] == 255, "subject or enclosed grey removed"
    fitted = fit(Image.new("RGBA", (100, 50), (9, 9, 9, 255)), (200, 200), "magenta")
    assert fitted.size == (200, 200) and fitted.getpixel((100, 100))[3] == 255 and fitted.getpixel((100, 10))[3] == 0
    assert fit(Image.new("RGBA", (100, 50)), (40, 80), "opaque").size == (40, 80)
    assert mirror_of("Assets/Art/Towers/a.png") == "Assets/StreamingAssets/Art/Towers/a.png"
    print("self-test ok")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("input", nargs="?")
    parser.add_argument("--target", help="project path under Assets/Art/; also writes the StreamingAssets mirror")
    parser.add_argument("--out", help="write only this file (no mirror)")
    parser.add_argument("--size", help="canvas WxH, e.g. 1024x1024 (default: the input's size)")
    parser.add_argument("--mode", choices=["magenta", "checker", "opaque"], default="magenta")
    parser.add_argument("--preview", help="review sheet path (default Temp/GeminiArt/<name>_review.jpg)")
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
        return
    if not args.input or bool(args.target) == bool(args.out):
        parser.error("give an input and exactly one of --target / --out")
    source = Image.open(args.input)
    size = tuple(int(v) for v in args.size.lower().split("x")) if args.size else source.size
    result = fit(cut_out(source, args.mode), size, args.mode)
    outputs = [ROOT / args.target, ROOT / mirror_of(args.target)] if args.target else [Path(args.out)]
    for path in outputs:
        path.parent.mkdir(parents=True, exist_ok=True)
        result.save(path, "PNG")
        print(f"wrote {path} {result.size}")
    preview = Path(args.preview) if args.preview else ROOT / "Temp" / "GeminiArt" / (outputs[0].stem + "_review.jpg")
    preview.parent.mkdir(parents=True, exist_ok=True)
    review_sheet(result).save(preview, quality=90)
    alpha = np.asarray(result)[..., 3]
    print(f"review {preview}  transparent={np.mean(alpha == 0):.0%} partial={np.mean((alpha > 0) & (alpha < 255)):.1%}")


if __name__ == "__main__":
    sys.exit(main())
