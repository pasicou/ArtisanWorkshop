using System;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackItemUse
    {
        private const string PatchId = ModEntry.Id + ".pack_item_use";
        private static readonly ConditionalWeakTable<GameItem, GameInventory> Contents =
            new ConditionalWeakTable<GameItem, GameInventory>();
        private static Harmony harmony;

        internal static void Track(GameItem pack, GameInventory inventory) => Contents.Add(pack, inventory);

        internal static bool TryGetContents(GameItem pack, out GameInventory inventory) =>
            Contents.TryGetValue(pack, out inventory);

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                Patch(patches, nameof(GameItem.MayTarget), nameof(MayTarget));
                Patch(patches, nameof(GameItem.CanTarget), nameof(CanTarget));
                Patch(patches, nameof(GameItem.Target), nameof(Target));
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

        private static void Patch(Harmony patches, string original, string prefix) =>
            patches.Patch(AccessTools.Method(typeof(GameItem), original, new[] { typeof(GameItem) }),
                prefix: new HarmonyMethod(typeof(PackItemUse), prefix));

        private static bool TryGetContents(GameItem pack, GameItem target, out GameInventory inventory)
        {
            if (!ModEntry.Enabled || DoubleClickUnpack.IsMarked(pack) || !TryGetContents(pack, out inventory) ||
                !IsLive(pack) || !IsLive(target) || pack.forceDisableUse)
            {
                inventory = null;
                return false;
            }

            for (var item = target; item != null; item = item.parentInventory?.GetParentItem())
                if (ReferenceEquals(item, pack)) return false;
            return GeneralHelper.IsItemEffectivelyOwned(pack);
        }

        private static bool IsLive(GameItem item) =>
            item != null && (!(item is GameItemElement element) || !element.IsDestroyed());

        private static bool IsSource(GameItem item, GameInventory inventory) =>
            IsLive(item) && ReferenceEquals(item.parentInventory, inventory) && item.unitCount > 0 &&
            item.mayThisTargetItemFunc != null && item.canThisTargetItemFunc != null &&
            item.onThisTargetItemFunc != null;

        private static bool MayTarget(GameItem __instance, GameItem __0, ref bool __result)
        {
            if (TryUseSealed(__instance, __0, requireCan: false, apply: false))
            {
                __result = true;
                return false;
            }
            if (!TryGetContents(__instance, __0, out var inventory)) return true;
            foreach (GameItem item in inventory.childItems)
            {
                if (!IsSource(item, inventory) || !item.MayTarget(__0)) continue;
                __result = true;
                return false;
            }
            return true;
        }

        private static bool CanTarget(GameItem __instance, GameItem __0, ref bool __result)
        {
            if (TryUseSealed(__instance, __0, requireCan: true, apply: false))
            {
                __result = true;
                return false;
            }
            if (!TryGetContents(__instance, __0, out var inventory)) return true;
            foreach (GameItem item in inventory.childItems)
            {
                if (!IsSource(item, inventory) || !item.MayTarget(__0) || !item.CanTarget(__0)) continue;
                __result = true;
                return false;
            }
            return true;
        }

        private static bool Target(GameItem __instance, GameItem __0)
        {
            if (TryUseSealed(__instance, __0, requireCan: true, apply: true)) return false;
            if (!TryGetContents(__instance, __0, out var inventory)) return true;
            bool usedContents = false;
            // childItems is a snapshot. Only revisit a stack when the previous use reduced its count.
            foreach (GameItem item in inventory.childItems)
            {
                while (IsSource(item, inventory) && TryGetContents(__instance, __0, out var current) &&
                    ReferenceEquals(current, inventory) && item.MayTarget(__0) && item.CanTarget(__0))
                {
                    int count = item.unitCount;
                    usedContents = true;
                    ItemBehaviourManager.current?.Target(item, __0);
                    if (IsSource(item, inventory) && IsLive(__0) && item.MayTarget(__0) && item.CanTarget(__0))
                        item.Target(__0);
                    if (item.unitCount >= count) break;
                }
            }
            return !usedContents;
        }

        private static bool IsEquipmentUse(string id, GameItem target)
        {
            switch (id)
            {
                case "scrap_metal":
                    return !target.IsID("small_bottled_water");
                case "junk":
                    return ReactorHelper.IsReactor(target);
                case "common_electronic":
                case "metal_ingot":
                    return true;
                case "printer_plastic":
                    return target.IsID(PackagingMachine.Id);
                default:
                    return false;
            }
        }

        private static bool TryUseSealed(GameItem item, GameItem target, bool requireCan, bool apply)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !IsLive(item) || !IsLive(target) ||
                item.forceDisableUse || ReferenceEquals(item, target) || !GeneralHelper.IsItemEffectivelyOwned(target) ||
                !MachinePackInput.TryOpen(item, out var pack))
                return false;

            foreach (var entry in pack.Entries)
            {
                if (entry.Quantity <= 0 || !IsEquipmentUse(entry.Identifier, target)) continue;
                GameItem restored = SealedPacks.InstantiateEntry(entry);
                if (!(restored is GameItemElement probe))
                {
                    restored?.Destroy();
                    continue;
                }
                try
                {
                    if (!probe.MayTarget(target) || (requireCan && !probe.CanTarget(target))) continue;
                    if (apply)
                    {
                        int before = probe.unitCount;
                        ItemBehaviourManager.current?.Target(probe, target);
                        try
                        {
                            if (!probe.IsDestroyed() && IsLive(target) && probe.MayTarget(target) && probe.CanTarget(target))
                                probe.Target(target);
                        }
                        finally
                        {
                            pack.SettleProbe(entry, probe, before);
                            pack.Finish();
                        }
                    }
                    return true;
                }
                finally
                {
                    if (!probe.IsDestroyed()) probe.Destroy();
                }
            }
            return false;
        }
    }
}
