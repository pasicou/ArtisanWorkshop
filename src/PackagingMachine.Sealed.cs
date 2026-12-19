using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        private static readonly ConditionalWeakTable<GameInventory, GameItem> PackingInputs =
            new ConditionalWeakTable<GameInventory, GameItem>();

        internal static bool IsPackingInput(GameInventory inventory)
        {
            while (inventory != null)
            {
                if (PackingInputs.TryGetValue(inventory, out _)) return true;
                inventory = inventory.GetParentItem()?.parentInventory;
            }
            return false;
        }

        private static bool IsFilledSealedPack(GameItem item) =>
            item != null && SealedPacks.IsRegisteredSealedId(item.identifier) &&
            SealedPacks.TryGetItemCount(item, out int count) && count > 0;

        private static bool CanSeal(PackagingRecipe recipe, GameItem item, GameInventory parent) =>
            parent != null && item != null && ReferenceEquals(item.parentInventory, parent) &&
            (!(item is GameItemElement element) || !element.IsDestroyed()) &&
            IsPackableItem(recipe, item) && item.unitCount > 0 && item.MayRemove() &&
            item.MaxNumRemove() >= item.unitCount && DirectoryMaster.Has<GameItem>(item.identifier);

        // What a hand may add to a sealed pack is what the machine would seal.
        internal static bool CanJoinSealedPack(PackagingRecipe recipe, GameItem item) =>
            item != null && (!(item is GameItemElement element) || !element.IsDestroyed()) &&
            IsPackableItem(recipe, item) && item.unitCount > 0 && DirectoryMaster.Has<GameItem>(item.identifier);

        private List<BatchEntry> CollectSealedBatch(PackagingRecipe recipe, List<GameItem> sources, int free,
            bool sameSpec, (string Id, string Atlas, string Sprite, int Cells)? specification = null)
        {
            var batch = new List<BatchEntry>();
            foreach (GameItem source in sources)
            {
                if (source.parentInventory != input || !GeneralHelper.IsItemOwned(source)) continue;
                if (recipe.MatchesSourceContainer(source))
                {
                    foreach (GameItem item in GraphUtils.FindAllChildrenType<GameItem>(source))
                    {
                        TakeLoose(item, source);
                        if (free == 0) return batch;
                    }
                }
                else
                {
                    TakeLoose(source, null);
                    if (free == 0) break;
                }
            }
            return batch.Count == 0 ? null : batch;

            void TakeLoose(GameItem item, GameItem source)
            {
                if (!CanSeal(recipe, item, item.parentInventory)) return;
                int cost = 1;
                if (recipe.UsesGridPacking)
                    cost = item.modifiedShape == null ? 0 : GridPacking.GetArea(item.modifiedShape);
                if (cost <= 0 || cost > free) return;

                if (sameSpec)
                {
                    if (string.IsNullOrEmpty(item.spriteAtlasPath) || string.IsNullOrEmpty(item.spritePath)) return;
                    var itemSpec = (item.identifier, item.spriteAtlasPath, item.spritePath, cost);
                    if (specification.HasValue && !specification.Value.Equals(itemSpec)) return;
                    specification = itemSpec;
                }

                free -= cost;
                batch.Add(new BatchEntry(item, item.parentInventory, source));
            }
        }

        private bool TryRefillSealedPack(bool sameSpec, ref TransferTiming timing)
        {
            if (!SealedPacks.IsReady) return false;
            List<GameItem> sources = input.childItems;
            if (sources.Count == 0) return false;
            foreach (GameItem target in output.childItems)
            {
                if (!ReferenceEquals(target.parentInventory, output) || !IsFilledSealedPack(target) ||
                    !GeneralHelper.IsItemOwned(machine, target)) continue;
                var recipe = PackagingRecipe.FindByOutputId(target.identifier);
                if (recipe == null || !SealedPacks.TryGetPayload(target, out var original) ||
                    !SealedPacks.TryGetCapacityUsed(recipe, original, out int used, allowFactory: false) ||
                    used >= SealedPacks.Capacity(target, recipe))
                    continue;

                int free = SealedPacks.Capacity(target, recipe) - used;
                bool matchSpec = sameSpec && recipe.UsesGridPacking;
                var specification = matchSpec ? GetSingleSpecification(original) : null;
                if (matchSpec && !specification.HasValue) continue;

                var result = new SealedPacks.SealedPayload();
                foreach (var entry in original.Entries)
                    if (entry.Quantity > 0) result.AddEntry(entry.Copy(entry.Quantity));

                foreach (GameItem source in sources)
                {
                    if (source.identifier != target.identifier || !ReferenceEquals(source.parentInventory, input) ||
                        !GeneralHelper.IsItemOwned(machine, source) || !source.MayRemove() ||
                        source.MaxNumRemove() < source.unitCount ||
                        !SealedPacks.TryGetPayload(source, out var donor)) continue;

                    var remaining = new SealedPacks.SealedPayload();
                    foreach (var entry in donor.Entries)
                    {
                        if (entry.Quantity <= 0) continue;
                        // A donor transfers saved entries directly without creating a GameItem for Matches.
                        if (recipe.RequiresBareGun && (entry.Descendants != null || !recipe.AcceptsIdentifier(entry.Identifier)))
                        {
                            remaining.AddEntry(entry.Copy(entry.Quantity));
                            continue;
                        }
                        int cost = !matchSpec || specification.Value.Equals(SealedPacks.GetSpecification(entry))
                            ? SealedPacks.EntryCapacity(recipe, entry, allowFactory: false) : 0;
                        int count = cost <= 0 ? 0 : Math.Min(entry.Quantity, free / cost);
                        if (count > 0)
                        {
                            // Its places were in the donor's window.
                            var moved = entry.Copy(count);
                            moved.Positions = null;
                            result.AddEntry(moved);
                            free -= cost * count;
                        }
                        if (count < entry.Quantity) remaining.AddEntry(entry.Copy(entry.Quantity - count));
                    }
                    if (remaining.TotalItemCount() == donor.TotalItemCount()) continue;
                    SealedPacks.WritePayload(target, result, recordOnly: true);
                    if (remaining.TotalItemCount() == 0) source.Destroy();
                    else SealedPacks.WritePayload(source, remaining, recordOnly: true);
                    return true;
                }

                var batch = CollectSealedBatch(recipe, sources, free, matchSpec, specification);
                if (batch == null) continue;
                long captureStarted = Stopwatch.GetTimestamp();
                try
                {
                    var added = SealedPacks.BuildPayloadFromItems(ExtractItems(batch));
                    if (added.TotalItemCount() != batch.Count) continue;
                    foreach (var entry in added.Entries) result.AddEntry(entry);
                    SealedPacks.WritePayload(target, result, recordOnly: true);
                }
                catch (InvalidOperationException error)
                {
                    UnityEngine.Debug.LogWarning("[ArtisanWorkshop] Refill cancelled: " + error.Message);
                    continue;
                }
                finally
                {
                    timing.MoveTicks += Stopwatch.GetTimestamp() - captureStarted;
                }
                DestroyBatchItems(batch, ref timing);
                return true;
            }
            return false;
        }

        private static (string Id, string Atlas, string Sprite, int Cells)? GetSingleSpecification(SealedPacks.SealedPayload payload)
        {
            (string Id, string Atlas, string Sprite, int Cells)? specification = null;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                var entrySpec = SealedPacks.GetSpecification(entry);
                if (entrySpec.Cells <= 0 || string.IsNullOrEmpty(entrySpec.Atlas) || string.IsNullOrEmpty(entrySpec.Sprite) ||
                    (specification.HasValue && !specification.Value.Equals(entrySpec))) return null;
                specification = entrySpec;
            }
            return specification;
        }
    }
}
