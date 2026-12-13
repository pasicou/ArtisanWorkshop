using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Packs that earlier versions made as containers become sealed packs where they lie.
        // A pack that cannot be recorded whole stays a container and can be emptied by hand.
        // Runs after a save is loaded and every morning, which catches a pack that entered
        // the store later or an empty one that was filled by hand.
        internal static void ConvertContainerPacks()
        {
            if (!IsReady || SaveManager.IsDecoding || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            long started = Stopwatch.GetTimestamp();
            int converted = 0, kept = 0, items = 0;
            foreach (GameItem pack in PlayerStore.Instance.FindAllItem())
            {
                if (!PackItemUse.TryGetContents(pack, out var contents)) continue;
                var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
                if (recipe == null || !recipe.SupportsSealed) continue;
                int count = contents.childItems.Count;
                if (count == 0) continue;
                if (TryConvertContainerPack(pack, contents, recipe))
                {
                    converted++;
                    items += count;
                }
                else
                {
                    kept++;
                }
            }
            if (converted == 0 && kept == 0) return;
            double ms = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            WorkshopDiagnostics.Record($"container packs converted={converted} kept={kept} items={items}");
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Container packs converted={converted} kept={kept} items={items} ms={ms:F2}"));
        }

        private static bool TryConvertContainerPack(GameItem pack, GameInventory contents, PackagingRecipe recipe)
        {
            GameInventory parent = pack.parentInventory;
            if (parent == null || (pack is GameItemElement element && element.IsDestroyed()) ||
                !GeneralHelper.IsItemEffectivelyOwned(pack)) return false;
            List<GameItem> children = contents.childItems;
            foreach (GameItem child in children)
                if (HopperHelper.IsHopper(child) || !GeneralHelper.IsItemOwned(child) ||
                    !DirectoryMaster.Has<GameItem>(child.identifier)) return false;

            GameItem replacement = null;
            bool placed = false;
            try
            {
                SortInReadingOrder(children);
                SealedPayload payload = BuildPayloadFromItems(children);
                if (payload.TotalItemCount() != children.Count) return false;
                replacement = recipe.CreateForProduction(sealedPack: true);
                // The sealed pack takes the container's cells, so the two must cover the same ones.
                if (replacement == null || !GridPacking.SameFootprint(replacement.shape, pack.shape)) return false;
                WritePayload(replacement, payload);
                if (GeneralHelper.HasCustomName(pack))
                    GeneralHelper.SetCustomName(replacement, GeneralHelper.GetCustomName(pack));
                if (pack.IsTag(BoughtPriceTag))
                    GeneralHelper.TrackBuyPrice(replacement, pack.GetTagReadonly(BoughtPriceTag).GetInt());
                replacement.modifiedShape = new GridShapeBuilder(replacement.modifiedShape).SetTransform(pack.modifiedShape);
                replacement.modifiedXOrigin = pack.modifiedXOrigin;
                replacement.modifiedYOrigin = pack.modifiedYOrigin;

                bool pinned = ItemPinHelper.IsPinned(pack);
                if (!parent.Expel(pack)) return false;
                placed = RestoreInventoryPlacement(parent, replacement) &&
                    ReferenceEquals(replacement.parentInventory, parent);
                if (!placed)
                {
                    RestoreInventoryPlacement(parent, pack);
                    return false;
                }
                if (pinned) ItemPinHelper.SetPinned(replacement, true);
                pack.Destroy();
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Container pack kept id=" + pack.identifier + ": " + error.Message);
                return placed;
            }
            finally
            {
                if (!placed) replacement?.Destroy();
            }
        }
    }
}
