using UnityEngine;

namespace Heartforge.Demo3DTP
{
    // One weapon's magazine, the same loop as PlayerCombatController.TickSlot: a volley uses one round,
    // an empty magazine reloads for the weapon's ReloadSeconds, and a released trigger tops a partial
    // magazine up once it has been released for the idle delay (PlayerCombatData.IdleReloadDelaySeconds).
    // A magazine size of 0 means none (never reloads). Plain C#, so Edit Mode tests reach it.
    public sealed class TPMagazine
    {
        public TPMagazine(int size, float reloadSeconds)
        {
            Size = Mathf.Max(0, size);
            Ammo = Size;
            ReloadDuration = Mathf.Max(0.05f, reloadSeconds);
        }

        public int Size { get; }

        public int Ammo { get; private set; }

        public float ReloadDuration { get; }

        public float ReloadTimer { get; private set; }

        public float Cooldown { get; private set; }

        public bool HasMagazine => Size > 0;

        public bool IsReloading => ReloadTimer > 0f;

        // 0 -> 1 while reloading, 1 otherwise.
        public float ReloadProgress => IsReloading ? 1f - ReloadTimer / ReloadDuration : 1f;

        public int Reloads { get; private set; }

        // The manual reload (R / pad X): only a magazine that is not full and not already reloading.
        public bool BeginReload()
        {
            if (!HasMagazine || IsReloading || Ammo >= Size)
            {
                return false;
            }

            ReloadTimer = ReloadDuration;
            Reloads++;
            return true;
        }

        // Advances the timers; true when a volley leaves this frame (the caller fires it and passes the
        // interval for the next one).
        public bool Tick(float deltaTime, bool fireHeld, float releasedSeconds, float idleReloadDelay, float interval)
        {
            Cooldown = Mathf.Max(0f, Cooldown - deltaTime);

            if (IsReloading)
            {
                ReloadTimer = Mathf.Max(0f, ReloadTimer - deltaTime);

                if (!IsReloading)
                {
                    Ammo = Size;
                }

                return false;
            }

            if (!fireHeld && HasMagazine && Ammo < Size && releasedSeconds >= idleReloadDelay)
            {
                BeginReload();
                return false;
            }

            if (!fireHeld || Cooldown > 0f || (HasMagazine && Ammo <= 0))
            {
                return false;
            }

            if (HasMagazine && --Ammo <= 0)
            {
                BeginReload();
            }

            Cooldown = interval;
            return true;
        }
    }
}
