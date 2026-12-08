using System;
using System.Collections.Generic;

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
        private static readonly Func<GameItem> SulfurFactory = RestrictedChemicalPack.ResolveNativeBottle("CreateSulfurBottle");
        private static readonly Func<GameItem> CultureFactory = RestrictedChemicalPack.ResolveNativeBottle("CreateCatalyticCultureBottle");
        private static bool HasAdditionalBottles => SulfurFactory != null && CultureFactory != null;

        internal static string Description() => HasAdditionalBottles
            ? Loc.Get("item_common_chem_pack_beta_desc",
                "激活后取出一瓶 2 L 酒精、一瓶 1 L 酸性溶液、一瓶 1 L 碱性溶液、一瓶 600 mL 脂合剂，以及硫磺和催化培养物各 4 小瓶。请先留出 12 瓶的空间。",
                "Activate to unpack a 2 L alcohol bottle, a 1 L acid bottle, a 1 L base bottle, a 600 mL lipobond bottle, and four small bottles each of sulfur and catalytic culture. Leave room for all 12.")
            : Loc.Get("item_common_chem_pack_desc",
                "激活后取出一瓶 2 L 酒精、一瓶 1 L 酸性溶液、一瓶 1 L 碱性溶液与一瓶 600 mL 脂合剂。请先留出摆放空间。",
                "Activate to unpack a 2 L alcohol bottle, a 1 L acid bottle, a 1 L base bottle, and a 600 mL lipobond bottle. Leave room for all four.");

        internal static GameItem Create()
        {
            GameItem pack = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(pack, "common_chemical_pack");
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

        private static bool CreateBottles(List<GameItem> bottles) =>
            RestrictedChemicalPack.TryAddFilledBottle(bottles, "large_bottled_water", PreBuildChemHelper.CreateMiniAlcoholBottle,
                Loc.Get("item_large_alcohol_bottle_name", "一大瓶酒精", "Large Alcohol Bottle")) &&
            RestrictedChemicalPack.TryAddFilledBottle(bottles, AcidId, PreBuildChemHelper.CreateAcidBottle) &&
            RestrictedChemicalPack.TryAddFilledBottle(bottles, BaseId, PreBuildChemHelper.CreateBaseBottle) &&
            RestrictedChemicalPack.TryAddFilledBottle(bottles, LipobondId, PreBuildChemHelper.CreateLipobondAgentBottle) &&
            (!HasAdditionalBottles ||
                (RestrictedChemicalPack.TryAddNativeBottles(bottles, SulfurFactory, InputCount) &&
                 RestrictedChemicalPack.TryAddNativeBottles(bottles, CultureFactory, InputCount)));
    }
}
