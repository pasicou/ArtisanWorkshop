using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackRecycler
    {
        private const string PatchId = ModEntry.Id + ".pack_recycler";
        private static Harmony harmony;
        private static MethodInfo findRecipe;
        private static MethodInfo nativePortion;
        private static Func<GameItem, object> nativeFindRecipe;
        [ThreadStatic] private static Cycle current;

        private sealed class Cycle
        {
            internal GameItem Shell;
            internal object Recipe;
            internal int Units;
            internal int Consumed;
        }

        internal static void Install()
        {
            if (harmony != null) return;
            // The original recycler on older game builds can have a different factory and no night hook.
            var recycler = ModReflect.FindType("RecyclerHelper");
            if (recycler == null) return;
            var run = ModReflect.Target(recycler, "RunNight", new[]
            {
                typeof(GameItem), typeof(GameSlotInventory), typeof(GameInventory), typeof(GameInventory), typeof(GameInventory)
            }) as MethodInfo;
            var enter = ModReflect.Target(recycler, "MayEnterInput", new[] { typeof(GameItem), typeof(GameInventory) }) as MethodInfo;
            findRecipe = ModReflect.Target(recycler, "FindRecipe", new[] { typeof(GameItem) }) as MethodInfo;
            if (run == null || !run.IsStatic || run.ReturnType != typeof(void) ||
                enter == null || !enter.IsStatic || enter.ReturnType != typeof(bool) ||
                findRecipe == null || !findRecipe.IsStatic || findRecipe.ReturnType.IsValueType) return;

            nativeFindRecipe = (Func<GameItem, object>)Delegate.CreateDelegate(typeof(Func<GameItem, object>), findRecipe);
            nativePortion = ModReflect.Target(recycler, "GetPortion", new[] { findRecipe.ReturnType, typeof(GameItem) }) as MethodInfo;
            if (nativePortion == null || !nativePortion.IsStatic || nativePortion.ReturnType != typeof((int, int))) return;

            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(run, prefix: Hook(nameof(Begin)), transpiler: Hook(nameof(ExpandInput)),
                    finalizer: Hook(nameof(End)));
                patches.Patch(enter, prefix: Hook(nameof(AllowSealedInput)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackRecycler), name);

        private static IEnumerable<CodeInstruction> ExpandInput(IEnumerable<CodeInstruction> instructions, ILGenerator generator)
        {
            var code = instructions.ToList();
            MethodInfo getter = AccessTools.PropertyGetter(typeof(GameInventory), nameof(GameInventory.childItems));
            Type nativeEnumerator = typeof(List<GameItem>.Enumerator);
            var enumerators = new List<int>();
            for (int i = 1; i + 3 < code.Count; i++)
            {
                if (code[i - 1].opcode == OpCodes.Ldarg_3 && code[i].Calls(getter) &&
                    code[i + 1].operand is MethodInfo copy && copy.DeclaringType == typeof(Enumerable) &&
                    copy.Name == nameof(Enumerable.ToList) && copy.ReturnType == typeof(List<GameItem>) &&
                    IsCall(code[i + 2], typeof(List<GameItem>), nameof(List<GameItem>.GetEnumerator), nativeEnumerator) &&
                    (code[i + 3].opcode == OpCodes.Stloc_S || code[i + 3].opcode == OpCodes.Stloc) &&
                    code[i + 3].operand is LocalBuilder local && local.LocalType == nativeEnumerator)
                    enumerators.Add(i);
            }
            if (enumerators.Count != 1) throw new InvalidOperationException("Recycler night input search has changed.");

            int first = enumerators[0];
            var original = (LocalBuilder)code[first + 3].operand;
            var addresses = Enumerable.Range(0, code.Count).Where(index =>
                code[index].operand is LocalBuilder local && local.LocalIndex == original.LocalIndex &&
                index != first + 3).ToArray();
            if (addresses.Length != 3 ||
                addresses.Any(index => index + 2 >= code.Count ||
                    (code[index].opcode != OpCodes.Ldloca_S && code[index].opcode != OpCodes.Ldloca)) ||
                !IsCall(code[addresses[0] + 1], nativeEnumerator, "get_Current", typeof(GameItem)) ||
                !IsCall(code[addresses[1] + 1], nativeEnumerator, nameof(IEnumerator<GameItem>.MoveNext), typeof(bool)) ||
                code[addresses[2] + 1].opcode != OpCodes.Constrained ||
                !Equals(code[addresses[2] + 1].operand, nativeEnumerator) ||
                !IsCall(code[addresses[2] + 2], typeof(IDisposable), nameof(IDisposable.Dispose), typeof(void)))
                throw new InvalidOperationException("Recycler night input iteration has changed.");

            // Use the existing shell as an iteration marker; the native loop still controls power, yield and output.
            var lazy = generator.DeclareLocal(typeof(IEnumerator<GameItem>));
            Rewrite(code[first], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), nameof(EnumerateInput)));
            Rewrite(code[first + 1], OpCodes.Nop);
            Rewrite(code[first + 2], OpCodes.Nop);
            Rewrite(code[first + 3], OpCodes.Stloc, lazy);
            foreach (int address in addresses) Rewrite(code[address], OpCodes.Ldloc, lazy);
            Rewrite(code[addresses[0] + 1], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), nameof(ReadCurrent)));
            Rewrite(code[addresses[1] + 1], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), nameof(MoveNext)));
            Rewrite(code[addresses[2] + 1], OpCodes.Nop);
            ReplaceCall(findRecipe, nameof(FindInputRecipe), findRecipe.ReturnType);
            ReplaceCall(AccessTools.PropertyGetter(typeof(GameItem), nameof(GameItem.unitCount)), nameof(GetInputUnits));
            ReplaceCall(AccessTools.Method(typeof(GraphUtils), nameof(GraphUtils.TryDestroyAll),
                new[] { typeof(List<GameItem>), typeof(int) }), nameof(ConsumeInput));
            ReplaceCall(nativePortion, nameof(ReadPortion));
            return code;

            void ReplaceCall(MethodInfo method, string wrapper, Type cast = null)
            {
                var matched = method == null ? null : code.Where(instruction => instruction.Calls(method)).ToList();
                if (matched?.Count != 1)
                    throw new InvalidOperationException("Recycler night input call has changed: " + wrapper);
                Rewrite(matched[0], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), wrapper));
                if (cast != null) code.Insert(code.IndexOf(matched[0]) + 1, new CodeInstruction(OpCodes.Castclass, cast));
            }

        }

        private static bool IsCall(CodeInstruction instruction, Type type, string name, Type returns) =>
            (instruction.opcode == OpCodes.Call || instruction.opcode == OpCodes.Callvirt) &&
            instruction.operand is MethodInfo method && method.DeclaringType == type &&
            method.Name == name && method.ReturnType == returns && method.GetParameters().Length == 0;

        private static GameItem ReadCurrent(IEnumerator<GameItem> items) => items.Current;

        private static bool MoveNext(IEnumerator<GameItem> items) => items.MoveNext();

        private static void Rewrite(CodeInstruction instruction, OpCode opcode, object operand = null)
        {
            instruction.opcode = opcode;
            instruction.operand = operand;
        }

        private static void Begin(out Cycle __state)
        {
            __state = current;
            current = ModEntry.Enabled && !SaveManager.IsDecoding ? new Cycle() : null;
        }

        private static void End(Cycle __state) => current = __state;

        private static bool IsCurrentShell(GameItem item) => item != null && ReferenceEquals(current?.Shell, item);

        private static object FindInputRecipe(GameItem item) =>
            IsCurrentShell(item) ? current.Recipe : nativeFindRecipe(item);

        private static int GetInputUnits(GameItem item) =>
            IsCurrentShell(item) ? current.Units : item.unitCount;

        private static (int part, int whole) ReadPortion(object recipe, GameItem item) =>
            IsCurrentShell(item) ? (1, 1) : ((int, int))nativePortion.Invoke(null, new[] { recipe, item });

        private static int ConsumeInput(List<GameItem> items, int count)
        {
            if (items.Count != 1 || !IsCurrentShell(items[0])) return GraphUtils.TryDestroyAll(items, count);
            current.Consumed += count;
            return 0;
        }

        private static IEnumerator<GameItem> EnumerateInput(GameInventory inventory)
        {
            var items = inventory.childItems.ToList();
            if (current == null || !items.Any(item => item != null && SealedPacks.IsRegisteredSealedId(item.identifier)))
                return items.GetEnumerator();
            return ExpandAtUse(items, current).GetEnumerator();
        }

        private static IEnumerable<GameItem> ExpandAtUse(List<GameItem> items, Cycle cycle)
        {
            foreach (GameItem item in items)
            {
                if (item == null || !SealedPacks.IsRegisteredSealedId(item.identifier))
                {
                    yield return item;
                    continue;
                }
                if (!MachinePackInput.TryOpen(item, out var pack)) continue;
                try
                {
                    foreach (var entry in pack.Entries.ToArray())
                    {
                        object recipe = FindStoredRecipe(entry);
                        if (recipe == null) continue;
                        cycle.Shell = item;
                        cycle.Recipe = recipe;
                        cycle.Units = (int)Math.Min(int.MaxValue, (long)entry.Quantity * entry.UnitCount);
                        cycle.Consumed = 0;
                        try
                        {
                            yield return item;
                        }
                        finally
                        {
                            cycle.Shell = null;
                            pack.ConsumeUnits(entry, cycle.Consumed);
                        }
                    }
                }
                finally
                {
                    pack.Finish();
                }
            }
        }

        private static bool AllowSealedInput(GameItem __0, ref bool __result)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || __0 == null ||
                !SealedPacks.IsRegisteredSealedId(__0.identifier)) return true;
            __result = GeneralHelper.IsItemOwned(__0) && MachinePackInput.TryRead(__0, out var pack) &&
                pack.Any(_ => false, entry => FindStoredRecipe(entry) != null);
            return false;
        }

        private static object FindStoredRecipe(SealedPacks.SealedEntry entry)
        {
            if (entry.Quantity <= 0 || entry.UnitCount <= 0 || entry.Descendants != null ||
                !MachinePackInput.TryGetStoredTag(entry, "RELOAD_COMPONENT_TAG", out var reload) ||
                reload?.Enabled == true) return null;
            string id = entry.Identifier == "glass_shard_shiv" ? "glass_shard" : entry.Identifier;
            if (id != "glass_shard" && id != "junk") return null;
            if (!(ModReflect.GetStatic(findRecipe.DeclaringType, "Recipes") is IEnumerable recipes)) return null;
            foreach (object recipe in recipes)
            {
                // These two audited native predicates only compare identifiers. Any earlier unknown
                // predicate could win against the same entry, so leave the material untouched.
                if (recipe == null || !(ModReflect.Get(recipe, "accepts") is Delegate accepts) ||
                    accepts.GetInvocationList().Length != 1 ||
                    accepts.Method.DeclaringType?.DeclaringType != findRecipe.DeclaringType) return null;
                string nativeId = ModReflect.Get(recipe, "id") as string;
                if (nativeId != "glass_shard" && nativeId != "junk") return null;
                if (nativeId == id) return ModReflect.Get(recipe, "portion") == null ? recipe : null;
            }
            return null;
        }
    }
}
