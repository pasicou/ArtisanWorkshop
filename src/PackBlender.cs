using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackBlender
    {
        private const string PatchId = ModEntry.Id + ".pack_blender";
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(MachineBlender), "SetupInputGrid",
                    new[] { typeof(GameGridInventory) }),
                    postfix: new HarmonyMethod(typeof(PackBlender), nameof(AllowBlendablePacksInInput)));
                patches.Patch(AccessTools.Method(typeof(ChemicalHelper), nameof(ChemicalHelper.BlendInto),
                    new[] { typeof(GameItem), typeof(GameItem), typeof(int) }),
                    prefix: new HarmonyMethod(typeof(PackBlender), nameof(BlendPackInto)) { priority = Priority.First });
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

        internal static void SyncStorePacks()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(isOwn: false))
            {
                if (item == null) continue;
                if (PackItemUse.TryGetContents(item, out _))
                {
                    // A pack that is still a container is no blender input, whatever an older version marked.
                    if (item.IsTag(ChemicalHelper.BLENDABLE_TAG)) item.DisableTag(ChemicalHelper.BLENDABLE_TAG);
                }
                else if (SealedPacks.TryGetPayload(item, out var payload))
                {
                    bool hasBlendable = false;
                    bool unknownBlendable = false;
                    foreach (var entry in payload.Entries)
                    {
                        if (entry.Quantity <= 0 || entry.Descendants != null) continue;
                        if (MachinePackInput.TryGetStoredTag(entry, ChemicalHelper.BLENDABLE_TAG, out var tag))
                            hasBlendable |= tag?.Enabled == true;
                        else
                            unknownBlendable = true;
                        if (hasBlendable) break;
                    }
                    if (hasBlendable && !item.IsTag(ChemicalHelper.BLENDABLE_TAG))
                        item.EnableTag(ChemicalHelper.BLENDABLE_TAG);
                    else if (!hasBlendable && !unknownBlendable && item.IsTag(ChemicalHelper.BLENDABLE_TAG))
                        item.DisableTag(ChemicalHelper.BLENDABLE_TAG);
                }
            }
        }

        internal static bool IsBlendablePack(GameItem item)
        {
            if (item == null) return false;
            if (SealedPacks.TryGetPayload(item, out var payload))
            {
                var parts = new List<(string, int)>();
                foreach (var entry in payload.Entries)
                    if (entry.Quantity > 0 && entry.Descendants == null && SealedPacks.IsLoaded(entry) &&
                        TryReadParts(entry, 1, parts)) return true;
                return false;
            }
            return false;
        }

        private static void AllowBlendablePacksInInput(GameGridInventory inputGrid)
        {
            if (inputGrid == null) return;
            var nativeFilter = inputGrid.mayInventoryAddItemFunc;
            inputGrid.mayInventoryAddItemFunc = (item, inv) =>
            {
                bool allowed = ModEntry.Enabled && item != null && SealedPacks.IsRegisteredSealedId(item.identifier)
                    ? CanInsertPack(item, inv)
                    : (nativeFilter?.InvokeAllReduce(item, inv, InvokeFuncExtensions.BoolReduceOR) ?? false) || CanInsertPack(item, inv);
                BlenderDiagnostics.RecordInput(item, allowed ? "filter-allowed" : "filter-rejected");
                return allowed;
            };
            inputGrid.onSlotAddItemEndFunc += (item, _, __) => BlenderDiagnostics.RecordInput(item, "placed");
        }

        private static bool CanInsertPack(GameItem item, GameInventory inventory)
        {
            if (!ModEntry.Enabled || item == null || !GeneralHelper.IsItemOwned(item)) return false;
            var parent = inventory?.GetParentItem();
            return (parent == null || GeneralHelper.IsItemOwned(parent)) && IsBlendablePack(item);
        }

        private static bool BlendPackInto(GameItem __0, GameItem __1, int __2)
        {
            if (!ModEntry.Enabled || __0 == null || __1 == null || !MachinePackInput.TryRead(__0, out _))
                return true;
            if (MachinePackInput.TryOpen(__0, out var sealedInput))
                BlendSealedPack(sealedInput, __1, __2);
            return false;
        }

        // The items that fit whole are poured together. The game pours each in ten rounds, but as long as nothing
        // runs over, the amounts just add up and the temperature mixes to the same. Only an item that overfills
        // the container is poured the game's way, since then the rounds decide what runs over.
        private static void BlendSealedPack(MachinePackInput input, GameItem liquidContainer, int loss)
        {
            // Counted here, not asked again: a mod can hold the liquids back until all items of a drop are in.
            long free = (long)WaterHelper.GetTotalCapacity(liquidContainer) - WaterHelper.GetCurrentCapacityUL(liquidContainer);
            if (free <= 0) return;
            double keepRatio = 1.0 - Math.Max(0, Math.Min(100, loss)) / 100.0;
            var parts = new List<(string id, int amount)>();
            var order = new List<string>();
            var sums = new Dictionary<string, int>(StringComparer.Ordinal);
            var used = new List<(SealedPacks.SealedEntry Entry, int Count)>();
            foreach (var entry in input.Entries)
            {
                if (entry.Quantity <= 0 || entry.Descendants != null || !TryReadParts(entry, keepRatio, parts))
                    continue;
                long volume = 0;
                foreach (var part in parts) volume += part.amount;
                int whole = volume == 0 ? entry.Quantity : (int)Math.Min(entry.Quantity, free / volume);
                if (whole > 0)
                {
                    foreach (var part in parts)
                    {
                        if (!sums.TryGetValue(part.id, out int sum)) order.Add(part.id);
                        sums[part.id] = sum + part.amount * whole;
                    }
                    free -= volume * whole;
                    used.Add((entry, whole));
                }
                if (free == 0) break;
                if (whole == entry.Quantity) continue;
                PourSums(liquidContainer, order, sums);
                PourInRounds(liquidContainer, parts);
                used.Add((entry, 1));
                order.Clear();
                break;
            }
            PourSums(liquidContainer, order, sums);
            try
            {
                foreach (var (entry, count) in used) input.Consume(entry, count);
            }
            finally
            {
                input.Finish();
            }
        }

        private static void PourSums(GameItem liquidContainer, List<string> order, Dictionary<string, int> sums)
        {
            foreach (string id in order) WaterHelper.AddLiquid(liquidContainer, id, sums[id]);
        }

        // As ChemicalHelper.BlendInto pours one item.
        private static void PourInRounds(GameItem liquidContainer, List<(string id, int amount)> parts)
        {
            const int rounds = 10;
            for (int round = 0; round < rounds; round++)
                foreach (var part in parts)
                {
                    int amount = part.amount / rounds + (round < part.amount % rounds ? 1 : 0);
                    if (amount > 0) WaterHelper.AddLiquid(liquidContainer, part.id, amount);
                }
            WaterHelper.RemoveExcessLiquid(liquidContainer);
        }

        private static bool TryReadParts(SealedPacks.SealedEntry entry, double keepRatio, List<(string id, int amount)> parts)
        {
            parts.Clear();
            if (!MachinePackInput.HasStoredTag(entry, ChemicalHelper.BLENDABLE_TAG)) return false;
            ContraceptiveRecipe.TryGetYeastAddition(entry.Identifier, out string yeastId, out int yeastVolume);
            foreach (Liquid liquid in Liquid.Liquids)
            {
                int raw;
                if (liquid.identifier == yeastId)
                    raw = yeastVolume;
                else
                {
                    if (!MachinePackInput.TryGetStoredTag(entry, liquid.currentPart, out var tag)) return false;
                    raw = tag?.IntValue ?? 0;
                }
                int kept = (int)Math.Round(raw * keepRatio, MidpointRounding.AwayFromZero);
                if (kept > 0) parts.Add((liquid.identifier, kept));
            }
            return true;
        }
    }
}
