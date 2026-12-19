using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class RestrictedChemicalPack
    {
        internal const string Id = ModEntry.Id + "_restricted_chemical_pack";
        internal const string SaltpeterId = ModEntry.Id + "_large_saltpeter_bottle";
        internal const string InputId = "restricted_chemical";
        internal const int InputCount = 4;
        internal const string PrecursorId = ModEntry.Id + "_large_precursor_bottle";
        internal const string ReducingAgentId = ModEntry.Id + "_large_reducing_agent_bottle";
        private static readonly Func<GameItem> SaltpeterFactory = ResolveNativeBottle("CreateSaltpeterBottle");

        internal static string Description() => SaltpeterFactory != null
            ? Loc.Get("item_restricted_chem_pack_beta_desc",
                "激活拆开后取出 2 L N-羟甲基碱溶液、1 L 还原剂和 600 mL 硝石各一瓶。请留出 3 瓶的空间。",
                "Activate to unpack 3 bottles: 2 L N-methylol base, 1 L reducing agent and 600 mL saltpeter.")
            : Loc.Get("item_restricted_chem_pack_desc",
                "激活拆开后取出一瓶 2 L N-羟甲基碱溶液与一瓶 1 L 还原剂。请先留出摆放空间。",
                "Activate to unpack a 2 L N-methylol base bottle and a 1 L reducing agent bottle. Leave room for both.");

        internal static GameItem Create()
        {
            GameItem pack = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(pack, "restricted_chemical_pack");
            pack.EnableTag(SealedPacks.FullTag);
            pack.name = Loc.Get("item_restricted_chem_pack_name", "专业化学用品（管制）", "Pro Restricted Chemical Supplies");
            pack.shortDescription = Description();
            pack.SetGameItemType("CHEMICAL_SUPPLIES");
            ContrabandHelper.InitContrabandItem(pack, 2);
            pack.SetValue(100L * InputCount);
            pack.canActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.mayActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.onActivateSlotItemFunc = (item, _, __) =>
                ConfirmOrUnpack(item, () => UnpackBottles(item, CreateBottles));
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

        internal static GameItem CreateSaltpeterBottle() => RestrictedChemicalPack.CreateBottle(
            SaltpeterId, "large_saltpeter_bottle", "med_bottle_saltpeter", 600, 12,
            Loc.Get("item_large_saltpeter_bottle_name", "大号硝石瓶", "Large Saltpeter Bottle"));

        private static bool CreateBottles(List<GameItem> bottles) =>
            TryAddFilledBottle(bottles, PrecursorId, PreBuildChemHelper.CreateFantaPrecusorBottle) &&
            TryAddFilledBottle(bottles, ReducingAgentId, PreBuildChemHelper.CreateReducingAgentBottle) &&
            (SaltpeterFactory == null || TryAddFilledBottle(bottles, SaltpeterId, SaltpeterFactory));

        internal static Func<GameItem> ResolveNativeBottle(string name)
        {
            var factory = AccessTools.Method(typeof(PreBuildChemHelper), name, Type.EmptyTypes);
            return factory != null && factory.IsStatic && factory.ReturnType == typeof(GameItem)
                ? (Func<GameItem>)factory.CreateDelegate(typeof(Func<GameItem>))
                : null;
        }

        internal static void UnpackBottles(GameItem pack, Func<List<GameItem>, bool> createBottles)
        {
            if (!CanUnpack(pack)) return;

            var bottles = new List<GameItem>();
            bool placed = false;
            try
            {
                if (!createBottles(bottles)) return;
                CopyStolenHeat(pack, bottles);
                foreach (GameItem bottle in bottles)
                    if (!TryPlaceBottle(pack, bottle)) return;
                pack.Destroy();
                placed = true;
            }
            finally
            {
                // A generated bottle can safely be removed even after it has been placed.
                if (!placed)
                    foreach (GameItem bottle in bottles)
                        bottle.Destroy();
            }
        }

        internal static bool TryAddFilledBottle(List<GameItem> bottles, string id, Func<GameItem> sampleFactory,
            string name = null)
        {
            GameItem bottle = DirectoryMaster.Item(id);
            if (bottle == null) return false;
            bottles.Add(bottle);
            if (name != null) bottle.name = name;
            return FillFromNativeBottle(bottle, sampleFactory());
        }

        private static bool FillFromNativeBottle(GameItem bottle, GameItem sample)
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

        private static void CopyStolenHeat(GameItem pack, List<GameItem> bottles)
        {
            if (!StolenHelper.IsStolenItem(pack)) return;
            int heat = StolenHelper.GetFoundChance(pack);
            foreach (GameItem bottle in bottles)
                StolenHelper.SetHeat(bottle, heat);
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
