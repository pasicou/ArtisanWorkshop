using System;

namespace ArtisanWorkshop
{
    internal static class CommonChemicalPack
    {
        internal const string Id = ModEntry.Id + "_common_chemical_pack";
        internal const string SulfurId = ModEntry.Id + "_large_sulfur_bottle";
        internal const string CultureId = ModEntry.Id + "_large_catalytic_culture_bottle";
        internal const string InputId = "common_chemical";
        internal const int InputCount = 4;
        internal const string AcidId = ModEntry.Id + "_large_acid_bottle";
        internal const string BaseId = ModEntry.Id + "_large_base_bottle";
        internal const string LipobondId = ModEntry.Id + "_large_lipobond_bottle";
        private static readonly Func<GameItem> SulfurFactory = RestrictedChemicalPack.ResolveNativeBottle("CreateSulfurBottle");
        private static readonly Func<GameItem> CultureFactory = RestrictedChemicalPack.ResolveNativeBottle("CreateCatalyticCultureBottle");
        private static bool HasAdditionalBottles => SulfurFactory != null && CultureFactory != null;

        internal static string Description() => HasAdditionalBottles
            ? Loc.Get("item_common_chem_pack_beta_desc",
                "激活拆开后取出原版基础化学用品大瓶装，其他模组新增的产物会按 4 份原样一并拆出。请先留出摆放空间。",
                "Activate to unpack large bottles of vanilla basic chemical supplies; extra items added by other mods unpack as 4 standard units. Leave room first.")
            : Loc.Get("item_common_chem_pack_desc",
                "激活拆开后取出原版基础化学用品大瓶装，其他模组新增的产物会按 4 份原样一并拆出。请先留出摆放空间。",
                "Activate to unpack large bottles of vanilla basic chemical supplies; extra items added by other mods unpack as 4 standard units. Leave room first.");

        internal static GameItem Create()
        {
            GameItem pack = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(pack, "common_chemical_pack");
            pack.EnableTag(SealedPacks.FullTag);
            pack.name = Loc.Get("item_common_chem_pack_name", "专业化学用品（基础）", "Pro Basic Chemical Supplies");
            pack.shortDescription = Description();
            pack.SetGameItemType("CHEMICAL_SUPPLIES");
            pack.SetValue(50L * InputCount);
            pack.canActivateSlotItemFunc = (item, _, __) => RestrictedChemicalPack.CanUnpack(item);
            pack.mayActivateSlotItemFunc = (item, _, __) => RestrictedChemicalPack.CanUnpack(item);
            pack.onActivateSlotItemFunc = (item, _, __) =>
                RestrictedChemicalPack.ConfirmOrUnpack(item, () => ChemicalSupplies.Unpack(item, InputId, InputCount * SealedPacks.Pages(item), InputCount));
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

        internal static GameItem CreateSulfurBottle() => RestrictedChemicalPack.CreateBottle(
            SulfurId, "large_sulfur_bottle", "med_bottle_sulfur", 1000, 12,
            Loc.Get("item_large_sulfur_bottle_name", "大号硫磺瓶", "Large Sulfur Bottle"));

        internal static GameItem CreateCultureBottle() => RestrictedChemicalPack.CreateBottle(
            CultureId, "large_catalytic_culture_bottle", "med_bottle_catalytic_culture", 1000, 12,
            Loc.Get("item_large_catalytic_culture_bottle_name", "大号催化菌种瓶", "Large Catalytic Culture Bottle"));
    }
}
