using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class PackedChemFinisher
    {
        private const string PatchId = ModEntry.Id + ".packed_chem_finisher";
        private const string PackMode = ModEntry.Id + "_chem_finisher_pack";
        private const string PackOption = ModEntry.Id + ":pack:";
        private const string CoffeeMode = ModEntry.Id + "_chem_finisher_coffee";
        private const string ReadyStatusKey = "mech_turbo_booster_status_ready";
        private static readonly ConditionalWeakTable<PixelWindow, Controls> Windows =
            new ConditionalWeakTable<PixelWindow, Controls>();
        private static readonly ConditionalWeakTable<MachineryButton, Controls> PendingButtons =
            new ConditionalWeakTable<MachineryButton, Controls>();
        private static HashSet<string> nativeRecipes;
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                nativeRecipes = new HashSet<string>(
                    ChemFinisherRecipe.InitRecipes().Select(recipe => recipe.identifier),
                    StringComparer.Ordinal);
                patches.Patch(AccessTools.Method(typeof(MachineChemFinisher), nameof(MachineChemFinisher.CreateMachineInventoryWindow)),
                    postfix: Hook(nameof(RememberControls)));
                patches.Patch(AccessTools.Method(typeof(MachineryButton), nameof(MachineryButton.SetCallback)),
                    postfix: Hook(nameof(RememberProduceCallback)));
                patches.Patch(AccessTools.Method(typeof(MachineChemFinisher), nameof(MachineChemFinisher.ChemFinisher)),
                    postfix: Hook(nameof(BindControls)));
                patches.Patch(AccessTools.Method(typeof(ChemFinisherUIManager), nameof(ChemFinisherUIManager.OpenUI)),
                    postfix: Hook(nameof(AddPackOptions)));
                patches.Patch(AccessTools.Method(typeof(ChemFinisherUIManager), nameof(ChemFinisherUIManager.OnChemRecipeSelected)),
                    prefix: Hook(nameof(ResolveSelection)), postfix: Hook(nameof(StoreSelection)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                nativeRecipes = null;
                throw;
            }
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackedChemFinisher), name);

        internal static void Uninstall()
        {
            if (harmony == null) return;
            var ui = ChemFinisherUIManager.Instance;
            if (ui != null && ui.LayoutGroup != null)
                RemoveOptions(ui, includeCoffee: true);
            harmony.UnpatchAll(PatchId);
            harmony = null;
            nativeRecipes = null;
        }

        private static void RememberControls(
            (PixelWindow window, GameGridInventory modules, GameSlotInventory input, GameGridInventory output,
                MachineryButton configure, MachineryButton produce, MachineryText target,
                MachineryText status, MachineryStack panel) __result)
        {
            var controls = new Controls(__result.input, __result.output, __result.produce,
                __result.target, __result.status, __result.panel);
            Windows.Add(__result.window, controls);
            PendingButtons.Add(__result.produce, controls);
        }

        private static void RememberProduceCallback(MachineryButton __instance, Action __0)
        {
            if (PendingButtons.TryGetValue(__instance, out var controls))
                controls.OriginalProduce = __0;
        }

        private static void BindControls(GameItem __result)
        {
            if (!Windows.TryGetValue(__result.contentWindow, out var controls)) return;
            PendingButtons.Remove(controls.Produce);
            Action originalProduce = controls.OriginalProduce;
            controls.OriginalProduce = null;
            if (originalProduce == null)
            {
                Windows.Remove(__result.contentWindow);
                Debug.LogWarning("[ArtisanWorkshop] Chemical finisher production callback unavailable.");
                return;
            }
            controls.AllowPackOutput(__result);
            var originalTick = __result.onOneSecondItemFunc;
            controls.Produce.SetCallback(() =>
            {
                if (IsCoffeeSelected(__result))
                    controls.ProduceCoffee(__result);
                else if (TryGetSelection(__result, out var recipe, out var packaging))
                    controls.ProducePack(__result, recipe, packaging);
                else
                    originalProduce?.Invoke();
            });
            __result.onOneSecondItemFunc = (item, inventory, slot) =>
            {
                if (IsCoffeeSelected(item))
                    controls.RefreshCoffee();
                else if (TryGetSelection(item, out var recipe, out var packaging))
                    controls.Refresh(recipe, packaging);
                else
                    originalTick?.Invoke(item, inventory, slot);
            };
        }

        private static bool IsCoffeeSelected(GameItem machine) =>
            ModEntry.Enabled && machine.IsTag(CoffeeMode) && DirectoryMaster.Has<GameItem>(CoffeeRecipe.Id);

        private static PackagingRecipe FindPackaging(string inputId) =>
            nativeRecipes != null && nativeRecipes.Contains(inputId)
                ? PackagingRecipe.All.FirstOrDefault(row => row.Count > 0 && row.InputId == inputId &&
                    DirectoryMaster.Has<GameItem>(row.OutputId))
                : null;

        private static bool TryGetSelection(GameItem machine, out ChemFinisherRecipe recipe, out PackagingRecipe packaging)
        {
            recipe = null;
            packaging = null;
            if (!ModEntry.Enabled || !Options.PackedChemRecipes || !machine.IsTag(PackMode)) return false;
            string inputId = machine.GetTagReadonly(MachineChemFinisher.SELECTED_CHEM_ID_TAG).GetString();
            if (machine.GetTagReadonly(PackMode).GetString() != inputId) return false;
            recipe = ChemFinisherRecipe.GetRecipeById(inputId);
            if (recipe == null) return false;
            packaging = FindPackaging(inputId);
            return packaging != null;
        }

        private static long Required(ChemFinisherRecipe recipe, PackagingRecipe packaging) =>
            (long)recipe.requiredVolume * packaging.Count;

        private static string PackName(ChemFinisherRecipe recipe, PackagingRecipe packaging) =>
            ModEntry.Text($"{recipe.displayName}（整包 ×{packaging.Count}）",
                $"{recipe.displayName} (Pack of {packaging.Count})");

        private static void AddPackOptions(ChemFinisherUIManager __instance, GameItem chemFinisherMachine)
        {
            if (!ModEntry.Enabled || !Windows.TryGetValue(chemFinisherMachine.contentWindow, out _)) return;
            if (DirectoryMaster.Has<GameItem>(CoffeeRecipe.Id))
                AddOption(__instance, CoffeeRecipe.Id, CoffeeRecipe.Name, CoffeeRecipe.Volume, false);
            if (Options.PackedChemRecipes) AddPackRows(__instance);
        }

        internal static void UpdatePackOptions(bool enabled)
        {
            var ui = ChemFinisherUIManager.Instance;
            if (harmony == null || ui == null || ui.LayoutGroup == null || ui.currentItem?.contentWindow == null ||
                !Windows.TryGetValue(ui.currentItem.contentWindow, out _)) return;

            RemoveOptions(ui, includeCoffee: false);
            if (enabled && ui.UIPanel.activeSelf) AddPackRows(ui);
        }

        private static void RemoveOptions(ChemFinisherUIManager ui, bool includeCoffee)
        {
            foreach (var row in ui.LayoutGroup.GetComponentsInChildren<ChemFinishElement>(true))
            {
                bool packRow = row.identifier?.StartsWith(PackOption, StringComparison.Ordinal) == true;
                if (!packRow && (!includeCoffee || row.identifier != CoffeeRecipe.Id)) continue;
                row.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(row.gameObject);
            }
        }

        private static void AddPackRows(ChemFinisherUIManager ui)
        {
            foreach (var recipe in ChemFinisherRecipe.chemFinisherRecipes)
            {
                var packaging = FindPackaging(recipe.identifier);
                if (packaging == null) continue;
                AddOption(ui, PackOption + recipe.identifier, PackName(recipe, packaging),
                    Required(recipe, packaging), recipe.isRequireDry);
            }
        }

        private static void AddOption(ChemFinisherUIManager ui, string id, string name, long volume, bool requiresDry)
        {
            var row = UnityEngine.Object.Instantiate(ui.ChemFinishElementPrefab, ui.LayoutGroup.transform)
                .GetComponent<ChemFinishElement>();
            row.identifier = id;
            row.displayTMP.text = name;
            row.volumeTMP.text = LocHelper.GetLocalizedMechanic("mech_chem_required_volume", (volume / 1000d).ToString("F2"));
            row.dryTMP.text = requiresDry ? LocHelper.GetLocalizedMechanic("mech_chem_no_wet") : "";
        }

        private static bool ResolveSelection(ChemFinisherUIManager __instance, ref string identifier, out bool __state)
        {
            __state = false;
            if (identifier == CoffeeRecipe.Id)
            {
                var machine = __instance.currentItem;
                if (ModEntry.Enabled && machine != null && DirectoryMaster.Has<GameItem>(CoffeeRecipe.Id))
                {
                    machine.DisableTag(MachineChemFinisher.SELECTED_CHEM_ID_TAG);
                    machine.DisableTag(PackMode);
                    machine.EnableTag(CoffeeMode);
                }
                return false;
            }
            if (!identifier.StartsWith(PackOption, StringComparison.Ordinal)) return true;
            string inputId = identifier.Substring(PackOption.Length);
            if (!ModEntry.Enabled || !Options.PackedChemRecipes || FindPackaging(inputId) == null ||
                ChemFinisherRecipe.GetRecipeById(inputId) == null || __instance.currentItem == null)
                return false;

            identifier = inputId;
            __state = true;
            return true;
        }

        private static void StoreSelection(ChemFinisherUIManager __instance, string identifier, bool __state, bool __runOriginal)
        {
            if (!__runOriginal || __instance.currentItem == null) return;
            __instance.currentItem.DisableTag(CoffeeMode);
            if (__state) __instance.currentItem.ModifyTag(PackMode, tag => tag.Enable().SetString(identifier));
            else __instance.currentItem.DisableTag(PackMode);
        }

        private sealed class Controls
        {
            private readonly GameSlotInventory input;
            private readonly GameGridInventory output;
            internal readonly MachineryButton Produce;
            internal Action OriginalProduce;
            private readonly MachineryText target;
            private readonly MachineryText status;
            private readonly MachineryStack panel;
            private bool producing;
            private GameItem pendingOutput;

            internal Controls(GameSlotInventory input, GameGridInventory output, MachineryButton produce,
                MachineryText target, MachineryText status, MachineryStack panel)
            {
                this.input = input;
                this.output = output;
                Produce = produce;
                this.target = target;
                this.status = status;
                this.panel = panel;
            }

            internal void AllowPackOutput(GameItem machine)
            {
                var originalFilter = output.mayInventoryAddItemFunc;
                output.mayInventoryAddItemFunc = (item, inventory) =>
                    (originalFilter?.Invoke(item, inventory) ?? true) ||
                    (ReferenceEquals(item, pendingOutput) && GeneralHelper.IsItemOwned(machine, item));
            }

            internal void Refresh(ChemFinisherRecipe recipe, PackagingRecipe packaging)
            {
                target.SetText(PackName(recipe, packaging));
                var source = input.childItem;
                string statusKey = "mech_chem_finisher_status_not_enough_reagent";
                if (source != null)
                {
                    if (recipe.isRequireDry && WaterHelper.IsWet(source))
                        statusKey = "mech_chem_finisher_status_wet_ingredient";
                    else if (WaterHelper.GetTotalVolume(source) >= Required(recipe, packaging))
                        statusKey = ReadyStatusKey;
                }
                SetStatus(statusKey);
            }

            private void SetStatus(string statusKey)
            {
                status.SetText(LocHelper.GetLocalizedMechanic("mech_turbo_booster_status",
                    LocHelper.GetLocalizedMechanic(statusKey)));
                panel.Validate();
            }

            internal void RefreshCoffee()
            {
                target.SetText(CoffeeRecipe.Name);
                var source = input.childItem;
                bool ready = source != null && CoffeeRecipe.TryPlan(WaterHelper.GetLiquidParts(source), out _);
                SetStatus(ready ? ReadyStatusKey : "mech_chem_finisher_status_not_enough_reagent");
            }

            internal void ProduceCoffee(GameItem machine)
            {
                var source = input.childItem;
                if (producing || SaveManager.IsDecoding || source == null ||
                    !GeneralHelper.IsItemEffectivelyOwned(machine)) return;

                int[] originalParts = WaterHelper.GetLiquidParts(source);
                if (!CoffeeRecipe.TryPlan(originalParts, out var dose)) return;
                GameItem product = null;
                bool committed = false;
                producing = true;
                try
                {
                    product = DirectoryMaster.Item(CoffeeRecipe.Id);
                    CoffeeRecipe.Grade(product, dose, MachineChemFinisher.GetLoss(machine));
                    SlotMarker slot = output.TryFindOneValidInventorySlot(product);
                    if (slot == null || slot.inventory != output || slot.targetItem != null ||
                        slot.numTransfer < product.unitCount || slot.TryAcceptOnce(product.unitCount) != product.unitCount) return;

                    int[] remaining = new int[originalParts.Length];
                    for (int i = 0; i < remaining.Length; i++) remaining[i] = originalParts[i] - dose[i];
                    try
                    {
                        WriteParts(source, remaining);
                    }
                    catch
                    {
                        WriteParts(source, originalParts);
                        throw;
                    }
                    committed = true;
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(source);
                }
                finally
                {
                    producing = false;
                    if (!committed) product?.Destroy();
                }
            }

            internal void ProducePack(GameItem machine, ChemFinisherRecipe recipe, PackagingRecipe packaging)
            {
                var source = input.childItem;
                if (producing || SaveManager.IsDecoding || source == null ||
                    !GeneralHelper.IsItemEffectivelyOwned(machine) ||
                    (recipe.isRequireDry && WaterHelper.IsWet(source))) return;

                int[] originalParts = WaterHelper.GetLiquidParts(source);
                if (originalParts.Sum(value => (long)value) < Required(recipe, packaging)) return;
                int[] remaining = (int[])originalParts.Clone();
                var products = new List<GameItem>();
                GameItem pack = null;
                bool committed = false;
                producing = true;
                try
                {
                    pack = DirectoryMaster.Item(packaging.OutputId);
                    pendingOutput = pack;
                    SlotMarker slot = output.TryFindOneValidInventorySlot(pack);
                    if (slot == null || slot.inventory != output || slot.targetItem != null ||
                        slot.numTransfer < pack.unitCount) return;

                    int loss = MachineChemFinisher.GetLoss(machine);
                    var portions = new List<Portion>();
                    for (int i = 0; i < packaging.Count; i++)
                    {
                        int[] ingredients = WaterHelper.SplitProportionally(remaining, recipe.requiredVolume);
                        for (int j = 0; j < remaining.Length; j++) remaining[j] -= ingredients[j];
                        GameItem product = DirectoryMaster.Item(recipe.identifier);
                        products.Add(product);
                        var portion = portions.Find(previous => previous.Ingredients.SequenceEqual(ingredients));
                        if (portion == null)
                        {
                            WriteParts(product, ingredients);
                            MachineChemFinisher.IntroduceImpurity(product, loss);
                            ChemicalProductHelper.GradeProduct(product);
                            portions.Add(new Portion(ingredients, product));
                        }
                        else
                        {
                            portion.Apply(product);
                        }
                        if (!PackagingMachine.TryMoveWholeItem(pack, product)) return;
                    }

                    if (slot.TryAcceptOnce(pack.unitCount) != pack.unitCount) return;
                    try
                    {
                        WriteParts(source, remaining);
                    }
                    catch
                    {
                        WriteParts(source, originalParts);
                        throw;
                    }
                    committed = true;
                    DoubleClickUnpack.MarkIfEnabled(pack);
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(source);
                    foreach (var product in products) AchievementTracker.Instance.CheckLabPure(product);
                }
                finally
                {
                    pendingOutput = null;
                    producing = false;
                    if (!committed)
                    {
                        foreach (var product in products) product.Destroy();
                        pack?.Destroy();
                    }
                }
            }
        }

        private static void WriteParts(GameItem item, int[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                int part = parts[i];
                item.ModifyTag(Liquid.Liquids[i].currentPart, tag => tag.Enable().SetInt(part), skipValidate: true);
            }
            item.ValidateShapeState();
        }

        private sealed class Portion
        {
            internal readonly int[] Ingredients;
            private readonly int[] finishedParts;
            private readonly double purity;
            private readonly ItemCondition grade;

            internal Portion(int[] ingredients, GameItem graded)
            {
                Ingredients = ingredients;
                finishedParts = WaterHelper.GetLiquidParts(graded);
                purity = ChemicalProductHelper.GetPurity(graded);
                grade = ChemicalProductHelper.GetChemicalFeature(graded)?.realCondition;
            }

            internal void Apply(GameItem product)
            {
                WriteParts(product, finishedParts);
                if (grade == null) return;
                product.ModifyTag(ChemicalProductHelper.CHEMICAL_PRODUCT_PURITY_TAG,
                    tag => tag.Enable().SetDouble(purity));
                ChemicalProductHelper.SetPurityFeature(product, grade);
                PureGrade.Apply(product);
            }
        }
    }
}
