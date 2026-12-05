using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackTrashProtection
    {
        private const string PatchId = ModEntry.Id + ".pack_trash_protection";
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            patches.Patch(AccessTools.Method(typeof(PlayerStore), "IsKeptInTrash", new[] { typeof(GameItem) }),
                postfix: new HarmonyMethod(typeof(PackTrashProtection), nameof(KeepWorkshopPackContents)));
            harmony = patches;
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        private static void KeepWorkshopPackContents(GameItem __0, ref bool __result)
        {
            if (__result || !ModEntry.Enabled) return;
            // As in the native check, an unrelated container stops the search.
            __result = GraphUtils.FindParentType<GameItem>(__0,
                parent => parent.IsID("smuggler_bay_mod"), PackHeat.IsWorkshopPack) != null;
        }
    }
}
