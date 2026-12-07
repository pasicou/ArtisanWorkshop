using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        private const long HardcorePrice = 550;
        private const int PowerPerPack = 2;
        private const int HardcoreStartingSize = 6;
        private const int MaxHardcoreLevel = 8;
        private const int MaxExtraRows = 5;
        private const int MinimumIngotPurity = 9;
        private const string FilamentId = "printer_plastic";
        private const string UpgradeLevelTag = "artisan_workshop_packaging_capacity_level";
        private const string ExtraRowsTag = "artisan_workshop_packaging_capacity_extra_rows";
        private static readonly ConditionalWeakTable<GameItem, PackagingMachine> Machines =
            new ConditionalWeakTable<GameItem, PackagingMachine>();

        private readonly bool hardcore;
        private readonly GameSlotInventory battery;
        private readonly GameSlotInventory filament;
        private readonly MachineryPanel filamentPanel;
        private bool upgrading;

        private static string Description(bool hardcore) => hardcore
            ? Loc.Get("item_packaging_machine_hardcore_desc", "每包耗电 2 点。对机身使用金属锭可同时扩大投料区和成品区。",
                "Uses 2 power per pack. Use a Metal Ingot on the machine to expand both grids.")
            : Loc.Get("item_packaging_machine_desc", "放入可打包的商品，再点击打包。", "Load compatible goods, then press Pack.");

        private void ConfigureHardcore(MachineryButton button)
        {
            MachineHelper.SetupBatterySlot(battery, machine);
            battery.onSlotAddItemEndFunc += (_, __, ___) => ScheduleAutoPack();
            button.SetDescription(Loc.Get("machine_hardcore_power_desc", "打包需要可供电的电源，每包耗电 2 点。",
                "Insert a power source with at least 2 energy per pack."));
        }

        private bool HasPower() => !Options.HardcorePackingActive ||
            PowerHelper.CanDrawPowerSource(battery.childItem, PowerPerPack);

        private bool PayForPack()
        {
            if (!Options.HardcorePackingActive) return true;
            GameItem powerSource = battery.childItem;
            return powerSource != null && PowerHelper.DrawPowerSource(powerSource, PowerPerPack);
        }

        private int HardcoreLevel => Math.Max(0, Math.Min(MaxHardcoreLevel, machine.GetTagReadonly(UpgradeLevelTag).GetInt()));
        private int ExtraRows => Math.Max(0, Math.Min(MaxExtraRows, machine.GetTagReadonly(ExtraRowsTag).GetInt()));
        private bool NeedsHardcoreUpgrade => hardcore && HardcoreLevel < MaxHardcoreLevel;
        private bool HasUpgrade => NeedsHardcoreUpgrade || ExtraRows < MaxExtraRows;

        private void ApplyCapacity()
        {
            // Every fourth step adds rows. Other steps add columns.
            int level = HardcoreLevel;
            int width = InventoryColumns;
            int height = InventoryRows + ExtraRows;
            if (hardcore && level < MaxHardcoreLevel)
            {
                int rowUpgrades = level / 4;
                width = HardcoreStartingSize + (level - rowUpgrades) * 2;
                height = HardcoreStartingSize + rowUpgrades * 2;
            }
            input.SetShape(width, height);
            output.SetShape(width, height);
            ((MachineryPanelRow)machine.contentWindow.childElement).Validate();
        }

        private static bool CanUseMaterial(GameItem item, string id) => item != null && item.IsID(id) &&
            GeneralHelper.IsItemEffectivelyOwned(item) && item.MayRemove() && item.MaxNumRemove() > 0;

        private static bool CanUseIngot(GameItem ingot, bool requireVeryHighPurity)
        {
            if (!CanUseMaterial(ingot, "metal_ingot")) return false;
            if (!requireVeryHighPurity) return true;
            string purity = IngotPurityHelper.GetPurity(ingot);
            return !string.IsNullOrEmpty(purity) && IngotPurityHelper.ingotPurities.TryGetValue(purity, out var grade) &&
                grade.PurityLevel >= MinimumIngotPurity;
        }

        private bool CanUpgrade(GameItem ingot, GameItem plastic, bool needsHardcoreUpgrade) =>
            ModEntry.Enabled && !SaveManager.IsDecoding && !upgrading && GeneralHelper.IsItemEffectivelyOwned(machine) &&
            (needsHardcoreUpgrade || (ExtraRows < MaxExtraRows && CanUseMaterial(plastic, FilamentId))) &&
            CanUseIngot(ingot, requireVeryHighPurity: !needsHardcoreUpgrade);

        private static void ConsumeOneUpgradeMaterial(GameItem material)
        {
            if (material.unitCount == 1)
            {
                StartingPerkContent.ConsumeUpgradeMaterial(material);
                return;
            }

            // The vanilla helper destroys the supplied object. Give it a single unit and return any saved unit.
            GameItem single = material.GetSplitItem(1);
            StartingPerkContent.ConsumeUpgradeMaterial(single);
            if (single is GameItemElement element && !element.IsDestroyed())
            {
                SlotMarker.StackItemUnchecked(single, material, 1);
                single.Destroy();
            }
        }

        private void Upgrade(GameItem ingot)
        {
            GameItem plastic = filament.childItem;
            bool needsHardcoreUpgrade = NeedsHardcoreUpgrade;
            if (!CanUpgrade(ingot, plastic, needsHardcoreUpgrade)) return;
            upgrading = true;
            try
            {
                string tag = needsHardcoreUpgrade ? UpgradeLevelTag : ExtraRowsTag;
                int next = (needsHardcoreUpgrade ? HardcoreLevel : ExtraRows) + 1;
                machine.ModifyTag(tag, state => state.Enable().SetInt(next));
                ApplyCapacity();
                ConsumeOneUpgradeMaterial(ingot);
                if (!needsHardcoreUpgrade) ConsumeOneUpgradeMaterial(plastic);
                RefreshFilamentPanel();
                EmporiumAudioPlayer.Instance.ratchet.Play();
            }
            finally
            {
                upgrading = false;
            }
        }

        private void RefreshFilamentPanel()
        {
            bool hidden = filament.childItem == null && (NeedsHardcoreUpgrade || ExtraRows == MaxExtraRows);
            if (filamentPanel.isHidden != hidden) filamentPanel.SetHidden(hidden);
        }

        internal static void AddUpgradeTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || item == null || !Machines.TryGetValue(item, out PackagingMachine instance)) return;
            instance.AddUpgradeMaterials(builder, null);
        }

        private bool AddUpgradeMaterials(RichTextBuilder builder, GameItem held)
        {
            bool needsHardcoreUpgrade = NeedsHardcoreUpgrade;
            if (!HasUpgrade) return false;
            string ingotName = needsHardcoreUpgrade ? LocHelper.GetLocalizedItem("item_metal_ingot_name") :
                Loc.Get("machine_upgrade_pure_ingot", "金属锭（极高纯度或以上）", "Metal Ingot (Very High purity or better)");
            AddMaterialProgress(builder, ingotName, CanUseIngot(held, requireVeryHighPurity: !needsHardcoreUpgrade));
            if (!needsHardcoreUpgrade)
            {
                AddMaterialProgress(builder, LocHelper.GetLocalizedItem("item_printer_plastic_name"),
                    CanUseMaterial(filament.childItem, FilamentId),
                    Loc.Get("machine_upgrade_material_tip", "先放入扩容槽", "Load in the Upgrade slot first"));
            }
            return true;
        }

        private static void AddMaterialProgress(RichTextBuilder builder, string name, bool ready, string note = null)
        {
            builder.AddProgressBar(ready ? 1f : 0f, 10, RenderHandler.ColorPalette.LightCyan,
                RenderHandler.ColorPalette.VeryDarkCyan, null, " ");
            string progress = $" {name} {(ready ? 1 : 0)}/1";
            if (note == null)
            {
                builder.AddLine(progress, ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
                return;
            }
            builder.Add(progress, RenderHandler.ColorPalette.LightCyan);
            builder.AddLine(" · " + note, ignoreEmpty: true, RenderHandler.ColorPalette.Gray);
        }

        // The loader must install this before save decoding restores the contents of the expanded grids.
        [HarmonyPatch(typeof(StorageExpansionHelper), nameof(StorageExpansionHelper.RestoreTabs))]
        private static class RestorePackingMachine
        {
            private static void Postfix(GameItem item)
            {
                if (!ModEntry.Enabled || item == null || !item.IsID(Id)) return;
                if (!Machines.TryGetValue(item, out PackagingMachine instance)) return;
                bool hardcore = instance.hardcore;
                // SaveManager has restored the item tags but has yet to attach the saved contents.
                if (instance.HardcoreLevel > 0 || instance.ExtraRows > 0) instance.ApplyCapacity();
                if (hardcore) item.EnableTag(MachineHelper.MACHINE_RECHARGABLE_TAG);
                else item.DisableTag(MachineHelper.MACHINE_RECHARGABLE_TAG);
                item.shortDescription = Description(hardcore);
                item.unitValue = hardcore ? HardcorePrice : Price;
            }
        }

        internal static void InstallHardcoreBattery(Harmony patches) =>
            patches.Patch(AccessTools.Method(typeof(MachineHelper), nameof(MachineHelper.GetBatterySlot)),
                postfix: HardcoreHook(nameof(PackingBatterySlot)));

        internal static void InstallHardcoreUpgrades(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(MaterialDirectory), nameof(MaterialDirectory.CanIngotTarget)),
                postfix: HardcoreHook(nameof(CanTargetPackingMachine)));
            patches.Patch(AccessTools.Method(typeof(MaterialDirectory), nameof(MaterialDirectory.OnIngotTarget)),
                postfix: HardcoreHook(nameof(TargetPackingMachine)));
            patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.MayHaveValidInventorySlot)),
                postfix: HardcoreHook(nameof(PrioritizeUpgradeOverLoading)));
            patches.Patch(AccessTools.Method(typeof(ItemMouseDragHandler), "Drag"),
                postfix: HardcoreHook(nameof(DraggedIngotTooltip)));
            patches.Patch(AccessTools.Method(typeof(ItemBehaviourManager), nameof(ItemBehaviourManager.TargetTooltip)),
                postfix: HardcoreHook(nameof(SelectedIngotTooltip)));
        }

        private static HarmonyMethod HardcoreHook(string name) => new HarmonyMethod(typeof(PackagingMachine), name);

        private static void PackingBatterySlot(GameItem machine, ref GameSlotInventory __result)
        {
            // Keep the input and output storage indices used by existing saves.
            if (ModEntry.Enabled && __result == null && Options.HardcorePackingActive && machine != null &&
                Machines.TryGetValue(machine, out PackagingMachine instance) && instance.hardcore)
                __result = instance.battery;
        }

        private static void CanTargetPackingMachine(GameItem source, GameItem target, ref bool __result)
        {
            if (!__result && target != null && Machines.TryGetValue(target, out PackagingMachine instance))
                __result = instance.CanUpgrade(source, instance.filament.childItem, instance.NeedsHardcoreUpgrade);
        }

        private static void TargetPackingMachine(GameItem source, GameItem target)
        {
            if (target != null && Machines.TryGetValue(target, out PackagingMachine instance))
                instance.Upgrade(source);
        }

        private static void PrioritizeUpgradeOverLoading(GameItem __instance, GameItem item, ref bool __result)
        {
            // Vanilla loads into a container before using the held item on its body.
            if (__result && TryGetIngotTarget(item, __instance, out PackagingMachine instance) && instance.HasUpgrade)
                __result = false;
        }

        private static void DraggedIngotTooltip(ItemMouseDragHandler __instance, bool ___isDragging, GameItem ___lastItem)
        {
            if (!___isDragging || !(__instance.GetCurrentItem() is GameItemElement ingot) ||
                !TryGetIngotTarget(ingot, ___lastItem, out PackagingMachine instance)) return;
            var builder = new RichTextBuilder(40);
            if (instance.AddUpgradeMaterials(builder, ingot))
            {
                var translation = __instance.tooltipTranslation + new Vector2(ingot.tempShape.globalWidth * UISettings.current.gridSize / 2, 0f);
                OverlayHandler.current.ShowTooltip(Input.mousePosition, translation, builder.Build());
            }
        }

        private static void SelectedIngotTooltip(GameItem source, GameItem target, ref RichTextBuilder __result)
        {
            if (!TryGetIngotTarget(source, target, out PackagingMachine instance)) return;
            var builder = __result ?? new RichTextBuilder(40);
            if (instance.AddUpgradeMaterials(builder, source)) __result = builder;
        }

        private static bool TryGetIngotTarget(GameItem source, GameItem target, out PackagingMachine instance)
        {
            instance = null;
            return ModEntry.Enabled && source != null && source.IsID("metal_ingot") && target != null &&
                Machines.TryGetValue(target, out instance);
        }
    }
}
