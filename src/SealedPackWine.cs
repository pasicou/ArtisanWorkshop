using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    // Wine in packs. A bottle that is not finished works in the crate's window as anywhere else: it is opened,
    // filled and started there. The night then takes every fermenting and finished bottle a step further, and a
    // bottle whose wine is done leaves the crate.
    // No list of these bottles is kept: their records say which they are, wherever the pack goes.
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
            foreach (SealedTag tag in entry.Tags)
                if (tag.Key == WineHelper.WINE_CONTAINER_STATE) return tag.IntValue;
            return 0;
        }

        private static bool IsFermenting(SealedEntry entry) => WineState(entry) == 1;

        // The pack's own step of the night, called by the game as for a loose bottle. One bottle of each record is
        // made and given its own step, so the wine of other mods and what they change about ageing count too.
        private static void LetWineAge(GameItem pack)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || unpacking) return;
            if (PackViews.TryGetValue(pack, out var view)) CommitPackView(view);
            if (!TryGetPayload(pack, out var payload)) return;
            bool any = false;
            foreach (SealedEntry entry in payload.Entries) any |= WineState(entry) > 0;
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (!any || recipe == null) return;

            long started = Stopwatch.GetTimestamp();
            int made = 0, left = 0;
            var result = new SealedPayload();
            var merge = new SealedEntryMerge(result);
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                int before = WineState(entry);
                GameItem bottle = before > 0 ? RestoreOrKeep(entry, isOwned: true) : null;
                if (bottle == null)
                {
                    // As it was, also when it cannot be read or made (its mod is not loaded).
                    result.AddEntry(entry.Copy(entry.Quantity));
                    continue;
                }
                made++;
                SealedEntry aged;
                bool leaves;
                try
                {
                    bottle.onCycleEndSlotItemFunc?.Invoke(bottle, null, null);
                    aged = CaptureEntry(bottle, entry.Quantity);
                    // Finished tonight, or on an earlier night that had no room for it.
                    leaves = WineState(aged) > 1 && (before == 1 || !recipe.Matches(bottle)) && pack.unitCount == 1;
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[ArtisanWorkshop] Packed wine left as it was: " + entry.Identifier + ": " + error.Message);
                    ReleasePackViewItem(bottle);
                    result.AddEntry(entry.Copy(entry.Quantity));
                    continue;
                }
                int gone = leaves ? PutOut(pack, bottle, aged) : 0;
                if (gone == 0) ReleasePackViewItem(bottle);
                left += gone;
                if (gone < entry.Quantity) merge.Add(aged.Copy(entry.Quantity - gone));
            }
            if (result.TotalItemCount() == 0 && Options.DiscardEmptyPacks) pack.Destroy();
            else WritePayload(pack, result);
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Wine night id={pack.identifier} items={payload.TotalItemCount()} made={made} out={left} ms={(Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency:F1}"));
        }

        // Puts the bottles of one record beside their pack, or in the store. Returns how many found room.
        private static int PutOut(GameItem pack, GameItem first, SealedEntry entry)
        {
            int placed = 0;
            GameItem bottle = first;
            try
            {
                var destinations = BuildDestinations(pack);
                while (placed < entry.Quantity)
                {
                    bottle = placed == 0 ? first : RestoreOrKeep(entry, isOwned: true);
                    if (bottle == null || !TryPlaceItem(destinations, bottle)) break;
                    bottle = null;
                    placed++;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Packed wine not put out: " + error.Message);
                // Placed after all: it must not stay in the record as well.
                if (bottle?.parentInventory != null)
                {
                    bottle = null;
                    placed++;
                }
            }
            // The first is the caller's to release.
            if (bottle != null && !ReferenceEquals(bottle, first)) ReleasePackViewItem(bottle);
            return placed;
        }
    }
}
