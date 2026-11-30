# ACH_STATUS_TRIO - Bad Day / Schlechter Tag

**Status:** DELIVERED - `Docs/Steam/achievement_icons/source/ACH_STATUS_TRIO.png` exists

| | |
| --- | --- |
| Group | Builds - frame glow orange |
| Unlocks when | Poison, Shock and a Mark on one enemy at the same time. |
| Save as | `Docs/Steam/achievement_icons/source/ACH_STATUS_TRIO.png` (1024 x 1024, PNG) |

## Prompt

```
Square achievement icon, 1024 x 1024 pixels, for the sci-fantasy defence roguelite Heartforge, in exactly the style of the game's key art and app icon: a stylised hand-painted illustration with clean dark outlines, soft cel shading, worn steel-blue metal, copper rivets and warm amber (#FFB347) light. The square is filled edge to edge by a dark slate stone background and a bold octagonal steel-blue metal frame with eight copper rivets; a thin orange glow runs along the inside of the frame. Inside the frame, on a dark blue-grey field with a soft vignette, one single centred emblem fills about 70 percent of the inner area: the head of a rust-brown machine enemy hit by three effects at once: acid-yellow poison dripping down it, a crackling cyan electric arc across it and a magenta targeting reticle locked onto it. One strong, simple silhouette that still reads at 64 x 64 pixels, lit from the front, nothing else in the picture. No text, no letters, no numbers, no logos, no user interface, no watermark, no signature. Avoid: a skull, a human face.
```

## Before saving

- One emblem, centred, with the same octagon frame and copper rivets as the other icons.
- No text, letters or numbers anywhere - regenerate if the image added any.
- Zoom out to about 64 px: the subject must still be recognisable.
- Then run `python Tools/build_achievement_icons.py`; it makes the 256 x 256 JPG and the grey
  locked version from this picture.
