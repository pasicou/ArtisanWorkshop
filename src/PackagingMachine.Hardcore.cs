using System;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        private const long HardcorePrice = 550;
        private const int PowerPerPack = 2;
        private const int HardcoreStartingSize = 6;
        private const int MaxUpgradeLevel = 8;
        private const string UpgradeLevelTag = "artisan_workshop_packaging_capacity_level";
        private static readonly ConditionalWeakTable<GameItem, PackagingMachine> HardcoreMachines =
            new ConditionalWeakTable<GameItem, PackagingMachine>();

        private readonly GameSlotInventory battery;

        private static string Description(bool hardcore) => hardcore
            ? ModEntry.Text("每包耗电 2 点。对机身使用金属锭可同时扩大投料区和成品区。",
                "Uses 2 power per pack. Use a Metal Ingot on the machine to expand both grids.")
            : ModEntry.Text("放入可打包的商品，再点击打包。", "Load compatible goods, then press Pack.");

        private void ConfigureHardcore(MachineryButton button)
        {
            HardcoreMachines.Add(machine, this);
            MachineHelper.SetupBatterySlot(battery, machine);
            var acceptsPowerSource = battery.mayInventoryAddItemFunc;
            battery.mayInventoryAddItemFunc = (item, slot) => UsesStoredEnergy(item) && acceptsPowerSource(item, slot);
            button.SetDescription(ModEntry.Text("打包需要可供电的电池，每包耗电 2 点。",
                "Insert a battery with at least 2 energy per pack."));
        }

        // Converters and hypertech batteries can supply power without consuming stored energy.
        private static bool UsesStoredEnergy(GameItem item) => item != null &&
            !CurrentConverterHelper.IsCurrentConverter(item) && !HypertechBatteryHelper.IsHypertechBattery(item);

        private bool HasPower() => !Options.HardcorePackingActive ||
            (UsesStoredEnergy(battery.childItem) && PowerHelper.CanDrawPowerSource(battery.childItem, PowerPerPack));

        private bool PayForPack()
        {
            if (!Options.HardcorePackingActive) return true;
            GameItem powerSource = battery.childItem;
            return UsesStoredEnergy(powerSource) && PowerHelper.DrawPowerSource(powerSource, PowerPerPack);
        }

        private int UpgradeLevel => Math.Max(0, Math.Min(MaxUpgradeLevel, machine.GetTagReadonly(UpgradeLevelTag).GetInt()));

        private void ApplyLevel(int level)
        {
            // Every fourth step adds rows. Other steps add columns.
            int rowUpgrades = level / 4;
            int width = HardcoreStartingSize + (level - rowUpgrades) * 2;
            int height = HardcoreStartingSize + rowUpgrades * 2;
            input.SetShape(width, height);
            output.SetShape(width, height);
            ((MachineryPanelRow)machine.contentWindow.childElement).Validate();
        }

        private bool CanUpgrade(GameItem ingot) => ModEntry.Enabled && Options.HardcorePackingActive &&
            !SaveManager.IsDecoding && UpgradeLevel < MaxUpgradeLevel && ingot != null &&
            ingot.IsID("metal_ingot") && GeneralHelper.IsItemEffectivelyOwned(ingot) &&
            GeneralHelper.IsItemEffectivelyOwned(machine) && ingot.MaxNumRemove() > 0;

        private void Upgrade(GameItem ingot)
        {
            if (!CanUpgrade(ingot)) return;
            int level = UpgradeLevel + 1;
            ApplyLevel(level);
            machine.ModifyTag(UpgradeLevelTag, state => state.Enable().SetInt(level));
            if (ingot.unitCount == 1) ingot.Destroy();
            else ingot.GetSplitItem(1).Destroy();
        }

        [HarmonyPatch(typeof(StorageExpansionHelper), nameof(StorageExpansionHelper.RestoreTabs))]
        private static class RestorePackingMachine
        {
            private static void Postfix(GameItem item)
            {
                if (!ModEntry.Enabled || item == null || !item.IsID(Id)) return;
                bool hardcore = HardcoreMachines.TryGetValue(item, out PackagingMachine instance);
                // SaveManager has restored the item tags but has yet to attach the saved contents.
                if (hardcore)
                {
                    int level = instance.UpgradeLevel;
                    if (level > 0) instance.ApplyLevel(level);
                    item.EnableTag(MachineHelper.MACHINE_RECHARGABLE_TAG);
                }
                else item.DisableTag(MachineHelper.MACHINE_RECHARGABLE_TAG);
                item.shortDescription = Description(hardcore);
                item.unitValue = hardcore ? HardcorePrice : Price;
            }
        }

        [HarmonyPatch(typeof(MachineHelper), nameof(MachineHelper.GetBatterySlot))]
        private static class PackingBatterySlot
        {
            private static void Postfix(GameItem machine, ref GameSlotInventory __result)
            {
                // Keep the input and output storage indices used by existing saves.
                if (__result == null && Options.HardcorePackingActive && machine != null &&
                    HardcoreMachines.TryGetValue(machine, out PackagingMachine instance))
                    __result = instance.battery;
            }
        }

        [HarmonyPatch(typeof(MaterialDirectory), nameof(MaterialDirectory.CanIngotTarget))]
        private static class CanTargetPackingMachine
        {
            private static void Postfix(GameItem source, GameItem target, ref bool __result)
            {
                if (!__result && Options.HardcorePackingActive && target != null &&
                    HardcoreMachines.TryGetValue(target, out PackagingMachine instance))
                    __result = instance.CanUpgrade(source);
            }
        }

        [HarmonyPatch(typeof(MaterialDirectory), nameof(MaterialDirectory.OnIngotTarget))]
        private static class TargetPackingMachine
        {
            private static void Postfix(GameItem source, GameItem target)
            {
                if (Options.HardcorePackingActive && target != null &&
                    HardcoreMachines.TryGetValue(target, out PackagingMachine instance))
                    instance.Upgrade(source);
            }
        }
    }
}
