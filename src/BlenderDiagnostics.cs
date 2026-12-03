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
        private static readonly ConditionalWeakTable<MachineryButton, BlenderSlots> Buttons =
            new ConditionalWeakTable<MachineryButton, BlenderSlots>();
        private static readonly Queue<string> InputHistory = new Queue<string>(HistoryLimit);
        private static readonly Queue<string> StartHistory = new Queue<string>(HistoryLimit);
        private static string lastInput;
        private static Attempt current;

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
            internal string Mode;
            internal bool Blendable;
            internal long Count;
            internal int Calls;
            internal int Loss;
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
                prefix: new HarmonyMethod(typeof(BlenderDiagnostics), nameof(ObserveBlend)) { priority = Priority.First + 1 });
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

            string entry = $"{result} id={WorkshopDiagnostics.SafeToken(item.identifier)} " +
                $"blendable={item.IsTag(ChemicalHelper.BLENDABLE_TAG)}";
            if (entry == lastInput) return;
            lastInput = entry;
            Add(InputHistory, entry);
        }

        private static bool IsYeastInput(string id) =>
            id == "wine_yeast" || id == "wine_superyeast" || id == "wine_yeast_red" || id == "wine_yeast_infinite" ||
            id.StartsWith(ModEntry.Id + "_wine_yeast", StringComparison.Ordinal) ||
            id.StartsWith(ModEntry.Id + "_wine_superyeast", StringComparison.Ordinal);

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

        private static void ObserveBlend(GameItem __0, GameItem __1, int __2)
        {
            if (current == null || !ReferenceEquals(current.Container, __1)) return;
            foreach (var ingredient in current.Ingredients)
            {
                if (!ReferenceEquals(ingredient.Item, __0)) continue;
                ingredient.Calls++;
                ingredient.Loss = __2;
                break;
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
                    line.Append(FormattableString.Invariant(
                        $" | {ingredient.Id} mode={ingredient.Mode} blendable={ingredient.Blendable} input-count={ingredient.Count}->{remaining} blend-calls={ingredient.Calls}"));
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
            lastInput = null;
        }

        internal static void AppendReport(StringBuilder report)
        {
            report.AppendLine("Recent yeast input checks (filter checks can occur before dropping):");
            if (InputHistory.Count == 0) report.AppendLine("(none observed)");
            foreach (string entry in InputHistory) report.AppendLine(entry);
            report.AppendLine("Recent blender starts:");
            if (StartHistory.Count == 0) report.AppendLine("(none observed)");
            foreach (string entry in StartHistory) report.AppendLine(entry);
        }
    }
}
