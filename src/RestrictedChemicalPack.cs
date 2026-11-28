using System;

namespace ArtisanWorkshop
{
    internal static class RestrictedChemicalPack
    {
        internal const string Id = ModEntry.Id + "_restricted_chemical_pack";
        internal const string InputId = "restricted_chemical";
        internal const int InputCount = 4;
        internal const string PrecursorId = ModEntry.Id + "_large_precursor_bottle";
        internal const string ReducingAgentId = ModEntry.Id + "_large_reducing_agent_bottle";

        internal static GameItem Create()
        {
            GameItem pack = ItemDirectory.CreateEmptyItem()
                .SetSpriteAndShape("Items/items_material", "chemical2")
                .SetShape(new GridShapeBuilder().SetDataFill(3, 3));
            pack.name = ModEntry.Text("成组化学用品（管制）", "Pack of Restricted Chemical Supplies");
            pack.shortDescription = ModEntry.Text(
                "激活后取出一瓶 2 L 前体与一瓶 1 L 还原剂。请先留出摆放空间。",
                "Activate to unpack a 2 L precursor bottle and a 1 L reducing agent bottle. Leave room for both.");
            pack.SetGameItemType("CHEMICAL_SUPPLIES");
            ContrabandHelper.InitContrabandItem(pack, 2);
            pack.SetValue(100L * InputCount);
            pack.canActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.mayActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.onActivateSlotItemFunc = (item, _, __) => Activate(item);
            return pack;
        }

        internal static GameItem CreatePrecursorBottle() => CreateBottle(
            PrecursorId, "med_bottle_violet", 2000, 3, 24,
            ModEntry.Text("大号前体瓶", "Large Precursor Bottle"));

        internal static GameItem CreateReducingAgentBottle() => CreateBottle(
            ReducingAgentId, "med_bottle_orange", 1000, 2, 12,
            ModEntry.Text("大号还原剂瓶", "Large Reducing Agent Bottle"));

        private static GameItem CreateBottle(string id, string sprite, int capacityMl, int height, int value, string name)
        {
            GameItem bottle = ItemDirectory.CreateEmptyItem(id)
                .SetSpriteAndShape("Items/items_medical", sprite)
                .SetShape(new GridShapeBuilder().SetDataFill(2, height));
            bottle.name = name;
            bottle.shortDescription = LocHelper.GetLocalizedItem("item_" + sprite + "_desc");
            bottle.unitValue = value;
            WaterHelper.InitLiquidContainerItem(bottle, capacityMl, value);
            AudioHelper.InitPlasticContainer(bottle);
            return bottle;
        }

        private static bool CanUnpack(GameItem item) => ModEntry.Enabled && !SaveManager.IsDecoding &&
            item.parentInventory != null && GeneralHelper.IsItemEffectivelyOwned(item);

        private static void Activate(GameItem pack)
        {
            if (!CanUnpack(pack)) return;
            Action unpack = () => Unpack(pack);
            if (NetworkUpgrade.IsUnlocked("RETIRED_CHEMIST"))
            {
                unpack();
                return;
            }

            var prompt = GenericConfirmationUIManager.Instance;
            prompt.OpenPanel(LocHelper.GetLocalizedMechanic("mech_chemical_supplies_unpack_warning"),
                LocHelper.GetLocalizedMainMenu("yes"), LocHelper.GetLocalizedMainMenu("no"),
                () => { prompt.ClosePanel(); unpack(); }, () => prompt.ClosePanel());
        }

        private static void Unpack(GameItem pack)
        {
            if (!CanUnpack(pack)) return;

            GameItem precursor = null;
            GameItem reducingAgent = null;
            bool placed = false;
            try
            {
                precursor = DirectoryMaster.Item(PrecursorId);
                reducingAgent = DirectoryMaster.Item(ReducingAgentId);
                if (precursor == null || reducingAgent == null) return;

                WaterHelper.AddLiquid(precursor, "methylol", 1000000);
                WaterHelper.AddLiquid(precursor, "stabilizing_agent", 1000000);
                WaterHelper.AddLiquid(reducingAgent, "reducing_agent", 1000000);
                PreBuildChemHelper.SetImpurity(precursor, 200, 800);
                PreBuildChemHelper.SetImpurity(reducingAgent, 200, 800);
                if (StolenHelper.IsStolenItem(pack))
                {
                    int heat = StolenHelper.GetFoundChance(pack);
                    StolenHelper.SetHeat(precursor, heat);
                    StolenHelper.SetHeat(reducingAgent, heat);
                }

                placed = TryPlaceBottle(pack, precursor) && TryPlaceBottle(pack, reducingAgent);
                if (placed) pack.Destroy();
            }
            finally
            {
                // A generated bottle can safely be removed even after it has been placed.
                if (!placed)
                {
                    precursor?.Destroy();
                    reducingAgent?.Destroy();
                }
            }
        }

        private static bool TryPlaceBottle(GameItem pack, GameItem bottle)
        {
            if (PackagingMachine.TryMoveWholeItem(pack.parentInventory, bottle)) return true;
            var store = EmporiumEntry.Instance;
            return store != null &&
                ((MapUIManager.Instance != null && MapUIManager.Instance.isOutside &&
                    PackagingMachine.TryMoveWholeItem(store.afterhourWindow, bottle)) ||
                PackagingMachine.TryMoveWholeItem(store.backInvinvElement, bottle) ||
                PackagingMachine.TryMoveWholeItem(store.invElement, bottle) ||
                PackagingMachine.TryMoveWholeItem(store.showcaseElement, bottle) ||
                PackagingMachine.TryMoveWholeItem(store.frontInvinvElement, bottle));
        }
    }
}
