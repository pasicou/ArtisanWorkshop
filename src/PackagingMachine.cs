using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal sealed class PackagingMachine
    {
        internal const string Id = "artisan_workshop_packaging_machine";
        private const long Price = 150;
        private const int InventoryColumns = 17;
        private const int InventoryRows = 10;

        private readonly GameGridInventory input = new GameGridInventory(InventoryColumns, InventoryRows);
        private readonly GameGridInventory output = new GameGridInventory(InventoryColumns, InventoryRows);
        private readonly GameItem machine;
        private GameItem pendingOutput;

        private struct BatchEntry
        {
            internal readonly GameItem Item;
            internal readonly GameInventory OriginalParent;
            internal readonly GameItem SourceContainer;

            internal BatchEntry(GameItem item, GameInventory originalParent, GameItem sourceContainer)
            {
                Item = item;
                OriginalParent = originalParent;
                SourceContainer = sourceContainer;
            }
        }

        private PackagingMachine()
        {
            var button = new MachineryButton(ModEntry.Text("打包", "Pack"));
            var window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.Panel(ModEntry.Text("投料", "Input"), input, "storage"),
                MachineHelper.Panel(null, button, "control"),
                MachineHelper.Panel(ModEntry.Text("成品", "Output"), output, "output"));
            machine = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            ModEntry.SetInventorySprite(machine, "packaging_machine");
            machine.name = ModEntry.Text("打包机", "Packaging Machine");
            machine.shortDescription = ModEntry.Text(
                "放入可打包的商品，再点击打包。", "Load compatible goods, then press Pack.");
            machine.unitValue = Price;
            machine.SetGameItemType("MACHINE");
            AudioHelper.InitMetalMachine(machine);
            machine.mayToggleSlotItemFunc = (item, _, __) => GeneralHelper.IsItemOwned(item);
            input.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(machine, item) && IsRecipeInput(item);
            output.mayInventoryAddItemFunc = (item, _) => item == pendingOutput;

            button.SetCallback(Pack);
        }

        internal static GameItem Create() => new PackagingMachine().machine;

        private static bool IsRecipeInput(GameItem item)
        {
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                if (recipe.Count <= 0) continue;
                if (recipe.Matches(item)) return true;
                if (recipe.MatchesSourceContainer(item) && HasPackableContents(recipe, item)) return true;
            }
            return false;
        }

        private static bool HasPackableContents(PackagingRecipe recipe, GameItem container)
        {
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(container))
            {
                if (IsPackableItem(recipe, child)) return true;
            }
            return false;
        }

        private static bool IsPackableItem(PackagingRecipe recipe, GameItem item)
        {
            if (!recipe.Matches(item) || !GeneralHelper.IsItemOwned(item)) return false;
            if ((recipe.ConsumesInputs || recipe.TargetCalories > 0) &&
                (item.unitCount != 1 || item.MaxNumRemove() < 1)) return false;
            return true;
        }

        private void Pack()
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || pendingOutput != null ||
                !GeneralHelper.IsItemEffectivelyOwned(machine)) return;

            while (TryPackNextBatch())
            {
                // Re-read the inventory after each successful batch.
            }
        }

        private bool TryPackNextBatch()
        {
            List<GameItem> candidates = input.childItems;
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                if (recipe.Count == 0 || !DirectoryMaster.Has<GameItem>(recipe.OutputId)) continue;
                if (recipe.TargetCalories == 0 && recipe.SourceContainerId == null && recipe.Count > candidates.Count) continue;
                List<BatchEntry> batch = recipe.TargetCalories > 0
                    ? CollectCalorieBatch(recipe, candidates)
                    : CollectBatch(recipe, candidates);
                if (batch == null) continue;
                return PackBatch(recipe, batch);
            }
            return false;
        }

        private static List<BatchEntry> CollectCalorieBatch(PackagingRecipe recipe, List<GameItem> candidates)
        {
            int target = recipe.TargetCalories;
            var eligible = candidates.Where(item => IsPackableItem(recipe, item))
                .Select(item => (Item: item, Calories: item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt()))
                .Where(entry => entry.Calories <= target)
                .OrderByDescending(entry => entry.Calories)
                .ToList();
            int minimum = (int)((target * 9L + 9) / 10);
            int limit = (int)Math.Min(target, eligible.Sum(entry => (long)entry.Calories));
            if (limit < minimum) return null;

            // Descending subtotals let each whole item contribute at most once.
            var lastItem = new int[limit + 1];
            for (int index = 0; index < eligible.Count; index++)
            {
                int calories = eligible[index].Calories;
                for (int sum = limit; sum >= calories; sum--)
                {
                    if (lastItem[sum] != 0) continue;
                    int previous = sum - calories;
                    if (previous == 0 || lastItem[previous] != 0) lastItem[sum] = index + 1;
                }
                if (lastItem[limit] != 0) break;
            }

            int best = limit;
            while (best >= minimum && lastItem[best] == 0) best--;
            if (best < minimum) return null;

            var batch = new List<BatchEntry>();
            for (int sum = best; sum > 0;)
            {
                var entry = eligible[lastItem[sum] - 1];
                batch.Add(new BatchEntry(entry.Item, entry.Item.parentInventory, null));
                sum -= entry.Calories;
            }
            batch.Reverse();
            return batch;
        }

        private static List<BatchEntry> CollectBatch(PackagingRecipe recipe, List<GameItem> candidates)
        {
            if (recipe.SourceContainerId == null)
            {
                var direct = new List<BatchEntry>(recipe.Count);
                foreach (GameItem item in candidates)
                {
                    if (!IsPackableItem(recipe, item)) continue;
                    direct.Add(new BatchEntry(item, item.parentInventory, null));
                    if (direct.Count == recipe.Count) return direct;
                }
                return null;
            }

            var containers = new List<(GameItem container, List<GameItem> items, int order)>();
            var loose = new List<GameItem>();
            int totalAvailable = 0;
            int order = 0;

            foreach (GameItem candidate in candidates)
            {
                if (!GeneralHelper.IsItemOwned(candidate)) continue;
                if (recipe.MatchesSourceContainer(candidate))
                {
                    var items = new List<GameItem>();
                    foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(candidate))
                    {
                        if (IsPackableItem(recipe, child)) items.Add(child);
                    }
                    if (items.Count > 0)
                    {
                        containers.Add((candidate, items, order++));
                        totalAvailable += items.Count;
                    }
                }
                else if (IsPackableItem(recipe, candidate))
                {
                    loose.Add(candidate);
                    totalAvailable++;
                }
            }

            if (totalAvailable < recipe.Count) return null;

            // Empty smaller source containers first so partially filled vials/kits are cleared and destroyed cleanly.
            containers.Sort((a, b) =>
            {
                int cmp = a.items.Count.CompareTo(b.items.Count);
                return cmp != 0 ? cmp : a.order.CompareTo(b.order);
            });

            var batch = new List<BatchEntry>(recipe.Count);
            foreach (var entry in containers)
            {
                foreach (GameItem child in entry.items)
                {
                    batch.Add(new BatchEntry(child, child.parentInventory, entry.container));
                    if (batch.Count == recipe.Count) return batch;
                }
            }
            foreach (GameItem item in loose)
            {
                batch.Add(new BatchEntry(item, item.parentInventory, null));
                if (batch.Count == recipe.Count) return batch;
            }
            return null;
        }

        private bool PackBatch(PackagingRecipe recipe, List<BatchEntry> batch)
        {
            GameItem pack = DirectoryMaster.Item(recipe.OutputId);
            bool finished = false;
            try
            {
                if (recipe.ConsumesInputs)
                {
                    var items = ExtractItems(batch);
                    CopyHighestHeat(items, pack);
                    if (recipe.OutputId == LargeWaterFilter.Id)
                        LargeWaterFilter.ApplyCombinedDurability(pack, items);
                }
                pendingOutput = pack;
                if (GraphUtils.TryAcceptAll(output, pack) != 0) return false;

                if (recipe.ConsumesInputs)
                {
                    foreach (BatchEntry entry in batch) entry.Item.Destroy();
                    DestroyEmptiedContainers(batch);
                    finished = true;
                    return true;
                }

                foreach (BatchEntry entry in batch)
                {
                    if (!TryMoveWholeItem(pack, entry.Item)) return false;
                }
                DestroyEmptiedContainers(batch);
                finished = true;
                return true;
            }
            finally
            {
                pendingOutput = null;
                if (!finished) RestoreInput(batch, pack);
            }
        }

        private static List<GameItem> ExtractItems(List<BatchEntry> batch)
        {
            var items = new List<GameItem>(batch.Count);
            foreach (BatchEntry entry in batch) items.Add(entry.Item);
            return items;
        }

        private static void DestroyEmptiedContainers(List<BatchEntry> batch)
        {
            HashSet<GameItem> touched = null;
            foreach (BatchEntry entry in batch)
            {
                if (entry.SourceContainer == null) continue;
                if (touched == null) touched = new HashSet<GameItem>();
                touched.Add(entry.SourceContainer);
            }
            if (touched == null) return;

            foreach (GameItem container in touched)
            {
                if (GraphUtils.FindAllChildrenType<GameItem>(container).Count == 0)
                {
                    container.CloseContentWindow();
                    container.Destroy();
                }
            }
        }

        private static void CopyHighestHeat(List<GameItem> batch, GameItem pack)
        {
            int heat = -1;
            foreach (GameItem item in batch)
            {
                if (StolenHelper.IsStolenItem(item)) heat = Math.Max(heat, StolenHelper.GetFoundChance(item));
            }
            if (heat >= 0) StolenHelper.SetHeat(pack, heat);
        }

        internal static bool TryMoveWholeItem(GraphNodeStorage destination, GameItem item)
        {
            SlotMarker slot = destination?.TryFindOneValidInventorySlot(item);
            int amount = item.unitCount;
            return slot != null && slot.targetItem == null && slot.numTransfer >= amount &&
                item.MaxNumRemove() >= amount && slot.TryAcceptOnce(amount) == amount;
        }

        private void RestoreInput(List<BatchEntry> batch, GameItem bag)
        {
            foreach (BatchEntry entry in batch)
            {
                GameItem item = entry.Item;
                GameInventory home = entry.OriginalParent ?? input;
                if (item.parentInventory == home || TryMoveWholeItem(home, item)) continue;
                if (home != input && (item.parentInventory == input || TryMoveWholeItem(input, item))) continue;

                // A native slot transfer can detach the item before rejecting it.
                if (item.parentInventory == null && !TryMoveWholeItem(bag, item))
                {
                    Debug.LogError("[ArtisanWorkshop] Could not reattach " + item.identifier + " after a failed transfer.");
                }
            }
            if (GraphUtils.FindAllChildrenType<GameItem>(bag).Count == 0) bag.Destroy();
        }
    }
}
