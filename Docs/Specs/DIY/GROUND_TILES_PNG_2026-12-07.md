# Stage 2-5 ground tiles as real PNG — proposal and as built, 2026-12-07

**Roadmap 0.4:** *"Bodenkacheln Stage 2-5 - JPEG-Daten hinter .png-Namen (W-5)"* (OPEN_TOPICS W-5).
**Owner 2026-12-07:** convert them now.

Status: built 2026-12-07 (see §3); ships in 0.3.0 (2026-12-08), invisible to players.

## 1. Problem

`Assets/Art/Environment/Arena/stage{2..5}_ground_tileset.png` started with the JPEG signature
(`FF D8 FF E0`), Stage 1's with the PNG one. Unity and the runtime loader sniff the bytes, so they
loaded, but any tool that trusts the extension (an image editor's save, a validator, a future alpha
edge) breaks, and W-5 waited on "a need for transparency" to fix it.

## 2. Decision

Re-save each as a real PNG from its decoded pixels: lossless from what is on disk now (the JPEG
artefacts stay, nothing new is lost), same size, same name, so every path and `.meta` keeps working.
No alpha is added; the tiles are opaque floors.

## 3. As built

- All eight files (Stages 2-5 in `Assets/Art/` and in the `StreamingAssets/Art/` mirror) re-saved with
  PIL as PNG: signature `89 50 4E 47`, still 1408 × 768.
- **Pixels identical** to the committed JPEG decode (compared against `git show HEAD:`), all four stages.
- Size: 0.6-1.1 MB → 1.2-2.2 MB each (PNG of a photo-like texture), about +6.5 MB in the repo and +3.2 MB
  in a build (the mirror ships; `Assets/Art` is Editor-only).
- `validate` (`ArtPipelineRequest.txt`): mirror up to date, all 25 StageThemeData paths resolve; no new note.
- Not checked: the in-game look (it cannot change: same pixels, same importer settings in the `.meta`).
