# Co-op online - real netcode over Steam, 2026-11-23

**Owner request (2026-11-23):** co-op "Local and Online (via Steam) should be possible"; asked back:
**real online netcode**, with Remote Play Together as the online path until it exists, and this spec
first.

**Status:** **steps 1-5 built, "Online (test)"**: 1-3 in 0.2.2 (2026-11-23), 4-5 in 0.2.3 (2026-11-24; owner:
steps 4 and 5 fully, Scrap per player, freeze for all for now), a "beta pack" from steps 6 and 8 in 0.2.4
(boss attacks on every PC, drop-outs), the rest of steps 6-8 in 0.2.5 (section 11), team cards online in
0.2.9 (section 12). Everything still open, as of 2026-11-29: section 13.

Evidence: the co-op build so far (`CoopSession`, `CoopDirector`, `CoopPlayers`, `CoopRules`, the
lobby `CoopLobby`), `SteamPlatform` (the only Steamworks.NET user), and the statics and singletons
listed in section 3.

---

## 1 · What changes for the player

- **Host a co-op game online:** the lobby's "Invite Steam friends" opens a **Steam lobby** instead of
  Remote Play Together; friends join from the invite or their friends list. Each runs their own copy
  of Heartforge at their own resolution, with their own controls and their own menus.
- **Each player sees their own screen**, their own camera around themselves (the spec's online case),
  their own HUD, card picks and shop - nothing waits for one shared screen.
- **Latency:** the host plays with none; the others with their ping (Steam's relay, typically
  30-80 ms in Europe). Movement and shooting feel immediate (predicted locally); hits and kills arrive
  with the ping.
- Local co-op and Remote Play Together stay as they are.

## 2 · How it works

![Host-authoritative co-op over Steam](img/coop_online.jpg)

- **Host-authoritative:** the host (P1) runs the whole simulation - waves, enemies, bosses, towers,
  projectiles and hits, the economy, every random roll. Clients send their input and their menu
  choices and draw the state the host sends.
- **Netcode for GameObjects (NGO)** for the replication: `NetworkObject`s for players, enemies,
  bosses, towers, pickups; state at 20 Hz with interpolation; events (a kill, a card picked, a wave
  started) as RPCs. Projectiles are not replicated one by one: the host sends "fired" events and each
  client draws the shots itself.
- **Steam Networking Sockets** as NGO's transport (an open-source Steamworks.NET transport for NGO):
  Valve's relay, NAT punch-through, no port forwarding, and the friend's Steam ID as the address.
- **Steam lobby** (`ISteamMatchmaking`): created by the host, joined through the invite or the
  friends list; carries the run settings (mode, Heat) and each seat's class until the run starts.

## 3 · What must become host-owned or per player

Every one of these is a static or a scene singleton today, written for one machine:

| System | Today | Online |
| --- | --- | --- |
| `WaveManager`, spawns, gate plan | runs locally | host only; clients mirror state and events |
| Enemies, bosses, signature attacks | local simulation | host simulates; `NetworkObject` transforms, attack events |
| Projectiles, hits, status effects | local | host decides hits; clients draw shots from events |
| Players | local input | client-owned input, host-validated movement, predicted locally |
| Towers, barricades, pads | local | host owns; build/upgrade requests from clients |
| Cards, shop, relics, Scrap | one `CardService` / wallet | per player on the host (`COOP_CARDS` and step 3 first) |
| `ArenaLayoutRuntime`, `EndlessRules`, `HeatRules`, `EndlessMarket`, `RunDamageLedger`, `CharacterEffects` | statics | host values, sent once per stage / round |
| `GameplayTimeScaleGuard`, pause, hit-stop | freeze the world | never in an online run (a client cannot stop the host's time) |
| Random rolls | `UnityEngine.Random` everywhere | host only; clients never roll |
| Run save, Continue, achievements | local | host saves the run; each player's own profile earns XP and achievements |

## 4 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| N1 | Netcode library | **Netcode for GameObjects** (Unity's own, free, fits the project's GameObject design) with a Steam Networking Sockets transport. Not Mirror or Photon: Mirror would also work but is a second ecosystem; Photon costs per user. |
| N2 | Authority | **Host-authoritative** with client-side prediction for the own player only. |
| N3 | Lobby | **Steam lobby**, invite through the overlay, run settings in the lobby data. |
| N4 | Order | After `MULTIPLAYER` steps 3-6 locally - online multiplies every per-player system, so they should exist first. |
| N5 | Progression | Each player's **own profile** gets XP, unlocks and achievements for an online run; Continue belongs to the host. |
| N6 | Pause and slow-motion | **None online**; menus are panels over a running game. |

## 5 · Build order and cost (honest)

| Step | Work | Estimate |
| --- | --- | --- |
| 1 | NGO + Steam transport + Steam lobby; two players connect and walk in one arena | 1-2 weeks |
| 2 | Players replicated with prediction; shooting via fired events | 2 weeks |
| 3 | Waves, enemies, bosses host-authoritative | 3-4 weeks |
| 4 | Hits, statuses, damage numbers, pickups | 2 weeks |
| 5 | Towers, barricades, economy, cards and shop per player | 3 weeks |
| 6 | Boss signature attacks, Endless, Heat | 2-3 weeks |
| 7 | Menus as per-player panels, no time freeze online | 2 weeks |
| 8 | Disconnects, reconnects, desync hunting, playtests | 3+ weeks |

**About four to five months** of focused work, the riskiest part being steps 3-5 (every system
that today assumes it owns the world). The autopilot can test it with two Editor instances (ParrelSync
or Unity's Multiplayer Play Mode) and a virtual gamepad per client.

## 6 · Open

- Cross-play with Remote Play Together guests in the same run - recommendation: not supported; a run
  is either local/Remote Play or online.
- Dedicated servers - not needed for 2-3 friends; the host's machine is the server.

## 7 · Step 1 as built (2026-11-23)

- **Netcode for GameObjects 2.14.0** (Unity's registry, with Unity Transport as its dependency).
- **`NetSession`** (`Gameplay/Coop/Online`) builds a `NetworkManager` at runtime, scene management off -
  each copy keeps its own scenes until step 3. Two transports:
  - **Steam** (`SteamPlatform.NetTransport`, in `SteamPlatform.Networking.cs` because SteamPlatform is the
    only Steamworks user): Steam Networking Sockets P2P through Valve's relay, the host's Steam ID as the
    address. A friends-only **Steam lobby** (3 seats) opens Steam's invite dialog; an accepted invite
    joins the lobby and connects to its owner, also from a closed game (`+connect_lobby`).
  - **Unity Transport** on port 7777 for development (`-nethost`, `-netjoin <address>`, or
    `NetRequest.txt` in the Editor).
- **`NetAvatar`** (`Resources/Net/NetAvatar.prefab`, the player object of every connection): its owner
  writes where its own player stands; every other copy draws a ghost ring there in the seat's colour.
  Nothing else is shared - enemies, waves and the economy are each copy's own until steps 2-5.
- **Hidden:** no menu shows it. A Steam test: set the launch option `-netsteamhost` in Steam (Properties
  > Launch Options) on the host's PC, start, invite a friend from the dialog that opens; the friend needs
  the game on their account. An agent cannot test the Steam path (the Editor never starts Steam, and it
  needs two Steam accounts).

## 8 · Steps 2-3 and the lobby as built (2026-11-23)

- **Lobby:** in the Co-op lobby P1 hosts with X (H): a Steam lobby and Steam's invite in a Steam start, a
  development host on port 7777 otherwise. A joining copy opens the lobby as a client, picks its class
  and Ready; the host starts when every copy is ready. Seats show the **Steam names**
  (`SteamPlatform.PersonaName`; "Player" outside Steam). A **chat** (`NetChat`): T types, the right stick
  opens eight quick lines and, in Big Picture, Steam's keyboard; lines stay 8 s at the bottom left.
- **Step 2:** every copy's player is drawn on the others (`NetAvatar`: class sprite, name, health bar) and
  its volleys as tracers. Shortcut: the owner moves its player itself - no host check, no prediction
  needed for friends; upgrade in step 8.
- **Step 3:** the host's run is the run. Its avatar publishes stage, wave, state, Core health and Scrap;
  a client's `WaveManager` follows (`FollowHost`): it spawns nothing, starts the waves and the boss when
  the host does and ends them when the host does, then picks its own card. The host's enemies and boss
  are `NetEnemy` proxies on the clients; a client's hit on one goes to the host (trusted, step 4 checks
  it). The host's enemies also go for the remote players and their hits reach them.
- **Still each copy's own (0.2.2; section 9 changes it):** towers, cards, the shop, the weapon menu; Scrap shows the host's. Boss attack
  telegraphs and enemy shots are not drawn on clients yet; proxies use the enemy's sprite when the client
  has it loaded, a ring otherwise.
- **Tested** on this PC: the Editor hosting (autopilot `online`), the 0.2.2 player joining with
  `-netjoin 127.0.0.1 -netautoready -netshots` - connected, ready, the run started on both, the client
  followed wave 1 with the host's enemies as proxies and no enemies of its own, the host's shots drawn.
  **Not tested:** the Steam path (two Steam accounts), a client playing with hands, hits from a client.

## 9 · Steps 4-5 as built (2026-11-24, 0.2.3)

Owner, asked back: **steps 4 and 5 fully**, **Scrap per player**, **freeze for all, for now**, 0.2.3 with
depot and patch notes.

- **Hits (step 4, `NetShots`):** a client's own shots fly on the client and stop on the host's enemies
  there without doing anything; each is also sent to the host (`NetAvatar.ShotsRpc`: origin, direction,
  projectile, damage, crit, status, hit effects, slot), which flies it for real from the client's avatar
  (`CombatProjectile.LaunchForRemotePlayer`, outside the host's projectile budget). Every shot the host
  flies - its player's, its towers', its enemies', a client's - is drawn on the other copies
  (`LaunchDrawn`: harms nothing, stops where the real one would); the copy that fired a shot already
  draws it. The 0.2.2 tracers and the trusted `NetEnemy.HitRpc` are gone.
- **Hit feedback:** every hit, crit and kill on the host's enemies goes to the clients in batches and is
  drawn through `CombatVfxSpawner`'s own handlers (spark, crit number, burst); statuses come per proxy
  (`NetEnemy.StatusRpc`). No combat event is raised on a client, so cards, quests and the damage ledger
  count nothing twice.
- **Enemy shots on a remote player** now cost the same 5 % share as on the host's player: on the host a
  remote player is its avatar, which the share did not recognise (0.2.2 sent full bolts).
- **Pickups and Scrap (step 5):** each player has their own wallet; the host's Scrap is no longer mirrored.
  A pickup flies to the nearest living player on any PC (local guests too) and pays whoever reaches it:
  the host's own wallet, or a client's through `GrantScrapRpc`. Clients draw the host's pickups
  (`WaveManager.SpawnDrawnPickup`). Wave and stage Scrap, the shop, cards and the weapon menu stay each
  copy's own.
- **Towers:** the host owns them. It publishes a board (stage, `id:level` per slot, its built list for the
  next stage's slots and pads; `TowerService.Online`) and every client's slots take it. A client building
  or upgrading pays from its own Scrap and asks the host (`RequestTowerRpc`); the host refunds what it
  cannot place. A client's towers never fire; the host's shots are drawn there. A kit tower goes to the
  free slot nearest the one asked for.
- **Barricades:** the host raises and lowers them; a client asks (`RequestBarricadeRpc`, paid, refunded if
  refused) and its arena takes the host's set (`ArenaLayoutRuntime.MirrorBarricades`).
- **The same arena everywhere:** in 0.2.2 each copy rolled its own layout, gate plan and slot traits, and a
  client sized its arena for one player. The host now sends a run seed with the start
  (`ArenaLayoutRuntime.SharedSeed`) and every copy rolls from it; the player count comes from the
  avatars on every copy (`NetSession.RemotePlayerCount`).
- **Freeze for all, for now:** a pause, tutorial beat or run end on any copy - or its card reward, its shop,
  or the end of a stage after the boss (relic, a weapon waiting for a slot, "boss defeated") - stops the
  others' time until it closes, with "Waiting for P2 ..." on screen (`GameplayTimeScaleGuard.RemoteHolder`,
  `NetSession.FollowRemoteFreeze`). A copy's own screen still opens over the wait, and a copy with its own
  screen open does not wait. The weapon menu between waves is not on the list: it never freezes a solo
  run, and a weapon still waiting when the wave starts waits for the next intermission. A client has no
  "Confirm begins the encounter" gate: the host's starts it for everyone. No hit-stop online (N6).
- **Test switches (player build):** `-netautofire` fires the first weapon at the nearest host enemy four
  times a second; `-netautoready` now also dismisses first-open hints, takes the first card, skips the
  shop, declines a weapon waiting for a slot and moves past "boss defeated", two seconds apart. The
  follower's log line and the autopilot's `ONLINE` line carry `sent=`, `flownForClients=`, `drawn=`,
  `hitsDrawn=`, the layout, barricades, towers, Scrap, the freeze holder and the open screen.
- **Tested** on this PC (Editor host, autopilot `online god 1`; the 0.2.3 player as client with
  `-netjoin 127.0.0.1 -netautoready -netautofire -netshots`; seven minutes): both copies through Stage 1
  and its boss into Stage 2 wave 4 in step; the same layout on both (Stage 1 and Stage 2), the same
  barricade state, 5 = 5 towers mirrored from the host; 929 client shots sent and 929 flown on the
  host; 3,777 host shots and 1,484 hits drawn on the client; the client's own Scrap (590 against the
  host's 671); the client hit by enemies (95 % health); the freeze held both ways ("another player
  (online)") and let go. Found and fixed on the way: the client missing waves while choosing its card,
  missing the next stage after the boss, the arena differing between copies. The only errors were save
  sharing violations, because both copies played Profile 2 on one PC.
  **Not tested:** the Steam path, a client building or raising a barricade (the test client has no
  hands), a pause by hand on either side, two clients.
- **Shortcuts:** a tower request still waiting when its stage ends is dropped, not refunded; a client's
  kills count towards the host's weapon quests (the host's quest tracker sees the client's weapon id);
  boss signature attacks other than shots, Endless and Heat are not shared (step 6); no reconnect (step 8).

## 10 · The beta pack (2026-11-24, 0.2.4)

Owner, asked back after steps 4-5: **"beta pack"** - what a test with a friend needs most, before the rest of
step 6; the avatar size fix into 0.2.3.

- **Avatar size (in 0.2.3):** a remote player was drawn from the whole class PNG at its own size, about
  twelve times the player; now cropped to the figure at `PlayerController.FigureWorldSize`.
- **Boss warnings on every PC (`NetBossMarks`):** the host reads every sprite its bosses drew beside them
  (`BossShapeTelegraph`, `BossMark...` from `BossArenaMarks`, `BossJunkCrate`) twenty times a second
  and sends the ones that changed or went (position, angle, size, colour, layer, order, and the sprite:
  the unit quad, the disc, or the art file via `DebugSpriteFactory.PathOf`); a client draws them. Seen:
  16-17 sprites on the client during Hammer and Sparks.
- **Fair boss attacks (`BossSignatureRunner.Players`):** each signature attack aims at the nearest living
  player when it starts (this PC's or a remote avatar); its hits and slows reach every player standing in
  them - local guests too, who were never struck before (only P1 was) - and remote players through
  `NetAvatar.HurtRemote` / `SlowRpc`. Seen: Forge Charge and Hammer and Sparks aimed at and hit P2.
- **Down, not out, online:** a fallen player keeps the run while a teammate on any PC stands
  (`CoopPlayers.AnyAlive` counts remote avatars; `WaveManager` treats an online run like co-op) and stands
  up at the next wave at 10 % (`NetSession.StandUpAtWave`, as `CoopDirector` does locally). Before, a
  friend's death ended the run on their PC and its run-end screen froze the host.
- **Drop-outs:** a friend leaving shows "P2 ... left the run" and the host plays on (seen: `clients=1`,
  waves continued). The host leaving shows "The host has left. Back to the main menu." on every client and
  takes it there (seen, screenshot); its run stays saved as after "Leave the run". A client waiting in
  the lobby closes it. Unity Transport notices a hard crash only after its 30 s timeout.
- **Shortcuts:** no revive across PCs by holding Interact - a friend down early in a boss fight sits it out
  (the bigger gap for a beta, next); a crate blocks nothing on a client; Tower Surge's towers can be
  restarted only by the host; no reconnect into a running run; Endless and Heat not shared.

## 11 · The fallen rule and steps 6-8 (2026-11-24, 0.2.5)

Owner: "if a player dies, he watches the other until either all are dead or the wave is defeated; if the
wave is defeated all fallen players get 10 % hp back" - and implement the rest of the list. Asked back:
online and local, keeping local hold-to-revive; follow a teammate with switching; everything in the list;
pause runs on while the reward and shop wait; an own Endless market each; rejoin only; 0.2.5.

- **Fallen rule:** a fallen player stays down until the wave or the boss is beaten, then every fallen
  player stands up at 10 % (`CoopDirector.StandUpHealth`: Second Wind, Phoenix Link and Last Light add as
  before); everyone down loses the run. Locally a teammate still stands one up early by holding Interact;
  the stand-up moved from the next wave's start to the wave's end. Online `NetSession.StandUpAfterWave /
  StandUpAfterBoss`; `CoopPlayers.AnyAlive` counts the friends on other PCs.
- **Watching (`NetSpectate`):** online a fallen player's camera follows a living teammate
  (`CameraFollowController` reads `NetSpectate.Watching`), "Watching P1 Name" at the bottom centre,
  Previous / Next switch between living teammates. Seen on the client in a boss fight.
- **Step 7:** online the pause menu, "Leave the run?" and tutorial lines no longer stop time
  (`WaveStatePresenter.OpenOverlay`); the paused player's movement and held buttons read idle
  (`InputHold.ActionsLocked`, not `GameplayLocked`, which would also lock the menu's own buttons), and
  Confirm on the open pause menu cannot end an intermission under it (`WaveManager`). The card reward,
  the shop, the Endless market and the end of a stage still make the others wait; the encounter's start
  gate and the run's end still stop time.
- **Step 6 rest:** Endless online - every copy runs its own rounds (enemy strength and Heat come from the
  host), every player gets their own round market (it opens beside another player's instead of after
  it), and the next round waits until everyone is done. Heat is the host's (sent at the start since
  0.2.2). A friend restarts a tower the boss's surge shut down with Interact beside its copy
  (`TowerService.Online.RemoteRestart` -> `NetAvatar.RequestTowerRestartRpc` ->
  `BossSignatureRunner.RestartTower`; the board marks offline towers `:off`). Junk Rain crates carry their
  blocking size (`NetMark.Solid`) and block on every PC.
- **Step 8, rejoin only:** every install has a player id (`NetRoster`, `net_player_id.txt` in the save
  folder). When the host's lobby starts the run it keeps its players; while the run plays only they get in
  (connection approval) - a stranger hears "A run is already being played". The host tells a returning
  player's copy to start (`NetAvatar.RejoinRunRpc`); it continues its own save of that run (cards,
  loadout, Scrap; `RunSaveData.NetRunSeed`) or starts fresh, catches up with the host's stage, and gets
  its old seat back (`NetAvatar._seat`, written by the host).
- **Step 8, mismatches (`NetCheck`):** the host publishes stage, Endless round, layout, barricades, towers
  and Core health once a second; a client logs `[Net] MISMATCH` for a field that differs twice running;
  the follower line carries `mismatches=`. It found the one mismatch of this round at once (towers not
  mirrored after the restart change - fixed).
- **Test switches:** `-saveroot <folder>` puts a player build's saves (and its player id) in that folder,
  so several test clients on one PC never share a profile; with `-logFile <folder>/Player.log` each has
  its own log. Autopilot `online3` waits for two clients; `online endless` sets the lobby to Endless.
- **Tested** on this PC (the 0.2.5 player as clients, each with its own save folder): one friend, 2.5 min,
  0 mismatches, towers mirrored, the host's pause did not freeze the friend (`timeScale=1`); rejoin - a
  stranger refused ("run in progress"), the friend closed the game and started it again, came back with
  its own save (Scrap 54 -> 57) in seat P2 and followed waves 4-6 with 0 mismatches; two friends at once -
  both in step, 0 mismatches, own Scrap each; bosses - the friend fell in the stage-2 boss, watched
  ("Watching P1 Player"), stood up at 10 % when the boss died and played on; Endless - ﻿both copies ran in step up to the stage-3 boss with 0 mismatches; round 2 and the market were not reached in the test time.
  **Not tested:** the Steam path; a friend restarting a tower or blocked by a crate (the test client has
  no hands); Heat on the friend's copy beyond the value sent.
- **Shortcuts:** an Endless rejoin into a later round plays from its own save's round; a friend's kills
  count towards the host's weapon quests; online team cards act only on one PC.

## 12 · Team cards online (2026-11-29, 0.2.9)

Until 0.2.9 online runs had no team cards at all: `CoopLobby.LaunchOnline` starts no `CoopSession`, so
`CanOfferCard` never offered them (the note "team cards act on one PC only" in sections 10-11 was wrong).
- `TeamPlay.Active` (local co-op, or online with a friend) replaces `CoopSession.IsActive` where team cards are gated;
  enemy scaling and the lobby are unchanged.
- Friends are teammates: `CoopPlayers.Friends()` (their avatars) joins every team-card query.
- `NetTeamHands`: each copy sends its hand's team-card values (on change, and every 5 s); `TeamSum` adds them, and the
  host reads one friend's values for the per-shooter cards (`DamageContext.RemoteOwner`, `CombatHitReceiver.TeamValue`).
- What a card does to a player on another PC goes through the host: `NetAvatar.SendTeamEffect` (Heal, Shield, Refill,
  Hurt, Scrap) -> `ApplyTeamEffectRpc` on that player's copy. The host plants friends' Rally Banners and tells every
  copy (`BannerRpc`), burns along friends' tethers and draws them as lanes, and decides Last Light.
- Not offered online: Swap Step, One Heart, Field Medic, Quick Hands, Echo Fire (`TeamPlay.OfferedOnline`).
- Shortcut: Guardian Angel's once-per-stage is remembered per copy (`CoopPlayers.FriendGuardiansUsed`).
- Test switch `-netteamcard`: the auto-ready client takes a team card when one is offered.

## 13 · Still open, as of 2026-11-29

**Status 2026-11-29 evening (0.2.10):** B, C and D are built (owner: "setze B, C und D um"); details, what was seen
and what not in `OPEN_TOPICS.md`. Done: 4, 5 (Tether, Echo Fire, Rally Banner, Supply Drop, Bounty Split, Cheer seen),
6 (three players through every boss, Endless round 2 with the market), 8, 9, 10, 11, 13, 14. Two bugs the runs found
are fixed (no `TeamCardDriver` online at all; a fall cleared the run save). 7 (a hard crash stopped the host receiving from every
client) is fixed 2026-11-30 by Unity Transport 2.7.5, see OPEN_TOPICS. Still open: A (owner),
12 (waits for A1-A2), Swap Step and Guardian Angel not yet seen firing online.

All eight steps are built. What is left is proof with real players, a few shortcuts, and five team cards.
Closed since section 11: a friend's kills now count for their own quests (0.2.7, `DamageContext.RemoteOwner`),
friends hear hits (0.2.7), Mortar shells aim at friends (0.2.7), the client froze without focus (0.2.6,
`runInBackground`), team cards online (0.2.9).

**A · Only the owner (two Steam accounts, real hands)**
1. Steam path: lobby, invite, Valve's relay, join from the friends list and `+connect_lobby`, a rejoin.
2. A friend with hands: build and upgrade a tower, raise a barricade, restart a tower after Tower Surge, walk
   into a Junk Rain crate, pause, chat, the weapon menu.
3. Hit sounds by ear; the team cards in play (which turn up, how they feel); a guest profile paying out XP after
   a real run (N5).

**B · The autopilot can prove it (no new feature)**
4. A test switch to start an online run on Stage N (today it always starts on Stage 1), then: the Stage 2-4
   bosses' signature attacks on a client, Mortar shells on a friend, the 0.2.6 enemy marks on a client.
5. Team-card effects firing: an elite dying with Cheer and Bounty Split held by the client, Supply Drop and
   Rally Banner at a wave start, Tether lanes (`-netteamcard` exists).
6. Two friends for a whole run; Endless online up to round 2 and the round market.
7. Drop-outs: a client killed hard (Unity Transport notices after 30 s), the host closing the app instead of
   leaving the run.

**C · Code, small**
8. A tower request still waiting when its stage ends is dropped, not refunded (`TowerService.Online`).
9. An Endless rejoin into a later round plays from its own save's round (`WaveManager` catch-up).
10. Guardian Angel's once-per-stage is remembered per copy; keep one list on the host.
11. A hard crash is noticed after 30 s: a shorter Unity Transport disconnect timeout (and Steam's own).
12. Remove "(test)" from the menu row once A1-A2 passed.

**D · Decided 2026-11-29 (owner), to build**
13. **No early stand-up anywhere:** a fallen player stands up only after the wave or the boss, in local co-op
    too - the hold-Interact revive in `CoopDirector.Update` / `FindReviver` goes (and its "hold Interact beside
    them" notice and the revive % on the badge). Consequences, to decide when it is built:
    - **Field Medic** (`TeamReviveSpeed`) and **Quick Hands** (`TeamQuickHands`) have nothing left to do -
      take them out of the pool or give them a new job (e.g. more health / a moment untouchable at the
      stand-up). Recommendation: a new job, so the team-card count stays.
    - **Rally** fires after a hold revive today (`CoopPlayers.RallyUntil`); move its trigger to the stand-up
      after the wave.
    - The autopilot's co-op guests walk to a downed teammate to hold Interact (`coopN`); drop that, and the
      `DebugRevivesByTeammate` counter.
14. **Echo Fire and Swap Step online:** Echo Fire - the host relays "P2 fired, aim" to every copy and a holder's
    copy fires its copy shot as its own; Swap Step - the holder's copy moves its own player to the friend and
    asks the friend's copy to move to where the holder stood (two moves, one RPC). Then drop both from
    `TeamPlay.OfferedOnline`.
15. **One Heart stays local-only** (owner): one health pool across PCs is a lot of netcode for one card.
16. **Order (owner): plan only for now** - nothing of B-D is built until the owner says so; A first. (Owner, same
    evening: build B, C and D - done in 0.2.10; Field Medic and Quick Hands got a new job at the stand-up.)
17. Not planned (sections 5-6): host-checked movement against cheating (friends only), cross-play with Remote
    Play guests, dedicated servers, host migration.
