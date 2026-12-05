using System;
using UnityEngine;

namespace ArtisanWorkshop
{
    public sealed class ModEntry : IMod
    {
        internal const string Id = "artisan_workshop";
        internal static bool Enabled { get; private set; }
        internal static int PackingGeneration { get; private set; }
        private static ModItemDirectory liveModDirectory;

        public void Init(ModManifest manifest) { }

        public void OnEnable()
        {
            Enabled = true;
            Loc.Initialize();
            Options.Register();
            WorkshopDiagnostics.Register();
            WorkshopGuide.Register();
            ModHook.OnModAssetsLoaded += LoadCatalog;
            ModHook.OnModItemDirectoryInit += OnModItemDirectoryInit;
            ModHook.OnGameLoadedInit += PrepareExistingGame;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnNewGameStarted += PrepareNewGame;
            ModHook.OnGenerateCustomerLate += JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate += ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemEarly += JacksonSale.AddGuaranteedStock;
            ModHook.OnPlaceInventorInventoryItemLate += JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate += PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate += PackCountBadge.AddTooltip;
            ModHook.OnCreateTooltipLate += SealedPacks.AddTooltip;
            ModHook.OnCreateTooltipLate += PackVending.AddTooltip;
        }

        public void OnDisable()
        {
            Enabled = false;
            PackingGeneration++;
            WorkshopDiagnostics.Unregister();
            Loc.Shutdown();
            Options.Unregister();
            WorkshopGuide.Unregister();
            ModHook.OnModAssetsLoaded -= LoadCatalog;
            ModHook.OnModItemDirectoryInit -= OnModItemDirectoryInit;
            ModHook.OnGameLoadedInit -= PrepareExistingGame;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnNewGameStarted -= PrepareNewGame;
            ModHook.OnGenerateCustomerLate -= JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate -= ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemEarly -= JacksonSale.AddGuaranteedStock;
            ModHook.OnPlaceInventorInventoryItemLate -= JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate -= PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackCountBadge.AddTooltip;
            ModHook.OnCreateTooltipLate -= SealedPacks.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackVending.AddTooltip;
            JacksonSale.RemoveQueuedVisit();
            JacksonSale.Uninstall();
            ThiefPackOffers.DetachAll();
            ThiefPackOffers.Uninstall();
            SealedPacks.Uninstall();
            CartelDreamDustPacks.Uninstall();
            PackTrashProtection.Uninstall();
            DoubleClickUnpack.Uninstall();
            PackCountBadge.Uninstall();
            PackFurnace.Uninstall();
            PackFeedDispenser.Uninstall();
            PackBlender.Uninstall();
            PackCompatibility.Uninstall();
            PackVending.Uninstall();
            PackItemUse.Uninstall();
            SlagRecipe.Uninstall();
            ContraceptiveRecipe.Uninstall();
            PackedChemFinisher.Uninstall();
            FilterContainers.Uninstall();
            FilterContainers.UninstallRasUpgrade();
            PureGrade.Uninstall();
            Unregister(PackagingMachine.Id, PackagingMachine.Create);
            Unregister(CoffeeRecipe.Id, CoffeeRecipe.Create);
            Unregister(RestrictedChemicalPack.Id, RestrictedChemicalPack.Create);
            Unregister(RestrictedChemicalPack.PrecursorId, RestrictedChemicalPack.CreatePrecursorBottle);
            Unregister(RestrictedChemicalPack.ReducingAgentId, RestrictedChemicalPack.CreateReducingAgentBottle);
            Unregister(CommonChemicalPack.Id, CommonChemicalPack.Create);
            Unregister(CommonChemicalPack.AcidId, CommonChemicalPack.CreateAcidBottle);
            Unregister(CommonChemicalPack.BaseId, CommonChemicalPack.CreateBaseBottle);
            Unregister(CommonChemicalPack.LipobondId, CommonChemicalPack.CreateLipobondBottle);
            Unregister(LargeWaterFilter.Id, LargeWaterFilter.Create);
            Unregister(SlagRecipe.ChipId, SlagRecipe.CreateChip);
            Unregister(SlagRecipe.SlagId, SlagRecipe.CreateSlag);
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                if (!recipe.UsesNativeOutput) Unregister(recipe.OutputId, recipe.CreatePack);
                if (recipe.SealedOutputId != null) Unregister(recipe.SealedOutputId, recipe.CreateSealedPack);
                if (recipe.LegacyOutputId != null) Unregister(recipe.LegacyOutputId, recipe.CreateLegacyPack);
            }
            PackagingRecipe.Reset();
            liveModDirectory = null;
        }

        private static void OnModItemDirectoryInit(ModItemDirectory directory)
        {
            liveModDirectory = directory;
            if (!Enabled) return;
            WorkshopDiagnostics.Initialize("item directory hook", () =>
            {
                PackagingRecipe.LoadOnce();
                RegisterItems();
            }, startup: true);
        }

        private static void LoadCatalog(LoadedMod mod)
        {
            if (mod.Manifest.ID != Id) return;
            WorkshopDiagnostics.Initialize("assets hook", () =>
            {
                PackagingRecipe.LoadOnce();
                Loc.StartReadyWatcher();
            }, startup: true);
        }

        private static void OnGameLoadedLate()
        {
            WorkshopDiagnostics.Initialize("restore packaging machine purchase", JacksonSale.RestorePurchase);
            WorkshopDiagnostics.Initialize("restore filter pricing", LargeWaterFilter.RestoreFabricPricing);
            WorkshopDiagnostics.Initialize("attach vending to store", PackVending.AttachToStore);
            WorkshopDiagnostics.Initialize("sync yeast in store", ContraceptiveRecipe.SyncStoreYeastBlendable);
            WorkshopDiagnostics.Initialize("sync blendable packs in store", PackBlender.SyncStorePacks);
            WorkshopDiagnostics.Initialize("refresh pack badges", PackCountBadge.RefreshAllStorePacks);
            WorkshopDiagnostics.Initialize("restore workshop guides", () =>
            {
                WorkshopGuide.RefreshOwnedAfterLoad();
                WorkshopGuide.GrantLegacyGuideOnce();
            });
            WorkshopDiagnostics.Initialize("sealed pack load summary", SealedPacks.LogLoadSummary);
            WorkshopDiagnostics.Record("save loaded");
        }

        private static void PrepareNewGame(string _)
        {
            PrepareGame("new game");
            WorkshopDiagnostics.Initialize("attach vending to store", PackVending.AttachToStore);
            WorkshopDiagnostics.Initialize("mark guide granted", WorkshopGuide.MarkLegacyGuideGranted);
            WorkshopDiagnostics.Initialize("attach filters to store items", FilterContainers.AttachToStoreItems,
                enabled: Options.FilterContainersActive);
            WorkshopDiagnostics.Initialize("attach scanner support and sync yeast", () =>
            {
                ContraceptiveRecipe.AttachToStoreScanners();
                ContraceptiveRecipe.SyncStoreYeastBlendable();
            }, enabled: Options.DrugRecipesActive);
            WorkshopDiagnostics.Initialize("sync blendable packs in store", PackBlender.SyncStorePacks);
            WorkshopDiagnostics.Record("new game ready");
        }

        private static void PrepareExistingGame() => PrepareGame("existing save");

        private static void PrepareGame(string session)
        {
            WorkshopDiagnostics.BeginInitialization(session);
            // A mod with asynchronous asset loading can reach this hook first.
            WorkshopDiagnostics.Initialize("start sealed pack load timing", SealedPacks.BeginLoadTiming);
            WorkshopDiagnostics.Initialize("prepare localization", Loc.EnsureReady);
            bool optionsReady = WorkshopDiagnostics.Initialize("lock session settings", Options.LockSession);
            WorkshopDiagnostics.Initialize("load packaging catalog", PackagingRecipe.LoadOnce);
            WorkshopDiagnostics.Initialize("refresh guide localization", WorkshopGuide.RefreshLocalization);
            WorkshopDiagnostics.Initialize("register item factories", RegisterItems);
            WorkshopDiagnostics.Initialize("track packaging machine purchase", JacksonSale.Install);
            WorkshopDiagnostics.Initialize("thief pack offers", ThiefPackOffers.Install);
            WorkshopDiagnostics.Initialize("sealed packs", SealedPacks.Install);
            WorkshopDiagnostics.Initialize("cartel dream dust packs", CartelDreamDustPacks.Install);
            WorkshopDiagnostics.Initialize("trash protection for packed items", PackTrashProtection.Install);
            WorkshopDiagnostics.Initialize("double-click unpack", DoubleClickUnpack.Install);
            WorkshopDiagnostics.Initialize("pack item use", PackItemUse.Install);
            WorkshopDiagnostics.Initialize("pack compatibility", PackCompatibility.Install);
            WorkshopDiagnostics.Initialize("pack blender", PackBlender.Install);
            WorkshopDiagnostics.Initialize("pack feed dispenser", PackFeedDispenser.Install);
            WorkshopDiagnostics.Initialize("pack furnace", PackFurnace.Install);
            WorkshopDiagnostics.Initialize("pack count badges", PackCountBadge.Install);
            WorkshopDiagnostics.Initialize("pack vending", PackVending.Install);
            WorkshopDiagnostics.Initialize("workshop chem finisher", PackedChemFinisher.Install);

            string settingsFailure = optionsReady ? null : "lock session settings";
            WorkshopDiagnostics.Initialize("filter containers", FilterContainers.Install,
                Options.FilterContainersActive, settingsFailure);
            WorkshopDiagnostics.Initialize("RAS tank upgrade", FilterContainers.InstallRasUpgrade,
                Options.RasTankUpgradeActive, settingsFailure);
            WorkshopDiagnostics.Initialize("absolute pure grade", PureGrade.Install,
                Options.PureGradeActive, settingsFailure);
            WorkshopDiagnostics.Initialize("contraceptive recipe", ContraceptiveRecipe.Install,
                Options.DrugRecipesActive, settingsFailure);
            string slagFailure = Options.DrugRecipesActive &&
                (!DirectoryMaster.Has<GameItem>(SlagRecipe.ChipId) || !DirectoryMaster.Has<GameItem>(SlagRecipe.SlagId))
                ? "slag item factories" : null;
            WorkshopDiagnostics.Initialize("slag recipe", SlagRecipe.Install, Options.DrugRecipesActive,
                settingsFailure ?? slagFailure);
        }

        internal static void RegisterItems()
        {
            Register(PackagingMachine.Id, PackagingMachine.Create);
            Register(CoffeeRecipe.Id, CoffeeRecipe.Create);
            Register(RestrictedChemicalPack.Id, RestrictedChemicalPack.Create);
            Register(RestrictedChemicalPack.PrecursorId, RestrictedChemicalPack.CreatePrecursorBottle);
            Register(RestrictedChemicalPack.ReducingAgentId, RestrictedChemicalPack.CreateReducingAgentBottle);
            Register(CommonChemicalPack.Id, CommonChemicalPack.Create);
            Register(CommonChemicalPack.AcidId, CommonChemicalPack.CreateAcidBottle);
            Register(CommonChemicalPack.BaseId, CommonChemicalPack.CreateBaseBottle);
            Register(CommonChemicalPack.LipobondId, CommonChemicalPack.CreateLipobondBottle);
            Register(LargeWaterFilter.Id, LargeWaterFilter.Create);
            if (Options.DrugRecipesActive)
            {
                Register(SlagRecipe.ChipId, SlagRecipe.CreateChip);
                Register(SlagRecipe.SlagId, SlagRecipe.CreateSlag);
            }
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                if (!recipe.UsesNativeOutput) Register(recipe.OutputId, recipe.CreatePack);
                if (recipe.SealedOutputId != null) Register(recipe.SealedOutputId, recipe.CreateSealedPack);
                if (recipe.LegacyOutputId != null) Register(recipe.LegacyOutputId, recipe.CreateLegacyPack);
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
            if (DirectoryMaster.Has<GameItem>(id)) return;

            var directory = ResolveModDirectory();
            if (directory != null && !directory.factoryDictionary.ContainsKey(id))
            {
                directory.Add(id, create);
                if (DirectoryMaster.Has<GameItem>(id)) return;
            }
            Debug.LogWarning("[ArtisanWorkshop] Could not register item in ModItemDirectory: " + id);
        }

        private static void Unregister(string id, Func<GameItem> create)
        {
            var directory = ResolveModDirectory();
            if (directory != null &&
                directory.factoryDictionary.TryGetValue(id, out var registered) && registered == create)
                directory.Remove(id);
        }

        internal static void SetInventorySprite(GameItem item, string spriteKey)
        {
            var mod = ModLoader.Mods.Find(loaded => loaded.Manifest.ID == Id);
            if (mod == null || !mod.Sprites.TryGetValue(spriteKey, out var sprite))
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
