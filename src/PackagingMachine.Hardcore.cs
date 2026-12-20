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
        private const string IngotId = "metal_ingot";
        private const string FilamentId = "printer_plastic";
        private const string UpgradeLevelTag = "artisan_workshop_packaging_capacity_level";
        private const string ExtraRowsTag = "artisan_workshop_packaging_capacity_extra_rows";
        private const string IngotProgressTag = "artisan_workshop_packaging_capacity_ingot_progress";
        private const string FilamentProgressTag = "artisan_workshop_packaging_capacity_filament_progress";
        private static readonly ConditionalWeakTable<GameItem, PackagingMachine> Machines =
            new ConditionalWeakTable<GameItem, PackagingMachine>();

        private readonly bool hardcore;
        private readonly GameSlotInventory battery;
        private bool upgrading;

        private static string Description(bool hardcore) => hardcore
            ? Loc.Get("item_packaging_machine_hardcore_desc", "每包耗电 2 点。对机身使用金属锭可同时扩大「投料」和「成品」。",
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
        private int RemainingExtraRows => MaxExtraRows - ExtraRows;
        private bool NeedsHardcoreUpgrade => hardcore && HardcoreLevel < MaxHardcoreLevel;
        private bool HasUpgrade => NeedsHardcoreUpgrade || RemainingExtraRows > 0;

        private int GetMaterialProgress(string tag) =>
            Math.Max(0, Math.Min(RemainingExtraRows, machine.GetTagReadonly(tag).GetInt()));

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

        private static bool CanUseMaterial(GameItem item, string id) =>
            item is GameItemElement element && !element.IsDestroyed() && item.IsID(id) && item.unitCount > 0 &&
            GeneralHelper.IsItemEffectivelyOwned(item);

        private static bool IsUpgradeGrade(string purity) =>
            !string.IsNullOrEmpty(purity) && IngotPurityHelper.ingotPurities.TryGetValue(purity, out var grade) &&
            grade.PurityLevel >= MinimumIngotPurity;

        private bool CanApplyUpgradeMaterial(GameItem material, bool fromSpool = false)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || upgrading || !GeneralHelper.IsItemEffectivelyOwned(machine))
                return false;
            if (NeedsHardcoreUpgrade) return CanUseMaterial(material, IngotId);
            if (RemainingExtraRows == 0) return false;
            return (GetMaterialProgress(IngotProgressTag) < RemainingExtraRows && CanUseMaterial(material, IngotId) &&
                    IsUpgradeGrade(IngotPurityHelper.GetPurity(material))) ||
                (GetMaterialProgress(FilamentProgressTag) < RemainingExtraRows &&
                 CanUseMaterial(material, fromSpool ? FilamentSpoolId : FilamentId));
        }

        internal static bool CanUseSealedUpgradeMaterial(GameItem target, SealedPacks.SealedEntry entry) =>
            Machines.TryGetValue(target, out var instance) && instance.CanApplySealedUpgradeMaterial(entry);

        private bool CanApplySealedUpgradeMaterial(SealedPacks.SealedEntry entry)
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || upgrading || entry.Quantity <= 0 || entry.UnitCount <= 0 ||
                !GeneralHelper.IsItemEffectivelyOwned(machine)) return false;
            bool usingIngot = entry.Identifier == IngotId;
            if (NeedsHardcoreUpgrade) return usingIngot;
            if (RemainingExtraRows == 0) return false;
            if (entry.Identifier == FilamentId)
                return GetMaterialProgress(FilamentProgressTag) < RemainingExtraRows;
            return usingIngot && GetMaterialProgress(IngotProgressTag) < RemainingExtraRows &&
                MachinePackInput.TryGetStoredTag(entry, "INGOT_PURITY_TAG", out var purity) &&
                purity?.Enabled == true && IsUpgradeGrade(purity.StringValue);
        }

        internal static void UseSealedUpgradeMaterial(GameItem target, MachinePackInput pack, SealedPacks.SealedEntry entry)
        {
            if (!Machines.TryGetValue(target, out var instance) || !instance.CanApplySealedUpgradeMaterial(entry)) return;
            instance.ApplyUpgradeMaterial(entry.Identifier == IngotId, () =>
            {
                // Same retention roll as StartingPerkContent.ConsumeUpgradeMaterial, applied to one stored unit.
                if (StartingPerk.IsTinkerer() && RNG.Roll(20)) return;
                pack.ConsumeOneUnit(entry);
                pack.Finish();
            });
        }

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

        private void ApplyUpgradeMaterial(GameItem material)
        {
            if (!CanApplyUpgradeMaterial(material)) return;
            ApplyUpgradeMaterial(material.IsID(IngotId), () => ConsumeOneUpgradeMaterial(material));
        }

        private void ApplyUpgradeMaterial(bool usingIngot, Action consumeOne)
        {
            upgrading = true;
            try
            {
                if (NeedsHardcoreUpgrade)
                {
                    int next = HardcoreLevel + 1;
                    machine.ModifyTag(UpgradeLevelTag, state => state.Enable().SetInt(next));
                    ApplyCapacity();
                    consumeOne();
                    EmporiumAudioPlayer.Instance.ratchet.Play();
                    return;
                }

                // Settle the applied unit once, even if the vanilla perk saves the item.
                int ingots = GetMaterialProgress(IngotProgressTag) + (usingIngot ? 1 : 0);
                int filament = GetMaterialProgress(FilamentProgressTag) + (usingIngot ? 0 : 1);
                consumeOne();

                int rows = Math.Min(ingots, filament);
                machine.ModifyTag(IngotProgressTag, state => state.Enable().SetInt(ingots - rows), skipValidate: true);
                machine.ModifyTag(FilamentProgressTag, state => state.Enable().SetInt(filament - rows), skipValidate: true);
                if (rows == 0)
                {
                    machine.SyncModifiedState();
                    return;
                }

                int nextRows = ExtraRows + rows;
                machine.ModifyTag(ExtraRowsTag, state => state.Enable().SetInt(nextRows));
                ApplyCapacity();
                EmporiumAudioPlayer.Instance.ratchet.Play();
            }
            finally
            {
                upgrading = false;
            }
        }

        internal static void AddUpgradeTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || item == null || !Machines.TryGetValue(item, out PackagingMachine instance)) return;
            instance.AddUpgradeMaterials(builder);
        }

        private bool AddUpgradeMaterials(RichTextBuilder builder)
        {
            bool needsHardcoreUpgrade = NeedsHardcoreUpgrade;
            if (!HasUpgrade) return false;
            string ingotName = needsHardcoreUpgrade ? LocHelper.GetLocalizedItem("item_metal_ingot_name") :
                Loc.Get("machine_upgrade_pure_ingot", "金属锭（极高纯度或以上）", "Metal Ingot (Very High purity or better)");
            if (needsHardcoreUpgrade)
            {
                AddMaterialProgress(builder, ingotName, HardcoreLevel, MaxHardcoreLevel, segments: MaxHardcoreLevel);
                return true;
            }

            int remainingRows = RemainingExtraRows;
            AddMaterialProgress(builder, ingotName, GetMaterialProgress(IngotProgressTag), remainingRows);
            AddMaterialProgress(builder, LocHelper.GetLocalizedItem("item_printer_plastic_name"),
                GetMaterialProgress(FilamentProgressTag), remainingRows,
                Loc.Get("machine_upgrade_material_tip", "同样拖到机身", "Drag onto the machine too"));
            return true;
        }

        private static void AddMaterialProgress(RichTextBuilder builder, string name, int count, int required,
            string note = null, int segments = 10)
        {
            builder.AddProgressBar((float)count / required, segments, RenderHandler.ColorPalette.LightCyan,
                RenderHandler.ColorPalette.VeryDarkCyan, null, " ");
            string progress = $" {name} {count}/{required}";
            if (note == null)
            {
                builder.AddLine(progress, ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
                return;
            }
            builder.Add(progress, RenderHandler.ColorPalette.LightCyan);
            builder.AddLine(" · " + note, ignoreEmpty: true, RenderHandler.ColorPalette.Gray);
        }

        // At mod load, so it is there before save decoding restores the contents of the expanded grids.
        internal static void InstallRestore(Harmony patches) =>
            patches.Patch(AccessTools.Method(typeof(StorageExpansionHelper), nameof(StorageExpansionHelper.RestoreTabs),
                new[] { typeof(GameItem) }), postfix: HardcoreHook(nameof(RestorePackingMachine)));

        private static void RestorePackingMachine(GameItem __0)
        {
            if (!ModEntry.Enabled || __0 == null || !__0.IsID(Id)) return;
            if (!Machines.TryGetValue(__0, out PackagingMachine instance)) return;
            bool hardcore = instance.hardcore;
            // SaveManager has restored the item tags but has yet to attach the saved contents.
            if (instance.HardcoreLevel > 0 || instance.ExtraRows > 0) instance.ApplyCapacity();
            if (hardcore) __0.EnableTag(MachineHelper.MACHINE_RECHARGABLE_TAG);
            else __0.DisableTag(MachineHelper.MACHINE_RECHARGABLE_TAG);
            __0.shortDescription = Description(hardcore);
            __0.unitValue = hardcore ? HardcorePrice : Price;
        }

        internal static void InstallHardcoreBattery(Harmony patches) =>
            patches.Patch(AccessTools.Method(typeof(MachineHelper), nameof(MachineHelper.GetBatterySlot)),
                postfix: HardcoreHook(nameof(PackingBatterySlot)));

        internal static void InstallHardcoreUpgrades(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(MaterialDirectory), nameof(MaterialDirectory.CanIngotTarget)),
                postfix: HardcoreHook(nameof(CanTargetPackingMachine)));
            patches.Patch(AccessTools.Method(typeof(MaterialDirectory), "PrinterPlastic"),
                postfix: HardcoreHook(nameof(ConfigureFilamentUse)));
            patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.MayHaveValidInventorySlot)),
                postfix: HardcoreHook(nameof(PrioritizeUpgradeOverLoading)));
            patches.Patch(AccessTools.Method(typeof(ItemMouseDragHandler), "Drag"),
                postfix: HardcoreHook(nameof(DraggedMaterialTooltip)));
            patches.Patch(AccessTools.Method(typeof(ItemBehaviourManager), nameof(ItemBehaviourManager.TargetTooltip)),
                postfix: HardcoreHook(nameof(SelectedMaterialTooltip)));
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
            if (!__result && source != null && source.IsID(IngotId))
                __result = CanApplyMaterialToTarget(source, target);
        }

        internal static void ConfigureFilamentUse(GameItem __result)
        {
            __result.maySelectSlotItemFunc += (_, __, ___) => ModEntry.Enabled;
            __result.canSelectSlotItemFunc += (_, __, ___) => ModEntry.Enabled;
            __result.mayThisTargetItemFunc += CanApplyMaterialToTarget;
            __result.canThisTargetItemFunc += CanApplyMaterialToTarget;
        }

        private static bool CanApplyMaterialToTarget(GameItem source, GameItem target) =>
            TryGetMaterialTarget(source, target, out PackagingMachine instance) && instance.CanApplyUpgradeMaterial(source);

        private static void PrioritizeUpgradeOverLoading(GameItem __instance, GameItem item, ref bool __result)
        {
            // Vanilla loads into a container before using the held item on its body. Only while the machine
            // would take this material as an upgrade: one it has enough of is loaded as any other item.
            if (__result && (TryGetMaterialTarget(item, __instance, out PackagingMachine instance) &&
                    instance.CanApplyUpgradeMaterial(item, fromSpool: IsFilamentSpool(item)) ||
                (__instance.IsID(Id) && item != null && SealedPacks.IsRegisteredSealedId(item.identifier) &&
                 PackItemUse.MayUseSealed(item, __instance))))
                __result = false;
        }

        private static void DraggedMaterialTooltip(ItemMouseDragHandler __instance, bool ___isDragging, GameItem ___lastItem)
        {
            if (!___isDragging || !(__instance.GetCurrentItem() is GameItemElement material) ||
                !TryGetMaterialTarget(material, ___lastItem, out PackagingMachine instance)) return;
            var builder = new RichTextBuilder(40);
            if (instance.AddUpgradeMaterials(builder))
            {
                var translation = __instance.tooltipTranslation + new Vector2(material.tempShape.globalWidth * UISettings.current.gridSize / 2, 0f);
                OverlayHandler.current.ShowTooltip(Input.mousePosition, translation, builder.Build());
            }
        }

        private static void SelectedMaterialTooltip(GameItem source, GameItem target, ref RichTextBuilder __result)
        {
            if (!TryGetMaterialTarget(source, target, out PackagingMachine instance)) return;
            var builder = __result ?? new RichTextBuilder(40);
            if (instance.AddUpgradeMaterials(builder)) __result = builder;
        }

        private static bool TryGetMaterialTarget(GameItem source, GameItem target, out PackagingMachine instance)
        {
            instance = null;
            return ModEntry.Enabled && source != null && target != null && Machines.TryGetValue(target, out instance) &&
                (source.IsID(IngotId) || ((source.IsID(FilamentId) || IsFilamentSpool(source)) && !instance.NeedsHardcoreUpgrade));
        }
    }
}
