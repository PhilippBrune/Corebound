---
name: gemini-art
description: Generate open sprites from Docs/AI/GRAPHICS_ASSET_PROMPTS.md in Gemini through Chrome and place them. /gemini-art [asset ids, e.g. 128-132 08b]
disable-model-invocation: true
---

Arguments: $ARGUMENTS

1. Run `python Tools/open_art_prompts.py $ARGUMENTS`. With no arguments it lists every open target.
   Show the owner a short table: asset, target file, size, `needs_code`, the first words of the status.
2. No ids given: ask the owner with `AskUserQuestion` which to generate (offer the open entries as
   options, ranges grouped like `128-132`). Ids given: go on with those.
3. Launch the `gemini-artist` agent (`Agent`, `subagent_type: gemini-artist`) with the chosen ids and
   anything the owner said about them. It runs in the owner's Chrome, so one agent at a time.
4. When it reports placed files: write `validate` into `ArtPipelineRequest.txt` (focus the Heartforge
   Editor window if it sits in the background) and check the `[ArtPipeline]` lines in `Editor.log`.
5. Relay the agent's report: what was placed, the candidates and failures, what still needs code or
   wiring, and the raws left in `pictures/`.
