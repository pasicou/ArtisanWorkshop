using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using TMPro;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static class PackedChemFinisher
    {
        private const string PatchId = ModEntry.Id + ".packed_chem_finisher";
        private const string RecipeWindowId = ModEntry.Id + "_chem_finisher_recipes";
        private const string WorkshopSelection = ModEntry.Id + "_chem_finisher_recipe";
        private const string RecipePrefix = ModEntry.Id + ":";
        private const string PackOption = RecipePrefix + "pack:";
        private const string CoffeeOption = RecipePrefix + "coffee";
        private const string LethalZyanideSingleOption = RecipePrefix + "lethal_zyanide_pill";
        private const string LethalZyanidePackOption = PackOption + "lethal_zyanide_pill";
        private const string ZyanideItemId = "zyanide_pill";
        private const string ZyanideLiquidId = "zyanide";
        private const int LethalZyanideVolume = 1100;
        private const long LethalZyanideUnitValue = 61L;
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
                WorkshopDiagnostics.Record("workshop chem finisher controls unavailable: missing native input or output");
                return;
            }
            if (Windows.TryGetValue(__result.contentWindow, out _)) return;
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

            if ((selectedId == null || selectedId == LethalZyanideSingleOption) && DirectoryMaster.Has<GameItem>(ZyanideItemId))
                yield return new WorkshopRecipe(LethalZyanideSingleOption, LethalZyanideName(), LethalZyanideVolume, true,
                    source => PackStatus(source, true, LethalZyanideVolume),
                    controls => controls.ProduceLethalZyanideSingle());

            if (!Options.PackedChemRecipes || (selectedId != null &&
                !selectedId.StartsWith(PackOption, StringComparison.Ordinal))) yield break;

            if (selectedId == null || selectedId == LethalZyanidePackOption)
            {
                var zyanidePack = FindPackaging(ZyanideItemId);
                if (zyanidePack != null)
                {
                    var lethalRecipe = CreateLethalZyanideRecipe();
                    long lethalPackVolume = Required(lethalRecipe, zyanidePack);
                    yield return new WorkshopRecipe(LethalZyanidePackOption,
                        PackName(lethalRecipe, zyanidePack), lethalPackVolume, true,
                        source => PackStatus(source, true, lethalPackVolume),
                        controls => controls.ProducePack(lethalRecipe, zyanidePack, ApplyLethalZyanideSpec));
                }
            }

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

        private static string LethalZyanideName() =>
            LocHelper.GetLocalizedItem("item_zyanide_pill_name") + Loc.Get("ui_lethal_suffix", "（致命）", " (Lethal)");

        private static ChemFinisherRecipe CreateLethalZyanideRecipe() => new ChemFinisherRecipe
        {
            identifier = ZyanideItemId,
            displayName = LethalZyanideName(),
            requiredVolume = LethalZyanideVolume,
            isRequireDry = true,
            activeIngredientId = ZyanideLiquidId
        };

        private static void ApplyLethalZyanideSpec(GameItem pill)
        {
            if (pill == null) return;
            string suffix = Loc.Get("ui_lethal_suffix", "（致命）", " (Lethal)");
            if (!string.IsNullOrEmpty(pill.name) && !pill.name.EndsWith(suffix, StringComparison.Ordinal))
                pill.name += suffix;
            pill.unitValue = LethalZyanideUnitValue;
        }

        private static long Required(ChemFinisherRecipe recipe, PackagingRecipe packaging) =>
            (long)recipe.requiredVolume * packaging.Count;

        private static string PackName(ChemFinisherRecipe recipe, PackagingRecipe packaging) =>
            Loc.Format("ui_chem_pack_recipe_name", "{0}（整包 ×{1}）", "{0} (Pack of {1})",
                recipe.displayName, packaging.Count);

        private static string PackStatus(GameItem source, bool requiresDry, long volume)
        {
            if (source == null) return InsufficientStatusKey;
            if (requiresDry && WaterHelper.IsWet(source)) return "mech_chem_finisher_status_wet_ingredient";
            return WaterHelper.GetTotalVolume(source) >= volume ? ReadyStatusKey : InsufficientStatusKey;
        }

        internal static void UpdatePackOptions(bool _)
        {
            if (harmony == null) return;
            foreach (var reference in Machines)
                if (reference.TryGetTarget(out var controls)) controls.RefreshPackOptions();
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
            private CustomUIWindow recipeWindow;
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
                button = new MachineryButton(Loc.Get("ui_workshop_craft", "工坊制作", "Workshop Craft"));
                button.SetCallback(Produce);
                button.Disable();
                var chooseRecipe = new MachineryButton(Loc.Get("ui_choose_workshop_recipe", "选择配方", "Choose Recipe"));
                chooseRecipe.SetCallback(OpenRecipes);
                panel = MachineHelper.Panel(Loc.Get("ui_workshop_recipe", "工坊配方", "Workshop Recipe"),
                    MachineryStack.Vertical(target, status, chooseRecipe, button), ModEntry.Id + "_chem_finisher");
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
                recipeWindow?.Close();
                StopRefresh();
                if (output.mayInventoryAddItemFunc == workshopFilter)
                    output.mayInventoryAddItemFunc = originalFilter;
                if (panel.handler == null) return;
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
                if (IsPanelOpen())
                    refreshRoutine = ModHelper.StartCoroutine(ModEntry.Id, RefreshWhileOpen());
            }

            private void StopRefresh()
            {
                if (refreshRoutine == null) return;
                ModHelper.StopCoroutine(ModEntry.Id, refreshRoutine);
                refreshRoutine = null;
            }

            private IEnumerator RefreshWhileOpen()
            {
                var delay = new WaitForSecondsRealtime(1f);
                try
                {
                    while (ModEntry.Enabled && IsPanelOpen())
                    {
                        yield return delay;
                        if (!ModEntry.Enabled || !IsPanelOpen()) yield break;
                        Refresh();
                    }
                }
                finally
                {
                    refreshRoutine = null;
                    if (!IsPanelOpen()) recipeWindow?.Close();
                }
            }

            private bool IsPanelOpen() => panel.handler != null && panel.handler.gameObject.activeInHierarchy;

            internal void RefreshPackOptions()
            {
                if (!IsPanelOpen())
                {
                    recipeWindow?.Close();
                    return;
                }
                LoadSelection();
                if (recipeWindow?.IsVisible == true) OpenRecipes();
            }

            private void OpenRecipes()
            {
                if (!ModEntry.Enabled || !IsPanelOpen() || CustomUIManager.Instance == null) return;
                var builder = CustomUIManager.Instance.CreateWindow(RecipeWindowId,
                        Loc.Get("ui_workshop_recipe", "工坊配方", "Workshop Recipe"))
                    .SetSize(460f, 440f).SetCloseOnEscape();

                var recipes = WorkshopRecipes().ToList();
                if (recipes.Count == 0)
                {
                    builder.AddLabel(Loc.Get("ui_workshop_no_recipes", "当前没有可用的工坊配方。",
                        "No Workshop recipes are available."));
                }
                else
                {
                    builder.BeginScrollFlexible();
                    foreach (var recipe in recipes)
                    {
                        builder.AddButton(recipe.Name, () => SelectRecipe(recipe.Id));
                        string volume = LocHelper.GetLocalizedMechanic("mech_chem_required_volume",
                            (recipe.Volume / 1000d).ToString("F2"));
                        builder.AddLabel(recipe.RequiresDry
                            ? volume + " · " + LocHelper.GetLocalizedMechanic("mech_chem_no_wet")
                            : volume);
                    }
                    builder.End();
                }
                recipeWindow = builder.OnClose(() => recipeWindow = null).Show();
            }

            private void SelectRecipe(string id)
            {
                recipeWindow?.Close();
                if (!ModEntry.Enabled || !IsPanelOpen() || !WorkshopRecipes(id).Any()) return;
                machine.ModifyTag(WorkshopSelection, tag => tag.Enable().SetString(id));
                LoadSelection();
                WorkshopDiagnostics.Record("workshop chem finisher selected " + WorkshopDiagnostics.SafeToken(id));
            }

            private void LoadSelection()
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
                if (selectedRecipe == null) return;
                WorkshopDiagnostics.Record("workshop chem finisher craft requested " +
                    WorkshopDiagnostics.SafeToken(selectedRecipe.Id));
                selectedRecipe.Produce(this);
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
                    WorkshopDiagnostics.Record("workshop chem finisher produced coffee");
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(source);
                }
                finally
                {
                    producing = false;
                    if (!committed) product?.Destroy();
                }
            }

            internal void ProduceLethalZyanideSingle()
            {
                var source = input.childItem;
                if (producing || SaveManager.IsDecoding || source == null ||
                    !GeneralHelper.IsItemEffectivelyOwned(machine) || WaterHelper.IsWet(source)) return;

                var recipe = CreateLethalZyanideRecipe();
                int[] originalParts = WaterHelper.GetLiquidParts(source);
                int activeIndex = ResolveActiveIngredientIndex(recipe);
                if (!TryPlanPackBatch(originalParts, LethalZyanideVolume, 1, activeIndex, out var plan) ||
                    plan.Groups.Count == 0) return;

                GameItem product = null;
                bool committed = false;
                producing = true;
                try
                {
                    product = DirectoryMaster.Item(ZyanideItemId);
                    if (product == null) return;
                    WriteParts(product, plan.Groups[0].Ingredients);
                    MachineChemFinisher.IntroduceImpurity(product, MachineChemFinisher.GetLoss(machine));
                    ChemicalProductHelper.GradeProduct(product);
                    ApplyLethalZyanideSpec(product);

                    SlotMarker slot = output.TryFindOneValidInventorySlot(product);
                    if (slot == null || slot.inventory != output || slot.targetItem != null ||
                        slot.numTransfer < product.unitCount || slot.TryAcceptOnce(product.unitCount) != product.unitCount) return;

                    try
                    {
                        WriteParts(source, plan.Remaining);
                    }
                    catch
                    {
                        WriteParts(source, originalParts);
                        throw;
                    }
                    committed = true;
                    WorkshopDiagnostics.Record("workshop chem finisher produced lethal zyanide pill");
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(source);
                    AchievementTracker.Instance.CheckLabPure(product);
                }
                finally
                {
                    producing = false;
                    if (!committed) product?.Destroy();
                }
            }

            internal void ProducePack(ChemFinisherRecipe recipe, PackagingRecipe packaging, Action<GameItem> customize = null)
            {
                var source = input.childItem;
                if (producing || SaveManager.IsDecoding || source == null ||
                    !GeneralHelper.IsItemEffectivelyOwned(machine) ||
                    (recipe.isRequireDry && WaterHelper.IsWet(source))) return;

                int[] originalParts = WaterHelper.GetLiquidParts(source);
                int activeIndex = ResolveActiveIngredientIndex(recipe);
                if (!TryPlanPackBatch(originalParts, recipe.requiredVolume, packaging.Count, activeIndex, out var plan)) return;

                bool useSealed = Options.SealedPacks && packaging.SupportsSealed &&
                    DirectoryMaster.Has<GameItem>(packaging.SealedOutputId);
                long started = Stopwatch.GetTimestamp();
                var products = new List<GameItem>(useSealed ? plan.Groups.Count : packaging.Count);
                GameItem pack = null;
                bool committed = false;
                producing = true;
                try
                {
                    pack = useSealed ? packaging.CreateSealedForProduction() : DirectoryMaster.Item(packaging.OutputId);
                    if (pack == null) return;
                    pendingOutput = pack;
                    SlotMarker slot = output.TryFindOneValidInventorySlot(pack);
                    if (slot == null || slot.inventory != output || slot.targetItem != null ||
                        slot.numTransfer < pack.unitCount) return;

                    int loss = MachineChemFinisher.GetLoss(machine);
                    if (useSealed)
                    {
                        var payload = new SealedPacks.SealedPayload();
                        var mergeIndex = new Dictionary<string, int>(StringComparer.Ordinal);
                        foreach (BatchGroup group in plan.Groups)
                        {
                            GameItem sample = DirectoryMaster.Item(recipe.identifier);
                            if (sample == null) return;
                            products.Add(sample);
                            WriteParts(sample, group.Ingredients);
                            MachineChemFinisher.IntroduceImpurity(sample, loss);
                            ChemicalProductHelper.GradeProduct(sample);
                            customize?.Invoke(sample);
                            var entry = SealedPacks.CaptureEntry(sample, group.Count);
                            SealedPacks.AddOrMergeEntry(payload, mergeIndex, entry);
                        }
                        SealedPacks.WritePayload(pack, payload);
                    }
                    else
                    {
                        foreach (BatchGroup group in plan.Groups)
                        {
                            Portion portion = null;
                            for (int i = 0; i < group.Count; i++)
                            {
                                GameItem product = DirectoryMaster.Item(recipe.identifier);
                                if (product == null) return;
                                products.Add(product);
                                if (portion == null)
                                {
                                    WriteParts(product, group.Ingredients);
                                    MachineChemFinisher.IntroduceImpurity(product, loss);
                                    ChemicalProductHelper.GradeProduct(product);
                                    portion = new Portion(group.Ingredients, product);
                                }
                                else
                                {
                                    portion.Apply(product);
                                }
                                customize?.Invoke(product);
                                if (!PackagingMachine.TryMoveWholeItem(pack, product)) return;
                            }
                        }
                    }

                    if (slot.TryAcceptOnce(pack.unitCount) != pack.unitCount) return;
                    try
                    {
                        WriteParts(source, plan.Remaining);
                    }
                    catch
                    {
                        WriteParts(source, originalParts);
                        throw;
                    }
                    committed = true;
                    if (!useSealed) DoubleClickUnpack.MarkIfEnabled(pack);
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(source);
                    foreach (var product in products) AchievementTracker.Instance.CheckLabPure(product);

                    string mode = useSealed ? "sealed" : (Options.DoubleClickUnpack ? "doubleClick" : "open");
                    WorkshopDiagnostics.Record($"chem pack id={recipe.identifier} mode={mode} contents={packaging.Count}");
                    double craftMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
                    Debug.Log(FormattableString.Invariant(
                        $"[ArtisanWorkshop] ChemPack id={recipe.identifier} mode={mode} count={packaging.Count} groups={plan.Groups.Count} craftMs={craftMs:F2} frameMs={Time.unscaledDeltaTime * 1000f:F2}"));
                }
                finally
                {
                    pendingOutput = null;
                    producing = false;
                    if (useSealed)
                    {
                        // Temporary grading samples are never placed in inventory and are always destroyed.
                        foreach (var sample in products) sample?.Destroy();
                        if (!committed) pack?.Destroy();
                    }
                    else if (!committed)
                    {
                        foreach (var product in products) product.Destroy();
                        pack?.Destroy();
                    }
                }
            }
        }

        internal static int ResolveActiveIngredientIndex(ChemFinisherRecipe recipe)
        {
            if (recipe != null && !string.IsNullOrEmpty(recipe.activeIngredientId))
            {
                for (int i = 0; i < Liquid.Liquids.Count; i++)
                    if (Liquid.Liquids[i].identifier == recipe.activeIngredientId) return i;
            }
            return -1;
        }

        internal static bool TryPlanPackBatch(int[] sourceParts, int unitDose, int count, int activeIndex, out BatchPlan plan)
        {
            plan = null;
            if (sourceParts == null || unitDose <= 0 || count <= 0) return false;
            long totalRequired = (long)unitDose * count;
            if (totalRequired <= 0 || totalRequired > int.MaxValue) return false;

            long available = 0;
            for (int i = 0; i < sourceParts.Length; i++)
                if (sourceParts[i] > 0) available += sourceParts[i];
            if (available < totalRequired) return false;

            // Single proportional split for the whole pack, then one-time remainder writeback on commit.
            int[] batchParts = WaterHelper.SplitProportionally(sourceParts, (int)totalRequired);
            long batchTotal = 0;
            for (int i = 0; i < batchParts.Length; i++) batchTotal += batchParts[i];
            if (batchTotal != totalRequired) return false;

            int[] remaining = new int[sourceParts.Length];
            for (int i = 0; i < sourceParts.Length; i++)
                remaining[i] = Math.Max(0, sourceParts[i] - batchParts[i]);

            var groups = DistributeBatch(batchParts, unitDose, count, activeIndex);
            plan = new BatchPlan(remaining, groups);
            return true;
        }

        internal static List<BatchGroup> DistributeBatch(int[] batchParts, int unitDose, int count, int activeIndex)
        {
            int liquidCount = batchParts.Length;
            var pieces = new int[count][];
            var capacity = new int[count];
            for (int p = 0; p < count; p++)
            {
                pieces[p] = new int[liquidCount];
                capacity[p] = unitDose;
            }

            // First evenly divide each impurity across all pieces.
            for (int k = 0; k < liquidCount; k++)
            {
                if (k == activeIndex || batchParts[k] <= 0) continue;
                int baseShare = batchParts[k] / count;
                if (baseShare <= 0) continue;
                for (int p = 0; p < count; p++)
                {
                    pieces[p][k] = baseShare;
                    capacity[p] -= baseShare;
                }
            }

            // Concentrate impurity remainders into the last piece first, spilling backward if full.
            for (int k = 0; k < liquidCount; k++)
            {
                if (k == activeIndex || batchParts[k] <= 0) continue;
                int remainder = batchParts[k] % count;
                for (int p = count - 1; p >= 0 && remainder > 0; p--)
                {
                    if (capacity[p] <= 0) continue;
                    int take = Math.Min(remainder, capacity[p]);
                    pieces[p][k] += take;
                    capacity[p] -= take;
                    remainder -= take;
                }
            }

            // Fill remaining dose capacity with the active ingredient so every piece has exact unitDose.
            if (activeIndex >= 0 && activeIndex < liquidCount)
            {
                for (int p = 0; p < count; p++)
                {
                    pieces[p][activeIndex] = capacity[p];
                    capacity[p] = 0;
                }
            }

            // Merge identical compositions while preserving front-to-back order.
            var groups = new List<BatchGroup>();
            for (int p = 0; p < count; p++)
            {
                int[] current = pieces[p];
                if (groups.Count > 0 && groups[groups.Count - 1].Ingredients.SequenceEqual(current))
                {
                    groups[groups.Count - 1].Count++;
                }
                else
                {
                    groups.Add(new BatchGroup(current, 1));
                }
            }
            return groups;
        }

        internal sealed class BatchPlan
        {
            internal readonly int[] Remaining;
            internal readonly List<BatchGroup> Groups;

            internal BatchPlan(int[] remaining, List<BatchGroup> groups)
            {
                Remaining = remaining;
                Groups = groups;
            }
        }

        internal sealed class BatchGroup
        {
            internal readonly int[] Ingredients;
            internal int Count;

            internal BatchGroup(int[] ingredients, int count)
            {
                Ingredients = ingredients;
                Count = count;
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
