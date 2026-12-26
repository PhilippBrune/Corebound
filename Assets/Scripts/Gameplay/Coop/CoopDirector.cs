using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Player;
using Heartforge.Gameplay.Shared;
using Heartforge.Gameplay.Waves;
using Heartforge.Input;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Coop
{
    // Specs/DIY/MULTIPLAYER_2026-11-22.md, build steps 1 and 2.
    // Step 1: a body for every guest seat beside P1 - a reader of its own that hears only the seat's
    // devices, and the two player components with P1's authored settings. P1's reader is narrowed to
    // P1's devices, so a guest's pad never moves P1. Each player wears a ring and a label in their
    // colour.
    // Step 2: a player who falls is down for the rest of the wave (or the boss) and stands up with
    // 10 % once it is beaten - no early stand-up (owner, 2026-11-29). WaveManager ends the run only
    // when the Core falls or every player is down.
    public sealed class CoopDirector : MonoBehaviour
    {
        private const float GuestSpacing = 1.2f;
        private const float LabelHeight = 0.85f;
        private const float HeadBarHeight = 0.62f;
        private const float HeadBarWidth = 0.8f;
        private const float HeadBarThickness = 0.07f;
        private static Sprite s_barSprite;
        private static readonly Color DownTint = new Color(0.45f, 0.45f, 0.5f, 0.8f);

        private sealed class Marker
        {
            public PlayerCombatController Player;
            public CoopSession.Seat Seat;
            public WorldBadge Badge;
            public SpriteRenderer Body;
            public Color BodyColour;
            public bool WasDown;
            public SpriteRenderer HeadBack;
            public SpriteRenderer HeadFill;
        }

        private readonly List<PlayerCombatController> _guests = new List<PlayerCombatController>();
        private readonly List<Marker> _markers = new List<Marker>();
        private CoopTeamStrip _strip;
        private TeamCardDriver _teamCards;

        public static CoopDirector Instance { get; private set; }

        public IReadOnlyList<PlayerCombatController> Guests => _guests;

#if UNITY_EDITOR
        public static int DebugRevivesAtWave;
#endif

        private void Awake()
        {
            Instance = this;
        }

        private void OnEnable()
        {
            WaveEvents.WaveCompleted += OnWaveCompleted;
            Heartforge.Gameplay.Bosses.BossEvents.OnBossDefeated += OnBossDefeated;
        }

        private void OnDisable()
        {
            WaveEvents.WaveCompleted -= OnWaveCompleted;
            Heartforge.Gameplay.Bosses.BossEvents.OnBossDefeated -= OnBossDefeated;
        }

        // Continue (owner, 2026-11-23): the guests' loadouts and health go into the run save at every
        // wave's end, beside P1's checkpoint.
        private void OnWaveCompleted(WaveProgressEventArgs eventArgs)
        {
            StandUpFallen();
            SaveGuests();
        }

        // Also after a boss's relic offers and each guest's relic pick (D11), so Continue brings them back.
        public void SaveGuests()
        {
            var saveManager = Heartforge.SaveSystem.LocalProfileSaveManager.Instance;
            var run = saveManager != null ? saveManager.LoadRunSaveData() : null;

            if (run == null || !run.IsCoop)
            {
                return;
            }

            foreach (var guest in _guests)
            {
                if (guest != null)
                {
                    guest.WriteGuestState(run);
                }
            }

            saveManager.SaveRunSaveData(run);
        }

        private void OnDestroy()
        {
            foreach (var marker in _markers)
            {
                marker.Badge?.Destroy();

                // Each on its own: on Play exit the scene may have destroyed either one already.
                if (marker.HeadBack != null)
                {
                    Destroy(marker.HeadBack.gameObject);
                }

                if (marker.HeadFill != null)
                {
                    Destroy(marker.HeadFill.gameObject);
                }
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        // Start, after every Awake: P1's player and reader exist by then.
        private void Start()
        {
            if (!CoopSession.IsActive)
            {
                // Online (0.2.8): no guests here, but the team cards run for this PC's player.
                var solo = Heartforge.Gameplay.Coop.Online.NetSession.IsRunning ? PlayerCombatController.FindPrimary() : null;

                if (solo != null)
                {
                    _teamCards = gameObject.GetOrAdd<TeamCardDriver>();
                    _teamCards.Add(solo);
                }

                return;
            }

            var primaryReader = HeartforgeInputReader.FindPrimary();
            var primary = PlayerCombatController.FindPrimary();

            if (primaryReader == null || primary == null)
            {
                Debug.LogWarning("[Coop] no P1 player or reader to join.");
                return;
            }

            var first = CoopSession.Seats[0];

            if (first.Devices != null && first.Devices.Count > 0)
            {
                primaryReader.RestrictToDevices(first.Devices);
            }

            first.Reader = primaryReader;
            Mark(primary, first);
            _teamCards = gameObject.GetOrAdd<TeamCardDriver>();
            _teamCards.Add(primary);

            for (var index = 1; index < CoopSession.Seats.Count; index++)
            {
                _guests.Add(SpawnGuest(CoopSession.Seats[index], primary, primaryReader));
            }

            Debug.Log("[Coop] " + CoopSession.PlayerCount + " players");
        }

        private void Update()
        {
            foreach (var marker in _markers)
            {
                if (marker.Player == null)
                {
                    continue;
                }

                var down = !marker.Player.IsAlive;

                if (down == marker.WasDown)
                {
                    continue;
                }

                marker.WasDown = down;

                if (marker.Body != null)
                {
                    marker.Body.color = down ? DownTint : marker.BodyColour;
                }

                if (down)
                {
                    PhoenixLink(marker.Player);
                    NotificationPresenter.Show(marker.Seat.Label + LocalizationService.Resolve(" is down until the wave is beaten", " ist bis zum Wellenende am Boden"));
                }
            }
        }

        private void LateUpdate()
        {
            foreach (var marker in _markers)
            {
                if (marker.Player == null || marker.Badge == null)
                {
                    continue;
                }

                var label = !marker.WasDown ? marker.Seat.Label : marker.Seat.Label + LocalizationService.Resolve("  DOWN", "  AM BODEN");
                marker.Badge.Show(marker.Player.transform.position + Vector3.up * LabelHeight, label, marker.WasDown ? MenuKit.Worse : marker.Seat.Colour);

                // Playtest 0.2.0: everyone's health over their head, in a thin bar left-aligned. World
                // objects, not children: the player's own scale would shrink them out of sight.
                if (marker.HeadFill != null)
                {
                    var health = marker.WasDown ? 0f : Mathf.Clamp01(marker.Player.CurrentHealthNormalized);
                    var centre = marker.Player.transform.position + Vector3.up * HeadBarHeight;
                    marker.HeadBack.transform.position = centre;
                    marker.HeadFill.transform.localScale = new Vector3(HeadBarWidth * health, HeadBarThickness, 1f);
                    marker.HeadFill.transform.position = centre + Vector3.left * (HeadBarWidth * 0.5f * (1f - health));
                    marker.HeadFill.color = health < 0.3f ? MenuKit.Worse : MenuKit.Better;
                }
            }
        }

        // Phoenix Link (team card): going down heals the teammate nearest by.
        private static void PhoenixLink(PlayerCombatController downed)
        {
            var heal = downed != null && downed.Cards != null ? downed.Cards.Total(Heartforge.Gameplay.Cards.CardEffectTarget.TeamPhoenixLink) : 0f;

            if (heal <= 0f)
            {
                return;
            }

            var nearest = CoopPlayers.NearestAlive(downed.transform.position, null);
            // Online the nearest can be a remote player's avatar, which has no PlayerCombatController.
            var mate = nearest != null ? nearest.GetComponent<PlayerCombatController>() : null;

            if (mate != null)
            {
                mate.TryHealAmount(mate.MaxHealth * heal);
                TeamCardDriver.Count("Phoenix Link heals a teammate");
            }
        }

        // D11 (playtest 2026-12-09, replaces C5's random relic): after a boss every guest is offered relics of
        // their own (P1's come from WaveManager) and chooses after P1 on RelicChoicePresenter.
        private void OnBossDefeated(Heartforge.Gameplay.Bosses.BossEventArgs eventArgs)
        {
            StandUpFallen();
            foreach (var guest in _guests)
            {
                if (guest != null && guest.Cards != null && guest.Cards.IsGuestHand)
                {
                    guest.Cards.OfferBossRelics();
                }
            }

            SaveGuests();
        }

        // Owner, 2026-11-24: a fallen player watches until the wave (or the boss) is beaten, then every
        // fallen player stands up at 10 %; everyone down loses the run. Since 2026-11-29 nothing stands
        // one up earlier, in local co-op too (the hold-Interact revive is gone).
        private void StandUpFallen()
        {
            foreach (var marker in _markers)
            {
                if (marker.Player != null && !marker.Player.IsAlive)
                {
                    marker.Player.Revive(StandUpHealth(marker.Player));
#if UNITY_EDITOR
                    DebugRevivesAtWave++;
#endif
                }
            }
        }

        // 10 %; Second Wind Protocol and Phoenix Link stand them up with more, Field Medic (anyone's on the
        // team, friends online included) too, Last Light with all.
        public static float StandUpHealth(PlayerCombatController player)
        {
            var cards = player != null ? player.Cards : null;
            var extra = (cards != null ? cards.Total(Heartforge.Gameplay.Cards.CardEffectTarget.TeamSecondWind)
                + (cards.Total(Heartforge.Gameplay.Cards.CardEffectTarget.TeamPhoenixLink) > 0f ? CoopRules.PhoenixStandUpBonus : 0f) : 0f)
                + Heartforge.Gameplay.Cards.CardService.TeamSum(Heartforge.Gameplay.Cards.CardEffectTarget.TeamReviveSpeed);
            var full = CoopPlayers.LastLightThisWave && Heartforge.Gameplay.Cards.CardService.TeamSum(Heartforge.Gameplay.Cards.CardEffectTarget.TeamLastLight) > 0f;
            return full ? 1f : Mathf.Min(1f, CoopRules.NextWaveHealth + extra);
        }

        private PlayerCombatController SpawnGuest(CoopSession.Seat seat, PlayerCombatController primary, HeartforgeInputReader primaryReader)
        {
            var readerObject = new GameObject("InputReader_" + seat.Label);
            readerObject.SetActive(false);
            var reader = readerObject.AddComponent<HeartforgeInputReader>();
            reader.ConfigureGuest(primaryReader, seat.Devices);
            readerObject.SetActive(true);
            seat.Reader = reader;

            // Built fresh, not cloned: P1's body carries what its components added at runtime.
            var body = new GameObject("PlayerRoot_" + seat.Label);
            body.SetActive(false);
            body.layer = primary.gameObject.layer;
            body.tag = primary.gameObject.tag;
            var angle = Mathf.PI * 0.5f + seat.Index * Mathf.PI * 2f / CoopSession.MaxPlayers;
            body.transform.position = primary.transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * GuestSpacing;
            body.AddComponent<PlayerController>().CopyConfigFrom(primary.GetComponent<PlayerController>());
            var combat = body.AddComponent<PlayerCombatController>();
            combat.CopyConfigFrom(primary);

            // Their own hand (COOP_CARDS C3), configured before it wakes; Continue restores it.
            var hand = body.AddComponent<Heartforge.Gameplay.Cards.CardService>();
            hand.ConfigureGuest(primary.Cards, seat.ClassId);

            CoopSession.SpawningGuest = seat;

            try
            {
                body.SetActive(true);
            }
            finally
            {
                CoopSession.SpawningGuest = null;
            }

            var run = Heartforge.SaveSystem.LocalProfileSaveManager.Instance?.LoadRunSaveData();

            if (run != null && run.IsCoop)
            {
                hand.RestoreHand(run.CoopGuestHand(seat.Index - 1));
            }

            Mark(combat, seat);

            if (_strip == null)
            {
                _strip = gameObject.GetOrAdd<CoopTeamStrip>();
            }

            _strip.Add(combat, seat);

            if (_teamCards != null)
            {
                _teamCards.Add(combat);
            }
            gameObject.GetOrAdd<CoopRewardRows>().Add(combat, seat);
            return combat;
        }

        // One part of a head bar - the dark track or the fill - drawn above the player's body.
        private static SpriteRenderer AddHeadBarPart(string name, Color colour, SpriteRenderer body, int order)
        {
            if (s_barSprite == null)
            {
                s_barSprite = DebugSpriteFactory.CreateSquare(DebugSpriteFactory.UnitPixelsPerUnit);
            }

            var part = new GameObject(name);
            part.transform.localScale = new Vector3(HeadBarWidth, HeadBarThickness, 1f);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = s_barSprite;
            renderer.color = colour;
            renderer.sortingLayerID = body != null ? body.sortingLayerID : 0;
            renderer.sortingOrder = (body != null ? body.sortingOrder : 0) + order;
            return renderer;
        }

        // A ring under the player and "P2" above, in the seat's colour.
        private void Mark(PlayerCombatController player, CoopSession.Seat seat)
        {
            var ringObject = new GameObject("CoopRing");
            ringObject.transform.SetParent(player.transform, false);
            ringObject.transform.localScale = Vector3.one * 1.1f;
            var ring = ringObject.AddComponent<SpriteRenderer>();
            ring.sprite = DebugSpriteFactory.ResolveRingSprite();
            ring.color = new Color(seat.Colour.r, seat.Colour.g, seat.Colour.b, 0.85f);
            var body = player.GetComponent<SpriteRenderer>();
            ring.sortingLayerID = body != null ? body.sortingLayerID : 0;
            ring.sortingOrder = body != null ? body.sortingOrder - 1 : 0;
            _markers.Add(new Marker
            {
                Player = player,
                Seat = seat,
                Badge = new WorldBadge(null, "CoopLabel_" + seat.Label),
                Body = body,
                BodyColour = body != null ? body.color : Color.white,
                HeadBack = AddHeadBarPart("CoopHeadBarBack_" + seat.Label, new Color(0.08f, 0.1f, 0.14f, 0.85f), body, 20),
                HeadFill = AddHeadBarPart("CoopHeadBarFill_" + seat.Label, MenuKit.Better, body, 21),
            });
        }
    }
}
