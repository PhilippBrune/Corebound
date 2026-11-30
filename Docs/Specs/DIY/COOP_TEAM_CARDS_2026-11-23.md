# Co-op team cards - 24 cards that only exist with teammates, 2026-11-23

**Owner request (2026-11-23):** "add a spec for CARD which will be only in the COOP. E.g. increase
scrap for all player by X % and so on. Make suggestions for all rarities and effects. Also effects
which would not be possible in singleplayer." Asked back the same day: this spec has about 24 cards;
`COOP_CARDS_2026-11-23.md` (picks for everyone and its nine team cards) is built first, the cards here
after you pick from them.

**Status:** **built 2026-11-23, all 24** (owner: "implement", asked back: all 24 with T2-T5 as
recommended). Section 7 says where a card differs from its line in section 2.

Evidence: `CoopDirector` (down, revive, the next wave's stand-up), `CoopPlayers` (nearest, centre,
alive), `CoopRules` (revive time and health), `CardEffectTarget` / `CardEffectDescriber` (how a card's
effect is read and written on its face), `ResourceWalletService` (Scrap), `CoreGuardController`.

---

## 1 · What a team card is

- Offered **only in co-op runs**, marked **TEAM** with a blue line on the face (as in `COOP_CARDS`).
- Rarity sets the share of offers as for every card; team cards together are about **one in six**
  offers, more with three players than with two (decision T3).
- **"Only with teammates"** is the point: each card below either reads another player (distance,
  health, down, what they hit) or changes something the whole team shares. The last column says
  whether a single-player version could exist at all.

## 2 · The 24 cards

![Team card faces](img/coop_team_cards.jpg)

### Common (7)

| Card | Effect | Possible solo? |
| --- | --- | --- |
| Shared Spoils | Every Scrap pickup is worth **+8 %** - for the whole team. Copies add. | as "+8 % Scrap", but not for others |
| Buddy System | **+6 % damage** while a teammate is within 5 m. | no |
| Quick Hands | ~~Your revives take 1 s less; a player you revive is untouchable for 1 s.~~ Since 0.2.10 (no early stand-up): whoever fell is **untouchable for the first 3 s** of the next wave. | no |
| Spotter | Enemies you hit are **marked for 3 s**; teammates crit marked enemies **+10 %** more often. | no |
| Supply Drop | At every wave start each teammate gets a **shield of 10 %** of their health for 10 s. | no |
| Relay Ammo | Your reload also refills **15 %** of the magazines of teammates within 6 m. | no |
| Cheer | When a teammate kills an elite, you heal **5 %**. | no |

### Rare (7)

| Card | Effect | Possible solo? |
| --- | --- | --- |
| Tether | A beam links you to the nearest teammate; enemies crossing it take **20 damage per second** and Burn. | no |
| Swap Step | Interact on a teammate within 8 m **swaps your places** (8 s cooldown). | no |
| Bounty Split | Elites drop a Scrap pile **for every player** (+40 % each). *own wallet* | no |
| Overwatch | While a teammate is down, you fire **25 % faster**. | no |
| Pact of Signatures | Your class signature recharges **15 % faster per living teammate**. | no |
| Guardian Angel | Once per stage, a lethal hit on a teammate within 6 m is **taken by you at half damage**. | no |
| Crossfire | An enemy hit by two different players within 1 s takes **+25 %** from both hits. | no |

### Epic (6)

| Card | Effect | Possible solo? |
| --- | --- | --- |
| Pack Tactics | **+1 pierce per living teammate** on your shots. | no |
| Phoenix Link | When you go down, the teammate nearest you **heals 50 %**, and you stand up at the wave's end with 50 % instead of 10 %. | no |
| Rally Banner | Interact plants a banner (once per wave): the team within 5 m gets **+15 % damage and speed** for 10 s. | weakly (a self-buff) |
| Core Pact | While **every** player stands within 8 m of the Core, the Core takes **-30 %** damage. | no |
| Echo Fire | **10 %** of each teammate's shots are copied from your position toward the same target. | no |
| Scrap Bond | Whenever any player picks up Scrap, **every other player gets 50 %** of it on top. *own wallet* | no |

### Legendary (4)

| Card | Effect | Possible solo? |
| --- | --- | --- |
| One Heart | The team shares **one health pool** (the sum of everyone's); damage splits across the living, nobody goes down until it is empty. | no |
| Lockstep | While every player moves the same way (within 30°), the team deals **+40 % damage**. | no |
| Last Light | When you are the last one standing, enemies slow to **70 %** for 6 s (once per wave), and the team stands up at the wave's end with **full** health. | no |
| Convergence | Every 20 s, your next volley fires **from every player's position at once**. | no |

Numbers are first values, to be measured with `coopN` autopilot runs like every other card.

## 3 · How they fit the rest

- **Stacking:** copies of the same card add (two Shared Spoils = +16 %). Legendaries are one per run per
  player, as solo legendaries are.
- **2 vs 3 players:** the cards that count teammates (Pack Tactics, Pact of Signatures) scale by
  themselves; the others are the same with two or three.
- **Down players:** a downed player's cards stop working until they stand up, except Phoenix Link and
  Last Light, which are about going down.
- **The Core and the economy** are the team's: Core Pact and the Scrap cards act on the shared Core and
  (until step 3) the shared wallet.

## 4 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| T1 | Which first | **The seven Commons and Tether, Overwatch, Crossfire, Core Pact, One Heart** - the ones that read clearly on screen; the rest after a `coopN` measurement. |
| T2 | Own wallet cards (Bounty Split, Scrap Bond) | **Wait for `MULTIPLAYER` step 3**; on the team wallet they are just "+X % Scrap". |
| T3 | Offer share | **One in six with two players, one in five with three.** |
| T4 | One Heart and down/revive | **One Heart replaces down/revive** for that run: when the pool is empty the run ends. |
| T5 | Faces | The normal card face with the **TEAM** line and the teammate glyph beside the rarity (mockup). |

## 5 · How it would be built

1. A `Team` card tag and new `CardEffectTarget`s appended for the effects (never renumbered - assets
   store them as numbers).
2. Readers: `CoopDirector` (revive time, stand-up health, Guardian Angel, Phoenix Link, Last Light,
   One Heart), `PlayerCombatController` (Buddy System, Overwatch, Pack Tactics, Echo Fire,
   Convergence, Crossfire marks), `CombatHitReceiver` (Spotter marks, Crossfire, Core Pact), the
   pickup and `ResourceWalletService` (Shared Spoils, Bounty Split, Scrap Bond), a small `TetherBeam`
   and `RallyBanner` in `Gameplay/Coop`.
3. `CardEffectDescriber` writes the faces; German beside English as for every card.
4. Autopilot: `coopN` logs which team cards were offered and picked and what each did per wave
   (`COOP CARD` lines), as `cardsN` does for solo cards.

## 6 · Open

- Whether Swap Step needs a confirm on a pad (Interact is also revive and build) - recommendation: it
  only fires when no revive and no tower slot is in reach.

## 7 · As built (2026-11-23)

- 24 `Card_Team*` assets (tag `Team`, `CardEffectTarget.TeamBuddySystem` ... `TeamConvergence`, Shared
  Spoils on `TeamScrapTithe`), German beside English. With the nine of `COOP_CARDS` there are 33 team
  cards; **T3** is a weight: team cards together are one offer in six with two players, one in five with
  three, whatever their number (`CardService.TeamOfferFactor`).
- Effects that act on their own run in `TeamCardDriver` (Tether, Relay Ammo, Swap Step, Rally Banner, Echo
  Fire, Convergence, Lockstep, Last Light, Cheer, Bounty Split, Supply Drop, One Heart); the rest are
  numbers read by `PlayerCombatController`, `CombatHitReceiver`, `CoopDirector` and the wallet.

**Where a card differs, and why:**
- **Spotter** adds +10 % damage for teammates on the marked enemy instead of crit chance: a crit is rolled
  once per volley before the shot knows its target.
- **Rally Banner** is planted where its holder stands at every wave start, not with Interact: Interact
  already revives, builds and (Swap Step) swaps.
- **Swap Step** works in a fight only (section 6). Since 0.2.10 online too: the holder moves to the friend, the friend's copy moves to where the holder stood (`NetAvatar.TeamEffect.Swap`).
- **Pact of Signatures** makes P1's class signature stronger per teammate rather than recharge faster:
  only P1's class signature runs, and it has no recharge hook.
- **Cheer** heals on any elite's death, not only a teammate's kill.
- **Bounty Split** and **Scrap Bond** pay into the team's one wallet (T2) until per-player Scrap.
- **Echo Fire** and **Convergence** copy one shot of the holder's first weapon in the shooter's aim. Echo Fire online (0.2.10): a copy whose player fires sends `NetAvatar.FiredRpc` (at most ten a second) when a friend holds the card; the holder's copy fires its copy shot as its own.
- **One Heart:** a heal after a hit does not refill the pool; the next hit sets everyone back to it.

Not measured yet: the autopilot takes the first card, so most team cards have not been seen in play.
