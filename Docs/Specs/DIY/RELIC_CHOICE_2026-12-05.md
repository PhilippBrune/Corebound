# Relic Choice after a Boss — proposal, 2026-12-05

**Owner decision 2026-12-05:** *"Relikte sollen wählbar sein am Ende des Bosses."*

Status: built 2026-12-05 (compiles in review only; the parent session compiles and plays it).

## 1. Problem

A boss win hands out one random relic the player does not hold yet (`WaveManager.GrantBossDefeatRelic`
→ `CardService.TryGrantRandomRelic`) and shows it on the relic reveal (OverlayCanvas) for three seconds.
The player never decides anything. Relics are the most build-defining pick in a run, so the one moment
they arrive should be a choice, as Relics.md "Gameplay"/"Technical Design" always intended
(`OnRelicOffered` / `OnRelicSelected`) and the 2026-09-09 scope note deferred.

## 2. Decision

- After every boss the player is offered **up to three** relics not held yet (fewer when fewer remain;
  none left → no screen, the Endless fallback of Scrap and XP stays).
- The offer is rolled **once**, at the boss's defeat, and **saved** with the run. The relic is granted on
  the pick, and the same save write clears the offer.
- Only the boss source changes. The skill tree's start relics (Veteran's Cache, Relic Hunter) stay random.
- **Local co-op:** relics belong to a player's own hand (`CardService` per player, guests are guest hands).
  P1's relic is the choice; every guest keeps finding a random relic of their own (`CoopDirector`, C5),
  unchanged. Any connected device can steer the screen (it reads the devices like the round market).
- **Online:** every copy runs its own `CompleteBossEncounter` and its own card choice (`FollowHost`), and
  relics are per player, so **every player picks their own relic on their own copy**, exactly like the card
  reward. Nothing new is sent over the net. The others wait as they wait for a card: the choice sits inside
  `WaveManager.IsFinishingStage` and holds a local freeze, both of which `NetAvatar.IsHolding` publishes.
  A test client started with `-netautoready` takes the first relic (`NetSession.TickAutoChoice`).

## 3. Behaviour

Order after a boss, unchanged except for the reveal: "Boss Defeated" banner → card reward → **relic
choice** (where the reveal used to come) → a boss weapon waiting for a slot → the Core's story panel →
post-boss build phase / shop → next stage (or the ending on the last stage).

- The choice freezes time through `GameplayTimeScaleGuard` and locks gameplay input (`InputHold`), like
  the Endless round market. It cannot be cancelled; Esc / Start still open the pause menu.
- The stage waits for it: `WaveManager.TryLeaveReward` holds while an offer is pending.
- After the pick the relic applies at once; the reveal does not show it again (the player just saw it).
  `RelicEvents.RelicGranted` still fires, so achievements (First Relic, five relics) count as before.
- **Continue:** a quit while the card is open resumes into the card, then the same three relics. A quit
  after the card but before the relic resumes into the boss's reward state, the same three relics open,
  and the stage finishes from there. Quitting cannot reroll the offer (it is reused when one is pending)
  and cannot duplicate or lose the relic (grant and clear are one write).
- **Endless:** every boss offers a choice while unheld relics remain; after that the Scrap/XP fallback.
- **Last stage and guided run:** the choice still comes (it counts for achievements and the run history),
  then the run ends.

## 4. UI

A runtime canvas over the arena (like the round market, no scene edit): dimmed background, the title
"CHOOSE A RELIC" / "WÄHLE EIN RELIKT", three card faces side by side built from `CardFaceView` with
`CardFacePresentation.BuildRelic` (the Legendary frame and "Relic" ribbon of the reveal), revealed left to
right, the selected one raised and outlined. Input:

| Device | Move | Take |
| --- | --- | --- |
| Gamepad | D-pad / left stick left-right | A |
| Keyboard | ← → / A D | Enter / Space |
| Mouse | hover | left click |

A press in the frame the screen opens is ignored (`Time.frameCount` guard), and picks wait 0.35 s so a
mashed Confirm from the card screen does not take a relic unseen.

## 5. Data and code changes

| File | Change |
| --- | --- |
| `Gameplay/Relics/RelicOfferRules.cs` (new) | `Roll(pool, isEligible, count, randomBelow)`: up to N distinct eligible entries |
| `Gameplay/Relics/RelicChoicePresenter.cs` (new) | the screen; `IsOpen`, `IsPendingOrOpen`, `Take(index)`, `TakeFirstOpenOffer()` |
| `SaveSystem/RunSaveData.cs` | `_pendingRelicOfferIds` + setter, cleared in `SetInactive` |
| `Gameplay/Cards/CardService.cs` | `PendingRelicOffer`, `OfferBossRelics()`, `TakeRelicOffer(i)`; offer loaded in `Awake`, written with the selected relics |
| `Gameplay/Waves/WaveManager.cs` | boss rolls the offer instead of granting; `TryLeaveReward` holds; continue resumes a pending offer; adds the presenter |
| `Gameplay/Relics/RelicRevealPresenter.cs` | no reveal for the relic just picked on the choice |
| `Story/StoryDirector.cs`, `UI/NotificationPresenter.cs` | the panel line and the toasts wait for the choice |
| `Gameplay/Coop/Online/NetSession.cs` | `-netautoready` takes the first relic |
| `Editor/DebugAutopilot.cs` | every run: shot `relic_choice_stageN`, takes the first, logs `RELIC CHOICE offered=[a,b,c] picked=a` |
| `Editor/Tests/RelicOfferRulesTests.cs` (new) | the offer logic |

## 6. Test plan

- Edit Mode (`run RelicOfferRules` in `TestRequest.txt`): three distinct, none held or locked, fewer when
  fewer remain, none when none remain, duplicates in the pool count once.
- Autopilot `god 1` (Stage 1 boss → choice → Stage 2): `RELIC CHOICE` line, `relic_choice_stage1.png`,
  the run goes on to Stage 2; no stall report after the boss.
- `boss 1`: one choice per stage, five lines, run completes.
- `coop3 god 1`: P1 chooses, guests still log "found a relic"; no stall.
- `endless boss 1`: a choice per boss until the pool is empty, then the Scrap line.
- Continue (by hand): quit on the choice, Continue → same three relics; pick → relic count +1, once.
- Online: `online god 1` with a `-netautoready` client: both copies pass the boss; the client logs its pick.
