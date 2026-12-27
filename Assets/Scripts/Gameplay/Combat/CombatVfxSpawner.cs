using System.Collections;
using System.Collections.Generic;
using Heartforge.Audio;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Weapons;
using Heartforge.Settings;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    // Gives Combat a first, real visual feedback layer: a short expanding/fading burst on every
    // hit and a larger one on death. CombatEvents are static, so one instance anywhere in the
    // scene covers Player, Enemy, Boss, Tower and Core hits alike. The original
    // combat_vfx_sheet_essentials.png atlas documented 16 effect families but had an irregular
    // (non-grid) layout; it was replaced (2026-09-08) by individual per-effect images under
    // Assets/Art/Combat/VFX/ (see GRAPHICS_ASSET_PROMPTS.md Asset 24a-24g), which this spawner now
    // loads for hit/death. If either sprite fails to load, the original procedural colored-square
    // burst remains as a safe fallback so combat still has feedback.
    public sealed class CombatVfxSpawner : MonoBehaviour
    {
        private const string HitSparkSpritePath = "Assets/Art/Combat/VFX/vfx_hit_spark.png";
        private const string DeathBurstSpritePath = "Assets/Art/Combat/VFX/vfx_enemy_death_burst.png";
        private const string CoreFlareSpritePath = "Assets/Art/Combat/VFX/vfx_core_damage_flare.png";
        private const string BurnTickSpritePath = "Assets/Art/Combat/VFX/vfx_burn_status_tick.png";
        private const string FreezePulseSpritePath = "Assets/Art/Combat/VFX/vfx_freeze_status_pulse.png";
        private const string TowerActivationPulseSpritePath = "Assets/Art/Combat/VFX/vfx_tower_activation_pulse.png";

        // Asset 103. A 4x2 grid of 364x360 cells: row 0 is a flame impact over four frames, row 1
        // a frost impact. Delivered 2026-09-23 with the transparency checkerboard painted into the
        // pixels, repaired 2026-09-27, and wired here now that a burst can play a frame sequence.
        // Burn and Freeze previously shared the generic still, so a burning enemy and a frozen one
        // looked identical at the moment of impact - exactly what this sheet exists to fix.
        // The grids live on the sheet assets (Open Topics 4 (a), 2026-09-30). The serialized
        // references keep them in the build and register them for the static entry points.
        private const string ImpactFlameFrostSheetName = "SpriteSheet_ImpactFlameFrost";
        private const string ImpactSplashSheetName = "SpriteSheet_ImpactSplash";

        [SerializeField] private Heartforge.Gameplay.Shared.SpriteSheetData _impactFlameFrostSheet;
        [SerializeField] private Heartforge.Gameplay.Shared.SpriteSheetData _impactSplashSheet;

        // Never fully hides feedback at the low end - Input_and_Settings.md frames Effects Intensity as an
        // accessibility control for reducing visual intensity, not eliminating combat feedback.
        private const float MinEffectsIntensityScale = 0.4f;

        [SerializeField] private SettingsManager _settingsManager;
        [SerializeField] private Color _hitSparkColor = new Color(1f, 0.95f, 0.6f, 0.85f);
        [SerializeField] private Color _deathBurstColor = new Color(1f, 0.5f, 0.22f, 0.95f);
        [SerializeField] private Color _coreFlareColor = new Color(1f, 0.3f, 0.2f, 0.95f);
        [SerializeField] private Color _burnTickColor = new Color(1f, 0.55f, 0.2f, 0.85f);
        [SerializeField] private Color _freezePulseColor = new Color(0.55f, 0.85f, 1f, 0.85f);
        [SerializeField] private float _hitSparkSize = 0.32f;
        [SerializeField] private float _deathBurstSize = 0.62f;
        [SerializeField] private float _coreFlareSize = 0.9f;
        [SerializeField] private float _statusEffectVfxSize = 0.4f;
        [SerializeField] private float _hitSparkLifetimeSeconds = 0.16f;
        [SerializeField] private float _deathBurstLifetimeSeconds = 0.3f;
        [SerializeField] private float _coreFlareLifetimeSeconds = 0.4f;
        [SerializeField] private float _statusEffectVfxLifetimeSeconds = 0.35f;

        private static Sprite _hitSparkSprite;
        private static Sprite _deathBurstSprite;
        private static Sprite _coreFlareSprite;
        private static Sprite _burnTickSprite;
        private static Sprite _freezePulseSprite;
        private static Sprite _towerActivationPulseSprite;
        private static Sprite[] _burnFrames;
        private static Sprite[] _freezeFrames;
        private static bool _spritesLoaded;
        private static readonly Color TowerActivationPulseColor = new Color(0.55f, 0.75f, 1f, 0.8f);

        private float EffectsIntensityScale
        {
            get
            {
                var intensity = _settingsManager != null && _settingsManager.RuntimeSettings != null
                    ? _settingsManager.RuntimeSettings.EffectsIntensity
                    : 1f;

                return Mathf.Lerp(MinEffectsIntensityScale, 1f, Mathf.Clamp01(intensity));
            }
        }

        private void OnEnable()
        {
            Heartforge.Gameplay.Shared.SpriteSheetData.Register(_impactFlameFrostSheet);
            Heartforge.Gameplay.Shared.SpriteSheetData.Register(_impactSplashSheet);
            EnsureSpritesLoaded();
            EnemyDeathGhosts.Prewarm();
            CombatEvents.DamageTaken += OnDamageTaken;
            CombatEvents.CombatantDied += OnCombatantDied;
            CombatEvents.StatusApplied += OnStatusApplied;
            WeaponEvents.WeaponFired += OnWeaponFired;
            BossEvents.OnBossDefeated += OnBossDefeated;
            BossEvents.OnBossPhaseChanged += OnBossPhaseChanged;
            BossEvents.OnBossEnraged += OnBossEnraged;
            s_live = this;
        }

        // COOP_ONLINE step 4: on a client the host decides every hit, and the client raises no combat
        // event for it - cards, quests and the damage ledger would count it a second time. What the host
        // saw is drawn here through the same handlers, and nothing else happens.
        private static CombatVfxSpawner s_live;

        public static void DrawRemoteHit(Vector2 point, float amount, bool critical)
        {
            if (s_live != null)
            {
                s_live.OnDamageTaken(new DamageEventArgs(null, null, new DamageContext(DamageSourceType.Player, DamageKind.Direct, amount, point, Vector2.zero, null, critical), 0f));
            }
        }

        public static void DrawRemoteDeath(Vector2 point)
        {
            if (s_live == null)
            {
                return;
            }

            // O5: the copy of the enemy that died plays the same death as on the host.
            var body = Heartforge.Gameplay.Coop.Online.NetEnemy.TakeDyingBody(point);

            if (body != null)
            {
                EnemyDeathGhosts.Spawn(body, Color.white, Vector2.zero, s_live._deathBurstColor, s_live.EffectsIntensityScale, SettingsManager.QualityLevel);
                return;
            }

            s_live.OnCombatantDied(new DeathEventArgs(null, new DamageContext(DamageSourceType.Player, DamageKind.Direct, 0f, point, Vector2.zero, null)));
        }

        public static void DrawRemoteStatus(GameObject target, StatusEffectType effect)
        {
            if (s_live != null && target != null)
            {
                s_live.OnStatusApplied(new StatusAppliedEventArgs(target, effect, 0f));
            }
        }

        private static void EnsureSpritesLoaded()
        {
            if (_spritesLoaded)
            {
                return;
            }

            _spritesLoaded = true;
            _hitSparkSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(HitSparkSpritePath);
            _deathBurstSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(DeathBurstSpritePath);
            _coreFlareSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(CoreFlareSpritePath);
            _burnTickSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(BurnTickSpritePath);
            _freezePulseSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(FreezePulseSpritePath);
            _towerActivationPulseSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(TowerActivationPulseSpritePath);
            _burnFrames = LoadSheetRow(ImpactFlameFrostSheetName, "flame");
            _freezeFrames = LoadSheetRow(ImpactFlameFrostSheetName, "frost");
            EnemyDeathGhosts.Configure(_deathBurstSprite, _hitSparkSprite);
        }

        // The row the named cell starts, played left to right. Null if the sheet or any frame is
        // missing, so the caller falls back to its single still instead of flickering through holes.
        private static Sprite[] LoadSheetRow(string sheetName, string cellName)
        {
            var sheet = Heartforge.Gameplay.Shared.SpriteSheetData.Find(sheetName);
            var cell = sheet != null ? sheet.FindCell(cellName) : null;
            return cell != null ? sheet.LoadRow(cell.Row) : null;
        }

        // Callable directly by TowerRuntimeController (a pure runtime-constructed object with no
        // scene reference to a live CombatVfxSpawner instance) so tower fire feedback doesn't need
        // its own duplicate sprite-loading/burst-spawning path.
        // Asset 105: Nova Pulse fires a ring in every direction; without a pulse at the player the
        // volley reads as scattered shards rather than one deliberate ring.
        private const string NovaRingSpritePath = "Assets/Art/Combat/VFX/vfx_nova_ring_pulse.png";
        private static Sprite _novaRingSprite;
        private static readonly Color NovaRingColor = new Color(0.85f, 0.55f, 1f, 0.85f);

        public static void SpawnNovaRing(Vector2 position)
        {
            SpawnNovaRing(position, 3.4f, 0.28f, 1f);
        }

        private static void SpawnNovaRing(Vector2 position, float size, float lifetimeSeconds, float intensityScale)
        {
            if (_novaRingSprite == null)
            {
                _novaRingSprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectSprite(NovaRingSpritePath);
            }

            if (_novaRingSprite == null)
            {
                return;
            }

            SpawnBurst(position, _novaRingSprite, NovaRingColor, size, lifetimeSeconds, 44, intensityScale);
        }

        // Asset 104, wired 2026-09-27. A projectile with ExplodeOnImpact/ExplodeOnExpire dealt its
        // splash damage in complete silence visually - nothing on screen showed the radius, so the
        // player had no way to learn the Launcher's reach. The burst is sized to the caller's
        // radius so what is drawn is what actually got hit, rather than a decorative flash.
        //
        // Same 4x2 grid as the flame/frost sheet; the delivered art runs seven frames of a
        // mechanical mine detonating rather than the five-frame shockwave Asset 104 specified, so
        // all eight cells are played in order and the last (empty) one simply lands on the fade.
        private static Sprite[] _splashFrames;
        private static bool _splashFramesLoaded;
        private static readonly Color SplashBurstColor = new Color(1f, 0.72f, 0.35f, 0.9f);

        public static void SpawnSplashBurst(Vector2 position, float radius)
        {
            if (!_splashFramesLoaded)
            {
                _splashFramesLoaded = true;
                var splashSheet = Heartforge.Gameplay.Shared.SpriteSheetData.Find(ImpactSplashSheetName);
                _splashFrames = splashSheet != null ? AppendRows(splashSheet) : null;
            }

            SpawnBurst(position, null, SplashBurstColor, Mathf.Max(0.2f, radius * 2f), 0.34f, 46, 1f, Color.white, _splashFrames);
        }

        // Asset 157 (wired 2026-12-14): the Fused Round's own pop, so a missed spread shot no longer looks like
        // a Launcher shell or a boss slam. One row of five square cells; frame three's ring spans 90 % of the cell
        // and marks the damage radius, so one unit per cell and a size of radius * 2 / 0.9.
        private const string FusedRoundSheetPath = "Assets/Art/Combat/VFX/vfx_fused_round_burst.png";
        private const int FusedRoundFrames = 5;
        private const float FusedRoundRingShare = 0.9f;
        private static Sprite[] _fusedRoundFrames;
        private static bool _fusedRoundFramesLoaded;

        public static void SpawnFusedRoundBurst(Vector2 position, float radius)
        {
            if (!_fusedRoundFramesLoaded)
            {
                _fusedRoundFramesLoaded = true;
                var cellPixels = Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveProjectAtlasSize(FusedRoundSheetPath).y;
                var frames = new Sprite[FusedRoundFrames];

                for (var index = 0; index < frames.Length && cellPixels > 0; index++)
                {
                    frames[index] = Heartforge.Gameplay.Shared.DebugSpriteFactory.LoadProjectAtlasCellSprite(FusedRoundSheetPath, index, 0, FusedRoundFrames, 1, cellPixels);
                }

                _fusedRoundFrames = cellPixels > 0 && System.Array.TrueForAll(frames, frame => frame != null) ? frames : null;
            }

            if (_fusedRoundFrames == null)
            {
                SpawnSplashBurst(position, radius);
                return;
            }

            SpawnBurst(position, null, SplashBurstColor, Mathf.Max(0.2f, radius * 2f / FusedRoundRingShare), 0.34f, 46, 1f, Color.white, _fusedRoundFrames);
        }

        // The splash sheet is seven frames over both rows, played in order.
        private static Sprite[] AppendRows(Heartforge.Gameplay.Shared.SpriteSheetData sheet)
        {
            var frames = new System.Collections.Generic.List<Sprite>();

            for (var row = 0; row < sheet.Rows; row++)
            {
                var rowFrames = sheet.LoadRow(row);

                if (rowFrames == null)
                {
                    return null;
                }

                frames.AddRange(rowFrames);
            }

            return frames.ToArray();
        }

        public static void SpawnTowerActivationPulse(Vector2 position)
        {
            EnsureSpritesLoaded();
            SpawnBurst(position, _towerActivationPulseSprite, TowerActivationPulseColor, 0.5f, 0.25f, 44, 1f);
        }

        private void OnDisable()
        {
            CombatEvents.DamageTaken -= OnDamageTaken;
            CombatEvents.CombatantDied -= OnCombatantDied;
            CombatEvents.StatusApplied -= OnStatusApplied;
            WeaponEvents.WeaponFired -= OnWeaponFired;
            BossEvents.OnBossDefeated -= OnBossDefeated;
            BossEvents.OnBossPhaseChanged -= OnBossPhaseChanged;
            BossEvents.OnBossEnraged -= OnBossEnraged;
            _enragePulse = null;

            if (s_live == this)
            {
                s_live = null;
            }
        }

        private void OnDamageTaken(DamageEventArgs eventArgs)
        {
            // Core damage takes priority over the generic hit-spark instead of stacking both -
            // Art_and_VFX.md calls the Core-Damage-Flare the highest-priority signal in the whole set.
            if (eventArgs.Target != null && eventArgs.Target.name == CombatHitReceiver.CoreAnchorObjectName)
            {
                SpawnBurst(eventArgs.DamageContext.HitPoint, _coreFlareSprite, _coreFlareColor, _coreFlareSize, _coreFlareLifetimeSeconds, 47, EffectsIntensityScale);
                return;
            }

            // Playtest 2026-09-22: "crit hit feedback should be implemented". A crit gets a larger,
            // gold spark and a rising number, so a build that stacks crit can see it paying off -
            // the crit audio cue alone was the only signal, and it is de-duplicated.
            if (eventArgs.DamageContext.IsCritical && eventArgs.DamageContext.SourceType == DamageSourceType.Player)
            {
                SpawnBurst(eventArgs.DamageContext.HitPoint, _hitSparkSprite, CriticalSparkColor, _hitSparkSize * CriticalSparkScale, _hitSparkLifetimeSeconds * 1.4f, 46, EffectsIntensityScale, CriticalSparkColor);
                CriticalHitPopup.Spawn(eventArgs.DamageContext.HitPoint, eventArgs.DamageContext.Amount);
                return;
            }

            // WEAPON_FEEL (2026-12-07): a player hit takes its weapon's impact colour, so a Cryo hit and a
            // Scorcher hit no longer leave the same spark. SourceId is the weapon id (DamageContext).
            if (eventArgs.DamageContext.SourceType == DamageSourceType.Player
                && eventArgs.DamageContext.SourceId != null
                && ImpactColorByWeapon.TryGetValue(eventArgs.DamageContext.SourceId, out var impactColor))
            {
                if (TakeDensityShare())
                {
                    SpawnBurst(eventArgs.DamageContext.HitPoint, _hitSparkSprite, impactColor, _hitSparkSize, _hitSparkLifetimeSeconds, 45, EffectsIntensityScale, impactColor);
                }

                return;
            }

            // An enemy's hit (on the player, a tower) always shows; only sparks on enemies thin out.
            if (eventArgs.DamageContext.SourceType != DamageSourceType.Enemy && !TakeDensityShare())
            {
                return;
            }

            SpawnBurst(eventArgs.DamageContext.HitPoint, _hitSparkSprite, _hitSparkColor, _hitSparkSize, _hitSparkLifetimeSeconds, 45, EffectsIntensityScale);
        }

        // Filled as weapons fire: a weapon's hits can only arrive after its first shot.
        private static readonly Dictionary<string, Color> ImpactColorByWeapon = new Dictionary<string, Color>();
        private const float MuzzleCriticalScale = 1.25f;
        private const float MuzzleForwardRadii = 1.5f;

        // WEAPON_FEEL: the muzzle flash WeaponPresentationData has carried since 2026-09 and nothing
        // drew - its colour, size and duration per weapon, under the hit sparks (sorting order 44).
        private void OnWeaponFired(WeaponFiredEventArgs eventArgs)
        {
            var presentation = eventArgs.Weapon != null ? eventArgs.Weapon.Presentation : null;

            if (presentation == null)
            {
                return;
            }

            ImpactColorByWeapon[eventArgs.Weapon.WeaponId] = presentation.ImpactColor;

            if (!TakeDensityShare())
            {
                return;
            }

            // The spark art is a wide starburst and six slots fire from the player's centre: drawn at the
            // full diameter on the origin it hid the player (autopilot shot, 2026-12-07). Radius-sized and
            // pushed one radius ahead along the shot, the flash sits at the barrel.
            var size = presentation.MuzzleRadius * (eventArgs.IsCritical ? MuzzleCriticalScale : 1f);
            var position = eventArgs.Origin + eventArgs.Direction.normalized * (presentation.MuzzleRadius * MuzzleForwardRadii);
            SpawnBurst(position, _hitSparkSprite, presentation.MuzzleColor, size, presentation.MuzzleDurationSeconds, 44, EffectsIntensityScale, presentation.MuzzleColor);
        }

        private static readonly Color CriticalSparkColor = new Color(1f, 0.82f, 0.25f, 1f);
        private const float CriticalSparkScale = 1.8f;

        private void OnCombatantDied(DeathEventArgs eventArgs)
        {
            // O5 (D9): an enemy - boss helpers included, bosses not - dies as a pooled ghost of its own sprite.
            var victim = eventArgs.Victim;

            if (victim != null && victim.GetComponent<Heartforge.Gameplay.Enemies.EnemyRuntimeController>() != null)
            {
                var receiver = victim.GetComponent<CombatHitReceiver>();
                EnemyDeathGhosts.Spawn(victim.GetComponent<SpriteRenderer>(), receiver != null ? receiver.RestColor : Color.white,
                    eventArgs.DamageContext.HitDirection, _deathBurstColor, EffectsIntensityScale, SettingsManager.QualityLevel);
                return;
            }

            var position = eventArgs.Victim != null ? (Vector2)eventArgs.Victim.transform.position : eventArgs.DamageContext.HitPoint;
            SpawnBurst(position, _deathBurstSprite, _deathBurstColor, _deathBurstSize, _deathBurstLifetimeSeconds, 46, EffectsIntensityScale);
        }

        private void OnStatusApplied(StatusAppliedEventArgs eventArgs)
        {
            if (eventArgs.Target == null)
            {
                return;
            }

            if (!TakeDensityShare())
            {
                return;
            }

            var position = (Vector2)eventArgs.Target.transform.position;

            switch (eventArgs.EffectType)
            {
                case StatusEffectType.Burn:
                    SpawnBurst(position, _burnTickSprite, _burnTickColor, _statusEffectVfxSize, _statusEffectVfxLifetimeSeconds, 44, EffectsIntensityScale, Color.white, _burnFrames);
                    break;
                case StatusEffectType.Freeze:
                    SpawnBurst(position, _freezePulseSprite, _freezePulseColor, _statusEffectVfxSize, _statusEffectVfxLifetimeSeconds, 44, EffectsIntensityScale, Color.white, _freezeFrames);
                    break;
                case StatusEffectType.Poison:
                    // There is no poison sheet; the frost impact is pale enough to take the acid
                    // tint cleanly, where the orange flame frames turn to mud.
                    SpawnBurst(position, _freezePulseSprite, PoisonBurstColor, _statusEffectVfxSize, _statusEffectVfxLifetimeSeconds, 44, EffectsIntensityScale, PoisonBurstColor, _freezeFrames);
                    break;
                case StatusEffectType.Bleed:
                    // Same pale frames, deep crimson (STATUS_EFFECTS S3) - no bleed sheet either.
                    SpawnBurst(position, _freezePulseSprite, BleedBurstColor, _statusEffectVfxSize, _statusEffectVfxLifetimeSeconds, 44, EffectsIntensityScale, BleedBurstColor, _freezeFrames);
                    break;
            }
        }

        // Acid yellow, not green: Art_and_VFX.md keeps green for healing and repair.
        private static readonly Color PoisonBurstColor = new Color(0.85f, 0.95f, 0.3f, 0.9f);
        private static readonly Color BleedBurstColor = new Color(0.86f, 0.12f, 0.24f, 0.9f);

        // D-3 quality preset: Low and Medium draw only part of the frequent cosmetic bursts (muzzle
        // flashes, ordinary sparks on enemies, status puffs). Core flare, crits, deaths, enemy hits,
        // shield and boss rings always show - they carry information. Evenly spread: every Nth, not random gaps.
        private static float s_densityCarry;

        private static bool TakeDensityShare()
        {
            return TakeDensityShare(ref s_densityCarry, SettingsManager.VfxDensity);
        }

        public static bool TakeDensityShare(ref float carry, float density)
        {
            carry += Mathf.Clamp01(density);

            if (carry < 1f)
            {
                return false;
            }

            carry -= 1f;
            return true;
        }

        public static void SpawnShockArc(Vector2 from, Vector2 to)
        {
            CombatShockArcRuntime.Spawn(from, to);
        }

        // STATUS_EFFECTS S1: a burn passing from a dying enemy to the next one.
        private static readonly Color BurnJumpColor = new Color(1f, 0.55f, 0.18f, 1f);

        public static void SpawnBurnJump(Vector2 from, Vector2 to)
        {
            CombatShockArcRuntime.Spawn(from, to, BurnJumpColor, 0.35f);
        }

        // Reactive Plating took a hit: the ring flashes outward so the player knows why nothing hurt.
        private static readonly Color ShieldBreakColor = new Color(0.45f, 0.85f, 1f, 0.9f);

        public static void SpawnShieldBreak(Vector2 position)
        {
            SpawnBurst(position, Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite(), ShieldBreakColor, 2.2f, 0.25f, 46, 1f, ShieldBreakColor);
        }

        // The boss lands (BossIntroDirector): a wide gold ring and the nova ring inside it.
        private static readonly Color BossArrivalColor = new Color(1f, 0.78f, 0.35f, 0.95f);

        public static void SpawnBossArrival(Vector2 position)
        {
            SpawnBurst(position, Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite(), BossArrivalColor, 7f, 0.6f, 46, 1f, BossArrivalColor);
            SpawnNovaRing(position);
        }

        // 0.4.1 T5: the Salvage Cache appears - a ring in its colour opening to 5 m, so it is seen across a busy arena.
        public static void SpawnObjectivePing(Vector2 position, Color tint)
        {
            SpawnBurst(position, Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite(), tint, 5f, 0.8f, 44, 1f, tint, null, 0.6f);
        }

        // ---- TRANSITION_VFX (slice 18 B): boss eruption, phase change, enrage pulse, stage-change wave ----
        // Drawn from the existing sprites. Each runs on the live spawner, so Effects Intensity scales it
        // like the hit and death bursts; without a spawner in the scene there is nothing to draw on.
        [SerializeField] private AudioCueData _eruptionCue;
        [SerializeField] private AudioCueData _enrageCue;
        [SerializeField] private AudioCueData _stageChangeCue;

        private static readonly Color EruptionColor = new Color(1f, 0.62f, 0.25f, 0.95f);
        private static readonly Color PhaseChangeColor = new Color(1f, 0.96f, 0.85f, 1f);
        private static readonly Color EnrageColor = new Color(1f, 0.16f, 0.1f, 1f);
        private const float EnrageAlpha = 0.35f;
        private const float EnragePulseSeconds = 1.2f;
        private Coroutine _enragePulse;

        // The autopilot shoots each moment shortly after it starts (DebugAutopilot.TickTransitionVfxShot).
        public static int DebugMomentCount { get; private set; }
        public static string DebugLastMoment { get; private set; }

        private static void LogMoment(string moment, Vector2 position)
        {
            DebugMomentCount++;
            DebugLastMoment = moment;
            Debug.Log("[Vfx] " + moment + " at " + position.ToString("0.0"));
        }

        private void OnBossDefeated(BossEventArgs eventArgs)
        {
            StopEnragePulse();
            SpawnBossEruption(eventArgs.Position);
        }

        private void OnBossPhaseChanged(BossEventArgs eventArgs)
        {
            SpawnBossPhaseChange(eventArgs.Position);
        }

        public static void SpawnBossEruption(Vector2 position)
        {
            if (s_live == null)
            {
                return;
            }

            LogMoment("boss_death", position);
            AudioManager.PlayCueStatic(s_live._eruptionCue);
            KickCamera(0.45f, 0.6f);
            s_live.StartCoroutine(s_live.Eruption(position));
        }

        // The eruption's length in game time: three staggered bursts, then the ring and sparks (the core flare's
        // 0.9 s ends inside it). The boss's beat before its card waits at least this long (T16, WaveManager).
        private const int EruptionBursts = 3;
        private const float EruptionBurstGapSeconds = 0.12f;
        private const float EruptionTailSeconds = 0.6f;
        public const float EruptionSeconds = EruptionBursts * EruptionBurstGapSeconds + EruptionTailSeconds;

        private IEnumerator Eruption(Vector2 position)
        {
            var intensity = EffectsIntensityScale;
            SpawnBurst(position, _coreFlareSprite, _coreFlareColor, 3f, 0.9f, 47, intensity);

            for (var index = 0; index < EruptionBursts; index++)
            {
                SpawnBurst(position + Random.insideUnitCircle * 0.6f, _deathBurstSprite, _deathBurstColor, 2.4f, 0.5f, 46, intensity);
                yield return new WaitForSeconds(EruptionBurstGapSeconds);
            }

            var ring = Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite();
            SpawnBurst(position, ring, EruptionColor, 14f, EruptionTailSeconds, 46, intensity, EruptionColor, null, 7f);
            SpawnNovaRing(position, 6f, 0.5f, intensity);
            var sparks = Random.Range(12, 17);

            for (var index = 0; index < sparks; index++)
            {
                var direction = Quaternion.Euler(0f, 0f, 360f * index / sparks + Random.Range(-10f, 10f)) * Vector3.right;
                SpawnBurst(position, _hitSparkSprite, EruptionColor, 0.7f, EruptionTailSeconds, 46, intensity, EruptionColor, null, 0.05f, (Vector2)direction * Random.Range(4f, 7f));
            }
        }

        // The spec's 0.1 s white tint on the boss is left out: a sprite boss's idle colour is already white,
        // and clearing the override afterwards would cancel an Echoes or Stagger tint set in that window.
        public static void SpawnBossPhaseChange(Vector2 position)
        {
            if (s_live == null)
            {
                return;
            }

            LogMoment("phase", position);
            s_live.StartCoroutine(s_live.PhaseChange(position));
        }

        private IEnumerator PhaseChange(Vector2 position)
        {
            var intensity = EffectsIntensityScale;
            // Autopilot shots, 2026-12-15: a 0.15 s flash and a 0.35 s ring were gone or a few pixels wide at 0.3 s;
            // a 4.5-unit flash covered a quarter of the screen and the boss's lance telegraph.
            SpawnBurst(position, _hitSparkSprite, PhaseChangeColor, 1.6f, 0.35f, 47, intensity, PhaseChangeColor);
            SpawnBurst(position, Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite(), PhaseChangeColor, 1.5f, 0.6f, 46, intensity, PhaseChangeColor, null, 6f);
            yield return new WaitForSeconds(0.3f);
            SpawnNovaRing(position, 6f, 0.4f, intensity);
        }

        private void OnBossEnraged()
        {
            var body = ResolveBossBody();

            if (body == null)
            {
                return;
            }

            LogMoment("enrage", body.position);
            AudioManager.PlayWarningStatic(_enrageCue);
            StopEnragePulse();
            _enragePulse = StartCoroutine(EnragePulse(body));
        }

        // The host's boss is the active controller; a client follows the host's proxy (NetEnemy).
        private static Transform ResolveBossBody()
        {
            var proxy = Heartforge.Gameplay.Coop.Online.NetEnemy.BossBody;

            if (proxy != null)
            {
                return proxy;
            }

            var boss = FindFirstObjectByType<BossRuntimeController>();
            return boss != null ? boss.transform : null;
        }

        private IEnumerator EnragePulse(Transform body)
        {
            var ring = Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite();

            // Dies with the boss: the host's body goes inactive, a client's proxy is despawned.
            while (body != null && body.gameObject.activeInHierarchy)
            {
                SpawnBurst(body.position, ring, EnrageColor, 3f, 1f, 44, EffectsIntensityScale, EnrageColor, null, 0.05f, Vector2.zero, EnrageAlpha);
                yield return new WaitForSeconds(EnragePulseSeconds);
            }

            _enragePulse = null;
        }

        private void StopEnragePulse()
        {
            if (_enragePulse != null)
            {
                StopCoroutine(_enragePulse);
                _enragePulse = null;
            }
        }

        // StageArenaArtPresenter calls this as the old arena starts to fade: a ring from the Core out to the
        // arena's half-diagonal in the new stage's gate colour.
        public static void SpawnStageChangeWave(Vector2 corePosition, float radius, Color tint)
        {
            if (s_live == null)
            {
                return;
            }

            LogMoment("stage_change", corePosition);
            var intensity = s_live.EffectsIntensityScale;
            SpawnBurst(corePosition, Heartforge.Gameplay.Shared.DebugSpriteFactory.ResolveRingSprite(), tint, radius * 2f, 1f, 44, intensity, tint);
            SpawnBurst(corePosition, _coreFlareSprite, s_live._coreFlareColor, 1.3f, 0.6f, 47, intensity);
            AudioManager.PlayCueStatic(s_live._stageChangeCue);
        }

        private static void KickCamera(float magnitude, float seconds)
        {
            var follow = FindFirstObjectByType<CameraFollowController>();
            var shake = follow != null ? follow.GetComponent<CameraShake>() : null;

            if (shake != null)
            {
                shake.Kick(magnitude, seconds);
            }
        }

        private static void SpawnBurst(Vector2 position, Sprite artSprite, Color fallbackColor, float targetSize, float lifetimeSeconds, int sortingOrder, float intensityScale)
        {
            SpawnBurst(position, artSprite, fallbackColor, targetSize, lifetimeSeconds, sortingOrder, intensityScale, Color.white);
        }

        // artTint multiplies the art sprite (white = unchanged); the crit spark is the same art in gold.
        private static void SpawnBurst(Vector2 position, Sprite artSprite, Color fallbackColor, float targetSize, float lifetimeSeconds, int sortingOrder, float intensityScale, Color artTint)
        {
            SpawnBurst(position, artSprite, fallbackColor, targetSize, lifetimeSeconds, sortingOrder, intensityScale, artTint, null);
        }

        // startSize, velocity and alpha serve the transition effects; their defaults draw what every older caller drew.
        private static void SpawnBurst(Vector2 position, Sprite artSprite, Color fallbackColor, float targetSize, float lifetimeSeconds, int sortingOrder, float intensityScale, Color artTint, Sprite[] frames,
            float startSize = 0.05f, Vector2 velocity = default, float alpha = 1f)
        {
            // A frame sequence supersedes the single still; an unloadable sheet leaves frames null
            // and the still is used, so this can never render nothing.
            artSprite = frames != null && frames.Length > 0 ? frames[0] : artSprite;
            var burstObject = new GameObject("CombatVfxBurst");
            burstObject.transform.position = position;

            var spriteRenderer = burstObject.AddComponent<SpriteRenderer>();

            if (artSprite != null)
            {
                spriteRenderer.sprite = artSprite;
                spriteRenderer.color = new Color(artTint.r, artTint.g, artTint.b, alpha * intensityScale);
            }
            else
            {
                spriteRenderer.sprite = Heartforge.Gameplay.Shared.DebugSpriteFactory.CreateSquare(32f);
                spriteRenderer.color = new Color(fallbackColor.r, fallbackColor.g, fallbackColor.b, fallbackColor.a * alpha * intensityScale);
            }

            spriteRenderer.sortingOrder = sortingOrder;

            // The 0.05 floor keeps the default start exactly what it was at every intensity.
            burstObject.AddComponent<CombatVfxBurstRuntime>().Initialize(Mathf.Max(0.05f, startSize * intensityScale), targetSize * intensityScale, lifetimeSeconds, frames, velocity * intensityScale);
        }
    }
}
