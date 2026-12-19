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
        private static Action reactorRepaired;
        private static Func<GameItem, int> reactorJunkLoss;

        internal static void Track(GameItem pack, GameInventory inventory) => Contents.Add(pack, inventory);

        internal static bool TryGetContents(GameItem pack, out GameInventory inventory) =>
            Contents.TryGetValue(pack, out inventory);

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                var repaired = AccessTools.Method(typeof(ReactorHelper), "OnRepaired", Type.EmptyTypes);
                reactorRepaired = repaired == null ? null :
                    (Action)Delegate.CreateDelegate(typeof(Action), repaired);
                var junkLoss = AccessTools.Method(typeof(ReactorHelper), "GetJunkMaxLoss", new[] { typeof(GameItem) });
                reactorJunkLoss = junkLoss == null ? null :
                    (Func<GameItem, int>)Delegate.CreateDelegate(typeof(Func<GameItem, int>), junkLoss);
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
            if (SealedPacks.CanAddToPack(__0, __instance) || PackCompactedMaterials.CanFillPack(__0, __instance) ||
                PackCompactedMaterials.MayCompact(__instance, __0) || MayUseSealed(__instance, __0))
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
            if (SealedPacks.CanAddToPack(__0, __instance) || PackCompactedMaterials.CanFillPack(__0, __instance) ||
                PackCompactedMaterials.CanCompact(__instance, __0) || MayUseSealed(__instance, __0))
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
            // A loose item dropped on a sealed pack joins it. A block of the game's compacted material
            // gives its units, and a compactor tool takes the pack's.
            if (SealedPacks.AddToPack(__0, __instance) || PackCompactedMaterials.FillPack(__0, __instance) ||
                PackCompactedMaterials.Compact(__instance, __0) || UseSealed(__instance, __0)) return false;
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

        private static bool CanUseSealedOn(GameItem item, GameItem target)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !IsLive(target) ||
                (!target.IsID(PackagingMachine.Id) && !ReactorHelper.IsReactor(target)) ||
                !IsLive(item) || item.parentInventory == null ||
                !SealedPacks.IsRegisteredSealedId(item.identifier) || item.forceDisableUse ||
                !GeneralHelper.IsItemEffectivelyOwned(item) || !GeneralHelper.IsItemEffectivelyOwned(target))
                return false;
            for (GameItem parent = target; parent != null; parent = parent.parentInventory?.GetParentItem())
                if (ReferenceEquals(parent, item)) return false;
            return true;
        }

        internal static bool MayUseSealed(GameItem item, GameItem target)
        {
            if (!CanUseSealedOn(item, target) || !SealedPacks.TryGetPayload(item, out var payload)) return false;
            foreach (var entry in payload.Entries)
                if (CanUseEntry(target, entry)) return true;
            return false;
        }

        private static bool CanUseEntry(GameItem target, SealedPacks.SealedEntry entry)
        {
            if (entry.Quantity <= 0 || entry.UnitCount <= 0 || entry.Descendants != null || !SealedPacks.IsLoaded(entry))
                return false;
            if (target.IsID(PackagingMachine.Id)) return PackagingMachine.CanUseSealedUpgradeMaterial(target, entry);
            return reactorRepaired != null && (entry.Identifier == "scrap_metal" || entry.Identifier == "junk") &&
                ReactorHelper.CanRepair(target);
        }

        private static bool UseSealed(GameItem item, GameItem target)
        {
            if (!CanUseSealedOn(item, target) || !MachinePackInput.TryOpen(item, out var pack)) return false;
            foreach (var entry in pack.Entries)
            {
                if (!CanUseEntry(target, entry)) continue;
                if (target.IsID(PackagingMachine.Id))
                    PackagingMachine.UseSealedUpgradeMaterial(target, pack, entry);
                else
                    RepairReactor(target, pack, entry);
                return true;
            }
            return false;
        }

        private static void RepairReactor(GameItem reactor, MachinePackInput pack, SealedPacks.SealedEntry entry)
        {
            // RepairWithScrap/Junk only use the source to destroy it. Reuse the original
            // repair gate and repair callback, and deduct the selected record in its place.
            bool junk = entry.Identifier == "junk";
            int max = ReactorHelper.GetMaxIntegrity(reactor);
            if (junk)
            {
                max = Math.Max(0, max - (reactorJunkLoss?.Invoke(reactor) ?? 5));
                reactor.ModifyTag("REACTOR_MAX_INTEGRITY_INT", state => state.Enable().SetInt(max));
            }
            int integrity = Math.Min(max, ReactorHelper.GetIntegrity(reactor) + (junk ? 30 : 60));
            reactor.ModifyTag("REACTOR_INTEGRITY_INT", state => state.Enable().SetInt(integrity));
            pack.Consume(entry, 1);
            pack.Finish();
            reactorRepaired();
        }
    }
}
