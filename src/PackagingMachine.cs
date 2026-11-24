using System;
using System.Collections.Generic;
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
                if (recipe.Count > 0 && recipe.Matches(item)) return true;
            }
            return false;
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
                if (recipe.Count == 0 || recipe.Count > candidates.Count ||
                    !DirectoryMaster.Has<GameItem>(recipe.OutputId)) continue;
                var batch = new List<GameItem>(recipe.Count);
                foreach (GameItem item in candidates)
                {
                    if (!recipe.Matches(item) || !GeneralHelper.IsItemOwned(item)) continue;
                    if (recipe.ConsumesInputs && (item.unitCount != 1 || item.MaxNumRemove() < 1)) continue;
                    batch.Add(item);
                    if (batch.Count == recipe.Count) break;
                }
                if (batch.Count != recipe.Count) continue;
                return PackBatch(recipe, batch);
            }
            return false;
        }

        private bool PackBatch(PackagingRecipe recipe, List<GameItem> batch)
        {
            GameItem pack = DirectoryMaster.Item(recipe.OutputId);
            bool finished = false;
            try
            {
                if (recipe.ConsumesInputs) CopyHighestHeat(batch, pack);
                pendingOutput = pack;
                if (GraphUtils.TryAcceptAll(output, pack) != 0) return false;

                if (recipe.ConsumesInputs)
                {
                    foreach (GameItem item in batch) item.Destroy();
                    finished = true;
                    return true;
                }

                foreach (GameItem item in batch)
                {
                    if (!TryMoveWholeItem(pack, item)) return false;
                }
                finished = true;
                return true;
            }
            finally
            {
                pendingOutput = null;
                if (!finished) RestoreInput(batch, pack);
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

        private void RestoreInput(List<GameItem> batch, GameItem bag)
        {
            foreach (GameItem item in batch)
            {
                if (item.parentInventory == input || TryMoveWholeItem(input, item)) continue;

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
