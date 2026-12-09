using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        private const string FilamentSpoolId = "filament_spool";

        internal static void InstallFilamentSpool(Harmony patches)
        {
            var compactor = ModReflect.FindType("MaterialCompactorHelper");
            if (compactor == null) return;
            var canUse = ModReflect.Target(compactor, "CanUseUnitOn", new[] { typeof(GameItem), typeof(GameItem) }) as MethodInfo;
            if (canUse == null || !canUse.IsStatic || canUse.ReturnType != typeof(bool)) return;
            patches.Patch(canUse, postfix: HardcoreHook(nameof(CanUseSpoolOnMachine)));
        }

        private static bool IsFilamentSpool(GameItem item) =>
            item != null && item.IsID(FilamentSpoolId) && item.IsTag("COMPACTED_MATERIAL_TAG");

        private static void CanUseSpoolOnMachine(GameItem __0, GameItem __1, ref bool __result)
        {
            // Vanilla tests the whole spool here and sends one loose unit to the target when used.
            if (!__result && IsFilamentSpool(__0) && __1 != null && Machines.TryGetValue(__1, out var machine) &&
                GeneralHelper.IsItemOwned(__0, __1) && machine.CanApplyUpgradeMaterial(__0, fromSpool: true))
                __result = true;
        }
    }
}
