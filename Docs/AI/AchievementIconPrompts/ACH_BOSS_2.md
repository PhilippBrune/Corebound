# ACH_BOSS_2 - Meltdown Averted / Kernschmelze verhindert

**Status:** DELIVERED - `Docs/Steam/achievement_icons/source/ACH_BOSS_2.png` exists

| | |
| --- | --- |
| Group | Story and stages - frame glow warm amber |
| Unlocks when | Defeat the Reactor Sentinel. |
| Save as | `Docs/Steam/achievement_icons/source/ACH_BOSS_2.png` (1024 x 1024, PNG) |

## Prompt

```
Square achievement icon, 1024 x 1024 pixels, for the sci-fantasy defence roguelite Heartforge, in exactly the style of the game's key art and app icon: a stylised hand-painted illustration with clean dark outlines, soft cel shading, worn steel-blue metal, copper rivets and warm amber (#FFB347) light. The square is filled edge to edge by a dark slate stone background and a bold octagonal steel-blue metal frame with eight copper rivets; a thin warm amber glow runs along the inside of the frame. Inside the frame, on a dark blue-grey field with a soft vignette, one single centred emblem fills about 70 percent of the inner area: a spherical reactor containment core with four short vented emitter arms, its violent blue-violet glow being clamped shut by three amber locking bands - a meltdown stopped just in time. One strong, simple silhouette that still reads at 64 x 64 pixels, lit from the front, nothing else in the picture. No text, no letters, no numbers, no logos, no user interface, no watermark, no signature. Avoid: explosions, a mushroom cloud, nuclear warning signs.
```

## Before saving

- One emblem, centred, with the same octagon frame and copper rivets as the other icons.
- No text, letters or numbers anywhere - regenerate if the image added any.
- Zoom out to about 64 px: the subject must still be recognisable.
- Then run `python Tools/build_achievement_icons.py`; it makes the 256 x 256 JPG and the grey
  locked version from this picture.
