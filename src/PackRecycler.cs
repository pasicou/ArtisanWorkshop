using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackRecycler
    {
        private const string PatchId = ModEntry.Id + ".pack_recycler";
        private static Harmony harmony;
        private static MethodInfo findRecipe;
        private static ConditionalWeakTable<SealedPacks.SealedPayload, Admission> admissions =
            new ConditionalWeakTable<SealedPacks.SealedPayload, Admission>();
        [ThreadStatic] private static Cycle current;

        private sealed class Admission
        {
            internal string SerializedPayload;
            internal bool Allowed;
        }

        private sealed class Cycle
        {
            internal readonly List<Ingredient> Ingredients = new List<Ingredient>();
        }

        private sealed class Ingredient
        {
            internal GameItemElement Item;
            internal MachinePackInput Pack;
            internal SealedPacks.SealedEntry Entry;
            internal int InitialUnits;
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

            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(run, prefix: Hook(nameof(Begin)), transpiler: Hook(nameof(ExpandInput)),
                    finalizer: Hook(nameof(End)));
                patches.Patch(enter, postfix: Hook(nameof(AllowSealedInput)));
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
            admissions = new ConditionalWeakTable<SealedPacks.SealedPayload, Admission>();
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

            // The native foreach still controls ordering and disposal. Only materialize an entry when it reaches that item.
            var lazy = generator.DeclareLocal(typeof(IEnumerator<GameItem>));
            Rewrite(code[first], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), nameof(EnumerateInput)));
            Rewrite(code[first + 1], OpCodes.Nop);
            Rewrite(code[first + 2], OpCodes.Nop);
            Rewrite(code[first + 3], OpCodes.Stloc, lazy);
            foreach (int address in addresses) Rewrite(code[address], OpCodes.Ldloc, lazy);
            Rewrite(code[addresses[0] + 1], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), nameof(ReadCurrent)));
            Rewrite(code[addresses[1] + 1], OpCodes.Call, AccessTools.Method(typeof(PackRecycler), nameof(MoveNext)));
            Rewrite(code[addresses[2] + 1], OpCodes.Nop);
            return code;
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

        private static Exception End(Exception __exception, Cycle __state)
        {
            var completed = current;
            current = __state;
            if (completed == null) return __exception;
            var changed = new HashSet<MachinePackInput>();
            try
            {
                foreach (var part in completed.Ingredients)
                {
                    part.Pack.SettleProbe(part.Entry, part.Item, part.InitialUnits);
                    changed.Add(part.Pack);
                }
                foreach (var pack in changed) pack.Finish();
            }
            finally
            {
                foreach (var part in completed.Ingredients)
                    if (!part.Item.IsDestroyed()) part.Item.Destroy();
            }
            return __exception;
        }

        private static IEnumerator<GameItem> EnumerateInput(GameInventory inventory)
        {
            var items = inventory.childItems;
            if (current == null || !items.Any(item => item != null && SealedPacks.IsRegisteredSealedId(item.identifier)))
                return items.GetEnumerator();
            return ExpandAtUse(items, current).GetEnumerator();
        }

        private static IEnumerable<GameItem> ExpandAtUse(List<GameItem> items, Cycle cycle)
        {
            foreach (GameItem item in items)
            {
                if (!MachinePackInput.TryOpen(item, out var pack))
                {
                    yield return item;
                    continue;
                }
                foreach (var entry in pack.Entries)
                {
                    if (entry.Quantity <= 0 || !TryCreateRecyclable(entry, out var next)) continue;
                    for (int i = 0; i < entry.Quantity; i++)
                    {
                        if (i > 0)
                        {
                            GameItem restored = SealedPacks.InstantiateEntry(entry);
                            next = restored as GameItemElement;
                            if (next == null)
                            {
                                restored?.Destroy();
                                break;
                            }
                        }
                        cycle.Ingredients.Add(new Ingredient { Item = next, Pack = pack, Entry = entry, InitialUnits = next.unitCount });
                        yield return next;
                    }
                }
            }
        }

        private static void AllowSealedInput(GameItem __0, GameInventory __1, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || SaveManager.IsDecoding || __0 == null ||
                !GeneralHelper.IsItemOwned(__0) || !SealedPacks.IsRegisteredSealedId(__0.identifier) ||
                !SealedPacks.TryGetPayload(__0, out var payload)) return;
            string raw = __0.GetTagReadonly(SealedPacks.PayloadTag).GetString();
            var admission = admissions.GetValue(payload, _ => new Admission());
            if (ReferenceEquals(admission.SerializedPayload, raw) ||
                string.Equals(admission.SerializedPayload, raw, StringComparison.Ordinal))
            {
                __result = admission.Allowed;
                return;
            }
            bool allowed = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || !TryCreateRecyclable(entry, out var probe)) continue;
                probe.Destroy();
                allowed = true;
                break;
            }
            admission.SerializedPayload = raw;
            admission.Allowed = __result = allowed;
        }

        private static bool TryCreateRecyclable(SealedPacks.SealedEntry entry, out GameItemElement probe)
        {
            GameItem item = SealedPacks.InstantiateEntry(entry);
            probe = null;
            try
            {
                if (!(item is GameItemElement element) || findRecipe.Invoke(null, new object[] { item }) == null)
                    return false;
                probe = element;
                return true;
            }
            finally
            {
                if (probe == null) item?.Destroy();
            }
        }
    }
}
