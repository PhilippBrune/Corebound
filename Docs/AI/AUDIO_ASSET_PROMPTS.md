# Audio Asset Prompts

Diese Datei enthält Prompts für die Audio-Assets (Musik-Loops und SFX-Cues), die `AudioCueData`/`BossAudioCueData`/`WaveAudioCueData`/`FactoryAudioCueData`/`MainMenuAudioCueData` und `MusicStateData` aktuell nur als prozedural erzeugte Sinuston-Platzhalter abbilden (`ProceduralToneFactory`). Sobald echte Clips vorliegen, werden sie einfach in die jeweiligen `AudioClip`-Felder der ScriptableObject-Assets gezogen (`_clipVariations` bzw. `_clip`) — der Code fällt automatisch auf den Platzhalterton zurück, solange die Felder leer sind, es ist also kein Code-Risiko, das schrittweise zu befüllen.

## Empfohlenes kostenloses KI-Tool

**Für SFX (kurze Ein-Schuss-Sounds): ElevenLabs Sound Effects** (elevenlabs.io, Text-zu-SFX-Modell). Kostenloses Kontingent reicht für kurze, wenige-Sekunden-Sounds wie sie hier gebraucht werden; Ergebnis ist direkt als .mp3/.wav exportierbar, keine Lizenzprobleme für ein eigenes Spielprojekt (Free-Tier-Nutzungsbedingungen prüfen, falls das Spiel später kommerziell erscheinen soll).

**Für Musik-Loops (Calm/Combat/Boss): Stable Audio Open** (Stability AI, offene Gewichte, kostenlos über den Hugging-Face-Space `stabilityai/stable-audio-open-1.0` nutzbar, keine Account-Kosten). Erzeugt bis zu ~47s Instrumentalmusik/Loops aus Textprompts, eignet sich gut für kurze, seamless-loopbare Ambient-/Combat-Layer. Alternativ, falls ein Konto-basierter Dienst bevorzugt wird: **Suno** (kostenloses Tageskontingent) — eher für songartiges Material, für reine Instrumental-Loops ist Stable Audio Open zielgenauer.

Beide Tools sind aktuell (Stand 2026) kostenlos nutzbar ohne Kreditkarte für den hier benötigten Umfang. Für Loop-Nahtlosigkeit empfiehlt sich, im Export ein kurzes Crossfade/Fade-In-Out selbst in einem freien Editor (z. B. Audacity) zu glätten, falls das generierte Ergebnis am Loop-Punkt hörbar knackt.

## Lokales Hosting (RTX 2080, 8 GB VRAM)

**Ollama selbst kann das nicht** — Ollama hostet ausschließlich Text-/Sprach-LLMs, kein Audio-Generierungsmodell. Für lokale Audio-Generierung brauchst du ein separates Setup:

- **Empfehlung: Stable Audio Open lokal über ComfyUI.** ComfyUI hat native Audio-Nodes für Stable Audio Open; das Modell läuft in fp16 komfortabel in 8 GB VRAM für die hier benötigten kurzen Clips (Sekunden bis ~45s). Lizenz (Stability AI Community License) erlaubt kommerzielle Nutzung für Einzelpersonen/kleine Teams bis zu einer Umsatzgrenze — für ein Early-Access-Solo-/Kleinteam-Projekt in der Regel unkritisch, Lizenztext vor Release trotzdem einmal selbst gegenchecken.
- **Alternative für SFX speziell: AudioGen/MusicGen (Meta AudioCraft)**, ebenfalls lokal auf einer 8-GB-Karte lauffähig (kleine/mittlere Checkpoints). Wichtig: die veröffentlichten Gewichte stehen unter einer **Non-Commercial-Lizenz (CC-BY-NC)** — nur für Prototyping/interne Tests nutzen, nicht für Assets, die im veröffentlichten Spiel landen sollen, falls das Spiel kommerziell erscheinen soll.

Für ein Early-Access-Spiel, das später verkauft werden soll, ist Stable Audio Open (lokal oder über den kostenlosen Hugging-Face-Space) der unkompliziertere Weg als AudioGen/MusicGen.

### Lokales Setup — Stand 2026-09-08

Automatisiert bereits erledigt (auf dieser Maschine):

1. ComfyUI nach `C:\Users\Philipp\ComfyUI` geklont.
2. Python-venv unter `ComfyUI\venv` mit CUDA-fähigem PyTorch 2.5.1 (cu121) — verifiziert, erkennt die RTX 2080.
3. Alle ComfyUI-`requirements.txt`-Pakete installiert (Node-Unterstützung für Audio ist bereits Teil von ComfyUI selbst: `comfy_extras/nodes_audio.py`, `comfy/ldm/audio`).

Noch manuell nötig (braucht Browser-Login, kann nicht automatisiert werden):

1. Auf https://huggingface.co/stabilityai/stable-audio-open-1.0 einloggen und die Lizenzbedingungen einmalig akzeptieren (gated Repo).
2. Die Checkpoint-Datei (`.safetensors`) herunterladen und nach `C:\Users\Philipp\ComfyUI\models\checkpoints\` legen.
3. ComfyUI starten: `C:\Users\Philipp\ComfyUI\venv\Scripts\python.exe main.py` im Ordner `C:\Users\Philipp\ComfyUI`, dann `http://127.0.0.1:8188` im Browser öffnen.
4. Im ComfyUI-Menü „Workflow → Browse Templates" nach einer Audio-/Stable-Audio-Vorlage suchen (ComfyUI bringt Standard-Vorlagen mit, sobald ein passender Checkpoint im `checkpoints`-Ordner liegt) statt einen Workflow von Hand zu bauen.
5. Die 19 Prompts oben einzeln in den Positive-Prompt-Node eintragen, `EmptyLatentAudio`-Dauer passend zur jeweiligen Zielspiellänge setzen (siehe Tabelle unten), rendern, als `.wav`/`.mp3` speichern und in die jeweiligen `AudioClip`-Felder der `AudioCueData`/`MusicStateData`-Assets ziehen.

### Wichtig: `EmptyLatentAudio`-Dauer bestimmt die Ausgabelänge, nicht der Prompt-Text

**Erkenntnis aus Audio 04/05 (2026-09-08):** `sfx_combat_hit`/`sfx_combat_death` wurden mit "roughly 0.1-0.15 seconds" im Prompt generiert, kamen aber trotzdem als ~47s-Dateien zurück — mit jeweils mehreren wiederholten Varianten des kurzen Sounds hintereinander, nicht einem einzelnen langen Klang. Die Sekundenangabe im Prompt-Text beeinflusst offenbar nur, wonach der generierte Inhalt klingt (kurzer perkussiver Treffer vs. langer Ton), nicht die tatsächliche Dateilänge — die wird ausschließlich vom `EmptyLatentAudio`-Node-Parameter bestimmt. Die Sekundenangaben in den Prompts unten bleiben deshalb als Inhalts-Vorgabe stehen, sind aber **kein Ersatz** für das manuelle Setzen der Node-Dauer.

Empfohlene `EmptyLatentAudio`-Werte je nach Ziel-Länge des Cues, mit Puffer statt exaktem Wert (zu knapp bemessen riskiert einen abgeschnittenen Klang, siehe Erfahrung mit sfx_combat_death oben):

| Ziel-Länge im Prompt | Empfohlene `EmptyLatentAudio`-Sekunden | Betrifft |
|---|---|---|
| ~0.07-0.2s | 1.5s | Audio 06-09, 13, 16-19 (Wave Start/Elite/Complete/Intermission, Boss Phase Change, alle Menu-Cues, Factory) |
| ~0.25-0.35s | 2s | Audio 10-12 (Stage Complete, Boss Warning, Boss Spawn) |
| ~0.4-0.5s | 2.5s | Audio 14 (Boss Defeat) |
| ~30-45s (Musik) | 45s (Maximum) | Audio 01-03 |

Auch bei diesen kürzeren Einstellungen kann das Modell mehrere Wiederholungen statt eines einzelnen Klangs erzeugen — das ist kein Fehler, sondern nutzbar: mehrere echte Varianten aus einer Generierung sind besser als eine (`AudioCueData._clipVariations` ist ein Array, `AudioManager` wählt bereits zufällig daraus). Bei Bedarf beim Zuschneiden helfen (Amplituden-Analyse + ffmpeg, wie bei Audio 04/05 gemacht) statt jede Datei einzeln von Hand in einem Editor zu suchen.

Globaler Stilrahmen für alle Prompts:

- stylized sci-fantasy industrial defense setting, not orchestral-epic, not chiptune
- short, punchy, readable one-shot cues for SFX; steady, non-distracting, loop-friendly beds for music
- no vocals, no spoken lines, no baked-in game logos or voice tags
- deliver as mono or stereo .wav/.mp3, normalized, no clipping

## Musik-Loops (MusicStateData)

### Audio 01 - Music Calm

Target: Assets/Audio/Music/music_calm_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

A calm, low-tension ambient loop for the "between waves" state of a sci-fantasy industrial defense game. Sparse, slow synth pads with a faint mechanical hum undertone, subtle rhythmic pulse suggesting an idle factory/Core system rather than silence. Should feel safe but purposeful, not sleepy. Seamlessly loopable, roughly 30-45 seconds, no percussion hits, no melody spikes that would clash with UI sounds.

### Audio 02 - Music Combat

Target: Assets/Audio/Music/music_combat_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

A mid-tension driving combat loop for a top-down action roguelite with tower-defense and factory elements. Steady rhythmic percussion, industrial synth bass, a repeating tense melodic motif, energy that supports fast decision-making without becoming exhausting over a multi-minute wave. Seamlessly loopable, roughly 30-45 seconds, no vocals, headroom left for hit/impact SFX layered on top.

### Audio 03 - Music Boss

Target: Assets/Audio/Music/music_boss_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

A high-tension boss-encounter loop for a sci-fantasy industrial defense roguelite. Heavier percussion, darker bass tone, a more aggressive and urgent melodic motif than the standard combat loop, communicating a distinct threat escalation while staying in the same instrumental palette/family as the combat loop so the transition feels related, not jarring. Seamlessly loopable, roughly 30-45 seconds, no vocals.

## Combat SFX (AudioCueData)

### Audio 04 - Combat Hit

Target: Assets/Audio/SFX/sfx_combat_hit.mp3

**Status:** DELIVERED and wired.

Prompt:

A short, punchy impact sound effect for a projectile or melee hit landing on an enemy in a sci-fantasy action game. Crisp, tight, mid-frequency thud with a subtle metallic/energy edge. Roughly 0.1-0.15 seconds, no reverb tail, mono, suitable for rapid repeated triggering without becoming fatiguing.

### Audio 05 - Combat Death

Target: Assets/Audio/SFX/sfx_combat_death.mp3

**Status:** DELIVERED and wired.

Prompt:

A short enemy-death/dissolve sound effect for a top-down sci-fantasy action game. A quick downward-pitched energy dissipation sound, slightly longer and more resolved than a hit sound, communicating finality without being harsh. Roughly 0.3-0.4 seconds, no reverb tail, mono.

## Wave-Event SFX (WaveAudioCueData)

### Audio 06 - Wave Start

Target: Assets/Audio/SFX/sfx_wave_start.mp3

**Status:** DELIVERED and wired.

Prompt:

A short alert chime signaling a new enemy wave beginning in a sci-fantasy defense game. Bright, clear, single rising tone, urgent but not alarming, roughly 0.15 seconds, mono, cuts through combat noise without being harsh.

### Audio 07 - Elite Wave

Target: Assets/Audio/SFX/sfx_wave_elite.mp3

**Status:** DELIVERED and wired.

Prompt:

A short warning chime signaling an elite/stronger enemy wave beginning in a sci-fantasy defense game. Lower-pitched and slightly more dissonant variant of a standard wave-start chime, communicating heightened danger. Roughly 0.18 seconds, mono, no reverb tail.

### Audio 08 - Wave Complete

Target: Assets/Audio/SFX/sfx_wave_complete.mp3

**Status:** DELIVERED and wired.

Prompt:

A short resolving success chime signaling an enemy wave has been cleared in a sci-fantasy defense game. Bright, upward two-note resolution, satisfying but brief, roughly 0.18 seconds, mono.

### Audio 09 - Intermission

Target: Assets/Audio/SFX/sfx_wave_intermission.mp3

**Status:** DELIVERED and wired.

Prompt:

A short, calm transitional chime signaling the intermission/planning phase between waves in a sci-fantasy defense game. Soft, settling single tone, communicates a breathing moment. Roughly 0.12 seconds, mono, no reverb tail.

### Audio 10 - Stage Complete

Target: Assets/Audio/SFX/sfx_stage_complete.mp3

**Status:** DELIVERED and wired.

Prompt:

A short triumphant fanfare-style sound effect signaling an entire stage has been completed in a sci-fantasy defense roguelite. More elaborate and satisfying than the wave-complete chime, a brief rising multi-note flourish, roughly 0.25-0.3 seconds, mono, no vocals, no baked reverb longer than the cue itself.

## Boss-Event SFX (BossAudioCueData)

### Audio 11 - Boss Warning

Target: Assets/Audio/SFX/sfx_boss_warning.mp3

**Status:** DELIVERED and wired.

Prompt:

A short ominous warning sound signaling an imminent boss encounter in a sci-fantasy defense game. Low rumbling tone with a sharp rising edge, communicates dread and urgency. Roughly 0.25 seconds, mono, no reverb tail.

### Audio 12 - Boss Spawn

Target: Assets/Audio/SFX/sfx_boss_spawn.mp3

**Status:** DELIVERED and wired.

Prompt:

A short, heavy impact/arrival sound effect for a boss entering the arena in a sci-fantasy defense game. Deep bass hit with a metallic industrial resonance, communicates scale and weight. Roughly 0.35 seconds, mono, no melodic content.

### Audio 13 - Boss Phase Change

Target: Assets/Audio/SFX/sfx_boss_phase_change.mp3

**Status:** DELIVERED and wired.

Prompt:

A short, sharp alert sound effect signaling a boss transitioning to a new combat phase in a sci-fantasy defense game. Bright, tense, single distinctive tone, easily distinguishable mid-fight from other cues. Roughly 0.2 seconds, mono, no reverb tail.

### Audio 14 - Boss Defeat

Target: Assets/Audio/SFX/sfx_boss_defeat.mp3

**Status:** DELIVERED and wired.

Prompt:

A short but satisfying victory sound effect for defeating a boss in a sci-fantasy defense roguelite. A resolving downward-then-upward energy collapse followed by a bright final resolve tone, communicating a big win. Roughly 0.4-0.5 seconds, mono, no vocals.

## Factory SFX (FactoryAudioCueData)

### Audio 15 - Resource Generated

Target: Assets/Audio/SFX/sfx_factory_resource_generated.mp3

**Status:** RETIRED 2026-12-26 - deleted with the Factory (0.4.4); do not deliver again.

Prompt:

A very short, light mechanical "ding"/chime sound effect for a factory production node generating a resource in a sci-fantasy industrial defense game. Small, crisp, positive tick sound, must be pleasant even when triggered frequently in quick succession. Roughly 0.08 seconds, mono, no reverb tail.

## Main-Menu SFX (MainMenuAudioCueData)

### Audio 16 - Menu Open

Target: Assets/Audio/SFX/sfx_menu_open.mp3

**Status:** DELIVERED and wired.

Prompt:

A short UI sound effect for opening a menu panel in a controller-first sci-fantasy game. Soft rising swoosh with a subtle mechanical panel-sliding character. Roughly 0.14 seconds, mono, no reverb tail.

### Audio 17 - Menu Navigate

Target: Assets/Audio/SFX/sfx_menu_navigate.mp3

**Status:** DELIVERED and wired. Also the co-op card timer's countdown tick (0.4.1 T6: `AudioCue_ChoiceTick` / `AudioCue_ChoiceTickLast`, pitch 1.25, via `UITheme_Default`).

Prompt:

A very short, subtle UI tick sound effect for moving focus between menu entries in a controller-first sci-fantasy game. Light, neutral click/tick, unobtrusive even when triggered rapidly. Roughly 0.07 seconds, mono.

### Audio 18 - Menu Confirm

Target: Assets/Audio/SFX/sfx_menu_confirm.mp3

**Status:** DELIVERED and wired.

Prompt:

A short, positive UI confirmation sound effect for a controller-first sci-fantasy game. Clear, bright, single affirmative tone communicating a successful selection. Roughly 0.12 seconds, mono, no reverb tail.

### Audio 19 - Menu Cancel

Target: Assets/Audio/SFX/sfx_menu_cancel.mp3

**Status:** DELIVERED and wired.

Prompt:

A short, neutral UI cancel/back sound effect for a controller-first sci-fantasy game. Slightly lower-pitched and softer than the confirm sound, communicating a step back without feeling like an error. Roughly 0.1 seconds, mono, no reverb tail.

## Stage Boss Loops (2026-09-14, 5-Stage Concept)

`MusicStateData` only has three global states (Calm/Combat/Boss) - there is no per-stage music-swapping code yet, and adding one is a bigger architecture change than this pass covers. The pragmatic middle ground matching [Stages.md](../Specs/Stages.md)'s 5-stage concept: keep the shared Calm/Combat loops (Audio 01-02) as-is across all stages, but give each stage's boss fight its own **variant of the Boss loop** (Audio 03) that layers a stage-specific motif on top of the same instrumental family - `BossData` would need a `_musicOverride` field (`AudioClip`, falls back to the shared boss loop when unset) for `MusicStateController` to check, the same optional-override pattern `WaveAudioCueData`'s `HasRealXClip` already uses elsewhere. These four loops are that per-boss layer for Stage 2-5's bosses (Stage 1 keeps the existing shared Boss loop, Audio 03).

### Audio 20 - Boss Loop Reactor Sentinel (Stage 2)

Target: Assets/Audio/Music/music_boss_stage2_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

A high-tension boss-encounter loop for a reactor-guardian fight in a sci-fantasy industrial defense roguelite, in the same instrumental family as the base combat/boss loops. Add a pulsing, alarm-like containment-field motif and a resonant metallic drone underneath the percussion, suggesting an unstable reactor core. Heavier percussion and darker bass than the standard combat loop. Seamlessly loopable, roughly 30-45 seconds, no vocals.

### Audio 21 - Boss Loop Salvage Overseer (Stage 3)

Target: Assets/Audio/Music/music_boss_stage3_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

A high-tension boss-encounter loop for a scrapyard-overseer fight in a sci-fantasy industrial defense roguelite, in the same instrumental family as the base combat/boss loops. Grittier, more percussive than the standard boss loop, with a mechanical clanking/junkyard-machinery rhythm layer suggesting drones being launched from wreckage. Heavier percussion and darker bass than the standard combat loop. Seamlessly loopable, roughly 30-45 seconds, no vocals.

### Audio 22 - Boss Loop Cryo Warden (Stage 4)

Target: Assets/Audio/Music/music_boss_stage4_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

A high-tension boss-encounter loop for a frost-guardian fight in a sci-fantasy industrial defense roguelite, in the same instrumental family as the base combat/boss loops. Colder and sparser than the standard boss loop, with a shimmering high-register crystalline motif (bell-like or glassy texture) layered over the usual heavier percussion and dark bass, suggesting an icy, controlled threat rather than raw aggression. Seamlessly loopable, roughly 30-45 seconds, no vocals.

### Audio 23 - Boss Loop Final Boss (Stage 5, Core Nexus)

Target: Assets/Audio/Music/music_boss_stage5_loop.mp3

**Status:** DELIVERED and wired.

Prompt:

The most intense boss-encounter loop in the game for the final Core Nexus fight in a sci-fantasy industrial defense roguelite, in the same instrumental family as the base combat/boss loops but pushed further: the heaviest percussion, darkest bass and most aggressive melodic motif of the set. Briefly and subtly echo the containment-alarm motif (Audio 20), the junkyard-machinery rhythm (Audio 21) and the crystalline high-register motif (Audio 22) within the arrangement, so the final fight musically resolves the previous three boss themes instead of introducing an unrelated fourth one. Seamlessly loopable, roughly 30-45 seconds, no vocals.

## Run Completion (2026-09-15)

Neither a "you beat the game" cue nor a credits track exists yet - `WaveManager.CompleteStage()`'s `ShouldEndRunOnCompletion()` branch (Stage 5/Core Nexus, `IsFinalStage`) currently has no dedicated musical payoff beyond the existing Audio 10 (Stage Complete) SFX chime. These two fill that gap: a short victory sting for the moment the run actually ends, and a longer credits loop/track for whatever screen follows it.

### Audio 24 - Run Victory Sting

Target: Assets/Audio/Music/music_run_victory_sting.mp3

**Status:** DELIVERED and wired (2026-09-30) - `AudioCue_RunVictorySting`, played by `StoryDirector` whenever a run is won; the first win also shows the story's ending card.

Prompt:

A short, triumphant victory sting for completing an entire run in a sci-fantasy industrial defense roguelite - the payoff moment after defeating the Final Boss (Core Nexus). More elaborate, resolved and ceremonial than the Stage Complete chime (Audio 10): a rising fanfare-like flourish that resolves into a warm, settled final chord, echoing the white-gold "Core Nexus" motif established in the Stage 5 boss loop (Audio 23) rather than introducing new unrelated melodic material. Roughly 4-6 seconds, not intended to loop, no vocals, no baked reverb longer than the cue itself.

### Audio 25 - Credits Loop

Target: Assets/Audio/Music/music_credits_loop.mp3

**Status:** DELIVERED and wired (2026-09-30) - `StoryData_Default._creditsLoop`, played through `MusicStateController.PlayOverride` while the Credits tab in Records is open; the menu music returns when it closes.

Prompt:

A warm, reflective instrumental loop for the credits screen of a sci-fantasy industrial defense roguelite, in the same instrumental family as the game's Calm loop (Audio 01) but more melodically developed and satisfying to listen to on repeat for several minutes - this plays while the player reads scrolling credits, not during gameplay. Gentle synth pads, a slow, memorable melodic theme that echoes the game's amber/steel-blue "Core" motif established across the Calm and Combat loops, subtle mechanical-hum undertone kept very low in the mix. Seamlessly loopable, roughly 45-60 seconds, no percussion hits or sudden dynamic spikes that would feel jarring on a long loop, no vocals.

## Arena Objectives (2026-09-27)

Die Salvage Cache (Arena-Objective, siehe [OPEN_TOPICS.md](../OPEN_TOPICS.md)) erscheint mitten in
einer Wave an einer zufälligen Position und läuft ab, wenn niemand sie einsammelt. Der ganze Sinn
ist eine Entscheidung unter Zeitdruck — und genau die funktioniert nur, wenn der Spieler das
Erscheinen **hört**, ohne hinsehen zu müssen: er kämpft gerade woanders. Das Ablaufen braucht
ebenfalls einen eigenen Cue, sonst bleibt "verpasst" unsichtbar.

Alle drei gehören in eine gemeinsame Klangfamilie, damit sie als ein System lesbar sind, und dürfen
Boss-Telegraphen (Audio 11–13) nicht überdecken.

### Audio 26 - Arena Objective Spawn

Target: Assets/Audio/SFX/sfx_objective_spawn.mp3

**Status:** DELIVERED and wired.

Prompt:

A short attention-pulling alert for a salvage container appearing somewhere in the arena of a sci-fantasy industrial defense game. A bright two-note rising ping with a faint metallic container-latch undertone, clearly audible over ongoing combat but distinctly lighter and less threatening than a boss or wave warning - this is an opportunity, not a danger. Roughly 0.25 seconds, mono, no reverb tail.

### Audio 27 - Arena Objective Claimed

Target: Assets/Audio/SFX/sfx_objective_claimed.mp3

**Status:** DELIVERED and wired.

Prompt:

A short satisfying pickup sound for claiming a salvage container in a sci-fantasy industrial defense game. A clasp releasing followed by a warm resolving chime, richer and more rewarding than the small resource-pickup tick but shorter than a wave-complete fanfare. Must feel like a reward worth having crossed the arena for. Roughly 0.3 seconds, mono.

### Audio 28 - Arena Objective Lost

Target: Assets/Audio/SFX/sfx_objective_lost.mp3

**Status:** DELIVERED and wired.

Prompt:

A short deflating sound for a salvage container expiring uncollected in a sci-fantasy industrial defense game. A soft downward two-note fall with a faint mechanical powering-down undertone. It must read as a missed opportunity, not as damage or failure - disappointed, never punishing. Roughly 0.25 seconds, mono, no reverb tail.

## Protecting the Core (2026-10-12)

`Specs/DIY/CORE_PROTECTION_FEEL_2026-10-07.md`, decision P2-1: a Core under attack was silent,
so a player fighting elsewhere learned about it from the health bar, too late. The hit sound has to
be heard *over* combat without being mistaken for it.

### Audio 29 - Core Hit

Target: Assets/Audio/SFX/sfx_core_hit.wav

**Status:** DELIVERED 2026-12-05 as a synthesized stand-in (`Tools/synth_sfx.py`; no generator was
at hand): `sfx_core_hit.wav`, 0.32 s mono, a pitch-dropping low thud with a short inharmonic ring
at 523 Hz. Wired as the only Clip Variation of `AudioCue_CoreHit.asset`, so every Core hit (at most
once per 0.4 s, from `CoreDefenseDirector`) plays it instead of the procedural low tone. Not yet
heard in the game. Replace it with a generated clip any time by dropping it into the same cue;
audio is an imported asset, so there is no StreamingAssets mirror to update.

Prompt:

A deep, resonant impact for a crystalline energy Core being struck in a sci-fantasy industrial defense game - the sound of something precious and alive taking a hit. A low, heavy thud with a short glassy resonance ringing above it, like a bell inside a reactor, clearly distinct from every weapon, enemy and tower sound and from the boss warning (Audio 11). It must cut through busy combat as an alarm without being shrill, and stay pleasant when it repeats every half second during a swarm. Roughly 0.3 seconds, mono, a short natural decay, no long reverb tail.

## Card reveal (2026-10-20)

`Specs/DIY/REWARD_SHOP_READABILITY_2026-10-19.md`, decision P5-1: the three reward or shop cards
land left to right, and a Rare-or-better card should be *heard* before it is read. Both cues are
assigned in `UITheme_Default.asset` and played by `CardFaceView` on reveal.

### Audio 30 - Card Reveal, Rare or better

Target: Assets/Audio/SFX/sfx_card_reveal_rare.wav

**Status:** DELIVERED 2026-12-05 as a synthesized stand-in (`Tools/synth_sfx.py`):
`sfx_card_reveal_rare.wav`, 0.30 s mono, struck-steel partials on C6 rising about a semitone with
a beating sparkle on top. Wired as the only Clip Variation of `AudioCue_CardRevealRare.asset`, which
plays it when a Rare or Epic card lands. Not yet heard in the game. Replace it with a generated clip
any time by dropping it into the same cue.

Prompt:

A short, bright metallic sting for a valuable card being revealed in a sci-fantasy industrial roguelite - a crisp shimmer of struck steel with a small glassy sparkle on top, rising slightly in pitch, clearly rewarding but light enough to hear twice in a row on one screen. Roughly 0.3 seconds, mono, no reverb tail longer than the sound, distinct from every weapon, shop and UI sound.

### Audio 31 - Card Reveal, Legendary

Target: Assets/Audio/SFX/sfx_card_reveal_legendary.wav

**Status:** DELIVERED 2026-12-05 as a synthesized stand-in (`Tools/synth_sfx.py`):
`sfx_card_reveal_legendary.wav`, 1.0 s mono, a soft low thud under the Rare reveal's steel strike a
sixth lower plus a warm harmonic layer, gliding up two semitones and settling. Wired as the only Clip
Variation of `AudioCue_CardRevealLegendary.asset`, which plays it when a Legendary card lands. Not
yet heard in the game. Replace it with a generated clip any time by dropping it into the same cue.

Prompt:

A rising, warm chime with a low, soft impact underneath for the rarest card in a sci-fantasy industrial roguelite appearing - a brief swell of amber light turned into sound: a deep thud, then a glowing bell-like tone that rises and settles, ceremonial but not a fanfare. Roughly 1 second, mono, a natural decay, no vocals, clearly bigger than the Rare sting (Audio 30) and in the same family.

### Audio 32 - Logo Intro Sting

Target: Assets/Audio/SFX/sfx_logo_intro_hum.wav (file name kept so the wiring stays the same)

**Status:** DELIVERED 2026-12-05 as a synthesized stand-in (`Tools/synth_sfx.py`):
`sfx_logo_intro_hum.wav`, 2.5 s stereo, a 55 Hz swell and a distant machine spinning up, with an
amber chime on D5 (and a soft fifth) 0.5 s in, where the intro's flare peaks. Wired: assigned to
`_logoIntroClip` on `MainMenuAudioCue_Default.asset`, so `MainMenuLogoIntro`
(`Specs/DIY/LOGO_INTRO_2026-11-22.md`) plays it instead of starting the menu music early. Not yet
heard in the game. Replace it with a generated clip any time by dropping it into the same field.

Prompt:

A short opening sting for the studio logo of a sci-fantasy industrial defense roguelite, about 2.5 seconds: a deep, warm swell as a dormant crystal core wakes, a soft metallic resonance like a huge machine powering on far away, and at the peak a clear glassy chime in amber tones that rings out and fades naturally. Cinematic but restrained, no drums, no melody longer than two notes, no vocals, no whoosh clichés. Stereo, a soft start, a clean natural tail, mixed to sit just under the main menu music that follows it.

## Weapon cues (2026-12-07, WEAPON_FEEL)

One fire and one critical cue per weapon, played by `WeaponAudioCuePlayer` from each weapon's
`WeaponPresentationData` (`_fireClip`, `_criticalClip`). Before 2026-12-07 all 18 fields were empty and
every weapon played a sine tone. Proposal and design: `Docs/Specs/DIY/WEAPON_FEEL_2026-12-07.md`.

### Audio 33-50 - Weapon fire and critical, nine weapons

Target: Assets/Audio/SFX/sfx_weapon_<id>_fire.wav and sfx_weapon_<id>_critical.wav, for <id> = rapid,
smg, spread, beam, cryo, launcher, nova, railgun, scorcher (33/34 Rapid, 35/36 SMG, 37/38 Spread,
39/40 Beam, 41/42 Cryo, 43/44 Launcher, 45/46 Nova, 47/48 Railgun, 49/50 Scorcher; odd = fire).

**Status:** DELIVERED 2026-12-07 as synthesized stand-ins (`Tools/synth_sfx.py`, 44.1 kHz 16-bit mono WAV)
and wired: all 18 assigned on `WeaponPresentation_*.asset`, volumes matched to the other SFX. Played in
two autopilot runs without errors; **not yet heard by anyone**. Replace any one with a recorded clip by
dropping it into the same field.

Prompt (per weapon, for a real recording later; the critical version is the same shot with a short
bright rising metallic ping on top, in the same family):

- **Rapid:** a crisp, light sci-fi rifle shot, a sharp crack with a small mechanical click, under 0.1 s, made to repeat 10 times a second without tiring.
- **SMG:** a very light, high, ticking shot, quieter than the Rapid, under 0.07 s, for a twin submachine gun firing extremely fast.
- **Spread:** a short shotgun-like energy blast, a low punch with a rattle of fragments, about 0.2 s.
- **Beam:** a falling buzzy laser zap with a soft hum under it, about 0.15 s.
- **Cryo Lance:** a glassy icy chime with a cold hiss, like a crystal shard leaving a barrel, about 0.2 s.
- **Scatter Launcher:** a low hollow tube "thoonk" with a puff of air and a latch click, about 0.3 s.
- **Nova Pulse:** a rising energy swell that blooms into a ringing pulse, about 0.3 s.
- **Railgun:** a hard electric snap, a falling metallic zing and a deep body, the heaviest shot in the set, about 0.35 s.
- **Scorcher:** a short flamethrower burst, a whoosh with a low roar and a little crackle, about 0.2 s.

All mono, no reverb tail longer than the sound, distinct from each other and from every tower, enemy and UI sound.

## Stage music, Calm and Combat per stage (2026-12-09, STAGE_AUDIO)

Stage 1 keeps the shared Calm / Combat loops (Audio 01-02). Stage 2-5 get their own pair, each in the
family of that stage's boss loop (Audio 20-23), so a stage sounds like one piece: **Calm** is the stage's
texture without drums for the intermission, **Combat** is the same texture over the shared driving
groove. Played by `MusicStateController` (`_calmStageClips` / `_combatStageClips`, since slice 18 F1;
an empty slot falls back to Audio 01-02). Proposal: `Docs/Specs/DIY/STAGE_AUDIO_2026-12-09.md`.

Tool: Stable Audio Open (ComfyUI, `EmptyLatentAudio` 45 s) or Suno instrumental. Trim to a clean loop
(Audacity: cut at a bar line, 20 ms crossfade). Export MP3 192 kbps or WAV, normalized to about -14 LUFS
like the existing loops.

### Audio 51 - Calm Loop Reactor Depths (Stage 2)

Target: Assets/Audio/Music/music_calm_stage2_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A calm, low-tension ambient loop for the between-waves break in the reactor stage of a sci-fantasy industrial defense roguelite. Cool blue-violet mood: a slow resonant metallic drone, a soft pulsing containment-field tone that rises and falls like breathing, faint distant pipe hiss and machine hum. No drums, no melody spikes, no alarm sounds, safe but slightly uneasy, in the same instrumental family as a darker reactor boss theme. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 52 - Combat Loop Reactor Depths (Stage 2)

Target: Assets/Audio/Music/music_combat_stage2_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A mid-tension driving combat loop for the reactor stage of a top-down sci-fantasy industrial defense roguelite. Steady industrial percussion at about 120 BPM, a pulsing synth bass, a cold resonant metallic drone and a short repeating containment-pulse motif in a blue-violet, electric mood. Energy for fast decisions without exhausting the player over several minutes, headroom left for weapon and impact sounds, no alarm sirens. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 53 - Calm Loop Salvage Fields (Stage 3)

Target: Assets/Audio/Music/music_calm_stage3_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A calm, low-tension ambient loop for the between-waves break in an open scrapyard of wrecked machines, sci-fantasy industrial defense roguelite. Rusty, dusty mood: a warm low drone, slow distant metallic creaks and soft clanks used as gentle rhythm, wind over sheet metal, a sparse plucked or mallet motif. No drums, nothing sudden, relaxed but worn and lonely. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 54 - Combat Loop Salvage Fields (Stage 3)

Target: Assets/Audio/Music/music_combat_stage3_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A mid-tension driving combat loop for a scrapyard stage of a top-down sci-fantasy industrial defense roguelite. Gritty, percussive and mechanical: junkyard-machinery rhythm made of struck metal, chains and hydraulic hits over a punchy industrial drum groove at about 125 BPM, a distorted low synth bass and a short rough repeating motif, rust-orange mood. Leave headroom for weapon and impact sounds. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 55 - Calm Loop Cryo Vaults (Stage 4)

Target: Assets/Audio/Music/music_calm_stage4_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A calm, low-tension ambient loop for the between-waves break in a frozen cryo-storage facility, sci-fantasy industrial defense roguelite. Icy white-blue mood: sparse glassy bell and crystal tones with long gentle decay, a soft cold pad, a very faint low hum of cooling machinery, occasional tiny ice creaks. No drums, spacious and still, beautiful but cold. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 56 - Combat Loop Cryo Vaults (Stage 4)

Target: Assets/Audio/Music/music_combat_stage4_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A mid-tension combat loop for a frozen cryo-vault stage of a top-down sci-fantasy industrial defense roguelite. Colder and sparser than a standard combat track: tight, dry industrial percussion at about 115 BPM, a deep clean synth bass, and a shimmering high-register crystalline motif of glassy bells over it, controlled and precise rather than aggressive. Leave headroom for weapon and impact sounds. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 57 - Calm Loop Core Nexus (Stage 5)

Target: Assets/Audio/Music/music_calm_stage5_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

A calm but tense ambient loop for the between-waves break in the final stage of a sci-fantasy industrial defense roguelite, a vast core chamber in white-gold light against deep black. A slow, wide, warm pad with a deep pulse like a giant heart, faint echoes of earlier themes (a resonant metallic drone, a distant metallic clank, a glassy bell) woven in very softly, a sense of awe and the end approaching. No drums, no sudden sounds. Seamlessly loopable, 40-45 seconds, no vocals.

### Audio 58 - Combat Loop Core Nexus (Stage 5)

Target: Assets/Audio/Music/music_combat_stage5_loop.mp3

**Status:** DELIVERED and wired - file on disk since 2026-12-13 (renamed from `*.mp3.mp3` 2026-12-15, GUID kept), in `MusicStateController` on `SampleScene.unity` since slice 18 F1 (2026-12-15). About 3 min long instead of 40-45 s; loop point not yet heard by the owner.

Prompt:

The most intense regular combat loop for the final core-chamber stage of a top-down sci-fantasy industrial defense roguelite. Heavy driving industrial percussion at about 130 BPM, a powerful dark synth bass, a bright white-gold lead motif, and brief subtle echoes of the earlier stages (a pulsing reactor drone, a metallic junkyard rhythm hit, a glassy crystal figure) in the arrangement, so it feels like everything converging. Still leave headroom for weapon and impact sounds, not as overwhelming as a boss theme. Seamlessly loopable, 40-45 seconds, no vocals.

## Synthesized cues for towers, enemies, bosses, transitions and the new weapons (2026-12-15, STAGE_AUDIO §3.4)

All 33 are synthesized by `Tools/synth_sfx.py` (44.1 kHz 16-bit mono WAV in `Assets/Audio/SFX/`, seeded, so
a re-run writes the same bytes; the script fails on clipping, an edge click, DC or a wrong length, and on a
crit ping that does not stand out). Appended after the 22 older cues, whose files stayed byte-identical.
**Nobody has heard them yet** - agents cannot hear; the owner check is open (slice 18 §2). All 20 tower and enemy cues were
played at least once in the F2 autopilot runs (`towers god 1`, `steam towers god 4`, `mortal 5`; SUMMARY `AUDIO played[...]`). Volumes on the
cue assets: volume = 10^((target - loudest 50 ms) / 20), target -45 dB for tower fire (6 dB under the
weapons, about -39), -39 for build, upgrade and enemy deaths, -42 for enemy attacks. Throttles (STAGE_AUDIO
§3.2): tower fire 0.08 s; enemy death 0.05 s and 6 per second; enemy attack 0.15 s. Replace any file with a
recorded clip of the same name to keep every reference.

### Audio 59-66 - New weapons, fire and critical

Target: Assets/Audio/SFX/sfx_weapon_<id>_fire.wav and _critical.wav for <id> = arc_caster (59/60, crackle
zap), shredder (61/62, shrapnel rip), glaive (63/64, spinning whir), mine_layer (65/66, drop clunk); odd = fire.
Same rule as Audio 33-50: the critical clip is the shot plus a bright rising steel ping.

**Status:** SYNTHESIZED 2026-12-15 (slice 18 F2), with `.meta`. **Audio 59-62 wired** 2026-12-15 (C1) as `_fireClip` /
`_criticalClip` on `WeaponPresentation_ArcCaster` (volume 0.069 / 0.119) and `WeaponPresentation_Shredder` (0.040 / 0.083),
by the loudest-50 ms rule: fire -39 dB (Shredder -41, a fast weapon like SMG and Scorcher), crit -34.2 dB (the level of
the nine older crits). Weapon cues are clips on the presentation, not `AudioCueData`; SUMMARY counts them by clip name.
**Audio 63-64 wired** 2026-12-15 (C2) on `WeaponPresentation_Glaive` (volume 0.077 / 0.081): fire -37 dB, the level of the
other slow weapons (Launcher -36.9, Railgun -35.9; the Glaive fires every 0.9 s), crit -34.2 dB. **Audio 65-66 wired**
2026-12-16 (C3) on `WeaponPresentation_MineLayer` (volume 0.042 / 0.075; loudest 50 ms -9.5 / -11.8 dB): fire -37 dB (a slow
weapon, one mine every 0.8 s), crit -34.2 dB. The fire clip plays when a mine is laid; the burst uses the shared splash VFX
and has no cue of its own. All eight new weapon clips are wired.

### Audio 67-72 - Towers

- **Audio 67** `sfx_tower_ballista_fire.wav` (string snap + bolt whoosh, 0.24 s) - **Status:** SYNTHESIZED and wired 2026-12-15 (F2): `AudioCue_TowerBallistaFire` on `Tower_Ballista._fireCue`.
- **Audio 68** `sfx_tower_mortar_fire.wav` (deep tube thump, 0.35 s) - **Status:** SYNTHESIZED and wired 2026-12-15 (F2): `AudioCue_TowerMortarFire` on `Tower_Mortar._fireCue`.
- **Audio 69** `sfx_tower_sentinel_fire.wav` (short electric zap, 0.12 s) - **Status:** SYNTHESIZED and wired 2026-12-15 (F2): `AudioCue_TowerSentinelFire` on `Tower_Sentinel._fireCue`.
- **Audio 70** `sfx_tower_support_fire.wav` (soft rising chime, 0.30 s) - **Status:** SYNTHESIZED and wired 2026-12-15 (F2): `AudioCue_TowerSupportFire` on `Tower_Support._fireCue`.
- **Audio 71** `sfx_tower_build.wav` (ratchet + clamp, 0.55 s) - **Status:** SYNTHESIZED and wired 2026-12-15 (F2): `AudioCue_TowerBuild` on `AudioManager._towerBuildCue` (`SampleScene.unity`).
- **Audio 72** `sfx_tower_upgrade.wav` (rising two-note servo, 0.60 s) - **Status:** SYNTHESIZED and wired 2026-12-15 (F2): `AudioCue_TowerUpgrade` on `AudioManager._towerUpgradeCue`.

No tower sell cue: towers cannot be sold (owner 2026-12-15, slice 18 Q1).

### Audio 73-86 - Enemies, death and attack start

`sfx_enemy_<id>_death.wav` / `_attack.wav`, on `Enemy_<Id>.asset` `_deathCue` / `_attackCue` through
`AudioCue_Enemy<Id>Death` / `Attack`. **Status (all 14):** SYNTHESIZED and wired 2026-12-15 (F2). An online
client still plays the shared death cue (it has no victim type, STAGE_AUDIO §2.3).

- **Audio 73/74** chaser (Chaser): light crunch 0.22 s / short hiss 0.18 s (contact hit)
- **Audio 75/76** ranged (Gunner): glass pop 0.25 s / charge whine 0.35 s (windup)
- **Audio 77/78** bruiser (Bruiser): heavy metal collapse 0.60 s / low growl-rev 0.45 s (charge)
- **Audio 79/80** areacontrol (Mortar): hollow boom 0.50 s / mortar cough 0.30 s (shells placed)
- **Audio 81/82** support (Relay Warden): power-down sweep 0.55 s / hum swell 0.45 s (shield granted)
- **Audio 83/84** saboteur (Saboteur): spark sputter 0.40 s / tool screech 0.30 s (tower taken offline)
- **Audio 85/86** splitter (Splitter): wet-metal split 0.35 s / clack 0.15 s (contact hit)

### Audio 87-91 - Bosses, transitions and events

- **Audio 87** `sfx_boss_eruption.wav` (rumble + debris tail, 1.5 s) - **Status:** SYNTHESIZED 2026-12-15 (F2); wired 2026-12-15 (B): `AudioCue_BossEruption` (volume 0.086, loudest 50 ms at −33 dB) on `CombatVfxSpawner._eruptionCue` in `SampleScene.unity`, played with the boss-death eruption. Not heard.
- **Audio 88** `sfx_boss_enrage.wav` (rising distorted synth, 0.75 s) - **Status:** SYNTHESIZED 2026-12-15 (F2); wired 2026-12-15 (B): `AudioCue_BossEnrage` (volume 0.032, −36 dB) on `CombatVfxSpawner._enrageCue`, once when the enrage pulse starts. Not heard.
- **Audio 89** `sfx_stage_change.wav` (whoosh + shimmer, 0.80 s) - **Status:** SYNTHESIZED 2026-12-15 (F2); wired 2026-12-15 (B): `AudioCue_StageChange` (volume 0.068, −36 dB) on `CombatVfxSpawner._stageChangeCue`, with the stage-change wave. Not heard.
- **Audio 90** `sfx_boss_helper_call.wav` (horn-like blast, 0.70 s) - **Status:** SYNTHESIZED 2026-12-15 (F2); wired 2026-12-15 (D): `AudioCue_BossHelperCall` (volume 0.067, −36 dB, 2 s throttle) on `BossAudioCue_Default._helperCallCue`, played by `BossAudioCuePlayer` on `BossEvents.OnBossHelpersCalled` (phase-start helpers and every reinforcement; online clients by `BossHelpersCalledRpc`). Not heard.
- **Audio 91** `sfx_event_warning.wav` (two-tone klaxon, 0.75 s) - **Status:** SYNTHESIZED 2026-12-15 (F2); wired 2026-12-16 (E1): `AudioCue_EventWarning` (volume 0.030, loudest 50 ms at −5.5 dBFS → −36 dB like the helper call, 2 s throttle) on `_warningCue` of `ArenaEvent_SlagSpill` / `_ContainmentBreach` / `_ScrapRain`, and since 2026-12-16 (E2) `_Whiteout` / `_CoreFlux`, played by `ArenaEventRuntime.BeginWave` when a wave announces its event (every copy online). Not heard.
