using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Full records replace every persistent tag and type. Never use this as a
        // factory baseline for delta records, valuation, exposure or unpacking.
        private static readonly BuyerFactorySnapshot EmptyRecordBase = new BuyerFactorySnapshot
        {
            Tags = new TagSystem(),
            Types = new List<string>()
        };

        private static bool CanPreviewBuyerRecords(StoreClient client)
        {
            if (refreshDepth <= 0 || saleCheckDepth != 0 || client == null || BuyerPreference == null ||
                HasExternalPatches(BuyingItem) || HasExternalPatches(ApplyPermit) ||
                HasExternalPatches(PermitCoveredType) || !HasUnmodifiedBuyerRules(TradePermitRules) ||
                !HasUnmodifiedBuyerRules(DirectBuyerRules) || !CanReuseBuyerResults()) return false;

            var preference = (Func<GameItem, bool>)BuyerPreference.GetValue(client);
            if (preference != null && preference.GetInvocationList().Any(callback =>
                callback.Method.Module != typeof(StoreClient).Module || HasExternalPatches(callback.Method)))
                return false;

            // These hooks read the offered item through GameItem. Still execute
            // the patched buyer, never copy its verdict or cache it across calls.
            return SupportsRecordPreview(BuyingItemWithContents, "MedicineBuyer", true) &&
                SupportsRecordPreview(RefusingItem, "MedicineRefusal", true) &&
                SupportsRecordPreview(CreateOwnedItem, "OriginalMedicineFactory", false);
        }

        private static bool SupportsRecordPreview(MethodInfo method, string hook, bool prefix)
        {
            if (method == null) return false;
            var patches = Harmony.GetPatchInfo(method);
            if (patches == null) return true;
            if (patches.Transpilers.Any(IsExternalPatch) || patches.Finalizers.Any(IsExternalPatch))
                return false;
            foreach (var patch in patches.Prefixes)
                if (IsExternalPatch(patch) && (!prefix || !IsRecordHook(patch, hook, "Prefix"))) return false;
            foreach (var patch in patches.Postfixes)
                if (IsExternalPatch(patch) && (prefix || !IsRecordHook(patch, hook, "Postfix"))) return false;
            return true;
        }

        private static bool IsRecordHook(Patch patch, string hook, string name) =>
            patch.PatchMethod.Name == name &&
            patch.PatchMethod.DeclaringType?.FullName == "MedicineCraftingbyKuon." + hook;

        private static BuyerFactorySnapshot RecordBase(SealedEntry entry)
        {
            if (!entry.ExactState || entry.ItemClass != null || entry.Descendants != null ||
                entry.ItemTypes == null || string.IsNullOrEmpty(entry.Identifier)) return null;
            var audited = GetTradeSnapshot(entry);
            if (audited != null) return audited;
            if (!entry.FullTags || entry.Tags == null || UsesBuyerFactoryGenetics(entry.Identifier) ||
                !AuditedBuyerFactories.TryGetValue(entry.Identifier, out var method) || method == null ||
                !HasExternalPatches(method, AllowedFactoryPostfix(entry.Identifier))) return null;
            // A postfix can add arbitrary persistent tags. Full records already
            // contain those values. Never infer a baseline for a replaced factory.
            var patches = Harmony.GetPatchInfo(method);
            if (patches == null || patches.Prefixes.Any(IsExternalPatch) ||
                patches.Transpilers.Any(IsExternalPatch) || patches.Finalizers.Any(IsExternalPatch)) return null;
            var factory = DirectoryMaster.GetFactory<GameItem>(entry.Identifier);
            if (factory == null || HasExternalPatches(factory.Method)) return null;
            for (var type = factory.Method.DeclaringType; type != null; type = type.DeclaringType)
                if (type == method.DeclaringType) return EmptyRecordBase;
            return null;
        }

        private static bool TryPreviewBuyerRecord(StoreClient client, SealedEntry entry, out bool accepted)
        {
            accepted = false;
            long start = Stopwatch.GetTimestamp();
            DetachedBuyerItem item;
            try
            {
                var snapshot = RecordBase(entry);
                if (snapshot == null) return RecordFallback();
                item = new DetachedBuyerItem(entry.Identifier, snapshot);
                RestoreEntryValues(item, entry);
                if (IsWorkshopYeast(entry.Identifier)) ContraceptiveRecipe.MarkYeastBlendable(item);
                GeneralHelper.SetItemOwned(item);
                PermitHelper.OnNewItemCreated(item);
                RestoreEntryTagsAndStatus(item, entry);
                item.modifiedState = item.state;
                if (item.IsTag(PayloadTag)) return RecordFallback();
                RestoreEntryFeatures(item, entry);
                // Missing grades can trigger writes and registration in a third-party factory.
                if (ChemicalProductHelper.HasChemicalPurity(item))
                {
                    var feature = ChemicalProductHelper.GetChemicalFeature(item);
                    if (feature?.realCondition == null || feature.fakeCondition == null) return RecordFallback();
                }
            }
            catch (Exception)
            {
                return RecordFallback();
            }
            long restored = Stopwatch.GetTimestamp();
            try
            {
                accepted = client.IsClientBuyingThisItem(item);
                PackTradeTiming.AddRecordCheck();
                return true;
            }
            catch (Exception)
            {
                return RecordFallback();
            }
            finally
            {
                PackTradeTiming.AddSnapshot(start, restored, Stopwatch.GetTimestamp());
            }
        }

        private static bool RecordFallback()
        {
            PackTradeTiming.AddRecordFallback();
            return false;
        }
    }
}
