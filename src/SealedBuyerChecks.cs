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
        // Build 26525552: these native buyers read IDs, types, tags and chemical/water features.
        private static readonly bool AuditedBuyerAssembly =
            typeof(StoreClient).Module.ModuleVersionId == new Guid("911508a6-e0eb-4cc0-91e8-e14b16ea28d7");
        private static readonly FieldInfo BuyerPreference =
            AccessTools.Field(typeof(StoreClient), "willAcceptItemPreference");
        private static readonly MethodInfo BuyingItem =
            AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientBuyingThisItem), new[] { typeof(GameItem) });
        private static readonly MethodInfo BuyingItemWithContents =
            AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientBuyingThisItem), new[] { typeof(GameItem), typeof(bool) });
        private static readonly MethodInfo RefusingItem =
            AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientRefusingItem), new[] { typeof(GameItem), typeof(bool) });
        private static readonly MethodInfo CreateOwnedItem =
            AccessTools.Method(typeof(DirectoryMaster), nameof(DirectoryMaster.Item), new[] { typeof(string), typeof(bool) });
        private static readonly MethodInfo ApplyPermit =
            AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.OnNewItemCreated), new[] { typeof(GameItem) });
        private static readonly MethodInfo PermitCoveredType =
            AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.IsCoveredType), new[] { typeof(GameItem), typeof(string) });

        // Only the checked factories with stable trade inputs belong here.
        private static readonly Dictionary<string, MethodInfo> AuditedBuyerFactories = AuditedBuyerAssembly
            ? new Dictionary<string, MethodInfo>(StringComparer.Ordinal)
            {
                ["common_ore"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "MetalOre", Type.EmptyTypes),
                ["scrap_metal"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "ScrapMetal", Type.EmptyTypes),
                ["metal_ingot"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "MetalIngot", Type.EmptyTypes),
                ["common_electronic"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Electronic", Type.EmptyTypes),
                ["wire"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Wire", Type.EmptyTypes),
                ["printer_plastic"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "PrinterPlastic", Type.EmptyTypes),
                ["gun_part"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "GunPart", Type.EmptyTypes),
                ["caffeine_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "CaffeinePill", Type.EmptyTypes),
                ["dream_dust"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "DreamDust", Type.EmptyTypes),
                ["nightmare_dust"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "NightmareDust", Type.EmptyTypes),
                ["blood_bag"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "BloodBag", Type.EmptyTypes),
                ["blue_blood_bag"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "BlueBloodBag", Type.EmptyTypes),
                ["rubbing_alcohol"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "RubbingAlcohol", Type.EmptyTypes),
                ["processed_milk"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "ProcessedMilk", Type.EmptyTypes),
                ["processed_juice"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "ProcessedJuice", Type.EmptyTypes),
                ["soda_red"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "SodaRed", Type.EmptyTypes),
                ["energy_drink"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "EnergyDrink", Type.EmptyTypes),
                ["bottled_water_premium"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "BottledWaterPremium", Type.EmptyTypes),
                ["water_ration"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "WaterRation", Type.EmptyTypes),
                ["bottled_water"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "BottledWater", Type.EmptyTypes)
            }
            : null;

        private sealed class BuyerFactorySnapshot
        {
            internal Func<GameItem> Factory;
            internal TagSystem Tags;
            internal List<string> Types;
        }

        private sealed class DetachedBuyerItem : GameItem
        {
            internal DetachedBuyerItem(string id, BuyerFactorySnapshot snapshot) : base(id)
            {
                foreach (var pair in snapshot.Tags.dict)
                    state.dict.Add(pair.Key, pair.Value.Clone());
                itemTypes.AddRange(snapshot.Types);
                modifiedState = state;
            }

            public override void Validate() { }
            public override void Destroy() { }
        }

        private static Func<GameItem> GetAuditedBuyerFactory(string identifier)
        {
            if (AuditedBuyerFactories == null ||
                !AuditedBuyerFactories.TryGetValue(identifier, out MethodInfo method) || HasExternalPatches(method))
                return null;
            var factory = DirectoryMaster.GetFactory<GameItem>(identifier);
            for (Type declaringType = factory?.Method.DeclaringType; declaringType != null; declaringType = declaringType.DeclaringType)
                if (declaringType == method.DeclaringType) return factory;
            return null;
        }

        private static BuyerFactorySnapshot CaptureBuyerFactory(string identifier, GameItem sample)
        {
            // DirectoryMaster.Item discards factory children before the old buyer probe is restored.
            // Factories with inventory or a specialized item implementation use that original path.
            if (sample.GetType() != typeof(GameItemElement) || sample.contentWindow != null)
                return null;
            var factory = GetAuditedBuyerFactory(identifier);
            if (factory == null) return null;

            var tags = new TagSystem();
            foreach (var pair in sample.state.dict)
                tags.dict.Add(pair.Key, pair.Value.Clone());
            return new BuyerFactorySnapshot
            {
                Factory = factory,
                Tags = tags,
                Types = new List<string>(sample.itemTypes)
            };
        }

        private static bool CanUseBuyerSnapshot(StoreClient client)
        {
            if (!AuditedBuyerAssembly || BuyerPreference == null ||
                HasExternalPatches(BuyingItem) || HasExternalPatches(BuyingItemWithContents) ||
                HasExternalPatches(RefusingItem) || HasExternalPatches(CreateOwnedItem) ||
                HasExternalPatches(ApplyPermit) || HasExternalPatches(PermitCoveredType))
                return false;

            var preference = (Func<GameItem, bool>)BuyerPreference.GetValue(client);
            return preference == null || preference.GetInvocationList().All(callback =>
                callback.Method.Module == typeof(StoreClient).Module && !HasExternalPatches(callback.Method));
        }

        private static bool HasExternalPatches(MethodBase method)
        {
            if (method == null) return true;
            var patches = Harmony.GetPatchInfo(method);
            if (patches == null) return false;
            return patches.Prefixes.Any(IsExternalPatch) || patches.Postfixes.Any(IsExternalPatch) ||
                patches.Transpilers.Any(IsExternalPatch) || patches.Finalizers.Any(IsExternalPatch);
        }

        private static bool IsExternalPatch(Patch patch) =>
            patch.PatchMethod.DeclaringType != typeof(SealedPacks) &&
            patch.PatchMethod.DeclaringType != typeof(PackCompatibility);

        private static bool TryCheckBuyerSnapshot(StoreClient client, SealedEntry entry, out bool accepted)
        {
            accepted = false;
            if (string.IsNullOrEmpty(entry.Identifier)) return false;
            long start = Stopwatch.GetTimestamp();
            var factory = GetAuditedBuyerFactory(entry.Identifier);
            if (factory == null || HasExternalPatches(factory.Method)) return false;

            var snapshot = GetBaseline(entry.Identifier)?.BuyerSnapshot;
            if (snapshot == null || snapshot.Factory != factory) return false;
            var item = new DetachedBuyerItem(entry.Identifier, snapshot) { unitCount = Math.Max(1, entry.UnitCount) };
            GeneralHelper.SetItemOwned(item);
            PermitHelper.OnNewItemCreated(item);
            RestoreEntryTagsAndStatus(item, entry);
            item.modifiedState = item.state;
            if (item.IsTag(PayloadTag)) return false;
            RestoreEntryFeatures(item, entry, forBuyer: true);

            long restored = Stopwatch.GetTimestamp();
            try
            {
                accepted = client.IsClientBuyingThisItem(item);
                return true;
            }
            finally
            {
                PackTradeTiming.AddSnapshot(start, restored, Stopwatch.GetTimestamp());
            }
        }
    }
}
