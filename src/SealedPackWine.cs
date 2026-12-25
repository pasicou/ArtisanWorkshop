using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArtisanWorkshop
{
    // Wine in packs. A bottle that is not finished works in the crate's window as anywhere else: it is opened,
    // filled and started there. The night counts on in the pack's record: the days left of a fermenting bottle, the
    // age and value of a finished one. A bottle whose wine is done leaves the crate.
    // Only a bottle that is done is made: players keep hundreds, and making one takes milliseconds.
    internal static partial class SealedPacks
    {
        private const string WineGridTag = ModEntry.Id + "_wine_grid";

        private static bool IsPackedWine(GameItem item) =>
            item?.parentInventory?.IsTag(WineGridTag) == true && item.IsTag(WineHelper.WINE_CONTAINER_TAG);

        private static void SetUpWineGrid(GameGridInventory grid)
        {
            grid.EnableTag(WineGridTag);
            // Drunk or emptied, a finished bottle would no longer be what its pack holds.
            // The game activates an item only if neither the item nor its grid says no.
            grid.mayActivateSlotItemFunc = (_, __, ___) => false;
        }

        // Nor is one poured out. An unfinished bottle may be.
        private static void RefusePouringPackedWine(GameItem __0, ref bool __result)
        {
            if (__result && IsPackedWine(__0) && !WineHelper.CanModifyLiquid(__0)) __result = false;
        }

        internal static void AddPackedWineTooltip(RichTextBuilder builder, GameItem item)
        {
            if (IsPackedWine(item) && WineHelper.IsFinishedWine(item))
                builder.AddLine(Loc.Get("tooltip_packed_wine", "请取出后再使用", "Take it out to use it"),
                    color: RenderHandler.ColorPalette.LightYellow);
        }

        // 0 not started, 1 fermenting, 2 finished.
        private static int WineState(SealedEntry entry)
        {
            if (entry.Quantity <= 0 || entry.Tags == null || !entry.HasTag(WineHelper.WINE_CONTAINER_TAG)) return 0;
            return TagInt(entry, WineHelper.WINE_CONTAINER_STATE);
        }

        private static bool IsFermenting(SealedEntry entry) => WineState(entry) == 1;

        private static int TagInt(SealedEntry entry, string key)
        {
            foreach (SealedTag tag in entry.Tags)
                if (tag.Key == key) return tag.IntValue;
            return 0;
        }

        // In place of the old tag, which copies of the record may share. A new one goes where the capture sorts it.
        private static void SetTagInt(SealedEntry entry, string key, int value)
        {
            var state = new TagSystem().GetTag(key).Enable();
            state.SetInt(value);
            int at = entry.Tags.FindIndex(tag => string.CompareOrdinal(tag.Key, key) >= 0);
            if (at < 0) entry.Tags.Add(CaptureTag(key, state));
            else if (entry.Tags[at].Key == key) entry.Tags[at] = CaptureTag(key, state);
            else entry.Tags.Insert(at, CaptureTag(key, state));
        }

        // An item without a picture or a window, which are what makes a bottle slow to make.
        private sealed class RecordedWine : GameItem
        {
            internal RecordedWine(string identifier) : base(identifier) { }
            public override void Validate() { }
            public override void Destroy() { }
        }

        // The game's own step on an item with the record's tags and value, so that wine ages in a pack by the rules
        // other mods add to that step (wine that does not age, or gains value its own way).
        private static void AgeWine(SealedEntry entry)
        {
            try
            {
                var wine = new RecordedWine(entry.Identifier);
                RestoreEntryValues(wine, entry);
                if (entry.ItemTypes != null) wine.itemTypes = new List<string>(entry.ItemTypes);
                RestoreEntryTags(wine, entry);
                RestoreEntryFeatures(wine, entry);
                WineHelper.OnAgeWine(wine);
                entry.Tags = CaptureTags(wine);
                entry.UnitValue = wine.unitValue;
                entry.UnitBaseValue = wine.unitBaseValue;
                entry.LateUnitValue = wine.lateUnitValue;
                entry.BackupUnitValue = wine.backupUnitValue;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Packed wine not aged: " + entry.Identifier + ": " + error.Message);
            }
        }

        // The pack's own step of the night, called by the game as for a loose bottle (WineHelper.InitWineBottle).
        private static void LetWineAge(GameItem pack)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || unpacking) return;
            if (PackViews.TryGetValue(pack, out var view)) CommitPackView(view);
            if (!TryGetPayload(pack, out var payload)) return;
            bool any = false;
            foreach (SealedEntry entry in payload.Entries) any |= WineState(entry) > 0;
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (!any || recipe == null) return;

            // A stack of packs has one record: what left it would leave every pack of the stack.
            bool room = pack.unitCount == 1;
            var result = new SealedPayload();
            var merge = new SealedEntryMerge(result);
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                SealedEntry next = entry.Copy(entry.Quantity);
                int state = IsLoaded(entry) ? WineState(entry) : 0;
                // Started inside the crate, and another mod brings it on: it can only do so outside.
                bool stalled = state == 1 && TagInt(next, WineHelper.WINE_YEAST_POWER_INT) <= 0;
                if (state == 1)
                    SetTagInt(next, WineHelper.FERMENTATION_TIME_REMAINING_INT,
                        TagInt(next, WineHelper.FERMENTATION_TIME_REMAINING_INT) - TagInt(next, WineHelper.WINE_YEAST_POWER_INT));
                else if (state == 2)
                    AgeWine(next);
                bool done = state == 1 && !stalled && TagInt(next, WineHelper.FERMENTATION_TIME_REMAINING_INT) <= 0;
                // Finished on an earlier night that had no room for it.
                bool waits = state == 2 && recipe.HoldsUnfinishedWine;
                if (done || ((waits || stalled) && room))
                {
                    int gone = PutOut(pack, ref next, done, ref room);
                    if (gone > 0) next.Quantity -= gone;
                }
                if (next.Quantity <= 0) continue;
                if (state > 0) merge.Add(next);
                // As it was, also when it cannot be read.
                else result.AddEntry(next);
            }
            if (result.TotalItemCount() == 0 && Options.DiscardEmptyPacks) pack.Destroy();
            else WritePayload(pack, result);
        }

        // Finishes the bottles of one record if they are done, and puts them beside their pack or in the store while
        // there is room. Returns how many are out; the record is then that of the others.
        private static int PutOut(GameItem pack, ref SealedEntry entry, bool finish, ref bool room)
        {
            int placed = 0;
            GameItem bottle = null;
            try
            {
                bottle = RestoreOrKeep(entry, isOwned: true);
                if (bottle == null) return 0;
                if (finish)
                {
                    // The game's own, so that other mods' wine is finished their way.
                    WineHelper.FinishFermentation(bottle);
                    entry = CaptureEntry(bottle, entry.Quantity);
                }
                if (!room) return 0;
                var destinations = BuildDestinations(pack);
                while (bottle != null)
                {
                    if (!TryPlaceItem(destinations, bottle))
                    {
                        room = false;
                        break;
                    }
                    bottle = ++placed < entry.Quantity ? RestoreOrKeep(entry, isOwned: true) : null;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Packed wine not put out: " + entry.Identifier + ": " + error.Message);
                // Placed after all: it must not stay in the record as well.
                if (bottle?.parentInventory != null)
                {
                    bottle = null;
                    placed++;
                }
            }
            finally
            {
                if (bottle != null) ReleasePackViewItem(bottle);
            }
            return placed;
        }
    }
}
