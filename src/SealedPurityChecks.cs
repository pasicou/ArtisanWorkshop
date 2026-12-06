using System;
using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const string ChemicalPurity = "CATEGORY_CHEMICAL_PURITY";
        private const string WaterPurity = "CATEGORY_WATER_PURITY";
        private const string LiquidContainer = "LIQUID_CONTAINER_TAG";

        // One record, after permit projection, for the current buyer check only.
        private struct BuyerWaterState
        {
            internal bool? Empty;
            internal int? LabelledPurity;
        }

        private static readonly MethodBase[] PurityBuyerRules =
        {
            AccessTools.DeclaredMethod(typeof(ChemicalProductHelper), nameof(ChemicalProductHelper.GetChemicalFeature)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.FindItemFeatureByCategory)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.IsGameItemType)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.IsID)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.GetTagReadonly), new[] { typeof(string) }),
            AccessTools.DeclaredMethod(typeof(TagSystem), nameof(TagSystem.GetTag), new[] { typeof(string) }),
            AccessTools.DeclaredMethod(typeof(TagState), nameof(TagState.Clone)),
            AccessTools.DeclaredMethod(typeof(TagState), nameof(TagState.GetInt)),
            AccessTools.DeclaredMethod(typeof(WaterHelper), nameof(WaterHelper.WillAcceptWater)),
            AccessTools.DeclaredMethod(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.GetCurrentWaterDisplay)),
            AccessTools.DeclaredMethod(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.GetWaterFeature)),
            AccessTools.DeclaredMethod(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.GetWaterDisplayName), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(ItemConditionList), nameof(ItemConditionList.CreateBaseWater)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.IsExposed)),
            AccessTools.DeclaredMethod(typeof(Liquid), nameof(Liquid.GetCurrentPartFromId))
        };

        private static readonly MethodBase[] SealedToxicityRules =
        {
            AccessTools.DeclaredMethod(typeof(VendingMachineHelper), "IsDangerousMislabel", new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(ChemicalFeedbackHelper), nameof(ChemicalFeedbackHelper.IsToxic), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(ChemicalFeedbackHelper), nameof(ChemicalFeedbackHelper.IsLethal), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(TagSystem), nameof(TagSystem.GetTag), new[] { typeof(string) }),
            AccessTools.DeclaredMethod(typeof(TagSystem), nameof(TagSystem.Clone), Type.EmptyTypes),
            AccessTools.DeclaredMethod(typeof(TagState), nameof(TagState.GetInt), Type.EmptyTypes)
        };

        private static bool TryGetCurrentChemicalGrade(SealedEntry entry, out string grade)
        {
            var feature = entry.FindFeatureByCategory(ChemicalPurity);
            grade = feature == null ? null : feature.Exposed ? feature.RealConditionId : feature.FakeConditionId;
            if (feature != null && !feature.ExactState && feature.UseCondition)
                grade = ResolveSavedCondition(feature, feature.Exposed).identifier;
            return grade != null;
        }

        private static bool AcceptsChemicalGrade(string grade, int minimum) =>
            grade != "starch_grade" && grade != "junk_grade" &&
            (minimum < 2 || grade != "cut_product") &&
            (minimum < 3 || grade != "street_standard");

        private static ItemCondition ResolveSavedCondition(SealedFeature feature, bool real) =>
            real
                ? ResolveCondition(feature.Category, feature.RealConditionId, feature.RealConditionDisplay,
                    feature.RealConditionMod, feature.RealConditionCompare)
                : ResolveCondition(feature.Category, feature.FakeConditionId, feature.FakeConditionDisplay,
                    feature.FakeConditionMod, feature.FakeConditionCompare);

        private static int BuyerTagInt(SealedEntry entry, BuyerFactorySnapshot snapshot, string key)
        {
            var tag = FindSavedBuyerTag(entry, key);
            if (tag != null) return tag.Removed ? 0 : tag.IntValue;
            if (entry.FullTags && !TransientTagExclusions.Contains(key)) return 0;
            return snapshot.Tags.dict.TryGetValue(key, out var state) ? state.GetInt() : 0;
        }

        private static bool CanCheckSealedToxicity() => CanUseDirectBuyerRules() &&
            HasUnmodifiedBuyerRules(SealedToxicityRules) && HasUnmodifiedBuyerRules(PhysicalTradeStateRules);

        private static bool TryCheckSealedToxicity(SealedEntry entry, out bool dangerous)
        {
            dangerous = false;
            if (IsWorkshopYeast(entry.Identifier)) return false;
            var snapshot = GetTradeSnapshot(entry);
            if (snapshot == null) return false;

            // Both native checks use the same ordered sum. The toxic threshold includes the lethal range.
            double total = 0;
            foreach (Liquid liquid in Liquid.Liquids)
                total += (double)BuyerTagInt(entry, snapshot, liquid.currentPart) * liquid.lethality;
            dangerous = total >= 750.0;
            return true;
        }

        private static bool IsSealedLiquidEmpty(SealedEntry entry, BuyerFactorySnapshot snapshot)
        {
            if (!HasBuyerTag(entry, snapshot, LiquidContainer)) return true;
            foreach (Liquid liquid in Liquid.Liquids)
                if (BuyerTagInt(entry, snapshot, liquid.currentPart) > 0) return false;
            return true;
        }

        private static int GetSealedWaterPurity(SealedEntry entry, BuyerFactorySnapshot snapshot)
        {
            int total = 0;
            foreach (Liquid liquid in Liquid.Liquids)
                total = unchecked(total + BuyerTagInt(entry, snapshot, liquid.currentPart));
            int water = BuyerTagInt(entry, snapshot, Liquid.GetCurrentPartFromId("water"));
            return total > 0 ? (int)((long)water * 10000 / total) : 0;
        }

        private static bool TryGetLabelledWaterPurity(SealedEntry entry, BuyerFactorySnapshot snapshot,
            SealedFeature feature, ref BuyerWaterState water, out int purity)
        {
            purity = water.LabelledPurity.GetValueOrDefault();
            if (water.LabelledPurity.HasValue) return true;
            if (feature.Exposed) purity = GetSealedWaterPurity(entry, snapshot);
            else if (feature.ExactState && feature.Fake != null) purity = feature.Fake.CustomValue;
            else if (!feature.ExactState && feature.UseCondition) purity = ResolveSavedCondition(feature, real: false).customValue;
            else return false;
            water.LabelledPurity = purity;
            return true;
        }

        private static bool TryRefuseHazardousWater(SealedEntry entry, BuyerFactorySnapshot snapshot,
            ref BuyerWaterState water, out bool refused)
        {
            refused = false;
            var feature = entry.FindFeatureByCategory(WaterPurity);
            if (feature == null || feature.Disabled || (water.Empty ??= IsSealedLiquidEmpty(entry, snapshot))) return true;
            if (!TryGetLabelledWaterPurity(entry, snapshot, feature, ref water, out int purity)) return false;
            refused = purity < 9800;
            return true;
        }

        [Flags]
        private enum WaterDisplays
        {
            Base = 1,
            High = 2,
            Pure = 4,
            Ghost = 8
        }

        private static bool TryCheckPurityPreference(int token, SealedEntry entry,
            BuyerFactorySnapshot snapshot, string grade, ref BuyerWaterState water, out bool accepted)
        {
            accepted = false;
            if (token == 0x0600575a || token == 0x0600575c || token == 0x0600575e)
            {
                accepted = grade == null
                    ? HasBuyerTag(entry, snapshot, "SUBSTANCE")
                    : AcceptsChemicalGrade(grade, token == 0x0600575a ? 1 : 2);
                return true;
            }

            const WaterDisplays baseAndHigh = WaterDisplays.Base | WaterDisplays.High;
            const WaterDisplays clean = baseAndHigh | WaterDisplays.Pure;
            return token switch
            {
                0x0600552d or 0x06005641 => CheckFoodOrWater(entry, snapshot, ref water, out accepted), // Scav Blood, Annoyed Engineer
                0x06005646 => CheckOldScavWater(entry, snapshot, ref water, out accepted),
                0x060055f4 => CheckWaterPreference(entry, snapshot, clean | WaterDisplays.Ghost, ref water, out accepted, ration: true),
                0x060055f6 => CheckWaterPreference(entry, snapshot, clean, ref water, out accepted, ration: true, premium: true),
                0x060055f8 => CheckWaterPreference(entry, snapshot, baseAndHigh, ref water, out accepted, ration: true),
                0x0600563a => CheckWaterPreference(entry, snapshot, WaterDisplays.High, ref water, out accepted),
                0x060056d4 or 0x060056d6 => CheckWaterPreference(entry, snapshot, WaterDisplays.Base, ref water, out accepted, ration: true),
                0x06005730 => CheckWaterPreference(entry, snapshot, WaterDisplays.Base | WaterDisplays.Ghost, ref water, out accepted,
                    ration: true, requireContents: true),
                0x06005732 => CheckWaterPreference(entry, snapshot, baseAndHigh | WaterDisplays.Ghost, ref water, out accepted,
                    ration: true, requireContents: true),
                0x06005734 => CheckWaterPreference(entry, snapshot, clean, ref water, out accepted, ration: true, requireContents: true),
                0x06005736 => CheckWaterPreference(entry, snapshot, baseAndHigh, ref water, out accepted, ration: true, requireContents: true),
                0x06005738 => CheckWaterPreference(entry, snapshot, WaterDisplays.High | WaterDisplays.Pure, ref water, out accepted,
                    premium: true, requireContents: true),
                _ => false
            };
        }

        private static bool CheckFoodOrWater(SealedEntry entry, BuyerFactorySnapshot snapshot, ref BuyerWaterState water, out bool accepted)
        {
            accepted = HasBuyerTag(entry, snapshot, "FOOD");
            return accepted || CheckWaterPreference(entry, snapshot,
                WaterDisplays.Base | WaterDisplays.High | WaterDisplays.Pure, ref water, out accepted, ration: true);
        }

        private static bool CheckOldScavWater(SealedEntry entry, BuyerFactorySnapshot snapshot, ref BuyerWaterState water, out bool accepted)
        {
            accepted = HasBuyerTag(entry, snapshot, "BREVAGE") || HasBuyerTag(entry, snapshot, "HOUSEHOLD_GOOD");
            return accepted || CheckFoodOrWater(entry, snapshot, ref water, out accepted);
        }

        private static bool CheckWaterPreference(SealedEntry entry, BuyerFactorySnapshot snapshot,
            WaterDisplays displays, ref BuyerWaterState water, out bool accepted,
            bool ration = false, bool premium = false, bool requireContents = false)
        {
            accepted = ration && (entry.ItemTypes ?? snapshot.Types).Contains("WATER_RATION");
            if (accepted) return true;
            bool premiumBottle = premium && entry.Identifier == "bottled_water_premium";
            if (premiumBottle && !requireContents)
            {
                accepted = true;
                return true;
            }
            if (!HasBuyerTag(entry, snapshot, "WATER")) return true;
            if (premiumBottle)
            {
                accepted = true;
                return true;
            }
            if (requireContents && (water.Empty ??= IsSealedLiquidEmpty(entry, snapshot))) return true;

            string display = "";
            if (HasBuyerTag(entry, snapshot, LiquidContainer))
            {
                var feature = entry.FindFeatureByCategory(WaterPurity);
                int purity;
                if (feature == null || HasBuyerTag(entry, snapshot, "WINE_CONTAINER_TAG"))
                    purity = ItemConditionList.CreateBaseWater().customValue;
                else if (!TryGetLabelledWaterPurity(entry, snapshot, feature, ref water, out purity))
                    return false;
                display = WaterFeatureHelper.GetWaterDisplayName(purity);
            }
            accepted = ((displays & WaterDisplays.Base) != 0 && display == WaterFeatureHelper.BASE_WATER_DISPLAY) ||
                ((displays & WaterDisplays.High) != 0 && display == WaterFeatureHelper.HIGH_QUALITY_WATER_DISPLAY) ||
                ((displays & WaterDisplays.Pure) != 0 && display == WaterFeatureHelper.PURE_WATER_DISPLAY) ||
                ((displays & WaterDisplays.Ghost) != 0 && display == WaterFeatureHelper.GHOSTWATER_DISPLAY);
            return true;
        }
    }
}
