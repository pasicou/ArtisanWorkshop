using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class ContainerTooltipValue
    {
        private enum EstimateMode { Vanilla, Reuse, Deferred, OnDemand }

        private const string PatchId = ModEntry.Id + ".storage_tooltip";
        private static readonly OpCode[] EstimateArguments =
        {
            OpCodes.Ldarg_0, OpCodes.Ldc_I4_0, OpCodes.Ldc_I4_1, OpCodes.Ldc_I4_1,
            OpCodes.Ldc_I4_0, OpCodes.Ldc_I4_0, OpCodes.Conv_I8
        };
        private static Harmony harmony;
        private static GameItem hoverItem;
        private static bool advancedHover;
        private static GameItem pricedItem;
        private static PlayerStore pricedStore;
        private static int lastHoverFrame;
        private static long? currentEstimate;
        private static long? baseEstimate;

        internal static void SetEnabled(bool enabled)
        {
            ClearEstimate();
            if (enabled == (harmony != null)) return;
            try
            {
                if (enabled)
                {
                    var patches = new Harmony(PatchId);
                    try
                    {
                        Patch(patches, AccessTools.Method(typeof(GameItemElement), "GetTooltipBasic", Type.EmptyTypes),
                            nameof(RewriteEstimate));
                        Patch(patches, AccessTools.Method(typeof(ItemTooltipHandler), "OnEventUpdate", Type.EmptyTypes),
                            nameof(ScopeHover));
                    }
                    catch
                    {
                        patches.UnpatchAll(PatchId);
                        throw;
                    }
                    harmony = patches;
                }
                else
                {
                    harmony.UnpatchAll(PatchId);
                    harmony = null;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[ArtisanWorkshop] Could not change container tooltip optimization: " + ex.Message);
            }
        }

        private static void Patch(Harmony patches, MethodInfo target, string transpiler) =>
            patches.Patch(target,
                transpiler: new HarmonyMethod(typeof(ContainerTooltipValue), transpiler) { priority = Priority.Last });

        private static IEnumerable<CodeInstruction> ScopeHover(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var basic = AccessTools.Method(typeof(TooltipListener), nameof(TooltipListener.GetTooltip));
            var advanced = AccessTools.Method(typeof(TooltipListener), nameof(TooltipListener.GetTooltipAdvanced));
            var basicCalls = code.Where(instruction => instruction.Calls(basic)).ToArray();
            var advancedCalls = code.Where(instruction => instruction.Calls(advanced)).ToArray();
            if (basicCalls.Length != 1 || advancedCalls.Length != 1 ||
                basicCalls[0].opcode != OpCodes.Callvirt || advancedCalls[0].opcode != OpCodes.Callvirt)
            {
                Debug.LogWarning("[ArtisanWorkshop] Item hover calls changed; on-demand estimates are unavailable.");
                return code;
            }

            basicCalls[0].opcode = OpCodes.Call;
            basicCalls[0].operand = Helper(nameof(BuildBasicHover));
            advancedCalls[0].opcode = OpCodes.Call;
            advancedCalls[0].operand = Helper(nameof(BuildAdvancedHover));
            return code;
        }

        private static IEnumerable<CodeInstruction> RewriteEstimate(IEnumerable<CodeInstruction> instructions,
            ILGenerator generator)
        {
            var code = instructions.ToList();
            var estimate = AccessTools.Method(typeof(GameItem), nameof(GameItem.GetCurrentValue),
                new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(long) });
            var baseValue = AccessTools.Method(typeof(GameItem), nameof(GameItem.GetBaseValue), Type.EmptyTypes);
            int[] calls = Enumerable.Range(0, code.Count).Where(i => code[i].Calls(estimate)).ToArray();
            if (calls.Length != 3 || !calls.All(i => MatchesEstimateCall(code, i)) ||
                !IsEstimateBranch(code, calls, baseValue))
            {
                Debug.LogWarning("[ArtisanWorkshop] Tooltip value calls changed; leaving the tooltip as is.");
                return code;
            }

            var mode = generator.DeclareLocal(typeof(EstimateMode));
            var value = generator.DeclareLocal(typeof(long));
            int baseCall = calls[2] + 6;
            code[baseCall].operand = Helper(nameof(GetTooltipBaseValue));
            code.Insert(baseCall, new CodeInstruction(OpCodes.Ldloc, mode));
            // Work backwards to preserve the original call indexes.
            for (int i = calls.Length - 1; i > 0; i--)
            {
                ReplaceEstimateCall(code, calls[i],
                    new CodeInstruction(OpCodes.Ldarg_0),
                    new CodeInstruction(OpCodes.Ldloc, mode),
                    new CodeInstruction(OpCodes.Ldloc, value),
                    new CodeInstruction(OpCodes.Call, Helper(nameof(GetRepeatedEstimate))));
            }
            ReplaceEstimateCall(code, calls[0],
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloc_2),
                new CodeInstruction(OpCodes.Ldloc_3),
                new CodeInstruction(OpCodes.Call, Helper(nameof(GetEstimateMode))),
                new CodeInstruction(OpCodes.Stloc, mode),
                new CodeInstruction(OpCodes.Ldarg_0),
                new CodeInstruction(OpCodes.Ldloc, mode),
                new CodeInstruction(OpCodes.Call, Helper(nameof(GetFirstEstimate))),
                new CodeInstruction(OpCodes.Dup),
                new CodeInstruction(OpCodes.Stloc, value));
            return code;
        }

        private static MethodInfo Helper(string name) => AccessTools.Method(typeof(ContainerTooltipValue), name);

        private static void ReplaceEstimateCall(List<CodeInstruction> code, int call, params CodeInstruction[] replacement)
        {
            int start = call - EstimateArguments.Length;
            replacement[0].labels.AddRange(code[start].labels);
            code.RemoveRange(start, EstimateArguments.Length + 1);
            code.InsertRange(start, replacement);
        }

        private static bool MatchesEstimateCall(List<CodeInstruction> code, int call)
        {
            int start = call - EstimateArguments.Length;
            if (start < 0 || code[call].opcode != OpCodes.Call) return false;
            for (int i = 0; i < EstimateArguments.Length; i++)
                if (code[start + i].opcode != EstimateArguments[i]) return false;
            return true;
        }

        private static bool IsEstimateBranch(List<CodeInstruction> code, int[] calls, MethodInfo baseValue)
        {
            int first = calls[0];
            int second = calls[1];
            int third = calls[2];
            int secondStart = second - EstimateArguments.Length;
            int estimateLabel = third - EstimateArguments.Length - 5;
            if (first + 4 >= secondStart || second + 1 >= estimateLabel || third + 6 >= code.Count ||
                !IsFalseBranch(code[first + 1]) || !IsFalseBranch(code[second + 1]) ||
                code[first + 2].opcode != OpCodes.Ldloc_2 || code[first + 3].opcode != OpCodes.Ldloc_3 ||
                !code[estimateLabel].LoadsConstant("mech_tooltip_est_value") ||
                code[third + 1].opcode != OpCodes.Box || code[third + 5].opcode != OpCodes.Ldarg_0 ||
                code[third + 6].opcode != OpCodes.Call || !code[third + 6].Calls(baseValue))
                return false;

            // Only the comparison after the first value may enter the second call's block.
            var compare = code[first + 4];
            if ((compare.opcode != OpCodes.Beq && compare.opcode != OpCodes.Beq_S) ||
                !(compare.operand is Label entry) || code[secondStart].labels.Count != 1 ||
                code[secondStart].labels[0] != entry || code.Count(instruction =>
                    Equals(instruction.operand, entry) || (instruction.operand is Label[] targets && targets.Contains(entry))) != 1)
                return false;

            // There must be no other entry before either repeated call can read the local.
            int firstStart = first - EstimateArguments.Length;
            return !code.Skip(firstStart + 1).Take(secondStart - firstStart - 1).Any(HasLabel) &&
                !code.Skip(secondStart + 1).Take(third + 6 - secondStart).Any(HasLabel) &&
                !code.Skip(firstStart).Take(third + 7 - firstStart).Any(instruction => instruction.blocks.Count != 0);
        }

        private static bool HasLabel(CodeInstruction instruction) => instruction.labels.Count != 0;

        private static bool IsFalseBranch(CodeInstruction instruction) =>
            instruction.opcode == OpCodes.Brfalse || instruction.opcode == OpCodes.Brfalse_S;

        private static RichText BuildBasicHover(TooltipListener listener) => BuildHover(listener, false);
        private static RichText BuildAdvancedHover(TooltipListener listener) => BuildHover(listener, true);

        private static RichText BuildHover(TooltipListener listener, bool advanced)
        {
            if (!ModEntry.Enabled || !Options.OnDemandContainerEstimate)
                return advanced ? listener.GetTooltipAdvanced() : listener.GetTooltip();

            var item = listener as GameItem;
            var store = PlayerStore.Instance;
            int frame = Time.frameCount;
            // The native advanced state can outlive a key release while game input is suspended.
            bool reveal = advanced && Application.isFocused && ItemTooltipHandler.current != null &&
                Input.GetKey(ItemTooltipHandler.current.key);
            if (!reveal || !ReferenceEquals(item, pricedItem) || !ReferenceEquals(store, pricedStore) ||
                frame - lastHoverFrame > 1)
                ClearEstimate();
            if (reveal)
            {
                pricedItem = item;
                pricedStore = store;
                lastHoverFrame = frame;
            }

            var previousItem = hoverItem;
            bool previousAdvanced = advancedHover;
            hoverItem = item;
            advancedHover = reveal;
            try
            {
                return advanced ? listener.GetTooltipAdvanced() : listener.GetTooltip();
            }
            finally
            {
                hoverItem = previousItem;
                advancedHover = previousAdvanced;
            }
        }

        private static void ClearEstimate()
        {
            pricedItem = null;
            pricedStore = null;
            currentEstimate = null;
            baseEstimate = null;
        }

        private static EstimateMode GetEstimateMode(GameItem item, long totalBarter, long unitBarter)
        {
            if (!ModEntry.Enabled) return EstimateMode.Vanilla;
            bool onDemand = Options.OnDemandContainerEstimate && ReferenceEquals(item, hoverItem);
            if ((!Options.OptimizeStorageTooltip && !onDemand) || item.IsTag("IGNORE_CHILD_VALUE") ||
                GraphUtils.FindChildType<GameInventory>(item) == null)
                return EstimateMode.Vanilla;

            // Keep the native price path for live barter and unit/total quotes.
            if (onDemand)
            {
                if (OverlayHandler.current.currentBarterCharacter == null && totalBarter == unitBarter)
                    return advancedHover ? EstimateMode.OnDemand : EstimateMode.Deferred;
                ClearEstimate();
            }
            return Options.OptimizeStorageTooltip ? EstimateMode.Reuse : EstimateMode.Vanilla;
        }

        private static long GetFirstEstimate(GameItem item, EstimateMode mode)
        {
            // Let the native branch continue to purchase history even when its estimate is omitted.
            if (mode == EstimateMode.Deferred) return 1L;
            if (mode != EstimateMode.OnDemand) return CalculateCurrentEstimate(item);
            if (!currentEstimate.HasValue) currentEstimate = CalculateCurrentEstimate(item);
            return currentEstimate.Value;
        }

        private static long GetRepeatedEstimate(GameItem item, EstimateMode mode, long value)
        {
            if (mode == EstimateMode.Deferred) return 0L;
            return mode == EstimateMode.Vanilla ? CalculateCurrentEstimate(item) : value;
        }

        private static long CalculateCurrentEstimate(GameItem item) =>
            item.GetCurrentValue(useRetailMarkup: false, withChild: true, includeEvents: true, forceMarkup: false, 0L);

        private static long GetTooltipBaseValue(GameItem item, EstimateMode mode)
        {
            if (mode != EstimateMode.OnDemand) return item.GetBaseValue();
            if (!baseEstimate.HasValue) baseEstimate = item.GetBaseValue();
            return baseEstimate.Value;
        }
    }
}
