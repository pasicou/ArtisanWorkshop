using System;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace ArtisanWorkshop
{
    public sealed class ModEntry : IMod
    {
        internal const string Id = "artisan_workshop";
        internal static bool Enabled { get; private set; }
        internal static int PackingGeneration { get; private set; }

        public void Init(ModManifest manifest) { }

        public void OnEnable()
        {
            Enabled = true;
            Options.Register();
            WorkshopGuide.Register();
            ModHook.OnModAssetsLoaded += LoadCatalog;
            ModHook.OnGameLoadedInit += PrepareGame;
            ModHook.OnGameLoadedLate += OnGameLoadedLate;
            ModHook.OnNewGameStarted += PrepareNewGame;
            ModHook.OnGenerateCustomerLate += JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate += ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemLate += JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate += PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate += PackVending.AddTooltip;
        }

        public void OnDisable()
        {
            Enabled = false;
            PackingGeneration++;
            Options.Unregister();
            WorkshopGuide.Unregister();
            ModHook.OnModAssetsLoaded -= LoadCatalog;
            ModHook.OnGameLoadedInit -= PrepareGame;
            ModHook.OnGameLoadedLate -= OnGameLoadedLate;
            ModHook.OnNewGameStarted -= PrepareNewGame;
            ModHook.OnGenerateCustomerLate -= JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate -= ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemLate -= JacksonSale.AddAfterhoursStock;
            ModHook.OnCreateTooltipLate -= PackHeat.AddTooltip;
            ModHook.OnCreateTooltipLate -= PackVending.AddTooltip;
            JacksonSale.RemoveQueuedVisit();
            ThiefPackOffers.DetachAll();
            DoubleClickUnpack.Uninstall();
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
                if (recipe.LegacyOutputId != null) Unregister(recipe.LegacyOutputId, recipe.CreateLegacyPack);
            }
            PackagingRecipe.Reset();
        }

        private static void LoadCatalog(LoadedMod mod)
        {
            if (mod.Manifest.ID != Id) return;
            PackagingRecipe.LoadOnce();
            WorkshopGuide.RefreshLocalization();
        }

        private static void OnGameLoadedLate()
        {
            PackVending.AttachToStore();
            WorkshopGuide.RefreshOwnedAfterLoad();
            WorkshopGuide.GrantLegacyGuideOnce();
        }

        private static void PrepareNewGame(string _)
        {
            PrepareGame();
            PackVending.AttachToStore();
            WorkshopGuide.MarkLegacyGuideGranted();
            if (Options.FilterContainersActive) FilterContainers.AttachToStoreItems();
            if (Options.DrugRecipesActive) ContraceptiveRecipe.AttachToStoreScanners();
        }

        private static void PrepareGame()
        {
            // A mod with asynchronous asset loading can reach this hook first.
            Options.LockSession();
            PackagingRecipe.LoadOnce();
            WorkshopGuide.RefreshLocalization();
            RegisterItems();
            DoubleClickUnpack.Install();
            PackItemUse.Install();
            PackCompatibility.Install();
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
                if (recipe.LegacyOutputId != null) Register(recipe.LegacyOutputId, recipe.CreateLegacyPack);
            }
        }

        private static void Register(string id, Func<GameItem> create)
        {
            if (DirectoryMaster.Has<GameItem>(id)) return;

            foreach (var directory in Resources.FindObjectsOfTypeAll<ItemDirectory>())
            {
                if (directory == null || directory.factoryDictionary == null ||
                    directory.factoryDictionary.ContainsKey(id)) continue;
                directory.Add(id, create);
                if (DirectoryMaster.Has<GameItem>(id)) return;
            }
            Debug.LogWarning("[ArtisanWorkshop] Could not register item " + id);
        }

        private static void Unregister(string id, Func<GameItem> create)
        {
            foreach (var directory in Resources.FindObjectsOfTypeAll<ItemDirectory>())
            {
                if (directory != null && directory.factoryDictionary != null &&
                    directory.factoryDictionary.TryGetValue(id, out var registered) && registered == create)
                    directory.Remove(id);
            }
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

        internal static string Text(string chinese, string english)
        {
            string language = LocalizationSettings.SelectedLocale?.Identifier.Code;
            return language != null && language.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
                ? chinese : english;
        }
    }
}
