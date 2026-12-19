using System;
using System.Collections.Generic;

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
                "激活拆开后取出 2 L 酒精、1 L 酸性溶液、1 L 碱性溶液、600 mL 脂合剂、1 L 硫磺和 1 L 催化菌种各一瓶。请留出 6 瓶的空间。",
                "Activate to unpack 6 bottles: 2 L alcohol, 1 L acid, 1 L base, 600 mL lipobond, 1 L sulfur and 1 L catalytic culture.")
            : Loc.Get("item_common_chem_pack_desc",
                "激活拆开后取出一瓶 2 L 酒精、一瓶 1 L 酸性溶液、一瓶 1 L 碱性溶液与一瓶 600 mL 脂合剂。请先留出摆放空间。",
                "Activate to unpack a 2 L alcohol bottle, a 1 L acid bottle, a 1 L base bottle, and a 600 mL lipobond bottle. Leave room for all four.");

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
                RestrictedChemicalPack.ConfirmOrUnpack(item, () => RestrictedChemicalPack.UnpackBottles(item, CreateBottles));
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

        private static bool CreateBottles(List<GameItem> bottles) =>
            RestrictedChemicalPack.TryAddFilledBottle(bottles, "large_bottled_water", PreBuildChemHelper.CreateMiniAlcoholBottle,
                Loc.Get("item_large_alcohol_bottle_name", "一大瓶酒精", "Large Alcohol Bottle")) &&
            RestrictedChemicalPack.TryAddFilledBottle(bottles, AcidId, PreBuildChemHelper.CreateAcidBottle) &&
            RestrictedChemicalPack.TryAddFilledBottle(bottles, BaseId, PreBuildChemHelper.CreateBaseBottle) &&
            RestrictedChemicalPack.TryAddFilledBottle(bottles, LipobondId, PreBuildChemHelper.CreateLipobondAgentBottle) &&
            (!HasAdditionalBottles ||
                (RestrictedChemicalPack.TryAddFilledBottle(bottles, SulfurId, SulfurFactory) &&
                 RestrictedChemicalPack.TryAddFilledBottle(bottles, CultureId, CultureFactory)));
    }
}
