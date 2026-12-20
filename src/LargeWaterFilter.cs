using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class LargeWaterFilter
    {
        internal const string Id = ModEntry.Id + "_large_water_filter";
        internal const string AdvancedId = ModEntry.Id + "_self_cleaning_filter";
        internal const string AdvancedInputId = "water_filter_adv";
        internal const string HydraId = ModEntry.Id + "_hydra_purifier";
        internal const string HydraInputId = "portable_water_purifier";
        private const int HydraDurability = 300;
        private const int HydraValue = 325;
        private const int HydraResidual = 25;
        private const int HydraPercent = 115;
        internal const string FabricId = ModEntry.Id + "_kotton_fabric_pack";
        internal const string FabricInputId = "kotton_fabric";
        private const int FabricVanillaDurability = 1000;
        internal const string ReedId = ModEntry.Id + "_hydroreed_filter_pack";
        internal const string ReedInputId = "hydroreed_filter";
        internal const int ReedInputCount = 7;
        // 200 and a quarter more: the crop grows with a rank of the Dense gene.
        private const int ReedVanillaDurability = 250;
        private const long ReedValue = 20L;
        internal const string InputId = "water_filter";
        internal const int InputCount = 6;
        internal const string SpriteKey = "large_water_filter";
        private const int VanillaMaxDurability = 400;
        internal const int MaxDurability = VanillaMaxDurability * 9;
        private const int FilterSize = 22;
        private const long BaseValue = 25L * InputCount;
        private const int ZeroDurabilityValue = InputCount;

        internal static GameItem Create() => CreateFilter(false);
        internal static GameItem CreateAdvanced() => CreateFilter(true);

        private static GameItem CreateFilter(bool advanced)
        {
            GameItem filter = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(filter, advanced ? "self_cleaning_filter" : SpriteKey);
            filter.SetGameItemType("HOUSEHOLD_GOOD");
            filter.SetGameItemType("FILTER");
            filter.SetGameItemType("WATER_PURIFICATION_SUPPLY");
            filter.ModifyTag("FILTER_SIZE_TAG", state => state.Enable().SetInt(FilterSize));
            filter.EnableTag("WATER_FILTER");
            filter.EnableTag(SealedPacks.FullTag);
            if (advanced)
            {
                filter.name = Loc.PackName(AdvancedId, "一体化自净过滤设备", "Integrated Self-Cleaning Filter");
                filter.shortDescription = Loc.Get("item_self_cleaning_filter_desc",
                    "由 6 个高级滤水器合成。耐久上限和装槽后的每周期自净恢复量均为单件的 9 倍，不可拆分。",
                    "Combines 6 advanced filters. 9× durability and recovery per cycle while installed. Cannot be unpacked.");
                filter.SetGameItemType("LUXURY_ITEM");
                filter.SetValue(350L * InputCount);
                DurabilityHelper.InitItemWithDurability(filter, MaxDurability);
                filter.onCycleEndSlotItemFunc = (item, _, _) =>
                    DurabilityHelper.ChangeDurability(item, 50 * 9 * SealedPacks.Pages(item));
            }
            else
            {
                filter.name = Loc.Get("item_large_water_filter_name", "大型滤水器", "Large Water Filter");
                filter.shortDescription = Loc.Get("item_large_water_filter_desc",
                    "由 6 个滤水器打包而成，耐久上限为普通滤水器的 9 倍，不可拆分。",
                    "Packed from 6 water filters with 9x max durability. Cannot be unpacked.");
                filter.SetValue(BaseValue);
                DurabilityHelper.InitItemWithDurabilityPricingMode2(filter, MaxDurability, ZeroDurabilityValue);
            }
            AudioHelper.InitPlasticContainer(filter);
            return filter;
        }

        // A combined filter or bundle lasts longer than the items it is made of, and is priced as those
        // items. With the counter premium on, a customer at the counter pays for what it lasts: these
        // two numbers, as one over the other.
        internal static bool TryGetCounterBonus(GameItem item, out int lasts, out int made)
        {
            switch (item?.identifier)
            {
                case HydraId:
                    lasts = HydraPercent;
                    made = 100;
                    return true;
                case Id:
                case AdvancedId:
                case FabricId:
                    lasts = 9;
                    made = InputCount;
                    return true;
                case ReedId:
                    lasts = ReedWorth(ReedInputCount);
                    made = ReedInputCount;
                    return true;
                default:
                    lasts = made = 1;
                    return false;
            }
        }

        internal static GameItem CreateHydra()
        {
            // Keep the native targeting, purity threshold, charge cost and use callback.
            GameItem purifier = DirectoryMaster.Item(HydraInputId);
            ModEntry.SetInventorySprite(purifier, "hydra_purifier");
            purifier.name = Loc.PackName(HydraId, "海德拉科技便携净水器", "HydraTech Portable Water Purifier");
            purifier.shortDescription = Loc.Get("item_hydra_purifier_desc",
                "由 6 件海德拉科技微型净水器合成，耐久增加 15%。不可拆分。",
                "Combines 6 HydraTech Micro Water Purifiers for 15% more durability. Cannot be unpacked.");
            purifier.SetValue(HydraValue * InputCount);
            purifier.EnableTag(SealedPacks.FullTag);
            DurabilityHelper.InitItemWithDurabilityPricingMode2(purifier,
                HydraDurability * InputCount * HydraPercent / 100, HydraResidual * InputCount);
            return purifier;
        }

        internal static GameItem CreateFabric()
        {
            GameItem filter = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(filter, "kotton_fabric_pack");
            filter.name = Loc.PackName(FabricId, "韧棉织物包", "Kotton Fabric Bundle");
            filter.shortDescription = Loc.Get("item_kotton_fabric_pack_desc",
                "由 6 件韧棉织物合成，耐久上限为普通韧棉织物的 9 倍，不可拆分。",
                "Combined from 6 pieces of Kotton Fabric with 9x max durability. Cannot be unpacked.");
            filter.EnableManufacturer("pastel");
            filter.SetGameItemType("MATERIAL");
            filter.SetGameItemType("FILTER");
            filter.ModifyTag("FILTER_SIZE_TAG", state => state.Enable().SetInt(150));
            filter.SetValue(65L * InputCount);
            filter.EnableTag("WATER_FILTER");
            filter.EnableTag(SealedPacks.FullTag);
            DurabilityHelper.InitItemWithDurability(filter, FabricVanillaDurability * 9);
            AudioHelper.InitTextile(filter);
            return filter;
        }

        // Every seven filters last as long as eight.
        internal static GameItem CreateReed()
        {
            GameItem filter = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(filter, "hydroreed_filter_pack");
            filter.name = Loc.PackName(ReedId, "一捆芦苇滤芯", "Bundle of Hydroreed Filters");
            filter.shortDescription = Loc.Get("item_hydroreed_filter_pack_desc",
                "由水培芦苇滤芯合成，每 7 个相当于 8 个的耐久，不可拆分。",
                "Combined from Hydroreed Filters. Every 7 last as long as 8. Cannot be unpacked.");
            filter.SetGameItemType("HOUSEHOLD_GOOD");
            filter.SetGameItemType("FILTER");
            filter.SetGameItemType("WATER_PURIFICATION_SUPPLY");
            filter.ModifyTag("FILTER_SIZE_TAG", state => state.Enable().SetInt(FilterSize));
            filter.SetValue(ReedValue * ReedInputCount);
            filter.EnableTag("WATER_FILTER");
            filter.EnableTag(SealedPacks.FullTag);
            DurabilityHelper.InitItemWithDurability(filter, ReedVanillaDurability * ReedWorth(ReedInputCount));
            return filter;
        }

        private static int ReedWorth(int count) => count + count / ReedInputCount;

        // What a product takes over from the items it is made of: what its own recipe gives on top
        // (durability), then what every such product takes over (CombinedItemTraits).
        internal static void TakeOver(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            if (product == null || inputs == null || inputs.Count == 0) return;
            // A product is worth and lasts by the items that went into it: the machine makes it of several
            // times its recipe's items at a capacity multiplier, and an old pack held any number of them.
            int count = inputs.Count;
            // Six filters or fabrics last as long as nine.
            int worth = count + count / 2;
            switch (product.identifier)
            {
                case HydraId:
                    product.SetValue(HydraValue * count);
                    product.ModifyTag("DURABILITY_ZERO_VALUE_TAG", state => state.Enable().SetInt(HydraResidual * count));
                    ApplyCombinedDurability(product, inputs, HydraDurability, HydraPercent, 100);
                    break;
                case Id:
                    product.SetValue(25L * count);
                    product.ModifyTag("DURABILITY_ZERO_VALUE_TAG", state => state.SetInt(count));
                    ApplyCombinedDurability(product, inputs, VanillaMaxDurability, worth);
                    break;
                case AdvancedId:
                    product.SetValue(350L * count);
                    ApplyCombinedDurability(product, inputs, VanillaMaxDurability, worth);
                    break;
                case FabricId:
                    product.SetValue(65L * count);
                    ApplyCombinedDurability(product, inputs, FabricVanillaDurability, worth);
                    break;
                case ReedId:
                    product.SetValue(ReedValue * count);
                    ApplyCombinedDurability(product, inputs, ReedVanillaDurability, ReedWorth(count));
                    break;
                case CommonChemicalPack.Id:
                    product.SetValue(50L * count);
                    break;
                case RestrictedChemicalPack.Id:
                    product.SetValue(100L * count);
                    break;
            }
            // What stays with the product for later: the self-cleaning filter's recovery, the bottles of
            // the chemical supplies.
            SealedPacks.SetPages(product, count / RecipeCount(product.identifier));
            CombinedItemTraits.Apply(product, inputs);
        }

        private static int RecipeCount(string id) =>
            id == ReedId ? ReedInputCount :
            id == CommonChemicalPack.Id ? CommonChemicalPack.InputCount :
            id == RestrictedChemicalPack.Id ? RestrictedChemicalPack.InputCount : InputCount;

        internal static void RestoreFabricPricing()
        {
            foreach (GameItem item in EmporiumEntry.Instance.GetAllItems())
            {
                // Made before its price went by the six filters it is made of (TryGetCounterBonus).
                if (item.identifier == AdvancedId && item.unitValue == 350L * 9 * SealedPacks.Pages(item))
                    item.unitValue = 350L * InputCount * SealedPacks.Pages(item);
                if (item.identifier != FabricId || item.GetTagReadonly("DURABILITY_PRICING_MODE_TAG").GetInt() != 2)
                    continue;
                var feature = item.FindItemFeatureByID("DURABILITY_TAG");
                int max = DurabilityHelper.GetMaxDurability(item);
                int def = DurabilityHelper.GetDefDurability(item);
                if (feature == null || max <= 0 || def <= 0) continue;
                item.ModifyTag("DURABILITY_PRICING_MODE_TAG", state => state.SetInt(0).Disable());
                item.DisableTag("DURABILITY_ZERO_VALUE_TAG");
                feature.SetValueModifier(DurabilityHelper.GetValueModifier(DurabilityHelper.GetRealDurability(item), max, def));
                feature.SetPreExposedValueMod(DurabilityHelper.GetValueModifier(DurabilityHelper.GetFakeDurability(item), max, def));
            }
        }

        // The product lasts as long as this many of its items, which wear and genes scale alike.
        private static void ApplyCombinedDurability(GameItem filter, IReadOnlyList<GameItem> inputs, int vanillaMax,
            int worth, int? basis = null)
        {
            long totalMax = 0;
            long totalReal = 0;
            long totalFake = 0;
            foreach (GameItem item in inputs)
            {
                int max = DurabilityHelper.GetMaxDurability(item);
                if (max <= 0) max = vanillaMax;
                int real = Mathf.Clamp(DurabilityHelper.GetRealDurability(item), 0, max);
                int fake = Mathf.Clamp(DurabilityHelper.GetFakeDurability(item), 0, max);
                totalMax += max;
                totalReal += real;
                totalFake += fake;
            }

            if (totalMax <= 0) return;
            int maxDurability = Math.Max(1, ScaleRounded(totalMax, worth, basis ?? inputs.Count));
            int scaledReal = Mathf.Clamp(ScaleRounded(totalReal, maxDurability, totalMax), 0, maxDurability);
            int scaledFake = Mathf.Clamp(ScaleRounded(totalFake, maxDurability, totalMax), 0, maxDurability);
            DurabilityHelper.SetDurability(filter, scaledReal, scaledFake, maxDurability, maxDurability);
            // The game leaves this one alone when the real and the shown durability differ.
            filter.ModifyTag("DEFAULT_DURABILITY_TAG", state => state.SetInt(maxDurability));
        }

        private static int ScaleRounded(long value, long numerator, long denominator)
        {
            double scaled = Math.Round(value * (double)numerator / denominator, MidpointRounding.AwayFromZero);
            if (scaled <= 0) return 0;
            return scaled >= int.MaxValue ? int.MaxValue : (int)scaled;
        }
    }
}
