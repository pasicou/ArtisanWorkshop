using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Stopwatch = System.Diagnostics.Stopwatch;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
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
        private static readonly MethodBase[] DirectBuyerRules =
        {
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.IsTag), new[] { typeof(string) }),
            AccessTools.DeclaredMethod(typeof(TagSystem), nameof(TagSystem.IsTag), new[] { typeof(string) }),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.GetGameItemType), Type.EmptyTypes),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.EnableTag), new[] { typeof(string), typeof(bool) }),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.DisableTag), new[] { typeof(string), typeof(bool) }),
            AccessTools.DeclaredMethod(typeof(GameItem), nameof(GameItem.ModifyTag), new[] { typeof(string), typeof(Action<TagState>), typeof(bool) }),
            AccessTools.DeclaredMethod(typeof(GeneralHelper), nameof(GeneralHelper.SetItemOwned), new[] { typeof(GameItem), typeof(bool) }),
            AccessTools.DeclaredMethod(typeof(ContrabandHelper), nameof(ContrabandHelper.IsContraband), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(StoreClient), nameof(StoreClient.IsItemInVarietyList), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(ChemicalProductHelper), nameof(ChemicalProductHelper.HasChemicalPurity), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(GeneralHelper), nameof(GeneralHelper.IsHazardousWaste), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.IsLabelledHazardousWater), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(StoreClient), nameof(StoreClient.IsRefusingLuxuryItem), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(StoreClient), nameof(StoreClient.IsFaction), new[] { typeof(string) })
        };
        private static readonly MethodBase[] DetailedBuyerRules =
        {
            AccessTools.DeclaredMethod(typeof(ChemicalProductHelper), nameof(ChemicalProductHelper.WillAcceptNarcotic), new[] { typeof(GameItem), typeof(int) }),
            AccessTools.DeclaredMethod(typeof(ItemFeature), nameof(ItemFeature.GetCurrentItemCondition), Type.EmptyTypes),
            AccessTools.DeclaredMethod(typeof(WaterHelper), nameof(WaterHelper.GetWaterPurity), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(WaterHelper), nameof(WaterHelper.IsEmpty), new[] { typeof(GameItem) }),
            AccessTools.DeclaredMethod(typeof(LockHelper), nameof(LockHelper.IsCurrentlyLocked), new[] { typeof(GameItem) })
        };

        private static readonly MethodInfo YeastFactoryPostfix = AccessTools.DeclaredMethod(
            typeof(ContraceptiveRecipe), nameof(ContraceptiveRecipe.MarkYeastBlendable));
        private static readonly MethodInfo FilamentFactoryPostfix = AccessTools.DeclaredMethod(
            typeof(PackagingMachine), nameof(PackagingMachine.ConfigureFilamentUse));
        private static readonly MethodInfo BatchDestroyRulePrefix = AccessTools.DeclaredMethod(
            typeof(PackagingMachine), nameof(PackagingMachine.SkipSuppressedMachineValidateShapeState));
        private static readonly MethodInfo ApplyFactoryGenetics =
            AccessTools.DeclaredMethod(typeof(PlantGeneticsHelper), nameof(PlantGeneticsHelper.ApplyFactoryGenetics));

        // Native factories shared by the public and open_beta builds, including alternate cuts and bottled water.
        private static readonly Dictionary<string, MethodInfo> AuditedBuyerFactories =
            new Dictionary<string, MethodInfo>(StringComparer.Ordinal)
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
                ["tilapia_roe"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "TilapiaRoe", Type.EmptyTypes),
                ["gutter_tilapia_roe"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "GutterTilapiaRoe", Type.EmptyTypes),
                ["graft_tilapia_roe"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "GraftTilapiaRoe", Type.EmptyTypes),
                ["fish_scrap"] = AccessTools.DeclaredMethod(typeof(AquacultureItems), "FishScrap", Type.EmptyTypes),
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
                ["junk"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Junk", Type.EmptyTypes),
                ["common_ore"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "MetalOre", Type.EmptyTypes),
                ["common_electronic"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Electronic", Type.EmptyTypes),
                ["wire"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "Wire", Type.EmptyTypes),
                ["printer_plastic"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "PrinterPlastic", Type.EmptyTypes),
                ["gun_part"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "GunPart", Type.EmptyTypes),
                ["common_medical"] = AccessTools.DeclaredMethod(typeof(MaterialDirectory), "CommonMedicalSupplies", Type.EmptyTypes),
                ["small_pistol_ammo"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "SmallPistolRound", Type.EmptyTypes),
                ["small_pistol_ammo_p"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "SmallPistolRoundPenetration", Type.EmptyTypes),
                ["small_pistol_ammo_nl"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "SmallPistolRoundNonLethal", Type.EmptyTypes),
                ["heavy_pistol_ammo"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "HeavyPistolRound", Type.EmptyTypes),
                ["heavy_pistol_ammo_p"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "HeavyPistolRoundPenetration", Type.EmptyTypes),
                ["heavy_pistol_ammo_nl"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "HeavyPistolRoundNonLethal", Type.EmptyTypes),
                ["combat_knife"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreateCombatKnife", Type.EmptyTypes),
                ["combat_machete"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreateCombatMachete", Type.EmptyTypes),
                ["pipe_weapon"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreatePipeWeapon", Type.EmptyTypes),
                ["kitchen_knife"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreateKitchenKnife", Type.EmptyTypes),
                ["kitchen_cleaver"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreateKitchenCleaver", Type.EmptyTypes),
                ["mag_10mm"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create10MMMag", Type.EmptyTypes),
                ["mag_10mm_high"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create10MMMagHigh", Type.EmptyTypes),
                ["mag_10mm_ext"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create10MMMagExt", Type.EmptyTypes),
                ["mag_22"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create22Mag", Type.EmptyTypes),
                ["mag_22_high"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create22MagHigh", Type.EmptyTypes),
                ["mag_22_ext"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create22MagExt", Type.EmptyTypes),
                ["mag_10mm_smg"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create10MMMagSMG", Type.EmptyTypes),
                ["mag_10mm_smg_high"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create10MMMagSMGHigh", Type.EmptyTypes),
                ["mag_10mm_smg_box"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "Create10MMMagSMGBox", Type.EmptyTypes),
                ["rds"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateRDS", Type.EmptyTypes),
                ["rds_makeshift"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateRDSMakeshift", Type.EmptyTypes),
                ["laser"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateLaser", Type.EmptyTypes),
                ["laser2"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateLaser2", Type.EmptyTypes),
                ["laser_toy"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateLaserToy", Type.EmptyTypes),
                ["bipod"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateBipod", Type.EmptyTypes),
                ["gl"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateGL", Type.EmptyTypes),
                ["grip"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateGrip", Type.EmptyTypes),
                ["stock"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateStock", Type.EmptyTypes),
                ["short_stock"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateShortStock", Type.EmptyTypes),
                ["barrel"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateBarrel", Type.EmptyTypes),
                ["compensator"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateCompensator", Type.EmptyTypes),
                ["silencer"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateSilencer", Type.EmptyTypes),
                ["silencer2"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateSilencerAdv", Type.EmptyTypes),
                ["silencer_makeshift"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateSilencerMakeshift", Type.EmptyTypes),
                ["internal_springs"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateInternalSprings", Type.EmptyTypes),
                ["internal_springs_improved"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateInternalSpringsImproved", Type.EmptyTypes),
                ["trigger_group"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateTriggerGroup", Type.EmptyTypes),
                ["match_barrel"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateMatchBarrel", Type.EmptyTypes),
                ["pistol_switch"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreatePistolSwitch", Type.EmptyTypes),
                ["ammo_display"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateAmmoDisplay", Type.EmptyTypes),
                ["grip_gel"] = AccessTools.DeclaredMethod(typeof(GunModDirectory), "CreateGripGel", Type.EmptyTypes),
                ["box_cutter"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreateBoxCutter", Type.EmptyTypes),
                ["stun_baton"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "StunBaton", Type.EmptyTypes),
                ["tazer"] = AccessTools.DeclaredMethod(typeof(GunsItemDirectory), "Tazer", Type.EmptyTypes),
                ["crowbar"] = AccessTools.DeclaredMethod(typeof(MeleeWeaponItemDirectory), "CreateCrowbarWeapon", Type.EmptyTypes),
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
                ["wine_yeast_red"] = AccessTools.DeclaredMethod(typeof(WineDirectory), "WineYeastRed", Type.EmptyTypes),
                ["wine_berry"] = AccessTools.DeclaredMethod(typeof(WineDirectory), "WineBerry", Type.EmptyTypes),
                ["artisan_workshop_yellow_crystal_slag"] = AccessTools.DeclaredMethod(typeof(SlagRecipe), nameof(SlagRecipe.CreateSlag), Type.EmptyTypes)
            };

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
            if (!AuditedBuyerFactories.TryGetValue(identifier, out MethodInfo method) ||
                HasExternalPatches(method, AllowedFactoryPostfix(identifier)))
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

        private static MethodInfo AllowedFactoryPostfix(string identifier)
        {
            if (IsWorkshopYeast(identifier)) return YeastFactoryPostfix;
            if (identifier == "printer_plastic") return FilamentFactoryPostfix;
            return null;
        }

        private static bool IsWorkshopYeast(string identifier) =>
            identifier == "wine_yeast" || identifier == "wine_superyeast";

        private static bool UsesBuyerFactoryGenetics(string identifier) =>
            identifier == "hydroreed_filter" || identifier == "nutrifruit" || identifier == "dream_cap" ||
            identifier == "nightmare_cap" || identifier == "coffee_bean" || identifier == "fillerweed" ||
            identifier == "wine_berry";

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

        private static bool CanUseBuyerSnapshot(StoreClient client, out Func<GameItem, bool> preference)
        {
            preference = null;
            if (client == null || BuyerPreference == null ||
                HasExternalPatches(BuyingItem) || HasExternalPatches(BuyingItemWithContents) ||
                HasExternalPatches(RefusingItem) || HasExternalPatches(CreateOwnedItem) ||
                HasExternalPatches(ApplyPermit) || HasExternalPatches(PermitCoveredType))
                return false;

            preference = (Func<GameItem, bool>)BuyerPreference.GetValue(client);
            if (preference == null) return true;
            return preference.GetInvocationList().All(callback =>
                callback.Method.Module == typeof(StoreClient).Module && !HasExternalPatches(callback.Method));
        }

        private static bool CanUseDirectBuyerRules() =>
            HasUnmodifiedBuyerRules(DirectBuyerRules) && CanUseTradePermitRules();

        private static bool CanReuseBuyerResults() =>
            HasUnmodifiedBuyerRules(DetailedBuyerRules) && HasUnmodifiedBuyerRules(PurityBuyerRules);

        private static bool HasUnmodifiedBuyerRules(MethodBase[] rules)
        {
            foreach (var method in rules)
                if (HasExternalPatches(method)) return false;
            return true;
        }

        private static int patchCheckCacheFrame = -1;
        private static readonly Dictionary<(MethodBase Method, MethodInfo AllowedPostfix), bool> PatchCheckCache =
            new Dictionary<(MethodBase, MethodInfo), bool>();
        private static int buyerCacheAllowedFrame = -1;
        private static bool buyerCacheAllowed;

        internal static void ClearPatchCheckCache()
        {
            patchCheckCacheFrame = -1;
            buyerCacheAllowedFrame = -1;
            PatchCheckCache.Clear();
        }

        private static bool IsBuyerCacheAllowedThisFrame()
        {
            int frame = Time.frameCount;
            if (buyerCacheAllowedFrame == frame) return buyerCacheAllowed;
            buyerCacheAllowed = !HasExternalPatches(BuyingItem) && !HasExternalPatches(BuyingItemWithContents) &&
                !HasExternalPatches(RefusingItem) && !HasExternalPatches(CreateOwnedItem) &&
                !HasExternalPatches(ApplyPermit) && !HasExternalPatches(PermitCoveredType) &&
                CanUseDirectBuyerRules() && CanReuseBuyerResults();
            buyerCacheAllowedFrame = frame;
            return buyerCacheAllowed;
        }

        private static bool HasExternalPatches(MethodBase method, MethodInfo allowedPostfix = null)
        {
            if (method == null) return true;
            int frame = Time.frameCount;
            if (patchCheckCacheFrame != frame)
            {
                patchCheckCacheFrame = frame;
                PatchCheckCache.Clear();
            }
            var key = (method, allowedPostfix);
            if (PatchCheckCache.TryGetValue(key, out bool cached)) return cached;

            bool external = CheckExternalPatches(method, allowedPostfix);
            PatchCheckCache[key] = external;
            return external;
        }

        private static bool CheckExternalPatches(MethodBase method, MethodInfo allowedPostfix)
        {
            var patches = Harmony.GetPatchInfo(method);
            if (patches == null) return false;
            foreach (Patch postfix in patches.Postfixes)
                if (postfix.PatchMethod != allowedPostfix && IsExternalPatch(postfix)) return true;
            foreach (Patch prefix in patches.Prefixes)
                if (prefix.PatchMethod != BatchDestroyRulePrefix && IsExternalPatch(prefix)) return true;
            return patches.Transpilers.Any(IsExternalPatch) || patches.Finalizers.Any(IsExternalPatch);
        }

        private static bool IsExternalPatch(Patch patch) =>
            patch.PatchMethod.DeclaringType != typeof(SealedPacks) &&
            patch.PatchMethod.DeclaringType != typeof(PackCompatibility);

        private static BuyerFactorySnapshot GetTradeSnapshot(SealedEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Identifier) || entry.Descendants != null || entry.ItemClass != null)
                return null;
            var factory = GetAuditedBuyerFactory(entry.Identifier);
            var snapshot = factory == null ? null : GetBaseline(entry.Identifier)?.BuyerSnapshot;
            return snapshot != null && snapshot.Factory == factory ? snapshot : null;
        }

        private static bool TryCheckBuyerSnapshot(StoreClient client, SealedEntry entry, bool useBuyerRules,
            Func<GameItem, bool> preference, ref bool? useDetailedRules, out bool accepted)
        {
            accepted = false;
            long start = Stopwatch.GetTimestamp();
            var snapshot = GetTradeSnapshot(entry);
            if (snapshot == null) return false;
            if (useBuyerRules && TryCheckBuyerRules(client, entry, snapshot, preference, ref useDetailedRules, out accepted))
            {
                PackTradeTiming.AddDirect(Stopwatch.GetTimestamp() - start);
                return true;
            }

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

        private static bool TryCheckBuyerRules(StoreClient client, SealedEntry entry, BuyerFactorySnapshot snapshot,
            Func<GameItem, bool> preference, ref bool? useDetailedRules, out bool accepted)
        {
            accepted = false;
            if (IsWorkshopYeast(entry.Identifier) || HasBuyerTag(entry, snapshot, PayloadTag) ||
                !TryProjectTradePermit(entry, snapshot, out var effective))
                return false;
            entry = effective;

            if (HasBuyerTag(entry, snapshot, "NOT_FOR_RESALE") || client.clientBlackIdList.Contains(entry.Identifier))
                return true;
            foreach (string type in entry.ItemTypes ?? snapshot.Types)
                if (client.clientBlackTagList.Contains(type)) return true;
            if (client.noAcceptingContraband && HasBuyerTag(entry, snapshot, ContrabandItemTag))
                return true;
            if (client.isRequireVariety && client.varietyTrackingList.Contains(entry.Identifier))
                return true;

            bool chemical = HasBuyerTag(entry, snapshot, "CHEMICAL_PRODUCT_TAG");
            if (chemical)
            {
                if (!(useDetailedRules ??= CanReuseBuyerResults()) ||
                    !TryGetCurrentChemicalGrade(entry, out string chemicalGrade)) return false;
                if (!AcceptsChemicalGrade(chemicalGrade, client.acceptedChemicalProductGrade)) return true;
            }
            if (HasBuyerTag(entry, snapshot, "HAZARDOUS_WASTE_TAG")) return true;
            if (!chemical && client.refusesHazardousWaterLabel && HasBuyerTag(entry, snapshot, "LIQUID_CONTAINER_TAG"))
            {
                if (!(useDetailedRules ??= CanReuseBuyerResults()) ||
                    !TryRefuseHazardousWater(entry, snapshot, out bool refused)) return false;
                if (refused) return true;
            }

            var buyingTags = client.clientBuyingTagList;
            if (HasBuyerTag(entry, snapshot, "LUXURY_ITEM") && buyingTags.Contains("WATER") &&
                !client.IsFaction("FACTION_TOURIST") && !client.IsFaction("FACTION_UPPER_LEVEL"))
                return true;
            if (buyingTags.Contains("ALL_TYPE") || client.clientBuyingIdList.Contains(entry.Identifier))
            {
                accepted = true;
                return true;
            }
            if (buyingTags.Contains("ALL_TYPE_EXCEPT_CONTRABAND"))
            {
                accepted = !HasBuyerTag(entry, snapshot, ContrabandType);
                return true;
            }
            foreach (string tag in buyingTags)
            {
                // v1 restores these statuses after applying the saved tag differences.
                if (!entry.ExactState && IsLegacyBuyerStatusTag(tag)) return false;
                if (!HasBuyerTag(entry, snapshot, tag)) continue;
                accepted = true;
                return true;
            }
            // Let the native callback apply the current customer's preferences and order parameters.
            return preference == null;
        }

        private static bool IsLegacyBuyerStatusTag(string tag) =>
            tag == "STOLEN_TAG" || tag == "STOLEN_VALUE_INT" || tag == "CHILLED_KEPT_COLD_TAG" ||
            tag == "FROZEN_KEPT_FROZEN_TAG" || tag == "ICE_COLD_KEPT_TAG";

        private static bool HasBuyerTag(SealedEntry entry, BuyerFactorySnapshot snapshot, string key)
        {
            var tag = FindSavedBuyerTag(entry, key);
            if (tag != null) return !tag.Removed && tag.Enabled;
            if (entry.FullTags && !TransientTagExclusions.Contains(key)) return false;
            return key == "IS_OWNED_TAG" || snapshot.Tags.IsTag(key);
        }

        private static SealedTag FindSavedBuyerTag(SealedEntry entry, string key)
        {
            if (entry.Tags != null)
                for (int i = entry.Tags.Count - 1; i >= 0; i--)
                    if (string.Equals(entry.Tags[i].Key, key, StringComparison.Ordinal)) return entry.Tags[i];
            return null;
        }
    }
}
