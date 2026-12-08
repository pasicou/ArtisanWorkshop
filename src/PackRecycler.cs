using System;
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
        [ThreadStatic] private static Cycle current;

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
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackRecycler), name);

        private static IEnumerable<CodeInstruction> ExpandInput(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            MethodInfo getter = AccessTools.PropertyGetter(typeof(GameInventory), nameof(GameInventory.childItems));
            var matches = new List<CodeInstruction>();
            for (int i = 1; i + 1 < code.Count; i++)
            {
                if (code[i - 1].opcode == OpCodes.Ldarg_3 && code[i].Calls(getter) &&
                    code[i + 1].operand is MethodInfo copy && copy.DeclaringType == typeof(Enumerable) &&
                    copy.Name == nameof(Enumerable.ToList) && copy.ReturnType == typeof(List<GameItem>))
                    matches.Add(code[i]);
            }
            if (matches.Count != 1) throw new InvalidOperationException("Recycler night input search has changed.");
            matches[0].opcode = OpCodes.Call;
            matches[0].operand = AccessTools.Method(typeof(PackRecycler), nameof(Snapshot));
            return code;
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

        private static List<GameItem> Snapshot(GameInventory inventory)
        {
            var items = inventory.childItems;
            if (current == null || !items.Any(item => item != null && SealedPacks.IsRegisteredSealedId(item.identifier)))
                return items;
            var result = new List<GameItem>(items.Count);
            foreach (GameItem item in items)
            {
                if (!MachinePackInput.TryOpen(item, out var pack))
                {
                    result.Add(item);
                    continue;
                }
                foreach (var entry in pack.Entries)
                {
                    if (entry.Quantity <= 0 || !TryCreateRecyclable(entry, out var first)) continue;
                    Add(first, pack, entry, result);
                    for (int i = 1; i < entry.Quantity; i++)
                    {
                        GameItem next = SealedPacks.InstantiateEntry(entry);
                        if (next is GameItemElement element) Add(element, pack, entry, result);
                        else next?.Destroy();
                    }
                }
            }
            return result;
        }

        private static void Add(GameItemElement item, MachinePackInput pack, SealedPacks.SealedEntry entry,
            List<GameItem> result)
        {
            current.Ingredients.Add(new Ingredient { Item = item, Pack = pack, Entry = entry, InitialUnits = item.unitCount });
            result.Add(item);
        }

        private static void AllowSealedInput(GameItem __0, GameInventory __1, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || SaveManager.IsDecoding || __0 == null ||
                !GeneralHelper.IsItemOwned(__0) || !SealedPacks.IsRegisteredSealedId(__0.identifier) ||
                !SealedPacks.TryGetPayload(__0, out var payload)) return;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || !TryCreateRecyclable(entry, out var probe)) continue;
                probe.Destroy();
                __result = true;
                return;
            }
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
