using System;
using UnityEngine;
using UnityEngine.Localization.Settings;

namespace ArtisanWorkshop
{
    public sealed class ModEntry : IMod
    {
        internal const string Id = "artisan_workshop";
        internal static bool Enabled { get; private set; }

        public void Init(ModManifest manifest) { }

        public void OnEnable()
        {
            Enabled = true;
            ModHook.OnModAssetsLoaded += LoadCatalog;
            ModHook.OnGameLoadedInit += PrepareGame;
            ModHook.OnNewGameStarted += PrepareNewGame;
            ModHook.OnShutterOpenedLate += RecipeNotes.Deliver;
            ModHook.OnGenerateCustomerLate += JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate += ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemLate += JacksonSale.AddAfterhoursStock;
            ModHook.OnPlaceInventorInventoryItemLate += SlagRecipe.AddAfterhoursStock;
        }

        public void OnDisable()
        {
            Enabled = false;
            ModHook.OnModAssetsLoaded -= LoadCatalog;
            ModHook.OnGameLoadedInit -= PrepareGame;
            ModHook.OnNewGameStarted -= PrepareNewGame;
            ModHook.OnShutterOpenedLate -= RecipeNotes.Deliver;
            ModHook.OnGenerateCustomerLate -= JacksonSale.Queue;
            ModHook.OnGenerateCustomerLate -= ThiefPackOffers.Attach;
            ModHook.OnPlaceInventorInventoryItemLate -= JacksonSale.AddAfterhoursStock;
            ModHook.OnPlaceInventorInventoryItemLate -= SlagRecipe.AddAfterhoursStock;
            JacksonSale.RemoveQueuedVisit();
            ThiefPackOffers.DetachAll();
            PackItemUse.Uninstall();
            SlagRecipe.Uninstall();
            ContraceptiveRecipe.Uninstall();
            PackedChemFinisher.Uninstall();
            FilterContainers.Uninstall();
            PureGrade.Uninstall();
            Unregister(PackagingMachine.Id, PackagingMachine.Create);
            Unregister(CoffeeRecipe.Id, CoffeeRecipe.Create);
            Unregister(RestrictedChemicalPack.PrecursorId, RestrictedChemicalPack.CreatePrecursorBottle);
            Unregister(RestrictedChemicalPack.ReducingAgentId, RestrictedChemicalPack.CreateReducingAgentBottle);
            Unregister(SlagRecipe.ChipId, SlagRecipe.CreateChip);
            Unregister(SlagRecipe.SlagId, SlagRecipe.CreateSlag);
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
                if (!recipe.UsesNativeOutput) Unregister(recipe.OutputId, recipe.CreatePack);
            PackagingRecipe.Reset();
        }

        private static void LoadCatalog(LoadedMod mod)
        {
            if (mod.Manifest.ID == Id) PackagingRecipe.LoadOnce();
        }

        private static void PrepareNewGame(string _)
        {
            PrepareGame();
            FilterContainers.AttachToStoreItems();
        }

        private static void PrepareGame()
        {
            // A mod with asynchronous asset loading can reach this hook first.
            PackagingRecipe.LoadOnce();
            RegisterItems();
            PackItemUse.Install();
            FilterContainers.Install();
            PureGrade.Install();
            PackedChemFinisher.Install();
            ContraceptiveRecipe.Install();
            SlagRecipe.Install();
        }

        internal static void RegisterItems()
        {
            Register(PackagingMachine.Id, PackagingMachine.Create);
            Register(CoffeeRecipe.Id, CoffeeRecipe.Create);
            Register(RestrictedChemicalPack.PrecursorId, RestrictedChemicalPack.CreatePrecursorBottle);
            Register(RestrictedChemicalPack.ReducingAgentId, RestrictedChemicalPack.CreateReducingAgentBottle);
            Register(SlagRecipe.ChipId, SlagRecipe.CreateChip);
            Register(SlagRecipe.SlagId, SlagRecipe.CreateSlag);
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
                if (!recipe.UsesNativeOutput) Register(recipe.OutputId, recipe.CreatePack);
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
