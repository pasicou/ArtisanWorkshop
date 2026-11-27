using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal sealed class PackagingRecipe
    {
        internal const string CatalogFile = "packaging.tsv";
        private const string NativeSeedPacketId = "nutrifruit_seed_packet";
        internal static IReadOnlyList<PackagingRecipe> All { get; private set; } = Array.Empty<PackagingRecipe>();
        private static bool loadAttempted;

        internal readonly string InputId;
        internal readonly string OutputId;
        internal readonly string SourceContainerId;
        internal readonly int Count;
        internal readonly int TargetCalories;
        internal bool UsesNativeOutput => OutputId == NativeSeedPacketId;
        internal bool ConsumesInputs => OutputId == RestrictedChemicalPack.Id || OutputId == LargeWaterFilter.Id;
        private readonly int width;
        private readonly int height;
        private readonly string sprite;
        private readonly string english;
        private readonly string packChinese;
        private readonly string[] itemTypes;
        private readonly string[] alternateInputs;

        private PackagingRecipe(string[] fields, int count, int width, int height, int targetCalories)
        {
            InputId = fields[1];
            SourceContainerId = GetSourceContainerId(InputId);
            english = fields[3];
            packChinese = fields.Length >= 12 && fields[11].Length != 0 ? fields[11] : "成组" + fields[2];
            Count = count;
            TargetCalories = targetCalories;
            alternateInputs = targetCalories > 0 ? fields[12].Split(',') : Array.Empty<string>();
            this.width = width;
            this.height = height;
            sprite = fields[8];
            OutputId = fields[9].Length == 0 ? ModEntry.Id + "_" + InputId + "_pack" : fields[9];
            itemTypes = fields[10].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static string GetSourceContainerId(string inputId)
        {
            switch (inputId)
            {
                case "water_tablet":
                    return "water_tablet_container";
                case "water_test_strip":
                    return "water_test_container";
                default:
                    return null;
            }
        }

        internal static void LoadOnce()
        {
            if (loadAttempted || string.IsNullOrEmpty(ModHelper.GetModFolder(ModEntry.Id))) return;
            loadAttempted = true;
            try
            {
                All = Parse(ModHelper.ReadModFileText(ModEntry.Id, CatalogFile));
            }
            catch (Exception error)
            {
                All = Array.Empty<PackagingRecipe>();
                Debug.LogWarning("[ArtisanWorkshop] " + CatalogFile + ": " + error.Message);
            }
        }

        internal static void Reset()
        {
            All = Array.Empty<PackagingRecipe>();
            loadAttempted = false;
        }

        internal static IReadOnlyList<PackagingRecipe> Parse(string text)
        {
            if (text == null) throw new FormatException("Missing product table.");
            var rows = new List<PackagingRecipe>();
            var inputs = new HashSet<string>(StringComparer.Ordinal);
            var outputs = new HashSet<string>(StringComparer.Ordinal)
                { PackagingMachine.Id };
            using (var reader = new StringReader(text))
            {
                int number = 0;
                for (string line = reader.ReadLine(); line != null; line = reader.ReadLine())
                {
                    number++;
                    if (string.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                    string[] fields = line.Split('\t');
                    if (fields.Length < 11 || fields.Length > 14 || fields[1].Length == 0 ||
                        fields[2].Length == 0 || fields[3].Length == 0)
                        throw new FormatException("Invalid product on line " + number);

                    string status = fields[4];
                    if (status != "active" && status != "candidate" && status != "deferred")
                        throw new FormatException("Invalid status on line " + number);

                    if (!inputs.Add(fields[1]))
                        throw new FormatException("Duplicate product on line " + number);

                    int count = 0;
                    if ((fields[5].Length != 0 || status == "active") &&
                        (!int.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count < 1))
                        throw new FormatException("Invalid batch count on line " + number);

                    int width = ReadSize(fields[6], number);
                    int height = ReadSize(fields[7], number);
                    string alternatives = fields.Length >= 13 ? fields[12] : "";
                    string target = fields.Length == 14 ? fields[13] : "";
                    int targetCalories = 0;
                    if ((alternatives.Length != 0 || target.Length != 0) &&
                        (alternatives.Length == 0 || !int.TryParse(target, NumberStyles.None,
                            CultureInfo.InvariantCulture, out targetCalories) || targetCalories < 1))
                        throw new FormatException("Invalid alternate inputs or calorie target on line " + number);

                    var recipe = new PackagingRecipe(fields, status == "active" ? count : 0, width, height, targetCalories);
                    if (targetCalories > 0 && (recipe.SourceContainerId != null || recipe.UsesNativeOutput || recipe.ConsumesInputs))
                        throw new FormatException("Calorie recipe requires a regular pack on line " + number);
                    if (recipe.UsesNativeOutput && recipe.InputId != "nutrifruit_seed")
                        throw new FormatException("Invalid native seed packet on line " + number);
                    if (recipe.OutputId == RestrictedChemicalPack.Id && (recipe.InputId != RestrictedChemicalPack.InputId ||
                        (status == "active" && count != RestrictedChemicalPack.InputCount)))
                        throw new FormatException("Invalid restricted chemical pack on line " + number);
                    if (recipe.OutputId == LargeWaterFilter.Id && (recipe.InputId != LargeWaterFilter.InputId ||
                        (status == "active" && count != LargeWaterFilter.InputCount)))
                        throw new FormatException("Invalid large water filter on line " + number);
                    if (!outputs.Add(recipe.OutputId))
                        throw new FormatException("Duplicate output ID on line " + number);
                    if (recipe.Count > 0) rows.Add(recipe);
                }
            }
            return rows;
        }

        private static int ReadSize(string value, int line)
        {
            if (value.Length == 0) return 10;
            if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int size) && size > 0) return size;
            throw new FormatException("Invalid package dimensions on line " + line);
        }

        internal bool Matches(GameItem item)
        {
            if (item == null) return false;
            if (TargetCalories == 0) return item.identifier == InputId;
            return (item.identifier == InputId || Array.IndexOf(alternateInputs, item.identifier) >= 0) &&
                item.IsGameItemType("FOOD") && !GutterflowPelletHelper.IsTainted(item) &&
                item.IsTag(FoodItemHelper.CALORIE_VALUE_TAG) &&
                item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt() > 0;
        }

        internal bool MatchesSourceContainer(GameItem item) =>
            SourceContainerId != null && item != null && item.identifier == SourceContainerId;

        internal GameItem CreatePack()
        {
            if (OutputId == RestrictedChemicalPack.Id) return RestrictedChemicalPack.Create();
            if (OutputId == LargeWaterFilter.Id) return LargeWaterFilter.Create();
            var (window, contents) = DirectoryUtils.CreateInventoryWindow(width, height);
            GameItem pack = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            if (sprite.Length != 0)
                ModEntry.SetInventorySprite(pack, sprite);
            else
                ApplyDefaultSprite(pack);
            pack.name = ModEntry.Text(packChinese, "Pack of " + english);
            pack.shortDescription = ModEntry.Text("可打开取出里面的物品。", "Open to remove the contents.");
            pack.unitValue = 1L;
            ContainerHelper.InitContainerItem(contents, pack);
            contents.mayInventoryAddItemFunc += (item, _) => Matches(item) && GeneralHelper.IsItemOwned(pack, item);
            contents.onSlotRemoveItemEndFunc += (_, inventory, __) =>
            {
                if (CanDiscardEmptyPack(pack, inventory) && PlayerStore.HasInstance && OverlayHandler.current != null)
                    OverlayHandler.current.StartCoroutine(DiscardEmptyPackNextFrame(pack, inventory, PlayerStore.Instance));
            };
            pack.EnableTag("STORABLE_PACKAGE_TAG");
            PackItemUse.Track(pack, contents);
            ApplyPackTypes(pack);
            return pack;
        }

        private static bool CanDiscardEmptyPack(GameItem pack, GameInventory inventory) =>
            ModEntry.Enabled && Options.DiscardEmptyPacks && pack.parentInventory != null &&
            pack is GameItemElement element && !element.IsDestroyed() &&
            inventory.childItems.Count == 0 && GeneralHelper.IsItemEffectivelyOwned(pack);

        private static IEnumerator DiscardEmptyPackNextFrame(GameItem pack, GameInventory inventory, PlayerStore store)
        {
            // A move within the same inventory also expels the item before reinserting it.
            yield return null;
            if (PlayerStore.HasInstance && ReferenceEquals(store, PlayerStore.Instance) && CanDiscardEmptyPack(pack, inventory))
                pack.Destroy();
        }

        private void ApplyDefaultSprite(GameItem pack)
        {
            switch (InputId)
            {
                case "birth_control_pill":
                    pack.SetSpriteAndShape("Items/items_medical", "med_bottle_blue");
                    break;
                case "zyanide_pill":
                    pack.SetSpriteAndShape("Items/items_medical", "black_bottle");
                    break;
                case "fanta_pill":
                    pack.SetSpriteAndShape("Items/items_medical", "med_bottle_violet");
                    break;
                default:
                    pack.SetSpriteAndShape("Items/itematlas", "cardboard_box");
                    break;
            }
        }

        private void ApplyPackTypes(GameItem pack)
        {
            pack.EnableTag("PRE_CONTAINER_TAG");
            foreach (string itemType in itemTypes)
            {
                string type = itemType.Trim();
                if (type.Length != 0) pack.SetGameItemType(type);
            }
        }
    }
}
