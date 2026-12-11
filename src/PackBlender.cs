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

        internal static void SyncContainerBlendable(GameItem pack, GameInventory contents)
        {
            if (pack == null || contents == null) return;
            bool hasBlendable = false;
            foreach (GameItem child in contents.childItems)
            {
                if (child != null && child.IsTag(ChemicalHelper.BLENDABLE_TAG))
                {
                    hasBlendable = true;
                    break;
                }
            }
            if (hasBlendable)
            {
                if (!pack.IsTag(ChemicalHelper.BLENDABLE_TAG))
                    pack.EnableTag(ChemicalHelper.BLENDABLE_TAG);
            }
            else if (pack.IsTag(ChemicalHelper.BLENDABLE_TAG))
            {
                pack.DisableTag(ChemicalHelper.BLENDABLE_TAG);
            }
        }

        internal static void SyncStorePacks()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(isOwn: false))
            {
                if (item == null) continue;
                if (PackItemUse.TryGetContents(item, out var contents))
                {
                    SyncContainerBlendable(item, contents);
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
            if (PackItemUse.TryGetContents(item, out var contents))
            {
                foreach (GameItem child in contents.childItems)
                    if (child != null && child.IsTag(ChemicalHelper.BLENDABLE_TAG)) return true;
                return false;
            }
            if (SealedPacks.TryGetPayload(item, out var payload))
            {
                var parts = new List<(string, int)>();
                foreach (var entry in payload.Entries)
                    if (entry.Quantity > 0 && entry.Descendants == null && TryReadParts(entry, 1, parts)) return true;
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
            if (!ModEntry.Enabled || __0 == null || __1 == null || !MachinePackInput.TryRead(__0, out var input))
                return true;
            if (input.Contents != null)
                BlendContainerPack(__0, input.Contents, __1, __2);
            else if (MachinePackInput.TryOpen(__0, out var sealedInput))
                BlendSealedPack(sealedInput, __1, __2);
            return false;
        }

        private static void BlendContainerPack(GameItem pack, GameInventory contents, GameItem liquidContainer, int loss)
        {
            foreach (GameItem child in new List<GameItem>(contents.childItems))
            {
                if (WaterHelper.IsFull(liquidContainer)) break;
                if (child != null && child.IsTag(ChemicalHelper.BLENDABLE_TAG))
                    ChemicalHelper.BlendInto(child, liquidContainer, loss);
            }

            SyncContainerBlendable(pack, contents);
            if (contents.childItems.Count == 0 && Options.DiscardEmptyPacks)
                pack.Destroy();
            else
                pack.Validate();
        }

        private static void BlendSealedPack(MachinePackInput input, GameItem liquidContainer, int loss)
        {
            double keepRatio = 1.0 - Math.Max(0, Math.Min(100, loss)) / 100.0;
            var parts = new List<(string id, int amount)>();
            try
            {
                foreach (var entry in input.Entries)
                {
                    if (WaterHelper.IsFull(liquidContainer)) break;
                    if (entry.Quantity <= 0 || entry.Descendants != null || !TryReadParts(entry, keepRatio, parts))
                        continue;

                    while (entry.Quantity > 0 && !WaterHelper.IsFull(liquidContainer))
                    {
                        // BlendInto distributes each item's rounded amount over ten rounds, then trims.
                        const int rounds = 10;
                        for (int round = 0; round < rounds; round++)
                        foreach (var part in parts)
                        {
                            int amount = part.amount / rounds + (round < part.amount % rounds ? 1 : 0);
                            if (amount > 0) WaterHelper.AddLiquid(liquidContainer, part.id, amount);
                        }
                        WaterHelper.RemoveExcessLiquid(liquidContainer);
                        input.Consume(entry, 1);
                    }
                }
            }
            finally
            {
                input.Finish();
            }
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
