using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackFurnace
    {
        private const string PatchId = ModEntry.Id + ".pack_furnace";
        private const string Ore = "common_ore";
        private const string Scrap = "scrap_metal";
        private const string Junk = "junk";
        private const string Ingot = "metal_ingot";
        private static Harmony harmony;
        private static MethodInfo cycle;
        private static Func<GameItem, string, int> countNativeUnits;
        private static Action<GameItem> consumeNativeUnit;

        private sealed class Ingredient
        {
            internal GameItem Item;
            internal MachinePackInput Pack;
            internal SealedPacks.SealedEntry Entry;
            internal int Quantity;

            internal void Consume(int count)
            {
                if (Pack != null) Pack.Consume(Entry, count);
                else if (consumeNativeUnit == null) Item.Destroy();
                else
                    for (int i = 0; i < count; i++) consumeNativeUnit(Item);
            }
        }

        internal static MethodInfo FindCycle() =>
            WorkshopChemistry.FindCallbackWithCall(
                AccessTools.Method(typeof(MachineFurnace), nameof(MachineFurnace.Furnace)),
                AccessTools.Method(typeof(IngotPurityHelper), nameof(IngotPurityHelper.SetPurityFromInput)));

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                cycle = FindCycle();
                var body = PatchProcessor.GetOriginalInstructions(cycle);
                var search = AccessTools.Method(typeof(GraphUtils), nameof(GraphUtils.FindAllChildrenType),
                    generics: new[] { typeof(GameItem) });
                var compactor = ModReflect.FindType("MaterialCompactorHelper");
                var count = compactor == null ? null :
                    ModReflect.Target(compactor, "CountUnits", new[] { typeof(List<GameItem>), typeof(string) }) as MethodInfo;
                var consume = compactor == null ? null :
                    ModReflect.Target(compactor, "ConsumeInput", new[] { typeof(GameItem) }) as MethodInfo;
                if (body.Count(instruction => instruction.Calls(search)) != 3)
                    throw new InvalidOperationException("The furnace ingredient searches have changed.");

                countNativeUnits = null;
                consumeNativeUnit = null;
                if (count != null && body.Any(instruction => instruction.Calls(count)))
                {
                    countNativeUnits = (Func<GameItem, string, int>)Delegate.CreateDelegate(
                        typeof(Func<GameItem, string, int>),
                        ModReflect.Target(compactor, "UnitsOf", new[] { typeof(GameItem), typeof(string) }) as MethodInfo);
                    consumeNativeUnit = (Action<GameItem>)Delegate.CreateDelegate(typeof(Action<GameItem>), consume);
                }

                patches.Patch(cycle, prefix: new HarmonyMethod(typeof(PackFurnace), nameof(RunWithPacks))
                {
                    priority = Priority.Last
                });
                patches.Patch(AccessTools.Method(typeof(MachineFurnace), nameof(MachineFurnace.Furnace)),
                    postfix: new HarmonyMethod(typeof(PackFurnace), nameof(AllowPacksInFurnace)));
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

        private static bool CanUsePackedInputs =>
            cycle != null && Harmony.GetPatchInfo(cycle)?.Transpilers.All(patch => patch.owner == PatchId) == true;

        private static bool IsLooseMaterial(SealedPacks.SealedEntry entry, string id) =>
            entry.Quantity > 0 && entry.UnitCount > 0 && entry.Descendants == null && entry.Identifier == id;

        private static void AllowPacksInFurnace(GameItem __result)
        {
            if (!(MachineHelper.GetBodyStorage(__result, 2) is GameInventory input)) return;
            var native = input.mayInventoryAddItemFunc;
            input.mayInventoryAddItemFunc = (item, inventory) =>
            {
                if (native != null && native.InvokeAllReduce(item, inventory, InvokeFuncExtensions.BoolReduceOR))
                    return true;
                if (!ModEntry.Enabled || SaveManager.IsDecoding || item == null || !GeneralHelper.IsItemOwned(item) ||
                    native == null || !MachinePackInput.TryRead(item, out var pack)) return false;

                bool canUseSealed = CanUsePackedInputs;
                return pack.Any(
                    child => (child.IsID(Ore) || child.IsID(Scrap) || child.IsID(Junk)) &&
                        native.InvokeAllReduce(child, inventory, InvokeFuncExtensions.BoolReduceOR),
                    entry => canUseSealed && (IsLooseMaterial(entry, Ore) || IsLooseMaterial(entry, Scrap) ||
                        (IsLooseMaterial(entry, Junk) && MachineHelper.GetBodyStorage(__result, 1) is GameInventory modules &&
                         MachineFurnace.HaveJunkModule(modules))));
            };
        }

        private static List<(Ingredient input, int count)> Select(
            IEnumerable<Ingredient> candidates, int needed, bool fromEnd)
        {
            var selected = new List<(Ingredient, int)>();
            if (fromEnd) candidates = candidates.Reverse();
            foreach (var candidate in candidates)
            {
                if (needed == 0) break;
                int count = Math.Min(needed, candidate.Quantity);
                selected.Add((candidate, count));
                needed -= count;
            }
            return selected;
        }

        private static List<Ingredient> Collect(List<GameItem> items, string id, Dictionary<GameItem, MachinePackInput> packs)
        {
            var candidates = new List<Ingredient>();
            foreach (GameItem item in items)
            {
                if (packs.TryGetValue(item, out var pack))
                {
                    foreach (var entry in pack.Entries)
                        if (IsLooseMaterial(entry, id))
                            candidates.Add(new Ingredient { Pack = pack, Entry = entry, Quantity = entry.Quantity });
                    continue;
                }
                int count = id != Ore && countNativeUnits != null ? countNativeUnits(item, id) : (item.IsID(id) ? 1 : 0);
                if (count > 0) candidates.Add(new Ingredient { Item = item, Quantity = count });
            }
            return candidates;
        }

        internal static int CountOre(GameInventory input)
        {
            if (!ModEntry.Enabled || !CanUsePackedInputs)
                return GraphUtils.FindAllChildrenType<GameItem>(input, item => item.IsID(Ore)).Count;
            var items = GraphUtils.FindAllChildrenType<GameItem>(input);
            return Collect(items, Ore, OpenPacks(items)).Sum(candidate => candidate.Quantity);
        }

        private static Dictionary<GameItem, MachinePackInput> OpenPacks(List<GameItem> items)
        {
            var packs = new Dictionary<GameItem, MachinePackInput>();
            foreach (GameItem item in items)
                if (MachinePackInput.TryOpen(item, out var pack)) packs.Add(item, pack);
            return packs;
        }

        private static bool RunWithPacks(GameItem __0)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !CanUsePackedInputs ||
                !(MachineHelper.GetBodyStorage(__0, 2) is GameInventory input) ||
                !(MachineHelper.GetBodyStorage(__0, 1) is GameInventory modules) ||
                !(MachineHelper.GetBodyStorage(__0, 3) is GameInventory output) ||
                !(MachineHelper.GetBodyStorage(__0, 0) is GameSlotInventory battery)) return true;

            var items = GraphUtils.FindAllChildrenType<GameItem>(input);
            var packs = OpenPacks(items);
            if (packs.Count == 0) return true;
            var ore = Collect(items, Ore, packs);
            var scrap = Collect(items, Scrap, packs);
            bool blast = GraphUtils.FindChildType<GameItem>(modules, item => item.IsID("furnace_module_blast")) != null;
            int required = blast ? 3 : 2;
            var selectedOre = Select(ore, required, true);
            selectedOre.Reverse();
            int oreCount = selectedOre.Sum(part => part.count);
            var selected = Select(scrap, required - oreCount, true);
            if (consumeNativeUnit == null) selected.Reverse();
            selected.AddRange(selectedOre);
            bool enoughOreAndScrap = selected.Sum(part => part.count) == required;
            var junk = MachineFurnace.HaveJunkModule(modules)
                ? Select(Collect(items, Junk, packs), 6, false)
                : new List<(Ingredient input, int count)>();
            bool enoughJunk = junk.Sum(part => part.count) == 6;
            if ((!enoughOreAndScrap || !selected.Any(part => part.input.Pack != null)) &&
                (!enoughJunk || !junk.Any(part => part.input.Pack != null))) return true;

            // Match the native output gate, including the ingot slot check before junk mode.
            var oldFilter = output.mayInventoryAddItemFunc;
            output.mayInventoryAddItemFunc = (item, _) => GeneralHelper.IsItemOwned(item) && item.IsGameItemType("MATERIAL");
            var touched = new HashSet<MachinePackInput>();
            try
            {
                if (!CanOutput(output, Ingot) || battery.childItem == null) return false;
                int power = MachineryHelper.GetMachinePowerUsage(__0);
                if (enoughOreAndScrap && PowerHelper.DrawPowerSource(battery.childItem, power))
                {
                    int quality = MachineryHelper.GetCurrentQualityBonus(__0) / 100 - (blast ? 1 : 0);
                    if (GraphUtils.FindChildType<GameItem>(input, item => item.IsID("advanced_flux_agent")) != null)
                        quality = Math.Max(quality, 1);
                    else if (quality < 1 && GraphUtils.FindChildType<GameItem>(input, item => item.IsID("flux_agent")) is GameItem flux)
                    {
                        quality = 1;
                        flux.Destroy();
                    }
                    string purity = IngotPurityHelper.GetPurityConst("INGOT_PURITY_LOW", 2 * oreCount / required + quality);
                    for (int i = 0; i < (blast ? 2 : 1); i++)
                        AddOutput(output, Ingot, purity);
                    Consume(selected, touched);
                }
                else if (enoughJunk && CanOutput(output, Scrap) && PowerHelper.DrawPowerSource(battery.childItem, power))
                {
                    Consume(junk, touched);
                    for (int i = 0; i < 4; i++) AddOutput(output, Scrap);
                }
                else return false;
                MachineHelper.OnMachineActioned(__0, modules);
                return false;
            }
            finally
            {
                output.mayInventoryAddItemFunc = oldFilter;
                foreach (MachinePackInput pack in touched) pack.Finish();
            }
        }

        private static bool CanOutput(GameInventory output, string id)
        {
            GameItem sample = DirectoryMaster.Item(id);
            try
            {
                return GraphUtils.CanAccept(output, sample);
            }
            finally
            {
                sample.Destroy();
            }
        }

        private static void AddOutput(GameInventory output, string id, string purity = null)
        {
            GameItem item = DirectoryMaster.Item(id);
            if (purity != null) IngotPurityHelper.SetPurity(item, purity);
            if (consumeNativeUnit != null) GraphUtils.EmporiumTryAdd(output, item);
            else GraphUtils.TryAcceptAllOrDestroy(output, item, "furnace output full");
        }

        private static void Consume(List<(Ingredient input, int count)> selection, HashSet<MachinePackInput> touched)
        {
            foreach (var part in selection)
            {
                if (part.input.Pack != null) touched.Add(part.input.Pack);
                part.input.Consume(part.count);
            }
        }
    }
}
