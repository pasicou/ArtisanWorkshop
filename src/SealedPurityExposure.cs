using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private static readonly MethodBase[] PurityExposureRules =
        {
            AccessTools.DeclaredMethod(typeof(StoreClient), nameof(StoreClient.CanClientExposeThisFeature)),
            AccessTools.DeclaredMethod(typeof(ClientCanExposeFunc), nameof(ClientCanExposeFunc.ClientCanExposeWaterFlashlight)),
            AccessTools.DeclaredMethod(typeof(ClientCanExposeFunc), nameof(ClientCanExposeFunc.ClientCanExposeWaterTestingStrip),
                new[] { typeof(ItemFeature), typeof(StoreClient) }),
            AccessTools.DeclaredMethod(typeof(ClientCanExposeFunc), nameof(ClientCanExposeFunc.ClientCanExposeChemPurity)),
            AccessTools.DeclaredMethod(typeof(ClientCanExposeFunc), nameof(ClientCanExposeFunc.ClientCanExposeUnusableInjector)),
            AccessTools.DeclaredMethod(typeof(ClientCanExposeFunc), nameof(ClientCanExposeFunc.ClientNoExposeInjector)),
            AccessTools.DeclaredMethod(typeof(ClientCanExposeFunc), "IsEmptyLiquidContainer"),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.GetParentItem)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.IsFeatureMatch)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.IsRealFeatureCheaper)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.GetBaseRealDisplay)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.IsExposed)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.SetExposed)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.GetClientExposeDialog)),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.CreateCustomerConfrontDialog)),
            AccessTools.DeclaredMethod(typeof(ItemCondition), nameof(ItemCondition.ExecuteOnActivateAction)),
            AccessTools.DeclaredMethod(typeof(ItemCondition), nameof(ItemCondition.HasOnActivateAction)),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.FindItemFeatureByID))
        };

        private enum PurityExposure
        {
            NativeFallback,
            Basic,
            Tourist,
            UpperLevel,
            TestStripOnly,
            All,
            Scav,
            ChemAndTestStrip,
            Odin,
            TradeBoard
        }

        private static PurityExposure GetPurityExposure(StoreClient client)
        {
            var expose = client.canClientExposeFeature;
            if (!AuditedBuyerAssembly || expose == null || expose.GetInvocationList().Length != 1 ||
                expose.Method.DeclaringType != typeof(ClientCanExposeFunc) || HasExternalPatches(expose.Method))
                return PurityExposure.NativeFallback;

            var rule = expose.Method.Name switch
            {
                nameof(ClientCanExposeFunc.BasicClientExposeCapacity) => PurityExposure.Basic,
                nameof(ClientCanExposeFunc.TouristClientExposeCapacity) => PurityExposure.Tourist,
                nameof(ClientCanExposeFunc.ULClientExposeCapacity) => PurityExposure.UpperLevel,
                nameof(ClientCanExposeFunc.ClientCanExposeWaterTestingStrip) => PurityExposure.TestStripOnly,
                nameof(ClientCanExposeFunc.ALLExposeCapacity) => PurityExposure.All,
                nameof(ClientCanExposeFunc.ScavClientExposeCapacity) => PurityExposure.Scav,
                nameof(ClientCanExposeFunc.LLClientExposeCapacity) or
                nameof(ClientCanExposeFunc.SecClientExposeCapacity) or
                nameof(ClientCanExposeFunc.RevClientExposeCapacity) => PurityExposure.ChemAndTestStrip,
                nameof(ClientCanExposeFunc.OdinExposeCapacity) => PurityExposure.Odin,
                nameof(ClientCanExposeFunc.TradeBoardExposeCapacity) => PurityExposure.TradeBoard,
                _ => PurityExposure.NativeFallback
            };
            return rule != PurityExposure.NativeFallback && HasUnmodifiedBuyerRules(PurityExposureRules) &&
                HasUnmodifiedBuyerRules(PurityBuyerRules) && CanUseDirectBuyerRules() &&
                !HasExternalPatches(AccessTools.DeclaredMethod(typeof(WaterHelper), nameof(WaterHelper.IsEmpty)))
                ? rule : PurityExposure.NativeFallback;
        }

        private static bool TryCheckPurityExposure(StoreClient client, PurityExposure rule,
            SealedEntry entry, SealedFeature saved, out bool expose)
        {
            expose = false;
            bool water = saved.Category == WaterPurity;
            if (rule == PurityExposure.NativeFallback || (!water && saved.Category != ChemicalPurity) ||
                !saved.UseCondition || entry.ItemClass != null || entry.Descendants != null ||
                !AuditedBuyerFactories.ContainsKey(entry.Identifier))
                return false;

            if (saved.Disabled || saved.Exposed) return true;
            var real = saved.ExactState ? null : ResolveSavedCondition(saved, real: true);
            var fake = saved.ExactState ? null : ResolveSavedCondition(saved, real: false);
            string realId = real?.identifier ?? saved.RealConditionId;
            string fakeId = fake?.identifier ?? saved.FakeConditionId;
            if (realId == null || fakeId == null) return false;
            int realMod = real?.modValue ?? saved.RealConditionMod;
            int fakeMod = fake?.modValue ?? saved.FakeConditionMod;
            bool cheaper = realMod == 0 && fakeMod == 0
                ? (fake?.compareValue ?? saved.FakeConditionCompare) > (real?.compareValue ?? saved.RealConditionCompare)
                : fakeMod > realMod;
            if (realId == fakeId || !cheaper) return true;

            if ((rule == PurityExposure.Tourist || rule == PurityExposure.UpperLevel) &&
                (realId == "unusableInjector" || realId == "expiredInjector"))
                return false;
            if (rule == PurityExposure.TradeBoard &&
                !ItemConditionList.conditionLookup.ContainsKey(saved.Category)) return true;

            if (!water)
            {
                expose = rule == PurityExposure.Odin || rule == PurityExposure.TradeBoard ||
                    (client.CanExposeChem && (rule == PurityExposure.Scav || rule == PurityExposure.UpperLevel ||
                        rule == PurityExposure.ChemAndTestStrip));
                return true;
            }

            string realDisplay = real?.display ?? saved.RealConditionDisplay;
            if (rule == PurityExposure.Basic || rule == PurityExposure.Tourist ||
                rule == PurityExposure.Scav || rule == PurityExposure.UpperLevel)
            {
                if (realDisplay == null) return false;
                if (realDisplay != WaterFeatureHelper.GUTTERFLOW_WATER_DISPLAY &&
                    realDisplay != WaterFeatureHelper.RUST_WATER_DISPLAY) return true;
            }
            if (!entry.FullTags)
            {
                var factory = GetAuditedBuyerFactory(entry.Identifier);
                var snapshot = factory == null ? null : GetBaseline(entry.Identifier)?.BuyerSnapshot;
                if (snapshot == null || snapshot.Factory != factory) return false;
                expose = !IsSealedLiquidEmpty(entry, snapshot);
                return true;
            }
            expose = !IsSealedLiquidEmpty(entry, snapshot: null);
            return true;
        }

        private static bool TryRevealPurityEntry(StoreClient client, PurityExposure rule, SealedEntry entry,
            List<Dialogue> confrontations, out SealedEntry updated)
        {
            updated = entry;
            List<int> revealed = null;
            for (int index = 0; index < entry.Features.Count; index++)
            {
                var saved = entry.Features[index];
                if (saved.Disabled || saved.Exposed) continue;
                if (!TryCheckPurityExposure(client, rule, entry, saved, out bool expose))
                {
                    if (MayExposeSealedFeature(saved)) return false;
                    continue;
                }
                if (!expose) continue;
                // Conditions with actions and duplicate feature IDs need the existing restored-item path.
                if (!entry.ExactState || !saved.ExactState || saved.Real == null ||
                    !string.IsNullOrEmpty(saved.Real.ActionId) ||
                    (saved.Category == WaterPurity && saved.Real.Display == null) ||
                    entry.Features.FindIndex(feature => feature.Id == saved.Id) != index)
                    return false;
                revealed ??= new List<int>();
                revealed.Add(index);
            }
            if (revealed == null) return true;
            if (GetAuditedBuyerFactory(entry.Identifier) == null) return false;

            updated = entry.CopyWithFeatures();
            foreach (int index in revealed)
            {
                var saved = entry.Features[index];
                confrontations.Add(RestoreFeature(saved).GetClientExposeDialog());
                updated.Features[index] = saved.CopyExposed();
            }
            return true;
        }

        internal sealed partial class SealedEntry
        {
            internal SealedEntry CopyWithFeatures()
            {
                var copy = (SealedEntry)MemberwiseClone();
                copy.Features = new List<SealedFeature>(Features);
                return copy;
            }
        }

        internal sealed partial class SealedFeature
        {
            internal SealedFeature CopyExposed()
            {
                var copy = (SealedFeature)MemberwiseClone();
                copy.Exposed = true;
                copy.IsExposing = false;
                return copy;
            }
        }
    }
}
