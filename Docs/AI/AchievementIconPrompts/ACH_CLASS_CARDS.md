# ACH_CLASS_CARDS - Signature Moves / Markenzeichen

**Status:** DELIVERED - `Docs/Steam/achievement_icons/source/ACH_CLASS_CARDS.png` exists

| | |
| --- | --- |
| Group | Classes - frame glow teal |
| Unlocks when | Collect all ten class cards. |
| Save as | `Docs/Steam/achievement_icons/source/ACH_CLASS_CARDS.png` (1024 x 1024, PNG) |

## Prompt

```
Square achievement icon, 1024 x 1024 pixels, for the sci-fantasy defence roguelite Heartforge, in exactly the style of the game's key art and app icon: a stylised hand-painted illustration with clean dark outlines, soft cel shading, worn steel-blue metal, copper rivets and warm amber (#FFB347) light. The square is filled edge to edge by a dark slate stone background and a bold octagonal steel-blue metal frame with eight copper rivets; a thin teal glow runs along the inside of the frame. Inside the frame, on a dark blue-grey field with a soft vignette, one single centred emblem fills about 70 percent of the inner area: a fan of five upright game cards, each showing one simple emblem - a rifle, a wrench, a magnet coil, a tower shield, a glass vial - with steel-blue frames. One strong, simple silhouette that still reads at 64 x 64 pixels, lit from the front, nothing else in the picture. No text, no letters, no numbers, no logos, no user interface, no watermark, no signature. Avoid: readable text on the cards, poker suits, numbers.
```

## Before saving

- One emblem, centred, with the same octagon frame and copper rivets as the other icons.
- No text, letters or numbers anywhere - regenerate if the image added any.
- Zoom out to about 64 px: the subject must still be recognisable.
- Then run `python Tools/build_achievement_icons.py`; it makes the 256 x 256 JPG and the grey
  locked version from this picture.
