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
    }
}
