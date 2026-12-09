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
            if (MayUseSealed(__instance, __0))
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
            if (MayUseSealed(__instance, __0))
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
            if (UseSealed(__instance, __0)) return false;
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

        private static bool CanUseEntry(GameItem pack, SealedPacks.SealedEntry entry, GameItem target)
        {
            if (entry.Quantity <= 0 || entry.UnitCount <= 0) return false;
            if (target.IsID(PackagingMachine.Id))
                return PackagingMachine.CanUseSealedUpgradeMaterial(target, entry);

            switch (entry.Identifier)
            {
                case "scrap_metal":
                    return !target.IsID("small_bottled_water") && MaterialDirectory.CanScrapMetalTargetItem(pack, target);
                case "junk":
                    return ReactorHelper.CanRepair(target);
                case "common_electronic":
                    return ModuleHelper.CanElectronicPartTarget(pack, target);
                case "metal_ingot":
                    return MaterialDirectory.CanIngotTarget(pack, target);
                default:
                    return false;
            }
        }

        private static bool CanUseSealedOn(GameItem item, GameItem target)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !IsLive(item) || item.parentInventory == null ||
                !SealedPacks.IsRegisteredSealedId(item.identifier) || item.forceDisableUse || !IsLive(target) ||
                !GeneralHelper.IsItemEffectivelyOwned(item) || !GeneralHelper.IsItemEffectivelyOwned(target))
                return false;
            for (GameItem parent = target; parent != null; parent = parent.parentInventory?.GetParentItem())
                if (ReferenceEquals(parent, item)) return false;
            return true;
        }

        private static bool MayUseSealed(GameItem item, GameItem target)
        {
            if (!CanUseSealedOn(item, target) || !SealedPacks.TryGetPayload(item, out var payload)) return false;
            foreach (var entry in payload.Entries)
                if (CanUseEntry(item, entry, target)) return true;
            return false;
        }

        private static bool UseSealed(GameItem item, GameItem target)
        {
            if (!CanUseSealedOn(item, target) || !MachinePackInput.TryOpen(item, out var pack)) return false;
            foreach (var entry in pack.Entries)
            {
                if (!CanUseEntry(item, entry, target)) continue;
                if (target.IsID(PackagingMachine.Id))
                {
                    PackagingMachine.UseSealedUpgradeMaterial(target, pack, entry);
                    return true;
                }

                // Original device actions consume or inspect a GameItem. Restore only the selected entry on drop.
                GameItem restored = SealedPacks.InstantiateEntry(entry);
                if (!(restored is GameItemElement probe))
                {
                    restored?.Destroy();
                    continue;
                }
                try
                {
                    if (!probe.MayTarget(target) || !probe.CanTarget(target)) continue;
                    int before = probe.unitCount;
                    try
                    {
                        ItemBehaviourManager.current?.Target(probe, target);
                        if (!probe.IsDestroyed() && IsLive(target) && probe.MayTarget(target) && probe.CanTarget(target))
                            probe.Target(target);
                    }
                    finally
                    {
                        pack.SettleProbe(entry, probe, before);
                        pack.Finish();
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
