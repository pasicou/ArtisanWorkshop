namespace ArtisanWorkshop
{
    internal static class CommonChemicalPack
    {
        internal const string Id = ModEntry.Id + "_common_chemical_pack";
        internal const string InputId = "common_chemical";
        internal const int InputCount = 4;
        internal const string AcidId = ModEntry.Id + "_large_acid_bottle";
        internal const string BaseId = ModEntry.Id + "_large_base_bottle";
        internal const string LipobondId = ModEntry.Id + "_large_lipobond_bottle";

        internal static GameItem Create()
        {
            GameItem pack = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(pack, "common_chemical_pack");
            pack.name = Loc.Get("item_common_chem_pack_name", "专业化学用品（基础）", "Pro Basic Chemical Supplies");
            pack.shortDescription = Loc.Get("item_common_chem_pack_desc",
                "激活后取出一瓶 2 L 酒精、一瓶 1 L 酸性溶液、一瓶 1 L 碱性溶液与一瓶 600 mL 脂合剂。请先留出摆放空间。",
                "Activate to unpack a 2 L alcohol bottle, a 1 L acid bottle, a 1 L base bottle, and a 600 mL lipobond bottle. Leave room for all four.");
            pack.SetGameItemType("CHEMICAL_SUPPLIES");
            pack.SetValue(50L * InputCount);
            pack.canActivateSlotItemFunc = (item, _, __) => RestrictedChemicalPack.CanUnpack(item);
            pack.mayActivateSlotItemFunc = (item, _, __) => RestrictedChemicalPack.CanUnpack(item);
            pack.onActivateSlotItemFunc = (item, _, __) => RestrictedChemicalPack.ConfirmOrUnpack(item, () => Unpack(item));
            return pack;
        }

        internal static GameItem CreateAcidBottle() => RestrictedChemicalPack.CreateBottle(
            AcidId, "large_acid_bottle", "med_bottle_red", 1000, 12,
            Loc.Get("item_large_acid_bottle_name", "大号酸性溶液瓶", "Large Acid Bottle"));

        internal static GameItem CreateBaseBottle() => RestrictedChemicalPack.CreateBottle(
            BaseId, "large_base_bottle", "med_bottle_blue", 1000, 12,
            Loc.Get("item_large_base_bottle_name", "大号碱性溶液瓶", "Large Base Bottle"));

        internal static GameItem CreateLipobondBottle() => RestrictedChemicalPack.CreateBottle(
            LipobondId, "large_lipobond_bottle", "med_bottle_small_pink", 600, 4,
            Loc.Get("item_large_lipobond_bottle_name", "大号脂合剂瓶", "Large Lipobond Agent Bottle"));

        private static void Unpack(GameItem pack)
        {
            if (!RestrictedChemicalPack.CanUnpack(pack)) return;

            GameItem alcohol = null;
            GameItem acid = null;
            GameItem baseBottle = null;
            GameItem lipobond = null;
            bool placed = false;
            try
            {
                alcohol = DirectoryMaster.Item("large_bottled_water");
                acid = DirectoryMaster.Item(AcidId);
                baseBottle = DirectoryMaster.Item(BaseId);
                lipobond = DirectoryMaster.Item(LipobondId);
                if (alcohol == null || acid == null || baseBottle == null || lipobond == null) return;

                alcohol.name = Loc.Get("item_large_alcohol_bottle_name", "一大瓶酒精", "Large Alcohol Bottle");
                WaterHelper.AddLiquid(alcohol, "alcohol", 1400000);
                WaterHelper.AddLiquid(alcohol, "water", 600000);

                WaterHelper.AddLiquid(acid, "acid", 1000000);
                PreBuildChemHelper.SetImpurity(acid, 200, 800);

                WaterHelper.AddLiquid(baseBottle, "base", 1000000);
                PreBuildChemHelper.SetImpurity(baseBottle, 200, 800);

                WaterHelper.AddLiquid(lipobond, "lipobond_agent", 600000);
                PreBuildChemHelper.SetImpurity(lipobond, 200, 800);

                RestrictedChemicalPack.CopyStolenHeat(pack, alcohol, acid, baseBottle, lipobond);

                placed = RestrictedChemicalPack.TryPlaceBottle(pack, alcohol) &&
                    RestrictedChemicalPack.TryPlaceBottle(pack, acid) &&
                    RestrictedChemicalPack.TryPlaceBottle(pack, baseBottle) &&
                    RestrictedChemicalPack.TryPlaceBottle(pack, lipobond);
                if (placed) pack.Destroy();
            }
            finally
            {
                if (!placed)
                {
                    alcohol?.Destroy();
                    acid?.Destroy();
                    baseBottle?.Destroy();
                    lipobond?.Destroy();
                }
            }
        }
    }
}
