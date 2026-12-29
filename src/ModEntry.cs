using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    public sealed class ModEntry : IMod
    {
        internal const string Id = "artisan_workshop";
        private const string OptionOrderPatchId = Id + ".option_order";
        private const string OptionTextPatchId = Id + ".option_text";
        private const string FeedbackPatchId = Id + ".feedback_menu";
        private const string HardcoreBatteryPatchId = Id + ".hardcore_battery";
        private const string HardcoreUpgradePatchId = Id + ".hardcore_upgrade";
        private const string FilamentSpoolPatchId = Id + ".filament_spool";
        private const string WithdrawalPatchId = Id + ".withdrawal";
        private const string BatchDestroyPatchId = Id + ".batch_destroy_validate";
        private const string MachineRestorePatchId = Id + ".machine_restore";
        internal static bool Enabled { get; private set; }
        // The game disables every mod while it closes, one after another, with the others'
        // patches already half removed. Work that only tidies the screen is skipped then.
        internal static bool Quitting { get; private set; }
        internal static string ModVersion { get; private set; }
        internal static int PackingGeneration { get; private set; }
        private static ModItemDirectory liveModDirectory;

        public void Init(ModManifest manifest) => ModVersion = manifest.ModVersion;

        public void OnEnable()
        {
            if (Enabled) return;
            Enabled = true;
            Quitting = false;
            InstallStartupPatch("settings order", OptionOrderPatchId, OptionsOrderPatch.Install);
            InstallStartupPatch("settings text", OptionTextPatchId, OptionsTextPatch.Install);
            InstallStartupPatch("feedback menu", FeedbackPatchId, WorkshopDiagnostics.InstallMenu);
            InstallStartupPatch("packing machine restore", MachineRestorePatchId, PackagingMachine.InstallRestore);
            InstallStartupPatch("hardcore packing battery", HardcoreBatteryPatchId, PackagingMachine.InstallHardcoreBattery);
            InstallStartupPatch("hardcore packing upgrades", HardcoreUpgradePatchId, PackagingMachine.InstallHardcoreUpgrades);
            InstallStartupPatch("sealed withdrawal input", WithdrawalPatchId, SealedPacks.InstallWithdrawal);
            InstallStartupPatch("filament spool upgrades", FilamentSpoolPatchId, PackagingMachine.InstallFilamentSpool);
            InstallStartupPatch("packaging batch destroy", BatchDestroyPatchId, PackagingMachine.InstallBatchDestroyGuard);
            WorkshopDiagnostics.Initialize("initialize localization", Loc.Initialize, startup: true);
            WorkshopDiagnostics.Initialize("register settings", Options.Register, startup: true);
            WorkshopDiagnostics.Initialize("register diagnostics", WorkshopDiagnostics.Register, startup: true);
            WorkshopDiagnostics.Initialize("register workshop guide", WorkshopGuide.Register, startup: true);
            ModHook.OnModAssetsLoaded += LoadCatalog;
            ModHook.OnModItemDirectoryInit += OnModItemDirectoryInit;
            ModHook.OnGameLoadedInit += PrepareExistingGame;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnNewGameStarted += PrepareNewGame;
            ModHook.OnGoingSleepLate += PackagingMachine.PackAllForNightEnd;
            ModHook.OnGoingSleepLate += SealedPacks.ClosePackViewsForNight;
            ModHook.OnWakingUpLate += SealedPacks.ConvertOldPacks;
            ModHook.OnGenerateCustomerLate += JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate += ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemEarly += JacksonSale.AddGuaranteedStock;
            ModHook.OnPlaceInventorInventoryItemLate += JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate += PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate += PackCompatibility.AddPremiumTooltip;
            ModHook.OnCreateTooltipLate += PackCountBadge.AddTooltip;
            ModHook.OnCreateTooltipLate += SealedPacks.AddTooltip;
            ModHook.OnCreateTooltipLate += SealedPacks.AddPackedWineTooltip;
            ModHook.OnCreateTooltipLate += PackVending.AddTooltip;
            ModHook.OnCreateTooltipLate += PackagingMachine.AddUpgradeTooltip;
            WorkshopDiagnostics.Initialize("expose packaging API", PackagingApi.Register, startup: true);
        }

        public void OnDisable()
        {
            Enabled = false;
            Quitting = IsCalledFromQuit();
            PackingGeneration++;
            WorkshopDiagnostics.Cleanup("packaging API", PackagingApi.Unregister);
            ModHook.OnModAssetsLoaded -= LoadCatalog;
            ModHook.OnModItemDirectoryInit -= OnModItemDirectoryInit;
            ModHook.OnGameLoadedInit -= PrepareExistingGame;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnNewGameStarted -= PrepareNewGame;
            ModHook.OnGoingSleepLate -= PackagingMachine.PackAllForNightEnd;
            ModHook.OnGoingSleepLate -= SealedPacks.ClosePackViewsForNight;
            ModHook.OnWakingUpLate -= SealedPacks.ConvertOldPacks;
            ModHook.OnGenerateCustomerLate -= JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate -= ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemEarly -= JacksonSale.AddGuaranteedStock;
            ModHook.OnPlaceInventorInventoryItemLate -= JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate -= PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackCompatibility.AddPremiumTooltip;
            ModHook.OnCreateTooltipLate -= PackCountBadge.AddTooltip;
            ModHook.OnCreateTooltipLate -= SealedPacks.AddTooltip;
            ModHook.OnCreateTooltipLate -= SealedPacks.AddPackedWineTooltip;
            ModHook.OnCreateTooltipLate -= PackVending.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackagingMachine.AddUpgradeTooltip;
            WorkshopDiagnostics.Cleanup("diagnostics", WorkshopDiagnostics.Unregister);
            WorkshopDiagnostics.Cleanup("packaging change notice", PackagingChangeNotice.Close);
            WorkshopDiagnostics.Cleanup("localization", Loc.Shutdown);
            WorkshopDiagnostics.Cleanup("settings", Options.Unregister);
            WorkshopDiagnostics.Cleanup("workshop guide", WorkshopGuide.Unregister);
            WorkshopDiagnostics.Cleanup("settings order patch", () => Unpatch(OptionOrderPatchId));
            WorkshopDiagnostics.Cleanup("settings text patch", () => Unpatch(OptionTextPatchId));
            WorkshopDiagnostics.Cleanup("feedback menu patch", () => Unpatch(FeedbackPatchId));
            WorkshopDiagnostics.Cleanup("packing machine restore patch", () => Unpatch(MachineRestorePatchId));
            WorkshopDiagnostics.Cleanup("hardcore packing battery patch", () => Unpatch(HardcoreBatteryPatchId));
            WorkshopDiagnostics.Cleanup("filament spool upgrades", () => Unpatch(FilamentSpoolPatchId));
            WorkshopDiagnostics.Cleanup("hardcore packing upgrade patches", () => Unpatch(HardcoreUpgradePatchId));
            WorkshopDiagnostics.Cleanup("sealed withdrawal input", () => Unpatch(WithdrawalPatchId));
            WorkshopDiagnostics.Cleanup("packaging batch destroy", () => Unpatch(BatchDestroyPatchId));
            WorkshopDiagnostics.Cleanup("remove queued Jackson visit", JacksonSale.RemoveQueuedVisit);
            WorkshopDiagnostics.Cleanup("packaging machine purchase patch", JacksonSale.Uninstall);
            WorkshopDiagnostics.Cleanup("detach thief offers", ThiefPackOffers.DetachAll);
            WorkshopDiagnostics.Cleanup("thief offer patches", ThiefPackOffers.Uninstall);
            WorkshopDiagnostics.Cleanup("sealed buyer preview", SealedPacks.UninstallBuyerPreview);
            WorkshopDiagnostics.Cleanup("sealed nested value", SealedPacks.UninstallNestedValue);
            WorkshopDiagnostics.Cleanup("sealed packs", SealedPacks.Uninstall);
            WorkshopDiagnostics.Cleanup("cartel dream dust packs", CartelDreamDustPacks.Uninstall);
            WorkshopDiagnostics.Cleanup("trash protection for packed items", PackTrashProtection.Uninstall);
            WorkshopDiagnostics.Cleanup("double-click unpack", DoubleClickUnpack.Uninstall);
            WorkshopDiagnostics.Cleanup("pack count badges", PackCountBadge.Uninstall);
            WorkshopDiagnostics.Cleanup("pack furnace", PackFurnace.Uninstall);
            WorkshopDiagnostics.Cleanup("pack printer", PackPrinter.Uninstall);
            WorkshopDiagnostics.Cleanup("pack recycler", PackRecycler.Uninstall);
            WorkshopDiagnostics.Cleanup("pack feed dispenser", PackFeedDispenser.Uninstall);
            WorkshopDiagnostics.Cleanup("pack blender", PackBlender.Uninstall);
            WorkshopDiagnostics.Cleanup("pack compatibility", PackCompatibility.Uninstall);
            WorkshopDiagnostics.Cleanup("pack vending", PackVending.Uninstall);
            WorkshopDiagnostics.Cleanup("pack market requests", PackMarketRequests.Uninstall);
            WorkshopDiagnostics.Cleanup("pack item use", PackItemUse.Uninstall);
            WorkshopDiagnostics.Cleanup("chemical supplies", ChemicalSupplies.Uninstall);
            WorkshopDiagnostics.Cleanup("slag recipe", SlagRecipe.Uninstall);
            WorkshopDiagnostics.Cleanup("contraceptive recipe", ContraceptiveRecipe.Uninstall);
            WorkshopDiagnostics.Cleanup("workshop chem finisher", PackedChemFinisher.Uninstall);
            WorkshopDiagnostics.Cleanup("filter containers", FilterContainers.Uninstall);
            WorkshopDiagnostics.Cleanup("RAS tank upgrade", FilterContainers.UninstallRasUpgrade);
            WorkshopDiagnostics.Cleanup("absolute pure grade", PureGrade.Uninstall);
            VisitItemFactories(Unregister, includeDrugItems: true);
            WorkshopDiagnostics.Cleanup("packaging catalog", PackagingRecipe.Reset);
            liveModDirectory = null;
        }

        private static bool IsCalledFromQuit()
        {
            try
            {
                foreach (var frame in new System.Diagnostics.StackTrace().GetFrames())
                    if (frame.GetMethod()?.Name == "OnApplicationQuit") return true;
            }
            catch
            {
            }
            return false;
        }

        private static void InstallStartupPatch(string step, string patchId, Action<Harmony> install) =>
            WorkshopDiagnostics.Initialize(step, () => ApplyPatchGroup(step, patchId, install), startup: true);

        internal static void ApplyPatchGroup(string step, string patchId, Action<Harmony> install)
        {
            var patches = new Harmony(patchId);
            try { install(patches); }
            catch
            {
                WorkshopDiagnostics.Cleanup("rollback " + step, () => patches.UnpatchAll(patchId));
                throw;
            }
        }

        internal static void Unpatch(string patchId) => new Harmony(patchId).UnpatchAll(patchId);

        private static void OnModItemDirectoryInit(ModItemDirectory directory)
        {
            liveModDirectory = directory;
            if (!Enabled) return;
            LoadPackagingData();
            RegisterItems();
        }

        private static void LoadCatalog(LoadedMod mod)
        {
            if (mod.Manifest.ID != Id) return;
            LoadPackagingData();
            WorkshopDiagnostics.Initialize("start localization watcher", Loc.StartReadyWatcher, startup: true);
        }

        private static void LoadPackagingData() =>
            WorkshopDiagnostics.Initialize("prepare packaging data", PackagingRecipe.LoadOnce,
                startup: true, reportSuccess: false);

        private static void OnGameLoadedLate()
        {
            WorkshopDiagnostics.Initialize("restore packaging machine purchase", JacksonSale.RestorePurchase);
            WorkshopDiagnostics.Initialize("restore filter pricing", LargeWaterFilter.RestoreFabricPricing);
            AttachVendingToStore();
            WorkshopDiagnostics.Initialize("sync yeast in store", ContraceptiveRecipe.SyncStoreYeastBlendable);
            WorkshopDiagnostics.Initialize("convert old packs", SealedPacks.ConvertOldPacks);
            WorkshopDiagnostics.Initialize("normalize pack records", SealedPacks.NormalizeStorePacks);
            WorkshopDiagnostics.Initialize("sync blendable packs in store", PackBlender.SyncStorePacks);
            WorkshopDiagnostics.Initialize("refresh pack badges", PackCountBadge.RefreshAllStorePacks);
            WorkshopDiagnostics.Initialize("refresh workshop guide localization", WorkshopGuide.RefreshOwnedAfterLoad);
            WorkshopDiagnostics.Initialize("grant legacy workshop guide", WorkshopGuide.GrantLegacyGuideOnce);
            WorkshopDiagnostics.Record("save loaded");
        }

        private static void PrepareNewGame(string _)
        {
            PrepareGame("new game");
            AttachVendingToStore();
            WorkshopDiagnostics.Initialize("mark guide granted", WorkshopGuide.MarkLegacyGuideGranted);
            WorkshopDiagnostics.Initialize("attach filters to store items", FilterContainers.AttachToStoreItems,
                enabled: Options.FilterContainersActive, blockedBy: Options.FilterContainersActive &&
                    !FilterContainers.IsInstalled ? "filter containers" : null);
            WorkshopDiagnostics.Initialize("attach scanner support", ContraceptiveRecipe.AttachToStoreScanners,
                enabled: Options.DrugRecipesActive, blockedBy: Options.DrugRecipesActive &&
                    !ContraceptiveRecipe.IsInstalled ? "contraceptive recipe" : null);
            WorkshopDiagnostics.Initialize("sync yeast in store", ContraceptiveRecipe.SyncStoreYeastBlendable,
                enabled: Options.DrugRecipesActive);
            WorkshopDiagnostics.Initialize("sync blendable packs in store", PackBlender.SyncStorePacks);
            WorkshopDiagnostics.Record("new game ready");
        }

        private static void PrepareExistingGame() => PrepareGame("existing save");

        private static void AttachVendingToStore() =>
            WorkshopDiagnostics.Initialize("attach vending to store", PackVending.AttachToStore,
                blockedBy: PackVending.IsInstalled ? null : "pack vending");

        private static void PrepareGame(string session)
        {
            WorkshopDiagnostics.BeginInitialization(session);
            // A mod with asynchronous asset loading can reach this hook first.
            WorkshopDiagnostics.Initialize("prepare localization", Loc.EnsureReady);
            bool optionsReady = WorkshopDiagnostics.Initialize("lock session settings", Options.LockSession);
            LoadPackagingData();
            WorkshopDiagnostics.Initialize("refresh guide localization", WorkshopGuide.RefreshLocalization);
            RegisterItems();
            WorkshopDiagnostics.Initialize("track packaging machine purchase", JacksonSale.Install);
            WorkshopDiagnostics.Initialize("thief pack offers", ThiefPackOffers.Install);
            bool sealedPacksReady = WorkshopDiagnostics.Initialize("sealed packs", SealedPacks.Install);
            WorkshopDiagnostics.Initialize("sealed buyer preview", SealedPacks.InstallBuyerPreview,
                blockedBy: sealedPacksReady ? null : "sealed packs");
            WorkshopDiagnostics.Initialize("sealed nested value", SealedPacks.InstallNestedValue);
            WorkshopDiagnostics.Initialize("cartel dream dust packs", CartelDreamDustPacks.Install);
            WorkshopDiagnostics.Initialize("trash protection for packed items", PackTrashProtection.Install);
            WorkshopDiagnostics.Initialize("double-click unpack", DoubleClickUnpack.Install);
            WorkshopDiagnostics.Initialize("pack item use", PackItemUse.Install);
            WorkshopDiagnostics.Initialize("pack compatibility setup", PackCompatibility.Install, reportSuccess: false);
            WorkshopDiagnostics.Initialize("pack blender", PackBlender.Install);
            WorkshopDiagnostics.Initialize("pack feed dispenser", PackFeedDispenser.Install);
            WorkshopDiagnostics.Initialize("pack furnace", PackFurnace.Install);
            WorkshopDiagnostics.Initialize("pack printer", PackPrinter.Install);
            WorkshopDiagnostics.Initialize("pack recycler", PackRecycler.Install);
            WorkshopDiagnostics.Initialize("pack count badges", PackCountBadge.Install);
            WorkshopDiagnostics.Initialize("pack vending", PackVending.Install);
            WorkshopDiagnostics.Initialize("pack market requests", PackMarketRequests.Install);
            WorkshopDiagnostics.Initialize("workshop chem finisher", PackedChemFinisher.Install);

            string settingsFailure = optionsReady ? null : "lock session settings";
            WorkshopDiagnostics.Initialize("filter containers", FilterContainers.Install,
                Options.FilterContainersActive, settingsFailure ?? Options.MissingSessionSetting(Options.FilterContainersKey));
            WorkshopDiagnostics.Initialize("RAS tank upgrade", FilterContainers.InstallRasUpgrade,
                Options.RasTankUpgradeActive, settingsFailure ?? Options.MissingSessionSetting(Options.RasTankUpgradeKey));
            WorkshopDiagnostics.Initialize("absolute pure grade", PureGrade.Install,
                Options.PureGradeActive, settingsFailure ?? Options.MissingSessionSetting(Options.PureGradeKey));
            string drugSettingsFailure = settingsFailure ?? Options.MissingSessionSetting(Options.DrugRecipesKey);
            WorkshopDiagnostics.Initialize("contraceptive recipe", ContraceptiveRecipe.Install,
                Options.DrugRecipesActive, drugSettingsFailure);
            bool slagFactoriesReady = WorkshopDiagnostics.Initialize("check slag item factories", () =>
            {
                if (!DirectoryMaster.Has<GameItem>(SlagRecipe.ChipId) || !DirectoryMaster.Has<GameItem>(SlagRecipe.SlagId))
                    throw new InvalidOperationException("Slag recovery chip or yellow crystal slag factory is unavailable.");
            }, Options.DrugRecipesActive, drugSettingsFailure);
            WorkshopDiagnostics.Initialize("slag recipe", SlagRecipe.Install, Options.DrugRecipesActive,
                drugSettingsFailure ?? (Options.DrugRecipesActive && !slagFactoriesReady ? "slag item factories" : null));
        }

        internal static void RegisterItems() => VisitItemFactories(Register, Options.DrugRecipesActive);

        private static void VisitItemFactories(Action<string, Func<GameItem>> visit, bool includeDrugItems)
        {
            visit(PackagingMachine.Id, PackagingMachine.Create);
            visit(CoffeeRecipe.Id, CoffeeRecipe.Create);
            WaterRations.Register(visit);
            visit(RestrictedChemicalPack.Id, RestrictedChemicalPack.Create);
            visit(RestrictedChemicalPack.SaltpeterId, RestrictedChemicalPack.CreateSaltpeterBottle);
            visit(RestrictedChemicalPack.PrecursorId, RestrictedChemicalPack.CreatePrecursorBottle);
            visit(RestrictedChemicalPack.ReducingAgentId, RestrictedChemicalPack.CreateReducingAgentBottle);
            visit(CommonChemicalPack.Id, CommonChemicalPack.Create);
            visit(CommonChemicalPack.CultureId, CommonChemicalPack.CreateCultureBottle);
            visit(CommonChemicalPack.SulfurId, CommonChemicalPack.CreateSulfurBottle);
            visit(CommonChemicalPack.AcidId, CommonChemicalPack.CreateAcidBottle);
            visit(CommonChemicalPack.BaseId, CommonChemicalPack.CreateBaseBottle);
            visit(CommonChemicalPack.LipobondId, CommonChemicalPack.CreateLipobondBottle);
            visit(LargeWaterFilter.Id, LargeWaterFilter.Create);
            if (includeDrugItems)
            {
                visit(SlagRecipe.ChipId, SlagRecipe.CreateChip);
                visit(SlagRecipe.SlagId, SlagRecipe.CreateSlag);
            }
            foreach (PackagingRecipe recipe in PackagingRecipe.All.Concat(PackagingRecipe.Retired))
            {
                if (!recipe.UsesNativeOutput) visit(recipe.OutputId, recipe.CreatePack);
                if (recipe.SealedOutputId != null) visit(recipe.SealedOutputId, recipe.CreateSealedPack);
            }
        }

        private static ModItemDirectory ResolveModDirectory()
        {
            if (liveModDirectory != null && liveModDirectory.factoryDictionary != null)
                return liveModDirectory;
            foreach (var directory in Resources.FindObjectsOfTypeAll<ModItemDirectory>())
            {
                if (directory != null && directory.factoryDictionary != null)
                {
                    liveModDirectory = directory;
                    return directory;
                }
            }
            return null;
        }

        private static void Register(string id, Func<GameItem> create)
        {
            WorkshopDiagnostics.Initialize("register item " + id, () =>
            {
                if (DirectoryMaster.Has<GameItem>(id)) return;
                var directory = ResolveModDirectory();
                if (directory != null && !directory.factoryDictionary.ContainsKey(id))
                {
                    directory.Add(id, create);
                    if (DirectoryMaster.Has<GameItem>(id)) return;
                }
                throw new InvalidOperationException("Item factory is unavailable in the active item directory.");
            }, startup: true, reportSuccess: false);
        }

        private static void Unregister(string id, Func<GameItem> create)
        {
            WorkshopDiagnostics.Cleanup("unregister item " + id, () =>
            {
                var directory = ResolveModDirectory();
                if (directory != null &&
                    directory.factoryDictionary.TryGetValue(id, out var registered) && registered == create)
                    directory.Remove(id);
            });
        }

        // The item pictures the game loaded from this mod's Textures/Items, by file name.
        internal static Dictionary<string, Sprite> Sprites =>
            ModLoader.Mods.Find(loaded => loaded.Manifest.ID == Id)?.Sprites;

        internal static void SetInventorySprite(GameItem item, string spriteKey)
        {
            var sprites = Sprites;
            if (sprites == null || !sprites.TryGetValue(spriteKey, out var sprite))
            {
                Debug.LogWarning("[ArtisanWorkshop] Missing inventory sprite: " + spriteKey);
                return;
            }

            item.useSpriteFromMod = true;
            item.SetSprite(Id, spriteKey);
            var canvas = sprite.rect;
            int gridSize = UISettings.current.gridSize;
            int width = (int)Math.Ceiling((double)canvas.width / gridSize);
            int height = (int)Math.Ceiling((double)canvas.height / gridSize);
            item.SetShape(new GridShapeBuilder().SetDataFill(width, height));
        }

        internal static string Text(string chinese, string english) =>
            Loc.IsChinese ? chinese : english;
    }
}
