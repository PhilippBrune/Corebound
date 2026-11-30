# Logo intro before the title screen, 2026-11-22

**Owner request (playtest 2026-11-18):** an opening-screen mockup. Q4: **B**, a short logo intro
before the title (the title screen itself stays). Q14 (accepted 2026-11-22): about 2.5 s, any key
skips it, no studio name unless the owner gives one; **mockup first, built after the owner's go.**

**Status:** **built 2026-11-22** (owner: "implement as it is; for the open topics make
recommendations"). Section 3 holds the recommendations, section 4 what landed.

Evidence: `MainMenuCanvasPresenter` (the title screen, "Press Start", `IntroFlowData`),
`MainMenuSkinData` (logo and background textures), `Assets/Art/UI/MainMenu/heartforge_logo.png`.

## 1 · The sequence

![Logo intro](img/logo_intro.jpg)

| Time | What happens |
| --- | --- |
| 0.0-0.6 s | Black. The Heartforge logo fades in at the centre. |
| 0.6-1.6 s | The Core crystal in the O of FORGE flares once, amber, with a low hum. |
| 1.6-2.5 s | The logo fades while the title screen comes up behind it ("Press Start"). |

- Any key, button or click skips straight to the title screen; the skipping press does not also
  count as "Press Start".
- Every start of the game, not only the first: 2.5 s is short, and the skip is one press.
- No studio name. If the owner names one, it gets 1 s of its own before the logo.

## 2 · How it would be built

1. `MainMenuCanvasPresenter` gets an intro layer above the title: a black image and the logo image,
   both from `MainMenuSkinData`; a bloom sprite over the crystal (the soft disc the game already
   draws for shadows, tinted amber).
2. Timing in unscaled time; the title screen's own fade-in starts at 1.6 s.
3. The skip uses the same first-input path as "Press Start" with a `Time.frameCount` guard, so the
   one press cannot do both (CLAUDE.md, single-frame event consumption).
4. The hum: an existing UI cue, or a new one in `AUDIO_ASSET_PROMPTS.md` if none fits.

## 3 · Open - with recommendations

- **A studio name** - *recommendation:* none until you name one; the intro then gets 1 s for it before
  the logo, nothing else changes.
- **On a return from a run** - *recommendation and built:* no, only at game start. A return goes
  straight to the title as before.

## 4 · As built (2026-11-22)

- `MainMenuLogoIntro`, driven by `MainMenuCanvasPresenter`: black, the logo fading in (0-0.6 s), a
  flare on the crystal in the O of FORGE with a low hum (0.6-1.6 s), then the whole layer fading out
  over the title (1.6-2.5 s). Once per game session.
- **Skip:** any key, mouse button or gamepad button after the first 0.15 s; the press is held
  (`InputHold`), so it is not also "Press Start", and the title's mouse handling skips that click.
- **Hum:** a soft procedural 110 Hz tone until a sound is delivered - registered as Audio Asset 32,
  assigned through `_logoIntroClip` on the main menu's audio cue data.
- The autopilot skips the intro (it photographs the title at once), except in its `hints` variant.
- **Seen 2026-11-22** (`hints records 1`, shot `logo_intro`: the flare on the crystal). Two fixes on the
  way: the intro is decided in `Start`, since the title's visibility is set in another `Awake` and
  read too early it hid the intro; and each frame advances it at most 0.05 s, because the first frames
  after loading the menu can last a second and ran the whole intro unseen.
