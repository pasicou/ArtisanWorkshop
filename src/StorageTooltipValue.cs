using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class StorageTooltipValue
    {
        private const string PatchId = ModEntry.Id + ".storage_tooltip";
        private static readonly OpCode[] EstimateArguments =
        {
            OpCodes.Ldarg_0, OpCodes.Ldc_I4_0, OpCodes.Ldc_I4_1, OpCodes.Ldc_I4_1,
            OpCodes.Ldc_I4_0, OpCodes.Ldc_I4_0, OpCodes.Conv_I8
        };
        private static Harmony harmony;

        internal static void SetEnabled(bool enabled)
        {
            if (enabled == (harmony != null)) return;
            try
            {
                if (enabled)
                {
                    var patches = new Harmony(PatchId);
                    patches.Patch(AccessTools.Method(typeof(GameItemElement), "GetTooltipBasic", Type.EmptyTypes),
                        transpiler: new HarmonyMethod(typeof(StorageTooltipValue), nameof(ReuseEstimate))
                        {
                            priority = Priority.Last
                        });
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
                Debug.LogWarning("[ArtisanWorkshop] Could not change storage tooltip optimization: " + ex.Message);
            }
        }

        private static IEnumerable<CodeInstruction> ReuseEstimate(IEnumerable<CodeInstruction> instructions,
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
                Debug.LogWarning("[ArtisanWorkshop] Storage tooltip value calls changed; leaving the tooltip as is.");
                return code;
            }

            var value = generator.DeclareLocal(typeof(long));
            var useEstimate = AccessTools.Method(typeof(StorageTooltipValue), nameof(GetTooltipValue));
            // Work backwards to preserve the original call indexes.
            for (int i = calls.Length - 1; i > 0; i--)
            {
                var call = code[calls[i]];
                call.operand = useEstimate;
                code.Insert(calls[i], new CodeInstruction(OpCodes.Ldloc, value));
            }
            code.Insert(calls[0] + 1, new CodeInstruction(OpCodes.Dup));
            code.Insert(calls[0] + 2, new CodeInstruction(OpCodes.Stloc, value));
            return code;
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
                !code[estimateLabel].LoadsConstant("mech_tooltip_est_value") || !code[third + 6].Calls(baseValue))
                return false;

            // Only the comparison after the first value may enter the second call's block.
            var compare = code[first + 4];
            if ((compare.opcode != OpCodes.Beq && compare.opcode != OpCodes.Beq_S) ||
                !(compare.operand is Label entry) || code[secondStart].labels.Count != 1 ||
                code[secondStart].labels[0] != entry || code.Count(instruction =>
                    Equals(instruction.operand, entry) || (instruction.operand is Label[] targets && targets.Contains(entry))) != 1)
                return false;

            // There must be no other entry before either repeated call can read the local.
            return !code.Skip(first + 1).Take(4).Any(instruction => instruction.labels.Count != 0) &&
                !code.Skip(secondStart + 1).Take(third - secondStart).Any(instruction => instruction.labels.Count != 0) &&
                !code.Skip(first).Take(third - first + 1).Any(instruction => instruction.blocks.Count != 0);
        }

        private static bool IsFalseBranch(CodeInstruction instruction) =>
            instruction.opcode == OpCodes.Brfalse || instruction.opcode == OpCodes.Brfalse_S;

        private static long GetTooltipValue(GameItem item, bool useRetailMarkup, bool withChild, bool includeEvents,
            bool forceMarkup, long extraMarketMod, long value)
        {
            if (ModEntry.Enabled && Options.OptimizeStorageTooltip)
            {
                switch (item.identifier)
                {
                    case "makeshift_storage_bay":
                    case "storage_bay":
                    case "storage_bay_large":
                    case "storage_bay_gun":
                    case "storage_bay_chem":
                        return value;
                }
            }
            return item.GetCurrentValue(useRetailMarkup, withChild, includeEvents, forceMarkup, extraMarketMod);
        }
    }
}
