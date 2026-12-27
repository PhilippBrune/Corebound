using System;
using System.Collections.Generic;
using Heartforge.Input;
using Heartforge.Gameplay.Cards;
using Heartforge.Gameplay.Economy;
using Heartforge.Gameplay.Waves;
using Heartforge.Gameplay.Weapons;
using Heartforge.MetaProgression;
using Heartforge.SaveSystem;
using Heartforge.UI;
using UnityEngine;

namespace Heartforge.Gameplay.Combat
{
    public sealed class PlayerCombatController : MonoBehaviour, ICombatHitReceiver, IWeaponGrantHandler
    {
        [SerializeField] private PlayerCombatData _combatData;
        [SerializeField] private UnityEngine.Object _inputReaderSource;
        [SerializeField] private CombatProjectile _projectilePrefab;
        [SerializeField] private Transform _projectileParent;
        [SerializeField] private CardService _cardService;
        [SerializeField] private UnityEngine.Object _saveManagerSource;
        [SerializeField] private StatusEffectData[] _statusDefinitions;

        private const string SecondWindRuleKey = "skill_second_wind";
        private const float ExecuteHealthThreshold = 0.3f;

        private readonly PlayerAimResolver _aimResolver = new PlayerAimResolver();
        private readonly WeaponPatternResolver _weaponPatternResolver = new WeaponPatternResolver();
        private readonly WeaponLoadoutRuntime _loadout = new WeaponLoadoutRuntime();
        private readonly List<WeaponBonusEffect> _loadoutEffectBuffer = new List<WeaponBonusEffect>();
        private readonly List<string> _saveIdBuffer = new List<string>(WeaponLoadoutRuntime.Capacity);
        private readonly List<int> _saveTierBuffer = new List<int>(WeaponLoadoutRuntime.Capacity);
        private readonly List<int> _savePriceBuffer = new List<int>(WeaponLoadoutRuntime.Capacity);

        private PlayerCombatRuntime _runtime;
        private ProjectilePool _projectilePool;
        private RunProgressionSnapshot _progression = RunProgressionSnapshot.Empty;
        private WeaponReadinessState _weaponReadinessState = WeaponReadinessState.Unavailable;
        private EconomyService _economyService;
        private WaveManager _waveManager;
        private bool _isLoadingLoadout;
        private bool _openingVolleyPending;
        private float _fireHeldSeconds;
        private float _fireReleasedSeconds;
        private int _weaponFiredFrame = -1;

        public event Action WeaponFired;

        private IInputReader InputReader => _inputReaderSource as IInputReader;

        private ISaveManager SaveManager => SaveManagerResolver.Resolve(_saveManagerSource);

        public float MaxHealth => _runtime != null ? _runtime.MaxHealth : 0f;

        public float CurrentHealthNormalized =>_runtime != null && _runtime.MaxHealth > Mathf.Epsilon ? _runtime.CurrentHealth / _runtime.MaxHealth : 1f;

        public bool IsAlive => _runtime != null && _runtime.IsAlive;

        private PlayerSupportEffects _supportEffects;

        public WeaponLoadoutRuntime Loadout => _loadout;

        // The class this player plays (a co-op guest's own seat's class); null before the run configures it.
        public CharacterData Character => _progression.Character;

        public bool HasPendingWeapon => _loadout != null && _loadout.HasPendingWeapon;

        public bool HoldsWeapon(WeaponData weapon)
        {
            for (var index = 0; weapon != null && _loadout != null && index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var held = _loadout.GetSlot(index).Weapon;

                if (held != null && held.WeaponId == weapon.WeaponId)
                {
                    return true;
                }
            }

            return false;
        }

        // The copies that fire this projectile: the mine cap counts per copy.
        public int CountWeaponsFiring(ProjectileData projectile)
        {
            var count = 0;

            for (var index = 0; _loadout != null && index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var held = _loadout.GetSlot(index).Weapon;
                count += held != null && held.Projectile == projectile ? 1 : 0;
            }

            return count;
        }

        public bool HoldsCritCapableWeapon
        {
            get
            {
                for (var index = 0; _loadout != null && index < WeaponLoadoutRuntime.Capacity; index++)
                {
                    var held = _loadout.GetSlot(index).Weapon;

                    if (held != null && !held.IsStatusWeapon)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        // R1.4: read from the slots' rebuilt modifiers (cards, relics, set bonuses, innate), plus the Catalyst's poison.
        public StatusSourceFlags HeldStatusSources
        {
            get
            {
                var flags = CharacterEffects.ClassPoisonChance > 0f ? StatusSourceFlags.Poison : StatusSourceFlags.None;

                for (var index = 0; _loadout != null && index < WeaponLoadoutRuntime.Capacity; index++)
                {
                    var slot = _loadout.GetSlot(index);
                    flags |= StatusSources.Of(slot.Weapon, slot.Modifiers);
                }

                return flags;
            }
        }

        // The first equipped copy stands in wherever something still asks for "the" weapon (the
        // tutorial, save checkpoints, the HUD's name label).
        public WeaponData ActiveWeapon => ResolvePrimarySlot()?.Weapon;

        public string ActiveWeaponId => ActiveWeapon != null ? ActiveWeapon.WeaponId : string.Empty;

        public string ActiveWeaponName => ActiveWeapon != null ? ActiveWeapon.DisplayName : string.Empty;

        public WeaponModifierState WeaponModifierState => ResolvePrimarySlot()?.Modifiers ?? _emptyModifierState;

        private readonly WeaponModifierState _emptyModifierState = new WeaponModifierState();

        public WeaponReadinessState WeaponReadinessState => _weaponReadinessState;

        public float FireCooldownNormalized => ResolvePrimarySlot()?.CooldownNormalized ?? 0f;

        // For the reticle's magazine arc: how full the primary weapon's magazine is, and how far
        // through a reload it is (0 when not reloading).
        public float PrimaryAmmoNormalized => ResolvePrimarySlot()?.AmmoNormalized ?? 1f;

        public float PrimaryReloadProgress
        {
            get
            {
                var slot = ResolvePrimarySlot();
                return slot != null && slot.IsReloading ? 1f - slot.ReloadNormalized : 0f;
            }
        }

        public bool IsPrimaryReloading => ResolvePrimarySlot()?.IsReloading ?? false;

        public int ProjectileBudget => (_combatData != null ? _combatData.ProjectileBudget : 60)
            + (_loadout.IsArsenalActive && _combatData != null ? _combatData.ArsenalProjectileBudgetBonus : 0);

        public int LiveProjectileCount => CombatProjectile.ActivePlayerProjectileCount;

        public float MovementSpeedMultiplier => (_runtime != null ? _runtime.MovementSpeedMultiplier : 1f)
            * (_progression.Character != null ? _progression.Character.MoveSpeedMultiplier : 1f)
            * (_cardService != null ? _cardService.PlayerMovementSpeedMultiplier : 1f)
            * _progression.Skills[SkillEffectTarget.PlayerMoveSpeedMultiplier]
            * (1f + LastStandBonus * Heartforge.Gameplay.Coop.CoopRules.LastStandSpeedShare)
            * (1f + (InCoop ? Heartforge.Gameplay.Coop.TeamCardDriver.BannerBonusFor(this) : 0f));

        // This player's hand - their own in co-op (COOP_CARDS C3), the scene's in a solo run.
        public CardService Cards => _cardService;

        // ---- Team cards (COOP_CARDS_2026-11-23 section 3) --------------------------------------------
        private bool InCoop => Heartforge.Gameplay.Coop.TeamPlay.Active && _cardService != null;

        // Last Stand: while this player is the only one standing.
        private float LastStandBonus => InCoop && IsAlive && Heartforge.Gameplay.Coop.CoopPlayers.LivingCount == 1
            ? _cardService.Total(CardEffectTarget.TeamLastStand)
            : 0f;

        // Linked Barrels, Last Stand, Buddy System, the Rally Banner and Lockstep join the damage pool.
        private float WeaponDamageWithTeam => (_cardService != null ? _cardService.WeaponDamageMultiplier : 1f)
            + (InCoop ? _cardService.Total(CardEffectTarget.TeamLinkedBarrels)
                * Heartforge.Gameplay.Coop.CoopPlayers.LivingTeammatesWithin(this, Heartforge.Gameplay.Coop.CoopRules.TeamCardRadius) : 0f)
            + LastStandBonus
            + (InCoop && Heartforge.Gameplay.Coop.CoopPlayers.LivingTeammatesWithin(this, Heartforge.Gameplay.Coop.CoopRules.BuddyRadius) > 0 ? _cardService.Total(CardEffectTarget.TeamBuddySystem) : 0f)
            + (InCoop ? Heartforge.Gameplay.Coop.TeamCardDriver.BannerBonusFor(this) : 0f)
            + (InCoop && Heartforge.Gameplay.Coop.CoopPlayers.LockstepActive ? CardService.TeamSum(CardEffectTarget.TeamLockstep) : 0f);

        // Rally: everyone fires faster for a while after a revive - every copy in the team counts.
        // Overwatch: this player fires faster while a teammate is down.
        private float FireIntervalWithTeam => (_cardService != null ? _cardService.WeaponFireIntervalMultiplier : 1f)
            / (InCoop && Time.time < Heartforge.Gameplay.Coop.CoopPlayers.RallyUntil ? 1f + CardService.TeamSum(CardEffectTarget.TeamRally) : 1f)
            / (InCoop && Heartforge.Gameplay.Coop.CoopPlayers.AnyDown ? 1f + _cardService.Total(CardEffectTarget.TeamOverwatch) : 1f);

        // Pack Tactics: one more pierce for every living teammate.
        private int TeamPierce => InCoop
            ? Mathf.RoundToInt(_cardService.Total(CardEffectTarget.TeamPackTactics) * Heartforge.Gameplay.Coop.CoopPlayers.LivingTeammatesWithin(this, float.MaxValue))
            : 0;


        // The direction of this player's last volley - Echo Fire and Convergence copy it.
        public Vector2 AimDirection { get; private set; } = Vector2.up;

        private float _teamShield;
        private float _teamShieldUntil;

        // Supply Drop: a shield that takes damage first, for a while.
        public void AddTeamShield(float amount, float seconds)
        {
            _teamShield = Mathf.Max(_teamShield, amount);
            _teamShieldUntil = Time.time + seconds;
        }

        public void GrantInvulnerability(float seconds) => _runtime?.GrantInvulnerability(seconds);

        // One Heart: every player shows the shared pool's share.
        public void SetHealthNormalized(float share)
        {
            if (_runtime != null && _runtime.IsAlive)
            {
                _runtime.SetHealthShare(Mathf.Clamp(share, 0.001f, 1f));
            }
        }

        // Swap Step: both bodies move at once.
        public void Teleport(Vector3 position)
        {
            var body = GetComponent<Rigidbody2D>();

            if (body != null)
            {
                body.position = position;
            }

            transform.position = position;
        }

        // Echo Fire / Convergence: one copy of this player's first weapon's shot from another place.
        public void FireCopy(Vector2 from, Vector2 direction)
        {
            for (var index = 0; _loadout != null && index < Heartforge.Gameplay.Weapons.WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _loadout.GetSlot(index);

                if (slot == null || slot.IsEmpty || CombatProjectile.ActivePlayerProjectileCount >= ProjectileBudget)
                {
                    continue;
                }

                var weapon = slot.Weapon;
                var modifiers = slot.Modifiers;
                var damageMultiplier = ResolveDamageMultiplier(weapon, slot.Tier, modifiers, index);
                var context = CreateDamageContext(weapon, modifiers, from, direction, damageMultiplier, false, index);
                var projectile = _projectilePool.Get(_projectilePrefab);
                projectile.Launch(gameObject, weapon.Projectile, from, direction, context, modifiers.ProjectileSpeedMultiplier, modifiers.AdditionalPierce, modifiers.ExplodeOnExpire, modifiers.ExplodeOnImpact);
                return;
            }
        }

        // Supply Drop's shield, Guardian Angel and One Heart. True when the hit is spent here.
        private bool TryTeamDefence(ref DamageContext damageContext)
        {
            var invulnerability = _combatData.CombatBalance != null ? _combatData.CombatBalance.PlayerInvulnerabilitySeconds : 0.35f;

            if (_teamShield > 0f && Time.time < _teamShieldUntil)
            {
                var absorbed = Mathf.Min(_teamShield, damageContext.Amount);
                _teamShield -= absorbed;

                if (absorbed >= damageContext.Amount)
                {
                    _runtime.GrantInvulnerability(invulnerability);
                    return true;
                }

                damageContext = damageContext.WithAmount(damageContext.Amount - absorbed);
            }

            if (damageContext.Amount >= _runtime.CurrentHealth)
            {
                var guardian = Heartforge.Gameplay.Coop.CoopPlayers.GuardianFor(this, Heartforge.Gameplay.Coop.CoopRules.GuardianRadius, out var share);

                if (guardian != null)
                {
                    Heartforge.Gameplay.Coop.CoopPlayers.GuardiansUsed.Add(guardian);
                    guardian.TakeSharedDamage(damageContext.Amount * share);
                    _runtime.GrantInvulnerability(invulnerability);
                    NotificationPresenter.Show(LocalizationService.Resolve("Guardian Angel!", "Schutzengel!"));
                    return true;
                }

                // Online (0.2.9): a friend's Guardian Angel; their copy takes the share.
                var friend = Heartforge.Gameplay.Coop.CoopPlayers.FriendGuardianFor(this, Heartforge.Gameplay.Coop.CoopRules.GuardianRadius, out var friendShare);

                if (friend != null)
                {
                    Heartforge.Gameplay.Coop.CoopPlayers.MarkFriendGuardianUsed(friend.OwnerClientId);
                    Heartforge.Gameplay.Coop.Online.NetAvatar.SendTeamEffect(friend.OwnerClientId, Heartforge.Gameplay.Coop.Online.NetAvatar.TeamEffect.Hurt, damageContext.Amount * friendShare);
                    _runtime.GrantInvulnerability(invulnerability);
                    NotificationPresenter.Show(LocalizationService.Resolve("Guardian Angel!", "Schutzengel!"));
                    return true;
                }
            }

            var driver = Heartforge.Gameplay.Coop.TeamCardDriver.Instance;

            if (driver != null && driver.TryAbsorbOneHeart(damageContext.Amount))
            {
                _runtime.GrantInvulnerability(invulnerability);
                return true;
            }

            return false;
        }

        // Shared Plating: a teammate's share of a hit, taken without the invulnerability window.
        public void TakeSharedDamage(float amount)
        {
            if (_runtime == null || !_runtime.IsAlive || amount <= 0f)
            {
                return;
            }

            LoseHealth(amount, DamageKind.Direct);
        }

        // One Heart: the pool is empty, everyone falls.
        public void FallWithTeam()
        {
            if (_runtime != null && _runtime.IsAlive)
            {
                LoseOwnHealth(MaxHealth * 10f, DamageKind.Direct);
            }
        }

        // Every loss that is not a hit (a teammate's share, a status tick). Under One Heart it comes out of the
        // team's pool like the hits do; it used to lower this player alone.
        private void LoseHealth(float amount, DamageKind kind)
        {
            var driver = Heartforge.Gameplay.Coop.TeamCardDriver.Instance;

            if (driver == null || !driver.TryAbsorbOneHeart(amount))
            {
                LoseOwnHealth(amount, kind);
            }
            else if (_runtime.IsAlive)
            {
                CombatEvents.RaiseDamageTaken(new DamageEventArgs(gameObject, gameObject,
                    new DamageContext(DamageSourceType.Enemy, kind, amount, transform.position, Vector2.zero, null), _runtime.CurrentHealth));
            }
        }

        private void LoseOwnHealth(float amount, DamageKind kind)
        {
            var remainingHealth = _runtime.ApplyStatusTickDamage(amount);
            var damageContext = new DamageContext(DamageSourceType.Enemy, kind, amount, transform.position, Vector2.zero, null);

            if (remainingHealth <= 0f && TryTriggerSecondWind())
            {
                remainingHealth = _runtime.CurrentHealth;
            }

            CombatEvents.RaiseDamageTaken(new DamageEventArgs(gameObject, gameObject, damageContext, remainingHealth));

            if (remainingHealth <= 0f)
            {
                CombatEvents.RaiseCombatantDied(new DeathEventArgs(gameObject, damageContext));
            }
        }

        // ---- Co-op (Specs/Coop.md, step 1) ----------------------------------------
        // The seat of a guest player; null for P1, who is Primary - the player every single-player
        // system (HUD, run save, the class signature, the loadout panel) still means.
        private Heartforge.Gameplay.Coop.CoopSession.Seat _seat;

        public static PlayerCombatController Primary { get; private set; }

        public bool IsGuest => _seat != null;

        public Heartforge.Gameplay.Coop.CoopSession.Seat Seat => _seat;

        // This player's permanent Upgrades (a local guest's own profile), for the status upgrades on its hits.
        public UpgradeSnapshot Upgrades => _progression.Upgrades;

        public static PlayerCombatController FindPrimary()
        {
            return Primary != null ? Primary : FindFirstObjectByType<PlayerCombatController>();
        }

        public void CopyConfigFrom(PlayerCombatController source)
        {
            _combatData = source._combatData;
            _projectilePrefab = source._projectilePrefab;
            _projectileParent = source._projectileParent;
            _cardService = source._cardService;
            _saveManagerSource = source._saveManagerSource;
            _statusDefinitions = source._statusDefinitions;
        }

        private void Awake()
        {
            _seat = Heartforge.Gameplay.Coop.CoopSession.SpawningGuest;

            if (_seat != null)
            {
                _inputReaderSource = _seat.Reader;

                // A guest plays with their own hand (COOP_CARDS C3), added by CoopDirector.
                var ownHand = GetComponent<CardService>();

                if (ownHand != null)
                {
                    _cardService = ownHand;
                }
            }
            else
            {
                Primary = this;
            }

            var definition = _combatData != null ? _combatData.MetaProgressionDefinitionData : null;
            // A local guest with a profile of their own plays from its unlocks and skill trees.
            _progression = _seat != null
                ? RunProgressionSnapshot.CaptureFor((ISaveManager)_seat.Save ?? SaveManager, definition, _seat.ClassId)
                : RunProgressionSnapshot.Capture(SaveManager, definition);

            // The class this run is played as (CHARACTER_CLASSES_2026-09-30). Configured before the
            // loadout loads, because the Vanguard's signature changes how Set Bonus tiers resolve.
            // shortcut: CharacterEffects is one static, so only P1's class signature runs in co-op;
            // per-player signatures are step 3 of the co-op build order.
            if (_seat == null)
            {
                CharacterEffects.ConfigureRun(_progression.Character, _progression.Skills);
            }
            var maxHealth = (_combatData != null ? _combatData.MaxHealth : 8f) * Mathf.Max(0.1f, _progression.Skills[SkillEffectTarget.PlayerMaxHealthMultiplier])
                * (_progression.Character != null ? _progression.Character.MaxHealthMultiplier : 1f);
            _runtime = new PlayerCombatRuntime(maxHealth);
            _projectilePool = new ProjectilePool(_projectileParent);

            if (_seat == null)
            {
                RestoreRuntimeStateFromSave();
            }

            LoadLoadout();
            _loadout.Changed += OnLoadoutChanged;

            // Every player's weapon cards land in their own loadout (COOP_CARDS C4).
            if (_cardService != null)
            {
                _cardService.WeaponGrantHandler = this;
            }

            RefreshSlotModifierStates();
            RefreshWeaponReadinessState();

            // Every player's own loadout panel (0.4.1 C3: a guest's too, on its own reader); the signature is P1's.
            if (GetComponent<Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter>() == null)
            {
                gameObject.AddComponent<Heartforge.UI.Gameplay.WeaponLoadoutPanelPresenter>().Bind(this);
            }

            // Attached the same way the loadout panel is, so the reticle exists wherever a player
            // does without needing a scene edit per scene. A guest's reticle reads its seat (E1) and
            // leaves the OS cursor to P1.
            if (GetComponent<Heartforge.UI.Gameplay.AimReticlePresenter>() == null)
            {
                gameObject.AddComponent<Heartforge.UI.Gameplay.AimReticlePresenter>();
            }

            _supportEffects = gameObject.GetOrAdd<PlayerSupportEffects>();
            _supportEffects.Bind(this, _cardService);
            gameObject.GetOrAdd<WeaponOrbitView>().Bind(this);

            if (_seat == null)
            {
                gameObject.GetOrAdd<CharacterSignatureRuntime>().Bind(this, InputReader);
            }

            var body = GetComponent<Heartforge.Gameplay.Player.PlayerController>();

            if (body != null)
            {
                body.ApplyCharacterLook(_progression.Character);
            }
        }

        private void OnEnable()
        {
            WaveEvents.WaveStarted += OnWaveStarted;
            Heartforge.Gameplay.Coop.CoopPlayers.Register(this);
        }

        private void OnDisable()
        {
            WaveEvents.WaveStarted -= OnWaveStarted;
            Heartforge.Gameplay.Coop.CoopPlayers.Unregister(this);
        }

        private void OnDestroy()
        {
            _loadout.Changed -= OnLoadoutChanged;

            if (Primary == this)
            {
                Primary = null;
            }

            if (_cardService != null && ReferenceEquals(_cardService.WeaponGrantHandler, this))
            {
                _cardService.WeaponGrantHandler = null;
            }
        }

        private void Update()
        {
            if (_runtime == null || _combatData == null)
            {
                return;
            }

            var deltaTime = Time.deltaTime;
            _runtime.Tick(deltaTime);

            // A class card that changes the Vanguard's Set Bonus counting re-resolves the tiers.
            if (_characterEffectsVersion != CharacterEffects.Version)
            {
                _characterEffectsVersion = CharacterEffects.Version;
                _loadout.NotifyTierChanged();
            }
            TickTimedFireIntervalBuff(deltaTime);
            UpdateAimFacing();
            RefreshSlotModifierStates();

            if (ApplyStatusTick(deltaTime))
            {
                RefreshWeaponReadinessState();
                return;
            }

            var isFireHeld = InputReader != null && InputReader.IsPrimaryFireHeld && _runtime.IsAlive;

            if (isFireHeld)
            {
                _fireHeldSeconds += deltaTime;
                _fireReleasedSeconds = 0f;
            }
            else
            {
                // Beam Perfected's ramp resets on release (Weapons.md).
                _fireHeldSeconds = 0f;
                _fireReleasedSeconds += deltaTime;
            }

            for (var index = 0; index < _loadout.UnlockedSlotCount; index++)
            {
                TickSlot(_loadout.GetSlot(index), isFireHeld, deltaTime);
            }

            RefreshWeaponReadinessState();
        }

        // Cooldown, reload and firing for one copy. There is no selected weapon and no switch
        // input: every copy fires whenever the trigger is held and it is ready (Weapons.md).
        private void TickSlot(WeaponSlotRuntime slot, bool isFireHeld, float deltaTime)
        {
            if (slot == null || slot.IsEmpty)
            {
                return;
            }

            var weapon = slot.Weapon;
            var pattern = weapon.AttackPattern;
            slot.MagazineSize = ResolveMagazineSize(slot);

            if (slot.Ammo > slot.MagazineSize)
            {
                slot.Ammo = slot.MagazineSize;
            }

            slot.Cooldown = Mathf.Max(0f, slot.Cooldown - deltaTime);

            if (slot.IsReloading)
            {
                slot.ReloadTimer = Mathf.Max(0f, slot.ReloadTimer - deltaTime);

                if (!slot.IsReloading)
                {
                    slot.Ammo = slot.MagazineSize;
                }

                return;
            }

            // Releasing the trigger tops a partial magazine up after the reload delay, so a player
            // who fights in bursts is rarely caught empty - the reload punishes holding forever,
            // not stopping to aim.
            if (!isFireHeld && slot.HasMagazine && slot.Ammo < slot.MagazineSize && _fireReleasedSeconds >= _combatData.IdleReloadDelaySeconds)
            {
                BeginReload(slot, weapon);
                return;
            }

            if (!isFireHeld || slot.Cooldown > 0f || (slot.HasMagazine && slot.Ammo <= 0) || !_runtime.IsAlive)
            {
                return;
            }

            if (FireVolley(slot))
            {
                if (slot.HasMagazine)
                {
                    slot.Ammo--;

                    if (slot.Ammo <= 0)
                    {
                        BeginReload(slot, weapon);
                    }
                }

                var interval = ResolveFireInterval(slot);
                slot.Cooldown = interval;
                slot.LastFireInterval = interval;
            }
        }

        private void BeginReload(WeaponSlotRuntime slot, WeaponData weapon)
        {
            var reload = ResolveReloadSeconds(slot);
            slot.ReloadDuration = reload;
            slot.ReloadTimer = reload;
        }

        // Extra mines of one throw land 18° apart, about 1.25 m at 4 m; the 9° of ordinary extra shots put them side by side.
        private const float ThrownSpreadFactor = 2f;

        private bool FireVolley(WeaponSlotRuntime slot)
        {
            var weapon = slot.Weapon;

            if (_projectilePrefab == null || weapon.Projectile == null || weapon.DamageProfile == null)
            {
                return false;
            }

            var budget = ProjectileBudget;

            // Projectile budget (Weapons.md readability rule 3): the shot that would exceed
            // the cap is skipped; nobody else's projectile is despawned to make room.
            if (CombatProjectile.ActivePlayerProjectileCount >= budget)
            {
                return false;
            }

            var inputReader = InputReader;
            var origin = (Vector2)transform.position;
            var direction = _aimResolver.ResolveAimDirection(
                inputReader != null ? inputReader.Move : Vector2.zero,
                inputReader != null ? inputReader.Aim : Vector2.zero,
                origin,
                inputReader != null && inputReader.IsUsingGamepad,
                _combatData.CombatBalance,
                weapon.AimAssistProfile,
                weapon.Projectile.Speed * slot.Modifiers.ProjectileSpeedMultiplier * _progression.Skills[SkillEffectTarget.ProjectileSpeedMultiplier]);
            var pattern = weapon.AttackPattern;
            var spawnDistance = pattern != null ? pattern.ProjectileSpawnDistance : 0.5f;
            var modifiers = slot.Modifiers;
            var upgrades = _progression.Upgrades;
            var skills = _progression.Skills;

            slot.VolleyCount++;
            AimDirection = direction;

            // Rolled once per volley, not per projectile, so a Spread crit reads as a build paying
            // off rather than a pellet lottery.
            // A status weapon never crits (U4); the opening-volley crit waits for a weapon that can.
            var criticalChance = ResolveCritChance(weapon, modifiers);
            var isCritical = !weapon.IsStatusWeapon && (UnityEngine.Random.value < criticalChance
                || (modifiers.CriticalEveryNthShot > 0 && slot.VolleyCount % modifiers.CriticalEveryNthShot == 0)
                || _openingVolleyPending);
            _openingVolleyPending &= weapon.IsStatusWeapon;

            var criticalMultiplier = modifiers.CriticalDamageMultiplier
                * skills[SkillEffectTarget.CriticalDamageMultiplier]
                * upgrades.GetIncreaseMultiplier(weapon.WeaponId, UpgradableStat.CriticalDamage);

            // STATUS_BALANCE B: a second roll that counts only on a frozen target.
            var frozenCritMultiplier = !isCritical && UnityEngine.Random.value < criticalChance ? criticalMultiplier : 0f;

            // base -> tier -> permanent upgrade -> skill tree -> set bonuses and cards (the latter
            // two live together in the slot's WeaponModifierState) - Progression.md's stated order.
            var damageMultiplier = ResolveDamageMultiplier(weapon, slot.Tier, modifiers, _loadout.IndexOf(slot))
                * modifiers.HeldDamageRampFactor(_fireHeldSeconds)
                * (isCritical ? criticalMultiplier : 1f)
                * (modifiers.DoubleDamageEveryNthShot > 0 && slot.VolleyCount % modifiers.DoubleDamageEveryNthShot == 0 ? 2f : 1f);
            var projectileSpeedMultiplier = modifiers.ProjectileSpeedMultiplier * skills[SkillEffectTarget.ProjectileSpeedMultiplier];
            var spreadMultiplier = modifiers.SpreadAngleMultiplier * upgrades.GetReductionMultiplier(weapon.WeaponId, UpgradableStat.Accuracy);
            var thrown = weapon.Projectile.ThrowDistance > 0f;
            spreadMultiplier *= thrown ? ThrownSpreadFactor : 1f;
            var shotIndex = 0;
            var slotIndex = _loadout.IndexOf(slot);
            var fullRing = modifiers.FiresFullRing(slot.VolleyCount);

            if (fullRing)
            {
                CombatVfxSpawner.SpawnNovaRing(transform.position);
#if UNITY_EDITOR
                slot.DebugRingVolleys++;
#endif
            }

            _weaponPatternResolver.ForEachShot(direction, pattern, modifiers.AdditionalProjectiles, spreadMultiplier, fullRing, (shotDirection, lateralOffset) =>
            {
                if (CombatProjectile.ActivePlayerProjectileCount >= budget)
                {
                    return;
                }

                var spawnPosition = origin + shotDirection * spawnDistance + new Vector2(-shotDirection.y, shotDirection.x) * lateralOffset;
                var damageContext = CreateDamageContext(weapon, modifiers, spawnPosition, shotDirection, damageMultiplier, isCritical, slotIndex, frozenCritMultiplier);
                var projectile = _projectilePool.Get(_projectilePrefab);
                // Custodian: tethered to the Core, every shot pierces one more enemy.
                var pierce = modifiers.AdditionalPierce + (CharacterEffects.IsTethered ? 1 : 0) + TeamPierce;
                projectile.Launch(gameObject, weapon.Projectile, spawnPosition, shotDirection, damageContext, projectileSpeedMultiplier, pierce, modifiers.ExplodeOnExpire, modifiers.ExplodeOnImpact);

                WeaponEvents.RaiseProjectileSpawned(new ProjectileSpawnedEventArgs(gameObject, weapon, spawnPosition, shotDirection, damageContext.Amount, shotIndex, isCritical));
                shotIndex++;
            }, !thrown);

            if (shotIndex == 0)
            {
                return false;
            }

            // The tutorial listens for "the player fired" - once per frame, not once per copy.
            if (_weaponFiredFrame != Time.frameCount)
            {
                _weaponFiredFrame = Time.frameCount;
                WeaponFired?.Invoke();
            }

            WeaponEvents.RaiseWeaponFired(new WeaponFiredEventArgs(gameObject, weapon, origin, direction, shotIndex, isCritical));
            return true;
        }

        // A short, run-scoped fire-rate buff granted by an arena objective (D1 option 3, owner
        // 2026-09-25). Deliberately not a card, a skill or a weapon modifier: all three are
        // permanent for the run and are saved, while this must be gone when it runs out and must
        // not survive a checkpoint. Kept here rather than in a static so it dies with the player
        // object and cannot leak across runs or a domain reload.
        private float _timedFireIntervalMultiplier = 1f;
        private float _timedFireIntervalRemaining;

        public float TimedFireIntervalRemainingSeconds => _timedFireIntervalRemaining;

        // A stronger buff replaces a weaker one and refreshes the clock; a weaker one only extends
        // the clock. Stacking multiplicatively would let two caches in quick succession trivialise
        // a wave.
        public void ApplyTimedFireIntervalBuff(float fireIntervalMultiplier, float durationSeconds)
        {
            if (durationSeconds <= 0f || fireIntervalMultiplier >= 1f)
            {
                return;
            }

            _timedFireIntervalMultiplier = Mathf.Min(_timedFireIntervalMultiplier, Mathf.Max(0.1f, fireIntervalMultiplier));
            _timedFireIntervalRemaining = Mathf.Max(_timedFireIntervalRemaining, durationSeconds);
        }

        private void TickTimedFireIntervalBuff(float deltaTime)
        {
            if (_timedFireIntervalRemaining <= 0f)
            {
                return;
            }

            _timedFireIntervalRemaining -= deltaTime;

            if (_timedFireIntervalRemaining <= 0f)
            {
                _timedFireIntervalRemaining = 0f;
                _timedFireIntervalMultiplier = 1f;
            }
        }

        private float ResolveFireInterval(WeaponSlotRuntime slot)
        {
            return ResolveFireInterval(slot.Weapon, slot.Tier, slot.Modifiers);
        }

        // withTimedBuff false: the arena objective's short fire-rate buff is a moment, not the weapon -
        // the loadout panel's numbers leave it out (WeaponStatSheet).
        private float ResolveFireInterval(WeaponData weapon, int tier, WeaponModifierState modifiers, bool withTimedBuff = true)
        {
            var baseInterval = weapon.AttackPattern != null ? weapon.AttackPattern.FireIntervalSeconds : 0.2f;
            return Mathf.Max(0.03f, baseInterval
                * WeaponTierRules.FireIntervalMultiplier(tier)
                * _progression.Upgrades.GetReductionMultiplier(weapon.WeaponId, UpgradableStat.FireSpeed)
                * _progression.Skills[SkillEffectTarget.WeaponFireIntervalMultiplier]
                * (withTimedBuff ? _timedFireIntervalMultiplier : 1f)
                * modifiers.FireIntervalMultiplier);
        }

        private int ResolveMagazineSize(WeaponSlotRuntime slot)
        {
            return ResolveMagazineSize(slot.Weapon, slot.Modifiers);
        }

        private int ResolveMagazineSize(WeaponData weapon, WeaponModifierState modifiers)
        {
            var baseSize = weapon.AttackPattern != null ? weapon.AttackPattern.MagazineSize : 0;

            if (baseSize <= 0)
            {
                return 0;
            }

            return Mathf.Max(1, baseSize
                + Mathf.RoundToInt(_progression.Upgrades.Get(weapon.WeaponId, UpgradableStat.Magazine))
                + Mathf.RoundToInt(_progression.Skills[SkillEffectTarget.MagazineSize])
                + modifiers.MagazineBonus);
        }

        private float ResolveReloadSeconds(WeaponSlotRuntime slot)
        {
            return ResolveReloadSeconds(slot.Weapon, slot.Modifiers);
        }

        private float ResolveReloadSeconds(WeaponData weapon, WeaponModifierState modifiers)
        {
            var baseSeconds = weapon.AttackPattern != null ? weapon.AttackPattern.ReloadSeconds : 1f;
            return Mathf.Max(0.1f, baseSeconds
                * _progression.Upgrades.GetReductionMultiplier(weapon.WeaponId, UpgradableStat.ReloadSpeed)
                * _progression.Skills[SkillEffectTarget.ReloadTimeMultiplier]
                * modifiers.ReloadTimeMultiplier);
        }

        // Playtest 2026-11-17 (Q12): tier x (1 + every "+X % damage" added up) - permanent upgrade,
        // skill tree, cards, relics, set bonuses (the last three in the copy's WeaponModifierState)
        // and the class. Crit, mark and execute stay their own factors, applied at the hit.
        // slotIndex: the copy's slot, for the Endless market's Temper (-1 where none applies).
        private float ResolveDamageMultiplier(WeaponData weapon, int tier, WeaponModifierState modifiers, int slotIndex = -1)
        {
            var pool = modifiers.DamageMultiplier
                + (_progression.Upgrades.GetIncreaseMultiplier(weapon.WeaponId, UpgradableStat.Damage) - 1f)
                + (_progression.Skills[SkillEffectTarget.WeaponDamageMultiplier] - 1f)
                + ClassDamageBonus;
            return WeaponTierRules.DamageMultiplier(tier) * Mathf.Max(MinDamagePool, pool)
                * Heartforge.Gameplay.Waves.EndlessMarket.TemperMultiplier(slotIndex, weapon.WeaponId, tier);
        }

        // Penalty cards can push the pool below x1; never to nothing.
        private const float MinDamagePool = 0.1f;

        // WEAPON_MENU_2026-10-22 P2-1: one copy at its own tier or another, for the loadout panel.
        public WeaponStatSheet DescribeSlot(int slotIndex, int tier)
        {
            var slot = _loadout.GetSlot(slotIndex);
            return slot == null || slot.IsEmpty ? default : Describe(slot.Weapon, tier, slot.Modifiers, slotIndex);
        }

        // The weapon waiting for a slot, with the modifiers its copy would get once placed in
        // `slotIndex`: today's cards, and the set tiers and Arsenal of the loadout after the swap.
        public WeaponStatSheet DescribePendingWeapon(int tier, int slotIndex)
        {
            var weapon = _loadout.PendingWeapon;

            if (weapon == null)
            {
                return default;
            }

            _loadout.CollectLoadoutEffectsIfReplaced(slotIndex, weapon, weapon.WeaponId, _loadoutEffectBuffer);

            if (weapon.InnateEffects != null)
            {
                _loadoutEffectBuffer.AddRange(weapon.InnateEffects);
            }

            _previewModifiers.Rebuild(
                weapon.WeaponId,
                WeaponDamageWithTeam,
                FireIntervalWithTeam,
                _cardService != null ? _cardService.ProjectileSpeedMultiplier : 1f,
                _cardService != null ? _cardService.WeaponModifiers : null,
                _loadoutEffectBuffer,
                weapon.IsStatusWeapon);
            return Describe(weapon, tier, _previewModifiers);
        }

        private readonly WeaponModifierState _previewModifiers = new WeaponModifierState();

        private WeaponStatSheet Describe(WeaponData weapon, int tier, WeaponModifierState modifiers, int slotIndex = -1)
        {
            var pattern = weapon.AttackPattern;
            var projectile = weapon.Projectile;
            var profile = weapon.DamageProfile;
            var skills = _progression.Skills;
            var projectiles = (pattern != null ? pattern.ProjectileCount : 1) + modifiers.AdditionalProjectiles;
            var speed = (projectile != null ? projectile.Speed : 0f) * modifiers.ProjectileSpeedMultiplier * skills[SkillEffectTarget.ProjectileSpeedMultiplier];
            StatusEffectType? status = profile != null && profile.ApplyStatusEffect ? profile.StatusEffectType
                : modifiers.SlowOnHit ? StatusEffectType.Freeze : (StatusEffectType?)null;

            return new WeaponStatSheet(
                (profile != null ? profile.BaseDamage : 1f) * ResolveDamageMultiplier(weapon, tier, modifiers, slotIndex),
                modifiers.FullRing ? Mathf.Max(6, projectiles) : projectiles,
                ResolveFireInterval(weapon, tier, modifiers, false),
                ResolveMagazineSize(weapon, modifiers),
                ResolveReloadSeconds(weapon, modifiers),
                (projectile != null ? projectile.PierceCount : 0) + modifiers.AdditionalPierce + (CharacterEffects.IsTethered ? 1 : 0),
                projectile != null ? projectile.ReachAt(speed) : 0f,
                ResolveCritChance(weapon, modifiers),
                status,
                _progression.Upgrades.Get(weapon.WeaponId, UpgradableStat.StatusPower),
                _progression.Upgrades.Get(weapon.WeaponId, UpgradableStat.StatusDuration));
        }

        // Cards, skill tree and Upgrades; 0 on a status weapon (PLAYTEST_2026-12-22 U4).
        private float ResolveCritChance(WeaponData weapon, WeaponModifierState modifiers)
        {
            return weapon.IsStatusWeapon ? 0f : Mathf.Clamp01(modifiers.CriticalChance
                + _progression.Skills[SkillEffectTarget.CriticalChance]
                + _progression.Upgrades.Get(weapon.WeaponId, UpgradableStat.CriticalChance));
        }

        // Rebuilt every frame rather than on CardService.StateChanged: a pull model has no
        // subscribe-order problem when the Player spawns before CardService finishes loading its
        // save, and with a handful of modifiers per copy this neither allocates nor measurably costs.
        private void RefreshSlotModifierStates()
        {
            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _loadout.GetSlot(index);

                if (slot.IsEmpty)
                {
                    continue;
                }

                _loadout.CollectLoadoutEffects(slot.Weapon.WeaponId, _loadoutEffectBuffer);

                if (slot.Weapon.InnateEffects != null)
                {
                    _loadoutEffectBuffer.AddRange(slot.Weapon.InnateEffects);
                }
                var changed = slot.Modifiers.Rebuild(
                    slot.Weapon.WeaponId,
                    WeaponDamageWithTeam,
                    FireIntervalWithTeam,
                    _cardService != null ? _cardService.ProjectileSpeedMultiplier : 1f,
                    _cardService != null ? _cardService.WeaponModifiers : null,
                    _loadoutEffectBuffer,
                    slot.Weapon.IsStatusWeapon);

                if (changed)
                {
                    WeaponEvents.RaiseWeaponModified(new WeaponModifiedEventArgs(slot.Weapon, slot.Modifiers));
                }
            }
        }

        private DamageContext CreateDamageContext(WeaponData weapon, WeaponModifierState modifiers, Vector2 hitPoint, Vector2 direction, float damageMultiplier, bool isCritical, int slotIndex, float frozenCritMultiplier = 0f)
        {
            StatusEffectType? statusEffect = null;
            var profile = weapon.DamageProfile;
            var ownStatus = profile != null && profile.ApplyStatusEffect && modifiers.RollStatusEffect();

            if (ownStatus)
            {
                statusEffect = profile.StatusEffectType;
            }
            else if (modifiers.SlowOnHit || (modifiers.FreezeChance > 0f && UnityEngine.Random.value < modifiers.FreezeChance))
            {
                // Beam Synchronised: "a short slow on hit" is the Freeze status. Brittle Frost rolls it.
                statusEffect = StatusEffectType.Freeze;
            }

            // NEW_CARD_MECHANICS: rolled per projectile, which is the closest thing to "per hit"
            // that is known when the shot leaves the barrel. The receiver applies them on impact.
            var hitEffects = CombatHitEffects.None;

            // The Catalyst poisons from the start (its class chance adds to the cards').
            var poisonChance = modifiers.PoisonChance + CharacterEffects.ClassPoisonChance;

            if (poisonChance > 0f && UnityEngine.Random.value < poisonChance)
            {
                hitEffects |= CombatHitEffects.Poison;
            }

            if (modifiers.ShockChance > 0f && UnityEngine.Random.value < modifiers.ShockChance)
            {
                hitEffects |= CombatHitEffects.Shock;
            }

            if (modifiers.BleedChance > 0f && UnityEngine.Random.value < modifiers.BleedChance)
            {
                hitEffects |= CombatHitEffects.Bleed;
            }

            if (modifiers.BurnChance > 0f && UnityEngine.Random.value < modifiers.BurnChance)
            {
                hitEffects |= CombatHitEffects.Burn;
            }

            if (modifiers.VulnerableOnHit)
            {
                hitEffects |= CombatHitEffects.Vulnerable;
            }

            if (weapon.IsStatusWeapon)
            {
                hitEffects |= RollCritEffects(weapon, modifiers, ownStatus, hitEffects);
            }

            return new DamageContext(
                DamageSourceType.Player,
                profile != null ? profile.DamageKind : DamageKind.Direct,
                (profile != null ? profile.BaseDamage : 1f) * damageMultiplier,
                hitPoint,
                direction,
                statusEffect,
                isCritical,
                weapon.WeaponId,
                hitEffects,
                slotIndex,
                frozenCritMultiplier,
                0,
                _seat != null ? _seat.Index : 0,
                modifiers.ShockDamageMultiplier);
        }

        // 0.4.4 G16: what a crit would set off, a status weapon sets off with its own status - the same roll, capped at
        // CritEffectMaxChance of the hits. A miss rolls once more for a frozen target, like the frozen crit.
        private static CombatHitEffects RollCritEffects(WeaponData weapon, WeaponModifierState modifiers, bool ownStatus, CombatHitEffects rolled)
        {
            var chance = modifiers.StatusEffectChance;

            switch (weapon.InnateStatus)
            {
                case WeaponModifierTarget.BleedChance:
                    chance = modifiers.BleedChance;
                    ownStatus = (rolled & CombatHitEffects.Bleed) != 0;
                    break;
                case WeaponModifierTarget.ShockChance:
                    chance = modifiers.ShockChance;
                    ownStatus = (rolled & CombatHitEffects.Shock) != 0;
                    break;
                case WeaponModifierTarget.PoisonChance:
                    chance = modifiers.PoisonChance;
                    ownStatus = (rolled & CombatHitEffects.Poison) != 0;
                    break;
            }

            if (ownStatus && UnityEngine.Random.value < RunCombatEffects.CritEffectShare(chance))
            {
                return CombatHitEffects.CritEffects;
            }

            return UnityEngine.Random.value < Mathf.Min(chance, RunCombatEffects.CritEffectMaxChance) ? CombatHitEffects.FrozenCritEffects : CombatHitEffects.None;
        }

        // Sentry Drone: one shot of the primary weapon's projectile at a share of its damage. No
        // crit, status or card on-hit roll - the drone is support fire, not a seventh weapon slot,
        // and it counts against the same projectile budget so it cannot push past the cap.
        public bool FireSupportProjectile(Vector2 origin, Vector2 direction, float damageFraction, string sourceId)
        {
            var slot = ResolvePrimarySlot();

            if (slot == null || _runtime == null || !_runtime.IsAlive || _projectilePrefab == null
                || CombatProjectile.ActivePlayerProjectileCount >= ProjectileBudget)
            {
                return false;
            }

            var weapon = slot.Weapon;
            var damage = (weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 1f)
                * ResolveDamageMultiplier(weapon, slot.Tier, slot.Modifiers)
                * Mathf.Max(0f, damageFraction);
            var context = new DamageContext(DamageSourceType.Player, DamageKind.Direct, damage, origin, direction, null, false, sourceId);
            var projectile = _projectilePool.Get(_projectilePrefab);
            projectile.Launch(gameObject, weapon.Projectile, origin, direction, context);
            return true;
        }

        private int _characterEffectsVersion = -1;

        // The class's share of weapon damage: its base (Engineer and Catalyst trade some away),
        // the Salvager's hoard for this wave, and the Vanguard's bonus per active Set Bonus tier.
        private float ClassDamageBonus => (_progression.Character != null ? _progression.Character.WeaponDamageMultiplier - 1f : 0f)
            + (CharacterEffects.HoardDamageMultiplier - 1f)
            + CharacterEffects.DamagePerActiveSetBonusTier * _loadout.ActiveSetBonusTierCount;

        public IInputReader Input => InputReader;

        // Leech Rounds: adds a flat amount of health without touching the invulnerability window.
        public bool TryHealAmount(float amount)
        {
            if (_runtime == null || amount <= 0f || !_runtime.IsAlive || CurrentHealthNormalized >= 0.999f)
            {
                return false;
            }

            // Heat 8: healing is halved.
            return _runtime.Heal(amount * Heartforge.Gameplay.Waves.HeatRules.HealingMultiplier) > 0f;
        }

        // Pause menu Player tab: every stat as base (+ what perks, skills, upgrades, tiers and set
        // bonuses add). Computed with the same resolvers the firing code uses, so it cannot drift
        // from what actually happens. One block per distinct weapon, from its first copy.
        public void CollectStatLines(List<StatLine> lines)
        {
            lines.Clear();

            if (_runtime == null || _combatData == null)
            {
                return;
            }

            lines.Add(StatLine.Header(LocalizationService.Resolve("You", "Du")));
            lines.Add(StatLine.Value(LocalizationService.Resolve("Max health", "Max. Leben"), _combatData.MaxHealth, _runtime.MaxHealth, "0.#", stat: CardStat.Health));
            lines.Add(StatLine.Value(LocalizationService.Resolve("Move speed", "Tempo"), 100f, MovementSpeedMultiplier * 100f, "0", "%", stat: CardStat.Speed));
            var incoming = (_cardService != null ? _cardService.IncomingDamageTakenMultiplier : 1f) * _progression.Skills[SkillEffectTarget.IncomingDamageMultiplier];
            lines.Add(StatLine.Value(LocalizationService.Resolve("Damage taken", "Erlittener Schaden"), 100f, incoming * 100f, "0", "%", true, CardStat.Shield));
            var shieldCopies = _cardService != null ? _cardService.ShieldStacks : 0;

            if (shieldCopies > 0)
            {
                lines.Add(StatLine.Plain(LocalizationService.Resolve("Shield", "Schild"),
                    LocalizationService.Resolve("blocks 1 hit · recharge ", "blockt 1 Treffer · Aufladung ") + Heartforge.Gameplay.Cards.CardEffectDescriber.ShieldRecharge(shieldCopies)));
            }

            lines.Add(StatLine.Plain(LocalizationService.Resolve("Projectiles in flight", "Projektile im Flug"), LiveProjectileCount + " / " + ProjectileBudget));

            var seen = new List<string>();

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _loadout.GetSlot(index);

                if (slot.IsEmpty || seen.Contains(slot.Weapon.WeaponId))
                {
                    continue;
                }

                seen.Add(slot.Weapon.WeaponId);
                var weapon = slot.Weapon;
                var pattern = weapon.AttackPattern;
                var modifiers = slot.Modifiers;
                var upgrades = _progression.Upgrades;
                var skills = _progression.Skills;
                var baseDamage = weapon.DamageProfile != null ? weapon.DamageProfile.BaseDamage : 1f;
                // The shot's own formula, class factor included (it was missing here, 2026-11-17).
                var damage = baseDamage * ResolveDamageMultiplier(weapon, slot.Tier, modifiers);
                var baseInterval = pattern != null ? pattern.FireIntervalSeconds : 0.2f;
                var baseProjectiles = pattern != null ? pattern.ProjectileCount : 1;
                var critChance = ResolveCritChance(weapon, modifiers);
                var critDamage = modifiers.CriticalDamageMultiplier * skills[SkillEffectTarget.CriticalDamageMultiplier] * upgrades.GetIncreaseMultiplier(weapon.WeaponId, UpgradableStat.CriticalDamage);

                lines.Add(StatLine.Header(weapon.DisplayName,
                    weapon.Presentation != null ? weapon.Presentation.ResolveIconSprite() : null,
                    "×" + _loadout.CountCopies(weapon.WeaponId) + "  ·  " + Heartforge.UI.Cards.CardFacePresentation.RarityLabel((CardRarity)Mathf.Clamp(slot.Tier, 0, 3)),
                    DescribeSlot(index, slot.Tier).DamagePerSecond.ToString("0.0")));
                lines.Add(StatLine.Value(LocalizationService.Resolve("Damage per shot", "Schaden pro Schuss"), baseDamage, damage, "0.##", stat: CardStat.Damage));
                lines.Add(StatLine.Value(LocalizationService.Resolve("Fire interval", "Feuerintervall"), baseInterval, ResolveFireInterval(slot), "0.00", "s", true, CardStat.FireRate));
                lines.Add(StatLine.Value(LocalizationService.Resolve("Projectiles", "Projektile"), baseProjectiles, modifiers.FullRing ? Mathf.Max(6, baseProjectiles + modifiers.AdditionalProjectiles) : baseProjectiles + modifiers.AdditionalProjectiles, "0", stat: CardStat.Projectiles));
                if (!weapon.IsStatusWeapon)
                {
                    lines.Add(StatLine.Value(LocalizationService.Resolve("Crit chance", "Kritische Chance"), 0f, critChance * 100f, "0.#", "%", stat: CardStat.CritChance));
                    lines.Add(StatLine.Value(LocalizationService.Resolve("Crit damage", "Kritischer Schaden"), 2f, critDamage, "0.00", "x", stat: CardStat.CritDamage));
                }
                else
                {
                    // The status tracks in their place (U3); the Arc Caster's widen and strengthen its arcs.
                    var arcs = weapon.WeaponId == RunCombatEffects.ArcCasterWeaponId;
                    var bonusSeconds = upgrades.Get(weapon.WeaponId, UpgradableStat.StatusDuration);
                    var status = weapon.DamageProfile != null ? weapon.DamageProfile.StatusEffectType : StatusEffectType.Burn;
                    var power = upgrades.GetIncreaseMultiplier(weapon.WeaponId, UpgradableStat.StatusPower) * (arcs ? 1f : 1f + RunCombatEffects.RelicPower(status));
                    lines.Add(StatLine.Value(arcs ? LocalizationService.Resolve("Arc damage", "Bogenschaden") : LocalizationService.Resolve("Status power", "Statusstärke"),
                        100f, power * 100f, "0", "%", stat: CardStat.Status));
                    lines.Add(arcs
                        ? StatLine.Value(LocalizationService.Resolve("Arc reach", "Bogenreichweite"), RunCombatEffects.ShockRadius,
                            RunCombatEffects.ShockRadius + bonusSeconds * StatusUpgrades.ArcReachPerBonusSecond, "0.##", "m", stat: CardStat.Shock)
                        : StatLine.Value(LocalizationService.Resolve("Status duration", "Statusdauer"), StatusEffectText.Data(status) != null ? StatusEffectText.Data(status).DurationSeconds : 0f, StatusEffectText.SecondsInRun(status, bonusSeconds), "0.##", "s", stat: CardStat.Status));
                }

                if (pattern != null && pattern.MagazineSize > 0)
                {
                    lines.Add(StatLine.Value(LocalizationService.Resolve("Magazine", "Magazin"), pattern.MagazineSize, ResolveMagazineSize(slot), "0"));
                    lines.Add(StatLine.Value(LocalizationService.Resolve("Reload", "Nachladen"), pattern.ReloadSeconds, ResolveReloadSeconds(slot), "0.00", "s", true, CardStat.Reload));
                }
            }
        }

        // Skill tree Executioner (Progression.md): bonus damage to enemies below 30% health. Read
        // by CombatHitReceiver at the moment of the hit, where the target's health is known.
        public static float ResolveExecuteMultiplier(float targetHealthNormalized)
        {
            var bonus = RunProgressionSnapshot.Current.Skills[SkillEffectTarget.ExecuteDamageMultiplier];
            return bonus > 0f && targetHealthNormalized < ExecuteHealthThreshold ? 1f + bonus : 1f;
        }

        private void OnWaveStarted(WaveProgressEventArgs eventArgs)
        {
            // Opening Volley: the first volley of every wave is a guaranteed critical hit.
            _openingVolleyPending = _progression.Skills.HasRule(SkillEffectTarget.OpeningVolleyCritical);
        }

        // PlayerController.freezeRotation=true blocks physics-driven rotation (torque/collision)
        // but not this direct transform write. Without this, the player's aim was logically correct
        // but had zero visual feedback - the character sprite never turned, so aiming looked
        // completely unresponsive, especially on gamepad where the right stick produced no visible
        // change at all.
        private void UpdateAimFacing()
        {
            var inputReader = InputReader;
            var weapon = ActiveWeapon;

            if (inputReader == null || weapon == null)
            {
                return;
            }

            var origin = (Vector2)transform.position;
            var direction = _aimResolver.ResolveAimDirection(
                inputReader.Move,
                inputReader.Aim,
                origin,
                inputReader.IsUsingGamepad,
                _combatData.CombatBalance,
                weapon.AimAssistProfile,
                weapon.Projectile != null ? weapon.Projectile.Speed : 0f);

            if (direction.sqrMagnitude <= 0.0001f)
            {
                return;
            }

            // player_base_topdown.png is drawn facing down (toward the camera) at its default
            // rotation, not facing right like Atan2's 0-degree convention - a +90 degree offset
            // maps "facing down" to 0 rotation and "facing right" to 90, matching every other
            // direction around the circle.
            var angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg + 90f;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);
        }

        // A status from the arena rather than from a hit (BOSS_ATTACKS: chill lanes, Flash Freeze). A
        // zero-damage hit would grant invulnerability frames and play hit feedback instead.
        public void ApplyStatusEffect(StatusEffectType effectType)
        {
            if (_runtime == null || DebugGodMode.ShouldIgnorePlayerDamage(DamageSourceType.Enemy) || WaveManager.ClearBeatPlaying)
            {
                return;
            }

            _runtime.ApplyStatus(effectType, StatusEffectData.Find(_statusDefinitions, effectType));
        }

        public void ReceiveHit(GameObject source, DamageContext damageContext)
        {
            if (_runtime == null || _combatData == null)
            {
                return;
            }

            // T16: the wave is won; a stray bolt, a burning patch or a late mortar shell in the beat before the
            // card must not take it back.
            if (DebugGodMode.ShouldIgnorePlayerDamage(damageContext.SourceType)
                || (WaveManager.ClearBeatPlaying && damageContext.SourceType != DamageSourceType.Player))
            {
                return;
            }

            damageContext = ApplyIncomingDamageMultiplier(damageContext);

            // Shared Plating: a teammate close by takes part of an enemy's hit instead.
            if (InCoop && damageContext.SourceType == DamageSourceType.Enemy && _runtime.IsAlive && !_runtime.IsInvulnerable)
            {
                var plating = Heartforge.Gameplay.Coop.CoopPlayers.PlatingFor(this, Heartforge.Gameplay.Coop.CoopRules.TeamCardRadius, out var share);

                if (plating != null)
                {
                    share = Mathf.Min(share, Heartforge.Gameplay.Coop.CoopRules.MaxPlatingShare);
                    plating.TakeSharedDamage(damageContext.Amount * share);
                    damageContext = damageContext.WithAmount(damageContext.Amount * (1f - share));
                }
                else if (Heartforge.Gameplay.Coop.CoopPlayers.FriendPlatingFor(this, Heartforge.Gameplay.Coop.CoopRules.TeamCardRadius, out var friendShare) is var friend && friend != null)
                {
                    // Online (0.2.9): a friend's plating; their copy takes the share.
                    friendShare = Mathf.Min(friendShare, Heartforge.Gameplay.Coop.CoopRules.MaxPlatingShare);
                    Heartforge.Gameplay.Coop.Online.NetAvatar.SendTeamEffect(friend.OwnerClientId, Heartforge.Gameplay.Coop.Online.NetAvatar.TeamEffect.Hurt, damageContext.Amount * friendShare);
                    damageContext = damageContext.WithAmount(damageContext.Amount * (1f - friendShare));
                }
            }

            if (InCoop && damageContext.SourceType == DamageSourceType.Enemy && _runtime.IsAlive && !_runtime.IsInvulnerable && TryTeamDefence(ref damageContext))
            {
                return;
            }

            // Reactive Plating: a ready shield takes the whole hit. Only a hit that would land -
            // not one inside the invulnerability window - may spend it.
            if (_runtime.IsAlive && !_runtime.IsInvulnerable && _supportEffects != null && _supportEffects.TryAbsorbHit())
            {
                _runtime.GrantInvulnerability(_combatData.CombatBalance != null ? _combatData.CombatBalance.PlayerInvulnerabilitySeconds : 0.35f);
                return;
            }

            if (!_runtime.TryReceiveHit(damageContext, _combatData.CombatBalance != null ? _combatData.CombatBalance.PlayerInvulnerabilitySeconds : 0.35f, out var remainingHealth))
            {
                return;
            }

            // Second Wind: once per stage, a lethal hit leaves the player standing instead.
            if (remainingHealth <= 0f && TryTriggerSecondWind())
            {
                remainingHealth = _runtime.CurrentHealth;
            }

            CombatEvents.RaiseDamageTaken(new DamageEventArgs(source, gameObject, damageContext, remainingHealth));

            if (damageContext.StatusEffect.HasValue)
            {
                var statusData = StatusEffectData.Find(_statusDefinitions, damageContext.StatusEffect.Value);

                if (statusData != null)
                {
                    _runtime.ApplyStatus(damageContext.StatusEffect.Value, statusData);
                    CombatEvents.RaiseStatusApplied(new StatusAppliedEventArgs(gameObject, damageContext.StatusEffect.Value, statusData.DurationSeconds));
                }
            }

            if (remainingHealth > 0f)
            {
                return;
            }

            CombatEvents.RaiseCombatantDied(new DeathEventArgs(gameObject, damageContext));
        }

        private bool TryTriggerSecondWind()
        {
            var fraction = _progression.Skills[SkillEffectTarget.SecondWind];

            if (fraction <= 0f || !_progression.TryConsumeOncePerStage(SecondWindRuleKey))
            {
                return false;
            }

            _runtime.RestoreHealthNormalized(Mathf.Clamp01(fraction));
            NotificationPresenter.Show(LocalizationService.Resolve("Second Wind!", "Zweiter Atem!"));
            return true;
        }

        // Adds a fraction of maximum health rather than setting it, which is what a repair means -
        // RestoreHealthNormalized assigns outright and would *lower* a player who is healthier than
        // the fraction. Returns false when already full, so the caller can refuse to charge.
        // Co-op (build step 2): a downed player stands up again with this share of their health.
        public void Revive(float fraction)
        {
            if (_runtime == null || _runtime.IsAlive)
            {
                return;
            }

            _runtime.RestoreHealthNormalized(Mathf.Clamp(fraction, 0.01f, 1f));
            _runtime.GrantInvulnerability(1f);
        }

        public bool TryRestoreHealthFraction(float fraction)
        {
            if (_runtime == null || fraction <= 0f || !_runtime.IsAlive)
            {
                return false;
            }

            var current = CurrentHealthNormalized;

            if (current >= 0.999f)
            {
                return false;
            }

            _runtime.RestoreHealthNormalized(Mathf.Clamp01(current + fraction));
            return true;
        }

        private bool ApplyStatusTick(float deltaTime)
        {
            var tickDamage = _runtime.AdvanceStatuses(deltaTime);

            if (tickDamage <= 0f)
            {
                return false;
            }

            LoseHealth(tickDamage, DamageKind.Burn);
            return true;
        }

        private void RefreshWeaponReadinessState()
        {
            var nextState = ResolveWeaponReadinessState();

            if (nextState == _weaponReadinessState)
            {
                return;
            }

            var previousState = _weaponReadinessState;
            _weaponReadinessState = nextState;
            WeaponEvents.RaiseWeaponStateChanged(new WeaponStateChangedEventArgs(ActiveWeapon, previousState, nextState));
        }

        private WeaponReadinessState ResolveWeaponReadinessState()
        {
            var primary = ResolvePrimarySlot();

            if (primary == null || _runtime == null || !_runtime.IsAlive)
            {
                return WeaponReadinessState.Unavailable;
            }

            return primary.Cooldown <= 0f && !primary.IsReloading ? WeaponReadinessState.Ready : WeaponReadinessState.Cooling;
        }

        private WeaponSlotRuntime ResolvePrimarySlot()
        {
            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _loadout.GetSlot(index);

                if (!slot.IsEmpty)
                {
                    return slot;
                }
            }

            return null;
        }

        // Cards_and_Relics.md's risk/reward relics (e.g. Reckless Circuit) trade a permanent increase here
        // for stronger offense elsewhere - read live so a mid-run relic grant applies immediately.
        private DamageContext ApplyIncomingDamageMultiplier(DamageContext damageContext)
        {
            var incomingMultiplier = (_cardService != null ? _cardService.IncomingDamageTakenMultiplier : 1f)
                * Mathf.Max(0.1f, _progression.Skills[SkillEffectTarget.IncomingDamageMultiplier]);

            // Endless: enemies hit harder each round, up to round 10 (Q21, Q39).
            if (damageContext.SourceType == DamageSourceType.Enemy)
            {
                incomingMultiplier *= Heartforge.Gameplay.Waves.EndlessRules.CurrentDamageMultiplier * Heartforge.Gameplay.Waves.HeatRules.EnemyDamageMultiplier
                    * Heartforge.Gameplay.Coop.CoopRules.EnemyDamageMultiplier;
            }

            if (Mathf.Approximately(incomingMultiplier, 1f))
            {
                return damageContext;
            }

            return damageContext.WithAmount(damageContext.Amount * incomingMultiplier);
        }

        private void RestoreRuntimeStateFromSave()
        {
            if (_runtime == null || SaveManager == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData == null || !runSaveData.HasActiveRun)
            {
                return;
            }

            _runtime.RestoreHealthNormalized(runSaveData.PlayerHealthNormalized);
        }

        // ---- Loadout persistence ---------------------------------------------------------------

        private void LoadLoadout()
        {
            // A guest starts with its seat's weapon - or, continuing a co-op run, what it had.
            if (_seat != null && TryRestoreGuest())
            {
                return;
            }

            if (_seat != null)
            {
                var guestCatalog = _combatData != null ? _combatData.WeaponCatalog : null;
                var start = guestCatalog != null && !string.IsNullOrEmpty(_seat.StartWeaponId) ? guestCatalog.FindById(_seat.StartWeaponId) : null;
                start ??= _combatData != null ? _combatData.DefaultWeapon : null;
                _loadout.SetUnlockedSlotCount(_progression.WeaponSlotCount);

                if (start != null)
                {
                    _loadout.SetSlot(0, start, 0, start.BasePurchaseCost);
                }

                return;
            }

            _isLoadingLoadout = true;
            var runSaveData = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            var catalog = _combatData != null ? _combatData.WeaponCatalog : null;
            var highestFilled = -1;

            if (runSaveData != null && catalog != null && runSaveData.EquippedWeaponIds != null)
            {
                for (var index = 0; index < runSaveData.EquippedWeaponIds.Count && index < WeaponLoadoutRuntime.Capacity; index++)
                {
                    var weapon = catalog.FindById(runSaveData.EquippedWeaponIds[index]);

                    if (weapon == null)
                    {
                        continue;
                    }

                    var tier = index < runSaveData.EquippedWeaponTiers.Count ? runSaveData.EquippedWeaponTiers[index] : 0;
                    var price = index < runSaveData.EquippedWeaponPrices.Count ? runSaveData.EquippedWeaponPrices[index] : 0;
                    _loadout.SetUnlockedSlotCount(WeaponLoadoutRuntime.Capacity);
                    _loadout.SetSlot(index, weapon, tier, price > 0 ? price : weapon.BasePurchaseCost);
                    highestFilled = index;
                }
            }

            // Never lock away a slot the save already filled (a slot unlock can only grow).
            _loadout.SetUnlockedSlotCount(Mathf.Max(_progression.WeaponSlotCount, highestFilled + 1));

            if (highestFilled < 0)
            {
                var fallback = ResolveWeaponFromMetaProgressionSave() ?? (_combatData != null ? _combatData.DefaultWeapon : null);

                if (fallback != null)
                {
                    _loadout.SetSlot(0, fallback, 0, fallback.BasePurchaseCost);
                }
            }

            _isLoadingLoadout = false;
        }

        private bool TryRestoreGuest()
        {
            var run = SaveManager != null ? SaveManager.LoadRunSaveData() : null;
            var catalog = _combatData != null ? _combatData.WeaponCatalog : null;
            var ids = new List<string>();
            var tiers = new List<int>();
            var prices = new List<int>();

            if (run == null || !run.HasActiveRun || catalog == null || !run.TryGetCoopGuestState(_seat.Index - 1, ids, tiers, prices, out var health))
            {
                return false;
            }

            _loadout.SetUnlockedSlotCount(WeaponLoadoutRuntime.Capacity);
            var filled = -1;

            for (var index = 0; index < ids.Count && index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var weapon = catalog.FindById(ids[index]);

                if (weapon != null)
                {
                    _loadout.SetSlot(index, weapon, tiers[index], prices[index] > 0 ? prices[index] : weapon.BasePurchaseCost);
                    filled = index;
                }
            }

            _loadout.SetUnlockedSlotCount(Mathf.Max(_progression.WeaponSlotCount, filled + 1));
            _runtime.RestoreHealthNormalized(Mathf.Max(0.1f, health));
            return filled >= 0;
        }

        // Co-op: what a guest carries and how hurt it is, for the run save.
        public void WriteGuestState(RunSaveData run)
        {
            if (_seat == null || run == null)
            {
                return;
            }

            var ids = new List<string>();
            var tiers = new List<int>();
            var prices = new List<int>();

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _loadout.GetSlot(index);
                ids.Add(slot == null || slot.IsEmpty ? string.Empty : slot.Weapon.WeaponId);
                tiers.Add(slot != null ? slot.Tier : 0);
                prices.Add(slot != null ? slot.PurchasePrice : 0);
            }

            run.SetCoopGuestState(_seat.Index - 1, ids, tiers, prices, IsAlive ? CurrentHealthNormalized : Heartforge.Gameplay.Coop.CoopRules.NextWaveHealth);

            if (_cardService != null && _cardService.IsGuestHand)
            {
                run.SetCoopGuestHand(_seat.Index - 1, _cardService.DescribeHand());
            }
        }

        private void OnLoadoutChanged()
        {
            if (_isLoadingLoadout || SaveManager == null || _seat != null)
            {
                return;
            }

            _saveIdBuffer.Clear();
            _saveTierBuffer.Clear();
            _savePriceBuffer.Clear();

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var slot = _loadout.GetSlot(index);
                _saveIdBuffer.Add(slot.IsEmpty ? string.Empty : slot.Weapon.WeaponId);
                _saveTierBuffer.Add(slot.Tier);
                _savePriceBuffer.Add(slot.PurchasePrice);
            }

            var runSaveData = SaveManager.LoadRunSaveData() ?? new RunSaveData();
            runSaveData.SetEquippedWeapons(_saveIdBuffer, _saveTierBuffer, _savePriceBuffer);
            SaveManager.SaveRunSaveData(runSaveData);
        }

        private WeaponData ResolveWeaponFromMetaProgressionSave()
        {
            if (_combatData == null || _combatData.MetaProgressionDefinitionData == null || SaveManager == null)
            {
                return null;
            }

            var metaSaveData = SaveManager.LoadMetaProgressionSaveData(_combatData.MetaProgressionDefinitionData.CreateDefaultSaveData());
            var unlocks = _combatData.MetaProgressionDefinitionData.Unlocks;

            if (metaSaveData == null || unlocks == null)
            {
                return null;
            }

            // B11: the player's own choice wins. Licences only widen the pool; before 2026-09-22
            // the most recently bought licence silently became the starting weapon.
            var catalog = _combatData.WeaponCatalog;
            var preferred = catalog != null ? catalog.FindById(metaSaveData.PreferredStartWeaponId) : null;

            if (preferred != null && StartWeaponOptions.IsAvailable(preferred, metaSaveData, _combatData.MetaProgressionDefinitionData))
            {
                return preferred;
            }

            return null;
        }

#if UNITY_EDITOR
        // Autopilot 'loadoutN': fill every slot so Set Bonuses and the budget can be tested
        // without earning the slot unlocks first. Editor-only; never reachable in a build.
        public void DebugConfigureLoadout(params string[] weaponIds)
        {
            if (_combatData == null || _combatData.WeaponCatalog == null || weaponIds == null)
            {
                return;
            }

            _loadout.SetUnlockedSlotCount(WeaponLoadoutRuntime.Capacity);

            for (var index = 0; index < WeaponLoadoutRuntime.Capacity; index++)
            {
                var weapon = index < weaponIds.Length ? _combatData.WeaponCatalog.FindById(weaponIds[index]) : null;
                _loadout.SetSlot(index, weapon, 0, weapon != null ? weapon.BasePurchaseCost : 0);
            }
        }
#endif

        // ---- Loadout management (Weapons.md: Intermission only) --------------------------

        public bool CanEditLoadout
        {
            get
            {
                if (_waveManager == null)
                {
                    _waveManager = FindFirstObjectByType<WaveManager>();
                }

                return _waveManager != null && (_waveManager.State == WaveState.Intermission || _waveManager.IsHoldingForLoadout);
            }
        }

        private EconomyService Economy => _economyService != null ? _economyService : (_economyService = FindFirstObjectByType<EconomyService>());

        public int CurrentScrap => Economy != null ? Economy.CurrentScrap : 0;

        // IWeaponGrantHandler: weapon cards from the shop, the reward screen and the boss offer
        // all land here. A full loadout parks the weapon as pending instead of refusing it, so the
        // player chooses what to replace (or declines) in the loadout panel.
        public bool TryGrantWeapon(WeaponData weapon, int tier, int purchasePrice)
        {
            if (weapon == null || _loadout.HasPendingWeapon)
            {
                return false;
            }

            RecordWeaponDiscovered(weapon);

            var price = purchasePrice > 0 ? purchasePrice : weapon.BasePurchaseCost;

            if (_loadout.TryAdd(weapon, tier, price))
            {
                NotificationPresenter.Show(LocalizationService.Resolve("Equipped ", "Ausgerüstet: ") + weapon.DisplayName);
                return true;
            }

            _loadout.SetPending(weapon, tier, price, purchasePrice);
            NotificationPresenter.Show(LocalizationService.Resolve("Loadout full - choose a slot to replace", "Ausrüstung voll - wähle einen Platz zum Ersetzen"));
            return true;
        }

        // A weapon held once in a run may be chosen as a future run's starting weapon
        // (StartWeaponOptions). Licensed weapons are not discovered this way - their licence is
        // the gate - and a tutorial run discovers nothing, like every other meta reward.
        // Q27: once per profile, the first time a Reactive Plating is in play.
        public void ShowShieldHintOnce(int rechargeSeconds)
        {
            var definition = _combatData != null ? _combatData.MetaProgressionDefinitionData : null;
            var metaSaveData = SaveManager != null && definition != null ? SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData()) : null;

            if (metaSaveData == null || (metaSaveData.HasSeenShieldHint && !Heartforge.UI.ScreenHints.DebugReplayProfileHints))
            {
                return;
            }

            metaSaveData.MarkShieldHintSeen();
            SaveManager.SaveMetaProgressionSaveData(metaSaveData);
            Heartforge.UI.NotificationPresenter.Show(Heartforge.UI.LocalizationService.Resolve(
                "Shield: blocks one hit completely, then recharges in " + rechargeSeconds + " s - the icon by your health shows the charge.",
                "Schild: blockt einen Treffer komplett und lädt sich dann in " + rechargeSeconds + " s neu - das Symbol an deiner Lebensleiste zeigt die Ladung."));
        }

        private void RecordWeaponDiscovered(WeaponData weapon)
        {
            var definition = _combatData != null ? _combatData.MetaProgressionDefinitionData : null;

            if (SaveManager == null || definition == null || weapon == null)
            {
                return;
            }

            var runSaveData = SaveManager.LoadRunSaveData();

            if (runSaveData != null && (runSaveData.IsTutorialRun || runSaveData.IsEndless))
            {
                return;
            }

            var metaSaveData = SaveManager.LoadMetaProgressionSaveData(definition.CreateDefaultSaveData());

            if (metaSaveData == null || !metaSaveData.RecordWeaponDiscovered(weapon.WeaponId))
            {
                return;
            }

            SaveManager.SaveMetaProgressionSaveData(metaSaveData);
            Heartforge.MetaProgression.RunNews.NoteWeaponDiscovered(weapon.DisplayName);
            Heartforge.UI.NotificationPresenter.Show(
                Heartforge.UI.LocalizationService.Resolve("New weapon discovered: ", "Neue Waffe entdeckt: ") + weapon.DisplayName
                + Heartforge.UI.LocalizationService.Resolve(" - selectable at the start of future runs", " - in künftigen Runs als Startwaffe wählbar"));
        }

        public int ResolveSellValue(int slotIndex)
        {
            var slot = _loadout.GetSlot(slotIndex);
            return slot == null || slot.IsEmpty ? 0 : WeaponTierRules.SellValue(slot.PurchasePrice);
        }

        public int ResolveTierUpgradeCost(int slotIndex)
        {
            var slot = _loadout.GetSlot(slotIndex);
            return slot == null || slot.IsEmpty || slot.Tier >= WeaponTierRules.MaxTier || Economy == null
                ? 0
                : Economy.PeekCost(WeaponTierRules.UpgradeCost(slot.Weapon, slot.Tier));
        }

        public bool TrySellSlot(int slotIndex)
        {
            var slot = _loadout.GetSlot(slotIndex);

            // The last weapon cannot be sold: a run with nothing to fire is not a choice, it is a
            // dead run.
            if (!CanEditLoadout || slot == null || slot.IsEmpty || _loadout.FilledSlotCount <= 1 || Economy == null)
            {
                return false;
            }

            var value = WeaponTierRules.SellValue(slot.PurchasePrice);
            _loadout.SetSlot(slotIndex, null, 0, 0);
            Economy.Refund(value);
            return true;
        }

        public bool TryUpgradeSlot(int slotIndex)
        {
            var slot = _loadout.GetSlot(slotIndex);

            if (!CanEditLoadout || slot == null || slot.IsEmpty || slot.Tier >= WeaponTierRules.MaxTier || Economy == null)
            {
                return false;
            }

            var cost = Economy.ResolveCost(WeaponTierRules.UpgradeCost(slot.Weapon, slot.Tier));

            if (!Economy.TryPurchase(cost))
            {
                return false;
            }

            slot.SetTier(slot.Tier + 1);

            // The upgrade cost joins the copy's value, so selling a copy you invested in returns
            // half of everything it cost, not only its shelf price.
            _loadout.SetSlot(slotIndex, slot.Weapon, slot.Tier, slot.PurchasePrice + cost);
            return true;
        }

        public void SwapSlots(int first, int second)
        {
            if (CanEditLoadout)
            {
                // Before the swap: it rebuilds the slots' numbers. The market tempers P1's copies only.
                if (_seat == null)
                {
                    Heartforge.Gameplay.Waves.EndlessMarket.SwapTempers(SaveManager, first, second);
                }

                _loadout.Swap(first, second);
            }
        }

        public bool TryPlacePendingWeapon(int slotIndex)
        {
            if (!_loadout.HasPendingWeapon || slotIndex < 0 || slotIndex >= _loadout.UnlockedSlotCount || Economy == null)
            {
                return false;
            }

            var replaced = _loadout.GetSlot(slotIndex);

            // Replacing sells the old copy for its usual value, so a swap is never a pure loss.
            if (!replaced.IsEmpty)
            {
                Economy.Refund(WeaponTierRules.SellValue(replaced.PurchasePrice));
            }

            _loadout.SetSlot(slotIndex, _loadout.PendingWeapon, _loadout.PendingTier, _loadout.PendingPrice);
            _loadout.ClearPending();
            return true;
        }

        // Declining is always allowed (Weapons.md rule). A declined purchase is refunded in
        // full, since nothing was received.
        public void DeclinePendingWeapon()
        {
            if (!_loadout.HasPendingWeapon)
            {
                return;
            }

            if (_loadout.PendingRefund > 0)
            {
                Economy?.Refund(_loadout.PendingRefund);
            }

            _loadout.ClearPending();
        }
    }
}
