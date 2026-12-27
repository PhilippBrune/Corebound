using Heartforge.SaveSystem;

namespace Heartforge.Gameplay.Combat
{
    // How often this run has repaired, which sets the next price. Saved with every run checkpoint, and with the healed
    // health right after a repair: the Scrap it cost is saved at once too (0.4.5 B5).
    public static class RepairState
    {
        public static int CoreRepairs { get; set; }

        public static int PlayerRepairs { get; set; }

        // Custodian: the run's free first repair is spent.
        public static bool ClassFreeRepairUsed { get; set; }

        // Field Repair: the stage whose free repair is spent, 0 for none.
        public static int FieldRepairStage { get; set; }

        public static event System.Action Repaired;

        public static void RaiseRepaired() => Repaired?.Invoke();

        public static void Load(RunSaveData save)
        {
            CoreRepairs = save != null ? save.CoreRepairs : 0;
            PlayerRepairs = save != null ? save.PlayerRepairs : 0;
            ClassFreeRepairUsed = save != null && save.ClassFreeRepairUsed;
            FieldRepairStage = save != null ? save.FieldRepairStage : 0;
        }

        public static void Write(RunSaveData save)
        {
            save?.SetRepairs(CoreRepairs, PlayerRepairs, ClassFreeRepairUsed, FieldRepairStage);
        }
    }
}
