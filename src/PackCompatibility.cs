using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackCompatibility
    {
        private const string PatchId = ModEntry.Id + ".pack_compatibility";
        private const string IceCreamPackId = ModEntry.Id + "_beis_icecream_pack";
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(ContainerHelper), nameof(ContainerHelper.InitContainerItem)),
                    postfix: Hook(nameof(AllowPacksInSpecializedStorage)));
                patches.Patch(AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientBuyingThisItem),
                    new[] { typeof(GameItem), typeof(bool) }), postfix: Hook(nameof(AcceptMedicalPackByContents)));
                patches.Patch(AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.IsFreezable)),
                    postfix: Hook(nameof(RecognizeIceCreamPack)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackCompatibility), name);

        private static void AllowPacksInSpecializedStorage(GameInventory itemInventory,
            List<string> allowedTags, List<string> allowedId)
        {
            if (allowedTags == null && allowedId == null) return;
            var nativeFilter = itemInventory.mayInventoryAddItemFunc;
            // Some containers wrap and invoke this delegate directly, so expose the combined result.
            itemInventory.mayInventoryAddItemFunc = (item, inventory) =>
            {
                if (nativeFilter.InvokeAllReduce(item, inventory, InvokeFuncExtensions.BoolReduceOR)) return true;

                var parent = inventory.GetParentItem();
                if (!ModEntry.Enabled || parent == null || !GeneralHelper.IsItemOwned(item, parent) ||
                    !PackItemUse.TryGetContents(item, out var contents) || !ContainerHelper.IsNestingAllowed(item, parent))
                    return false;

                var items = contents.childItems;
                return items.Count != 0 && items.All(child =>
                    nativeFilter.InvokeAllReduce(child, inventory, InvokeFuncExtensions.BoolReduceOR));
            };
        }

        private static void AcceptMedicalPackByContents(StoreClient __instance, GameItem __0, bool __1, ref bool __result)
        {
            if (__result || __1 || !ModEntry.Enabled || !PackItemUse.TryGetContents(__0, out var contents) ||
                !__0.IsGameItemType("MEDICAL") || !GeneralHelper.IsItemOwned(__0) || LockHelper.IsCurrentlyLocked(__0))
                return;

            // Preserve the outer pack's explicit refusals and every child's native buying rules.
            if (contents.childItems.Any(child => __instance.clientBuyingIdList.Contains(child.identifier)) &&
                !__instance.IsClientRefusingItem(__0))
                __result = true;
        }

        private static void RecognizeIceCreamPack(GameItem __0, ref bool __result)
        {
            if (__0.identifier == IceCreamPackId) __result = true;
        }
    }
}
