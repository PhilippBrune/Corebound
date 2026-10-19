# ACH_FAST_CLEAR - Overclocked / Übertaktet

**Status:** REDO - the saved picture is wrong (it shows a horned elite machine head with a violet flame, not the stopwatch); the draft badge stays in use until it is replaced

| | |
| --- | --- |
| Group | Challenges - frame glow crimson |
| Unlocks when | Finish a run in under 20 minutes of active time. Hidden on Steam until unlocked. |
| Save as | `Docs/Steam/achievement_icons/source/ACH_FAST_CLEAR.png` (1024 x 1024, PNG) |

## Prompt

```
Square achievement icon, 1024 x 1024 pixels, for the sci-fantasy defence roguelite Corebound, in exactly the style of the game's key art and app icon: a stylised hand-painted illustration with clean dark outlines, soft cel shading, worn steel-blue metal, copper rivets and warm amber (#FFB347) light. The square is filled edge to edge by a dark slate stone background and a bold octagonal steel-blue metal frame with eight copper rivets; a thin crimson glow runs along the inside of the frame. Inside the frame, on a dark blue-grey field with a soft vignette, one single centred emblem fills about 70 percent of the inner area: an old brass pocket stopwatch with its hands blurred by speed, crackling amber energy and motion streaks flying off it. One strong, simple silhouette that still reads at 64 x 64 pixels, lit from the front, nothing else in the picture. No text, no letters, no numbers, no logos, no user interface, no watermark, no signature. Avoid: digital clock numbers, readable numerals on the dial.
```

## Before saving

- One emblem, centred, with the same octagon frame and copper rivets as the other icons.
- No text, letters or numbers anywhere - regenerate if the image added any.
- Zoom out to about 64 px: the subject must still be recognisable.
- Then run `python Tools/build_achievement_icons.py`; it makes the 256 x 256 JPG and the grey
  locked version from this picture.
