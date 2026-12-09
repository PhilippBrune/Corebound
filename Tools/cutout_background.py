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
import warnings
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


def _grid_axis(profile):
    """Origin and period of the checker squares along one axis, from a border band's brightness."""
    mid = (np.percentile(profile, 5) + np.percentile(profile, 95)) / 2
    i = np.nonzero((profile[:-1] > mid) != (profile[1:] > mid))[0]
    crossings = i + (mid - profile[i]) / (profile[i + 1] - profile[i])
    period = np.median(np.diff(crossings))
    k = np.round((crossings - crossings[0]) / period)
    period, origin = np.polyfit(k, crossings, 1)
    return origin + 0.5, period  # +0.5: the crossing lies between pixel i and i + 1


def checker_alpha(rgb):
    """Model the painted checkerboard (square size and phase fitted from the border), mark pixels
    that match their own square's grey, and flood those from the border; enclosed grey stays
    opaque. Matching per square instead of 'any grey' keeps grey metal and a near-black outline
    that sits on a light square. Where the outline crosses a near-black square it cannot be told
    from the board, so it is rebuilt as a thin dark rim around the subject."""
    sat = rgb.max(axis=2) - rgb.min(axis=2)
    val = rgb.mean(axis=2)
    h, w = val.shape
    band = max(2, h // 128)
    x0, px = _grid_axis(val[:band].mean(axis=0))
    y0, py = _grid_axis(val[:, :band].mean(axis=1))
    gx, gy = (np.arange(w) - x0) / px, (np.arange(h) - y0) / py
    parity = (np.floor(gy)[:, None] + np.floor(gx)[None, :]).astype(int) % 2
    v_line = np.broadcast_to(np.abs(gx - np.round(gx))[None, :] * px < 2.0, val.shape)
    h_line = np.broadcast_to(np.abs(gy - np.round(gy))[:, None] * py < 2.0, val.shape)
    on_line = v_line | h_line
    ring = np.zeros_like(val, bool)
    r = int(max(px, py))  # one square deep, so a grid line on the border cannot hide the greys
    ring[:r], ring[-r:], ring[:, :r], ring[:, -r:] = True, True, True, True
    # Each square's grey as the range the border shows for it: dark slate metal sits only a few
    # steps above a near-black square, so a tolerance relative to the contrast would eat it.
    ranges = [np.percentile(val[ring & (parity == p) & ~on_line], [1, 99]) + [-6, 6] for p in (0, 1)]
    dark_parity = int(ranges[1][0] < ranges[0][0])
    (lo_d, hi_d), (lo_l, hi_l) = ranges[dark_parity], ranges[1 - dark_parity]
    on_dark = parity == dark_parity
    is_dark = val <= hi_d
    in_range = np.where(on_dark, (val >= lo_d) & is_dark, (val >= lo_l) & (val <= hi_l))
    strict = (sat < 12) & ~on_line & in_range
    # Whole squares that a glow tinted (Gemini paints it over the board): uniform, still their
    # own grey within a margin. A uniform dark part of the subject fills a light square as well,
    # and the flood below only crosses between squares of alternating grey.
    cells = ((np.floor(gy) + 3)[:, None] * (w + 4) + (np.floor(gx) + 3)[None, :]).astype(int)
    inner = ~on_line
    ids = np.unique(cells[inner])
    at = np.minimum(np.searchsorted(ids, cells), len(ids) - 1)  # only read where inner
    with np.errstate(invalid="ignore"):  # scipy divides by the empty labels between the ids
        mean, spread, tint = (np.asarray(f(v, cells * inner, ids))[at] for f, v in
                              ((ndimage.mean, val), (ndimage.standard_deviation, val), (ndimage.mean, sat)))
    tinted = np.where(on_dark, mean <= hi_d + 20, np.abs(mean - (lo_l + hi_l) / 2) <= (hi_l - lo_l) / 2 + 10)
    tinted &= (spread < 10) & (tint < 45)
    strict |= tinted & inner
    # A pixel on a square's edge is JPEG-blurred between both greys; count it as board only when
    # the board shows on both sides of that edge, so a grey part crossing a grid line is no bridge.
    across = lambda axis: np.roll(strict, 4, axis) & np.roll(strict, -4, axis)  # noqa: E731
    grey = strict | ((sat < 45) & ((v_line & across(1)) | (h_line & across(0))))
    labels, count = ndimage.label(grey)
    edge_labels = np.unique(np.concatenate([labels[0], labels[-1], labels[:, 0], labels[:, -1]]))
    background = np.isin(labels, edge_labels[edge_labels > 0])
    # Board seen through a closed gap (inside a clamp, the ends of a seam): an enclosed patch with
    # whole squares of both greys. Plain enclosed grey of one tone stays opaque.
    idx = np.arange(1, count + 1)
    n_dark = ndimage.sum(strict & on_dark, labels, idx)
    n_light = ndimage.sum(strict & ~on_dark, labels, idx)
    background |= np.isin(labels, idx[(n_dark >= 0.2 * px * py) & (n_light >= 0.2 * px * py)])
    # A small pocket's squares rarely pass the both-sides test at their edges: group them across
    # those edges too, but only where the group stays enclosed.
    groups, count = ndimage.label(grey | (on_line & (sat < 12) & (val <= hi_l)))
    idx = np.arange(1, count + 1)
    n_dark = ndimage.sum(strict & on_dark, groups, idx)
    n_light = ndimage.sum(strict & ~on_dark, groups, idx)
    enclosed = ndimage.maximum(background, groups, idx) == 0
    pocket = idx[(n_dark >= 0.1 * px * py) & (n_light >= 0.1 * px * py) & enclosed]
    background |= np.isin(groups, pocket) & (grey | on_line)
    # JPEG specks and grid-line scraps left on the board: drop subject islands under half a square.
    islands, count = ndimage.label(~background)
    sizes = ndimage.sum(np.ones_like(val), islands, index=np.arange(1, count + 1))
    background |= np.isin(islands, np.nonzero(sizes < 0.5 * px * py)[0] + 1)
    # A square the subject half covers and a glow tints fails both tests above: take its pixels
    # whose colour matches the board already found in the squares of the same grey around it
    # (diagonals, two over). Twice, so it reaches squares whose neighbours were partial too.
    row, col = (np.floor(gy) + 3).astype(int), (np.floor(gx) + 3).astype(int)
    shifts = [(-1, -1), (-1, 1), (1, -1), (1, 1), (0, -2), (0, 2), (-2, 0), (2, 0)]
    for _ in range(2):
        with np.errstate(invalid="ignore"):
            share = np.nan_to_num(np.asarray(ndimage.mean(background, cells * inner, ids)))
            colour = np.stack([np.asarray(ndimage.mean(rgb[..., c], cells * (inner & background), ids))
                               for c in range(3)], axis=1)
        grid = np.full((row.max() + 5, col.max() + 5, 3), np.nan)
        known = share >= 0.3
        grid[ids[known] // (w + 4) + 2, ids[known] % (w + 4) + 2] = colour[known]
        with np.errstate(invalid="ignore"), warnings.catch_warnings():
            warnings.simplefilter("ignore", RuntimeWarning)  # squares with no known neighbour
            around = np.nanmean([np.roll(grid, s, axis=(0, 1)) for s in shifts], axis=0)
        expected = around[row[:, None] + 2, col[None, :] + 2]
        off = np.nanmax(np.abs(rgb - expected), axis=2, initial=0)
        match = inner & (share[at] < 0.9) & ~np.isnan(expected[..., 0]) & (off < 18)
        near_match = strict | match
        across = lambda axis: np.roll(near_match, 4, axis) & np.roll(near_match, -4, axis)  # noqa: E731
        grow = match | ((sat < 45) & ((v_line & across(1)) | (h_line & across(0))))
        background |= ndimage.binary_dilation(background, mask=grow, iterations=int(max(px, py)) + 8)
    # A light square's blurred edge that touches the subject failed the both-sides test: peel it.
    scrap = on_line & (sat < 12) & ~is_dark & (val <= hi_l)
    background |= ndimage.binary_dilation(background, mask=scrap, iterations=3)
    if hi_d < 60:
        # The outline on a near-black square went with the board: rebuild it as thick as it is
        # on the light squares next to it, measured from the subject's non-black body.
        body = ~background & ~is_dark
        dist = ndimage.distance_transform_edt(~body)
        rim = ~background & is_dark & ~on_dark & ndimage.binary_dilation(background & ~on_dark)
        fallback = np.median(dist[rim]) if rim.any() else max(2, min(h, w) / 256)
        local = ndimage.maximum_filter(np.where(rim, dist, 0), size=int(1.5 * max(px, py)))
        background &= ~(on_dark & is_dark & (dist <= np.where(local > 0, local, fallback)))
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
    # Gemini's black/grey board: dark slate and a black outline on a black square must survive.
    yy, xx = np.mgrid[:160, :160]
    board = np.where(((yy // 20 + xx // 20) % 2)[..., None] == 0, 2, 130).astype(np.uint8).repeat(3, axis=2)
    board[47:113, 47:113] = 0                    # 3 px black outline
    board[50:110, 50:110] = (42, 48, 58)         # dark slate body
    board[70:90, 70:90] = 128                    # board-grey metal inside: enclosed, stays
    out = np.asarray(cut_out(Image.fromarray(board), "checker"))
    assert out[5, 5, 3] == 0 and out[150, 30, 3] == 0, "black/grey board kept"
    assert out[55, 55, 3] == 255 and out[80, 80, 3] == 255, "slate or enclosed grey removed"
    assert out[48, 65, 3] > 0 and out[65, 48, 3] > 0, "outline on a black square lost"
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
