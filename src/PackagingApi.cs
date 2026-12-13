using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ArtisanWorkshop
{
    internal static class PackagingApi
    {
        private const string PrimaryInputKey = "packaging.primary-input.v1";
        private const string OutputsKey = "packaging.outputs.v1";
        private const string ContentsKey = "packaging.contents.v1";
        private const string FillRatioKey = "packaging.fill.ratio.v1";
        private const string FillItemsKey = "packaging.fill.items.v1";
        private const string FillCellsKey = "packaging.fill.cells.v1";
        private const string ExactBuyerChecksKey = "packaging.buyer-check.exact.v1";
        private static readonly IReadOnlyDictionary<string, long> EmptyContents =
            new ReadOnlyDictionary<string, long>(new Dictionary<string, long>(StringComparer.Ordinal));

        internal static void Register()
        {
            ModHelper.Expose(ModEntry.Id, PrimaryInputKey, (Func<string, string>)GetPrimaryInput);
            ModHelper.Expose(ModEntry.Id, OutputsKey, (Func<string, string[]>)GetOutputs);
            ModHelper.Expose(ModEntry.Id, ContentsKey,
                (Func<GameItem, IReadOnlyDictionary<string, long>>)GetContents);
            ModHelper.Expose(ModEntry.Id, FillRatioKey, (Func<GameItem, double?>)GetFillRatio);
            ModHelper.Expose(ModEntry.Id, FillItemsKey,
                (Func<GameItem, (int Used, int Capacity)?>)(item => GetFill(item, usesCells: false)));
            ModHelper.Expose(ModEntry.Id, FillCellsKey,
                (Func<GameItem, (int Used, int Capacity)?>)(item => GetFill(item, usesCells: true)));
            ModHelper.Expose(ModEntry.Id, ExactBuyerChecksKey,
                (Action<string, bool>)SealedPacks.SetExactBuyerChecks);
        }

        internal static void Unregister()
        {
            ModHelper.Expose(ModEntry.Id, PrimaryInputKey, null);
            ModHelper.Expose(ModEntry.Id, OutputsKey, null);
            ModHelper.Expose(ModEntry.Id, ContentsKey, null);
            ModHelper.Expose(ModEntry.Id, FillRatioKey, null);
            ModHelper.Expose(ModEntry.Id, FillItemsKey, null);
            ModHelper.Expose(ModEntry.Id, FillCellsKey, null);
            ModHelper.Expose(ModEntry.Id, ExactBuyerChecksKey, null);
        }

        private static string GetPrimaryInput(string outputId) =>
            ModEntry.Enabled ? PackagingRecipe.FindByOutputId(outputId)?.InputId : null;

        private static string[] GetOutputs(string inputId)
        {
            if (!ModEntry.Enabled || !PackagingRecipe.IsLoaded) return null;
            var inputs = PackagingRecipe.InputRecipes(inputId);
            var containers = PackagingRecipe.SourceContainerRecipes(inputId);
            if (inputs.Count == 0 && containers.Count == 0) return Array.Empty<string>();
            var outputs = new HashSet<string>(StringComparer.Ordinal);
            AddOutputs(outputs, inputs);
            AddOutputs(outputs, containers);
            var result = new string[outputs.Count];
            outputs.CopyTo(result);
            Array.Sort(result, StringComparer.Ordinal);
            return result;
        }

        private static void AddOutputs(HashSet<string> outputs, IReadOnlyList<PackagingRecipe> recipes)
        {
            foreach (PackagingRecipe recipe in recipes)
            {
                outputs.Add(recipe.OutputId);
                if (recipe.SealedOutputId != null) outputs.Add(recipe.SealedOutputId);
            }
        }

        private static bool TryReadPack(GameItem item, out GameInventory inventory, out SealedPacks.SealedPayload payload)
        {
            inventory = null;
            payload = null;
            if (!ModEntry.Enabled || SaveManager.IsDecoding || item == null ||
                (item is GameItemElement element && element.IsDestroyed())) return false;
            bool sealedPack = SealedPacks.IsRegisteredSealedId(item.identifier);
            if ((sealedPack || !item.IsTag(SealedPacks.PayloadTag)) && PackContentsView.TryRead(item, out var view))
            {
                inventory = view.Inventory;
                payload = view.Payload;
                return true;
            }

            if (sealedPack && !item.IsTag(SealedPacks.PayloadTag))
                return true;
            if (!PackHeat.IsWorkshopNativePack(item)) return false;

            var grids = GraphUtils.FindAllChildrenType<GameGridInventory>(item);
            if (grids.Count != 1) return false;
            inventory = grids[0];
            return true;
        }

        private static IReadOnlyDictionary<string, long> GetContents(GameItem item)
        {
            if (!TryReadPack(item, out var inventory, out var payload)) return null;
            if (inventory != null) return ReadInventory(inventory);
            return payload == null ? EmptyContents : ReadPayload(payload);
        }

        private static double? GetFillRatio(GameItem item)
        {
            var fill = GetFill(item);
            if (!fill.HasValue || fill.Value.Capacity <= 0) return null;
            var (used, capacity) = fill.Value;
            return Math.Min(1d, (double)used / capacity);
        }

        private static (int Used, int Capacity)? GetFill(GameItem item, bool? usesCells = null)
        {
            var recipe = PackagingRecipe.FindByOutputId(item?.identifier);
            if (recipe == null || recipe.ConsumesInputs ||
                (usesCells.HasValue && usesCells.Value != recipe.UsesGridPacking)) return null;
            if (!TryReadPack(item, out var inventory, out var payload)) return null;

            if (inventory == null)
            {
                int used = 0;
                if (payload != null && !SealedPacks.TryGetCapacityUsed(recipe, payload, out used, allowFactory: false))
                    return null;
                return (used, recipe.SealedCapacity);
            }

            if (!recipe.UsesGridPacking) return (inventory.childItems.Count, recipe.Count);
            if (!(inventory is GameGridInventory grid) || grid.inventoryShape == null) return null;

            GridShape shape = grid.inventoryShape;
            int capacity = 0;
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    if (shape.Get(x, y) == 0) capacity++;

            int occupied = 0;
            foreach (GameItem child in inventory.childItems)
            {
                if (child?.modifiedShape == null) return null;
                occupied += GridPacking.GetArea(child.modifiedShape);
            }
            return (occupied, capacity);
        }

        private static IReadOnlyDictionary<string, long> ReadInventory(GameInventory inventory)
        {
            var counts = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (GameItem child in inventory.childItems)
            {
                if (child == null) continue;
                if (string.IsNullOrEmpty(child.identifier)) return null;
                AddUnits(counts, child.identifier, Math.Max(1, child.unitCount));
            }
            return Snapshot(counts);
        }

        private static IReadOnlyDictionary<string, long> ReadPayload(SealedPacks.SealedPayload payload)
        {
            var counts = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (SealedPacks.SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                if (string.IsNullOrEmpty(entry.Identifier)) return null;
                AddUnits(counts, entry.Identifier, (long)entry.Quantity * Math.Max(1, entry.UnitCount));
            }
            return Snapshot(counts);
        }

        private static void AddUnits(Dictionary<string, long> counts, string id, long units)
        {
            counts.TryGetValue(id, out long count);
            counts[id] = count + units;
        }

        private static IReadOnlyDictionary<string, long> Snapshot(Dictionary<string, long> counts) =>
            counts.Count == 0 ? EmptyContents : new ReadOnlyDictionary<string, long>(counts);
    }
}
