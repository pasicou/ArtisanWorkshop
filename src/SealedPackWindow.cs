using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // A sealed pack opens as a window of real items. The pack's record stays the one copy
        // that the game, the save and other mods read. The window's items are restored from it
        // and sit outside the store's item tree, so nothing counts them a second time. A change
        // to them is written to the record at once. A record changed by anything else replaces them.
        // A closed window keeps its items for the next opening, until the night.
        // Only the transient pack grid is tagged, never the gun or its saved state.
        private const string GunGridTag = ModEntry.Id + "_gun_grid";
        private static readonly ConditionalWeakTable<GameItem, object> WatchedGuns = new ConditionalWeakTable<GameItem, object>();

        // False for a loose gun; its view is null when its window is no longer the pack's.
        private static bool IsPackedGun(GameItem item, out PackView view)
        {
            view = null;
            GameInventory grid = item?.parentInventory;
            if (grid == null || !grid.IsTag(GunGridTag)) return false;
            foreach (PackView one in PackViews.Values)
                if (ReferenceEquals(one.Grid, grid)) view = one;
            return true;
        }

        // While the window is not what the record says, no mod moves either.
        private static bool MayChangePackedGun(GameItem gun) =>
            !IsPackedGun(gun, out var view) || (view != null && ModEntry.Enabled && MayLeavePackView(view));

        private static void CheckPackedGun(GameItem __0, ref bool __result)
        {
            if (__result && !MayChangePackedGun(__0)) __result = false;
        }

        // A mod fitted to a packed gun or taken off is recorded at once: until then it would be both in the record
        // and outside, or in neither.
        private static void WatchPackedGun(GameItem gun)
        {
            if (gun == null || WatchedGuns.TryGetValue(gun, out _)) return;
            WatchedGuns.Add(gun, null);
            Action changed = () =>
            {
                if (!IsPackedGun(gun, out var view) || view == null) return;
                // The game brings the gun up to date only after this.
                gun.SyncModifiedState();
                PackViewChanged(view, gun);
            };
            foreach (GraphNodeStorage node in GetInventoryNodes(gun))
            {
                if (!(node is GameInventory slot)) continue;
                var before = slot.mayInventoryRemoveItemFunc;
                slot.mayInventoryRemoveItemFunc = (mod, inventory) => MayChangePackedGun(gun) && before?.Invoke(mod, inventory) != false;
                slot.onSlotAddItemEndFunc += (_, __, ___) => changed();
                slot.onSlotRemoveItemEndFunc += (_, __, ___) => changed();
            }
        }

        // Mods make a gun longer or taller, and a full pack leaves it no room: free rows to move it to.
        private static void AddGunRows(PackView view)
        {
            int used = 0;
            foreach (GameItem item in view.Grid.childItems)
                used = Math.Max(used, item.modifiedShape.maxY + 1);
            int height = view.Grid.inventoryShape.height;
            if (used + SpareGunRows <= height) return;
            view.Grid.SetShape(view.Grid.inventoryShape.width, used + SpareGunRows);
            view.Window.Validate();
        }

        private const int SpareGunRows = 4;
        private const double PackViewBudgetMs = 6;
        private const int MaxPackViewExtraRows = 12;

        private sealed class PackView
        {
            internal GameItem Pack;
            internal PackagingRecipe Recipe;
            internal PixelWindow Window;
            internal GameGridInventory Grid;
            // The record the items were restored from, or were last written as.
            internal long Revision;
            // One record per unit still to restore. Null once every unit is in the window.
            internal Queue<PendingUnit> Pending;
            // One record per unit that could not be restored. It stays in the record.
            internal List<SealedEntry> Kept = new List<SealedEntry>();
            // Restored units waiting for their place: those whose recorded place was taken, until every
            // other recorded unit is in, and all units of a grid pack without places, which need the actual
            // restored footprints before a layout is chosen.
            internal Queue<GameItem> Unplaced;
            internal Queue<GridPacking.Placement> Layout;
            // The record holds places (SealedEntry.Positions).
            internal bool Placed;
            // Where each item lay once the record was restored, and whether the record had said so.
            internal readonly Dictionary<GameItem, (int X, int Y, bool Recorded)> Opened =
                new Dictionary<GameItem, (int X, int Y, bool Recorded)>();
            // Set while this code moves items itself.
            internal bool Filling;
            // An item may have changed without entering or leaving.
            internal bool Touched;
            internal bool Shown;
            internal int ExtraRows;
            // The shape last given a free place, and the cell it was found at.
            internal GridShape LastShape;
            internal int LastCell;
            internal int Restored;
            internal int BuildFrames;
        }

        private readonly struct PendingUnit
        {
            internal readonly SealedEntry Entry;
            // Where the unit stood, or -1.
            internal readonly int X, Y;

            internal PendingUnit(SealedEntry entry, int x, int y)
            {
                Entry = entry;
                X = x;
                Y = y;
            }
        }

        private static readonly Dictionary<GameItem, PackView> PackViews = new Dictionary<GameItem, PackView>();
        private static readonly List<PackView> PackViewSteps = new List<PackView>();
        private static PlayerStore packViewStore;
        private static int packViewRunnerId;
        private static int packViewStepFrame = -2;

        // Shows the pack's window. A second request closes it, or brings it to the front.
        private static void ShowPackView(GameItem pack, bool toggle)
        {
            if (!TryGetOpenablePayload(pack, out _)) return;
            PackView view = GetPackView(pack);
            if (view == null) return;
            if (view.Window.IsVisible())
            {
                if (!toggle)
                {
                    view.Window.ToFront();
                    return;
                }
                view.Window.Hide();
                AudioManager.Instance?.TryPlayOne(pack.soundContainerClose, pack.soundContainerOpen);
                return;
            }
            view.Window.SetTitle(pack.GetDisplayName(preferCustomName: true));
            view.Window.Show(Input.mousePosition,
                ItemMouseDoubleClickHandler.current != null
                    ? ItemMouseDoubleClickHandler.current.openWindowTranslation : Vector2.zero);
            AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
            StepPackView(view);
        }

        // The pack's window, kept or new. It is not shown and may still be empty.
        private static PackView GetPackView(GameItem pack)
        {
            SyncPackViewStore();
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (recipe == null || !EnsurePackViewRunner()) return null;
            if (!PackViews.TryGetValue(pack, out var view))
                PackViews.Add(pack, view = CreatePackView(pack, recipe));
            return view;
        }

        private static PackView CreatePackView(GameItem pack, PackagingRecipe recipe)
        {
            // The recipe's own grid, which holds a full box, once for each of the pack's pages. Rows are
            // added later for pieces that do not fit back into their box.
            var (columns, rows) = PackPages.Arrange(recipe, Pages(pack), out _);
            var (window, inventory) = DirectoryUtils.CreateInventoryWindow(recipe.Width * columns, recipe.Height * rows);
            var view = new PackView { Pack = pack, Recipe = recipe, Window = window, Grid = (GameGridInventory)inventory };
            // An owned hopper would pass the rules below.
            view.Grid.EnableTag("NO_HOPPER_INVENTORY_TAG");
            if (recipe.HoldsGuns)
            {
                view.Grid.EnableTag(GunGridTag);
                view.Grid.onSlotAddItemEndFunc += (item, _, __) => WatchPackedGun(item);
            }
            view.Grid.mayInventoryAddItemFunc += (item, _) => MayEnterPackView(view, item);
            view.Grid.mayInventoryRemoveItemFunc += (_, __) => MayLeavePackView(view);
            view.Grid.onSlotAddItemEndFunc += (item, _, __) => PackViewChanged(view, item);
            view.Grid.onSlotRemoveItemEndFunc += (_, __, ___) => PackViewChanged(view, null);
            view.Grid.onSlotChangeAmountItemFunc += (_, __, ___) => PackViewChanged(view, null);
            view.Grid.onItemTargetSlotItemFunc += (_, __, ___, ____) => view.Touched = true;
            view.Grid.onActivateSlotItemFunc += (_, __, ___) => view.Touched = true;
            view.Grid.onToggleSlotItemFunc += (_, __, ___) => view.Touched = true;
            window.AddInventoryStateChangeAction(() => view.Touched = true);
            return view;
        }

        private static bool PackViewInSync(PackView view)
        {
            if (view.Pack is GameItemElement element && element.IsDestroyed()) return false;
            return TryGetPayload(view.Pack, out var payload) && payload.Revision == view.Revision;
        }

        private static bool IsPackGone(GameItem pack) =>
            (pack is GameItemElement element && element.IsDestroyed()) || !IsSealedPack(pack);

        private static bool CanShowPackView(GameItem pack) =>
            ModEntry.Enabled && !SaveManager.IsDecoding && !pack.forceDisableActivate &&
            pack.parentInventory != null && GeneralHelper.IsItemEffectivelyOwned(pack);

        private static int PackViewCost(PackagingRecipe recipe, GameItem item)
        {
            if (!recipe.UsesGridPacking) return 1;
            return item.modifiedShape == null ? 0 : GridPacking.GetArea(item.modifiedShape);
        }

        private static List<GameItem> PackViewItems(PackView view)
        {
            // In reading order, so the record does not depend on the order items were dropped in.
            List<GameItem> items = view.Grid.childItems;
            SortInReadingOrder(items);
            return items;
        }

        // Top row first, left to right.
        private static void SortInReadingOrder(List<GameItem> items) =>
            items.Sort((first, second) =>
            {
                int row = first.modifiedShape.minY.CompareTo(second.modifiedShape.minY);
                return row != 0 ? row : first.modifiedShape.minX.CompareTo(second.modifiedShape.minX);
            });

        private static bool MayEnterPackView(PackView view, GameItem item)
        {
            if (view.Filling) return true;
            // While the window is not what the record says, nothing moves.
            if (view.Pending != null || !ModEntry.Enabled || item == null || !EnsurePackViewRunner() ||
                !PackViewInSync(view)) return false;
            // The window holds what the record says, so the record's count is the window's.
            return ReferenceEquals(item.parentInventory, view.Grid) || FitsPack(view.Pack, view.Recipe, item);
        }

        // What a pack takes, through its window or dropped on it: what the machine would seal
        // into it, while there is room.
        private static bool FitsPack(GameItem pack, PackagingRecipe recipe, GameItem item)
        {
            if (!PackagingMachine.CanJoinSealedPack(recipe, item) || !GeneralHelper.IsItemOwned(pack, item)) return false;
            int cost = PackViewCost(recipe, item);
            return cost > 0 && cost <= FreeCapacity(pack, recipe);
        }

        // The room left in the pack, in what its recipe counts: items or cells.
        private static int FreeCapacity(GameItem pack, PackagingRecipe recipe) =>
            TryGetPayload(pack, out var payload) && TryGetCapacityUsed(recipe, payload, out int used, allowFactory: false)
                ? Math.Max(0, Capacity(pack, recipe) - used) : 0;

        // Whether the pack would take a loose item of this ID now. The item itself is judged when it
        // is added (AddToPack): this is for what stands in for such items without being one.
        internal static bool HasRoomFor(GameItem pack, string id)
        {
            if (!IsSealedPack(pack) || !TryGetOpenablePayload(pack, out _)) return false;
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            return recipe != null && recipe.AcceptsIdentifier(id) && FreeCapacity(pack, recipe) > 0;
        }

        private static bool MayLeavePackView(PackView view) =>
            view.Filling || (view.Pending == null && PackViewInSync(view));

        private static void PackViewChanged(PackView view, GameItem added)
        {
            if (view.Filling || SaveManager.IsDecoding) return;
            EnsurePackViewRunner();
            if (CommitPackView(view) || added == null || !ReferenceEquals(added.parentInventory, view.Grid)) return;
            // An item that cannot be recorded does not stay.
            view.Filling = true;
            try
            {
                if (!TryPlaceItem(BuildDestinations(view.Pack), added))
                    WorkshopDiagnostics.Record($"sealed window item left unrecorded id={view.Pack.identifier} item={added.identifier}");
            }
            finally
            {
                view.Filling = false;
            }
            CommitPackView(view);
        }

        // Writes the window's items as the pack's record. False when they cannot be recorded.
        private static bool CommitPackView(PackView view)
        {
            view.Touched = false;
            if (view.Pending != null || !PackViewInSync(view)) return true;
            SealedPayload payload;
            try
            {
                payload = BuildPayloadFromItems(PackViewItems(view), view.Kept,
                    view.Recipe.UsesGridPacking ? item => KeepsPlace(view, item) : (Func<GameItem, bool>)null);
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot record the sealed window: " + error.Message);
                return false;
            }
            if (!WritePayloadIfChanged(view.Pack, payload)) return true;
            view.Revision = payload.Revision;
            Debug.Log($"[ArtisanWorkshop] Window record id={view.Pack.identifier} items={payload.TotalItemCount()} entries={payload.Entries.Count}");
            return true;
        }

        // An item's place is written when the record had it, or when the item has been put there since
        // the window was filled. A pack that was only looked into keeps its record, and with it stays
        // the same item as its like for mods that stack.
        private static bool KeepsPlace(PackView view, GameItem item) =>
            !view.Opened.TryGetValue(item, out var opened) || opened.Recorded ||
            opened.X != item.modifiedShape.minX || opened.Y != item.modifiedShape.minY;

        // A loose item dropped on a pack joins it, under the rules of the pack's window.
        internal static bool CanAddToPack(GameItem pack, GameItem item)
        {
            if (!ModEntry.Enabled || unpacking || item == null || !IsSealedPack(pack) || ReferenceEquals(pack, item) ||
                !TryGetOpenablePayload(pack, out _)) return false;
            if (item.parentInventory != null && (!item.MayRemove() || item.MaxNumRemove() < item.unitCount)) return false;
            if (PackViews.TryGetValue(pack, out var view) &&
                (ReferenceEquals(item.parentInventory, view.Grid) || (view.Window.IsVisible() && view.Pending != null)))
                return false;
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            return recipe != null && FitsPack(pack, recipe, item);
        }

        internal static bool AddToPack(GameItem pack, GameItem item)
        {
            if (!CanAddToPack(pack, item)) return false;
            // Through the open window, so that it shows the item. Its change is recorded as any other.
            if (PackViews.TryGetValue(pack, out var view) && view.Window.IsVisible() && PackViewInSync(view))
                return PlaceInPackView(view, item);

            if (!TryGetPayload(pack, out var payload)) return false;
            try
            {
                var result = new SealedPayload();
                var merge = new SealedEntryMerge(result);
                foreach (SealedEntry entry in payload.Entries) merge.Add(entry.Copy(entry.Quantity));
                merge.Add(CaptureEntry(item, 1));
                WritePayload(pack, result);
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot add to the sealed pack: " + error.Message);
                return false;
            }
            item.Destroy();
            OverlayHandler.current?.UpdateInventoryStateUI();
            return true;
        }

        // Activation, as with the game's compacted materials: one item out.
        private static void TakeOneFromPack(GameItem pack)
        {
            if (unpacking || !TryGetUnpackablePayload(pack, out var payload)) return;
            if (PackViews.TryGetValue(pack, out var view) && view.Pending == null && PackViewInSync(view))
            {
                // The window's own item leaves, so none is restored a second time.
                List<GameItem> items = PackViewItems(view);
                if (items.Count > 0) MoveOutOfPackView(view, items.GetRange(items.Count - 1, 1), intoStore: true);
                return;
            }

            var lastFirst = new List<SealedEntry>(payload.Entries);
            lastFirst.Reverse();
            TryWithdraw(pack, payload, lastFirst, 1, fromActivation: true);
        }

        // The context menu's Unload. What finds no room stays in the pack.
        private static void UnloadPack(GameItem pack)
        {
            if (unpacking || !TryGetUnpackablePayload(pack, out _)) return;
            PackView view = GetPackView(pack);
            if (view == null) return;
            // Unloading does not wait for later frames.
            if (!PackViewInSync(view)) RebuildPackView(view);
            while (view.Pending != null && PackViews.ContainsKey(pack)) FillPackView(view);
            if (!PackViews.ContainsKey(pack) || !PackViewInSync(view)) return;
            MoveOutOfPackView(view, PackViewItems(view), intoStore: false);
            AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
        }

        // Moves items of the window to where the pack lies, onto stacks and into containers there as the
        // game's own Unload does, and records the rest. What finds no room there goes on to the store's
        // inventories if asked to, or if the place never takes it: a packaging machine's output holds
        // packs only.
        private static void MoveOutOfPackView(PackView view, List<GameItem> items, bool intoStore)
        {
            GameInventory home = view.Pack.parentInventory;
            var destinations = BuildDestinations(view.Pack);
            view.Filling = true;
            try
            {
                foreach (GameItem item in items)
                foreach (GraphNodeStorage destination in destinations)
                {
                    if (GraphUtils.TryAcceptAll(destination, item) == 0) break;
                    if (!intoStore && home.MayHaveValidInventorySlot(item)) break;
                }
            }
            finally
            {
                view.Filling = false;
                CommitPackView(view);
            }
            OverlayHandler.current?.UpdateInventoryStateUI();
            if (!view.Window.IsVisible()) SettlePackView(view);
            else if (view.Grid.childItems.Count == 0) view.Window.Hide();
        }

        private static void StepPackView(PackView view)
        {
            GameItem pack = view.Pack;
            if (IsPackGone(pack))
            {
                DropPackView(view);
                return;
            }

            bool visible = view.Window.IsVisible();
            if (visible && !CanShowPackView(pack))
            {
                view.Window.Hide();
                visible = false;
            }
            if (visible)
            {
                if (!PackViewInSync(view)) RebuildPackView(view);
                else if (view.Pending != null) FillPackView(view);
                else if (view.Touched) CommitPackView(view);
            }
            else if (view.Shown)
            {
                SettlePackView(view);
            }
            view.Shown = visible && PackViews.ContainsKey(pack);
        }

        // A closed window keeps its items for the next opening. A pack left empty is gone, unless
        // the player keeps empty packs (Discard Empty Packs off).
        private static void SettlePackView(PackView view)
        {
            if (view.Pending != null)
            {
                DropPackView(view);
                return;
            }
            // A window left open would go on changing its item with no word to the record.
            foreach (GameItem item in view.Grid.childItems) item.CloseContentWindow(includeChildren: true);
            // Asked for or not: an item can change with no word to its grid, long after the click
            // that led to it (the label printer changes it from its own panel).
            CommitPackView(view);
            if (!Options.DiscardEmptyPacks || !PackViewInSync(view) || view.Grid.childItems.Count != 0 ||
                !TryGetItemCount(view.Pack, out int count) || count != 0) return;
            DropPackView(view);
            view.Pack.Destroy();
        }

        private static void RebuildPackView(PackView view)
        {
            ClearPackViewItems(view);
            if (!TryGetPayload(view.Pack, out var payload))
            {
                DropPackView(view);
                return;
            }
            view.Revision = payload.Revision;
            view.Touched = false;
            view.Kept.Clear();
            view.Restored = view.BuildFrames = 0;
            view.Pending = new Queue<PendingUnit>(payload.TotalItemCount());
            view.Unplaced = new Queue<GameItem>();
            // Units with a recorded place first, so that no other unit takes it.
            foreach (SealedEntry entry in payload.Entries)
                for (int unit = 0; unit < entry.Quantity; unit++)
                    if (entry.TryGetPosition(unit, out int x, out int y)) view.Pending.Enqueue(new PendingUnit(entry, x, y));
            view.Placed = view.Pending.Count > 0;
            foreach (SealedEntry entry in payload.Entries)
                for (int unit = 0; unit < entry.Quantity; unit++)
                    if (!entry.TryGetPosition(unit, out _, out _)) view.Pending.Enqueue(new PendingUnit(entry, -1, -1));
            FillPackView(view);
        }

        private static Queue<GridPacking.Placement> PlanWindow(PackView view)
        {
            var keys = new List<string>();
            var counts = new List<int>();
            var kinds = new List<int>();
            foreach (GameItem item in view.Unplaced)
            {
                if (item.modifiedShape == null) return null;
                string key = GridPacking.ShapeKey(item.modifiedShape);
                int kind = keys.IndexOf(key);
                if (kind < 0)
                {
                    kind = keys.Count;
                    keys.Add(key);
                    counts.Add(0);
                }
                counts[kind]++;
                kinds.Add(kind);
            }
            var selection = GridPackingTemplates.Bind(view.Recipe.Width, view.Recipe.Height, keys.ToArray());
            var layout = selection?.FindBest(counts.ToArray());
            // Machine plans may intentionally leave leftovers. A window must show every unit.
            if (layout == null || layout.Length != kinds.Count) return null;
            var slots = new Queue<GridPacking.Placement>[keys.Count];
            for (int i = 0; i < slots.Length; i++) slots[i] = new Queue<GridPacking.Placement>();
            foreach (var slot in layout) slots[slot.Kind].Enqueue(slot);
            var ordered = new Queue<GridPacking.Placement>();
            foreach (int kind in kinds) ordered.Enqueue(slots[kind].Dequeue());
            return ordered;
        }

        // Restores units until the frame's share of time is used. The rest follow in later frames.
        private static void FillPackView(PackView view)
        {
            if (unpacking) return;
            long started = Stopwatch.GetTimestamp();
            long budget = (long)(PackViewBudgetMs * Stopwatch.Frequency / 1000.0);
            string failure = null;
            GameItem item = null;
            view.BuildFrames++;
            view.Filling = true;
            unpacking = true;
            try
            {
                bool templates = view.Recipe.UsesGridPacking && !view.Placed;
                while (view.Pending.Count > 0)
                {
                    PendingUnit unit = view.Pending.Dequeue();
                    item = RestoreOrKeep(unit.Entry, isOwned: true);
                    if (item == null)
                        view.Kept.Add(unit.Entry);
                    else
                    {
                        if (unit.X >= 0)
                        {
                            // Its place is taken: it waits until the units that still have theirs are in.
                            if (TryPlaceAt(view, item, unit.X, unit.Y, item.modifiedShape.orientation, item.modifiedShape.flipped))
                                view.Opened[item] = (unit.X, unit.Y, true);
                            else
                                view.Unplaced.Enqueue(item);
                        }
                        else if (templates)
                            view.Unplaced.Enqueue(item);
                        else if (!PlaceInPackView(view, item))
                        {
                            failure = "no-space";
                            break;
                        }
                        item = null;
                        view.Restored++;
                    }
                    if (templates && view.Unplaced.Count > 0 && view.Pending.Count == 0)
                        view.Layout = PlanWindow(view);
                    if (Stopwatch.GetTimestamp() - started > budget) break;
                }
                while (failure == null && view.Pending.Count == 0 && view.Unplaced.Count > 0 &&
                       Stopwatch.GetTimestamp() - started <= budget)
                {
                    item = view.Unplaced.Dequeue();
                    if (!PlaceInPackView(view, item, view.Layout))
                    {
                        failure = "no-space";
                        break;
                    }
                    item = null;
                }
            }
            catch (Exception error)
            {
                failure = error.GetType().Name;
                Debug.LogWarning("[ArtisanWorkshop] Sealed window failed: " + error.Message);
            }
            finally
            {
                view.Filling = false;
                unpacking = false;
            }

            if (failure != null)
            {
                if (item != null && item.parentInventory == null) ReleasePackViewItem(item);
                WorkshopDiagnostics.Record($"sealed window blocked id={view.Pack.identifier} reason={failure}");
                DropPackView(view);
                return;
            }
            if (view.Pending.Count > 0 || view.Unplaced.Count > 0) return;
            foreach (GameItem placed in view.Grid.childItems)
                if (!view.Opened.ContainsKey(placed))
                    view.Opened.Add(placed, (placed.modifiedShape.minX, placed.modifiedShape.minY, false));
            view.Unplaced = null;
            view.Layout = null;
            view.Pending = null;
            if (view.Recipe.HoldsGuns) AddGunRows(view);
            Debug.Log($"[ArtisanWorkshop] Window mode=sealed id={view.Pack.identifier} items={view.Restored} kept={view.Kept.Count} frames={view.BuildFrames}");
        }

        private static bool PlaceInPackView(PackView view, GameItem item, Queue<GridPacking.Placement> layout = null)
        {
            if (layout != null && layout.Count > 0)
            {
                var plan = layout.Dequeue();
                if (TryPlaceAt(view, item, plan.X, plan.Y, plan.Orientation, plan.Flipped)) return true;
                layout.Clear();
            }
            while (true)
            {
                SlotMarker slot = FindPackViewSlot(view, item);
                if (slot != null)
                {
                    int count = item.unitCount;
                    return slot.TryAcceptOnce(count) == count && ReferenceEquals(item.parentInventory, view.Grid);
                }
                if (view.ExtraRows >= MaxPackViewExtraRows) return false;
                view.ExtraRows += 2;
                view.Grid.SetShape(view.Grid.inventoryShape.width, view.Grid.inventoryShape.height + 2);
                view.Window.Validate();
            }
        }

        // Puts the item at this place, turned as given, if it fits there.
        private static bool TryPlaceAt(PackView view, GameItem item, int x, int y, int orientation, bool flipped)
        {
            var shape = new GridShapeBuilder(item.modifiedShape).SetTransform(x, y, flipped, orientation);
            var slot = view.Grid.TryInventorySlot(item, item.unitCount, shape);
            if (!PackagingMachine.CanMoveWholeItem(slot, item)) return false;
            int units = item.unitCount;
            return slot.TryAcceptOnce(units) == units && ReferenceEquals(item.parentInventory, view.Grid);
        }

        private static SlotMarker FindPackViewSlot(PackView view, GameItem item)
        {
            GameGridInventory grid = view.Grid;
            int width = grid.inventoryShape.width, height = grid.inventoryShape.height;
            // First as the item is turned, so its record reads the same after a visit to the window.
            GridShape own = item.modifiedShape;
            var shape = new GridShapeBuilder(own);
            // While the window fills, nothing leaves it: the cells before the one found for the same
            // shape, turned the same way, are still taken. A large pack holds hundreds of items alike.
            GridShape last = view.LastShape;
            int first = view.Pending != null && last != null && last.orientation == own.orientation &&
                last.flipped == own.flipped && GridPacking.SameFootprint(own, last) ? view.LastCell : 0;
            for (int cell = first; cell < width * height; cell++)
            {
                shape.SetTransform(cell % width, cell / width, own.flipped, own.orientation);
                SlotMarker slot = grid.TryInventorySlot(item, item.unitCount, shape);
                if (!PackagingMachine.CanMoveWholeItem(slot, item)) continue;
                view.LastShape = own;
                view.LastCell = cell;
                return slot;
            }
            view.LastShape = null;
            return FindEmptyWithdrawalSlot(grid, item, width, height);
        }

        private static void ClearPackViewItems(PackView view)
        {
            if (view.Unplaced != null)
                while (view.Unplaced.Count > 0) ReleasePackViewItem(view.Unplaced.Dequeue());
            view.Unplaced = null;
            view.Layout = null;
            view.LastShape = null;
            view.Opened.Clear();
            view.Filling = true;
            try
            {
                foreach (GameItem item in view.Grid.childItems) ReleasePackViewItem(item);
            }
            finally
            {
                view.Filling = false;
            }
        }

        private static void ReleasePackViewItem(GameItem item)
        {
            try
            {
                // Unloading a save can remove the Unity object first.
                if (!(item is GameItemElement element) || !element.IsDestroyed()) item.Destroy();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot release a sealed window item: " + error.Message);
            }
        }

        private static void DropPackView(PackView view)
        {
            if (PackViews.TryGetValue(view.Pack, out var current) && ReferenceEquals(current, view))
                PackViews.Remove(view.Pack);
            view.Pending = null;
            ClearPackViewItems(view);
            try
            {
                view.Window.Destroy();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot release a sealed window: " + error.Message);
            }
        }

        internal static void DropPackViews()
        {
            packViewRunnerId++;
            packViewStepFrame = -2;
            packViewStore = null;
            if (PackViews.Count == 0) return;
            var views = new List<PackView>(PackViews.Values);
            PackViews.Clear();
            // Nothing is left to release when the game closes, and releasing fails by then.
            if (ModEntry.Quitting) return;
            foreach (PackView view in views) DropPackView(view);
        }

        // The night changes many records. Windows are settled before it and do not outlive the day.
        internal static void ClosePackViewsForNight()
        {
            if (PackViews.Count == 0) return;
            foreach (PackView view in new List<PackView>(PackViews.Values))
            {
                if (!IsPackGone(view.Pack) && view.Pending == null) SettlePackView(view);
                if (PackViews.ContainsKey(view.Pack)) DropPackView(view);
            }
        }

        private static void SyncPackViewStore()
        {
            var store = PlayerStore.HasInstance ? PlayerStore.Instance : null;
            if (ReferenceEquals(store, packViewStore)) return;
            DropPackViews();
            packViewStore = store;
        }

        private static bool EnsurePackViewRunner()
        {
            if (Time.frameCount - packViewStepFrame <= 1) return true;
            int id = ++packViewRunnerId;
            if (ModHelper.StartCoroutine(ModEntry.Id, RunPackViews(id)) == null) return false;
            packViewStepFrame = Time.frameCount;
            return true;
        }

        private static IEnumerator RunPackViews(int id)
        {
            do
            {
                yield return null;
                if (id != packViewRunnerId) yield break;
                packViewStepFrame = Time.frameCount;
                var store = PlayerStore.HasInstance ? PlayerStore.Instance : null;
                if (!ReferenceEquals(store, packViewStore))
                {
                    DropPackViews();
                    yield break;
                }

                PackViewSteps.Clear();
                PackViewSteps.AddRange(PackViews.Values);
                foreach (PackView view in PackViewSteps) StepPackView(view);
                PackViewSteps.Clear();
            }
            while (PackViews.Count > 0);
            packViewStepFrame = -2;
        }
    }
}
