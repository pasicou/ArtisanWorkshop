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
            ModHook.OnGameLoadedInit += PrepareGame;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnNewGameStarted += PrepareNewGame;
            ModHook.OnGenerateCustomerLate += JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate += ThiefPackOffers.Attach;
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
            ModHook.OnGameLoadedInit -= PrepareGame;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnNewGameStarted -= PrepareNewGame;
            ModHook.OnGenerateCustomerLate -= JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate -= ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemLate -= JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate -= PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackCountBadge.AddTooltip;
            ModHook.OnCreateTooltipLate -= SealedPacks.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackVending.AddTooltip;
            JacksonSale.RemoveQueuedVisit();
            ThiefPackOffers.DetachAll();
            ThiefPackOffers.Uninstall();
            SealedPacks.Uninstall();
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
            PackagingRecipe.LoadOnce();
            RegisterItems();
        }

        private static void LoadCatalog(LoadedMod mod)
        {
            if (mod.Manifest.ID != Id) return;
            PackagingRecipe.LoadOnce();
            Loc.StartReadyWatcher();
        }

        private static void OnGameLoadedLate()
        {
            LargeWaterFilter.RestoreFabricPricing();
            PackVending.AttachToStore();
            ContraceptiveRecipe.SyncStoreYeastBlendable();
            PackBlender.SyncStorePacks();
            PackCountBadge.RefreshAllStorePacks();
            WorkshopGuide.RefreshOwnedAfterLoad();
            WorkshopGuide.GrantLegacyGuideOnce();
            SealedPacks.LogLoadSummary();
            WorkshopDiagnostics.Record("save loaded");
        }

        private static void PrepareNewGame(string _)
        {
            PrepareGame();
            PackVending.AttachToStore();
            WorkshopGuide.MarkLegacyGuideGranted();
            if (Options.FilterContainersActive) FilterContainers.AttachToStoreItems();
            if (Options.DrugRecipesActive)
            {
                ContraceptiveRecipe.AttachToStoreScanners();
                ContraceptiveRecipe.SyncStoreYeastBlendable();
            }
            PackBlender.SyncStorePacks();
            WorkshopDiagnostics.Record("new game ready");
        }

        private static void PrepareGame()
        {
            WorkshopDiagnostics.Reset();
            // A mod with asynchronous asset loading can reach this hook first.
            SealedPacks.BeginLoadTiming();
            Loc.EnsureReady();
            Options.LockSession();
            PackagingRecipe.LoadOnce();
            WorkshopGuide.RefreshLocalization();
            RegisterItems();
            ThiefPackOffers.Install();
            SealedPacks.Install();
            DoubleClickUnpack.Install();
            PackItemUse.Install();
            PackCompatibility.Install();
            PackBlender.Install();
            PackFeedDispenser.Install();
            PackFurnace.Install();
            PackCountBadge.Install();
            PackVending.Install();
            PackedChemFinisher.Install();
            if (Options.FilterContainersActive) FilterContainers.Install();
            if (Options.RasTankUpgradeActive) FilterContainers.InstallRasUpgrade();
            if (Options.PureGradeActive) PureGrade.Install();
            if (Options.DrugRecipesActive)
            {
                ContraceptiveRecipe.Install();
                SlagRecipe.Install();
            }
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
