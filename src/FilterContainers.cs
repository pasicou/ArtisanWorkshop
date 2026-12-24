using System;
using System.Collections.Generic;
using System.Linq;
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
        // The jug or tank each filter slot belongs to.
        private static readonly ConditionalWeakTable<GameSlotInventory, GameItem> SlotOwners =
            new ConditionalWeakTable<GameSlotInventory, GameItem>();
        private static bool chaining;
        private static Harmony harmony;
        private static Harmony rasHarmony;

        internal static bool HasFilterBank(GameItem item) => Banks.TryGetValue(item, out _);

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                // Only the two small functions the game's water code calls are patched, not AddWater
                // or TransferLiquid themselves, so mods that work on those keep working.
                patches.Patch(AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.GetFilterItem)),
                    postfix: new HarmonyMethod(typeof(FilterContainers), nameof(FindFirstFilter)));
                patches.Patch(AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.HandleFilter)),
                    prefix: new HarmonyMethod(typeof(FilterContainers), nameof(FilterInOneStep)),
                    postfix: new HarmonyMethod(typeof(FilterContainers), nameof(ChainLaterFilters)));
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
                foreach (GameSlotInventory slot in slots)
                    SlotOwners.Remove(slot);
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
                SlotOwners.Add(slot, __result);
                grid.Attach(slot, i, 0, 5, 5);
            }
            var window = MachineHelper.CreateMachineryWindow(true,
                MachineHelper.Panel(LocHelper.GetLocalizedMechanic("mech_ras_label_filters"), grid, "filters"));
            __result.SetContentWindow(window);
            Banks.Add(__result, slots);
        }

        // The game asks a container for its filter before liquid goes in (AddWater, TransferLiquid):
        // a jug or tank answers with the first filter in its slots.
        private static void FindFirstFilter(GameItem game, ref GameItem __result)
        {
            if (__result == null && game != null && Banks.TryGetValue(game, out var slots))
                __result = slots.Select(slot => slot.childItem).FirstOrDefault(item => item != null);
        }

        // The game wears a filter down once per 1-2 ml removed, and each time it recomputes the item, its
        // inventory and its texts: seconds for a large filter. Same result here, with one durability change.
        private static bool FilterInOneStep(string identifier, int amount, GameItem filter, ref int __result)
        {
            if (amount <= 0 || filter == null || filter.identifier == "uv_filter" || identifier == "microbe" ||
                !filter.IsTag("WATER_FILTER"))
                return true;
            int durability = DurabilityHelper.GetRealDurability(filter);
            Liquid liquid = Liquid.Liquids.FirstOrDefault(l => l.identifier == identifier);
            if (durability <= 0 || liquid == null || liquid.filterVolumeRemoved <= 0 ||
                liquid.filterDurabilityUsage <= 0 || filter.ReadTagInt("FILTER_SIZE_TAG") > liquid.particleSize)
                return true;

            int floor = (int)(amount * liquid.filterMinimumPurity);
            int steps = Math.Min(10000, Math.Min(StepsFor(amount - floor, liquid.filterVolumeRemoved),
                StepsFor(durability, liquid.filterDurabilityUsage)));
            if (steps > 0)
                DurabilityHelper.ChangeDurability(filter, -steps * liquid.filterDurabilityUsage);
            __result = Math.Max(0, Math.Max(floor, amount - steps * liquid.filterVolumeRemoved));
            return false;
        }

        private static int StepsFor(int total, int perStep) => (int)(((long)total + perStep - 1) / perStep);

        // After a filter in a jug or tank has filtered a liquid, the filters in the later slots of
        // the same container filter what is left, one after another in slot order.
        private static void ChainLaterFilters(string identifier, GameItem sourceContainer, GameItem filter,
            ref int __result)
        {
            if (chaining || __result <= 0 || !(filter?.parentInventory is GameSlotInventory slot) ||
                !SlotOwners.TryGetValue(slot, out GameItem container) || !Banks.TryGetValue(container, out var slots))
                return;
            chaining = true;
            try
            {
                for (int i = Array.IndexOf(slots, slot) + 1; i < slots.Length && __result > 0; i++)
                {
                    if (slots[i].childItem != null)
                        __result = WaterHelper.HandleFilter(identifier, __result, sourceContainer, slots[i].childItem);
                }
            }
            finally
            {
                chaining = false;
            }
        }
    }
}
