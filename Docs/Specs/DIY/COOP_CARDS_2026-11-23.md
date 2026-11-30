# Co-op cards - picks for everyone, and cards for the team, 2026-11-23

**Owner request (2026-11-23):** "Create a Spec for Coop Cards." Asked back the same day: the picking
flow **and** co-op-only team cards, with mockups and a recommendation per question.

**Status:** **built 2026-11-23** (owner: "implement" with the recommendations, C1-C7), for 0.2.1 - see
section 7 for what differs. The 24 further team cards are their own spec,
`COOP_TEAM_CARDS_2026-11-23.md`.

Evidence: `CardService` (one per scene - the hand, the relics, the offer roll), `CardRewardController`
/ `CardRewardPresenter` (three faces on `RewardCanvas`, time frozen while open), `CardFaceView`,
`CoopSession` / `CoopDirector` (seats, guests), `PlayerCombatController.WeaponGrantHandler` (weapon cards
go to P1), `RunSaveData` (the hand is saved for Continue).

---

## 1 · What is there

- One hand for the whole team: every card P1 picks works for every player (the guests read P1's
  `CardService`), and only P1 sees the reward screen. Weapon cards land in P1's loadout.
- The reward screen is built for one player: three faces in a row, one cursor, Confirm picks.
- A guest's relic, Scrap and cards do not exist yet - all of that is the team's.

## 2 · Picks for everyone

![Three players picking at the same time](img/coop_cards.jpg)

- **One screen, one row per player**, in the player's colour: their own three cards side by side, a
  cursor of their own (Left / Right on their device, A to pick). A picked row says "PICKED: Field
  Medic" and greys its other two.
- **At the same time:** the wave goes on when the last player has picked. A **20 s timer** runs from
  the moment the screen opens; when it ends, everyone still picking gets their highlighted card.
- **Own rolls:** each player's three are rolled from their own hand (their class's favoured tags,
  their rarity luck, cards they already hold) - two players can be offered the same card.
- **Weapon cards** go into the picker's loadout. **Boss relics:** every player gets one, from the pool
  of relics they do not hold yet.
- **FIRST FIND and the collection** count on the host's profile for every player's pick (guests have
  no profile of their own).
- The shop and the weapon menu follow the same idea in `MULTIPLAYER` step 3 (per-player panels, own
  Scrap); this spec covers only the card reward and the boss relic.

## 3 · Team cards (co-op runs only)

Cards that only make sense with teammates. They are offered only in co-op runs, about **one in six
offers**, marked **TEAM** with a blue line on the face.

| Card | Rarity | Effect |
| --- | --- | --- |
| Field Medic | Common | ~~Your revives take half as long (3 s -> 1.5 s).~~ Since 0.2.10 (no early stand-up): whoever fell stands up after the wave with **+25 %** health. |
| Covering Fire | Common | An enemy a teammate hit in the last 2 s takes +10 % from your shots. |
| Scrap Tithe | Common | 5 % of every teammate's Scrap pickups also comes to you. |
| Linked Barrels | Rare | +4 % weapon damage for every living teammate within 4 units. |
| Second Wind Protocol | Rare | When you go down, you stand up at the next wave with 30 % instead of 10 %. |
| Core Bond | Rare | +5 % Core maximum health while you are alive (each player's copy adds). |
| Shared Plating | Epic | 30 % of the damage a teammate within 4 units takes is taken by you instead. |
| Rally | Epic | ~~When anyone is revived, the whole team fires 20 % faster for 5 s.~~ Since 0.2.10: after a wave in which someone fell, the team fires 20 % faster for the first 8 s of the next wave. |
| Last Stand | Legendary | While you are the only one standing: +40 % damage and +30 % move speed. |

Numbers are first values, to be measured with the autopilot's `coopN` runs like every other card.

## 4 · Decisions

| # | Question | Recommendation |
| --- | --- | --- |
| C1 | Picking | **At the same time, one row per player** on one screen, each with their own cursor and device. |
| C2 | Timer | **20 s**, then the highlighted card; the screen shows the time left. |
| C3 | Own hands | **Yes** - each player's cards work for that player only, except team cards that say "teammate" or "team". |
| C4 | Weapon cards | Into **the picker's** loadout. |
| C5 | Boss relics | **One per player**, each from the relics they do not hold. |
| C6 | Team cards | The nine in section 3, **co-op runs only**, about one in six offers. |
| C7 | Collection | Every pick counts for the host's collection and FIRST FIND. |

## 5 · How it would be built

1. **A hand per player:** `CardService` on each guest (P1's settings copied, like the guest's player
   components), the guest's `PlayerCombatController` and support effects reading their own; save I/O
   for the guests' hands goes into the run save's co-op lists (Continue).
2. **Team-wide effects:** the few rules that are the team's (the Core's damage taken, prices) combine
   the hands - the Core takes the product of every player's reductions; prices are each buyer's own.
3. **The co-op reward screen:** a `CoopRewardView` with one row of three `CardFaceView`s per seat,
   driven by each seat's reader (the guests' readers already exist), the 20 s timer, then each
   `CardService` applies its pick. Time stays frozen while it is open (`MULTIPLAYER` M4).
4. **Team cards:** a `Team` card tag, new `CardEffectTarget`s for the nine effects (appended), read
   by `CoopDirector` (revive time, wave-start health), `PlayerCombatController` (Linked Barrels, Last
   Stand, Covering Fire marks), `CombatHitReceiver` (Core Bond), the pickup (Scrap Tithe).
5. **Autopilot:** `coopN` picks for every seat and logs who took what (`COOP CARD` lines).

## 6 · Open

- Whether a guest's cards should also show in P1's pause menu (Perks tab) - recommendation: each
  player opens their own pause panel in `MULTIPLAYER` step 3; until then the Perks tab shows P1's.

## 7 · As built (2026-11-23)

- **Own hands:** every guest has a `CardService` of their own on their body (`CardService.ConfigureGuest`),
  with no save manager - it never writes the run's card lists; its cards and relics go into the run save's
  co-op lists at every wave's end (`RunSaveData.SetCoopGuestHand`) and come back on Continue. Weapon,
  damage, fire-rate, speed and shield cards work for their picker only; weapon cards land in the picker's
  loadout (C4).
- **Team-wide values combine every hand:** Scrap gain and tower damage are pooled into P1's hand (the
  wallet and the towers read it); the Core's damage taken, its regeneration, poison's spread, the tower
  aura and the Vulnerable mark are published once from all hands (`CardService.PublishTeamStatics`). The
  class card bonuses stay P1's, as the class signatures do.
- **Picks at the same time (C1, C2):** P1 keeps the big reward screen; P2 and P3 each get a column beside
  it (left, right) with three text cards rolled from their own hand, picked on their own device. P1's pick
  waits ("Waiting for your teammates' picks") until the last guest has picked; after 20 s everyone still
  choosing takes the highlighted card (`CoopRewardRows`).
- **Boss relics (C5):** every guest finds a relic too, shown as a notification ("P2 found a relic: ...").
- **Collection (C7):** a guest's pick counts for the host's collection and FIRST FIND.
- **The nine team cards (C6)** exist as cards (`Card_Team*`, tag `Team`, offered in co-op runs only, their
  share by rarity weight: 9 of 63 cards).

**Deviations, each with its reason:**
- The guests' cards are **text cards**, not the full card faces - the faces need the per-player panels
  of `MULTIPLAYER` step 3.
- **Scrap Tithe** gives the team +5 % Scrap per copy: with one wallet there is no "teammate's pickup to
  you" yet.
- **Core Bond** lowers the Core's damage taken by 5 % per copy while its holder stands, instead of raising
  its maximum health - the Core's maximum is fixed for the stage.
- A guest's **favoured tags** in the offer roll are P1's class's (its class cards are its own).
- **Covering Fire** counts any other player's hit on that enemy within 2 s.

Autopilot: `coopN` picks the first card for every guest and logs `COOP CARD P2=... P3=...` per reward.

