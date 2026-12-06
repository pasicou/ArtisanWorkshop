using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private static readonly MethodBase[] SealedSaleRules =
        {
            AccessTools.DeclaredMethod(typeof(StoreReputation), nameof(StoreReputation.CheckSoldNaloxgone)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.IsConditionActive)),
            AccessTools.DeclaredMethod(typeof(StolenHelper), nameof(StolenHelper.SetHeat)),
            AccessTools.DeclaredMethod(typeof(StolenHelper), nameof(StolenHelper.RemoveStolenStatus)),
            AccessTools.DeclaredMethod(typeof(TagState), nameof(TagState.GetInt)),
            AccessTools.DeclaredMethod(typeof(SecData), nameof(SecData.CheckSoldContraband)),
            AccessTools.DeclaredMethod(typeof(SecData), nameof(SecData.CheckSoldDirtyWater)),
            AccessTools.DeclaredMethod(typeof(SecData), nameof(SecData.GetMislabeledWaterWeight)),
            AccessTools.DeclaredMethod(typeof(SecData), nameof(SecData.CheckSoldEndangermentItem)),
            AccessTools.DeclaredMethod(typeof(WaterHelper), nameof(WaterHelper.IsEmpty)),
            AccessTools.DeclaredMethod(typeof(WaterHelper), nameof(WaterHelper.GetCurrentCapacityML)),
            AccessTools.DeclaredMethod(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.GetWaterFeature)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.FindItemFeatureByCategory)),
            AccessTools.DeclaredMethod(typeof(ItemConditionList), nameof(ItemConditionList.CreateBaseWater)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.GetBaseFakeDisplay)),
            AccessTools.DeclaredMethod(typeof(AmmoBoxHelper), nameof(AmmoBoxHelper.CheckSoldAmmoBox)),
            AccessTools.DeclaredMethod(typeof(AmmoBoxHelper), nameof(AmmoBoxHelper.IsPackageAccurate))
        };

        private static readonly MethodBase[] PhysicalTradeStateRules =
        {
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.ValidateShapeState)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.ComputeModifiedShapeState)),
            AccessTools.DeclaredMethod(typeof(GameItemElement), nameof(GameItemElement.Validate))
        };

        private static bool CanApplySealedSaleEffects() => CanUseDirectBuyerRules() &&
            HasUnmodifiedBuyerRules(SealedSaleRules) && HasUnmodifiedBuyerRules(PurityExposureRules) &&
            HasUnmodifiedBuyerRules(PhysicalTradeStateRules);

        private static bool TryApplySealedSaleEffects(SecData secData, StoreClient client, bool isBarter,
            SealedEntry entry, int soldValue)
        {
            if (IsWorkshopYeast(entry.Identifier)) return false;
            var snapshot = GetTradeSnapshot(entry);
            if (snapshot == null || HasBuyerTag(entry, snapshot, PayloadTag) ||
                !TryProjectTradePermit(entry, snapshot, out var effective))
                return false;

            bool contributes = client == null || !client.isNoContributeToEvidence;
            bool stolen = contributes && (effective.ExactState
                ? HasBuyerTag(effective, snapshot, "STOLEN_TAG") : effective.StolenHeat > 0);
            int heat = stolen
                ? (effective.ExactState ? BuyerTagInt(effective, snapshot, "STOLEN_VALUE_INT") : effective.StolenHeat)
                : 0;
            string trafficking = null;
            if (contributes && HasBuyerTag(effective, snapshot, ContrabandItemTag))
                trafficking = PackCompatibility.GetTraffickingCrime((effective.ItemTypes ?? snapshot.Types).Contains);
            bool endangerment = !isBarter && contributes && HasBuyerTag(effective, snapshot, "ENDANGERMENT_ITEM_TAG");
            int reputation = !isBarter && effective.Identifier == "pure_white_injector"
                ? GetSealedNaloxgoneReputation(effective) : 0;

            float waterWeight = 0;
            bool ghostwater = false;
            int waterVolume = 0;
            ItemFeature waterFeature = null;
            if ((client == null || !client.IsFaction("FACTION_TOURIST")) &&
                !IsSealedLiquidEmpty(effective, snapshot) &&
                !HasBuyerTag(effective, snapshot, "WINE_CONTAINER_TAG"))
            {
                var saved = effective.FindFeatureByCategory(WaterPurity);
                if (saved != null)
                {
                    waterFeature = RestoreFeature(saved);
                    waterWeight = SecData.GetMislabeledWaterWeight(waterFeature, out ghostwater);
                    if (!(waterWeight <= 0f))
                    {
                        int totalParts = 0;
                        foreach (Liquid liquid in Liquid.Liquids)
                            totalParts += BuyerTagInt(effective, snapshot, liquid.currentPart);
                        waterVolume = (int)((totalParts / 1000) * waterWeight);
                    }
                }
            }

            bool trackWater = !(waterWeight <= 0f);
            if (!stolen && trafficking == null && !endangerment && reputation == 0 && !trackWater)
                return true;

            for (int i = 0; i < effective.Quantity; i++)
            {
                if (reputation != 0) StoreReputation.ModLLReputation(reputation);
                if (stolen) PackCompatibility.RecordFencing(secData, client, soldValue, heat);
                if (trafficking != null) PackCompatibility.RecordTrafficking(secData, client, soldValue, trafficking);
                if (trackWater)
                {
                    Debug.Log("Sold unexposed mislabeled/dangerous water! " + waterFeature.GetBaseRealDisplay() +
                        " labelled " + waterFeature.GetBaseFakeDisplay());
                    if (ghostwater) secData.SellDirtyWater(waterVolume);
                    else secData.SellMislabeledWater(waterVolume);
                }
                if (endangerment) secData.endangermentItemTracker += soldValue;
            }
            // A factory item with no saved descendants has no mismatched ammunition.
            return true;
        }

        private static int GetSealedNaloxgoneReputation(SealedEntry entry)
        {
            bool free = false;
            if (entry.Features != null)
                foreach (var saved in entry.Features)
                {
                    if (!saved.ExactState && !saved.UseCondition) continue;
                    string id = saved.ExactState
                        ? (saved.Exposed ? saved.RealConditionId : saved.FakeConditionId)
                        : ResolveSavedCondition(saved, real: saved.Exposed)?.identifier;
                    if (id == "freeNormal") return -4;
                    if (id == "freeFree") free = true;
                }
            return free ? 1 : 0;
        }
    }
}
