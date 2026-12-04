using System;
using System.Linq;

namespace ArtisanWorkshop
{
    internal static class CoffeeRecipe
    {
        internal const string Id = ModEntry.Id + "_coffee";
        private const string Sprite = "coffee";
        internal const int Volume = 200000;
        private const int WaterParts = 5;
        private const int CaffeineParts = 3;
        private const int PartsPerGroup = WaterParts + CaffeineParts;
        private const int BaseCaffeineValue = 15 * 10;
        internal static string Name => Loc.Get("item_coffee_name", "咖啡", "Coffee");

        internal static GameItem Create()
        {
            var item = ItemDirectory.CreateEmptyItem(Id)
                .SetSprite("Items/items_food", "cup_noodle")
                .SetShape(new GridShapeBuilder().SetDataFill(2, 2));
            ModEntry.SetInventorySprite(item, Sprite);
            item.name = Name;
            item.unitValue = BaseCaffeineValue + WaterFeatureHelper.GetWaterPrice(125000);
            item.SetGameItemType("BREVAGE");
            item.SetGameItemType("HOUSEHOLD_GOOD");
            return item;
        }

        internal static bool TryPlan(int[] source, out int[] dose)
        {
            dose = null;
            int waterIndex = Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("water"));
            int caffeineIndex = Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("caffeine"));
            int water = source[waterIndex];
            int caffeine = source[caffeineIndex];
            long total = source.Sum(part => (long)part);
            if (total < Volume || water <= 0 || caffeine <= 0) return false;

            // Whole microlitre groups preserve 5:3 without rounding the ingredients separately.
            long denominator = PartsPerGroup * total;
            int groups = (int)((Volume * ((long)water + caffeine) + denominator - 1) / denominator);
            if (groups > Math.Min(water / WaterParts, caffeine / CaffeineParts)) return false;

            int[] impurities = (int[])source.Clone();
            impurities[waterIndex] = impurities[caffeineIndex] = 0;
            dose = WaterHelper.SplitProportionally(impurities, Volume - groups * PartsPerGroup);
            dose[waterIndex] = groups * WaterParts;
            dose[caffeineIndex] = groups * CaffeineParts;
            return true;
        }

        internal static void Grade(GameItem product, int[] dose, int lossPercent)
        {
            int waterIndex = Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("water"));
            int caffeineIndex = Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("caffeine"));
            int[] lost = WaterHelper.SplitProportionally(dose, Volume * lossPercent / 100);
            int active = dose[waterIndex] + dose[caffeineIndex] - lost[waterIndex] - lost[caffeineIndex];
            // Native press loss replaces the removed volume with physical contaminant.
            double purity = 100.0 - 100.0 * (Volume - active) / active;
            product.ModifyTag(ChemicalProductHelper.CHEMICAL_PRODUCT_PURITY_TAG, tag => tag.Enable().SetDouble(purity));
            ItemCondition grade;
            if (purity >= 99.0) grade = ItemConditionList.CreateLabPure();
            else if (purity >= 90.0) grade = ItemConditionList.CreatePharmaGrade();
            else if (purity >= 80.0) grade = ItemConditionList.CreateNearPharma();
            else if (purity >= 60.0) grade = ItemConditionList.CreateStreetStandard();
            else if (purity >= 45.0) grade = ItemConditionList.CreateCutProduct();
            else if (purity >= 30.0) grade = ItemConditionList.CreateJunkGrade();
            else grade = ItemConditionList.CreateStarchGrade();
            ChemicalProductHelper.SetPurityFeature(product, grade);
            PureGrade.ApplyToGradedProduct(product);
        }
    }
}
