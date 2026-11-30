# Co-op for two or three players, 2026-11-22

**Owner request (playtest 2026-11-22):** *"Erstelle Konzept für neue Spielerweiterung für einen
Multiplayer-Mode. 2-3 Spieler über Steam. Dazu muss Map-Größe, Spawn-Anzahl, HP und Schaden angepasst
werden. Wenn ein Spieler die Runde nicht überlebt, werden alle wieder mit 10 % wiederbelebt in der
kommenden Runde. Tower-Plätze bekommt jeder Spieler für sich. Es sollen auch immer 2 Bosse spawnen.
Was kann noch so in solch ein Konzept?"* Asked back the same day: a spec first, built after the go.

**Status:** **being built over several rounds** (owner, 2026-11-23: the whole spec). **In 0.2.0 as
early access** (owner, second round of 2026-11-23): the lobby is in the main menu, local co-op and
Steam Remote Play Together, with the team sharing Scrap, cards and relics until step 3. Real online
netcode is its own spec, `COOP_ONLINE_2026-11-23.md`; co-op cards are `COOP_CARDS_2026-11-23.md`.
Section 8 tracks the build order.

Evidence: the single-player architecture - `PlayerController` / `PlayerCombatController` as one player,
static run state (`ArenaLayoutRuntime`, `EndlessRules`, `RunDamageLedger`, `CardService` per scene),
`Time.timeScale` pauses for reward, shop and pause, one camera (`CameraFollowController`),
`HeartforgeInputReader` per scene, `SteamPlatform` (Steamworks.NET), the layouts of TOWERS_AND_MAP.

---

## 1 · What is there

Heartforge is built for one player in every layer: one player object, one input reader, one camera,
one wallet, one card hand, and **every choice screen freezes time** (card reward, shop, weapon menu,
pause). None of that is wrong for single player, but each is a decision co-op has to make again.

## 2 · The mode

Two or three players defend one Core together through the same five stages (and Endless).

**The owner's rules:**
- **Scaling:** the arena, the spawns, enemy health and damage grow with the player count (table below).
- **Revive:** a player who falls is out for the rest of the wave and comes back at the next wave's start
  with 10 % health. The run ends only when the Core falls or every player is down at once.
- **Own tower pads:** every player has their own pads, marked in their colour; only they build there.
- **Two bosses:** every stage's boss fight brings two bosses - the stage's own and the previous stage's
  (Stage 1: two Corebreaker Wardens, the second with 60 % health).

**Proposed on top:**
- **Shared Core, own everything else:** each player has their own Scrap, loadout, cards and relics;
  Scrap pickups go to whoever collects them, wave payouts are split evenly.
- **Card rewards for everyone:** each player picks their own card from their own three, at the same
  time; the wave goes on when the last player has picked (a 20 s timer picks the first card after).
- **No freezing:** in co-op the shop, the weapon menu and pause do **not** stop time - a small panel
  over that player's half, the game keeps running (only the card reward holds, for everyone at once).
- **Pick each other up:** a downed player can also be revived mid-wave by a teammate standing beside
  them for 3 s (Interact held), at 30 % health - a second, active way back besides the next wave.
- **Class combos:** classes that play into each other in pairs - the Custodian's tether shields a
  teammate standing in it, the Engineer's overcharge works on every player's towers.
- **Pings:** one button marks a spot or an enemy for the others (Steam friends rarely share voice).
- **Shared camera or own camera:** online, each player has their own camera; on one screen, one camera
  framing all players, zoomed out by the arena's growth.
- **Revive markers, player colours, names over heads,** a co-op Records tab, a co-op Endless
  leaderboard, achievements for a co-op win and a two-player Endless round 10.

| Players | Arena | Enemies per group | Enemy health | Enemy damage | Bosses |
| --- | --- | --- | --- | --- | --- |
| 1 | as today | x1 | x1 | x1 | 1 |
| 2 | x1.25 per side | x1.7 | x1.4 | x1.15 | 2 |
| 3 | x1.4 per side | x2.3 | x1.7 | x1.25 | 2 (the second at 80 %) |

## 3 · Mockup

![Lobby and a two-player wave](img/multiplayer.jpg)

*Lobby:* two players with their classes and a "Ready" each, the host's invite button (Steam overlay).
*In the wave:* two players in their colours, their own pads, the shared Core, and two bosses.

## 4 · How it would reach Steam - two paths

**Path 1 · Local co-op, online through Steam Remote Play Together.** Two or three players on one
machine with gamepads; Steam streams the game to friends who join over the internet, and they play
with their own controllers - no netcode at all. Steam supports this for any local co-op game. The
whole design above works this way (one shared camera); latency is the stream's.

**Path 2 · Real online play.** Each player runs the game; the host simulates, the others send input and
receive state, over Steam Networking Sockets (Steamworks.NET has them) with Unity's Netcode for
GameObjects and a Steam transport. Every system that is a static or a singleton today (the list in
Evidence) has to become per-player or host-owned; every random roll has to happen once, on the host.

## 5 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| M1 | How it goes online | **Path 1 first** - local co-op with Steam Remote Play Together. It delivers co-op on Steam in a fraction of the work, and everything it builds (players, scaling, revive, pads, two bosses) is needed by Path 2 too. Path 2 only if Path 1 is played and wanted. |
| M2 | The owner's four rules | All four as written; the scaling table above as the first numbers, measured with the autopilot. |
| M3 | Economy | Own Scrap, cards, relics and loadout per player; Core shared; wave payouts split evenly. |
| M4 | Time | No freezing in co-op except the card reward, which waits for everyone (20 s timer). |
| M5 | Second way back | Yes: a teammate revives mid-wave by holding Interact 3 s beside them (30 % health). |
| M6 | The second boss | The previous stage's boss (Stage 1: a second Warden at 60 %). |
| M7 | Extras | Pings and player colours with the first version; class combos, co-op Records and the co-op leaderboard after it. |
| M8 | Endless | Co-op Endless with its own leaderboard, after the first version. |

## 6 · What it costs

- **Path 1** (local co-op): a second and third player through the whole run - input per gamepad,
  `PlayerController` / `PlayerCombatController` / wallet / cards / loadout per player, the HUD per
  player, the shared camera, the scaling table, revive, pads per player, two bosses, the no-freeze
  menus. **Several weeks**, done in this order: two players walking and shooting in one arena;
  scaling and revive; own economy and menus; two bosses; pads; polish.
- **Path 2** (online): Path 1 plus host authority for every system, state sync, a lobby on Steam
  matchmaking, reconnects and desyncs to test. **Several months**, and a rebuild of how the run's
  state is held - not something to start before Path 1 has been played.

## 7 · Open

- Whether the shared camera stays readable with three players at the arena's far ends - measured on
  the 2-player version before the third player is added.
- Controller count and keyboard: one keyboard player plus gamepads, or gamepads only (proposal: one
  keyboard-and-mouse player at most).

## 8 · Build order and progress

The order of section 6, each step played by the autopilot (a virtual gamepad per extra player)
before the next begins:

1. Players: a second and third player object with its own input (its own gamepad, or the keyboard
   and mouse), one camera framing all, enemies going for the nearest player, colours and names.
2. Scaling (the table in section 2) and the way back: down for the rest of the wave, back at 10 %
   when the next wave starts, a teammate's 3 s revive at 30 %; the run ends when the Core falls or
   every player is down.
3. Own economy: Scrap, cards, relics, loadout and class signature per player; payouts split evenly;
   card picks for everyone at once with the 20 s timer; shop, weapon menu and pause as panels that
   do not stop time.
4. Two bosses (the previous stage's as the second; Stage 1 a second Warden at 60 %).
5. Own pads per player, in their colour.
6. Pings, the lobby with Ready and the Steam invite (Remote Play Together), polish.

| Step | State |
| --- | --- |
| 1 Players | **built 2026-11-23**, played by the autopilot |
| 2 Scaling, revive | **built 2026-11-23**, played by the autopilot |
| 3 Own economy | **cards and relics per player built 2026-11-23** (`COOP_CARDS`); own Scrap, shop and pause panels next |
| 4 Two bosses | not started |
| 5 Own pads | not started |
| 6 Pings, lobby | **lobby built 2026-11-23** (in 0.2.0); pings not started |

### The lobby as built (2026-11-23, owner's answers)

- **Playtest 0.2.0, rebuilt as mockup A** (`img/coop_lobby_mockup_a.jpg`): New Run's class row once,
  with a P1/P2/P3 marker over each player's class (Left/Right moves it), three small seat strips with
  the class portrait, and P1's mode (LB/RB, Q/E) and Heat (Up/Down) chips; the hints are the keys of
  P1's device only. In a run, **teammates' health** shows as a bar over every player and as P2/P3 rows
  in the HUD's top band beside P1's vitals (`CoopTeamStrip`, measured from the HUD at runtime).
- **2026-11-23, later:** a local guest picks **one of this PC's profiles** (Up/Down; never the host's or
  another guest's) and plays its classes, skill trees and upgrades; the stage, class win, Heat and the
  run's XP go back into it (`GuestProfileSave`, `MetaRewardLedger.PayCoopGuests`). Steam achievements
  stay the host's account. The autopilot's guests never take a profile (Profile 2 rule). A **Random**
  card after the classes rolls a seat's class at launch. Online: section 8 of `COOP_ONLINE`.
- **Main menu row "Co-op"** (hint "early access") opens `CoopLobby`: P1 is whoever opened it; another
  pad presses A to join (B leaves), the keyboard joins with Enter - **any number of pads, at most one
  keyboard**, three seats. Each seat's class is one unlocked on the host's profile (before the
  rebuild LB/RB picked it, now Left/Right); A / Start (Enter) toggles Ready; everyone Ready, two or more, starts after 1.2 s.
- **P1 picks the mode:** a normal run or Endless (once unlocked), and the **Heat - up to the lowest
  ladder of the classes picked**; a co-op win counts for every class in the run (its Heat ladder and
  its class achievement).
- **Invite Steam friends** (Y / I): Steam's Remote Play Together invite (`SteamPlatform.ShowRemotePlayInvite`);
  the friend's controller then joins the lobby like a local pad. Outside Steam a note says it needs
  the game started through Steam.
- **Continue:** a co-op run is saved with the guests' classes, loadouts and health (`RunSaveData` co-op
  lists, written at every wave's end); Continue opens the lobby with those seats, each to be taken by a
  device pressing A.
- **Pays the host's profile;** Records marks the run "2P" / "3P"; co-op Endless goes to its own Steam
  board `ENDLESS_FURTHEST_COOP` (uploaded only - Records' Global and Friends tabs show the solo board).
- **Autopilot:** `coopmenuN` plays through the real lobby: every seat a virtual pad that presses A and
  Start.

### Steps 1-2 as built (2026-11-23)

- **Session:** `CoopSession` - one seat per player (devices, class, colour, start weapon), set before
  the run and cleared when the main menu loads. Nothing in the game sets it yet: no menu entry until
  the lobby (step 6), so a player build cannot reach co-op.
- **Players:** `CoopDirector` (added by `WaveManager` in a co-op run) builds each guest fresh beside
  P1 - its own `HeartforgeInputReader` with a private copy of the actions asset restricted to the
  seat's devices (`ConfigureGuest`, `RestrictToDevices`; P1's reader is narrowed to P1's devices),
  and `PlayerController` / `PlayerCombatController` with P1's settings (`CopyConfigFrom`). A guest
  plays its own class's stats and look (`RunProgressionSnapshot.CaptureFor`), starts with its seat's
  weapon, never writes the run save, and has no loadout panel, reticle or class signature yet (step 3).
- **One player for the old systems:** `PlayerCombatController.Primary` / `FindPrimary()` and
  `HeartforgeInputReader.Primary` / `FindPrimary()` - every lookup that meant "the player" now names
  P1 explicitly, so a guest can never be picked by accident.
- **Everyone else:** `CoopPlayers` - enemies and bosses go for the nearest living player, the camera
  follows the middle of the living players (and may zoom out as far as the arena grew). Player shots
  pass through every player (no friendly fire).
- **Marks:** a ring and a "P1 / P2 / P3" label in the seat's colour; "P2 DOWN" and the revive's
  percentage while down.
- **Scaling** (`CoopRules`, section 2's table): the layout is grown per side about its middle
  (`ArenaLayoutVariant.Scaled`), enemies per group, enemy health and enemy damage (Core included).
  Bosses keep their health - the second boss of step 4 is their scaling.
- **Down and back:** a fallen player lies still for the rest of the wave and stands up with 10 % when
  the next one starts; a teammate holding Interact within 1.3 for 3 s brings them back at 30 %. The
  run fails only when the Core falls or every player is down at once.
- **Autopilot:** `coopN` (N = 2 or 3) - virtual gamepads, a driver per guest, a `COOP` line per wave
  state. **Seen:** `coop3 god 1` and `coop3 mortal boss 1` (2026-11-23): three players, arena x1.4,
  enemies x2.3, 7 revives by a teammate and the wave revives, the run lost only with all three down;
  the first run showed friendly fire, now off.
