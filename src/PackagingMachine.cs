using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        internal const string Id = "artisan_workshop_packaging_machine";
        private const long Price = 150;
        private const int InventoryColumns = 18;
        private const int InventoryRows = 10;
        private static readonly ConditionalWeakTable<GameItem, GameSlotInventory> ManualSlots =
            new ConditionalWeakTable<GameItem, GameSlotInventory>();

        private readonly GameGridInventory input;
        private readonly GameGridInventory output;
        private readonly GameSlotInventory manual;
        private readonly MachineryPanel powerPanel;
        private readonly GameItem machine;
        private GameItem pendingOutput;
        private int packingGeneration = -1;
        private int inputRevision;

        private struct TransferTiming
        {
            internal long CheckTicks;
            internal long MoveTicks;
            internal long OutputTicks;
        }

        private struct BatchEntry
        {
            internal readonly GameItem Item;
            internal readonly GameInventory OriginalParent;
            internal readonly GameItem SourceContainer;
            internal readonly GridShape PlannedShape;
            internal readonly GridShape OriginalShape;

            internal BatchEntry(GameItem item, GameInventory originalParent, GameItem sourceContainer, GridShape plannedShape = null)
            {
                Item = item;
                OriginalParent = originalParent;
                SourceContainer = sourceContainer;
                PlannedShape = plannedShape;
                OriginalShape = plannedShape == null ? null : item.modifiedShape.Clone();
            }
        }

        private sealed class ShapeGroup
        {
            internal readonly string Key;
            internal readonly GridShape Shape;
            internal readonly int Area;
            internal readonly List<GameItem> Items = new List<GameItem>();

            internal ShapeGroup(string key, GridShape shape, int area)
            {
                Key = key;
                Shape = shape;
                Area = area;
            }
        }

        private sealed class GridStock
        {
            private readonly ShapeGroup[] groups;
            internal readonly int[] Available;
            internal readonly GridPackingTemplates.Selection Templates;
            internal readonly GridPacking Solver;

            internal GridStock(PackagingRecipe recipe, GameInventory input, List<GameItem> candidates)
            {
                var grouped = new Dictionary<string, ShapeGroup>();
                foreach (GameItem item in candidates)
                {
                    if (item.parentInventory != input || !IsPackableItem(recipe, item)) continue;
                    GridShape shape = item.modifiedShape;
                    if (shape == null || shape.GetOutsideBounds() != 0 ||
                        ((shape.width > recipe.Width || shape.height > recipe.Height) &&
                         (shape.height > recipe.Width || shape.width > recipe.Height))) continue;
                    string key = GridPacking.ShapeKey(shape);
                    if (!grouped.TryGetValue(key, out ShapeGroup group))
                    {
                        int area = GridPacking.GetArea(shape);
                        if (area == 0) continue;
                        group = new ShapeGroup(key, shape, area);
                        grouped.Add(key, group);
                    }
                    group.Items.Add(item);
                }

                groups = grouped.Values.OrderByDescending(group => group.Area)
                    .ThenBy(group => group.Key, StringComparer.Ordinal).ToArray();
                Available = groups.Select(group => group.Items.Count).ToArray();
                if (groups.Length != 0)
                {
                    string[] keys = groups.Select(group => group.Key).ToArray();
                    Templates = GridPackingTemplates.Bind(recipe.Width, recipe.Height, keys);
                    if (Templates == null)
                        Solver = recipe.GetGridPacking(keys, groups.Select(group => group.Shape).ToArray(),
                            groups.Select(group => group.Area).ToArray());
                }
            }

            internal List<BatchEntry> Plan(PackagingRecipe recipe, GameInventory input, GridPacking.Placement[] layout)
            {
                var counts = (int[])Available.Clone();
                var batch = new List<BatchEntry>(layout.Length);
                foreach (GridPacking.Placement placement in layout)
                {
                    ShapeGroup group = groups[placement.Kind];
                    GameItem item = group.Items[--counts[placement.Kind]];
                    if (item.parentInventory != input || !IsPackableItem(recipe, item) ||
                        item.modifiedShape == null || GridPacking.ShapeKey(item.modifiedShape) != group.Key) return null;
                    var shape = new GridShapeBuilder(item.modifiedShape)
                        .SetTransform(placement.X, placement.Y, placement.Flipped, placement.Orientation);
                    batch.Add(new BatchEntry(item, input, null, shape));
                }
                return batch;
            }
        }

        private PackagingMachine()
        {
            bool hardcore = Options.HardcorePackingActive;
            int width = hardcore ? HardcoreStartingSize : InventoryColumns;
            int height = hardcore ? HardcoreStartingSize : InventoryRows;
            input = new GameGridInventory(width, height);
            output = new GameGridInventory(width, height);
            battery = new GameSlotInventory();
            manual = new GameSlotInventory();
            var button = new MachineryButton(ModEntry.Text("打包", "Pack"));
            var inputPanel = MachineHelper.Panel(ModEntry.Text("投料", "Input"), input, "storage");
            var controlPanel = MachineHelper.Panel(null, button, "control");
            var outputPanel = MachineHelper.Panel(ModEntry.Text("成品", "Output"), output, "output");
            powerPanel = MachineHelper.PowerPanel(battery);
            var notePanel = MachineHelper.NotePanel(manual);
            var window = MachineHelper.CreateMachineryWindow(true, new[] { 0, 3, 1, 2, 4 },
                inputPanel, controlPanel, outputPanel, powerPanel, notePanel);
            machine = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            ModEntry.SetInventorySprite(machine, "packaging_machine");
            machine.name = ModEntry.Text("打包机", "Packaging Machine");
            machine.shortDescription = Description(hardcore);
            machine.unitValue = hardcore ? HardcorePrice : Price;
            machine.SetGameItemType("MACHINE");
            AudioHelper.InitMetalMachine(machine);
            machine.mayToggleSlotItemFunc = (item, _, __) => GeneralHelper.IsItemOwned(item);
            input.mayInventoryAddItemFunc = (item, _) =>
                GeneralHelper.IsItemOwned(machine, item) && IsRecipeInput(item);
            input.onSlotAddItemEndFunc += (_, __, ___) => inputRevision++;
            input.onSlotRemoveItemEndFunc += (_, __, ___) => inputRevision++;
            input.onSlotChangeAmountItemFunc += (_, __, ___) => inputRevision++;
            output.mayInventoryAddItemFunc = (item, _) => item == pendingOutput;
            manual.SetBackgroundFadeSprite("Items/items_tool", "postit");
            manual.mayInventoryAddItemFunc = (item, _) =>
                item != null && item.identifier == WorkshopGuide.Id && GeneralHelper.IsItemOwned(machine, item);
            ManualSlots.Add(machine, manual);

            button.SetCallback(Pack);
            if (hardcore)
            {
                ConfigureHardcore(button);
            }
            else
            {
                powerPanel.SetHidden(true);
                battery.mayInventoryAddItemFunc = (_, _) => false;
                battery.onSlotRemoveItemEndFunc += (_, __, ___) =>
                {
                    if (!Options.HardcorePackingActive) powerPanel.SetHidden(battery.childItem == null);
                };
                machine.onLoaded += _ =>
                {
                    if (!Options.HardcorePackingActive) powerPanel.SetHidden(battery.childItem == null);
                };
            }
        }

        internal static GameItem Create() => new PackagingMachine().machine;

        internal static bool TryGetManualSlot(GameItem item, out GameSlotInventory slot)
        {
            if (item != null && ManualSlots.TryGetValue(item, out slot)) return true;
            slot = null;
            return false;
        }

        internal static GameItem CreateWithGuide()
        {
            GameItem machine = DirectoryMaster.Item(Id);
            if (machine == null) return null;
            if (ManualSlots.TryGetValue(machine, out GameSlotInventory slot))
            {
                GameItem guide = WorkshopGuide.Create();
                if (guide != null && !TryMoveWholeItem(slot, guide))
                    guide.Destroy();
            }
            return machine;
        }

        private static bool IsRecipeInput(GameItem item)
        {
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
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
            if ((recipe.ConsumesInputs || recipe.UsesGridPacking) &&
                (item.unitCount != 1 || item.MaxNumRemove() < 1)) return false;
            return true;
        }

        private void Pack()
        {
            int generation = ModEntry.PackingGeneration;
            if (!PlayerStore.HasInstance || packingGeneration == generation || !CanPack(PlayerStore.Instance, generation)) return;
            if (!HasPower()) return;
            packingGeneration = generation;
            if (ModHelper.StartCoroutine(ModEntry.Id, PackBatches(PlayerStore.Instance, generation)) == null &&
                packingGeneration == generation) packingGeneration = -1;
        }

        private bool CanPack(PlayerStore store, int generation)
        {
            return ModEntry.Enabled && generation == ModEntry.PackingGeneration && !SaveManager.IsDecoding &&
                PlayerStore.HasInstance && ReferenceEquals(store, PlayerStore.Instance) &&
                !(machine is GameItemElement element && element.IsDestroyed()) &&
                GeneralHelper.IsItemEffectivelyOwned(machine);
        }

        private IEnumerator PackBatches(PlayerStore store, int generation)
        {
            long started = Stopwatch.GetTimestamp();
            long layoutTicks = 0;
            long transferTicks = 0;
            int templateSelections = 0;
            int solverSelections = 0;
            var timing = new TransferTiming();
            float maxFrame = 0;
            var produced = new Dictionary<string, int>();
            List<GameItem> candidates = null;
            var stocks = new Dictionary<PackagingRecipe, GridStock>();
            int revision = inputRevision;
            try
            {
                yield return null;
                long frameStarted = Stopwatch.GetTimestamp();
                while (CanPack(store, generation))
                {
                    if (!HasPower()) break;
                    if (candidates == null || revision != inputRevision)
                    {
                        long snapshotStarted = Stopwatch.GetTimestamp();
                        candidates = input.childItems;
                        revision = inputRevision;
                        stocks.Clear();
                        layoutTicks += Stopwatch.GetTimestamp() - snapshotStarted;
                    }

                    bool packed = false;
                    foreach (PackagingRecipe recipe in PackagingRecipe.All)
                    {
                        if (!DirectoryMaster.Has<GameItem>(recipe.OutputId)) continue;
                        List<BatchEntry> batch;
                        GridStock stock = null;
                        GridPacking.Placement[] layout = null;
                        long selectionStarted = Stopwatch.GetTimestamp();
                        if (recipe.UsesGridPacking)
                        {
                            if (!stocks.TryGetValue(recipe, out stock))
                            {
                                stock = new GridStock(recipe, input, candidates);
                                stocks.Add(recipe, stock);
                            }
                            if (stock.Templates != null)
                            {
                                templateSelections++;
                                layout = stock.Templates.FindBest(stock.Available);
                            }
                            else if (stock.Solver != null)
                            {
                                solverSelections++;
                                foreach (GridPacking.Placement[] step in stock.Solver.FindBest(stock.Available))
                                {
                                    layout = step;
                                    if (step != null) break;
                                    if (Milliseconds(Stopwatch.GetTimestamp() - frameStarted) < 2) continue;
                                    layoutTicks += Stopwatch.GetTimestamp() - selectionStarted;
                                    yield return null;
                                    maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                                    if (!CanPack(store, generation)) yield break;
                                    if (revision != inputRevision) break;
                                    selectionStarted = frameStarted = Stopwatch.GetTimestamp();
                                }
                            }
                            if (revision != inputRevision) break;
                            batch = layout == null ? null : stock.Plan(recipe, input, layout);
                            if (layout != null && batch == null) yield break;
                        }
                        else
                        {
                            if (recipe.SourceContainerId == null && recipe.Count > candidates.Count) continue;
                            batch = CollectBatch(recipe, candidates);
                        }

                        layoutTicks += Stopwatch.GetTimestamp() - selectionStarted;
                        if (batch == null) continue;
                        if (!HasPower()) yield break;
                        long transferStarted = Stopwatch.GetTimestamp();
                        packed = PackBatch(recipe, batch, ref timing);
                        transferTicks += Stopwatch.GetTimestamp() - transferStarted;
                        if (!packed)
                        {
                            yield return null;
                            maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                            yield break;
                        }

                        produced.TryGetValue(recipe.InputId, out int count);
                        produced[recipe.InputId] = count + 1;
                        if (layout != null && inputRevision - revision == batch.Count)
                        {
                            foreach (GridPacking.Placement placement in layout) stock.Available[placement.Kind]--;
                            revision = inputRevision;
                        }
                        else
                        {
                            candidates = null;
                        }
                        break;
                    }

                    if (!packed && revision == inputRevision) break;
                    if (packed)
                    {
                        yield return null;
                        maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                        frameStarted = Stopwatch.GetTimestamp();
                    }
                }
            }
            finally
            {
                if (packingGeneration == generation) packingGeneration = -1;
                if (produced.Count > 0 || transferTicks > 0 || maxFrame > 0)
                {
                    string counts = string.Join(", ", produced.Select(pair => pair.Key + "=" + pair.Value));
                    Debug.Log(FormattableString.Invariant(
                        $"[ArtisanWorkshop] Pack [{counts}] totalMs={Milliseconds(Stopwatch.GetTimestamp() - started):F2} selectionMs={Milliseconds(layoutTicks):F2} templateSelections={templateSelections} solverSelections={solverSelections} transferMs={Milliseconds(transferTicks):F2} checkMs={Milliseconds(timing.CheckTicks):F2} moveMs={Milliseconds(timing.MoveTicks):F2} outputMs={Milliseconds(timing.OutputTicks):F2} maxFrameMs={maxFrame * 1000:F2}"));
                }
            }
        }

        private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        private List<BatchEntry> CollectBatch(PackagingRecipe recipe, List<GameItem> candidates)
        {
            if (recipe.SourceContainerId == null)
            {
                var direct = new List<BatchEntry>(recipe.Count);
                foreach (GameItem item in candidates)
                {
                    if (item.parentInventory != input || !IsPackableItem(recipe, item)) continue;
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
                if (candidate.parentInventory != input || !GeneralHelper.IsItemOwned(candidate)) continue;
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

        private bool PackBatch(PackagingRecipe recipe, List<BatchEntry> batch, ref TransferTiming timing)
        {
            GameItem pack = DirectoryMaster.Item(recipe.OutputId);
            if (pack == null) return false;
            bool finished = false;
            try
            {
                pendingOutput = pack;
                if (recipe.UsesGridPacking)
                {
                    long outputCheckStarted = Stopwatch.GetTimestamp();
                    bool hasOutputSlot = CanMoveWholeItem(output.TryFindOneValidInventorySlot(pack), pack);
                    timing.OutputTicks += Stopwatch.GetTimestamp() - outputCheckStarted;
                    if (!hasOutputSlot ||
                        !PackItemUse.TryGetContents(pack, out GameInventory contents)) return false;
                    foreach (BatchEntry entry in batch)
                    {
                        if (entry.Item.parentInventory != input || !IsPackableItem(recipe, entry.Item)) return false;
                        long start = Stopwatch.GetTimestamp();
                        SlotMarker slot = contents.TryInventorySlot(entry.Item, entry.PlannedShape);
                        timing.CheckTicks += Stopwatch.GetTimestamp() - start;
                        start = Stopwatch.GetTimestamp();
                        bool moved = TryMoveWholeItem(slot, entry.Item);
                        timing.MoveTicks += Stopwatch.GetTimestamp() - start;
                        if (!moved) return false;
                    }
                    foreach (BatchEntry entry in batch)
                    {
                        GridShape actual = entry.Item.modifiedShape;
                        GridShape planned = entry.PlannedShape;
                        if (entry.Item.parentInventory != contents || actual == null || actual.minX != planned.minX || actual.minY != planned.minY ||
                            actual.orientation != planned.orientation || actual.flipped != planned.flipped ||
                            GridPacking.ShapeKey(actual) != GridPacking.ShapeKey(planned)) return false;
                    }
                    if (!Publish(pack, ref timing) || !PayForPack()) return false;
                    DoubleClickUnpack.MarkIfEnabled(pack);
                    finished = true;
                    return true;
                }

                if (recipe.ConsumesInputs)
                {
                    var items = ExtractItems(batch);
                    CopyHighestHeat(items, pack);
                    if (recipe.OutputId == LargeWaterFilter.Id)
                        LargeWaterFilter.ApplyCombinedDurability(pack, items);
                }
                if (!Publish(pack, ref timing)) return false;

                if (recipe.ConsumesInputs)
                {
                    if (!PayForPack()) return false;
                    foreach (BatchEntry entry in batch) entry.Item.Destroy();
                    DestroyEmptiedContainers(batch);
                    finished = true;
                    return true;
                }

                foreach (BatchEntry entry in batch)
                {
                    long start = Stopwatch.GetTimestamp();
                    SlotMarker slot = pack.TryFindOneValidInventorySlot(entry.Item);
                    timing.CheckTicks += Stopwatch.GetTimestamp() - start;
                    start = Stopwatch.GetTimestamp();
                    bool moved = TryMoveWholeItem(slot, entry.Item);
                    timing.MoveTicks += Stopwatch.GetTimestamp() - start;
                    if (!moved) return false;
                }
                if (!PayForPack()) return false;
                DoubleClickUnpack.MarkIfEnabled(pack);
                DestroyEmptiedContainers(batch);
                finished = true;
                return true;
            }
            finally
            {
                try
                {
                    if (!finished) RestoreInput(batch, pack);
                }
                finally
                {
                    pendingOutput = null;
                }
            }
        }

        private bool Publish(GameItem pack, ref TransferTiming timing)
        {
            long start = Stopwatch.GetTimestamp();
            bool published = GraphUtils.TryAcceptAll(output, pack) == 0;
            timing.OutputTicks += Stopwatch.GetTimestamp() - start;
            return published;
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

        internal static bool TryMoveWholeItem(GraphNodeStorage destination, GameItem item) =>
            TryMoveWholeItem(destination?.TryFindOneValidInventorySlot(item), item);

        internal static bool TryMoveWholeItem(SlotMarker slot, GameItem item) =>
            CanMoveWholeItem(slot, item) && slot.TryAcceptOnce(item.unitCount) == item.unitCount;

        internal static bool CanMoveWholeItem(SlotMarker slot, GameItem item) =>
            slot != null && slot.targetItem == null && slot.numTransfer >= item.unitCount &&
            item.MaxNumRemove() >= item.unitCount;

        private void RestoreInput(List<BatchEntry> batch, GameItem bag)
        {
            foreach (BatchEntry entry in batch)
            {
                GameItem item = entry.Item;
                GameInventory home = entry.OriginalParent ?? input;
                if (item.parentInventory == home) continue;
                if (entry.OriginalShape != null &&
                    TryMoveWholeItem(home.TryInventorySlot(item, entry.OriginalShape), item)) continue;
                if (TryMoveWholeItem(home, item)) continue;
                if (home != input && (item.parentInventory == input || TryMoveWholeItem(input, item))) continue;

                // A native slot transfer can detach the item before rejecting it.
                if (item.parentInventory == null && !TryMoveWholeItem(bag, item))
                {
                    Debug.LogError("[ArtisanWorkshop] Could not reattach " + item.identifier + " after a failed transfer.");
                }
            }
            if (GraphUtils.FindAllChildrenType<GameItem>(bag).Count == 0)
            {
                bag.Destroy();
            }
            else if (bag.parentInventory == null && GraphUtils.TryAcceptAll(output, bag) != 0)
            {
                GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, bag);
                if (bag.parentInventory == null)
                    Debug.LogError("[ArtisanWorkshop] Could not return an unfinished package to inventory.");
            }
        }
    }
}
