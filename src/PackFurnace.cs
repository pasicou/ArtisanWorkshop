using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackFurnace
    {
        private const string PatchId = ModEntry.Id + ".pack_furnace";
        private static Harmony harmony;
        [ThreadStatic] private static FurnaceInput current;

        private sealed class FurnaceInput
        {
            internal FurnaceInput Previous;
            internal GameInventory Inventory;
            internal readonly List<MachinePackInput> Packs = new List<MachinePackInput>();
            internal readonly List<Ingredient> Ingredients = new List<Ingredient>();
            internal bool Prepared;
        }

        private sealed class Ingredient
        {
            internal GameItemElement Item;
            internal MachinePackInput Pack;
            internal SealedPacks.SealedEntry Entry;
        }

        internal static MethodInfo FindCycle()
        {
            return WorkshopChemistry.FindCallbackWithCall(
                AccessTools.Method(typeof(MachineFurnace), nameof(MachineFurnace.Furnace)),
                AccessTools.Method(typeof(IngotPurityHelper), nameof(IngotPurityHelper.SetPurityFromInput)));
        }

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(FindCycle(),
                    prefix: new HarmonyMethod(typeof(PackFurnace), nameof(BeginCycle)) { priority = Priority.First },
                    transpiler: Hook(nameof(AdaptIngredientSearches)),
                    finalizer: Hook(nameof(EndCycle)));
                patches.Patch(AccessTools.Method(typeof(MachineFurnace), nameof(MachineFurnace.Furnace)),
                    postfix: Hook(nameof(AllowPacksInFurnace)));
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

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackFurnace), name);

        private static bool IsPackMaterial(string id) =>
            id == "scrap_metal" || id == "common_ore" || id == "junk";

        private static void AllowPacksInFurnace(GameItem __result)
        {
            if (!(MachineHelper.GetBodyStorage(__result, 2) is GameInventory input)) return;
            var native = input.mayInventoryAddItemFunc;
            input.mayInventoryAddItemFunc = (item, inventory) =>
            {
                if (native != null && native.InvokeAllReduce(item, inventory, InvokeFuncExtensions.BoolReduceOR))
                    return true;
                if (!ModEntry.Enabled || item == null || !GeneralHelper.IsItemOwned(item) ||
                    native == null || !MachinePackInput.TryRead(item, out var pack)) return false;

                return pack.Any(
                    child => IsPackMaterial(child.identifier) &&
                        native.InvokeAllReduce(child, inventory, InvokeFuncExtensions.BoolReduceOR),
                    entry => IsPackMaterial(entry.Identifier) && AcceptsSealedEntry(entry, inventory, native));
            };
        }

        private static bool AcceptsSealedEntry(SealedPacks.SealedEntry entry, GameInventory inventory,
            Func<GameItem, GameInventory, bool> native)
        {
            GameItem probe = SealedPacks.InstantiateEntry(entry);
            if (probe == null) return false;
            try
            {
                return native.InvokeAllReduce(probe, inventory, InvokeFuncExtensions.BoolReduceOR);
            }
            finally
            {
                probe.Destroy();
            }
        }

        private static void BeginCycle(GameItem __0, out FurnaceInput __state)
        {
            __state = null;
            if (!ModEntry.Enabled || !(MachineHelper.GetBodyStorage(__0, 2) is GameInventory inventory)) return;
            foreach (GameItem item in inventory.childItems)
            {
                if (!SealedPacks.IsSealedPack(item) || !GeneralHelper.IsItemOwned(item) ||
                    !MachinePackInput.TryRead(item, out var pack)) continue;
                if (__state == null)
                    __state = new FurnaceInput { Previous = current, Inventory = inventory };
                __state.Packs.Add(pack);
            }
            if (__state != null) current = __state;
        }

        private static IEnumerable<CodeInstruction> AdaptIngredientSearches(IEnumerable<CodeInstruction> instructions)
        {
            var original = AccessTools.Method(typeof(GraphUtils), nameof(GraphUtils.FindAllChildrenType),
                generics: new[] { typeof(GameItem) });
            var replacement = AccessTools.Method(typeof(PackFurnace), nameof(FindIngredients));
            var code = new List<CodeInstruction>(instructions);
            int replaced = 0;
            foreach (CodeInstruction instruction in code)
            {
                if (!instruction.Calls(original)) continue;
                instruction.operand = replacement;
                replaced++;
            }
            if (replaced != 3)
                throw new InvalidOperationException("Expected three native furnace ingredient searches, found " + replaced);
            return code;
        }

        internal static List<GameItem> FindIngredients(GraphNodeStorage root, Func<GameItem, bool> filter,
            Func<GameItem, bool> passthrough = null)
        {
            var items = GraphUtils.FindAllChildrenType(root, filter, passthrough);
            var cycle = current;
            if (cycle == null || !ReferenceEquals(root, cycle.Inventory)) return items;

            if (!cycle.Prepared)
            {
                cycle.Prepared = true;
                foreach (MachinePackInput pack in cycle.Packs)
                foreach (var entry in pack.Entries)
                {
                    if (entry.Descendants != null || !IsPackMaterial(entry.Identifier)) continue;
                    for (int i = 0; i < entry.Quantity; i++)
                    {
                        GameItem probe = SealedPacks.InstantiateEntry(entry);
                        if (probe is GameItemElement ingredient)
                            cycle.Ingredients.Add(new Ingredient { Item = ingredient, Pack = pack, Entry = entry });
                        else
                            probe?.Destroy();
                    }
                }
            }

            // Container children are already present in the native search. Append sealed
            // contents within each native ingredient category, in input-pack order.
            foreach (Ingredient ingredient in cycle.Ingredients)
                if (!ingredient.Item.IsDestroyed() && (filter == null || filter(ingredient.Item)))
                    items.Add(ingredient.Item);
            return items;
        }

        private static void EndCycle(FurnaceInput __state)
        {
            if (__state == null) return;
            current = __state.Previous;
            // The native cycle destroys selected ore/scrap itself after deciding whether to run.
            int consumed = 0;
            foreach (Ingredient ingredient in __state.Ingredients)
            {
                if (ingredient.Item.IsDestroyed())
                {
                    ingredient.Pack.Consume(ingredient.Entry, 1);
                    consumed++;
                }
                else
                    ingredient.Item.Destroy();
            }
            foreach (MachinePackInput pack in __state.Packs)
                pack.Finish();
            if (consumed > 0) WorkshopDiagnostics.Record($"furnace consumed {consumed} sealed items");
        }
    }
}
