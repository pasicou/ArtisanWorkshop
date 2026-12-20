using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ArtisanWorkshop
{
    // What a product takes over from the items it is made of, when those items are used up and cannot
    // be given back: the combined filters, the fabric and reed bundles, the professional chemical
    // supplies (#35). One table for all of them. A trait is carried by one of these rules or not at all,
    // and a tag no rule knows is named in the log, once, so that a missing rule shows.
    // Each rule writes through the game's own function for its trait: changed tag values alone do not
    // make an item food, contraband or stolen.
    internal static class CombinedItemTraits
    {
        private sealed class Rule
        {
            internal readonly Func<string, bool> Covers;
            internal readonly Action<GameItem, IReadOnlyList<GameItem>> Apply;

            internal Rule(Func<string, bool> covers, Action<GameItem, IReadOnlyList<GameItem>> apply)
            {
                Covers = covers;
                Apply = apply;
            }
        }

        private static readonly Rule[] Rules =
        {
            // Add up.
            new Rule(IsLiquidTag, AddLiquids),
            new Rule(Named("BOUGHT_PRICE_TAG"), AddPurchasePrices),
            // Durability adds up too, times what the product's recipe gives on top: with the recipe (LargeWaterFilter).
            new Rule(Named("DURABILITY_TAG", "DURABILITY_FAKE_TAG", "MAX_DURABILITY_TAG", "DEFAULT_DURABILITY_TAG",
                "DURABILITY_PRICING_MODE_TAG", "DURABILITY_ZERO_VALUE_TAG"), null),
            // A share of the price: the mean, weighted by what each item is worth, so the sum stays.
            new Rule(Named(PlantTraitList.TASTE_PERCENT_INT, PlantTraitList.TASTE_DISPLAY_STRING), AverageTaste),
            new Rule(Named("STOLEN_TAG", "STOLEN_VALUE_INT"), AverageStolenHeat),
            // One item is enough.
            new Rule(Named("CONTRABAND_ITEM_TAG", "CONTRABAND_LEVEL"), TakeHighestContraband),
            // Kept when every item has it.
            new Rule(Named("PLANT_EDIBLE_PRODUCE_TAG", FoodItemHelper.CALORIE_VALUE_TAG), KeepFood),
            new Rule(Named("manufacturer"), KeepManufacturer),
            // The product's own, or where and whose an item is: never carried.
            new Rule(Named("FILTER_SIZE_TAG", "WATER_FILTER", "IS_OWNED_TAG", "PINNED_TAG", "ITEM_BEHIND_LOCK_TAG"), null)
        };

        private static readonly HashSet<string> Reported = new HashSet<string>(StringComparer.Ordinal);

        private static Func<string, bool> Named(params string[] tags) => tag => Array.IndexOf(tags, tag) >= 0;

        internal static void Apply(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            foreach (Rule rule in Rules) rule.Apply?.Invoke(product, inputs);
            ReportUnknownTags(product, inputs);
        }

        private static void ReportUnknownTags(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            foreach (GameItem input in inputs)
            {
                if (input.state?.dict == null) continue;
                foreach (var tag in input.state.dict)
                {
                    // An item's kinds are tags as well. The product has its own.
                    if (tag.Value == null || !tag.Value.valueEnabled || input.itemTypes?.Contains(tag.Key) == true ||
                        Rules.Any(rule => rule.Covers(tag.Key)) || !Reported.Add(product.identifier + " " + tag.Key)) continue;
                    Debug.LogWarning($"[ArtisanWorkshop] {product.identifier} does not take over the tag {tag.Key} of {input.identifier}: no rule for it.");
                }
            }
        }

        // What each item counts for in a mean: its own price.
        private static int WeightedMean(IReadOnlyList<GameItem> inputs, Func<GameItem, int> value)
        {
            double total = 0, weights = 0;
            foreach (GameItem input in inputs)
            {
                double weight = Math.Max(1L, input.unitValue) * Math.Max(1, input.unitCount);
                total += weight * value(input);
                weights += weight;
            }
            return weights <= 0 ? 0 : (int)Math.Round(total / weights, MidpointRounding.AwayFromZero);
        }

        private static bool IsLiquidTag(string tag)
        {
            if (tag == ChemicalHelper.CHEM_ITEM_TAG || tag == ChemicalHelper.BLENDABLE_TAG) return true;
            foreach (Liquid liquid in Liquid.Liquids)
                if (liquid.currentPart == tag) return true;
            return false;
        }

        // Crop genes put liquids (caffeine, mushroom mush) into the produce. The product goes into the
        // blender as its items did.
        private static void AddLiquids(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            if (!inputs.Any(item => item.IsTag(ChemicalHelper.CHEM_ITEM_TAG))) return;
            ChemicalHelper.InitChemItem(product, isBlendable: inputs.Any(item => item.IsTag(ChemicalHelper.BLENDABLE_TAG)));
            foreach (Liquid liquid in Liquid.Liquids)
            {
                long total = inputs.Sum(item => (long)item.ReadTagInt(liquid.currentPart));
                if (total > 0)
                    ChemicalHelper.SetChemContentUL(product, liquid.identifier, (int)Math.Min(total, int.MaxValue));
            }
        }

        // What the player paid for the items, for the profit the game counts at the sale.
        private static void AddPurchasePrices(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            long total = inputs.Sum(item => item.IsTag("BOUGHT_PRICE_TAG")
                ? Math.Max(0L, item.GetTagReadonly("BOUGHT_PRICE_TAG").GetInt()) : 0L);
            if (total > 0) GeneralHelper.TrackBuyPrice(product, (int)Math.Min(total, int.MaxValue));
        }

        // Taste is a share of the price, up or down. Items of mixed taste can come out without one.
        private static void AverageTaste(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            Func<GameItem, int> percentOf = item =>
                item.IsTag(PlantTraitList.TASTE_PERCENT_INT) ? item.GetTagReadonly(PlantTraitList.TASTE_PERCENT_INT).GetInt() : 0;
            int percent = WeightedMean(inputs, percentOf);
            if (percent == 0) return;
            // Named after the taste that weighs most on that side.
            GameItem named = inputs.Where(item => Math.Sign(percentOf(item)) == Math.Sign(percent))
                .OrderByDescending(item => Math.Abs((long)percentOf(item)) * Math.Max(1L, item.unitValue)).First();
            string display = named.GetTagReadonly(PlantTraitList.TASTE_DISPLAY_STRING).GetString();
            product.ModifyTag(PlantTraitList.TASTE_PERCENT_INT, state => state.Enable().SetInt(percent));
            product.ModifyTag(PlantTraitList.TASTE_DISPLAY_STRING, state => state.Enable().SetString(display));
            PlantTraitList.LoadTasteFeature(product);
        }

        // Heat is the chance to be found, in a hundred, and what a fence takes off. One stolen item makes
        // the product stolen. The clean ones count as no heat, so a mixed product cools sooner.
        private static void AverageStolenHeat(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            if (!inputs.Any(StolenHelper.IsStolenItem)) return;
            int heat = WeightedMean(inputs, item => StolenHelper.IsStolenItem(item) ? StolenHelper.GetFoundChance(item) : 0);
            StolenHelper.SetHeat(product, Math.Max(1, heat));
        }

        // Dream cap mush makes an item contraband.
        private static void TakeHighestContraband(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            int level = inputs.Max(ContrabandHelper.GetContrabandLevel);
            if (level > ContrabandHelper.GetContrabandLevel(product)) ContrabandHelper.InitContrabandItem(product, level);
        }

        // One plain item among them makes the whole product inedible. Calories add up.
        private static void KeepFood(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            if (!inputs.All(item => item.IsGameItemType("FOOD"))) return;
            // Edible produce without an amount counts as the game's default for it.
            long calories = inputs.Sum(item => item.IsTag(FoodItemHelper.CALORIE_VALUE_TAG)
                ? Math.Max(0L, item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt())
                : PlantTraitList.EDIBLE_CALORIES);
            product.EnableTag("PLANT_EDIBLE_PRODUCE_TAG");
            product.SetGameItemType("FOOD");
            FoodItemHelper.InitFoodItem(product, (int)Math.Min(calories, int.MaxValue), isCanned: false);
        }

        // The product's factory names the maker of its usual items. Items of different makers have none.
        private static void KeepManufacturer(GameItem product, IReadOnlyList<GameItem> inputs)
        {
            Func<GameItem, string> makerOf = item => item.IsTag("manufacturer") ? item.GetTagReadonly("manufacturer").GetString() : null;
            string maker = makerOf(inputs[0]);
            if (inputs.All(item => makerOf(item) == maker))
            {
                if (!string.IsNullOrEmpty(maker)) product.EnableManufacturer(maker);
            }
            else
            {
                product.DisableTag("manufacturer");
            }
        }
    }
}
