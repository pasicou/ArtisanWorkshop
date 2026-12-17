using System;
using System.Collections.Generic;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Packs that earlier versions made become, where they lie, what their items are made into now:
        // a container becomes a sealed pack, a pack of a retired recipe the product of the current one.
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
                // Without a current recipe for its items, a retired pack keeps its own.
                bool isReplaced = recipe.IsRetired && PackagingRecipe.InputRecipes(recipe.InputId).Count > 0;
                bool isContainer = PackItemUse.TryGetContents(pack, out var contents);
                if (!isContainer && !isReplaced) continue;
                int count = 0;
                if (isContainer) count = contents.childItems.Count;
                else TryGetItemCount(pack, out count);
                if (count == 0) continue;
                if (TryConvertPack(pack, contents, isReplaced ? null : recipe))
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

        // The items of a container are its children, those of a sealed pack are rebuilt for a moment.
        // Without a recipe, the one that fits all of them now is used.
        private static bool TryConvertPack(GameItem pack, GameInventory contents, PackagingRecipe recipe)
        {
            if (pack.parentInventory == null || (pack is GameItemElement element && element.IsDestroyed()) ||
                !GeneralHelper.IsItemEffectivelyOwned(pack)) return false;
            var items = new List<GameItem>();
            GameItem product = null;
            bool placed = false;
            try
            {
                if (contents != null)
                {
                    items.AddRange(contents.childItems);
                    foreach (GameItem item in items)
                        if (HopperHelper.IsHopper(item) || !GeneralHelper.IsItemOwned(item) ||
                            !DirectoryMaster.Has<GameItem>(item.identifier)) return false;
                    SortInReadingOrder(items);
                }
                else
                {
                    if (!TryGetPayload(pack, out var old)) return false;
                    foreach (SealedEntry entry in old.Entries)
                        for (int i = 0; i < entry.Quantity; i++)
                        {
                            GameItem item = InstantiateEntry(entry);
                            if (item == null) return false;
                            items.Add(item);
                        }
                }

                recipe = recipe ?? PackagingRecipe.FindForAll(items);
                product = recipe?.CreateForProduction(sealedPack: !recipe.ConsumesInputs);
                if (product == null) return false;
                if (recipe.ConsumesInputs)
                {
                    if (!items.TrueForAll(item => item.unitCount == 1)) return false;
                    LargeWaterFilter.TakeOver(product, items);
                }
                else
                {
                    SealedPayload payload = BuildPayloadFromItems(items);
                    if (payload.TotalItemCount() != items.Count) return false;
                    WritePayload(product, payload);
                }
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
    }
}
