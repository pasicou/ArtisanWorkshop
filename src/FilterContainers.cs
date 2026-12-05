using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class FilterContainers
    {
        private const string PatchId = ModEntry.Id + ".filter_containers";
        private const string RasPatchId = ModEntry.Id + ".ras_tank_upgrade";
        private static readonly ConditionalWeakTable<GameItem, GameSlotInventory[]> Banks =
            new ConditionalWeakTable<GameItem, GameSlotInventory[]>();
        private static Harmony harmony;
        private static Harmony rasHarmony;

        internal static bool HasFilterBank(GameItem item) => Banks.TryGetValue(item, out _);

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                var transpiler = new HarmonyMethod(typeof(FilterContainers), nameof(ChainFilters));
                patches.Patch(AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.AddWater)),
                    transpiler: transpiler);
                patches.Patch(AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.TransferLiquid)),
                    transpiler: transpiler);
                var factory = new HarmonyMethod(typeof(FilterContainers), nameof(OnContainerCreated));
                patches.Patch(AccessTools.Method(typeof(FoodItemDirectory), "WaterJug"), postfix: factory);
                patches.Patch(AccessTools.Method(typeof(WaterTankHelper), nameof(WaterTankHelper.Create)),
                    postfix: factory);
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void InstallRasUpgrade()
        {
            if (rasHarmony != null) return;
            var patches = new Harmony(RasPatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(WaterTankHelper), nameof(WaterTankHelper.IsTank)),
                    postfix: new HarmonyMethod(typeof(FilterContainers), nameof(AllowRasTankUpgrade)));
                rasHarmony = patches;
            }
            catch
            {
                patches.UnpatchAll(RasPatchId);
                throw;
            }
        }

        internal static bool IsInstalled => harmony != null;

        internal static void AttachToStoreItems()
        {
            if (harmony == null) return;
            foreach (GameItem item in StoreItems())
                OnContainerCreated(item);
        }

        internal static void Uninstall()
        {
            if (harmony == null) return;
            harmony.UnpatchAll(PatchId);
            harmony = null;
            foreach (GameItem item in StoreItems())
            {
                if (!Banks.TryGetValue(item, out var slots) || slots.Any(slot => slot.childItem != null))
                    continue;
                item.CloseContentWindow();
                item.SetContentWindow(null);
                Banks.Remove(item);
            }
        }

        internal static void UninstallRasUpgrade()
        {
            if (rasHarmony == null) return;
            rasHarmony.UnpatchAll(RasPatchId);
            rasHarmony = null;
        }

        private static List<GameItem> StoreItems() =>
            PlayerStore.Instance == null || EmporiumEntry.Instance == null
                ? new List<GameItem>()
                : PlayerStore.Instance.FindAllItem(isOwn: false);

        private static void AllowRasTankUpgrade(GameItem item, ref bool __result)
        {
            // The scrap and ingot handlers share this predicate with WaterTankHelper.CanUpgrade.
            __result |= item != null && item.IsID("ras_water_tank");
        }

        private static void OnContainerCreated(GameItem __result)
        {
            int count = __result.identifier == "water_jug" ? 2 : __result.identifier == "water_tank" ? 3 : 0;
            if (count == 0 || __result.contentWindow != null) return;

            var slots = new GameSlotInventory[count];
            var grid = new GridPixelElement(count, 1);
            for (int i = 0; i < count; i++)
            {
                var slot = new GameSlotInventory().SetMachineryStyle();
                slot.mayInventoryAddItemFunc = (filter, _) =>
                    ModEntry.Enabled && GeneralHelper.IsItemOwned(__result, filter) && filter.IsTag("WATER_FILTER");
                slot.SetBackgroundFadeSprite("Items/items_amenities", "water_filter");
                slots[i] = slot;
                grid.Attach(slot, i, 0, 5, 5);
            }
            var window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.Panel(LocHelper.GetLocalizedMechanic("mech_ras_label_filters"), grid, "filters"));
            __result.SetContentWindow(window);
            Banks.Add(__result, slots);
        }

        private static GameItem FirstFilter(GameItem container)
        {
            if (!Banks.TryGetValue(container, out var slots)) return WaterHelper.GetFilterItem(container);
            return slots.Select(slot => slot.childItem).FirstOrDefault(item => item != null);
        }

        private static int FilterIncoming(string identifier, int amount, GameItem source, GameItem first,
            GameItem target)
        {
            if (!Banks.TryGetValue(target, out var slots))
                return WaterHelper.HandleFilter(identifier, amount, source, first);
            if (identifier == "water") return amount;

            foreach (GameSlotInventory slot in slots)
            {
                if (amount <= 0) break;
                if (slot.childItem != null)
                    amount = WaterHelper.HandleFilter(identifier, amount, source, slot.childItem);
            }
            return amount;
        }

        private static IEnumerable<CodeInstruction> ChainFilters(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            var code = instructions.ToList();
            var get = AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.GetFilterItem));
            var filter = AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.HandleFilter));
            if (code.Count(instruction => instruction.Calls(get)) != 1 ||
                code.Count(instruction => instruction.Calls(filter)) != 1)
                throw new InvalidOperationException("Unexpected filter calls in " + original.Name);

            // Both vanilla methods are static. TransferLiquid takes its destination as the second argument.
            var loadTarget = original.Name == nameof(WaterHelper.TransferLiquid) ? OpCodes.Ldarg_1 : OpCodes.Ldarg_0;
            foreach (CodeInstruction instruction in code)
            {
                if (instruction.Calls(get))
                    instruction.operand = AccessTools.Method(typeof(FilterContainers), nameof(FirstFilter));
                if (instruction.Calls(filter))
                {
                    var load = new CodeInstruction(loadTarget);
                    load.labels.AddRange(instruction.labels);
                    instruction.labels.Clear();
                    yield return load;
                    instruction.operand = AccessTools.Method(typeof(FilterContainers), nameof(FilterIncoming));
                }
                yield return instruction;
            }
        }
    }
}
