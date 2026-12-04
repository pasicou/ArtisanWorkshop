using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class BlenderDiagnostics
    {
        private const int HistoryLimit = 4;
        private const int NightSampleLimit = 12;
        private static readonly ConditionalWeakTable<MachineryButton, BlenderSlots> Buttons =
            new ConditionalWeakTable<MachineryButton, BlenderSlots>();
        private static readonly Queue<string> InputHistory = new Queue<string>(HistoryLimit);
        private static readonly Queue<string> StartHistory = new Queue<string>(HistoryLimit);
        private static readonly Queue<string> OutsideHistory = new Queue<string>(HistoryLimit);
        private static readonly Queue<string> NightHistory = new Queue<string>(HistoryLimit);
        private static ConditionalWeakTable<GameItem, ObservedItem> observedItems =
            new ConditionalWeakTable<GameItem, ObservedItem>();
        private static int observedCount;
        private static string lastInput;
        private static Attempt current;
        private static Dictionary<GameItem, int> groupYeastBefore;

        private sealed class BlenderSlots
        {
            internal GameGridInventory Input;
            internal GameSlotInventory Output;
        }

        private sealed class Attempt
        {
            internal Attempt Previous;
            internal BlenderSlots Slots;
            internal GameItem Container;
            internal long FreeCapacity;
            internal int YeastBefore;
            internal readonly List<Ingredient> Ingredients = new List<Ingredient>();
        }

        private sealed class Ingredient
        {
            internal GameItem Item;
            internal string Id;
            internal string Identity;
            internal string Mode;
            internal bool Blendable;
            internal long Count;
            internal int Calls;
            internal int Loss;
        }

        private sealed class ObservedItem
        {
            internal int Number;
        }

        private sealed class OutsideBlend
        {
            internal GameItem Container;
            internal int YeastBefore;
            internal string Input;
        }

        internal static void Install(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(MachineBlender), nameof(MachineBlender.CreateMachineInventoryWindow)),
                postfix: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(TrackButton)));
            patches.Patch(AccessTools.Method(typeof(MachineryButton), "OnSelect"),
                prefix: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(BeginAttempt)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(EndAttempt)) { priority = Priority.Last });
            patches.Patch(AccessTools.Method(typeof(ChemicalHelper), nameof(ChemicalHelper.BlendInto),
                new[] { typeof(GameItem), typeof(GameItem), typeof(int) }),
                prefix: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(ObserveBlend)) { priority = Priority.First + 1 },
                finalizer: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(FinishOutsideBlend)) { priority = Priority.Last });
            patches.Patch(AccessTools.Method(typeof(ItemMultiSelectHandler), "EndGroupDrag"),
                prefix: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(BeginGroupDrag)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(EndGroupDrag)) { priority = Priority.Last });
        }

        private static void TrackButton(
            (PixelWindow, GameGridInventory, GameGridInventory, GameSlotInventory, MachineryButton) __result)
        {
            if (__result.Item5 == null || __result.Item3 == null || __result.Item4 == null) return;
            Buttons.GetValue(__result.Item5, _ => new BlenderSlots { Input = __result.Item3, Output = __result.Item4 });
        }

        internal static void RecordInput(GameItem item, string result)
        {
            if (!ModEntry.Enabled || !Options.DrugRecipesActive || item?.identifier == null ||
                !IsYeastInput(item.identifier)) return;

            string entry = $"{result} id={WorkshopDiagnostics.SafeToken(item.identifier)} {DescribeItem(item)} " +
                $"blendable={item.IsTag(ChemicalHelper.BLENDABLE_TAG)}";
            if (entry == lastInput) return;
            lastInput = entry;
            Add(InputHistory, entry);
        }

        private static bool IsYeastInput(string id) =>
            id == "wine_yeast" || id == "wine_superyeast" || id == "wine_yeast_red" || id == "wine_yeast_infinite" ||
            id.StartsWith(ModEntry.Id + "_wine_yeast", StringComparison.Ordinal) ||
            id.StartsWith(ModEntry.Id + "_wine_superyeast", StringComparison.Ordinal);

        private static string DescribeItem(GameItem item)
        {
            int number = observedItems.GetValue(item, _ => new ObservedItem { Number = ++observedCount }).Number;
            bool baseBlendable = item.state?.IsTag(ChemicalHelper.BLENDABLE_TAG) == true;
            return FormattableString.Invariant($"uid={item.uniqueId} object={number} base-blendable={baseBlendable}");
        }

        internal static void BeginNight()
        {
            NightHistory.Clear();
            RecordNight("before sleep");
        }

        internal static void RecordNight(string phase)
        {
            if (!ModEntry.Enabled || !Options.DrugRecipesActive ||
                !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;

            try
            {
                var blender = new List<string>();
                var other = new List<string>();
                int observed = 0;
                foreach (GameItem item in PlayerStore.Instance.FindAllItem(isOwn: false))
                {
                    if (item?.identifier == null || !IsYeastInput(item.identifier)) continue;
                    observed++;
                    var inventory = item.parentInventory;
                    var parent = inventory?.GetParentItem();
                    var group = parent?.identifier == "blender" ? blender : other;
                    if (group.Count >= NightSampleLimit) continue;

                    string location = parent == null
                        ? WorkshopDiagnostics.SafeToken(inventory?.identifier)
                        : FormattableString.Invariant(
                            $"{WorkshopDiagnostics.SafeToken(parent.identifier)}#{parent.uniqueId}");
                    group.Add(FormattableString.Invariant(
                        $"{WorkshopDiagnostics.SafeToken(item.identifier)} {DescribeItem(item)} blendable={item.IsTag(ChemicalHelper.BLENDABLE_TAG)} holder={location}"));
                }
                int remaining = NightSampleLimit - blender.Count;
                if (other.Count > remaining) other.RemoveRange(remaining, other.Count - remaining);
                blender.AddRange(other);
                string detail = blender.Count == 0 ? "" : " | " + string.Join(" | ", blender);
                Add(NightHistory, FormattableString.Invariant(
                    $"{phase} day={StoreStation.GetDayCounter()} shown={blender.Count}/{observed}{detail}"));
            }
            catch (Exception error)
            {
                Add(NightHistory, $"{phase} could not capture yeast: {error.GetType().Name}");
            }
        }

        private static void BeginAttempt(MachineryButton __instance, out Attempt __state)
        {
            __state = null;
            if (!ModEntry.Enabled || !Options.DrugRecipesActive || !Buttons.TryGetValue(__instance, out var slots)) return;

            try
            {
                var container = slots.Output.childItem;
                var attempt = new Attempt
                {
                    Previous = current,
                    Slots = slots,
                    Container = container,
                    FreeCapacity = container == null ? 0 : (long)WaterHelper.GetTotalCapacity(container) -
                        WaterHelper.GetCurrentCapacityUL(container),
                    YeastBefore = ContraceptiveRecipe.GetYeastComponentVolume(container)
                };
                foreach (GameItem item in slots.Input.childItems)
                {
                    if (item == null) continue;
                    long count = Count(item, out string mode);
                    attempt.Ingredients.Add(new Ingredient
                    {
                        Item = item,
                        Id = WorkshopDiagnostics.SafeToken(item.identifier),
                        Identity = item.identifier != null && IsYeastInput(item.identifier) ? DescribeItem(item) : "",
                        Mode = mode,
                        Count = count,
                        Blendable = item.IsTag(ChemicalHelper.BLENDABLE_TAG)
                    });
                }
                __state = current = attempt;
            }
            catch (Exception error)
            {
                Add(StartHistory, "could not capture start: " + error.GetType().Name);
            }
        }

        private static void ObserveBlend(GameItem __0, GameItem __1, int __2, out OutsideBlend __state)
        {
            __state = null;
            if (current != null && ReferenceEquals(current.Container, __1))
            {
                foreach (var ingredient in current.Ingredients)
                {
                    if (!ReferenceEquals(ingredient.Item, __0)) continue;
                    ingredient.Calls++;
                    ingredient.Loss = __2;
                    return;
                }
            }

            if (!ModEntry.Enabled || !Options.DrugRecipesActive || __1 == null ||
                __0?.identifier == null || !IsYeastInput(__0.identifier)) return;

            try
            {
                int before = ContraceptiveRecipe.GetYeastComponentVolume(__1);
                if (groupYeastBefore != null && !groupYeastBefore.ContainsKey(__1))
                    groupYeastBefore.Add(__1, before);
                long count = Count(__0, out string mode);
                string source = groupYeastBefore == null ? "outside-button" : "group-drag";
                __state = new OutsideBlend
                {
                    Container = __1,
                    YeastBefore = before,
                    Input = FormattableString.Invariant(
                        $"{source} id={WorkshopDiagnostics.SafeToken(__0.identifier)} {DescribeItem(__0)} mode={mode} blendable={__0.IsTag(ChemicalHelper.BLENDABLE_TAG)} input-count={count} loss-percent={__2} container={WorkshopDiagnostics.SafeToken(__1.identifier)} free-before-uL={WaterHelper.GetFreeCapacity(__1)}")
                };
            }
            catch (Exception error)
            {
                Add(OutsideHistory, "could not capture blend: " + error.GetType().Name);
            }
        }

        private static void FinishOutsideBlend(GameItem __0, OutsideBlend __state, Exception __exception)
        {
            if (__state == null) return;

            try
            {
                long increase = (long)ContraceptiveRecipe.GetYeastComponentVolume(__state.Container) - __state.YeastBefore;
                string outcome = __exception == null ? "" : " exception=" + __exception.GetType().Name;
                string destroyed = __0 is GameItemElement element ? element.IsDestroyed().ToString() : "unknown";
                Add(OutsideHistory, FormattableString.Invariant(
                    $"{__state.Input} destroyed={destroyed} immediate-yeast-delta-uL={increase}{outcome}"));
            }
            catch (Exception error)
            {
                Add(OutsideHistory, "could not capture blend result: " + error.GetType().Name);
            }
        }

        private static void BeginGroupDrag(out Dictionary<GameItem, int> __state)
        {
            __state = groupYeastBefore;
            if (ModEntry.Enabled && Options.DrugRecipesActive)
                groupYeastBefore = new Dictionary<GameItem, int>();
        }

        private static void EndGroupDrag(Dictionary<GameItem, int> __state)
        {
            var before = groupYeastBefore;
            groupYeastBefore = __state;
            if (before == null || ReferenceEquals(before, __state)) return;

            // Auto Blend can write the liquid only when its group-drag finalizer pours the batch.
            try
            {
                foreach (var entry in before)
                {
                    long increase = (long)ContraceptiveRecipe.GetYeastComponentVolume(entry.Key) - entry.Value;
                    Add(OutsideHistory, FormattableString.Invariant(
                        $"group-drag end container={WorkshopDiagnostics.SafeToken(entry.Key.identifier)} yeast-delta-uL={increase}"));
                }
            }
            catch (Exception error)
            {
                Add(OutsideHistory, "could not capture group drag result: " + error.GetType().Name);
            }
        }

        private static void EndAttempt(Attempt __state, Exception __exception)
        {
            if (__state == null) return;
            current = __state.Previous;

            try
            {
                var output = __state.Slots.Output.childItem;
                string containerId = __state.Container == null ? "none" : WorkshopDiagnostics.SafeToken(__state.Container.identifier);
                var line = new StringBuilder(FormattableString.Invariant(
                    $"container={containerId} free-before-uL={__state.FreeCapacity}"));
                if (ReferenceEquals(output, __state.Container))
                {
                    long increase = (long)ContraceptiveRecipe.GetYeastComponentVolume(output) - __state.YeastBefore;
                    line.Append(FormattableString.Invariant($" yeast-delta-uL={increase}"));
                }
                else
                {
                    line.Append(" container-changed");
                }
                if (__exception != null) line.Append(" exception=").Append(__exception.GetType().Name);
                if (__state.Ingredients.Count == 0) line.Append(" input=none");
                foreach (var ingredient in __state.Ingredients)
                {
                    bool inGrid = ReferenceEquals(ingredient.Item.parentInventory, __state.Slots.Input);
                    long remaining = inGrid ? Count(ingredient.Item, out _) : 0;
                    line.Append(" | ").Append(ingredient.Id);
                    if (ingredient.Identity.Length != 0) line.Append(' ').Append(ingredient.Identity);
                    line.Append(FormattableString.Invariant(
                        $" mode={ingredient.Mode} blendable={ingredient.Blendable} input-count={ingredient.Count}->{remaining} blend-calls={ingredient.Calls}"));
                    if (ingredient.Calls > 0) line.Append(FormattableString.Invariant($" loss-percent={ingredient.Loss}"));
                }
                Add(StartHistory, line.ToString());
            }
            catch (Exception error)
            {
                Add(StartHistory, "could not capture result: " + error.GetType().Name);
            }
        }

        private static long Count(GameItem item, out string mode)
        {
            if (PackItemUse.TryGetContents(item, out var contents))
            {
                mode = "pack";
                long count = 0;
                foreach (GameItem child in contents.childItems)
                    if (child != null) count += child.unitCount;
                return count;
            }
            if (SealedPacks.TryGetPayload(item, out var payload))
            {
                mode = "sealed";
                return payload.TotalItemCount();
            }
            mode = "loose";
            return item.unitCount;
        }

        private static void Add(Queue<string> history, string entry)
        {
            if (history.Count == HistoryLimit) history.Dequeue();
            history.Enqueue(FormattableString.Invariant($"[{UnityEngine.Time.realtimeSinceStartup:F1}s] {entry}"));
        }

        internal static void Reset()
        {
            InputHistory.Clear();
            StartHistory.Clear();
            OutsideHistory.Clear();
            NightHistory.Clear();
            observedItems = new ConditionalWeakTable<GameItem, ObservedItem>();
            observedCount = 0;
            lastInput = null;
        }

        internal static void AppendReport(StringBuilder report)
        {
            report.AppendLine("Yeast across the most recent night (object numbers identify live items within this session):");
            if (NightHistory.Count == 0) report.AppendLine("(none observed)");
            foreach (string entry in NightHistory) report.AppendLine(entry);
            report.AppendLine("Recent yeast input checks (filter checks can occur before dropping):");
            if (InputHistory.Count == 0) report.AppendLine("(none observed)");
            foreach (string entry in InputHistory) report.AppendLine(entry);
            report.AppendLine("Recent blender starts:");
            if (StartHistory.Count == 0) report.AppendLine("(none observed)");
            foreach (string entry in StartHistory) report.AppendLine(entry);
            report.AppendLine("Recent yeast blends outside the manual start button:");
            if (OutsideHistory.Count == 0) report.AppendLine("(none observed)");
            foreach (string entry in OutsideHistory) report.AppendLine(entry);
        }
    }
}
