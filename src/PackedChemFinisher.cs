using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class PackedChemFinisher
    {
        private const string PatchId = ModEntry.Id + ".packed_chem_finisher";
        private const string WorkshopSelection = ModEntry.Id + "_chem_finisher_recipe";
        private const string RecipePrefix = ModEntry.Id + ":";
        private const string PackOption = RecipePrefix + "pack:";
        private const string CoffeeOption = RecipePrefix + "coffee";
        private const string LegacyPackMode = ModEntry.Id + "_chem_finisher_pack";
        private const string LegacyCoffeeMode = ModEntry.Id + "_chem_finisher_coffee";
        private const string ReadyStatusKey = "mech_turbo_booster_status_ready";
        private const string InsufficientStatusKey = "mech_chem_finisher_status_not_enough_reagent";
        private const string NoTargetStatusKey = "mech_chem_finisher_status_no_target";
        private static readonly ConditionalWeakTable<PixelWindow, Controls> Windows =
            new ConditionalWeakTable<PixelWindow, Controls>();
        private static readonly List<WeakReference<Controls>> Machines = new List<WeakReference<Controls>>();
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
                patches.Patch(AccessTools.Method(typeof(MachineChemFinisher), nameof(MachineChemFinisher.ChemFinisher)),
                    postfix: Hook(nameof(BindControls)));
                patches.Patch(AccessTools.Method(typeof(ChemFinisherUIManager), nameof(ChemFinisherUIManager.OpenUI)),
                    postfix: Hook(nameof(AddWorkshopOptions)));
                patches.Patch(AccessTools.Method(typeof(ChemFinisherUIManager), nameof(ChemFinisherUIManager.OnChemRecipeSelected)),
                    prefix: Hook(nameof(SelectWorkshopRecipe)));
                ModHook.OnGameLoadedLate += MigrateLoadedSelections;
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
                RemoveWorkshopOptions(ui);
            harmony.UnpatchAll(PatchId);
            ModHook.OnGameLoadedLate -= MigrateLoadedSelections;
            foreach (var reference in Machines)
                if (reference.TryGetTarget(out var controls)) controls.Detach();
            Machines.Clear();
            harmony = null;
            nativeRecipes = null;
        }

        private static void BindControls(GameItem __result)
        {
            if (__result?.contentWindow?.childElement is not MachineryPanelRow row ||
                (row.GetPanel("container")?.content as MachineryIntake)?.content is not GameSlotInventory input ||
                (row.GetPanel("output")?.content as MachineryIntake)?.content is not GameGridInventory output)
            {
                Debug.LogWarning("[ArtisanWorkshop] Chemical finisher inventories unavailable.");
                return;
            }
            var controls = new Controls(__result, row, input, output);
            Windows.Add(__result.contentWindow, controls);
            Machines.RemoveAll(reference => !reference.TryGetTarget(out _));
            Machines.Add(new WeakReference<Controls>(controls));
        }

        private static void MigrateLoadedSelections()
        {
            foreach (var reference in Machines)
                if (reference.TryGetTarget(out var controls)) controls.MigrateSelection();
        }

        private static bool IsWorkshopOption(string id) =>
            id?.StartsWith(RecipePrefix, StringComparison.Ordinal) == true;

        private static PackagingRecipe FindPackaging(string inputId) =>
            nativeRecipes != null && nativeRecipes.Contains(inputId)
                ? PackagingRecipe.All.FirstOrDefault(row => row.Count > 0 && row.InputId == inputId &&
                    DirectoryMaster.Has<GameItem>(row.OutputId))
                : null;

        // Register recipes here so the menu, saved selection, status and output share the same route.
        private static IEnumerable<WorkshopRecipe> WorkshopRecipes(string selectedId = null)
        {
            if (!ModEntry.Enabled) yield break;
            if ((selectedId == null || selectedId == CoffeeOption) && DirectoryMaster.Has<GameItem>(CoffeeRecipe.Id))
                yield return new WorkshopRecipe(CoffeeOption, CoffeeRecipe.Name, CoffeeRecipe.Volume, false,
                    source => source != null && CoffeeRecipe.TryPlan(WaterHelper.GetLiquidParts(source), out _)
                        ? ReadyStatusKey : InsufficientStatusKey,
                    controls => controls.ProduceCoffee());

            if (!Options.PackedChemRecipes || (selectedId != null &&
                !selectedId.StartsWith(PackOption, StringComparison.Ordinal))) yield break;

            foreach (var recipe in ChemFinisherRecipe.chemFinisherRecipes)
            {
                string id = PackOption + recipe.identifier;
                if (selectedId != null && selectedId != id) continue;
                var packaging = FindPackaging(recipe.identifier);
                if (packaging == null) continue;
                long volume = Required(recipe, packaging);
                yield return new WorkshopRecipe(id, PackName(recipe, packaging), volume, recipe.isRequireDry,
                    source => PackStatus(source, recipe.isRequireDry, volume),
                    controls => controls.ProducePack(recipe, packaging));
            }
        }

        private static long Required(ChemFinisherRecipe recipe, PackagingRecipe packaging) =>
            (long)recipe.requiredVolume * packaging.Count;

        private static string PackName(ChemFinisherRecipe recipe, PackagingRecipe packaging) =>
            ModEntry.Text($"{recipe.displayName}（整包 ×{packaging.Count}）",
                $"{recipe.displayName} (Pack of {packaging.Count})");

        private static string PackStatus(GameItem source, bool requiresDry, long volume)
        {
            if (source == null) return InsufficientStatusKey;
            if (requiresDry && WaterHelper.IsWet(source)) return "mech_chem_finisher_status_wet_ingredient";
            return WaterHelper.GetTotalVolume(source) >= volume ? ReadyStatusKey : InsufficientStatusKey;
        }

        private static void AddWorkshopOptions(ChemFinisherUIManager __instance, GameItem chemFinisherMachine)
        {
            if (chemFinisherMachine.contentWindow == null ||
                !Windows.TryGetValue(chemFinisherMachine.contentWindow, out _)) return;
            foreach (var recipe in WorkshopRecipes()) AddOption(__instance, recipe);
        }

        internal static void UpdatePackOptions(bool _)
        {
            var ui = ChemFinisherUIManager.Instance;
            if (harmony == null) return;
            foreach (var reference in Machines)
                if (reference.TryGetTarget(out var controls)) controls.RefreshIfOpen();
            if (ui != null && ui.LayoutGroup != null && ui.UIPanel.activeSelf && ui.currentItem != null)
            {
                RemoveWorkshopOptions(ui);
                AddWorkshopOptions(ui, ui.currentItem);
            }
        }

        private static void RemoveWorkshopOptions(ChemFinisherUIManager ui)
        {
            foreach (var row in ui.LayoutGroup.GetComponentsInChildren<ChemFinishElement>(true))
            {
                if (!IsWorkshopOption(row.identifier)) continue;
                row.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(row.gameObject);
            }
        }

        private static void AddOption(ChemFinisherUIManager ui, WorkshopRecipe recipe)
        {
            var row = UnityEngine.Object.Instantiate(ui.ChemFinishElementPrefab, ui.LayoutGroup.transform)
                .GetComponent<ChemFinishElement>();
            row.identifier = recipe.Id;
            row.displayTMP.text = recipe.Name;
            row.volumeTMP.text = LocHelper.GetLocalizedMechanic("mech_chem_required_volume", (recipe.Volume / 1000d).ToString("F2"));
            row.dryTMP.text = recipe.RequiresDry ? LocHelper.GetLocalizedMechanic("mech_chem_no_wet") : "";
        }

        private static bool SelectWorkshopRecipe(ChemFinisherUIManager __instance, string identifier)
        {
            if (!IsWorkshopOption(identifier)) return true;
            var machine = __instance.currentItem;
            if (machine?.contentWindow != null && Windows.TryGetValue(machine.contentWindow, out var controls) &&
                WorkshopRecipes(identifier).FirstOrDefault() is WorkshopRecipe recipe)
            {
                machine.ModifyTag(WorkshopSelection, tag => tag.Enable().SetString(recipe.Id));
                controls.LoadSelection();
            }
            return false;
        }

        private sealed class WorkshopRecipe
        {
            internal readonly string Id;
            internal readonly string Name;
            internal readonly long Volume;
            internal readonly bool RequiresDry;
            internal readonly Func<GameItem, string> Status;
            internal readonly Action<Controls> Produce;

            internal WorkshopRecipe(string id, string name, long volume, bool requiresDry,
                Func<GameItem, string> status, Action<Controls> produce)
            {
                Id = id;
                Name = name;
                Volume = volume;
                RequiresDry = requiresDry;
                Status = status;
                Produce = produce;
            }
        }

        private sealed class Controls
        {
            private readonly GameItem machine;
            private readonly PixelWindow window;
            private readonly MachineryPanelRow row;
            private readonly GameSlotInventory input;
            private readonly GameGridInventory output;
            private readonly MachineryButton button;
            private readonly MachineryText target;
            private readonly MachineryText status;
            private readonly MachineryPanel panel;
            private readonly Func<GameItem, GameInventory, bool> originalFilter;
            private readonly Func<GameItem, GameInventory, bool> workshopFilter;
            private WorkshopRecipe selectedRecipe;
            private Coroutine refreshRoutine;
            private bool producing;
            private GameItem pendingOutput;

            internal Controls(GameItem machine, MachineryPanelRow row, GameSlotInventory input, GameGridInventory output)
            {
                this.machine = machine;
                window = machine.contentWindow;
                this.row = row;
                this.input = input;
                this.output = output;
                target = new MachineryText(LocHelper.GetLocalizedMechanic("mech_chem_finisher_no_target"),
                    6, HorizontalAlignmentOptions.Center, uppercase: false);
                status = new MachineryText(StatusText(NoTargetStatusKey),
                    6, HorizontalAlignmentOptions.Center, uppercase: false);
                button = new MachineryButton(ModEntry.Text("工坊制作", "Workshop Craft"));
                button.SetCallback(Produce);
                button.Disable();
                panel = MachineHelper.Panel(ModEntry.Text("工坊配方", "Workshop Recipe"),
                    MachineryStack.Vertical(target, status, button), ModEntry.Id + "_chem_finisher");
                row.Add(panel);
                window.openCallback += OnOpen;

                originalFilter = output.mayInventoryAddItemFunc;
                workshopFilter = (item, inventory) =>
                    (originalFilter?.Invoke(item, inventory) ?? true) ||
                    (ReferenceEquals(item, pendingOutput) && GeneralHelper.IsItemOwned(machine, item));
                output.mayInventoryAddItemFunc = workshopFilter;
            }

            internal void Detach()
            {
                Windows.Remove(window);
                window.openCallback -= OnOpen;
                if (output.mayInventoryAddItemFunc == workshopFilter)
                    output.mayInventoryAddItemFunc = originalFilter;
                if (panel.handler == null) return;
                StopRefresh();
                row.Detach(panel);
                UnityEngine.Object.Destroy(panel.handler.gameObject);
            }

            internal void MigrateSelection()
            {
                if (window.handler == null) return;
                bool legacyPack = machine.IsTag(LegacyPackMode);
                bool legacyCoffee = machine.IsTag(LegacyCoffeeMode);
                if (!legacyPack && !legacyCoffee) return;

                string packedId = legacyPack ? machine.GetTagReadonly(LegacyPackMode).GetString() : null;
                if (!machine.IsTag(WorkshopSelection))
                {
                    string id = legacyCoffee ? CoffeeOption :
                        string.IsNullOrEmpty(packedId) ? null : PackOption + packedId;
                    if (id != null)
                        machine.ModifyTag(WorkshopSelection, tag => tag.Enable().SetString(id), skipValidate: true);
                }

                // Old pack selections used the same ID for the native single-item recipe.
                const string vanillaSelection = MachineChemFinisher.SELECTED_CHEM_ID_TAG;
                if (packedId != null && machine.IsTag(vanillaSelection) &&
                    machine.GetTagReadonly(vanillaSelection).GetString() == packedId)
                    machine.DisableTag(vanillaSelection, skipValidate: true);
                machine.DisableTag(LegacyPackMode, skipValidate: true);
                machine.DisableTag(LegacyCoffeeMode, skipValidate: true);
                machine.ValidateShapeState();
            }

            private void OnOpen()
            {
                MigrateSelection();
                LoadSelection();
                window.FixBounds();
                StopRefresh();
                if (panel.handler.gameObject.activeInHierarchy)
                    refreshRoutine = panel.handler.StartCoroutine(RefreshWhileOpen());
            }

            private void StopRefresh()
            {
                if (refreshRoutine == null) return;
                panel.handler.StopCoroutine(refreshRoutine);
                refreshRoutine = null;
            }

            private IEnumerator RefreshWhileOpen()
            {
                var delay = new WaitForSecondsRealtime(1f);
                while (ModEntry.Enabled && panel.handler.gameObject.activeInHierarchy)
                {
                    yield return delay;
                    Refresh();
                }
            }

            internal void RefreshIfOpen()
            {
                if (panel.handler != null && panel.handler.gameObject.activeInHierarchy) LoadSelection();
            }

            internal void LoadSelection()
            {
                string id = machine.IsTag(WorkshopSelection) ? machine.GetTagReadonly(WorkshopSelection).GetString() : null;
                selectedRecipe = IsWorkshopOption(id) ? WorkshopRecipes(id).FirstOrDefault() : null;
                string name = selectedRecipe?.Name ?? LocHelper.GetLocalizedMechanic("mech_chem_finisher_no_target");
                if (target.GetText() != name) target.SetText(name);
                button.SetDisabled(selectedRecipe == null);
                Refresh();
            }

            private void Refresh()
            {
                string currentStatus = StatusText(selectedRecipe?.Status(input.childItem) ?? NoTargetStatusKey);
                if (status.GetText() != currentStatus) status.SetText(currentStatus);
            }

            private static string StatusText(string key) =>
                LocHelper.GetLocalizedMechanic("mech_turbo_booster_status", LocHelper.GetLocalizedMechanic(key));

            private void Produce()
            {
                selectedRecipe?.Produce(this);
                Refresh();
            }

            internal void ProduceCoffee()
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

            internal void ProducePack(ChemFinisherRecipe recipe, PackagingRecipe packaging)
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
