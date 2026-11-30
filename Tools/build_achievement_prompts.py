# One image prompt per Steam achievement icon (Asset 117), from Tools/achievements.json.
#
#   python Tools/build_achievement_prompts.py
#
# Writes Docs/AI/AchievementIconPrompts/<API>.md - a complete, self-contained prompt for that one
# picture - and README.md, the index with the shared rules and the delivery status of every icon.
#
# Why one file per icon (owner 2026-10-18): the single Asset 117 prompt with a [SUBJECT] slot and a
# list of subjects by group did not produce the pictures the game needs. Every prompt here repeats
# the full frame and style - the steel-blue octagon with copper rivets of the game icon (Asset 116)
# and the painted look of the key art (Assets 114/115) - so all 40 come out as one set, and names
# exactly one subject. Edit the subject in achievements.json, not in the generated files.
import json, os

PROJECT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace('\\', '/') + '/'
DATA = PROJECT + 'Tools/achievements.json'
OUT = PROJECT + 'Docs/AI/AchievementIconPrompts/'
SOURCE = 'Docs/Steam/achievement_icons/source/'
GROUP_TITLES = {'story': 'Story and stages', 'classes': 'Classes', 'builds': 'Builds', 'mastery': 'Mastery', 'challenges': 'Challenges', 'endless': 'Endless', 'heat': 'Heat'}

STYLE = (
    'Square achievement icon, 1024 x 1024 pixels, for the sci-fantasy defence roguelite Heartforge, '
    'in exactly the style of the game\'s key art and app icon: a stylised hand-painted illustration with clean '
    'dark outlines, soft cel shading, worn steel-blue metal, copper rivets and warm amber (#FFB347) light. '
    'The square is filled edge to edge by a dark slate stone background and a bold octagonal steel-blue metal '
    'frame with eight copper rivets; a thin {glow} glow runs along the inside of the frame. Inside the frame, '
    'on a dark blue-grey field with a soft vignette, one single centred emblem fills about 70 percent of the '
    'inner area: {subject}. One strong, simple silhouette that still reads at 64 x 64 pixels, lit from the '
    'front, nothing else in the picture. No text, no letters, no numbers, no logos, no user interface, no '
    'watermark, no signature. Avoid: {avoid}.'
)


def prompt_for(entry, glow):
    return STYLE.format(glow=glow, subject=entry['subject'], avoid=entry['avoid'])


def is_rejected(entry):
    """True while the saved picture is still the one marked "redo" (same SHA-1); a replacement clears it."""
    import hashlib
    path = PROJECT + SOURCE + entry['api'] + '.png'
    return bool(entry.get('redo_sha1')) and hashlib.sha1(open(path, 'rb').read()).hexdigest() == entry['redo_sha1']


def state(entry, delivered):
    # "redo" in achievements.json marks a delivered picture that shows the wrong thing; the icon
    # script ignores it and keeps the draft until a new one replaces it.
    if delivered and entry.get('redo') and is_rejected(entry):
        return 'redo'
    return 'delivered' if delivered else 'open'


def page(entry, glow, delivered):
    status = {
        'delivered': 'DELIVERED - `' + SOURCE + entry['api'] + '.png` exists',
        'redo': 'REDO - the saved picture is wrong (' + str(entry.get('redo')) + '); the draft badge stays in use until it is replaced',
        'open': 'NOT DELIVERED - the draft badge is in use',
    }[state(entry, delivered)]
    hidden = ' Hidden on Steam until unlocked.' if entry.get('hidden') else ''
    note = ['**Note:** ' + entry['note'], ''] if entry.get('note') else []
    return '\n'.join([
        '# ' + entry['api'] + ' - ' + entry['en'] + ' / ' + entry['de'],
        '',
        '**Status:** ' + status,
        '',
    ] + note + [
        '| | |',
        '| --- | --- |',
        '| Group | ' + GROUP_TITLES[entry['group']] + ' - frame glow ' + glow + ' |',
        '| Unlocks when | ' + entry['en_desc'] + hidden + ' |',
        '| Save as | `' + SOURCE + entry['api'] + '.png` (1024 x 1024, PNG) |',
        '',
        '## Prompt',
        '',
        '```',
        prompt_for(entry, glow),
        '```',
        '',
        '## Before saving',
        '',
        '- One emblem, centred, with the same octagon frame and copper rivets as the other icons.',
        '- No text, letters or numbers anywhere - regenerate if the image added any.',
        '- Zoom out to about 64 px: the subject must still be recognisable.',
        '- Then run `python Tools/build_achievement_icons.py`; it makes the 256 x 256 JPG and the grey',
        '  locked version from this picture.',
        '',
    ])


data = json.load(open(DATA, encoding='utf-8'))
glows = data['group_names']
os.makedirs(OUT, exist_ok=True)
rows = []

for entry in data['achievements']:
    glow = glows[entry['group']]
    delivered = os.path.exists(PROJECT + SOURCE + entry['api'] + '.png')
    with open(OUT + entry['api'] + '.md', 'w', encoding='utf-8', newline='\n') as handle:
        handle.write(page(entry, glow, delivered))
    rows.append('| [' + entry['api'] + '](' + entry['api'] + '.md) | ' + entry['en'] + ' | '
                + GROUP_TITLES[entry['group']] + ' | ' + {'delivered': 'delivered', 'redo': '**redo**', 'open': '**open**'}[state(entry, delivered)] + ' |')

done = sum(1 for row in rows if row.endswith('| delivered |'))
readme = '\n'.join([
    '# Achievement icon prompts (Asset 117)',
    '',
    'One prompt per Steam achievement icon - ' + str(len(rows)) + ' files, generated by `Tools/build_achievement_prompts.py`',
    'from `Tools/achievements.json`. Do not edit the files by hand; change the subject in the JSON and',
    'run the script again.',
    '',
    '**Status:** ' + str(done) + ' of ' + str(len(rows)) + ' delivered.',
    '',
    '## Why one prompt per icon',
    '',
    'The single Asset 117 prompt, with a `[SUBJECT]` slot and a list of subjects per group, did not give',
    'usable icons (owner, 2026-10-18). Each file below is complete on its own: the same frame and style',
    'in every prompt, so the pictures read as one set, and one concrete subject per picture.',
    '',
    '## The set',
    '',
    '- **Frame:** the octagonal steel-blue frame with copper rivets of the game icon (Asset 116,',
    '  `Docs/Steam/store_art/source/game_icon_1024.png`) - generate a picture next to it to compare.',
    '- **Style:** the painted look of the key art (Assets 114 and 115).',
    '- **Group colour:** a thin glow inside the frame - warm amber for story, teal for classes, orange for',
    '  builds, violet for mastery, crimson for challenges, white-hot for Endless - so the groups can be told',
    '  apart at a glance.',
    '- **No text or numbers** in any icon: Steam shows the name and description beside it, and digits',
    '  drawn by an image model come out wrong.',
    '- Only the unlocked picture is needed; the grey locked one is made from it.',
    '',
    '## Delivering',
    '',
    '1. Generate from the file\'s prompt, 1024 x 1024.',
    '2. Save as `' + SOURCE + '<API name>.png` (the file says the exact name).',
    '3. Run `python Tools/build_achievement_icons.py` - it builds both 256 x 256 JPGs in',
    '   `Docs/Steam/achievement_icons/` and keeps drafts for the rest.',
    '4. Run `python Tools/build_achievement_prompts.py` to update the status here.',
    '5. Upload the changed pairs to Steamworks (Stats & Achievements, each achievement\'s edit row) and',
    '   publish.',
    '',
    '| API name | Name | Group | Picture |',
    '| --- | --- | --- | --- |',
] + rows + [''])
with open(OUT + 'README.md', 'w', encoding='utf-8', newline='\n') as handle:
    handle.write(readme)

print(len(rows), 'prompt files and README.md in', OUT, '-', done, 'delivered')
