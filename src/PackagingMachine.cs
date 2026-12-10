using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        internal const string Id = "artisan_workshop_packaging_machine";
        private const string AutoPackTag = ModEntry.Id + "_auto_pack";
        private const string SameSpecTag = ModEntry.Id + "_same_spec_pack";
        private const string FullPackTag = ModEntry.Id + "_full_pack";
        private const long Price = 150;
        private const string BlockPackagedInputTag = ModEntry.Id + "_block_packaged_input";
        private const int InventoryColumns = 18;
        private const int InventoryRows = 10;
        private const int MaxHopperPullRounds = 32;
        private const double NightSolverBudgetMs = 50.0;
        private static readonly ConditionalWeakTable<GameItem, GameSlotInventory> ManualSlots =
            new ConditionalWeakTable<GameItem, GameSlotInventory>();
        private static readonly ConditionalWeakTable<PixelWindow, MachineryRadioButton> SealedPackToggles =
            new ConditionalWeakTable<PixelWindow, MachineryRadioButton>();
        private static GameItem suppressedValidateMachine;

        private readonly GameGridInventory input;
        private readonly GameGridInventory output;
        private readonly GameSlotInventory manual;
        private readonly MachineryPanel powerPanel;
        private readonly MachineryRadioButton autoPackToggle;
        private readonly GameItem machine;
        private GameItem pendingOutput;
        private int packingGeneration = -1;
        private int inputRevision;
        private bool autoPackScheduled;
        private bool syncPacking;

        private struct TransferTiming
        {
            internal long CreateTicks;
            internal long CheckTicks;
            internal long MoveTicks;
            internal long OutputTicks;
            internal long DestroyTicks;
            internal int FixedTemplates;
        }

        private struct BatchEntry
        {
            internal readonly GameItem Item;
            internal readonly GameInventory OriginalParent;
            internal readonly GameItem SourceContainer;
            internal readonly GridShape PlannedShape;
            internal readonly GridShape OriginalShape;

            internal BatchEntry(GameItem item, GameInventory originalParent, GameItem sourceContainer, GridShape plannedShape = null)
            {
                Item = item;
                OriginalParent = originalParent;
                SourceContainer = sourceContainer;
                PlannedShape = plannedShape;
                OriginalShape = plannedShape == null ? null : item.modifiedShape.Clone();
            }

            internal BatchEntry At(GridPacking.Placement placement) =>
                new BatchEntry(Item, OriginalParent, SourceContainer, new GridShapeBuilder(Item.modifiedShape)
                    .SetTransform(placement.X, placement.Y, placement.Flipped, placement.Orientation));
        }

        private sealed class ShapeGroup
        {
            internal readonly string Key;
            internal readonly GridShape Shape;
            internal readonly int Area;
            internal readonly List<GameItem> Items = new List<GameItem>();

            internal readonly (string Id, string Atlas, string Sprite) Spec;

            internal ShapeGroup(string key, GridShape shape, int area, (string Id, string Atlas, string Sprite) spec)
            {
                Key = key;
                Shape = shape;
                Area = area;
                Spec = spec;
            }
        }

        private sealed class GridStock
        {
            private readonly ShapeGroup[] groups;
            private readonly bool sealedPack;
            private readonly bool sameSpec;
            internal readonly int[] Available;
            internal readonly GridPackingTemplates.Selection Templates;
            internal readonly GridPacking Solver;

            internal GridStock(PackagingRecipe recipe, GameInventory input, List<GameItem> candidates,
                bool sealedPack, bool sameSpec)
            {
                this.sealedPack = sealedPack;
                this.sameSpec = sameSpec;
                var grouped = new Dictionary<(string Key, (string Id, string Atlas, string Sprite) Spec), ShapeGroup>();
                foreach (GameItem item in candidates)
                {
                    if (item.parentInventory != input || (sealedPack ? !CanSeal(recipe, item, input) : !IsPackableItem(recipe, item)))
                        continue;
                    GridShape shape = item.modifiedShape;
                    if (shape == null || shape.GetOutsideBounds() != 0 ||
                        ((shape.width > recipe.Width || shape.height > recipe.Height) &&
                         (shape.height > recipe.Width || shape.width > recipe.Height))) continue;
                    string key = GridPacking.ShapeKey(shape);
                    var spec = sameSpec ? GetSpec(item) : default;
                    if (sameSpec && (string.IsNullOrEmpty(spec.Atlas) || string.IsNullOrEmpty(spec.Sprite))) continue;
                    if (!grouped.TryGetValue((key, spec), out ShapeGroup group))
                    {
                        int area = GridPacking.GetArea(shape);
                        if (area == 0) continue;
                        group = new ShapeGroup(key, shape, area, spec);
                        grouped.Add((key, spec), group);
                    }
                    group.Items.Add(item);
                }

                groups = grouped.Values.OrderByDescending(group => group.Area)
                    .ThenBy(group => group.Key, StringComparer.Ordinal).ToArray();
                Available = groups.Select(group => group.Items.Count).ToArray();
                if (!sameSpec && groups.Length != 0)
                {
                    string[] keys = groups.Select(group => group.Key).ToArray();
                    Templates = GridPackingTemplates.Bind(recipe.Width, recipe.Height, keys);
                    if (Templates == null)
                        Solver = recipe.GetGridPacking(keys, groups.Select(group => group.Shape).ToArray(),
                            groups.Select(group => group.Area).ToArray());
                }
            }

            private static (string Id, string Atlas, string Sprite) GetSpec(GameItem item) =>
                (item.identifier, item.spriteAtlasPath, item.spritePath);

            internal IEnumerable<GridPacking.Placement[]> FindFull(PackagingRecipe recipe)
            {
                int capacity = recipe.Width * recipe.Height;
                for (int kind = 0; kind < groups.Length; kind++)
                {
                    ShapeGroup group = groups[kind];
                    int count = capacity / group.Area;
                    if (capacity % group.Area != 0 || Available[kind] < count) continue;

                    string[] keys = { group.Key };
                    int[] needed = { count };
                    var template = GridPackingTemplates.Bind(recipe.Width, recipe.Height, keys);
                    GridPacking.Placement[] layout;
                    if (template != null)
                    {
                        layout = template.FindBest(needed);
                    }
                    else
                    {
                        layout = null;
                        var solver = recipe.GetGridPacking(keys, new[] { group.Shape }, new[] { group.Area });
                        foreach (GridPacking.Placement[] step in solver.FindBest(needed, requireFull: true))
                        {
                            if (step != null)
                            {
                                layout = step;
                                break;
                            }
                            yield return null;
                        }
                    }
                    if (layout == null || layout.Length != count) continue;

                    var mapped = new GridPacking.Placement[layout.Length];
                    for (int i = 0; i < layout.Length; i++)
                    {
                        GridPacking.Placement placement = layout[i];
                        mapped[i] = new GridPacking.Placement(kind, placement.X, placement.Y,
                            placement.Orientation, placement.Flipped);
                    }
                    yield return mapped;
                    yield break;
                }
            }

            internal List<BatchEntry> Plan(PackagingRecipe recipe, GameInventory input, GridPacking.Placement[] layout)
            {
                var counts = (int[])Available.Clone();
                var batch = new List<BatchEntry>(layout.Length);
                foreach (GridPacking.Placement placement in layout)
                {
                    ShapeGroup group = groups[placement.Kind];
                    GameItem item = group.Items[--counts[placement.Kind]];
                    if (item.parentInventory != input || !IsPackableItem(recipe, item) ||
                        (sameSpec && GetSpec(item) != group.Spec) ||
                        item.modifiedShape == null || GridPacking.ShapeKey(item.modifiedShape) != group.Key) return null;
                    var entry = new BatchEntry(item, input, null);
                    batch.Add(sealedPack ? entry : entry.At(placement));
                }
                return batch;
            }
        }

        private PackagingMachine()
        {
            hardcore = Options.HardcorePackingActive;
            int width = hardcore ? HardcoreStartingSize : InventoryColumns;
            int height = hardcore ? HardcoreStartingSize : InventoryRows;
            input = new GameGridInventory(width, height);
            output = new GameGridInventory(width, height);
            battery = new GameSlotInventory();
            manual = new GameSlotInventory();
            var button = new MachineryButton(Loc.Get("machine_btn_pack", "打包", "Pack"));
            autoPackToggle = new MachineryRadioButton(Loc.Get("machine_auto_pack", "自动打包", "Auto Pack"), false, OnAutoPackToggled)
                .SetDescription(Loc.Get("machine_auto_pack_desc",
                    "勾选后，投料区放入物品、成品区腾出空位\n或电池就绪时自动触发打包。",
                    "When checked, automatically packs when items enter Input,\nOutput frees space, or power is restored."));
            var sealedPackToggle = new MachineryRadioButton(Options.SealedPacksLabel(), Options.SealedPacks, Options.SetSealedPacks)
                .SetDescription(Options.SealedPacksTooltip());
            var sameSpecToggle = new MachineryRadioButton(
                Loc.Get("machine_same_spec_pack", "同规格填充", "Fill with Same Size"), false, OnSameSpecToggled)
                .SetDescription(Loc.Get("machine_same_spec_pack_desc",
                    "按格密封包装只补入同款同规格的内货。\n没有合适的半包时，按规格分别出新包。",
                    "Fill a grid-based sealed pack only\nwith matching items of the same size.\nIf none fits, make separate packs by size."));
            var fullPackToggle = new MachineryRadioButton(
                Loc.Get("machine_full_pack", "满包出货", "Full Pack Output"), false, OnFullPackToggled)
                .SetDescription(Loc.Get("machine_full_pack_desc",
                    "新包达到配方件数才出货。\n按格混装须排满至少九成，\n同规格密封包须排满全部格子。",
                    "New packs require the recipe count.\nMixed grid packs must fit at least 90% of cells;\nmatching sealed packs must fill every cell."));
            var blockPackagedInputToggle = new MachineryRadioButton(
                Loc.Get("machine_block_packaged_input", "禁止包装投料", "Block Packaged Input"), false, OnBlockPackagedInputToggled)
                .SetDescription(Loc.Get("machine_block_packaged_input_desc",
                    "勾选后，投料区拒收普通包和密封包。\n需要回投合包时可关闭。",
                    "When checked, Input rejects regular and sealed packs.\nUncheck to feed packs back in for merging."));
            var controls = MachineryStack.Vertical(button, autoPackToggle, sealedPackToggle, sameSpecToggle,
                fullPackToggle, blockPackagedInputToggle)
                .SetAlign(MachineryStack.Align.Start);
            var inputPanel = MachineHelper.Panel(Loc.Get("machine_panel_input", "投料", "Input"), input, "storage");
            var controlPanel = MachineHelper.Panel(null, controls, "control");
            var outputPanel = MachineHelper.Panel(Loc.Get("machine_panel_output", "成品", "Output"), output, "output");
            powerPanel = MachineHelper.PowerPanel(battery);
            var changelogButton = new MachineryButton(PackagingChangeNotice.ChangelogLabel());
            var notePanel = MachineHelper.IconPanel(MachineryStyle.IconNote,
                new MachineryIntake(MachineryStack.Vertical(manual, changelogButton)), "note");
            var window = MachineHelper.CreateMachineryWindow(true, new[] { 0, 3, 1, 2, 4 },
                inputPanel, controlPanel, outputPanel, powerPanel, notePanel);
            SealedPackToggles.Add(window, sealedPackToggle);
            window.openCallback += () => sealedPackToggle.SetOn(Options.SealedPacks);
            window.openCallback += () => PackagingChangeNotice.Show(window);
            changelogButton.SetCallback(() => PackagingChangeNotice.Show(window, requested: true));
            machine = ItemDirectory.CreateEmptyItem().SetContentWindow(window);
            Machines.Add(machine, this);
            PackingInputs.Add(input, machine);
            machine.onItemTargetThisFunc += (source, _) => ApplyUpgradeMaterial(source);
            ModEntry.SetInventorySprite(machine, "packaging_machine");
            machine.name = Loc.Get("item_packaging_machine_name", "打包机", "Packaging Machine");
            machine.shortDescription = Description(hardcore);
            machine.unitValue = hardcore ? HardcorePrice : Price;
            machine.SetGameItemType("MACHINE");
            AudioHelper.InitMetalMachine(machine);
            machine.mayToggleSlotItemFunc = (item, _, __) => GeneralHelper.IsItemOwned(item);
            input.mayInventoryAddItemFunc = MayAddInputItem;
            input.onSlotAddItemEndFunc += (added, _, __) =>
            {
                inputRevision++;
                if (added != null && !HopperHelper.IsHopper(added)) ScheduleAutoPack();
            };
            input.onSlotRemoveItemEndFunc += (_, __, ___) => inputRevision++;
            input.onSlotChangeAmountItemFunc += (changed, _, __) =>
            {
                inputRevision++;
                if (changed != null && !HopperHelper.IsHopper(changed)) ScheduleAutoPack();
            };
            output.mayInventoryAddItemFunc = (item, _) =>
                item == pendingOutput || (GeneralHelper.IsItemOwned(machine, item) &&
                    (IsFilledSealedPack(item) || HopperHelper.IsIntake(item)));
            output.onSlotAddItemEndFunc += (added, _, __) =>
            {
                if (added != pendingOutput && IsFilledSealedPack(added)) ScheduleAutoPack();
            };
            output.onSlotRemoveItemEndFunc += (removed, _, __) =>
            {
                if (removed != null && !HopperHelper.IsHopper(removed)) ScheduleAutoPack();
            };
            manual.SetBackgroundFadeSprite("Items/items_tool", "postit");
            manual.mayInventoryAddItemFunc = (item, _) =>
                item != null && item.identifier == WorkshopGuide.Id && GeneralHelper.IsItemOwned(machine, item);
            ManualSlots.Add(machine, manual);
            machine.onLoaded += _ =>
            {
                SyncAutoPackToggle();
                sameSpecToggle.SetOn(IsSameSpecEnabled(), notify: false);
                fullPackToggle.SetOn(IsFullPackEnabled(), notify: false);
                blockPackagedInputToggle.SetOn(IsPackagedInputBlocked(), notify: false);
            };
            machine.onCycleEndLateSlotItemFunc += (item, _, __) =>
            {
                if (ReferenceEquals(item, machine))
                    PackSynchronouslyForNight(maxWindow: 2);
            };

            button.SetCallback(Pack);
            if (hardcore)
            {
                ConfigureHardcore(button);
            }
            else
            {
                powerPanel.SetHidden(true);
                battery.mayInventoryAddItemFunc = (_, _) => false;
                battery.onSlotRemoveItemEndFunc += (_, __, ___) =>
                {
                    if (!Options.HardcorePackingActive) powerPanel.SetHidden(battery.childItem == null);
                };
                machine.onLoaded += _ =>
                {
                    if (!Options.HardcorePackingActive) powerPanel.SetHidden(battery.childItem == null);
                };
            }
        }

        internal static void SyncVisibleSealedPackToggles(bool on)
        {
            var visibleWindows = WindowsHandler.current?.visibleWindows;
            if (visibleWindows == null) return;
            foreach (var window in visibleWindows)
            {
                if (SealedPackToggles.TryGetValue(window, out var toggle))
                    toggle.SetOn(on);
            }
        }

        private bool IsAutoPackEnabled() =>
            machine != null && machine.IsTag(AutoPackTag) && machine.GetTagReadonly(AutoPackTag).GetBool();

        private void SyncAutoPackToggle()
        {
            if (autoPackToggle == null || machine == null) return;
            autoPackToggle.SetOn(IsAutoPackEnabled(), notify: false);
        }

        private void OnAutoPackToggled(bool on)
        {
            if (machine == null || SaveManager.IsDecoding) return;
            machine.ModifyTag(AutoPackTag, state => state.Enable().SetBool(on));
            if (on) ScheduleAutoPack();
        }

        private bool IsSameSpecEnabled() =>
            machine.IsTag(SameSpecTag) && machine.GetTagReadonly(SameSpecTag).GetBool();

        private void OnSameSpecToggled(bool on)
        {
            if (SaveManager.IsDecoding) return;
            machine.ModifyTag(SameSpecTag, state => state.Enable().SetBool(on));
            inputRevision++;
            ScheduleAutoPack();
        }

        private bool IsFullPackEnabled() =>
            machine.IsTag(FullPackTag) && machine.GetTagReadonly(FullPackTag).GetBool();

        private void OnFullPackToggled(bool on)
        {
            if (SaveManager.IsDecoding) return;
            machine.ModifyTag(FullPackTag, state => state.Enable().SetBool(on));
            inputRevision++;
            ScheduleAutoPack();
        }

        private bool IsPackagedInputBlocked() =>
            machine.IsTag(BlockPackagedInputTag) && machine.GetTagReadonly(BlockPackagedInputTag).GetBool();

        private void OnBlockPackagedInputToggled(bool on)
        {
            if (SaveManager.IsDecoding) return;
            machine.ModifyTag(BlockPackagedInputTag, state => state.Enable().SetBool(on));
        }

        internal static void InstallBatchDestroyGuard(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.ValidateShapeState), Type.EmptyTypes),
                prefix: new HarmonyMethod(typeof(PackagingMachine), nameof(SkipSuppressedMachineValidateShapeState)));
            patches.Patch(AccessTools.Method(typeof(GameItemElement), nameof(GameItemElement.ValidateSelect), new[] { typeof(bool) }),
                prefix: new HarmonyMethod(typeof(PackagingMachine), nameof(SkipSuppressedMachineValidateSelect)));
        }

        internal static bool SkipSuppressedMachineValidateShapeState(GameItem __instance) =>
            !ReferenceEquals(__instance, suppressedValidateMachine);

        private static bool SkipSuppressedMachineValidateSelect(GameItemElement __instance) =>
            !ReferenceEquals(__instance, suppressedValidateMachine);

        internal static void PackAllForNightEnd()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || SaveManager.IsDecoding) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem())
            {
                if (item != null && Machines.TryGetValue(item, out PackagingMachine instance))
                    instance.PackSynchronouslyForNight(maxWindow: 3);
            }
        }

        private void ScheduleAutoPack()
        {
            int generation = ModEntry.PackingGeneration;
            if (syncPacking || autoPackScheduled || !IsAutoPackEnabled() || !PlayerStore.HasInstance ||
                packingGeneration == generation || !CanPack(PlayerStore.Instance, generation))
                return;

            autoPackScheduled = true;
            if (ModHelper.StartCoroutine(ModEntry.Id, AutoPackNextFrame(PlayerStore.Instance, generation)) == null)
                autoPackScheduled = false;
        }

        private IEnumerator AutoPackNextFrame(PlayerStore store, int generation)
        {
            try
            {
                yield return null;
            }
            finally
            {
                autoPackScheduled = false;
            }
            if (CanPack(store, generation) && IsAutoPackEnabled())
                Pack();
        }

        internal static GameItem Create() => new PackagingMachine().machine;

        internal static bool TryGetManualSlot(GameItem item, out GameSlotInventory slot)
        {
            if (item != null && ManualSlots.TryGetValue(item, out slot)) return true;
            slot = null;
            return false;
        }

        internal static GameItem CreateWithGuide()
        {
            GameItem machine = DirectoryMaster.Item(Id);
            if (machine == null) return null;
            if (ManualSlots.TryGetValue(machine, out GameSlotInventory slot))
            {
                GameItem guide = WorkshopGuide.Create();
                if (guide != null && !TryMoveWholeItem(slot, guide))
                    guide.Destroy();
            }
            return machine;
        }

        private bool MayAddInputItem(GameItem item, GameInventory _)
        {
            if (item == null || !GeneralHelper.IsItemOwned(machine, item)) return false;
            if (IsPackagedInputBlocked() &&
                (SealedPacks.IsRegisteredSealedId(item.identifier) || ContainerHelper.IsStorablePackage(item)))
                return false;
            return IsRecipeInput(item) || IsFilledSealedPack(item) || HopperHelper.IsOutlet(item);
        }

        private static bool IsRecipeInput(GameItem item)
        {
            if (PackagingRecipe.TryFindForItem(item, out _)) return true;
            foreach (PackagingRecipe recipe in PackagingRecipe.SourceContainerRecipes(item?.identifier))
            {
                if (recipe.MatchesSourceContainer(item) && HasPackableContents(recipe, item)) return true;
            }
            return false;
        }

        private static bool HasPackableContents(PackagingRecipe recipe, GameItem container)
        {
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(container))
            {
                if (IsPackableItem(recipe, child)) return true;
            }
            return false;
        }

        private static bool IsPackableItem(PackagingRecipe recipe, GameItem item)
        {
            if (!recipe.Matches(item) || !GeneralHelper.IsItemOwned(item)) return false;
            if ((recipe.ConsumesInputs || recipe.UsesGridPacking) &&
                (item.unitCount != 1 || item.MaxNumRemove() < 1)) return false;
            return true;
        }

        private void Pack()
        {
            int generation = ModEntry.PackingGeneration;
            if (syncPacking || !PlayerStore.HasInstance || packingGeneration == generation ||
                !CanPack(PlayerStore.Instance, generation)) return;
            packingGeneration = generation;
            if (ModHelper.StartCoroutine(ModEntry.Id, PackBatches(PlayerStore.Instance, generation)) == null &&
                packingGeneration == generation) packingGeneration = -1;
        }

        private bool CanPack(PlayerStore store, int generation)
        {
            return ModEntry.Enabled && generation == ModEntry.PackingGeneration && !SaveManager.IsDecoding &&
                PlayerStore.HasInstance && ReferenceEquals(store, PlayerStore.Instance) &&
                !(machine is GameItemElement element && element.IsDestroyed()) &&
                GeneralHelper.IsItemEffectivelyOwned(machine);
        }

        private int PullInputOutlets(int maxNightWindow, bool requireOnAdd)
        {
            if (!IsAutoPackEnabled() || !HasPower()) return 0;
            List<GameItem> outlets = null;
            foreach (GameItem item in input.childItems)
            {
                if (HopperHelper.IsOutlet(item) && GeneralHelper.IsItemOwned(machine, item))
                {
                    if (outlets == null) outlets = new List<GameItem>(1);
                    outlets.Add(item);
                }
            }
            if (outlets == null) return 0;

            var intakes = new List<GameItem>();
            var seen = new HashSet<GameItem>();
            foreach (GameItem outlet in outlets)
            {
                foreach (GameItem intake in HopperHelper.FindIntakesOf(outlet))
                {
                    if (intake == null || !seen.Add(intake) || !GeneralHelper.IsItemOwned(machine, intake))
                        continue;
                    if (intake.parentInventory == null || ReferenceEquals(intake.parentInventory, input))
                        continue;
                    if (requireOnAdd && !HopperHelper.IsOnAdd(intake))
                        continue;
                    if (maxNightWindow > 0 && HopperHelper.WindowOf(HopperHelper.GetOrder(intake)) > maxNightWindow)
                        continue;
                    intakes.Add(intake);
                }
            }
            if (intakes.Count == 0) return 0;
            intakes.Sort((a, b) =>
            {
                int cmp = HopperHelper.GetOrder(a).CompareTo(HopperHelper.GetOrder(b));
                return cmp != 0 ? cmp : a.uniqueId.CompareTo(b.uniqueId);
            });

            int moved = 0;
            foreach (GameItem intake in intakes)
                moved += HopperHelper.RunAndRecord(intake);
            return moved;
        }

        private void PackSynchronouslyForNight(int maxWindow)
        {
            if (syncPacking || !IsAutoPackEnabled() || !PlayerStore.HasInstance) return;
            int generation = ModEntry.PackingGeneration;
            PlayerStore store = PlayerStore.Instance;
            if (packingGeneration == generation || !CanPack(store, generation) ||
                input.childItems.Count == 0 || !HasPower())
                return;

            long started = Stopwatch.GetTimestamp();
            long layoutTicks = 0;
            long transferTicks = 0;
            int templateSelections = 0;
            int solverSelections = 0;
            int hopperPullRounds = 0;
            bool progressedInRound = false;
            bool deferredToCoroutine = false;
            var timing = new TransferTiming();
            var produced = new Dictionary<string, int>();
            List<GameItem> candidates = null;
            var stocks = new Dictionary<(PackagingRecipe Recipe, bool Sealed), GridStock>();
            int revision = inputRevision;
            syncPacking = true;
            try
            {
                while (CanPack(store, generation))
                {
                    bool sameSpec = IsSameSpecEnabled();
                    if (TryRefillSealedPack(sameSpec, ref timing))
                    {
                        progressedInRound = true;
                        candidates = null;
                        continue;
                    }
                    if (!HasPower()) break;
                    if (candidates == null || revision != inputRevision)
                    {
                        long snapshotStarted = Stopwatch.GetTimestamp();
                        candidates = input.childItems;
                        revision = inputRevision;
                        stocks.Clear();
                        layoutTicks += Stopwatch.GetTimestamp() - snapshotStarted;
                    }

                    bool packed = false;
                    bool blocked = false;
                    bool fullPack = IsFullPackEnabled();
                    foreach (PackagingRecipe recipe in PackagingRecipe.All)
                    {
                        if (!DirectoryMaster.Has<GameItem>(recipe.OutputId)) continue;
                        List<BatchEntry> batch;
                        GridStock stock = null;
                        GridPacking.Placement[] layout = null;
                        long selectionStarted = Stopwatch.GetTimestamp();
                        bool useSealed = recipe.ProducesSealedPack;
                        if (useSealed && (!fullPack || !recipe.UsesGridPacking))
                        {
                            batch = CollectSealedBatch(recipe, candidates, recipe.SealedCapacity,
                                sameSpec && recipe.UsesGridPacking);
                            if (fullPack && batch?.Count != recipe.Count) batch = null;
                        }
                        else if (recipe.UsesGridPacking)
                        {
                            var stockKey = (recipe, useSealed);
                            bool requireSameSpec = useSealed && sameSpec;
                            if (!stocks.TryGetValue(stockKey, out stock))
                            {
                                stock = new GridStock(recipe, input, candidates, useSealed, requireSameSpec);
                                stocks.Add(stockKey, stock);
                            }
                            IEnumerable<GridPacking.Placement[]> search = null;
                            if (requireSameSpec)
                            {
                                search = stock.FindFull(recipe);
                            }
                            else if (stock.Templates != null)
                            {
                                templateSelections++;
                                layout = stock.Templates.FindBest(stock.Available);
                            }
                            else if (stock.Solver != null)
                            {
                                solverSelections++;
                                search = stock.Solver.FindBest(stock.Available);
                            }
                            if (search != null)
                            {
                                foreach (GridPacking.Placement[] step in search)
                                {
                                    layout = step;
                                    if (step != null) break;
                                    if (Milliseconds(Stopwatch.GetTimestamp() - started) >= NightSolverBudgetMs)
                                    {
                                        deferredToCoroutine = true;
                                        break;
                                    }
                                }
                            }
                            if (deferredToCoroutine)
                            {
                                layoutTicks += Stopwatch.GetTimestamp() - selectionStarted;
                                break;
                            }
                            if (revision != inputRevision) break;
                            batch = layout == null ? null : stock.Plan(recipe, input, layout);
                            if (layout != null && batch == null) break;
                        }
                        else
                        {
                            if (recipe.SourceContainerId == null && recipe.Count > candidates.Count) continue;
                            batch = CollectBatch(recipe, candidates);
                        }

                        layoutTicks += Stopwatch.GetTimestamp() - selectionStarted;
                        if (batch == null) continue;
                        if (useSealed != recipe.ProducesSealedPack) break;
                        if (!HasPower()) break;
                        long transferStarted = Stopwatch.GetTimestamp();
                        packed = useSealed ? PackSealedBatch(recipe, batch, ref timing) : PackBatch(recipe, batch, ref timing);
                        transferTicks += Stopwatch.GetTimestamp() - transferStarted;
                        if (!packed)
                        {
                            blocked = true;
                            break;
                        }

                        progressedInRound = true;
                        produced.TryGetValue(recipe.InputId, out int count);
                        produced[recipe.InputId] = count + 1;
                        if (layout != null && inputRevision - revision == batch.Count)
                        {
                            foreach (GridPacking.Placement placement in layout) stock.Available[placement.Kind]--;
                            revision = inputRevision;
                        }
                        else
                        {
                            candidates = null;
                        }
                        break;
                    }

                    if (deferredToCoroutine || blocked) break;
                    if (!packed && revision == inputRevision)
                    {
                        if (progressedInRound && hopperPullRounds < MaxHopperPullRounds &&
                            PullInputOutlets(maxWindow, requireOnAdd: false) > 0)
                        {
                            hopperPullRounds++;
                            progressedInRound = false;
                            candidates = null;
                            continue;
                        }
                        break;
                    }
                }
            }
            finally
            {
                syncPacking = false;
                if (produced.Count > 0 || transferTicks > 0 || hopperPullRounds > 0)
                {
                    RecordPackSummary(produced, started, layoutTicks, transferTicks, templateSelections,
                        solverSelections, timing, maxFrame: 0f, hopperPullRounds, nightWindow: maxWindow);
                }
            }
            if (deferredToCoroutine) ScheduleAutoPack();
        }

        private IEnumerator PackBatches(PlayerStore store, int generation)
        {
            long started = Stopwatch.GetTimestamp();
            long layoutTicks = 0;
            long transferTicks = 0;
            int templateSelections = 0;
            int solverSelections = 0;
            int hopperPullRounds = 0;
            bool progressedInRound = false;
            var timing = new TransferTiming();
            float maxFrame = 0;
            var produced = new Dictionary<string, int>();
            List<GameItem> candidates = null;
            var stocks = new Dictionary<(PackagingRecipe Recipe, bool Sealed), GridStock>();
            int revision = inputRevision;
            try
            {
                yield return null;
                long frameStarted = Stopwatch.GetTimestamp();
                while (CanPack(store, generation))
                {
                    bool sameSpec = IsSameSpecEnabled();
                    if (TryRefillSealedPack(sameSpec, ref timing))
                    {
                        progressedInRound = true;
                        yield return null;
                        frameStarted = Stopwatch.GetTimestamp();
                        maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                        continue;
                    }
                    if (!HasPower()) break;
                    if (candidates == null || revision != inputRevision)
                    {
                        long snapshotStarted = Stopwatch.GetTimestamp();
                        candidates = input.childItems;
                        revision = inputRevision;
                        stocks.Clear();
                        layoutTicks += Stopwatch.GetTimestamp() - snapshotStarted;
                    }

                    bool packed = false;
                    bool fullPack = IsFullPackEnabled();
                    foreach (PackagingRecipe recipe in PackagingRecipe.All)
                    {
                        if (!DirectoryMaster.Has<GameItem>(recipe.OutputId)) continue;
                        List<BatchEntry> batch;
                        GridStock stock = null;
                        GridPacking.Placement[] layout = null;
                        long selectionStarted = Stopwatch.GetTimestamp();
                        bool useSealed = recipe.ProducesSealedPack;
                        if (useSealed && (!fullPack || !recipe.UsesGridPacking))
                        {
                            batch = CollectSealedBatch(recipe, candidates, recipe.SealedCapacity,
                                sameSpec && recipe.UsesGridPacking);
                            if (fullPack && batch?.Count != recipe.Count) batch = null;
                        }
                        else if (recipe.UsesGridPacking)
                        {
                            var stockKey = (recipe, useSealed);
                            bool requireSameSpec = useSealed && sameSpec;
                            if (!stocks.TryGetValue(stockKey, out stock))
                            {
                                stock = new GridStock(recipe, input, candidates, useSealed, requireSameSpec);
                                stocks.Add(stockKey, stock);
                            }
                            IEnumerable<GridPacking.Placement[]> search = null;
                            if (requireSameSpec)
                            {
                                search = stock.FindFull(recipe);
                            }
                            else if (stock.Templates != null)
                            {
                                templateSelections++;
                                layout = stock.Templates.FindBest(stock.Available);
                            }
                            else if (stock.Solver != null)
                            {
                                solverSelections++;
                                search = stock.Solver.FindBest(stock.Available);
                            }
                            if (search != null)
                            {
                                foreach (GridPacking.Placement[] step in search)
                                {
                                    layout = step;
                                    if (step != null) break;
                                    if (Milliseconds(Stopwatch.GetTimestamp() - frameStarted) < 2) continue;
                                    layoutTicks += Stopwatch.GetTimestamp() - selectionStarted;
                                    yield return null;
                                    maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                                    if (!CanPack(store, generation)) yield break;
                                    if (revision != inputRevision) break;
                                    selectionStarted = frameStarted = Stopwatch.GetTimestamp();
                                }
                            }
                            if (revision != inputRevision) break;
                            batch = layout == null ? null : stock.Plan(recipe, input, layout);
                            if (layout != null && batch == null) yield break;
                        }
                        else
                        {
                            if (recipe.SourceContainerId == null && recipe.Count > candidates.Count) continue;
                            batch = CollectBatch(recipe, candidates);
                        }

                        layoutTicks += Stopwatch.GetTimestamp() - selectionStarted;
                        if (batch == null) continue;
                        if (useSealed != recipe.ProducesSealedPack) break;
                        if (!HasPower()) yield break;
                        long transferStarted = Stopwatch.GetTimestamp();
                        packed = useSealed ? PackSealedBatch(recipe, batch, ref timing) : PackBatch(recipe, batch, ref timing);
                        transferTicks += Stopwatch.GetTimestamp() - transferStarted;
                        if (!packed)
                        {
                            yield return null;
                            maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                            yield break;
                        }

                        progressedInRound = true;
                        produced.TryGetValue(recipe.InputId, out int count);
                        produced[recipe.InputId] = count + 1;
                        if (layout != null && inputRevision - revision == batch.Count)
                        {
                            foreach (GridPacking.Placement placement in layout) stock.Available[placement.Kind]--;
                            revision = inputRevision;
                        }
                        else
                        {
                            candidates = null;
                        }
                        break;
                    }

                    if (!packed && revision == inputRevision)
                    {
                        if (progressedInRound && hopperPullRounds < MaxHopperPullRounds &&
                            PullInputOutlets(maxNightWindow: 0, requireOnAdd: true) > 0)
                        {
                            hopperPullRounds++;
                            progressedInRound = false;
                            candidates = null;
                            yield return null;
                            maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                            frameStarted = Stopwatch.GetTimestamp();
                            continue;
                        }
                        break;
                    }
                    if (packed)
                    {
                        yield return null;
                        maxFrame = Math.Max(maxFrame, Time.unscaledDeltaTime);
                        frameStarted = Stopwatch.GetTimestamp();
                    }
                }
            }
            finally
            {
                if (packingGeneration == generation) packingGeneration = -1;
                if (produced.Count > 0 || transferTicks > 0 || hopperPullRounds > 0 || maxFrame > 0)
                {
                    RecordPackSummary(produced, started, layoutTicks, transferTicks, templateSelections,
                        solverSelections, timing, maxFrame, hopperPullRounds, nightWindow: 0);
                }
            }
        }

        private static void RecordPackSummary(Dictionary<string, int> produced, long started, long layoutTicks,
            long transferTicks, int templateSelections, int solverSelections, TransferTiming timing, float maxFrame,
            int hopperPullRounds, int nightWindow)
        {
            string counts = string.Join(", ", produced.Select(pair => pair.Key + "=" + pair.Value));
            string hopperSuffix = hopperPullRounds > 0 ? FormattableString.Invariant($" hopperPulls={hopperPullRounds}") : "";
            string nightSuffix = nightWindow > 0 ? FormattableString.Invariant($" nightWindow={nightWindow}") : "";
            string summary = FormattableString.Invariant(
                $"[{counts}] totalMs={Milliseconds(Stopwatch.GetTimestamp() - started):F2} selectionMs={Milliseconds(layoutTicks):F2} templateSelections={templateSelections} fixedTemplates={timing.FixedTemplates} solverSelections={solverSelections} transferMs={Milliseconds(transferTicks):F2} createMs={Milliseconds(timing.CreateTicks):F2} checkMs={Milliseconds(timing.CheckTicks):F2} moveMs={Milliseconds(timing.MoveTicks):F2} outputMs={Milliseconds(timing.OutputTicks):F2} destroyMs={Milliseconds(timing.DestroyTicks):F2} maxFrameMs={maxFrame * 1000:F2}{hopperSuffix}{nightSuffix}");
            WorkshopDiagnostics.Record("pack complete " + summary);
            Debug.Log("[ArtisanWorkshop] Pack " + summary);
        }

        private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

        private List<BatchEntry> CollectBatch(PackagingRecipe recipe, List<GameItem> candidates)
        {
            if (recipe.SourceContainerId == null)
            {
                var direct = new List<BatchEntry>(recipe.Count);
                foreach (GameItem item in candidates)
                {
                    if (item.parentInventory != input || !IsPackableItem(recipe, item)) continue;
                    direct.Add(new BatchEntry(item, item.parentInventory, null));
                    if (direct.Count == recipe.Count) return direct;
                }
                return null;
            }

            var containers = new List<(GameItem container, List<GameItem> items, int order)>();
            var loose = new List<GameItem>();
            int totalAvailable = 0;
            int order = 0;

            foreach (GameItem candidate in candidates)
            {
                if (candidate.parentInventory != input || !GeneralHelper.IsItemOwned(candidate)) continue;
                if (recipe.MatchesSourceContainer(candidate))
                {
                    var items = new List<GameItem>();
                    foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(candidate))
                    {
                        if (IsPackableItem(recipe, child)) items.Add(child);
                    }
                    if (items.Count > 0)
                    {
                        containers.Add((candidate, items, order++));
                        totalAvailable += items.Count;
                    }
                }
                else if (IsPackableItem(recipe, candidate))
                {
                    loose.Add(candidate);
                    totalAvailable++;
                }
            }

            if (totalAvailable < recipe.Count) return null;

            // Empty smaller source containers first so partially filled vials/kits are cleared and destroyed cleanly.
            containers.Sort((a, b) =>
            {
                int cmp = a.items.Count.CompareTo(b.items.Count);
                return cmp != 0 ? cmp : a.order.CompareTo(b.order);
            });

            var batch = new List<BatchEntry>(recipe.Count);
            foreach (var entry in containers)
            {
                foreach (GameItem child in entry.items)
                {
                    batch.Add(new BatchEntry(child, child.parentInventory, entry.container));
                    if (batch.Count == recipe.Count) return batch;
                }
            }
            foreach (GameItem item in loose)
            {
                batch.Add(new BatchEntry(item, item.parentInventory, null));
                if (batch.Count == recipe.Count) return batch;
            }
            return null;
        }

        private bool PackBatch(PackagingRecipe recipe, List<BatchEntry> batch, ref TransferTiming timing)
        {
            long createStarted = Stopwatch.GetTimestamp();
            GameItem pack = recipe.CreateForProduction();
            timing.CreateTicks += Stopwatch.GetTimestamp() - createStarted;
            if (pack == null) return false;
            bool finished = false;
            try
            {
                pendingOutput = pack;
                SlotMarker reservedOutputSlot = null;
                if (!recipe.ConsumesInputs)
                {
                    long outputCheckStarted = Stopwatch.GetTimestamp();
                    reservedOutputSlot = output.TryFindOneValidInventorySlot(pack);
                    bool hasOutputSlot = CanMoveWholeItem(reservedOutputSlot, pack);
                    timing.OutputTicks += Stopwatch.GetTimestamp() - outputCheckStarted;
                    if (!hasOutputSlot)
                    {
                        WorkshopDiagnostics.Record($"pack blocked id={recipe.OutputId} stage=output-space");
                        return false;
                    }
                }

                if (recipe.OutputId == LargeWaterFilter.Id)
                    LargeWaterFilter.ApplyCombinedDurability(pack, ExtractItems(batch), LargeWaterFilter.VanillaMaxDurability);
                else if (recipe.OutputId == LargeWaterFilter.FabricId)
                {
                    var inputs = ExtractItems(batch);
                    LargeWaterFilter.ApplyCombinedDurability(pack, inputs, LargeWaterFilter.FabricVanillaDurability);
                    LargeWaterFilter.ApplyFabricFoodTraits(pack, inputs);
                }
                if (recipe.ConsumesInputs)
                {
                    if (!Publish(pack, reservedOutputSlot, ref timing) || !PayForPack()) return false;
                    DestroyBatchItems(batch, ref timing);
                    finished = true;
                    return true;
                }

                PackItemUse.TryGetContents(pack, out GameInventory contents);
                if (recipe.UsesGridPacking && contents == null) return false;
                if (recipe.UsesNativeOutput && contents == null)
                {
                    var grids = GraphUtils.FindAllChildrenType<GameGridInventory>(pack);
                    if (grids.Count == 1) contents = grids[0];
                }
                bool planned = recipe.UsesGridPacking;
                if (!planned && contents is GameGridInventory grid)
                {
                    long start = Stopwatch.GetTimestamp();
                    planned = PlanFixedBatch(recipe, batch, grid);
                    timing.CheckTicks += Stopwatch.GetTimestamp() - start;
                    if (planned) timing.FixedTemplates++;
                }

                foreach (BatchEntry entry in batch)
                {
                    if (!ReferenceEquals(entry.Item.parentInventory, entry.OriginalParent) ||
                        !IsPackableItem(recipe, entry.Item)) return false;
                    long start = Stopwatch.GetTimestamp();
                    SlotMarker slot = planned ? contents.TryInventorySlot(entry.Item, entry.PlannedShape) :
                        pack.TryFindOneValidInventorySlot(entry.Item);
                    timing.CheckTicks += Stopwatch.GetTimestamp() - start;
                    start = Stopwatch.GetTimestamp();
                    bool moved = TryMoveWholeItem(slot, entry.Item);
                    timing.MoveTicks += Stopwatch.GetTimestamp() - start;
                    if (!moved)
                    {
                        WorkshopDiagnostics.Record($"pack blocked id={recipe.OutputId} stage=transfer item={entry.Item.identifier}");
                        return false;
                    }
                }
                if (planned && batch.Any(entry => !IsAtPlannedSlot(entry, contents))) return false;
                if (!Publish(pack, reservedOutputSlot, ref timing) || !PayForPack()) return false;
                if (recipe.UsesNativeOutput) PackHeat.MarkNativePack(pack);
                DoubleClickUnpack.MarkIfEnabled(pack);
                long destroyStarted = Stopwatch.GetTimestamp();
                DestroyEmptiedContainers(batch);
                timing.DestroyTicks += Stopwatch.GetTimestamp() - destroyStarted;
                finished = true;
                return true;
            }
            finally
            {
                try
                {
                    if (!finished) RestoreInput(batch, pack);
                }
                finally
                {
                    pendingOutput = null;
                }
            }
        }

        private static bool PlanFixedBatch(PackagingRecipe recipe, List<BatchEntry> batch, GameGridInventory grid)
        {
            GridShape shape = batch[0].Item.modifiedShape;
            GridShape target = grid.inventoryShape;
            if (shape == null || shape.GetOutsideBounds() != 0 || target == null ||
                target.globalWidth != recipe.Width || target.globalHeight != recipe.Height ||
                !GridPackingTemplates.TryGetFixed(recipe.Width, recipe.Height, batch.Count, GridPacking.ShapeKey(shape),
                    out var layout) || grid.childItems.Count != 0 || GridPacking.GetArea(target) != 0) return false;
            for (int index = 1; index < batch.Count; index++)
                if (!GridPacking.SameFootprint(batch[index].Item.modifiedShape, shape)) return false;
            for (int index = 0; index < batch.Count; index++)
                batch[index] = batch[index].At(layout[index]);
            return true;
        }

        private static bool IsAtPlannedSlot(BatchEntry entry, GameInventory contents)
        {
            GridShape actual = entry.Item.modifiedShape;
            GridShape planned = entry.PlannedShape;
            return entry.Item.parentInventory == contents && actual != null && actual.minX == planned.minX &&
                actual.minY == planned.minY && actual.orientation == planned.orientation && actual.flipped == planned.flipped &&
                GridPacking.SameFootprint(actual, planned);
        }

        private bool PackSealedBatch(PackagingRecipe recipe, List<BatchEntry> batch, ref TransferTiming timing)
        {
            long createStarted = Stopwatch.GetTimestamp();
            GameItem pack = recipe.CreateForProduction(sealedPack: true);
            timing.CreateTicks += Stopwatch.GetTimestamp() - createStarted;
            if (pack == null) return false;
            bool finished = false;
            try
            {
                pendingOutput = pack;
                long checkStarted = Stopwatch.GetTimestamp();
                foreach (BatchEntry entry in batch)
                {
                    if (!CanSeal(recipe, entry.Item, entry.OriginalParent)) return false;
                }
                SlotMarker reservedOutputSlot = output.TryFindOneValidInventorySlot(pack);
                bool hasOutputSlot = CanMoveWholeItem(reservedOutputSlot, pack);
                timing.CheckTicks += Stopwatch.GetTimestamp() - checkStarted;
                if (!hasOutputSlot) return false;

                long captureStarted = Stopwatch.GetTimestamp();
                SealedPacks.SealedPayload payload;
                try { payload = SealedPacks.BuildPayloadFromItems(ExtractItems(batch)); }
                catch (InvalidOperationException error)
                {
                    Debug.LogWarning("[ArtisanWorkshop] Seal cancelled: " + error.Message);
                    return false;
                }
                if (payload.TotalItemCount() != batch.Count) return false;
                SealedPacks.WritePayload(pack, payload);
                timing.MoveTicks += Stopwatch.GetTimestamp() - captureStarted;

                if (!Publish(pack, reservedOutputSlot, ref timing) || !PayForPack()) return false;
                DestroyBatchItems(batch, ref timing);
                finished = true;
                return true;
            }
            finally
            {
                try
                {
                    if (!finished) pack.Destroy();
                }
                finally
                {
                    pendingOutput = null;
                }
            }
        }

        private void DestroyBatchItems(List<BatchEntry> batch, ref TransferTiming timing)
        {
            long start = Stopwatch.GetTimestamp();
            GameItem previous = suppressedValidateMachine;
            suppressedValidateMachine = machine;
            try
            {
                foreach (BatchEntry entry in batch) entry.Item.Destroy();
                DestroyEmptiedContainers(batch);
            }
            finally
            {
                suppressedValidateMachine = previous;
                if (previous == null && !(machine is GameItemElement element && element.IsDestroyed()))
                    machine.ValidateShapeState();
                timing.DestroyTicks += Stopwatch.GetTimestamp() - start;
            }
        }

        private bool Publish(GameItem pack, SlotMarker reservedSlot, ref TransferTiming timing)
        {
            long start = Stopwatch.GetTimestamp();
            bool published = false;
            if (reservedSlot != null && ReferenceEquals(reservedSlot.inventory, output) &&
                ReferenceEquals(reservedSlot.item, pack) && reservedSlot.itemGridShape != null &&
                reservedSlot.targetItem == null)
            {
                SlotMarker verified = output.TryInventorySlot(pack, reservedSlot.itemGridShape);
                published = TryMoveWholeItem(verified, pack);
            }
            if (!published)
                published = GraphUtils.TryAcceptAll(output, pack) == 0;
            timing.OutputTicks += Stopwatch.GetTimestamp() - start;
            return published;
        }

        private static List<GameItem> ExtractItems(List<BatchEntry> batch)
        {
            var items = new List<GameItem>(batch.Count);
            foreach (BatchEntry entry in batch) items.Add(entry.Item);
            return items;
        }

        private static void DestroyEmptiedContainers(List<BatchEntry> batch)
        {
            HashSet<GameItem> touched = null;
            foreach (BatchEntry entry in batch)
            {
                if (entry.SourceContainer == null) continue;
                if (touched == null) touched = new HashSet<GameItem>();
                touched.Add(entry.SourceContainer);
            }
            if (touched == null) return;

            foreach (GameItem container in touched)
            {
                if (GraphUtils.FindAllChildrenType<GameItem>(container).Count == 0)
                {
                    container.CloseContentWindow();
                    container.Destroy();
                }
            }
        }

        internal static bool TryMoveWholeItem(GraphNodeStorage destination, GameItem item) =>
            TryMoveWholeItem(destination?.TryFindOneValidInventorySlot(item), item);

        internal static bool TryMoveWholeItem(SlotMarker slot, GameItem item) =>
            CanMoveWholeItem(slot, item) && slot.TryAcceptOnce(item.unitCount) == item.unitCount;

        internal static bool CanMoveWholeItem(SlotMarker slot, GameItem item) =>
            slot != null && slot.targetItem == null && slot.numTransfer >= item.unitCount &&
            item.MaxNumRemove() >= item.unitCount;

        private void RestoreInput(List<BatchEntry> batch, GameItem bag)
        {
            foreach (BatchEntry entry in batch)
            {
                GameItem item = entry.Item;
                GameInventory home = entry.OriginalParent ?? input;
                if (item.parentInventory == home) continue;
                if (entry.OriginalShape != null &&
                    TryMoveWholeItem(home.TryInventorySlot(item, entry.OriginalShape), item)) continue;
                if (TryMoveWholeItem(home, item)) continue;
                if (home != input && (item.parentInventory == input || TryMoveWholeItem(input, item))) continue;

                // A native slot transfer can detach the item before rejecting it.
                if (item.parentInventory == null && !TryMoveWholeItem(bag, item))
                {
                    Debug.LogError("[ArtisanWorkshop] Could not reattach " + item.identifier + " after a failed transfer.");
                }
            }
            if (GraphUtils.FindAllChildrenType<GameItem>(bag).Count == 0)
            {
                bag.Destroy();
            }
            else if (bag.parentInventory == null && GraphUtils.TryAcceptAll(output, bag) != 0)
            {
                GraphUtils.TryAcceptAll(EmporiumEntry.Instance.invElement, bag);
                if (bag.parentInventory == null)
                    Debug.LogError("[ArtisanWorkshop] Could not return an unfinished package to inventory.");
            }
        }
    }
}
