using System;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        private const string FilamentSpoolId = "filament_spool";

        private struct SpoolUse
        {
            internal PackagingMachine Machine;
            internal GameItem Unit;
        }

        [ThreadStatic] private static SpoolUse spoolUse;

        internal static void InstallFilamentSpool(Harmony patches)
        {
            // The stable game has no compactor type. Keep it out of the shared DLL's type references.
            var signature = new[] { typeof(GameItem), typeof(GameItem) };
            var canUse = AccessTools.Method("MaterialCompactorHelper:CanUseUnitOn", signature);
            var use = AccessTools.Method("MaterialCompactorHelper:UseUnitOn", signature);
            if (canUse == null || use == null)
                throw new MissingMethodException("Missing native compacted material use callbacks.");

            patches.Patch(canUse, postfix: HardcoreHook(nameof(CanUseSpoolOnMachine)));
            patches.Patch(use, prefix: HardcoreHook(nameof(BeginSpoolUse)), finalizer: HardcoreHook(nameof(EndSpoolUse)));
        }

        private static bool IsFilamentSpool(GameItem item) =>
            item != null && item.IsID(FilamentSpoolId) && item.IsTag("COMPACTED_MATERIAL_TAG");

        private static bool CanUseSpool(GameItem spool, GameItem target, out PackagingMachine instance)
        {
            instance = null;
            return IsFilamentSpool(spool) && target != null && Machines.TryGetValue(target, out instance) &&
                instance.CanApplyUpgradeMaterial(spool, fromSpool: true);
        }

        private static void CanUseSpoolOnMachine(GameItem __0, GameItem __1, ref bool __result)
        {
            // Vanilla can cache loose-item callbacks before the mod is enabled.
            if (!__result && CanUseSpool(__0, __1, out _)) __result = true;
        }

        private static void BeginSpoolUse(GameItem __0, GameItem __1, out SpoolUse __state)
        {
            __state = spoolUse;
            spoolUse = CanUseSpool(__0, __1, out var instance) ? new SpoolUse { Machine = instance } : default;
        }

        private static void EndSpoolUse(SpoolUse __state) => spoolUse = __state;

        private bool IsDetachedSpoolUnit(GameItem item) =>
            ReferenceEquals(this, spoolUse.Machine) && ReferenceEquals(item, spoolUse.Unit) &&
            item is GameItemElement element && !element.IsDestroyed() && item.IsID(FilamentId) &&
            item.parentInventory == null && item.unitCount == 1 && GeneralHelper.IsItemEffectivelyOwned(item);
    }
}
