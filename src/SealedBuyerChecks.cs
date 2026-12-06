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

        private static readonly MethodInfo YeastFactoryPostfix = AccessTools.DeclaredMethod(
            typeof(ContraceptiveRecipe), nameof(ContraceptiveRecipe.MarkYeastBlendable));
        private static readonly MethodInfo ApplyFactoryGenetics =
            AccessTools.DeclaredMethod(typeof(PlantGeneticsHelper), nameof(PlantGeneticsHelper.ApplyFactoryGenetics));

        // Native factories for every built-in sealable input, including alternate cuts and three legacy waters.
        private static readonly Dictionary<string, MethodInfo> AuditedBuyerFactories = AuditedBuyerAssembly
            ? new Dictionary<string, MethodInfo>(StringComparer.Ordinal)
            {
                ["box_tampon"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "BoxTampon", Type.EmptyTypes),
                ["packet_red_cigarette"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "PacketCigaretteRed", Type.EmptyTypes),
                ["shampoo"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "Shampoo", Type.EmptyTypes),
                ["toothpaste"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "Toothpaste", Type.EmptyTypes),
                ["paper_towel"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "PaperTowel", Type.EmptyTypes),
                ["toilet_paper"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "ToiletPaper", Type.EmptyTypes),
                ["water_test_strip"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "WaterTestStrip", Type.EmptyTypes),
                ["water_tablet"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "WaterPurificationTablet", Type.EmptyTypes),
                ["hydroreed_filter"] = AccessTools.DeclaredMethod(typeof(AmenitiesItemDirectory), "HydroreedFilter", Type.EmptyTypes),
                ["nuts_metal"] = AccessTools.DeclaredMethod(typeof(ConstructionItemDirectory), "Nuts", new[] { typeof(int) }),
                ["processed_milk"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "ProcessedMilk", Type.EmptyTypes),
                ["processed_juice"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "ProcessedJuice", Type.EmptyTypes),
                ["processed_meat"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "ProcessedMeat", Type.EmptyTypes),
                ["bottled_water_premium"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "BottledWaterPremium", Type.EmptyTypes),
                ["bottled_water"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "BottledWater", Type.EmptyTypes),
                ["soda_red"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "SodaRed", Type.EmptyTypes),
                ["energy_drink"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "EnergyDrink", Type.EmptyTypes),
                ["galaxy_blend"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "GalaxyBlend", Type.EmptyTypes),
                ["cat_bar"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "CatBar", Type.EmptyTypes),
                ["li_eat_snackbar"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "LiEatSnackbar", Type.EmptyTypes),
                ["small_raw_meat"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "SmallRawMeat", Type.EmptyTypes),
                ["raw_meat"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "RawMeat", Type.EmptyTypes),
                ["fat_meat"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "FatMeat", Type.EmptyTypes),
                ["cup_noodle"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "CupNoodle", Type.EmptyTypes),
                ["water_ration"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "WaterRation", Type.EmptyTypes),
                ["processed_cheese"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "ProcessedCheese", Type.EmptyTypes),
                ["beis_icecream"] = AccessTools.DeclaredMethod(typeof(FoodItemDirectory), "BeisIcecream", Type.EmptyTypes),
                ["tilapia_skin_graft"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "TilapiaSkinGraft", Type.EmptyTypes),
                ["tiny_fish_fillet"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "TinyFishFillet", Type.EmptyTypes),
                ["small_fish_fillet"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "SmallFishFillet", Type.EmptyTypes),
                ["fish_fillet"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "FishFillet", Type.EmptyTypes),
                ["large_fish_fillet"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "LargeFishFillet", Type.EmptyTypes),
                ["small_eel_fillet"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "SmallEelFillet", Type.EmptyTypes),
                ["eel_fillet"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "EelFillet", Type.EmptyTypes),
                ["caviar"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "Caviar", Type.EmptyTypes),
                ["nutrifruit"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "Nutrifruit", Type.EmptyTypes),
                ["kotton_fiber"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "KottonPlant", Type.EmptyTypes),
                ["kotton_seed"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "KottonSeed", Type.EmptyTypes),
                ["dream_cap"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "DreamCap", Type.EmptyTypes),
                ["dream_cap_seed"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "DreamCapSeed", Type.EmptyTypes),
                ["meal_cap"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "MealCap", Type.EmptyTypes),
                ["nightmare_cap"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "NightmareCap", Type.EmptyTypes),
                ["coffee_bean"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "CoffeeBean", Type.EmptyTypes),
                ["fillerweed"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "Fillerweed", Type.EmptyTypes),
                ["fillerweed_seed"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "FillerweedSeed", Type.EmptyTypes),
                ["hydroreed_seed"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "HydroreedSeed", Type.EmptyTypes),
                ["bloomberry_seed"] = AccessTools.DeclaredMethod(typeof(HydroponicDirectory), "BloomberrySeed", Type.EmptyTypes),
                ["metal_ingot"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "MetalIngot", Type.EmptyTypes),
                ["scrap_metal"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "ScrapMetal", Type.EmptyTypes),
                ["common_ore"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "MetalOre", Type.EmptyTypes),
                ["common_electronic"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Electronic", Type.EmptyTypes),
                ["wire"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Wire", Type.EmptyTypes),
                ["printer_plastic"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "PrinterPlastic", Type.EmptyTypes),
                ["gun_part"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "GunPart", Type.EmptyTypes),
                ["black_injector"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "SynaprestInjector", Type.EmptyTypes),
                ["pink_injector"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "Injector"),
                ["pink_alt_injector"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "Injector"),
                ["large_purple_injector"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "ImmunivaxInjector", Type.EmptyTypes),
                ["pure_white_injector"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "Injector"),
                ["birth_control_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "BirthControlPill", Type.EmptyTypes),
                ["fanta_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "FentanylPill", Type.EmptyTypes),
                ["phagimycin_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "PhagimycinPill", Type.EmptyTypes),
                ["unlicensed_phagimycin_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "UnlicensedPhagimycinPill", Type.EmptyTypes),
                ["zyanide_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "ZyanidePill", Type.EmptyTypes),
                ["smelling_salt"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "SmellingSalt", Type.EmptyTypes),
                ["bandage_item"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "Bandage", Type.EmptyTypes),
                ["hemostatic_bandage_item"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "HemostaticBandage", Type.EmptyTypes),
                ["topical_bandage_item"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "TopicalBandage", Type.EmptyTypes),
                ["blood_bag"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "BloodBag", Type.EmptyTypes),
                ["blue_blood_bag"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "BlueBloodBag", Type.EmptyTypes),
                ["dream_dust"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "DreamDust", Type.EmptyTypes),
                ["nightmare_dust"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "NightmareDust", Type.EmptyTypes),
                ["caffeine_pill"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "CaffeinePill", Type.EmptyTypes),
                ["salve"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "HealingSalve", Type.EmptyTypes),
                ["rubbing_alcohol"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "RubbingAlcohol", Type.EmptyTypes),
                ["zerochew"] = AccessTools.DeclaredMethod(typeof(MedsItemDirectory), "ZeroChew", Type.EmptyTypes),
                ["wine_yeast"] = AccessTools.DeclaredMethod(typeof(WineDirectory), "WineYeast", Type.EmptyTypes),
                ["wine_superyeast"] = AccessTools.DeclaredMethod(typeof(WineDirectory), "WineSuperYeast", Type.EmptyTypes),
                ["wine_yeast_red"] = AccessTools.DeclaredMethod(typeof(WineDirectory), "WineYeastRed", Type.EmptyTypes)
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
                !AuditedBuyerFactories.TryGetValue(identifier, out MethodInfo method) ||
                HasExternalPatches(method, IsWorkshopYeast(identifier) ? YeastFactoryPostfix : null))
                return null;
            // Some crop factories skip applying genetics while a harvest is in progress.
            if (UsesBuyerFactoryGenetics(identifier) &&
                (PlantHarvest.isHarvesting || HasExternalPatches(ApplyFactoryGenetics)))
                return null;

            Type directory = method.DeclaringType == typeof(AquacultureItems)
                ? typeof(HusbandryDirectory)
                : method.DeclaringType;
            var factory = DirectoryMaster.GetFactory<GameItem>(identifier);
            if (factory == null || HasExternalPatches(factory.Method)) return null;
            for (Type declaringType = factory.Method.DeclaringType; declaringType != null; declaringType = declaringType.DeclaringType)
                if (declaringType == directory) return factory;
            return null;
        }

        private static bool IsWorkshopYeast(string identifier) =>
            identifier == "wine_yeast" || identifier == "wine_superyeast";

        private static bool UsesBuyerFactoryGenetics(string identifier) =>
            identifier == "hydroreed_filter" || identifier == "nutrifruit" || identifier == "dream_cap" ||
            identifier == "nightmare_cap" || identifier == "coffee_bean" || identifier == "fillerweed";

        private static BuyerFactorySnapshot CaptureBuyerFactory(string identifier, GameItem sample)
        {
            // DirectoryMaster.Item discards factory children before the old buyer probe is restored.
            // Factories with inventory or a specialized item implementation use that original path.
            if (sample.GetType() != typeof(GameItemElement) || sample.contentWindow != null)
                return null;
            var factory = GetAuditedBuyerFactory(identifier);
            if (factory == null) return null;

            var tags = new TagSystem();
            bool workshopYeast = IsWorkshopYeast(identifier);
            foreach (var pair in sample.state.dict)
            {
                // Replay the optional Workshop postfix when checking these two yeast types.
                if (workshopYeast && pair.Key == ChemicalHelper.BLENDABLE_TAG) continue;
                tags.dict.Add(pair.Key, pair.Value.Clone());
            }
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

        private static bool HasExternalPatches(MethodBase method, MethodInfo allowedPostfix = null)
        {
            if (method == null) return true;
            var patches = Harmony.GetPatchInfo(method);
            if (patches == null) return false;
            foreach (Patch postfix in patches.Postfixes)
                if (postfix.PatchMethod != allowedPostfix && IsExternalPatch(postfix)) return true;
            return patches.Prefixes.Any(IsExternalPatch) || patches.Transpilers.Any(IsExternalPatch) ||
                patches.Finalizers.Any(IsExternalPatch);
        }

        private static bool IsExternalPatch(Patch patch) =>
            patch.PatchMethod.DeclaringType != typeof(SealedPacks) &&
            patch.PatchMethod.DeclaringType != typeof(PackCompatibility);

        private static bool TryCheckBuyerSnapshot(StoreClient client, SealedEntry entry, out bool accepted)
        {
            accepted = false;
            if (string.IsNullOrEmpty(entry.Identifier) || entry.Descendants != null || entry.ItemClass != null) return false;
            long start = Stopwatch.GetTimestamp();
            var factory = GetAuditedBuyerFactory(entry.Identifier);
            if (factory == null) return false;

            var snapshot = GetBaseline(entry.Identifier)?.BuyerSnapshot;
            if (snapshot == null || snapshot.Factory != factory) return false;
            var item = new DetachedBuyerItem(entry.Identifier, snapshot) { unitCount = Math.Max(1, entry.UnitCount) };
            if (IsWorkshopYeast(entry.Identifier)) ContraceptiveRecipe.MarkYeastBlendable(item);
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
