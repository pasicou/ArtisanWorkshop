using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Packs that earlier versions made as containers become sealed packs where they lie, and packs
        // of a retired recipe become the one item that their contents make now.
        // A pack that cannot be converted whole stays as it is and can be emptied by hand.
        // Runs after a save is loaded and every morning, which catches a pack that entered
        // the store later or an empty one that was filled by hand.
        internal static void ConvertOldPacks()
        {
            if (!IsReady || SaveManager.IsDecoding || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            long started = Stopwatch.GetTimestamp();
            int converted = 0, kept = 0, items = 0;
            foreach (GameItem pack in PlayerStore.Instance.FindAllItem())
            {
                var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
                if (recipe == null || !recipe.SupportsSealed) continue;
                bool isContainer = PackItemUse.TryGetContents(pack, out var contents);
                if (!isContainer && !recipe.IsRetired) continue;
                int count = 0;
                if (isContainer) count = contents.childItems.Count;
                else TryGetItemCount(pack, out count);
                if (count == 0) continue;
                if (recipe.IsRetired ? TryCombinePack(pack, contents) : TryConvertContainerPack(pack, contents, recipe))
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
            WorkshopDiagnostics.Record($"old packs converted={converted} kept={kept} items={items}");
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Old packs converted={converted} kept={kept} items={items} ms={ms:F2}"));
        }

        // The items of a container pack are its children, those of a sealed one are rebuilt for a moment.
        private static bool TryCombinePack(GameItem pack, GameInventory contents)
        {
            if (!CanReplace(pack)) return false;
            var items = new List<GameItem>();
            GameItem product = null;
            bool placed = false;
            try
            {
                if (contents != null) items.AddRange(contents.childItems);
                else
                {
                    if (!TryGetPayload(pack, out var payload)) return false;
                    foreach (SealedEntry entry in payload.Entries)
                        for (int i = 0; i < entry.Quantity; i++)
                        {
                            GameItem item = InstantiateEntry(entry);
                            if (item == null) return false;
                            items.Add(item);
                        }
                }
                if (!PackagingRecipe.TryFindForItem(items[0], out var recipe) || !recipe.ConsumesInputs ||
                    !items.TrueForAll(item => recipe.Matches(item) && item.unitCount == 1 && GeneralHelper.IsItemOwned(item)))
                    return false;
                product = recipe.CreateForProduction();
                if (product == null) return false;
                LargeWaterFilter.TakeOver(product, items);
                return TryReplacePack(pack, product, ref placed);
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Old pack kept id=" + pack.identifier + ": " + error.Message);
                return placed;
            }
            finally
            {
                if (!placed) product?.Destroy();
                if (contents == null)
                    foreach (GameItem item in items) item.Destroy();
            }
        }

        private static bool CanReplace(GameItem pack) =>
            pack.parentInventory != null && !(pack is GameItemElement element && element.IsDestroyed()) &&
            GeneralHelper.IsItemEffectivelyOwned(pack);

        // Puts the replacement where the pack lies and destroys the pack, or leaves everything as it was.
        // Once placed, the replacement stays, whatever fails after that.
        private static bool TryReplacePack(GameItem pack, GameItem replacement, ref bool placed)
        {
            GameInventory parent = pack.parentInventory;
            // The replacement takes the pack's cells, so the two must cover the same ones.
            if (!GridPacking.SameFootprint(replacement.shape, pack.shape)) return false;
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

        private static bool TryConvertContainerPack(GameItem pack, GameInventory contents, PackagingRecipe recipe)
        {
            if (!CanReplace(pack)) return false;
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
                if (replacement == null) return false;
                WritePayload(replacement, payload);
                return TryReplacePack(pack, replacement, ref placed);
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
