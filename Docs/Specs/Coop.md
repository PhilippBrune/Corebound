# Co-op

Current as of 0.4.4 (2026-12-26).

## What it is for

Two or three players defend one Core together, through the same five stages or in Endless. There are two
ways to play: several players at one PC (also over Steam Remote Play Together, where a friend's controller
arrives like a local pad), and online, each player at their own PC. Local co-op is labelled "early access".
Online is labelled "(test)" until the open checks A1 and A2 at the end of this file have passed.

## Rules

### Players and scaling

At most 3 players (`CoopSession.MaxPlayers`), counted as local seats plus players on other PCs. Seat colours:
P1 orange, P2 cyan, P3 pink. All factors are in `CoopRules`.

| Players | Arena per side | Enemies per group | Enemy health | Enemy damage |
| --- | --- | --- | --- | --- |
| 1 | x1 | x1 | x1 | x1 |
| 2 | x1.25 | x1.7 | x1.4 | x1.15 |
| 3 | x1.4 | x2.3 | x1.7 | x1.25 |

Boss helpers use the enemy-count factor too. A fight has one boss in every player count.

Scrap factor on top of the stage's own factor, for the shared wallet of local co-op only
(`CoopRules.ScrapMultiplierFor`). Endless and online runs use x1.

| Players | Stage 1 | Stage 2 | Stage 3 | Stage 4 | Stage 5 |
| --- | --- | --- | --- | --- | --- |
| 2 | 1.25 | 1.12 | 0.90 | 0.82 | 0.80 |
| 3 | 1.50 | 1.25 | 0.80 | 0.65 | 0.60 |

### Falling and standing up

- A player who falls is down for the rest of the wave or the boss. Nothing stands them up earlier.
- When the wave or the boss is beaten, every fallen player stands up with 10 % health
  (`CoopRules.NextWaveHealth`). Field Medic, Second Wind Protocol, Phoenix Link and Last Light raise this.
- The run is lost when the Core falls or when every player is down at once.
- Online, a fallen player watches a living teammate and switches between them with Previous / Next.

### Local co-op: the lobby

Main menu > Co-op opens one screen for up to three seats. P1 is whoever opened it.

| Input | Pad | Keyboard |
| --- | --- | --- |
| Join, toggle Ready | A | Enter |
| Take Ready back, then leave | B | Esc |
| Class | left / right | left / right |
| Start weapon | LT / RT | R / F |
| Guest: which profile they play from | up / down | up / down |
| P1: Heat | up / down | up / down |
| P1: Run or Endless | LB / RB | Q / E |
| P1: Steam Remote Play invite (online: Steam lobby invite) | Y | I |
| P1: host online (test) | X | H |

- Any number of pads may join, and at most one keyboard. Each seat hears only its own devices.
- Everyone Ready with at least two seats starts the run after 1.2 s.
- Classes: a seat can only stand on a class its own profile has unlocked, or on Random, which is rolled at the start.
- Heat goes up to the lowest ladder among the picked classes. Endless has no Heat and must be unlocked.
- A guest takes the first free of this PC's profiles, or plays on the host's profile. With a profile of
  their own they use its classes, skills, upgrades and start weapon, and that profile gets the run's XP, cleared
  stages and Heat win (`GuestProfileSave`, `MetaRewardLedger`). Statistics, history, the run save and Steam
  achievements stay the host's.
- Continue on a co-op save opens the lobby with the saved seats. Each seat must be taken again; classes and
  weapons are the saved ones. Every guest's loadout, health, cards and relics are in the run save.

### Local co-op: the run

| Thing | Rule |
| --- | --- |
| Shared | Core, Scrap wallet, towers and tower slots, camera |
| Own per player | health, class, six weapon slots, cards, relics, shop column, build menu, weapon panel |
| Camera | frames all living players plus 1 m, up to the whole arena; players are held inside the picture |
| Card reward | one band per seat, all pick at the same time, 20 s; the last 5 s tick; at 0 the highlighted card counts |
| Undo | Cancel takes a pick back until everyone has picked; cards are applied only then |
| Boss relics | one after another, P1, P2, P3; only the choosing seat's devices count |
| Shop | one column per seat with 4 own offers (2 weapons, 2 other) and an own reroll |
| Shop limit | one weapon and one other card per seat and shop (Market Insider: one other more) |
| Shop price | mean Scrap income divided by the number of seats, see [Economy](Economy.md) |
| Shop end | Cancel is "done"; the shop closes when every seat is done; a seat without a live device is done at once |
| Weapon panel | each player opens their own with Select or I, drawn at 55 % size |
| Tower building | each player has their own menu; one slot serves one player at a time, whoever got there first |
| Salvage Cache | any living player can claim it |
| Pause | anyone opens it; the opener steers it; it ends when every seat has confirmed (Start or A, press again to take back) |
| Run end | one damage column per player; if a Remote Play session runs, Steam's window opens so the host can end it |

A seat with no plugged-in device counts as confirmed, and an absent opener hands the pause menu to P1.
Leaving the run is allowed to whoever holds the pause; so is ending it.

The teammates' names and health sit in the HUD's top band between P1's vitals and the wave block
(`CoopTeamStrip`), and as a thin bar over each head.

### Team cards

33 cards carry the tag `Team`. They are offered only with teammates. All of them together are 1 offer in 6 with
two players and 1 in 5 with three (`CardService.TeamOfferFactor`). They do not count for the card collection.
C, R, E, L are Common, Rare, Epic, Legendary; "once" cards do not stack.

| Card | Rarity | Effect per copy |
| --- | --- | --- |
| Buddy System | C | +6 % damage while a teammate is within 5 m |
| Cheer | C | heals 5 % of your health when any elite dies |
| Covering Fire | C | +10 % damage on enemies a teammate hit in the last 2 s |
| Field Medic | C | whoever fell stands up with 25 % more health |
| Quick Hands | C | whoever fell is untouchable for the first 3 s of the next wave |
| Relay Ammo | C | starting a reload refills 15 % of teammates' magazines within 6 m |
| Scrap Tithe | C | team Scrap gain +5 % |
| Shared Spoils | C | team Scrap gain +8 % |
| Spotter | C | teammates deal +10 % to enemies you hit in the last 3 s |
| Supply Drop | C | each teammate starts the wave with a 10 % health shield for 10 s |
| Bounty Split | R | an elite's Scrap again at 40 % per teammate |
| Core Bond | R | Core takes 5 % less damage while you stand (never below 40 % of the hit) |
| Crossfire | R | +25 % damage when two players hit one enemy within 1 s |
| Guardian Angel | R | once per stage you take 50 % of a lethal hit on a teammate within 6 m |
| Linked Barrels | R | +4 % damage per living teammate within 4 m |
| Overwatch | R | +25 % fire rate while a teammate is down |
| Pact of Signatures | R | class signature +15 % per teammate; in local co-op every copy strengthens P1's signature, the only one that runs |
| Second Wind Protocol | R | you stand up with 20 % more health |
| Swap Step | R, once | Interact in a fight swaps places with a teammate within 8 m, every 8 s |
| Tether | R | 20 damage per second along the line to the nearest teammate |
| Core Pact | E | Core takes 30 % less while every living player is within 8 m of it |
| Echo Fire | E | 10 % chance that a teammate's shot is copied from your place |
| Pack Tactics | E | +1 pierce per living teammate |
| Phoenix Link | E | your fall heals the nearest teammate by 50 %; you stand up with 40 % more |
| Rally | E | +20 % team fire rate for the first 8 s of the wave after someone fell |
| Rally Banner | E | a banner at your place at wave start: +15 % damage and speed within 5 m for 10 s |
| Scrap Bond | E | +50 % Scrap per teammate on every pickup |
| Shared Plating | E | you take 30 % of the damage of a teammate within 4 m (60 % at most) |
| Convergence | L, once | every 20 s one volley leaves from every teammate too |
| Last Light | L, once | the last one standing slows enemies to 70 % for 6 s, once per wave; the fallen stand up at full health |
| Last Stand | L, once | +40 % damage and +30 % speed while you are the only one standing |
| Lockstep | L, once | +40 % team damage while everyone moves the same way (within 30 degrees) |
| One Heart | L, once | the team shares one health pool; local co-op only |

### Online

The host's copy decides the run. The other copies follow it.

| Thing | Rule |
| --- | --- |
| Connection | Steam: friends-only lobby of 3 and Valve's relay (Steam Networking Sockets), no port forwarding |
| Without Steam | Unity Transport on port 7777, for development (`-nethost`, `-netjoin <address>`) |
| Who gets in | on Steam only members of the host's lobby; once a run plays, only its own players |
| Version | both sides need the same game version; otherwise the join is refused with both versions named |
| Host decides | waves, enemies, bosses, all hits, towers, barricades, Core, events, Salvage Cache claims |
| Each copy decides | its own player's movement and health, cards, shop, relic choice, wallet |
| Shots | a client's shots are drawn at once and flown for real on the host |
| Scrap | an own wallet per player; the host pays whoever reaches the pickup |
| Towers, barricades | a client pays and asks the host; what the host cannot place is refunded |
| Arena | one shared run seed, so every copy has the same layout and slot traits |
| Boss relics | all choose at the same time; once the host has chosen, a client has 30 s, then its first offer counts |
| Waiting | the next wave waits for every copy's card, shop, round market, relic and pending weapon |
| Pause | anyone's pause stops the run for all; it goes on when everyone has confirmed |
| Pause and screens | a card, shop, relic or weapon menu that is open is finished first; a line names who paused |
| Chat | T types; right stick click opens 8 quick lines; lines stay 8 s |
| Damage split | the host counts every hit and sends each player their own split every 5 s and at the run's end |
| Drop-out | noticed after 10 s; the others play on |
| Rejoin | the same install can come back into the running run, with its own save and its old seat |
| Host leaves | the run ends for everyone; clients go back to the main menu and their run save stays |
| Ending the run | only the host has "End run…"; there is no "Try again" online |
| Class extra pads | off online, because every copy must draw the same pads |
| Salvager reroll interest | off online |

Status and economy cards count whoever holds them: each copy sends its hand's shared values to the others
(`NetTeamHands`). War Chest, Reinvestment and Market Insider act on the holder's copy alone, since wallet and shop
are each player's own. A Scrap card that only the host can pay goes to the player who holds it.

Once a second the host publishes stage, round, layout, barricades, towers and Core health. A client that
differs twice in a row logs a mismatch (`NetCheck`); it does not correct itself.

## Where it lives

| Class | Role |
| --- | --- |
| `UI/MainMenu/CoopLobby` | lobby, local and online |
| `Gameplay/Coop/CoopSession` | seats, devices, classes, colours; survives the scene load |
| `CoopDirector` | guest bodies, head bars, stand-up, guest state in the run save |
| `CoopPlayers`, `CoopRules`, `TeamPlay` | who plays, nearest player; all scaling numbers; "is there a teammate" |
| `TeamCardDriver` | team cards that act on their own |
| `CoopRewardRows` | card bands, timer, undo |
| `Gameplay/Shop/CoopShopColumns`, `ShopService.Seats` | shop columns; seats and purchases |
| `Gameplay/Towers/TowerService.Seats`, `.Online` | build menu per seat; host-owned towers |
| `CoopPauseConfirm`, `Online/NetPause` | everyone-confirms rule, local and online |
| `CoopTeamStrip` | teammates in the HUD |
| `Online/NetSession`, `NetRoster` | connection, drop-outs, follow rules; version check and rejoin |
| `Online/NetAvatar`, `NetShots`, `NetEnemy`, `NetEnemyHost`, `NetBossMarks` | what travels between copies |
| `Online/NetRelics`, `NetCache`, `NetSpectate`, `NetChat`, `NetTeamHands`, `NetCheck` | one topic each |
| `Platform/SteamPlatform.Networking` | Steam lobby and transport |
| `Resources/Net/NetAvatar.prefab`, `NetEnemy.prefab` | network prefabs |
| `ScriptableObjects/Gameplay/Cards/Card_Team*` | the 33 team cards |

## Decisions

- 2026-11-23: co-op ships as early access; online is shown as "(test)".
- 2026-11-23: progress belongs to each player's own profile, not to the host.
- 2026-11-23: rejoin only; nobody new joins a running run.
- 2026-11-29: no early stand-up anywhere, so falling matters until the wave is beaten.
- 2026-11-29: One Heart stays local, because one health pool across PCs is a lot of network code for one card.
- 2026-12-08: a card must work whoever holds it, also online.
- 2026-12-14: online relics are chosen at the same time, each on their own screen.
- 2026-12-17: a local pause resumes only when every seat has confirmed; since 2026-12-26 online too.
- 2026-12-21: the co-op Scrap factor pays more early and less late, because the bigger waves overpay late.
- 2026-12-26: every local seat has its own shop column; the wallet stays shared.
- Not planned: host-checked movement (friends only), dedicated servers, host migration, mixing online with Remote Play guests.

## Limits and traps

- The co-op Endless leaderboard (`ENDLESS_FURTHEST_COOP`) is uploaded but shown nowhere in the game.
- Run history keeps the most players any wave had, online friends included (`RunSaveData.MostPlayers`), so a run a friend left
  early, or that was continued alone, still counts as co-op and goes to the co-op leaderboard.
- A local guest gets no class cards: only P1's class power runs on one PC (`CharacterEffects` is static), so they would do nothing.
- Online Endless rejoin, version refusal and message layouts assume the same build. Raise the version when a message changes.
- Never `GetComponent` a remote player as `PlayerCombatController`: they are `NetAvatar` objects.
- A solo run, Endless, Continue of a solo save or the guided run started from the menu ends a session that is still open, or a friend waiting in the menu would raise the difficulty. Runs together start from the lobby.
- A copy without window focus must keep ticking. `NetSession` turns `runInBackground` on; without it the connection times out.
- Enemy art is sent by file path, not sprite name, because runtime-loaded sprites have no name.
- Anything drawn only on the host needs a `NetBossMarks` or RPC path, or clients never see it.
- Leave Netcode's `ProtocolVersion` at 1 (`NetSession`): it is what turns away builds up to 0.4.3, which have no version check.
- Shots of an online friend's Arc Caster miss the arc-damage set bonus (known shortcut in `NetShots`).
- Echo Fire online reacts to at most 10 shots per second.
- Continuing a co-op run with another player count draws new shop offers.
- A guest whose pad drops while the shop is open is done with that shop.
- In the local pause a guest's A still reaches tower building.

### Still open (ids from the old COOP_ONLINE section 13)

- **A1** Steam path with two accounts: lobby, invite, Valve's relay, joining from the friends list and with
  `+connect_lobby`, a rejoin.
- **A2** A friend with real hands: build and upgrade a tower, raise a barricade, restart a tower after Tower
  Surge, walk into a Junk Rain crate, pause, chat, the weapon menu.
- **A3** Hit sounds by ear; the team cards in play; a guest profile getting its XP after a real run.
- **C12** Remove "(test)" from the lobby once A1 and A2 have passed.
- Swap Step and Guardian Angel have not been seen firing online.
