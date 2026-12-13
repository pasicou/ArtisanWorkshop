using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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
        private const double PackViewBudgetMs = 6;
        private const int MaxKeptPackViewItems = 256;
        private const int MaxPackViewExtraRows = 12;

        private sealed class PackView
        {
            internal GameItem Pack;
            internal PackagingRecipe Recipe;
            internal PixelWindow Window;
            internal GameGridInventory Grid;
            // The record the items were restored from, or were last written as.
            internal string Raw;
            // One record per unit still to restore. Null once every unit is in the window.
            internal Queue<SealedEntry> Pending;
            // Set while this code moves items itself.
            internal bool Filling;
            // An item may have changed without entering or leaving.
            internal bool Touched;
            internal bool Shown;
            internal int ExtraRows;
            internal int LastShownFrame;
            internal int KeptItems;
            internal int Restored;
            internal int BuildFrames;
            internal long CreateTicks;
            internal long PlaceTicks;
        }

        private static readonly Dictionary<GameItem, PackView> PackViews = new Dictionary<GameItem, PackView>();
        private static readonly List<PackView> PackViewSteps = new List<PackView>();
        private static PlayerStore packViewStore;
        private static int packViewRunnerId;
        private static int packViewStepFrame = -2;
        private static bool packViewTrim;

        // Shows the pack's window. A second request closes it, or brings it to the front.
        private static void ShowPackView(GameItem pack, bool toggle)
        {
            if (!TryGetOpenablePayload(pack, out _)) return;
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (recipe == null)
            {
                // A pack of a recipe that is gone has no grid to show.
                TryWithdrawAll(pack);
                return;
            }

            SyncPackViewStore();
            if (PackViews.TryGetValue(pack, out var view) && view.Window.IsVisible())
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
            if (!EnsurePackViewRunner()) return;
            if (view == null)
            {
                view = CreatePackView(pack, recipe);
                PackViews.Add(pack, view);
            }
            view.Window.SetTitle(pack.GetDisplayName(preferCustomName: true));
            view.Window.Show(Input.mousePosition,
                ItemMouseDoubleClickHandler.current != null
                    ? ItemMouseDoubleClickHandler.current.openWindowTranslation : Vector2.zero);
            AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
            StepPackView(view);
        }

        private static PackView CreatePackView(GameItem pack, PackagingRecipe recipe)
        {
            // The recipe's own grid, which holds a full pack. Rows are added when the capacity is
            // larger than that grid, and later for pieces that do not fit back into their box.
            int width = recipe.Width, height = recipe.Height;
            int holds = recipe.UsesGridPacking ? width * height : recipe.Count;
            if (holds > 0 && recipe.SealedCapacity > holds)
                height = (int)Math.Ceiling((double)height * recipe.SealedCapacity / holds);
            var (window, inventory) = DirectoryUtils.CreateInventoryWindow(width, height);
            var view = new PackView { Pack = pack, Recipe = recipe, Window = window, Grid = (GameGridInventory)inventory };
            // An owned hopper would pass the rules below.
            view.Grid.EnableTag("NO_HOPPER_INVENTORY_TAG");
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

        private static string ReadPackRecord(GameItem pack) =>
            pack.IsTag(PayloadTag) ? pack.GetTagReadonly(PayloadTag).GetString() : null;

        private static bool PackViewInSync(PackView view)
        {
            if (view.Pack is GameItemElement element && element.IsDestroyed()) return false;
            string raw = ReadPackRecord(view.Pack);
            return raw != null && (ReferenceEquals(raw, view.Raw) || string.Equals(raw, view.Raw, StringComparison.Ordinal));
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
            if (ReferenceEquals(item.parentInventory, view.Grid)) return true;
            if (!PackagingMachine.CanJoinSealedPack(view.Recipe, item) ||
                !GeneralHelper.IsItemOwned(view.Pack, item)) return false;
            int used = PackViewCost(view.Recipe, item);
            if (used <= 0) return false;
            foreach (GameItem child in view.Grid.childItems)
                used += PackViewCost(view.Recipe, child);
            return used <= view.Recipe.SealedCapacity;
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
                payload = BuildPayloadFromItems(PackViewItems(view));
            }
            catch (InvalidOperationException error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot record the sealed window: " + error.Message);
                return false;
            }
            if (string.Equals(EncodePayload(payload), view.Raw, StringComparison.Ordinal)) return true;
            string differs = TryGetPayload(view.Pack, out var previous) ? DescribeRecordChange(previous, payload) : null;
            WritePayload(view.Pack, payload);
            view.Raw = ReadPackRecord(view.Pack);
            Debug.Log($"[ArtisanWorkshop] Window record id={view.Pack.identifier} items={payload.TotalItemCount()} entries={payload.Entries.Count}{differs}");
            return true;
        }

        // For the log: what changed when the same items were recorded again, or what keeps
        // two records of one item apart after an item was added.
        private static string DescribeRecordChange(SealedPayload before, SealedPayload after)
        {
            try
            {
                if (before.TotalItemCount() == after.TotalItemCount() && before.Entries.Count == after.Entries.Count)
                {
                    for (int index = 0; index < after.Entries.Count; index++)
                    {
                        string fields = DescribeEntryDifference(before.Entries[index], after.Entries[index]);
                        if (fields != null) return " rewritten=" + fields;
                    }
                }
                else if (after.Entries.Count > before.Entries.Count)
                {
                    for (int second = 1; second < after.Entries.Count; second++)
                        for (int first = 0; first < second; first++)
                        {
                            if (after.Entries[first].Identifier != after.Entries[second].Identifier) continue;
                            string fields = DescribeEntryDifference(after.Entries[first], after.Entries[second]);
                            if (fields != null) return " apart=" + fields;
                        }
                }
            }
            catch (Exception error)
            {
                return " differs=" + error.GetType().Name;
            }
            return null;
        }

        private static string DescribeEntryDifference(SealedEntry first, SealedEntry second)
        {
            JObject a = JObject.Parse(EncodeEntryKey(first.Copy(1)));
            JObject b = JObject.Parse(EncodeEntryKey(second.Copy(1)));
            var names = new List<string>();
            foreach (JProperty property in a.Properties())
                if (!JToken.DeepEquals(property.Value, b[property.Name]))
                    names.Add(property.Name + DescribeListDifference(property.Value, b[property.Name]));
            foreach (JProperty property in b.Properties())
                if (a[property.Name] == null) names.Add(property.Name + DescribeListDifference(null, property.Value));
            return names.Count == 0 ? null : string.Join(",", names);
        }

        // Tags and features are lists keyed by "k" or "id": name the ones that differ.
        private static string DescribeListDifference(JToken first, JToken second)
        {
            if (!(first is JArray) && !(second is JArray)) return "";
            var left = new Dictionary<string, JToken>(StringComparer.Ordinal);
            var right = new Dictionary<string, JToken>(StringComparer.Ordinal);
            foreach (JToken token in first as JArray ?? new JArray())
                left[(string)(token["k"] ?? token["id"]) ?? token.ToString(Formatting.None)] = token;
            foreach (JToken token in second as JArray ?? new JArray())
                right[(string)(token["k"] ?? token["id"]) ?? token.ToString(Formatting.None)] = token;
            var keys = new List<string>();
            foreach (var pair in left)
                if (!right.TryGetValue(pair.Key, out JToken other) || !JToken.DeepEquals(pair.Value, other)) keys.Add(pair.Key);
            foreach (var pair in right)
                if (!left.ContainsKey(pair.Key)) keys.Add(pair.Key);
            return "[" + string.Join(" ", keys) + "]";
        }

        // A loose item dropped on a pack joins it, under the rules of the pack's window.
        internal static bool CanAddToPack(GameItem pack, GameItem item)
        {
            if (!ModEntry.Enabled || unpacking || item == null || !IsSealedPack(pack) || ReferenceEquals(pack, item) ||
                !TryGetOpenablePayload(pack, out var payload)) return false;
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (recipe == null || !PackagingMachine.CanJoinSealedPack(recipe, item) ||
                !GeneralHelper.IsItemOwned(pack, item)) return false;
            if (item.parentInventory != null && (!item.MayRemove() || item.MaxNumRemove() < item.unitCount)) return false;
            if (PackViews.TryGetValue(pack, out var view) &&
                (ReferenceEquals(item.parentInventory, view.Grid) || (view.Window.IsVisible() && view.Pending != null)))
                return false;
            int cost = PackViewCost(recipe, item);
            return cost > 0 && TryGetCapacityUsed(recipe, payload, out int used, allowFactory: false) &&
                used + cost <= recipe.SealedCapacity;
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
                if (items.Count == 0 || !TryPlaceItem(BuildDestinations(pack), items[items.Count - 1])) return;
                OverlayHandler.current?.UpdateInventoryStateUI();
                if (!view.Window.IsVisible())
                {
                    SettlePackView(view);
                    view.KeptItems = view.Grid.childItems.Count;
                }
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
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (recipe == null)
            {
                TryWithdrawAll(pack);
                return;
            }

            SyncPackViewStore();
            if (!EnsurePackViewRunner()) return;
            if (!PackViews.TryGetValue(pack, out var view))
            {
                view = CreatePackView(pack, recipe);
                PackViews.Add(pack, view);
            }
            // Unloading does not wait for later frames.
            if (!PackViewInSync(view)) RebuildPackView(view);
            while (view.Pending != null && PackViews.ContainsKey(pack)) FillPackView(view);
            if (!PackViews.ContainsKey(pack) || !PackViewInSync(view)) return;

            var destinations = BuildDestinations(pack);
            if (destinations.Count == 0) return;
            view.Filling = true;
            try
            {
                foreach (GameItem item in PackViewItems(view))
                    TryPlaceItem(destinations, item);
            }
            finally
            {
                view.Filling = false;
                CommitPackView(view);
            }
            AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
            OverlayHandler.current?.UpdateInventoryStateUI();
            if (view.Window.IsVisible())
            {
                if (view.Grid.childItems.Count == 0) view.Window.Hide();
                return;
            }
            SettlePackView(view);
            view.KeptItems = view.Grid.childItems.Count;
            packViewTrim = true;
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
                view.LastShownFrame = Time.frameCount;
                if (!PackViewInSync(view)) RebuildPackView(view);
                else if (view.Pending != null) FillPackView(view);
                else if (view.Touched) CommitPackView(view);
            }
            else if (view.Shown)
            {
                SettlePackView(view);
                view.KeptItems = view.Grid.childItems.Count;
                packViewTrim = true;
            }
            view.Shown = visible && PackViews.ContainsKey(pack);
        }

        // A closed window keeps its items for the next opening. A pack left empty is gone.
        private static void SettlePackView(PackView view)
        {
            if (view.Pending != null)
            {
                DropPackView(view);
                return;
            }
            if (view.Touched) CommitPackView(view);
            if (!PackViewInSync(view) || view.Grid.childItems.Count != 0 ||
                !TryGetItemCount(view.Pack, out int count) || count != 0) return;
            DropPackView(view);
            view.Pack.Destroy();
        }

        private static void RebuildPackView(PackView view)
        {
            ClearPackViewItems(view);
            if (!TryGetPayload(view.Pack, out var payload, out string raw))
            {
                DropPackView(view);
                return;
            }
            view.Raw = raw;
            view.Touched = false;
            view.Restored = view.BuildFrames = 0;
            view.CreateTicks = view.PlaceTicks = 0;
            view.Pending = new Queue<SealedEntry>(payload.TotalItemCount());
            foreach (SealedEntry entry in payload.Entries)
                for (int unit = 0; unit < entry.Quantity; unit++)
                    view.Pending.Enqueue(entry);
            FillPackView(view);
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
                while (view.Pending.Count > 0)
                {
                    long createStarted = Stopwatch.GetTimestamp();
                    item = InstantiateEntry(view.Pending.Peek(), isOwned: true);
                    long placeStarted = Stopwatch.GetTimestamp();
                    view.CreateTicks += placeStarted - createStarted;
                    if (item == null)
                    {
                        failure = "missing-item";
                        break;
                    }
                    bool placed = PlaceInPackView(view, item);
                    view.PlaceTicks += Stopwatch.GetTimestamp() - placeStarted;
                    if (!placed)
                    {
                        failure = "no-space";
                        break;
                    }
                    item = null;
                    view.Pending.Dequeue();
                    view.Restored++;
                    if (Stopwatch.GetTimestamp() - started > budget) break;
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
            if (view.Pending.Count > 0) return;
            view.Pending = null;
            double ms = 1000.0 / Stopwatch.Frequency;
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Window mode=sealed id={view.Pack.identifier} items={view.Restored} frames={view.BuildFrames} createMs={view.CreateTicks * ms:F2} placeMs={view.PlaceTicks * ms:F2}"));
        }

        private static bool PlaceInPackView(PackView view, GameItem item)
        {
            while (true)
            {
                SlotMarker slot = FindPackViewSlot(view.Grid, item);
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

        private static SlotMarker FindPackViewSlot(GameGridInventory grid, GameItem item)
        {
            int width = grid.inventoryShape.width, height = grid.inventoryShape.height;
            // First as the item is turned, so its record reads the same after a visit to the window.
            var shape = new GridShapeBuilder(item.modifiedShape);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                shape.SetTransform(x, y, item.modifiedShape.flipped, item.modifiedShape.orientation);
                SlotMarker slot = grid.TryInventorySlot(item, item.unitCount, shape);
                if (PackagingMachine.CanMoveWholeItem(slot, item)) return slot;
            }
            return FindEmptyWithdrawalSlot(grid, item, width, height);
        }

        private static void ClearPackViewItems(PackView view)
        {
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
                if (!IsPackGone(view.Pack) && view.Pending == null)
                {
                    view.Touched = true;
                    SettlePackView(view);
                }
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
                if (packViewTrim) TrimKeptPackViews();
            }
            while (PackViews.Count > 0);
            packViewStepFrame = -2;
        }

        // Closed windows keep their items up to a total. The ones closed longest ago go first.
        private static void TrimKeptPackViews()
        {
            packViewTrim = false;
            int kept = 0;
            foreach (PackView view in PackViews.Values)
                if (!view.Shown) kept += view.KeptItems;
            while (kept > MaxKeptPackViewItems)
            {
                PackView oldest = null;
                foreach (PackView view in PackViews.Values)
                    if (!view.Shown && (oldest == null || view.LastShownFrame < oldest.LastShownFrame))
                        oldest = view;
                if (oldest == null) break;
                kept -= oldest.KeptItems;
                DropPackView(oldest);
            }
        }
    }
}
