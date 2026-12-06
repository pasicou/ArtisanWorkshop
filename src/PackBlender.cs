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
                    foreach (var entry in payload.Entries)
                    {
                        if (entry.Quantity > 0 && entry.Descendants == null && entry.HasTag(ChemicalHelper.BLENDABLE_TAG))
                        {
                            hasBlendable = true;
                            break;
                        }
                    }
                    if (hasBlendable && !item.IsTag(ChemicalHelper.BLENDABLE_TAG))
                        item.EnableTag(ChemicalHelper.BLENDABLE_TAG);
                    else if (!hasBlendable && item.IsTag(ChemicalHelper.BLENDABLE_TAG))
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
                foreach (var entry in payload.Entries)
                    if (entry.Quantity > 0 && entry.Descendants == null && entry.HasTag(ChemicalHelper.BLENDABLE_TAG)) return true;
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
                bool allowed = (nativeFilter?.InvokeAllReduce(item, inv, InvokeFuncExtensions.BoolReduceOR) ?? false) ||
                    CanInsertPack(item, inv);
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
            if (!ModEntry.Enabled || __0 == null || __1 == null) return true;
            if (PackItemUse.TryGetContents(__0, out var contents))
            {
                BlendContainerPack(__0, contents, __1, __2);
                return false;
            }
            if (SealedPacks.TryGetPayload(__0, out var payload))
            {
                BlendSealedPack(__0, payload, __1, __2);
                return false;
            }
            return true;
        }

        private static void BlendContainerPack(GameItem pack, GameInventory contents, GameItem liquidContainer, int loss)
        {
            long freeCapacity = Math.Max(0L, (long)WaterHelper.GetTotalCapacity(liquidContainer) -
                WaterHelper.GetCurrentCapacityUL(liquidContainer));
            if (freeCapacity <= 0L) return;

            double keepRatio = 1.0 - Math.Max(0, Math.Min(100, loss)) / 100.0;
            var liquidOrder = new List<string>();
            var totals = new Dictionary<string, long>(StringComparer.Ordinal);
            var consumed = new List<GameItem>();
            long accumulated = 0L;

            foreach (GameItem child in new List<GameItem>(contents.childItems))
            {
                if (child == null || !child.IsTag(ChemicalHelper.BLENDABLE_TAG)) continue;

                long itemVolume = 0L;
                foreach (Liquid liquid in Liquid.Liquids)
                {
                    int raw = child.GetTagReadonly(liquid.currentPart).GetInt();
                    if (raw <= 0) continue;
                    int kept = (int)Math.Round(raw * keepRatio, MidpointRounding.AwayFromZero);
                    if (kept <= 0) continue;
                    Accumulate(liquidOrder, totals, liquid.identifier, kept);
                    itemVolume += kept;
                }
                if (ContraceptiveRecipe.TryGetYeastAddition(child.identifier, out string yeastId, out int yeastVol))
                {
                    int kept = (int)Math.Round(yeastVol * keepRatio, MidpointRounding.AwayFromZero);
                    if (kept > 0)
                    {
                        Accumulate(liquidOrder, totals, yeastId, kept);
                        itemVolume += kept;
                    }
                }

                consumed.Add(child);
                accumulated += itemVolume;
                if (accumulated >= freeCapacity) break;
            }

            if (consumed.Count == 0) return;
            PourOnce(liquidContainer, liquidOrder, totals);

            foreach (GameItem child in consumed)
                child.Destroy();

            SyncContainerBlendable(pack, contents);
            if (contents.childItems.Count == 0 && Options.DiscardEmptyPacks)
                pack.Destroy();
            else
                pack.Validate();
        }

        private static void BlendSealedPack(GameItem pack, SealedPacks.SealedPayload payload, GameItem liquidContainer, int loss)
        {
            long freeCapacity = Math.Max(0L, (long)WaterHelper.GetTotalCapacity(liquidContainer) -
                WaterHelper.GetCurrentCapacityUL(liquidContainer));
            if (freeCapacity <= 0L) return;

            double keepRatio = 1.0 - Math.Max(0, Math.Min(100, loss)) / 100.0;
            var liquidOrder = new List<string>();
            var totals = new Dictionary<string, long>(StringComparer.Ordinal);
            long accumulated = 0L;
            bool consumedAny = false;

            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.Descendants != null || !entry.HasTag(ChemicalHelper.BLENDABLE_TAG)) continue;

                var unitParts = new List<(string id, int amount)>();
                long unitVolume = 0L;
                GameItem probe = null;
                try
                {
                    probe = SealedPacks.InstantiateEntry(entry, isOwned: true);
                    if (probe != null)
                    {
                        foreach (Liquid liquid in Liquid.Liquids)
                        {
                            int raw = probe.GetTagReadonly(liquid.currentPart).GetInt();
                            if (raw <= 0) continue;
                            int kept = (int)Math.Round(raw * keepRatio, MidpointRounding.AwayFromZero);
                            if (kept <= 0) continue;
                            unitParts.Add((liquid.identifier, kept));
                            unitVolume += kept;
                        }
                    }
                }
                finally
                {
                    probe?.Destroy();
                }

                if (ContraceptiveRecipe.TryGetYeastAddition(entry.Identifier, out string yeastId, out int yeastVol))
                {
                    int kept = (int)Math.Round(yeastVol * keepRatio, MidpointRounding.AwayFromZero);
                    if (kept > 0)
                    {
                        unitParts.Add((yeastId, kept));
                        unitVolume += kept;
                    }
                }

                long remainingCap = Math.Max(0L, freeCapacity - accumulated);
                int take;
                if (unitVolume <= 0L)
                    take = entry.Quantity;
                else
                    take = remainingCap <= 0L
                        ? 0
                        : (int)Math.Min(entry.Quantity, (remainingCap + unitVolume - 1L) / unitVolume);

                if (take <= 0) break;

                foreach (var part in unitParts)
                    Accumulate(liquidOrder, totals, part.id, (long)part.amount * take);

                accumulated += unitVolume * take;
                payload.SetQuantity(entry, entry.Quantity - take);
                consumedAny = true;
                if (accumulated >= freeCapacity) break;
            }

            if (!consumedAny) return;
            PourOnce(liquidContainer, liquidOrder, totals);

            payload.RemoveDepletedEntries();
            if (payload.TotalItemCount() <= 0)
                pack.Destroy();
            else
                SealedPacks.WritePayload(pack, payload);
        }

        private static void Accumulate(List<string> order, Dictionary<string, long> totals, string liquidId, long amount)
        {
            if (amount <= 0L || string.IsNullOrEmpty(liquidId)) return;
            if (!totals.TryGetValue(liquidId, out long current))
                order.Add(liquidId);
            totals[liquidId] = current + amount;
        }

        private static void PourOnce(GameItem liquidContainer, List<string> order, Dictionary<string, long> totals)
        {
            if (order.Count == 0) return;
            foreach (string liquidId in order)
            {
                long amount = totals[liquidId];
                if (amount > 0L)
                    WaterHelper.AddLiquid(liquidContainer, liquidId, (int)Math.Min(int.MaxValue, amount));
            }
            WaterHelper.RemoveExcessLiquid(liquidContainer);
        }
    }
}
