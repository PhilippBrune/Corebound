using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Factory
{
    // Deliberately reuses the existing system-notice surface (NotificationPresenter) instead of
    // building a second procedural UI hierarchy: Factory.md explicitly requires production
    // events to stay a supporting signal, not a dominating one ("Produktionsereignisse werden als
    // unterstützende, nicht dominierende Signale dargestellt"), and a small shared toast already
    // satisfies that without duplicating the CreateText/CreateImage boilerplate every other
    // presenter in this codebase repeats.
    public sealed class FactoryNoticePresenter : MonoBehaviour
    {
        [SerializeField] private float _minNoticeIntervalSeconds = 4f;

        private float _cooldownTimer;
        private FactoryService _factoryService;

        private void OnEnable()
        {
            FactoryEvents.ResourceGenerated += OnResourceGenerated;
        }

        private void OnDisable()
        {
            FactoryEvents.ResourceGenerated -= OnResourceGenerated;
        }

        private void Update()
        {
            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= Time.deltaTime;
            }
        }

        private void OnResourceGenerated(ResourceGeneratedEventArgs eventArgs)
        {
            if (eventArgs.Amount <= 0)
            {
                return;
            }

            // COMBAT_HUD_READABILITY P3-1: with the combat HUD present every payout goes to the
            // feed under the Scrap counter, which merges repeats itself, so none is dropped. The
            // centre-top strip is kept for events that need attention now.
            var feedListening = Heartforge.UI.Gameplay.HudPayoutFeed.HasListener;
            var throttled = _cooldownTimer > 0f;

            if (!feedListening && throttled)
            {
                return;
            }

            if (!throttled)
            {
                _cooldownTimer = Mathf.Max(0f, _minNoticeIntervalSeconds);
            }

            // OPEN_TOPICS 2.2 (closed; the 2026-09-29 OPEN_TOPICS in git history), half two: "did it just pay?". The amount already *was* amplified -
            // FactoryService applies amplifiers before raising this - but the toast never said so,
            // so a player saw a bigger number with no reason attached and could not connect it to
            // the towers they had built. Naming the multiplier is what closes that loop.
            if (_factoryService == null)
            {
                _factoryService = FindFirstObjectByType<FactoryService>();
            }

            var multiplier = _factoryService != null ? _factoryService.ActiveAmplifierMultiplier : 1f;
            var amplified = multiplier > 1.001f;

            if (feedListening)
            {
                Heartforge.UI.Gameplay.HudPayoutFeed.Report(eventArgs.NodeDisplayName, eventArgs.Amount, amplified ? multiplier : 1f);
            }
            else
            {
                NotificationPresenter.Show("+" + eventArgs.Amount + " · " + eventArgs.NodeDisplayName
                    + (amplified ? "  (x" + multiplier.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture) + ")" : string.Empty));
            }

            // The Core pulse keeps the toast's old pace, one per interval, however often the feed fills.
            if (amplified && !throttled)
            {
                // A short pulse at the Core ties the payout to a place in the arena, so the system
                // is visible even when the toast is missed.
                var core = GameObject.Find(Heartforge.Gameplay.Combat.CombatHitReceiver.CoreAnchorObjectName);

                if (core != null)
                {
                    Heartforge.Gameplay.Combat.CombatVfxSpawner.SpawnTowerActivationPulse(core.transform.position);
                }
            }
        }
    }
}
