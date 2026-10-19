# Steam achievement icons, 256 x 256, from Tools/achievements.json.
#
#   python Tools/build_achievement_icons.py
#
# Writes Docs/Steam/achievement_icons/<API>.jpg (unlocked) and <API>_locked.jpg (the same image in
# grey, darker - Steam shows the locked icon exactly as uploaded, so it has to be grey already).
# Steam asks for JPG at 256 x 256.
#
# The real art comes from Docs/Steam/achievement_icons/source/<API>.png: one picture per
# achievement, generated from its own prompt in Docs/AI/AchievementIconPrompts/<API>.md (Asset 117).
# Where no source picture exists yet, a DRAFT badge is drawn instead (group colour, the logo's Core
# crystal, a short label), so the set is always complete. Run again after adding pictures, then
# upload the changed pairs to Steamworks.
import json, math, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace('\\', '/') + '/'
DATA = PROJECT + 'Tools/achievements.json'
OUT = PROJECT + 'Docs/Steam/achievement_icons/'
SOURCE = OUT + 'source/'
LOGO = PROJECT + 'Assets/Art/UI/MainMenu/corebound_logo.png'
SIZE = 256
SLATE = (20, 26, 38)


def font(size, bold=True):
    for path, variation in (('C:/Windows/Fonts/bahnschrift.ttf', b'Bold' if bold else b'SemiBold'),
                            ('C:/Windows/Fonts/segoeuib.ttf', None)):
        if os.path.exists(path):
            face = ImageFont.truetype(path, size)
            if variation:
                try:
                    face.set_variation_by_name(variation)
                except Exception:
                    pass
            return face
    return ImageFont.load_default()


def hex_rgb(value):
    value = value.lstrip('#')
    return tuple(int(value[i:i + 2], 16) for i in (0, 2, 4))


def hexagon(cx, cy, radius):
    return [(cx + radius * math.cos(math.radians(60 * k - 90)), cy + radius * math.sin(math.radians(60 * k - 90))) for k in range(6)]


logo = Image.open(LOGO).convert('RGBA')
logo = logo.crop(logo.getbbox())
crystal = logo.crop((int(logo.width * 0.37), int(logo.height * 0.08), int(logo.width * 0.63), int(logo.height * 0.56)))
crystal.thumbnail((62, 62), Image.LANCZOS)
# The crop still carries a corner of the logo's frame; a soft round mask keeps only the crystal.
_mask = Image.new('L', crystal.size, 0)
ImageDraw.Draw(_mask).ellipse((4, 2, crystal.width - 4, crystal.height - 2), fill=255)
_mask = _mask.filter(ImageFilter.GaussianBlur(3))
crystal.putalpha(Image.composite(crystal.split()[3], Image.new('L', crystal.size, 0), _mask))


def fit_font(draw, text, max_width, start, minimum):
    size = start
    while size > minimum:
        face = font(size)
        if draw.textlength(text, font=face) <= max_width:
            return face
        size -= 2
    return font(minimum)


def badge(entry, colour):
    image = Image.new('RGBA', (SIZE, SIZE), SLATE + (255,))
    # A soft glow of the group colour behind the badge.
    glow = Image.new('RGBA', (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(glow).polygon(hexagon(128, 128, 112), fill=colour + (110,))
    image.alpha_composite(glow.filter(ImageFilter.GaussianBlur(18)))

    draw = ImageDraw.Draw(image)
    draw.polygon(hexagon(128, 128, 112), fill=(28, 36, 52, 255))
    draw.line(hexagon(128, 128, 112) + [hexagon(128, 128, 112)[0]], fill=colour + (255,), width=9, joint='curve')
    draw.line(hexagon(128, 128, 98) + [hexagon(128, 128, 98)[0]], fill=tuple(int(c * 0.55) for c in colour) + (255,), width=3, joint='curve')

    image.alpha_composite(crystal, ((SIZE - crystal.width) // 2, 50))

    label = entry['label']
    face = fit_font(draw, label, 146, 60, 30)
    width = draw.textlength(label, font=face)
    draw.text(((SIZE - width) / 2 + 2, 110 + 2), label, font=face, fill=(0, 0, 0, 160))
    draw.text(((SIZE - width) / 2, 110), label, font=face, fill=(244, 240, 228, 255))

    caption = entry['caption']
    face = fit_font(draw, caption, 116, 19, 11)
    width = draw.textlength(caption, font=face)
    draw.text(((SIZE - width) / 2, 178), caption, font=face, fill=colour + (255,))
    return image.convert('RGB')


def locked(image):
    grey = ImageOps.grayscale(image).convert('RGB')
    return Image.eval(grey, lambda v: int(v * 0.62))


def is_rejected(entry, path):
    """True while the saved picture is still the one marked "redo" in achievements.json (same SHA-1)."""
    import hashlib
    return bool(entry.get('redo_sha1')) and hashlib.sha1(open(path, 'rb').read()).hexdigest() == entry['redo_sha1']


def from_source(path):
    """A delivered picture, cropped to a centred square and scaled to Steam's size."""
    image = Image.open(path).convert('RGB')
    side = min(image.size)
    left, top = (image.width - side) // 2, (image.height - side) // 2
    image = image.crop((left, top, left + side, top + side)).resize((SIZE, SIZE), Image.LANCZOS)
    # Scaling a 1024 painting down by four softens it; a light sharpen keeps the outlines crisp.
    return image.filter(ImageFilter.UnsharpMask(radius=1.2, percent=60, threshold=2))


data = json.load(open(DATA, encoding='utf-8'))
groups = {name: hex_rgb(value) for name, value in data['groups'].items()}
os.makedirs(OUT, exist_ok=True)
delivered = []

for entry in data['achievements']:
    source = SOURCE + entry['api'] + '.png'
    # "redo" in achievements.json: the saved picture shows the wrong thing - keep the draft.
    if os.path.exists(source) and not is_rejected(entry, source):
        unlocked_image = from_source(source)
        delivered.append(entry['api'])
    else:
        unlocked_image = badge(entry, groups[entry['group']])
    unlocked_image.save(OUT + entry['api'] + '.jpg', quality=92)
    locked(unlocked_image).save(OUT + entry['api'] + '_locked.jpg', quality=92)

print(len(data['achievements']), 'achievements ->', 2 * len(data['achievements']), 'icons in', OUT)
print(len(delivered), 'from delivered pictures in', SOURCE, '- the rest are drafts')

# A contact sheet, to look at all of them at once.
columns = 10
rows = math.ceil(len(data['achievements']) / columns) * 2
sheet = Image.new('RGB', (columns * 132, rows * 132), (12, 14, 20))
for index, entry in enumerate(data['achievements']):
    for variant, suffix in enumerate(('', '_locked')):
        thumb = Image.open(OUT + entry['api'] + suffix + '.jpg').resize((128, 128), Image.LANCZOS)
        row = (index // columns) * 2 + variant
        sheet.paste(thumb, ((index % columns) * 132 + 2, row * 132 + 2))
sheet.save(PROJECT + 'Temp/achievement_icons_sheet.jpg', quality=88)
