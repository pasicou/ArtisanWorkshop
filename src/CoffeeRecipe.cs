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
            item.shortDescription = Loc.Get("item_coffee_desc", "由水和咖啡因按 5∶3 制成，按纯度分级。",
                "Made from water and caffeine at 5:3. Graded by purity.");
            item.unitValue = BaseCaffeineValue + WaterFeatureHelper.GetWaterPrice(125000);
            item.SetGameItemType("BREVAGE");
            item.SetGameItemType("HOUSEHOLD_GOOD");
            return item;
        }

        // What a cup without impurities takes, worded as the game's own line for a recipe's volume.
        internal static string Amounts => Loc.Format("ui_coffee_amounts",
            "所需体积：{0}125毫升+{1}75毫升", "Required Volume: {0} 125 ml + {1} 75 ml",
            LocHelper.GetLocalizedMechanic("liquid_water"), LocHelper.GetLocalizedMechanic("liquid_caffeine"));

        // The game ID of the ingredient a cup lacks, or null when it lacks neither or only volume.
        internal static string Lacking(int[] source)
        {
            int water = source[Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("water"))];
            int caffeine = source[Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("caffeine"))];
            if (water <= 0 && caffeine <= 0) return null;
            if (water <= 0) return "water";
            if (caffeine <= 0) return "caffeine";
            int groups = Groups(source, water, caffeine);
            if (groups <= 0) return null;
            if (groups > water / WaterParts) return "water";
            return groups > caffeine / CaffeineParts ? "caffeine" : null;
        }

        // Each cup takes the water and caffeine share of 200 mL, in whole 5:3 groups. Zero when the
        // container holds less than one cup.
        private static int Groups(int[] source, int water, int caffeine)
        {
            long total = source.Sum(part => (long)part);
            if (total < Volume) return 0;
            // Whole microlitre groups preserve 5:3 without rounding the ingredients separately.
            long denominator = PartsPerGroup * total;
            return (int)((Volume * ((long)water + caffeine) + denominator - 1) / denominator);
        }

        internal static bool TryPlan(int[] source, out int[] dose)
        {
            dose = null;
            int waterIndex = Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("water"));
            int caffeineIndex = Liquid.Liquids.IndexOf(Liquid.GetLiquidFromId("caffeine"));
            int water = source[waterIndex];
            int caffeine = source[caffeineIndex];
            if (water <= 0 || caffeine <= 0) return false;
            int groups = Groups(source, water, caffeine);
            if (groups <= 0 || groups > Math.Min(water / WaterParts, caffeine / CaffeineParts)) return false;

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
