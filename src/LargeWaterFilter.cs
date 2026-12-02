using System;
using System.Collections.Generic;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class LargeWaterFilter
    {
        internal const string Id = ModEntry.Id + "_large_water_filter";
        internal const string InputId = "water_filter";
        internal const int InputCount = 6;
        internal const string SpriteKey = "large_water_filter";
        internal const int VanillaMaxDurability = 400;
        internal const int MaxDurability = VanillaMaxDurability * 9;
        private const int FilterSize = 22;
        private const long BaseValue = 25L * InputCount;
        private const int ZeroDurabilityValue = InputCount;

        internal static GameItem Create()
        {
            GameItem filter = ItemDirectory.CreateEmptyItem();
            ModEntry.SetInventorySprite(filter, SpriteKey);
            filter.name = Loc.Get("item_large_water_filter_name", "大型滤水器", "Large Water Filter");
            filter.shortDescription = Loc.Get("item_large_water_filter_desc",
                "由 6 个滤水器打包而成，耐久上限为普通滤水器的 9 倍，不可拆分。",
                "Packed from 6 water filters with 9x max durability. Cannot be unpacked.");
            filter.SetGameItemType("HOUSEHOLD_GOOD");
            filter.SetGameItemType("FILTER");
            filter.SetGameItemType("WATER_PURIFICATION_SUPPLY");
            filter.ModifyTag("FILTER_SIZE_TAG", state => state.Enable().SetInt(FilterSize));
            filter.SetValue(BaseValue);
            filter.EnableTag("WATER_FILTER");
            DurabilityHelper.InitItemWithDurabilityPricingMode2(filter, MaxDurability, ZeroDurabilityValue);
            AudioHelper.InitPlasticContainer(filter);
            return filter;
        }

        internal static void ApplyCombinedDurability(GameItem filter, IReadOnlyList<GameItem> inputs)
        {
            if (filter == null || inputs == null || inputs.Count == 0) return;

            long totalMax = 0;
            long totalReal = 0;
            long totalFake = 0;
            foreach (GameItem item in inputs)
            {
                int max = DurabilityHelper.GetMaxDurability(item);
                if (max <= 0) max = VanillaMaxDurability;
                int real = Mathf.Clamp(DurabilityHelper.GetRealDurability(item), 0, max);
                int fake = Mathf.Clamp(DurabilityHelper.GetFakeDurability(item), 0, max);
                totalMax += max;
                totalReal += real;
                totalFake += fake;
            }

            if (totalMax <= 0) return;
            int scaledReal = ScaleDurability(totalReal, totalMax);
            int scaledFake = ScaleDurability(totalFake, totalMax);
            DurabilityHelper.SetDurability(filter, scaledReal, scaledFake, MaxDurability, MaxDurability);
        }

        internal static int ScaleDurability(long totalCurrent, long totalMax)
        {
            if (totalMax <= 0) return MaxDurability;
            int scaled = (int)Math.Round(totalCurrent * (double)MaxDurability / totalMax, MidpointRounding.AwayFromZero);
            return Mathf.Clamp(scaled, 0, MaxDurability);
        }
    }
}
