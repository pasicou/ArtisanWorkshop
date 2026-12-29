using System;
using System.Linq;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const string BreederCell = "energy_credit_breeder";
        private const string AdvancedBooster = "turbo_booster_adv";

        // PlayerStore runs early callbacks before ordinary ones, with a hopper window between.
        // Register on the shell, never on a window or on the global end-of-night loop.
        private static void InstallCharging(GameItem pack, PackagingRecipe recipe)
        {
            if (recipe.InputId != BreederCell && recipe.InputId != AdvancedBooster) return;
            pack.onCycleEndEarlySlotItemFunc = (item, _, __) => ChargePackedItems(item, true);
            if (recipe.InputId == AdvancedBooster)
                pack.onCycleEndSlotItemFunc = (item, _, __) => ChargePackedItems(item, false);
        }

        private static void ChargePackedItems(GameItem pack, bool early)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || unpacking) return;
            if (PackViews.TryGetValue(pack, out var view) && !CommitPackView(view)) return;
            if (!TryGetPayload(pack, out var payload)) return;
            var result = new SealedPayload();
            bool changed = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                var next = ChargeRecord(entry, early);
                changed |= !ReferenceEquals(next, entry);
                result.AddEntry(next.Copy(next.Quantity));
            }
            if (changed) WritePayloadIfChanged(pack, result);
        }

        // A record represents identical units. The vanilla breeder and booster transitions are
        // deterministic. Restore only the record being processed and preserve missing items as-is.
        private static SealedEntry ChargeRecord(SealedEntry entry, bool early)
        {
            bool cell = entry.Identifier == BreederCell;
            if (cell ? !early : entry.Identifier != AdvancedBooster || entry.Descendants == null)
                return entry;
            GameItem item = null;
            try
            {
                if (!IsLoaded(entry)) return entry;
                if (!cell && early && !ReadDescendants(entry).Any(child =>
                        child.Parent == 0 && child.Entry.Identifier == BreederCell)) return entry;
                item = RestoreOrKeep(entry, isOwned: true);
                if (item == null) return entry;
                var slot = cell ? null : MachineHelper.GetBatterySlot(item);
                var battery = cell ? item : slot?.childItem;
                if (battery == null) return entry;
                if (early)
                {
                    if (battery.identifier != BreederCell || battery.onCycleEndEarlySlotItemFunc == null)
                        return entry;
                    battery.onCycleEndEarlySlotItemFunc(battery, battery.parentInventory,
                        battery.GetIncompleteSlotInInventory());
                    if (!cell) MachineTurboBoosterAdv.UpdateSprite(item, slot);
                }
                else
                {
                    if (item.onCycleEndSlotItemFunc == null) return entry;
                    item.onCycleEndSlotItemFunc(item, item.parentInventory, item.GetIncompleteSlotInInventory());
                }
                return CaptureEntry(item, entry.Quantity);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Packed charge unchanged: " + entry.Identifier + ": " + error.Message);
                return entry;
            }
            finally { item?.Destroy(); }
        }
    }
}
