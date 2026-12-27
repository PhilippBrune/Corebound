using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Bosses;
using Heartforge.Gameplay.Combat;
using Heartforge.Gameplay.Enemies;
using Heartforge.Gameplay.Shared;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Towers
{
    public sealed class TowerRuntimeController : MonoBehaviour
    {
        private TowerData _towerData;
        private TowerService _towerService;
        private CombatProjectile _projectilePrototype;
        private Transform _projectileParent;
        // The head: the tower sprite (or its delivered head), the part that turns and is tinted.
        private SpriteRenderer _spriteRenderer;

        // Playtest 2026-11-17 (Q13): "towers should really turn". A base that stays put and a head
        // that turns smoothly to its target, between shots too. With tower_<name>_base.png and
        // _head.png beside the _topdown file the two delivered parts are used; until then the base
        // is a plain plate and the head is the whole tower sprite.
        private const float HeadTurnDegreesPerSecond = 540f;
        private const float RetargetSeconds = 0.15f;
        private const float StandInBaseWorldSize = 0.72f;
        private static readonly Color StandInBaseColor = new Color(0.3f, 0.36f, 0.45f, 1f);
        private static Sprite _standInBaseSprite;
        private SpriteRenderer _baseRenderer;
        private Transform _head;
        private float _headAngle;
        private float _aimAngle;
        private float _retargetTimer;

        // The pause menu's Towers tab shows each tower with its own art (OTHER_MENUS P1-1).
        public Sprite CurrentSprite => _spriteRenderer != null ? _spriteRenderer.sprite : null;
        private int _currentUpgradeLevel;

        private float _cooldownTimer;

        // Reused across FindTarget calls so each fire-cooldown tick doesn't allocate a fresh
        // Collider2D[] via Physics2D.OverlapCircleAll.
        private readonly Collider2D[] _targetHitBuffer = new Collider2D[32];

        public int CurrentUpgradeLevel => _currentUpgradeLevel;

        public TowerData Data => _towerData;

        // Its place in TowerService's built list - the same tower on every stage it is respawned on
        // (the run-end damage split, RunDamageLedger). -1 until TowerService sets it.
        public int BuiltIndex { get; set; } = -1;

        // Stats at a given upgrade level with every current modifier applied (cards, skills,
        // upgrades). The pause menu's Towers tab and the upgrade overlay compare level N with N + 1.
        public float DamageAtLevel(int level)
        {
            return _towerData != null && _towerData.DamageProfile != null
                ? _towerData.DamageProfile.BaseDamage * ResolveDamagePool() * ResolveDamageMultiplier(level)
                : 0f;
        }

        public float FireIntervalAtLevel(int level)
        {
            return ResolveFireIntervalSeconds(level);
        }

        public float RangeAtLevel(int level)
        {
            return ResolveRange(level);
        }

        public float DpsAtLevel(int level)
        {
            var interval = FireIntervalAtLevel(level);
            return interval > Mathf.Epsilon ? DamageAtLevel(level) / interval : 0f;
        }

        public string DisplayName => _towerData != null ? _towerData.DisplayName : LocalizationService.Resolve("Tower", "Turm");

        public bool CanUpgrade => _towerData != null && _towerData.UpgradeLevels != null && _currentUpgradeLevel < _towerData.UpgradeLevels.Length;

        public int NextUpgradeCost => CanUpgrade ? _towerData.UpgradeLevels[_currentUpgradeLevel].UpgradeCost : 0;

        public string UpgradeLabel => CanUpgrade ? _towerData.UpgradeLevels[_currentUpgradeLevel].Label : LocalizationService.Resolve("Maxed", "Maximiert");

        public void Initialize(TowerData towerData, TowerService towerService, CombatProjectile projectilePrototype, Transform projectileParent, int upgradeLevel = 0)
        {
            _towerData = towerData;
            _towerService = towerService;
            _projectilePrototype = projectilePrototype;
            _projectileParent = projectileParent;
            _currentUpgradeLevel = 0;
            EnsureComponents();

            for (var index = 0; index < upgradeLevel; index++)
            {
                if (!CanUpgrade)
                {
                    break;
                }

                ApplyUpgrade();
            }
        }

        // Engineer (CHARACTER_CLASSES_2026-09-30): a channelled overcharge doubles this tower's damage
        // for a few seconds; it glows gold while it lasts.
        private float _overchargeUntil;
        private bool _overchargeTinted;

        public bool IsOvercharged => _overchargeUntil > Time.time;

        public void Overcharge(float seconds)
        {
            _overchargeUntil = Time.time + Mathf.Max(0f, seconds);
        }

        private float OverchargeMultiplier => IsOvercharged ? CharacterEffects.OverchargeDamageMultiplier : 1f;

        // Tower Surge (BOSS_ATTACKS 2-P2 B): the Reactor Sentinel shuts towers down for a few seconds;
        // the player restarts one early with Interact (BossSignatureRunner). A Saboteur's outage runs out
        // on its own, so that one is not restartable. Scaled time, so a pause
        // does not run the outage out.
        private static readonly Color OfflineTint = new Color(0.42f, 0.55f, 0.9f, 1f);
        private float _offlineUntil;
        private bool _offlineTinted;

        public bool IsOffline => _offlineUntil > Time.time;

        public bool IsRestartable => IsOffline && _restartable;

        private bool _restartable;

        public void TakeOffline(float seconds, bool restartable)
        {
            _restartable = restartable || IsRestartable;
            _offlineUntil = Mathf.Max(_offlineUntil, Time.time + Mathf.Max(0f, seconds));
        }

        public void Restart()
        {
            _offlineUntil = 0f;
        }

        private void Update()
        {
            if (IsOffline || _offlineTinted)
            {
                _offlineTinted = IsOffline;

                if (_spriteRenderer != null)
                {
                    var flicker = 0.25f + 0.2f * Mathf.Sin(Time.time * 7f);
                    _spriteRenderer.color = IsOffline ? Color.Lerp(OfflineTint, Color.white, flicker) : Color.white;
                }

                if (IsOffline)
                {
                    return;
                }
            }

            if (_spriteRenderer != null && (IsOvercharged || _overchargeTinted))
            {
                _overchargeTinted = IsOvercharged;
                var pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 10f);
                _spriteRenderer.color = IsOvercharged ? Color.Lerp(Color.white, new Color(1f, 0.8f, 0.3f, 1f), pulse) : Color.white;
            }

            if (_towerData == null || _projectilePrototype == null || _towerService == null)
            {
                return;
            }

            TurnHead();
            _cooldownTimer = Mathf.Max(0f, _cooldownTimer - Time.deltaTime);

            if (_cooldownTimer > 0f)
            {
                return;
            }

            var target = FindTarget();

            if (target == null)
            {
                return;
            }

            FireAt(target);

            // Overclock Beacon is applied here, at the moment the next shot is scheduled, and not
            // inside ResolveFireIntervalSeconds: that one also feeds the tower info card, which
            // would otherwise flicker between two numbers as the player walks past.
            _cooldownTimer = ResolveFireIntervalSeconds() / (RunCombatEffects.ResolveTowerAuraRateMultiplier(transform.position) * Heartforge.Gameplay.Waves.ArenaEventRuntime.TowerRateFactor);
        }

        // shortcut: online the host's own weapons only, upgrade by sending each friend's sources with NetTeamHands.
        private static StatusSourceFlags StatusesToSpread()
        {
            var held = StatusSourceFlags.None;

            foreach (var player in Heartforge.Gameplay.Coop.CoopPlayers.All)
            {
                held |= player != null ? player.HeldStatusSources : StatusSourceFlags.None;
            }

            return held == StatusSourceFlags.None ? StatusSourceFlags.Freeze : held;
        }

        private CombatHitReceiver FindTarget()
        {
            var hitCount = Physics2D.OverlapCircleNonAlloc(transform.position, ResolveRange(), _targetHitBuffer);
            var bestDistance = float.MaxValue;
            CombatHitReceiver bestTarget = null;
            var spread = _towerData.SpreadsWeaponStatuses ? StatusesToSpread() : StatusSourceFlags.None;

            for (var index = 0; index < hitCount; index++)
            {
                var hit = _targetHitBuffer[index];
                var hitReceiver = hit != null ? hit.attachedRigidbody != null ? hit.attachedRigidbody.GetComponent<CombatHitReceiver>() : null : null;
                var enemyTarget = hit != null && hit.attachedRigidbody != null ? hit.attachedRigidbody.GetComponent<EnemyRuntimeController>() : null;
                var bossTarget = hit != null && hit.attachedRigidbody != null ? hit.attachedRigidbody.GetComponent<BossRuntimeController>() : null;

                if (hitReceiver == null || !hitReceiver.IsAlive || (enemyTarget == null && bossTarget == null))
                {
                    continue;
                }

                var distance = Vector2.Distance(transform.position, hitReceiver.transform.position);

                // The Support Tower passes its statuses round: an enemy that has them all comes last.
                if (spread != StatusSourceFlags.None && hitReceiver.HasStatuses(spread))
                {
                    distance += 1000f;
                }

                if (distance >= bestDistance)
                {
                    continue;
                }

                bestDistance = distance;
                bestTarget = hitReceiver;
            }

            return bestTarget;
        }

        private void FireAt(CombatHitReceiver target)
        {
            Heartforge.Gameplay.Combat.CombatVfxSpawner.SpawnTowerActivationPulse(transform.position);
            Heartforge.Audio.AudioManager.PlayCueStatic(_towerData.FireCue);

            var projectile = _towerService.GetProjectileInstance(_projectilePrototype, _projectileParent);
            var direction = ((Vector2)target.transform.position - (Vector2)transform.position).normalized;
            FaceFireDirection(direction);
            var damageAmount = (_towerData.DamageProfile != null
                ? _towerData.DamageProfile.BaseDamage * ResolveDamagePool() * ResolveDamageMultiplier(_currentUpgradeLevel)
                : 1f) * OverchargeMultiplier;
            var statusEffect = _towerData.DamageProfile != null && _towerData.DamageProfile.ApplyStatusEffect ? _towerData.DamageProfile.StatusEffectType : (StatusEffectType?)null;

            var hitEffects = FeatureSlow ? CombatHitEffects.FrostLock : CombatHitEffects.None;

            if (_towerData.SpreadsWeaponStatuses)
            {
                var spread = StatusesToSpread();
                hitEffects |= StatusSources.HitEffectsOf(spread) | (FeatureBurn ? CombatHitEffects.Burn : CombatHitEffects.None);
                statusEffect = (spread & StatusSourceFlags.Freeze) != 0 ? StatusEffectType.Freeze : (StatusEffectType?)null;
            }

            // The stage's feature (TOWERS_AND_MAP Q52) adds a status where the tower has none of its own.
            if (!statusEffect.HasValue)
            {
                statusEffect = FeatureBurn ? StatusEffectType.Burn : FeatureSlow ? StatusEffectType.Freeze : (StatusEffectType?)null;
                StageFeatureRuntime.DebugStatusShots += statusEffect.HasValue ? 1 : 0;
            }

            StageFeatureRuntime.DebugVentShots += FeatureFireIntervalMultiplier < 1f ? 1 : 0;
            StageFeatureRuntime.DebugPowerLineShots += FeatureRangeMultiplier > 1f ? 1 : 0;

            // The tower's id rides on the shot so a kill can advance that tower's kill quest; its build
            // index (as SourceSlot) names this tower for the damage split and the Magnet crane.
            var damageContext = new DamageContext(
                DamageSourceType.Tower,
                _towerData.DamageProfile != null ? _towerData.DamageProfile.DamageKind : DamageKind.Direct,
                damageAmount,
                transform.position,
                direction,
                statusEffect,
                false,
                _towerData.TowerId,
                hitEffects,
                BuiltIndex);

            var splash = _towerData.SplashRadius > 0f;
            projectile.Launch(gameObject, _towerData.Projectile, transform.position, direction, damageContext, 1f, 0, false, splash);

            if (splash)
            {
                projectile.SetSplash(_towerData.SplashRadius, _towerData.SplashDamageShare);
            }
        }

        // tower_ballista_topdown.png / tower_mortar_topdown.png both draw their barrel pointing
        // right by default (0 degrees in atan2 convention), confirmed by viewing the art directly -
        // so no rotation offset is needed here, unlike the enemy sprites elsewhere in this project
        // which needed a 180 degree correction for facing left by default.
        private void FaceFireDirection(Vector2 direction)
        {
            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            _aimAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }

        // Between shots the head follows the nearest enemy in range; the shot itself still flies
        // straight at its target whatever the head shows.
        private void TurnHead()
        {
            if (_head == null)
            {
                return;
            }

            _retargetTimer -= Time.deltaTime;

            if (_retargetTimer <= 0f)
            {
                _retargetTimer = RetargetSeconds;
                var target = FindTarget();

                if (target != null)
                {
                    FaceFireDirection((Vector2)target.transform.position - (Vector2)transform.position);
                }
            }

            _headAngle = Mathf.MoveTowardsAngle(_headAngle, _aimAngle, HeadTurnDegreesPerSecond * Time.deltaTime);
            _head.localRotation = Quaternion.Euler(0f, 0f, _headAngle);
        }

        // A player upgrade that took a tower to its top level, for the "upgrade a tower to its
        // highest level in one run" quests. Only TryUpgrade raises it - restoring a saved tower's
        // levels on resume goes through ApplyUpgrade directly and is not an upgrade made this run.
        public static event System.Action<TowerData> ReachedMaxLevel;

        // Every player upgrade (STAGE_AUDIO §3.3, the upgrade cue); a resume's ApplyUpgrade does not raise it.
        public static event System.Action<TowerData> Upgraded;

        public bool TryUpgrade()
        {
            if (!CanUpgrade)
            {
                return false;
            }

            ApplyUpgrade();
            Upgraded?.Invoke(_towerData);

            if (!CanUpgrade)
            {
                ReachedMaxLevel?.Invoke(_towerData);
            }

            return true;
        }

        private void ApplyUpgrade()
        {
            var levelData = _towerData != null && _towerData.UpgradeLevels != null && _currentUpgradeLevel < _towerData.UpgradeLevels.Length
                ? _towerData.UpgradeLevels[_currentUpgradeLevel]
                : null;

            if (levelData == null)
            {
                return;
            }

            _currentUpgradeLevel += 1;

            if (_spriteRenderer != null)
            {
                _spriteRenderer.color = Color.Lerp(_towerData != null ? _towerData.DebugColor : Color.white, levelData.Tint, 0.5f);
            }
        }

        // Permanent progression, frozen at run start (Progression.md tower tracks, per TowerId; skill
        // tree Construction branch, for every tower).
        // Playtest 2026-11-17 (Q12): one pool - the cards' tower damage, the tower's permanent
        // upgrade and the skill tree add their bonuses; the tower's level stays its own factor.
        private float ResolveDamagePool()
        {
            return ResolveDamagePool(_towerData, _towerService.TowerDamageMultiplier);
        }

        // Static so the build browser shows what a tower will do once built (playtest 2026-12-09, C4).
        public static float ResolveDamagePool(TowerData towerData, float cardTowerDamageMultiplier)
        {
            var progression = Heartforge.MetaProgression.RunProgressionSnapshot.Current;
            var towerId = towerData != null ? towerData.TowerId : string.Empty;
            var pool = cardTowerDamageMultiplier
                + (progression.Upgrades.GetIncreaseMultiplier(towerId, Heartforge.MetaProgression.UpgradableStat.Damage) - 1f)
                + (progression.Skills[Heartforge.MetaProgression.SkillEffectTarget.TowerDamageMultiplier] - 1f);
            return Mathf.Max(0.1f, pool);
        }

        private float ResolveRange()
        {
            return ResolveRange(_currentUpgradeLevel);
        }

        // The slot this tower stands on (OPEN_TOPICS 3.3, closed; the 2026-09-29 OPEN_TOPICS in git history). Elevated extends reach, Overclocked fires
        // faster. Held here rather than looked up through the service so a tower keeps its slot's
        // character even if the slot list is rebuilt around it.
        private TowerSlotTrait _slotTrait = TowerSlotTrait.Standard;

        public TowerSlotTrait SlotTrait => _slotTrait;

        public void ApplySlotTrait(TowerSlotTrait trait)
        {
            _slotTrait = trait;
        }

        private float ResolveRange(int level)
        {
            return ResolveRange(_towerData, level, _slotTrait) * FeatureRangeMultiplier;
        }

        // TOWERS_AND_MAP Q52: what the stage's feature gives this tower now (StageFeatureRuntime).
        public bool FeatureBurn { get; set; }

        public bool FeatureSlow { get; set; }

        public float FeatureFireIntervalMultiplier { get; set; } = 1f;

        public float FeatureRangeMultiplier { get; set; } = 1f;

        // Static so the reach circle of an empty slot (TowerMapPresenter) is the reach the tower
        // will have once built there.
        public static float ResolveRange(TowerData towerData, int level, TowerSlotTrait trait)
        {
            var progression = Heartforge.MetaProgression.RunProgressionSnapshot.Current;
            var towerId = towerData != null ? towerData.TowerId : string.Empty;

            // Vigil: towers reach further while a boss is on the field.
            var bossRange = Heartforge.Gameplay.Bosses.BossEncounterState.IsActive
                ? 1f + progression.Skills[Heartforge.MetaProgression.SkillEffectTarget.BossTowerRangeMultiplier]
                : 1f;
            return ResolveBaseRange(towerData, level)
                * progression.Upgrades.GetIncreaseMultiplier(towerId, Heartforge.MetaProgression.UpgradableStat.Range)
                * progression.Skills[Heartforge.MetaProgression.SkillEffectTarget.TowerRangeMultiplier]
                * TowerSlotTraitRules.RangeMultiplier(trait)
                * bossRange;
        }

        private static float ResolveBaseRange(TowerData towerData, int level)
        {
            var range = towerData != null ? towerData.Range : 6f;

            if (towerData == null || towerData.UpgradeLevels == null)
            {
                return range;
            }

            for (var index = 0; index < level && index < towerData.UpgradeLevels.Length; index++)
            {
                var levelData = towerData.UpgradeLevels[index];

                if (levelData != null)
                {
                    range *= levelData.RangeMultiplier;
                }
            }

            return range;
        }

        private float ResolveFireIntervalSeconds()
        {
            return ResolveFireIntervalSeconds(_currentUpgradeLevel);
        }

        private float ResolveFireIntervalSeconds(int level)
        {
            return ResolveFireIntervalSeconds(_towerData, level, _slotTrait, FeatureFireIntervalMultiplier);
        }

        public static float ResolveFireIntervalSeconds(TowerData towerData, int level, TowerSlotTrait trait, float featureMultiplier = 1f)
        {
            var progression = Heartforge.MetaProgression.RunProgressionSnapshot.Current;
            var towerId = towerData != null ? towerData.TowerId : string.Empty;
            return Mathf.Max(0.05f, ResolveBaseFireIntervalSeconds(towerData, level)
                * progression.Upgrades.GetReductionMultiplier(towerId, Heartforge.MetaProgression.UpgradableStat.FireSpeed)
                * progression.Skills[Heartforge.MetaProgression.SkillEffectTarget.TowerFireIntervalMultiplier]
                * TowerSlotTraitRules.FireIntervalMultiplier(trait)
                * featureMultiplier);
        }

        // A tower not built yet, at level 0 on a slot with this trait: the same damage pool and fire
        // interval the built tower uses. The stage feature and the Overclock Beacon apply only once built.
        public static float PreviewDps(TowerData towerData, float cardTowerDamageMultiplier, TowerSlotTrait trait)
        {
            if (towerData == null || towerData.DamageProfile == null)
            {
                return 0f;
            }

            return towerData.DamageProfile.BaseDamage * ResolveDamagePool(towerData, cardTowerDamageMultiplier)
                / ResolveFireIntervalSeconds(towerData, 0, trait);
        }

        private static float ResolveBaseFireIntervalSeconds(TowerData towerData, int level)
        {
            var fireInterval = towerData != null ? towerData.FireIntervalSeconds : 0.85f;

            if (towerData == null || towerData.UpgradeLevels == null)
            {
                return fireInterval;
            }

            for (var index = 0; index < level && index < towerData.UpgradeLevels.Length; index++)
            {
                var levelData = towerData.UpgradeLevels[index];

                if (levelData != null)
                {
                    fireInterval *= levelData.FireIntervalMultiplier;
                }
            }

            return fireInterval;
        }

        private float ResolveDamageMultiplier(int level)
        {
            // ENDLESS_SCRAP: the round market's Overclock, +10 % a step past the top level.
            var damageMultiplier = Heartforge.Gameplay.Waves.EndlessMarket.OverclockMultiplier(BuiltIndex, _towerData != null ? _towerData.TowerId : string.Empty);

            if (_towerData == null || _towerData.UpgradeLevels == null)
            {
                return damageMultiplier;
            }

            for (var index = 0; index < level && index < _towerData.UpgradeLevels.Length; index++)
            {
                var levelData = _towerData.UpgradeLevels[index];

                if (levelData != null)
                {
                    damageMultiplier *= levelData.DamageMultiplier;
                }
            }

            return damageMultiplier;
        }

        private void EnsureComponents()
        {
            // The root draws nothing any more: Base and Head are children, so the head can turn alone.
            var rootRenderer = GetComponent<SpriteRenderer>();

            if (rootRenderer != null)
            {
                rootRenderer.enabled = false;
            }

            transform.rotation = Quaternion.identity;
            _head = EnsurePart("Head", 0).transform;
            _spriteRenderer = _head.GetComponent<SpriteRenderer>();
            _baseRenderer = EnsurePart("Base", -1);

            var sprite = ResolveSprite();

            if (sprite != null)
            {
                var deliveredHead = LoadPart(_towerData, "head");
                _spriteRenderer.sprite = deliveredHead != null ? deliveredHead : sprite;
                DebugSpriteFactory.FitTransformToSprite(transform, sprite, new Vector2(0.9f, 0.9f));
            }
            else if (_spriteRenderer.sprite == null)
            {
                _spriteRenderer.sprite = DebugSpriteFactory.CreateSquare(32f);
            }

            // Checking sprite (what actually got resolved, including the by-path fallback above)
            // rather than _towerData.Sprite (the raw, sometimes-stale asset reference) matters here:
            // tower_mortar's serialized _sprite reference is broken, so it only renders correctly via
            // ResolveSprite()'s fallback - checking _towerData.Sprite directly would still treat it as
            // spriteless and stomp the real artwork with the debug tint/scale below.
            _spriteRenderer.color = sprite != null ? Color.white : (_towerData != null ? _towerData.DebugColor : Color.white);

            if (sprite == null)
            {
                transform.localScale = new Vector3(0.75f, 0.75f, 1f);
            }

            ApplyBase();
        }

        private SpriteRenderer EnsurePart(string name, int sortingOffset)
        {
            var part = transform.Find(name);

            if (part == null)
            {
                part = new GameObject(name).transform;
                part.SetParent(transform, false);
            }

            var renderer = part.gameObject.GetOrAdd<SpriteRenderer>();
            renderer.sortingOrder = sortingOffset;
            return renderer;
        }

        private void ApplyBase()
        {
            var deliveredBase = LoadPart(_towerData, "base");

            if (deliveredBase != null)
            {
                _baseRenderer.sprite = deliveredBase;
                _baseRenderer.color = Color.white;
                _baseRenderer.transform.localScale = Vector3.one;
                return;
            }

            _baseRenderer.sprite = StandInBaseSprite;
            _baseRenderer.color = StandInBaseColor;
            var rootScale = Mathf.Max(0.0001f, Mathf.Abs(transform.localScale.x));
            _baseRenderer.transform.localScale = Vector3.one * (StandInBaseWorldSize / rootScale);
        }

        // tower_ballista_topdown.png -> tower_ballista_head.png / _base.png (GRAPHICS_ASSET_PROMPTS 120-127).
        private static Sprite LoadPart(TowerData towerData, string part)
        {
            var path = towerData != null ? towerData.SpritePath : null;

            if (string.IsNullOrWhiteSpace(path) || !path.EndsWith("_topdown.png"))
            {
                return null;
            }

            return DebugSpriteFactory.LoadProjectSprite(path.Substring(0, path.Length - "_topdown.png".Length) + "_" + part + ".png");
        }

        // A one-unit plate with a lighter rim, until the bases are delivered.
        private static Sprite StandInBaseSprite
        {
            get
            {
                if (_standInBaseSprite != null)
                {
                    return _standInBaseSprite;
                }

                const int Size = 64;
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };

                for (var y = 0; y < Size; y++)
                {
                    for (var x = 0; x < Size; x++)
                    {
                        var distance = new Vector2(x + 0.5f - Size * 0.5f, y + 0.5f - Size * 0.5f).magnitude / (Size * 0.5f);
                        var alpha = Mathf.Clamp01((1f - distance) * Size * 0.5f);
                        var shade = distance > 0.82f ? 1f : 0.72f;
                        texture.SetPixel(x, y, new Color(shade, shade, shade, alpha));
                    }
                }

                texture.Apply();
                _standInBaseSprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), Size);
                return _standInBaseSprite;
            }
        }

        private Sprite ResolveSprite()
        {
            return ResolveSprite(_towerData);
        }

        // Static so the build browser shows exactly the art the built tower will use.
        public static Sprite ResolveSprite(TowerData towerData)
        {
            if (towerData != null && towerData.Sprite != null)
            {
                return towerData.Sprite;
            }

            if (towerData == null)
            {
                return null;
            }

            // Art by path, from the tower's own data (2026-09-22). A tower without a path keeps
            // the coloured-square fallback in EnsureComponents().
            if (string.IsNullOrWhiteSpace(towerData.SpritePath))
            {
                return null;
            }

            var rect = towerData.SpriteRect;

            return rect.width > 0f && rect.height > 0f
                ? DebugSpriteFactory.LoadProjectSpriteRect(towerData.SpritePath, rect)
                : DebugSpriteFactory.LoadProjectSprite(towerData.SpritePath);
        }
    }
}