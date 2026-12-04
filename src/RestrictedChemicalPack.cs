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
            GameItem pack = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(pack, "restricted_chemical_pack");
            pack.name = Loc.Get("item_restricted_chem_pack_name", "专业化学用品（管制）", "Pro Restricted Chemical Supplies");
            pack.shortDescription = Loc.Get("item_restricted_chem_pack_desc",
                "激活后取出一瓶 2 L N-羟甲基碱溶液与一瓶 1 L 还原剂。请先留出摆放空间。",
                "Activate to unpack a 2 L N-methylol base bottle and a 1 L reducing agent bottle. Leave room for both.");
            pack.SetGameItemType("CHEMICAL_SUPPLIES");
            ContrabandHelper.InitContrabandItem(pack, 2);
            pack.SetValue(100L * InputCount);
            pack.canActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.mayActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.onActivateSlotItemFunc = (item, _, __) => ConfirmOrUnpack(item, () => Unpack(item));
            return pack;
        }

        internal static GameItem CreatePrecursorBottle() => CreateBottle(
            PrecursorId, "large_precursor_bottle", "med_bottle_violet", 2000, 24,
            Loc.Get("item_large_precursor_bottle_name", "大号N-羟甲基碱溶液瓶", "Large N-Methylol Base Bottle"));

        internal static GameItem CreateReducingAgentBottle() => CreateBottle(
            ReducingAgentId, "large_reducing_agent_bottle", "med_bottle_orange", 1000, 12,
            Loc.Get("item_large_reducing_agent_bottle_name", "大号还原剂瓶", "Large Reducing Agent Bottle"));

        internal static GameItem CreateBottle(string id, string spriteKey, string descSprite, int capacityMl, int value, string name)
        {
            GameItem bottle = ItemDirectory.CreateEmptyItem(id);
            ModEntry.SetInventorySprite(bottle, spriteKey);
            bottle.name = name;
            bottle.shortDescription = LocHelper.GetLocalizedItem("item_" + descSprite + "_desc");
            bottle.unitValue = value;
            if (ItemMouseDragHandler.current != null)
            {
                WaterHelper.InitLiquidContainerItem(bottle, capacityMl, value);
            }
            else
            {
                // Avoid vanilla InitWaterFeature touching ItemMouseDragHandler.current during headless/menu probes.
                bottle.EnableTag("LIQUID_CONTAINER_TAG");
                bottle.ModifyTag("LIQUID_CONTAINER_BASE_PRICE_TAG", state => state.Enable().SetInt(value), skipValidate: true);
                bottle.ModifyTag("LIQUID_CONTAINER_CAPACITY", state => state.Enable().SetInt(capacityMl * 1000), skipValidate: true);
                bottle.DisableTag("GRADUATED_CONTAINER_TAG", skipValidate: true);
                foreach (Liquid liquid in Liquid.Liquids)
                    bottle.ModifyTag(liquid.currentPart, state => state.Enable().SetInt(0), skipValidate: true);
                bottle.SetGameItemType("HOUSEHOLD_GOOD");
                bottle.SyncModifiedState();
            }
            AudioHelper.InitPlasticContainer(bottle);
            return bottle;
        }

        internal static bool CanUnpack(GameItem item) => ModEntry.Enabled && !SaveManager.IsDecoding &&
            item.parentInventory != null && GeneralHelper.IsItemEffectivelyOwned(item);

        internal static void ConfirmOrUnpack(GameItem pack, Action unpack)
        {
            if (!CanUnpack(pack)) return;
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

                if (!FillFromNativeBottle(precursor, PreBuildChemHelper.CreateFantaPrecusorBottle()) ||
                    !FillFromNativeBottle(reducingAgent, PreBuildChemHelper.CreateReducingAgentBottle())) return;
                CopyStolenHeat(pack, precursor, reducingAgent);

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

        internal static bool FillFromNativeBottle(GameItem bottle, GameItem sample)
        {
            if (sample == null) return false;
            try
            {
                int sampleCapacity = WaterHelper.GetTotalCapacity(sample);
                int bottleCapacity = WaterHelper.GetTotalCapacity(bottle);
                if (sampleCapacity <= 0 || bottleCapacity <= 0) return false;

                // Scale the factory's final composition, including any empty space left by other mods.
                int[] parts = WaterHelper.GetLiquidParts(sample);
                for (int i = 0; i < parts.Length; i++)
                {
                    int amount = (int)((long)parts[i] * bottleCapacity / sampleCapacity);
                    WorkshopChemistry.SetAmount(bottle, Liquid.Liquids[i].currentPart, amount);
                }
                WorkshopChemistry.Refresh(bottle);
                return true;
            }
            finally
            {
                sample.Destroy();
            }
        }

        internal static void CopyStolenHeat(GameItem pack, params GameItem[] bottles)
        {
            if (!StolenHelper.IsStolenItem(pack)) return;
            int heat = StolenHelper.GetFoundChance(pack);
            foreach (GameItem bottle in bottles)
                if (bottle != null) StolenHelper.SetHeat(bottle, heat);
        }

        internal static bool TryPlaceBottle(GameItem pack, GameItem bottle)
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
