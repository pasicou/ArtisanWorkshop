using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingRecipe
    {
        private const string NotForResale = "NOT_FOR_RESALE";
        private const string StockBarrelCase = ModEntry.Id + "_gun_stock_barrel_case";
        private const string StunSecurityCase = ModEntry.Id + "_stun_security_case";
        private static readonly HashSet<string> NonInheritedSampleTypes = new HashSet<string>(StringComparer.Ordinal)
        {
            "CONTRABAND", "RESTRICTED_1", "RESTRICTED_2", "RESTRICTED_3",
            "STORAGE", "SUPPLY_CRATE", "MACHINE", "MODDABLE", "MODIFIED_SEED", NotForResale
        };
        private string[] cachedShapes;
        private GridPacking gridPacking;
        private bool sampleMetadataLoaded;
        private bool loadingSampleMetadata;
        private string[] sampleItemTypes = Array.Empty<string>();
        private string sampleManufacturer;
        private int sampleContrabandLevel;
        private bool sampleBlendable;
        internal const string CatalogFile = "packaging.tsv";
        // Native container grids, or the footprint of a native stack without an inventory.
        private static readonly Dictionary<string, (string Input, int Count, int Width, int Height)> NativeOutputs =
            new Dictionary<string, (string, int, int, int)>(StringComparer.Ordinal)
            {
                ["nutrifruit_seed_packet"] = ("nutrifruit_seed", 9, 3, 3),
                ["beerCase"] = ("red_beer", 8, 8, 4),
                ["scratcher_stack"] = ("scratcher", 5, 2, 2)
            };

        internal static bool IsNativeOutput(string id) => id != null && NativeOutputs.ContainsKey(id);
        internal const string LotteryTicketId = "lottery_ticket";
        internal static IReadOnlyList<PackagingRecipe> All { get; private set; } = Array.Empty<PackagingRecipe>();
        // Packs that are no longer made. Their IDs stay known so that a save with them loads, and
        // the loaded pack then becomes what its items make now (SealedPacks.ConvertOldPacks).
        internal static IReadOnlyList<PackagingRecipe> Retired { get; private set; } = Array.Empty<PackagingRecipe>();
        internal readonly bool IsRetired;
        internal static bool IsLoaded { get; private set; }
        private static readonly Dictionary<string, PackagingRecipe> ByOutputId =
            new Dictionary<string, PackagingRecipe>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<PackagingRecipe>> ByInputId =
            new Dictionary<string, List<PackagingRecipe>>(StringComparer.Ordinal);
        private static readonly Dictionary<string, List<PackagingRecipe>> BySourceContainer =
            new Dictionary<string, List<PackagingRecipe>>(StringComparer.Ordinal);
        private static bool loadAttempted;

        internal readonly string InputId;
        internal readonly string OutputId;
        internal readonly string SourceContainerId;
        internal readonly int Count;
        internal readonly int Width;
        internal readonly int Height;
        internal bool UsesGridPacking => packingMode.Length != 0;
        internal bool UsesNativeOutput => IsNativeOutput(OutputId);
        internal bool ConsumesInputs => OutputId == "scratcher_stack" || OutputId == RestrictedChemicalPack.Id ||
            OutputId == CommonChemicalPack.Id || OutputId == LargeWaterFilter.Id ||
            OutputId == LargeWaterFilter.AdvancedId || OutputId == LargeWaterFilter.FabricId ||
            OutputId == LargeWaterFilter.ReedId || OutputId == LargeWaterFilter.HydraId;
        internal bool SupportsSealed => !UsesNativeOutput && !ConsumesInputs && InputId != LotteryTicketId;
        internal int SealedCapacity => UsesGridPacking ? Width * Height : Count;

        internal string SealedOutputId => SupportsSealed ? OutputId + SealedPacks.SealedSuffix : null;
        internal bool ProducesSealedPack => SealedPacks.IsReady && SupportsSealed &&
            DirectoryMaster.Has<GameItem>(SealedOutputId);
        private readonly string sprite;
        private readonly string english;
        private readonly string packChinese;
        private readonly string[] itemTypes;
        private readonly string[] alternateInputs;
        private readonly string packingMode;

        private PackagingRecipe(string[] fields, int count, int width, int height, string packingMode)
        {
            InputId = fields[1];
            IsRetired = fields[4] == "retired";
            SourceContainerId = GetSourceContainerId(InputId);
            english = fields[3];
            packChinese = fields.Length >= 12 && fields[11].Length != 0 ? fields[11] : "成组" + fields[2];
            Count = count;
            this.packingMode = packingMode;
            alternateInputs = fields.Length >= 13 && fields[12].Length != 0
                ? fields[12].Split(',')
                : Array.Empty<string>();
            Width = width;
            Height = height;
            sprite = fields[8];
            OutputId = fields[9].Length == 0 ? ModEntry.Id + "_" + InputId + "_pack" : fields[9];
            itemTypes = fields[10].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        }

        private static string GetSourceContainerId(string inputId)
        {
            switch (inputId)
            {
                case "nutrient_tablet":
                    return "nutrient_tablet_container";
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
            IsLoaded = WorkshopDiagnostics.Initialize("load " + CatalogFile, () =>
            {
                var rows = Parse(ModHelper.ReadModFileText(ModEntry.Id, CatalogFile));
                All = rows.Where(recipe => !recipe.IsRetired).ToArray();
                Retired = rows.Where(recipe => recipe.IsRetired).ToArray();
                RebuildIndexes();
            }, startup: true);
            if (!IsLoaded)
            {
                All = Retired = Array.Empty<PackagingRecipe>();
                ClearIndexes();
            }
            WorkshopDiagnostics.Initialize("load " + GridPackingTemplates.FileName, GridPackingTemplates.Load, startup: true);
        }

        internal static void Reset()
        {
            All = Retired = Array.Empty<PackagingRecipe>();
            ClearIndexes();
            loadAttempted = false;
            IsLoaded = false;
            GridPackingTemplates.Reset();
        }

        private static void ClearIndexes()
        {
            ByOutputId.Clear();
            ByInputId.Clear();
            BySourceContainer.Clear();
            fillPictures = null;
        }

        private static void RebuildIndexes()
        {
            ClearIndexes();
            foreach (PackagingRecipe recipe in All)
            {
                ByOutputId[recipe.OutputId] = recipe;
                if (recipe.SealedOutputId != null) ByOutputId[recipe.SealedOutputId] = recipe;
                IndexInput(ByInputId, recipe.InputId, recipe);
                foreach (string alt in recipe.alternateInputs) IndexInput(ByInputId, alt, recipe);
                IndexInput(BySourceContainer, recipe.SourceContainerId, recipe);
            }
            foreach (PackagingRecipe recipe in Retired)
            {
                ByOutputId[recipe.OutputId] = recipe;
                if (recipe.SealedOutputId != null) ByOutputId[recipe.SealedOutputId] = recipe;
            }
        }

        // What the items of a pack are made into now.
        internal static PackagingRecipe FindForAll(List<GameItem> items)
        {
            foreach (PackagingRecipe recipe in InputRecipes(items[0].identifier))
                if (items.TrueForAll(recipe.Matches)) return recipe;
            return null;
        }

        private static void IndexInput(Dictionary<string, List<PackagingRecipe>> index, string inputId, PackagingRecipe recipe)
        {
            if (string.IsNullOrEmpty(inputId)) return;
            if (!index.TryGetValue(inputId, out var list))
            {
                list = new List<PackagingRecipe>(1);
                index[inputId] = list;
            }
            if (!list.Contains(recipe)) list.Add(recipe);
        }

        internal static PackagingRecipe FindByOutputId(string outputId) =>
            !string.IsNullOrEmpty(outputId) && ByOutputId.TryGetValue(outputId, out var recipe) ? recipe : null;

        internal static IReadOnlyList<PackagingRecipe> InputRecipes(string id) =>
            !string.IsNullOrEmpty(id) && ByInputId.TryGetValue(id, out var recipes)
                ? (IReadOnlyList<PackagingRecipe>)recipes : Array.Empty<PackagingRecipe>();

        internal static IReadOnlyList<PackagingRecipe> SourceContainerRecipes(string id) =>
            id != null && BySourceContainer.TryGetValue(id, out var recipes)
                ? (IReadOnlyList<PackagingRecipe>)recipes : Array.Empty<PackagingRecipe>();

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
                    if (status != "active" && status != "candidate" && status != "deferred" && status != "retired")
                        throw new FormatException("Invalid status on line " + number);

                    // Wine variants share the vanilla bottle ID. Each state has one explicit output.
                    if (fields[1] == "wine_bottle" && !WineOutputs.Contains(fields[9]))
                        throw new FormatException("Unknown wine variant on line " + number);
                    if (status != "retired" && !inputs.Add(fields[1] == "wine_bottle" ? fields[9] : fields[1]))
                        throw new FormatException("Duplicate product on line " + number);

                    string packingMode = fields.Length == 14 ? fields[13] : "";
                    if (packingMode != "" && packingMode != "grid" && packingMode != "food_grid" &&
                        packingMode != "nonfood_grid" && packingMode != "fresh_grid")
                        throw new FormatException("Invalid packing mode on line " + number);

                    int count = 0;
                    if ((fields[5].Length != 0 || (status == "active" && packingMode.Length == 0)) &&
                        (!int.TryParse(fields[5], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) || count < 1))
                        throw new FormatException("Invalid batch count on line " + number);

                    int width = ReadSize(fields[6], number);
                    int height = ReadSize(fields[7], number);
                    string alternatives = fields.Length >= 13 ? fields[12] : "";
                    bool mixedGuns = count == 4 && ((fields[1] == "smg" && alternatives == "shotgun") ||
                        (fields[1] == "handmade_pistol" && alternatives == "heavy_handmade_pistol"));
                    if (status != "retired" && alternatives.Length != 0 && packingMode.Length == 0 &&
                        fields[1] != "blank_keycard" && !mixedGuns)
                        throw new FormatException("Alternate inputs require a grid recipe, keycard wallet or matching gun case on line " + number);
                    if (fields[1] == "blank_keycard" && (count != 6 || alternatives.Length == 0))
                        throw new FormatException("Invalid six-card wallet on line " + number);

                    var recipe = new PackagingRecipe(fields, count, width, height, packingMode);
                    if (recipe.UsesGridPacking && ((long)width * height > 36 || recipe.SourceContainerId != null ||
                        recipe.UsesNativeOutput || recipe.ConsumesInputs))
                        throw new FormatException("Invalid grid recipe on line " + number);
                    if (NativeOutputs.TryGetValue(recipe.OutputId, out var native) &&
                        (recipe.InputId != native.Input || count != native.Count || width != native.Width ||
                         height != native.Height || recipe.sprite.Length != 0 || alternatives.Length != 0))
                        throw new FormatException("Invalid native container on line " + number);
                    if (recipe.OutputId == RestrictedChemicalPack.Id && (recipe.InputId != RestrictedChemicalPack.InputId ||
                        (status == "active" && count != RestrictedChemicalPack.InputCount)))
                        throw new FormatException("Invalid restricted chemical pack on line " + number);
                    if (recipe.OutputId == CommonChemicalPack.Id && (recipe.InputId != CommonChemicalPack.InputId ||
                        (status == "active" && count != CommonChemicalPack.InputCount)))
                        throw new FormatException("Invalid common chemical pack on line " + number);
                    if (recipe.OutputId == LargeWaterFilter.HydraId && (recipe.InputId != LargeWaterFilter.HydraInputId ||
                        (status == "active" && count != LargeWaterFilter.InputCount) || alternatives.Length != 0))
                        throw new FormatException("Invalid HydraTech purifier on line " + number);
                    if (recipe.OutputId == LargeWaterFilter.AdvancedId && (recipe.InputId != LargeWaterFilter.AdvancedInputId ||
                        (status == "active" && count != LargeWaterFilter.InputCount) || alternatives.Length != 0))
                        throw new FormatException("Invalid self-cleaning filter on line " + number);
                    if (recipe.OutputId == LargeWaterFilter.Id && (recipe.InputId != LargeWaterFilter.InputId ||
                        (status == "active" && count != LargeWaterFilter.InputCount)))
                        throw new FormatException("Invalid large water filter on line " + number);
                    if (recipe.OutputId == LargeWaterFilter.FabricId && (recipe.InputId != LargeWaterFilter.FabricInputId ||
                        (status == "active" && count != LargeWaterFilter.InputCount)))
                        throw new FormatException("Invalid kotton fabric bundle on line " + number);
                    if (recipe.OutputId == LargeWaterFilter.ReedId && (recipe.InputId != LargeWaterFilter.ReedInputId ||
                        (status == "active" && count != LargeWaterFilter.ReedInputCount)))
                        throw new FormatException("Invalid hydroreed filter bundle on line " + number);
                    if (!outputs.Add(recipe.OutputId))
                        throw new FormatException("Duplicate output ID on line " + number);
                    if (status == "active" || recipe.IsRetired) rows.Add(recipe);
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

        private const string EmptyWinePack = ModEntry.Id + "_wine_empty_pack";
        private const string CounterfeitWinePack = ModEntry.Id + "_wine_counterfeit_pack";
        private static readonly string[] WineTiers =
        {
            ModEntry.Id + "_wine_0_pack", ModEntry.Id + "_wine_1_pack", ModEntry.Id + "_wine_2_pack",
            ModEntry.Id + "_wine_3_pack", ModEntry.Id + "_wine_4_pack", ModEntry.Id + "_wine_5_pack"
        };
        private static readonly HashSet<string> WineOutputs = new HashSet<string>(WineTiers, StringComparer.Ordinal)
            { EmptyWinePack, CounterfeitWinePack };

        // The visitor makes stock from a fresh factory item, which is always an empty bottle.
        internal bool CanOfferFactoryItem => InputId != "wine_bottle" || OutputId == EmptyWinePack;

        internal GridPacking GetGridPacking(string[] keys, GridShape[] shapes, int[] areas)
        {
            bool same = cachedShapes != null && keys.Length == cachedShapes.Length;
            for (int i = 0; same && i < keys.Length; i++) same = keys[i] == cachedShapes[i];
            if (!same)
            {
                gridPacking = new GridPacking(Width, Height, shapes, areas);
                cachedShapes = keys;
            }
            return gridPacking;
        }

        internal GameItem CreatePack() => CreatePack(Width, Height);

        internal GameItem CreateSealedPack()
        {
            GameItem pack = ItemDirectory.CreateEmptyItem();
            if (sprite.Length != 0)
                ModEntry.SetInventorySprite(pack, sprite);
            else
                ApplyDefaultSprite(pack);
            pack.name = Loc.PackName(OutputId, packChinese, english);
            pack.shortDescription = SealedPackDescription();
            // Catalog callers can construct this ID for save decoding, but only producers fill it.
            pack.unitValue = 0L;
            SealedPacks.InitSealedItem(pack, this);
            return pack;
        }

        // How full a pack is: one rule for its count badge and its full tag. Capacity is given, not read
        // from the recipe, so that a pack can come to hold its own.
        internal PackFill FillAt(int used, int capacity)
        {
            if (used >= capacity) return PackFill.Full;
            if (used <= 0) return PackFill.Empty;
            return UsesGridPacking && used >= GridPacking.ReadyCells(capacity) ? PackFill.Ready : PackFill.Partial;
        }

        private const string FillSuffix = "_fill";

        // The fill pictures of every pack picture, by its name: <name>_fill0 shows the empty pack, and
        // <name>_fill1 to <name>_fill99, emptier first, the pack that is neither empty nor full. The
        // artist draws as many as they like. Read once from the pictures the game has loaded.
        private static Dictionary<string, (string Empty, string[] Between)> fillPictures;

        private static (string Empty, string[] Between) FillPicturesOf(string picture)
        {
            if (fillPictures == null)
            {
                var sprites = ModEntry.Sprites;
                if (sprites == null) return default;
                var levels = new Dictionary<string, SortedList<int, string>>(StringComparer.Ordinal);
                foreach (string name in sprites.Keys)
                {
                    int at = name.LastIndexOf(FillSuffix, StringComparison.Ordinal);
                    if (at <= 0 || !int.TryParse(name.Substring(at + FillSuffix.Length), NumberStyles.None,
                            CultureInfo.InvariantCulture, out int level) || level > 99) continue;
                    string full = name.Substring(0, at);
                    if (!levels.TryGetValue(full, out var ofPicture)) levels.Add(full, ofPicture = new SortedList<int, string>());
                    ofPicture[level] = name;
                }
                fillPictures = new Dictionary<string, (string, string[])>(levels.Count, StringComparer.Ordinal);
                foreach (var entry in levels)
                {
                    entry.Value.TryGetValue(0, out string empty);
                    entry.Value.Remove(0);
                    fillPictures.Add(entry.Key, (empty, entry.Value.Values.ToArray()));
                }
            }
            return fillPictures.TryGetValue(picture, out var pictures) ? pictures : default;
        }

        // The pack's picture at this fill, or null for a recipe drawn with a game picture. The pictures
        // between empty and full share that range in equal parts: three of them change at a third and
        // at two thirds, one alone shows whenever the pack is neither empty nor full. Without any, the
        // pack keeps its full picture, and an empty pack without its own picture shows the emptiest there is.
        internal string PictureAt(int used, int capacity)
        {
            if (sprite.Length == 0) return null;
            if (used >= capacity) return sprite;
            var (empty, between) = FillPicturesOf(sprite);
            if (between == null || between.Length == 0) return used <= 0 && empty != null ? empty : sprite;
            if (used <= 0) return empty ?? between[0];
            return between[Math.Min(between.Length - 1, (int)((long)used * between.Length / capacity))];
        }

        internal static string SealedPackDescription() => Loc.Get("item_sealed_pack_desc",
            "打开后可取出或放入物品。",
            "Open to take out or add items.");

        internal GameItem CreateForProduction(bool sealedPack = false)
        {
            if (sealedPack && !ProducesSealedPack) return null;
            GameItem pack = DirectoryMaster.Item(sealedPack ? SealedOutputId : OutputId);
            if (pack == null || UsesNativeOutput || ConsumesInputs) return pack;
            try
            {
                if (sealedPack) pack.EnableTag("STORABLE_PACKAGE_TAG");
                ApplyFilledPackMetadata(pack);
                return pack;
            }
            catch
            {
                pack.Destroy();
                throw;
            }
        }

        private GameItem CreatePack(int width, int height)
        {
            if (OutputId == RestrictedChemicalPack.Id) return RestrictedChemicalPack.Create();
            if (OutputId == CommonChemicalPack.Id) return CommonChemicalPack.Create();
            if (OutputId == LargeWaterFilter.Id) return LargeWaterFilter.Create();
            if (OutputId == LargeWaterFilter.AdvancedId) return LargeWaterFilter.CreateAdvanced();
            if (OutputId == LargeWaterFilter.HydraId) return LargeWaterFilter.CreateHydra();
            if (OutputId == LargeWaterFilter.FabricId) return LargeWaterFilter.CreateFabric();
            if (OutputId == LargeWaterFilter.ReedId) return LargeWaterFilter.CreateReed();
            var (window, contents) = DirectoryUtils.CreateInventoryWindow(width, height);
            GameItem pack = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            if (sprite.Length != 0)
                ModEntry.SetInventorySprite(pack, sprite);
            else
                ApplyDefaultSprite(pack);
            pack.name = Loc.PackName(OutputId, packChinese, english);
            pack.shortDescription = Loc.Get("item_pack_desc", "可打开取出里面的物品。", "Open to remove the contents.");
            pack.unitValue = 0L;
            ContainerHelper.InitContainerItem(contents, pack);
            // An old container pack of a recipe that seals gives its items out and takes none in.
            contents.mayInventoryAddItemFunc += (item, inventory) =>
                (!SupportsSealed || SaveManager.IsDecoding || ReferenceEquals(item.parentInventory, inventory)) &&
                Matches(item) && GeneralHelper.IsItemOwned(pack, item);
            contents.onSlotAddItemEndFunc += (_, inventory, __) =>
            {
                if (SaveManager.IsDecoding) return;
                if (!pack.IsTag(ContainerHelper.PRE_CONTAINER_TAG)) ApplyFilledPackMetadata(pack);
                pack.Validate();
            };
            contents.onSlotRemoveItemEndFunc += (_, inventory, __) =>
            {
                if (SaveManager.IsDecoding) return;
                pack.Validate();
                if (inventory.childItems.Count == 0 && PlayerStore.HasInstance)
                    ModHelper.StartCoroutine(ModEntry.Id,
                        HandleEmptyPackNextFrame(pack, inventory, PlayerStore.Instance, CanDiscardEmptyPack(pack, inventory)));
            };
            pack.EnableTag("STORABLE_PACKAGE_TAG");
            PackItemUse.Track(pack, contents);
            return pack;
        }

        private static bool CanDiscardEmptyPack(GameItem pack, GameInventory inventory) =>
            ModEntry.Enabled && Options.DiscardEmptyPacks && !DoubleClickUnpack.IsUnpacking &&
            !DoubleClickUnpack.IsMarked(pack) && pack.parentInventory != null &&
            pack is GameItemElement element && !element.IsDestroyed() &&
            inventory.childItems.Count == 0 && GeneralHelper.IsItemEffectivelyOwned(pack);

        private static IEnumerator HandleEmptyPackNextFrame(GameItem pack, GameInventory inventory, PlayerStore store, bool discard)
        {
            // A move within the same inventory also expels the item before reinserting it.
            yield return null;
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || !ReferenceEquals(store, PlayerStore.Instance) ||
                inventory.childItems.Count != 0 || !(pack is GameItemElement element) || element.IsDestroyed()) yield break;
            if (discard && CanDiscardEmptyPack(pack, inventory)) pack.Destroy();
            else ClearFilledPackMetadata(pack);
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

        private void ApplyFilledPackMetadata(GameItem pack)
        {
            pack.EnableTag(ContainerHelper.PRE_CONTAINER_TAG);
            foreach (string itemType in itemTypes)
            {
                string type = itemType.Trim();
                if (type.Length != 0) pack.SetGameItemType(type);
            }
            if (InheritsSampleMetadata) ApplyInheritedMetadata(pack);
            if (OutputId == CounterfeitWinePack) ContrabandHelper.InitContrabandItem(pack, 2);
            // A catalog shell has no commodity metadata when DirectoryMaster initializes permits.
            PermitHelper.OnNewItemCreated(pack);
        }

        // Creating a sample ticket would reserve a new number in the current lottery.
        // These mixed cases get their shared types from the recipe. Brands and contraband vary by item.
        // Finished wine packs do not share the empty bottle's HOUSEHOLD_GOOD, and meat/fish packs mix
        // luxury cuts with non-luxury ones (FollowSealedContents adds LUXURY_ITEM when all pieces have it).
        private bool InheritsSampleMetadata =>
            InputId != LotteryTicketId && OutputId != StockBarrelCase && OutputId != StunSecurityCase &&
            CanOfferFactoryItem && InputId != "raw_meat" && InputId != "large_fish_fillet";

        // Whether the recipe gives its packs this type, by itself or from the factory sample.
        private bool GivesType(string type)
        {
            foreach (string itemType in itemTypes)
                if (itemType.Trim() == type) return true;
            if (!InheritsSampleMetadata) return false;
            EnsureSampleMetadata();
            return Array.IndexOf(sampleItemTypes, type) >= 0;
        }

        // The types a sealed pack carries because every item in it has them (see FollowSealedContents).
        internal const string ContentTypesTag = ModEntry.Id + "_content_types";

        // A pack carries its recipe's types and, besides, every type that all of its items have: a
        // pack of edible kotton is food, one with a plain fiber among them is not. What it carried
        // that way and no longer applies is taken off; the recipe's own types stay.
        internal static void FollowSealedContents(GameItem pack, SealedPacks.SealedPayload payload)
        {
            var recipe = FindByOutputId(pack.identifier);
            if (recipe == null) return;
            HashSet<string> shared = null;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                var types = (IEnumerable<string>)entry.ItemTypes ?? Array.Empty<string>();
                if (shared == null) shared = new HashSet<string>(types, StringComparer.Ordinal);
                else shared.IntersectWith(types);
            }
            var carried = new List<string>();
            if (shared != null)
                foreach (string type in shared)
                    if (!NonInheritedSampleTypes.Contains(type) && !recipe.GivesType(type)) carried.Add(type);
            carried.Sort(StringComparer.Ordinal);

            string before = pack.IsTag(ContentTypesTag) ? pack.GetTagReadonly(ContentTypesTag).GetString() : null;
            foreach (string type in (before ?? "").Split(','))
                if (type.Length != 0 && !carried.Contains(type) && !recipe.GivesType(type)) pack.RemoveGameItemType(type);
            foreach (string type in carried)
                if (!pack.IsGameItemType(type)) pack.SetGameItemType(type);
            string after = string.Join(",", carried);
            if (after.Length == 0) pack.DisableTag(ContentTypesTag);
            else if (after != before) pack.ModifyTag(ContentTypesTag, tag => tag.Enable().SetString(after), skipValidate: true);
        }

        internal static void ClearEmptyShellMetadata(GameItem pack)
        {
            if (pack == null || (!pack.IsTag(ContainerHelper.PRE_CONTAINER_TAG) && pack.itemTypes.Count == 0)) return;
            if (PackItemUse.TryGetContents(pack, out var contents) && contents.childItems.Count == 0)
                ClearFilledPackMetadata(pack);
            else if (SealedPacks.IsRegisteredSealedId(pack.identifier) &&
                (!pack.IsTag(SealedPacks.PayloadTag) || (SealedPacks.TryGetItemCount(pack, out int count) && count == 0)))
                ClearFilledPackMetadata(pack);
        }

        // A sealed pack kept empty (Discard Empty Packs off) is a plain shell, as after loading,
        // and takes its contents' kind back when it is filled again.
        internal static void FollowSealedCount(GameItem pack, bool wasEmpty, int count)
        {
            if (count == 0) ClearFilledPackMetadata(pack);
            else if (wasEmpty && !pack.IsTag(ContainerHelper.PRE_CONTAINER_TAG))
                FindByOutputId(pack.identifier)?.ApplyFilledPackMetadata(pack);
        }

        private static void ClearFilledPackMetadata(GameItem pack)
        {
            if (!pack.IsTag(ContainerHelper.PRE_CONTAINER_TAG) && pack.itemTypes.Count == 0) return;
            if (ContrabandHelper.IsContraband(pack)) ContrabandHelper.RemoveContrabandStatus(pack);
            pack.RemoveAllGameItemType();
            pack.RemoveContrabandFeature();
            pack.itemFeatures.RemoveAll(feature => feature.category == "restritedMarkUp");
            pack.DisableTag("manufacturer");
            pack.DisableTag(ChemicalHelper.BLENDABLE_TAG);
            pack.DisableTag(ContainerHelper.PRE_CONTAINER_TAG);
            pack.DisableTag(ContentTypesTag);
        }

        internal string SampleInputId =>
            packingMode == "food_grid" && InputId == "dream_cap" && alternateInputs.Length != 0 ? alternateInputs[0] : InputId;

        private void ApplyInheritedMetadata(GameItem pack)
        {
            EnsureSampleMetadata();
            foreach (string type in sampleItemTypes)
                pack.SetGameItemType(type);
            if (!string.IsNullOrEmpty(sampleManufacturer))
                pack.EnableManufacturer(sampleManufacturer);
            if (sampleContrabandLevel > 0)
                ContrabandHelper.InitContrabandItem(pack, sampleContrabandLevel);
            if (sampleBlendable)
                pack.EnableTag(ChemicalHelper.BLENDABLE_TAG);
        }

        private void EnsureSampleMetadata()
        {
            if (sampleMetadataLoaded || loadingSampleMetadata) return;
            if (SealedPacks.TryGetCachedSampleMetadata(SampleInputId, out sampleItemTypes, out sampleManufacturer,
                out sampleContrabandLevel, out sampleBlendable))
            {
                sampleMetadataLoaded = true;
                return;
            }

            loadingSampleMetadata = true;
            GameItem sample = null;
            try
            {
                // Sample the factory defaults before DirectoryMaster.Item applies active permits.
                sample = DirectoryMaster.Create<GameItem>(SampleInputId);
                if (sample == null) return;
                sampleItemTypes = ReadInheritedTypes(sample);
                if (sample.IsTag("manufacturer"))
                    sampleManufacturer = sample.GetTagReadonly("manufacturer").GetString();
                sampleContrabandLevel = ContrabandHelper.GetContrabandLevel(sample);
                sampleBlendable = sample.IsTag(ChemicalHelper.BLENDABLE_TAG);
                SealedPacks.PrimeBaselineFromSample(SampleInputId, sample);
                sampleMetadataLoaded = true;
            }
            finally
            {
                sample?.Destroy();
                loadingSampleMetadata = false;
            }
        }

        internal static string[] ReadInheritedTypes(GameItem sample)
        {
            if (sample.itemTypes == null || sample.itemTypes.Count == 0) return Array.Empty<string>();
            bool skipDynamicLuxury = sample.IsTag(PureGrade.AddedLuxury);
            var types = new List<string>(sample.itemTypes.Count);
            foreach (string raw in sample.itemTypes)
            {
                string type = raw?.Trim();
                if (string.IsNullOrEmpty(type) || NonInheritedSampleTypes.Contains(type)) continue;
                if (skipDynamicLuxury && type == "LUXURY_ITEM") continue;
                if (!types.Contains(type)) types.Add(type);
            }
            return types.Count == 0 ? Array.Empty<string>() : types.ToArray();
        }
    }

    // Emptier first. Ready: a grid pack the machine would ship, not yet full.
    internal enum PackFill { Empty, Partial, Ready, Full }
}
