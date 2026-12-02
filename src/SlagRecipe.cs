using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using static ArtisanWorkshop.WorkshopChemistry;

namespace ArtisanWorkshop
{
    internal static class SlagRecipe
    {
        internal const string SlagSprite = "yellow_crystal_slag";
        private const string ChipSprite = "slag_recovery_chip";
        internal const string ChipId = ModEntry.Id + "_slag_recovery_chip";
        internal const string SlagId = ModEntry.Id + "_yellow_crystal_slag";
        private const string PowderId = ModEntry.Id + "_yellow_crystal_powder";
        private const string ExtractId = ModEntry.Id + "_yellow_crystal_extract";
        private const string PatchId = ModEntry.Id + ".slag";
        private const string IngotId = "metal_ingot";

        private static Harmony harmony;
        private static Liquid powder;
        private static Liquid extract;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                powder = RegisterLiquid(PowderId, Loc.Get("liquid_yellow_crystal_powder", "黄晶粉", "Yellow Crystal Powder"), "debris");
                extract = RegisterLiquid(ExtractId, Loc.Get("liquid_yellow_crystal_extract", "黄晶萃取液", "Yellow Crystal Extract"), "caffeine");
                var cycle = FindCallbackWithCall(AccessTools.Method(typeof(MachineFurnace), nameof(MachineFurnace.Furnace)),
                    AccessTools.Method(typeof(IngotPurityHelper), nameof(IngotPurityHelper.SetPurityFromInput)));
                patches.Patch(cycle, prefix: Hook(nameof(BeforeFurnaceCycle)), postfix: Hook(nameof(AfterFurnaceCycle)));
                patches.Patch(AccessTools.Method(typeof(ChemicalHelper), nameof(ChemicalHelper.HandleTemperatureReaction)),
                    postfix: Hook(nameof(React)));
                ModHook.OnShutterOpenedLate += RecipeNotes.Deliver;
                ModHook.OnPlaceInventorInventoryItemLate += AddAfterhoursStock;
                harmony = patches;
            }
            catch
            {
                ModHook.OnShutterOpenedLate -= RecipeNotes.Deliver;
                ModHook.OnPlaceInventorInventoryItemLate -= AddAfterhoursStock;
                patches.UnpatchAll(PatchId);
                RemoveComponents();
                throw;
            }
        }

        internal static void RefreshLocale()
        {
            if (powder != null)
                powder.displayName = Loc.Get("liquid_yellow_crystal_powder", "黄晶粉", "Yellow Crystal Powder");
            if (extract != null)
                extract.displayName = Loc.Get("liquid_yellow_crystal_extract", "黄晶萃取液", "Yellow Crystal Extract");
        }

        internal static void Uninstall()
        {
            if (harmony == null) return;
            ModHook.OnShutterOpenedLate -= RecipeNotes.Deliver;
            ModHook.OnPlaceInventorInventoryItemLate -= AddAfterhoursStock;
            harmony.UnpatchAll(PatchId);
            harmony = null;
            RemoveComponents();
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(SlagRecipe), name);

        private static void RemoveComponents()
        {
            RemoveLiquid(extract);
            RemoveLiquid(powder);
            powder = extract = null;
        }

        internal static GameItem CreateChip()
        {
            var chip = ItemDirectory.CreateEmptyItem().SetSpriteAndShape("Items/items_module", "long_module3")
                .SetShape(new GridShapeBuilder().SetDataFill(1, 2));
            ModEntry.SetInventorySprite(chip, ChipSprite);
            chip.name = Loc.Get("item_slag_chip_name", "炉渣回收芯片", "Slag Recovery Chip");
            chip.shortDescription = Loc.Get("item_slag_chip_desc", "装入熔炉后，从普通金属矿石回收黄晶炉渣。",
                "Install in a furnace to recover yellow crystal slag from common ore.");
            chip.unitValue = 120;
            chip.SetGameItemType("MODULE");
            ModuleHelper.InitModuleItem(chip, "MODULE_TYPE_FURNACE");
            return chip;
        }

        internal static GameItem CreateSlag()
        {
            var slag = ItemDirectory.CreateEmptyItem().SetSpriteAndShape("Items/items_material", "ore2")
                .SetShape(new GridShapeBuilder().SetDataFill(1, 1));
            ModEntry.SetInventorySprite(slag, SlagSprite);
            slag.name = Loc.Get("item_yellow_crystal_slag_name", "黄晶炉渣", "Yellow Crystal Slag");
            slag.shortDescription = Loc.Get("item_yellow_crystal_slag_desc", "可用搅拌机处理。", "Process in a blender.");
            slag.flavorText = Loc.Get("item_yellow_crystal_slag_flavor",
                "以前有工人会从炉渣桶里挑出带黄晶的碎块，给孩子当宝石玩。",
                "Workers used to pick yellow crystals out of the slag bin for their kids to play with as pretend gems.");
            slag.unitValue = 5;
            slag.SetGameItemType("MATERIAL");
            AudioHelper.InitSolidMetal(slag);
            ChemicalHelper.InitChemItem(slag, isBlendable: true);
            return slag;
        }

        internal static void AddAfterhoursStock(List<GameItem> _)
        {
            var store = PlayerStore.Instance;
            if (harmony == null || store.storeState != PlayerStore.StoreState.CLOSED ||
                store.playerLocation != PlayerStore.PlayerLocation.INVENTOR || MapUIManager.Instance?.Current?.Id != "dr_jackson") return;

            store.TryAddDirectSellingItemToTable(ChipId);
        }

        private sealed class FurnaceCycle
        {
            internal GameInventory Output;
            internal int IngotsBefore;
            internal int MaximumOutput;
            internal int Quality;
        }

        private static void BeforeFurnaceCycle(GameItem __0, out FurnaceCycle __state)
        {
            __state = null;
            var modules = MachineHelper.GetBodyStorage(__0, 1) as GameInventory;
            if (modules == null || !modules.childItems.Any(item => item.identifier == ChipId)) return;

            bool blast = modules.childItems.Any(item => item.identifier == "furnace_module_blast");
            var input = MachineHelper.GetBodyStorage(__0, 2) as GameInventory;
            var output = MachineHelper.GetBodyStorage(__0, 3) as GameInventory;
            int requiredOre = blast ? 3 : 2;
            // The native furnace takes the last items after appending ores to scrap metal.
            if (input == null || output == null ||
                GraphUtils.FindAllChildrenType<GameItem>(input, item => item.identifier == "common_ore").Count < requiredOre) return;

            __state = new FurnaceCycle
            {
                Output = output,
                IngotsBefore = CountIngots(output),
                MaximumOutput = blast ? 2 : 1,
                Quality = MachineryHelper.GetCurrentQualityBonus(__0)
            };
        }

        private static int CountIngots(GameInventory output) =>
            output.childItems.Where(item => item.identifier == IngotId).Sum(item => item.unitCount);

        private static void AfterFurnaceCycle(FurnaceCycle __state)
        {
            if (__state == null) return;
            var output = __state.Output;
            int count = Math.Min(__state.MaximumOutput, CountIngots(output) - __state.IngotsBefore);
            if (count <= 0) return;

            int powderVolume = 4000 + 40 * Math.Max(0, Math.Min(100, __state.Quality));
            var canAdd = output.mayInventoryAddItemFunc;
            GameItem pending = null;
            try
            {
                output.mayInventoryAddItemFunc = (item, _) => item == pending;
                for (int i = 0; i < count; i++)
                {
                    pending = DirectoryMaster.Item(SlagId);
                    ChemicalHelper.SetChemContentUL(pending, PowderId, powderVolume);
                    ChemicalHelper.SetChemContentUL(pending, "physical_contaminant", 10000 - powderVolume);
                    GraphUtils.TryAcceptAllOrDestroy(output, pending, "furnace slag output full");
                    pending = null;
                }
            }
            finally
            {
                output.mayInventoryAddItemFunc = canAdd;
                if (pending != null && pending.parentInventory == null) pending.Destroy();
            }
        }

        private static void React(GameItem container)
        {
            if (!container.IsTag("LIQUID_CONTAINER_TAG")) return;
            double temperature = container.GetTagReadonly(ChemicalHelper.CONTAINER_TEMP_TAG).GetDouble();
            if (temperature >= 85 && temperature <= 95)
            {
                if (!Convert(container, powder.currentPart, "CURRENT_PART_ACID", extract.currentPart,
                    "CURRENT_PART_DEBRIS", 5, 4)) return;
            }
            else if (temperature >= 45 && temperature <= 55)
            {
                if (!Convert(container, extract.currentPart, "CURRENT_PART_BASE", "CURRENT_PART_ZYANIDE",
                    "CURRENT_PART_WATER", 4, 3)) return;
            }
            else return;

            Refresh(container);
        }

        private static bool Convert(GameItem container, string input, string reagent, string product,
            string byproduct, int inputRatio, int productRatio)
        {
            if (Amount(container, reagent) <= 0) return false;
            int inputAmount = Amount(container, input);
            int portions = Math.Min(1000, inputAmount) / inputRatio;
            if (portions <= 0) return false;

            SetAmount(container, input, inputAmount - portions * inputRatio);
            SetAmount(container, product, Amount(container, product) + portions * productRatio);
            SetAmount(container, byproduct, Amount(container, byproduct) + portions * (inputRatio - productRatio));
            return true;
        }
    }
}
