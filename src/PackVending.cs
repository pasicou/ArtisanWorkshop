using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackVending
    {
        private const string PatchId = ModEntry.Id + ".pack_vending";
        private const string VendingId = "vending_machine";
        private static readonly ConditionalWeakTable<GameGridInventory, StockFilter> Filters =
            new ConditionalWeakTable<GameGridInventory, StockFilter>();
        private static Harmony harmony;

        private enum Refusal
        {
            None,
            Blacklisted,
            Unowned,
            Contraband,
            Machine,
            Container,
            Liquid,
            Empty,
            Rejected
        }

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(VendingMachineHelper), nameof(VendingMachineHelper.VendingMachine)),
                    postfix: Hook(nameof(Attach)));
                patches.Patch(AccessTools.Method(typeof(VendingMachineHelper), nameof(VendingMachineHelper.CheckEligibleItem)),
                    prefix: Hook(nameof(RemoveIneligiblePacks)));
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
            var grid = GetStockGrid(EmporiumEntry.Instance?.vendingMachineElement?.childItem);
            if (grid != null && Filters.TryGetValue(grid, out var filter) && grid.mayInventoryAddItemFunc == filter.Accept)
            {
                grid.mayInventoryAddItemFunc = filter.Original;
                Filters.Remove(grid);
            }
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackVending), name);

        private static GameGridInventory GetStockGrid(GameItem machine) =>
            machine?.identifier == VendingId ? VendingMachineHelper.GetVendingInventory(machine) : null;

        internal static void AttachToStore()
        {
            var machine = EmporiumEntry.Instance?.vendingMachineElement?.childItem;
            if (machine?.identifier == VendingId) Attach(machine);
        }

        private static void Attach(GameItem __result)
        {
            // The factory calls this before the directory assigns the machine identifier.
            var grid = VendingMachineHelper.GetVendingInventory(__result);
            if (grid == null || Filters.TryGetValue(grid, out _)) return;
            var filter = new StockFilter(grid.mayInventoryAddItemFunc);
            Filters.Add(grid, filter);
            grid.mayInventoryAddItemFunc = filter.Accept;
        }

        private static void RemoveIneligiblePacks(GameItem __0, ref List<GameItem> __1)
        {
            if (!ModEntry.Enabled) return;
            var grid = GetStockGrid(__0);
            if (grid == null || !Filters.TryGetValue(grid, out var filter)) return;

            List<GameItem> eligible = null;
            for (int i = 0; i < __1.Count; i++)
            {
                var item = __1[i];
                if (PackItemUse.TryGetContents(item, out var contents) &&
                    filter.GetRefusal(item, grid, contents, out _) != Refusal.None)
                {
                    if (eligible == null) eligible = __1.GetRange(0, i);
                }
                else
                {
                    eligible?.Add(item);
                }
            }
            if (eligible != null) __1 = eligible;
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem pack)
        {
            if (!(pack.parentInventory is GameGridInventory grid) || !Filters.TryGetValue(grid, out var filter) ||
                !PackItemUse.TryGetContents(pack, out var contents)) return;
            Refusal refusal = filter.GetRefusal(pack, grid, contents, out var child);
            if (refusal == Refusal.None) return;

            string reason = refusal switch
            {
                Refusal.Blacklisted => ModEntry.Text("该物品被售卖机禁售", "item is blacklisted"),
                Refusal.Unowned => ModEntry.Text("该物品不属于你", "item is not owned"),
                Refusal.Contraband => ModEntry.Text("该物品属于违禁品", "item is contraband"),
                Refusal.Machine => ModEntry.Text("售卖机不接收机器", "machines are refused"),
                Refusal.Container => ModEntry.Text("售卖机不接收箱内容器", "containers inside packs are refused"),
                Refusal.Liquid => ModEntry.Text("售卖机不接收非酒类液体容器", "non-wine liquid containers are refused"),
                Refusal.Empty => ModEntry.Text("外箱是空的", "pack is empty"),
                _ => ModEntry.Text("售卖机拒收该物品", "item is refused by the vending machine")
            };
            if (child != null)
                reason = ModEntry.Text($"箱内的{child.GetDisplayName()}：{reason}", $"{child.GetDisplayName()} inside: {reason}");
            builder.AddLine(ModEntry.Text($"暂停销售：{reason}", $"Sale paused: {reason}"),
                color: RenderHandler.ColorPalette.LightRed);
        }

        private static Refusal GetItemRefusal(GameItem item, bool allowContainer)
        {
            if (item.IsTag("VENDING_BLACKLISTED_TAG")) return Refusal.Blacklisted;
            if (!GeneralHelper.IsItemOwned(item)) return Refusal.Unowned;
            if (ContrabandHelper.IsContraband(item)) return Refusal.Contraband;
            if (!allowContainer && item.IsTag("CONTAINER_TAG")) return Refusal.Container;
            if (item.IsGameItemType("MACHINE")) return Refusal.Machine;
            if (item.IsTag("LIQUID_CONTAINER_TAG") && !item.IsTag("WINE_CONTAINER_TAG")) return Refusal.Liquid;
            return Refusal.None;
        }

        private sealed class StockFilter
        {
            internal readonly Func<GameItem, GameInventory, bool> Original;

            internal StockFilter(Func<GameItem, GameInventory, bool> original) => Original = original;

            private bool NativeAccepts(GameItem item, GameInventory grid) =>
                Original == null || Original.InvokeAllReduce(item, grid, InvokeFuncExtensions.BoolReduceOR);

            internal bool Accept(GameItem item, GameInventory grid)
            {
                if (ModEntry.Enabled && PackItemUse.TryGetContents(item, out var contents))
                    return GetRefusal(item, grid, contents, out _) == Refusal.None;
                return NativeAccepts(item, grid);
            }

            internal Refusal GetRefusal(GameItem pack, GameInventory grid, GameInventory contents, out GameItem child)
            {
                child = null;
                Refusal refusal = GetItemRefusal(pack, allowContainer: true);
                if (refusal != Refusal.None) return refusal;

                var items = contents.childItems;
                if (items.Count == 0) return Refusal.Empty;
                foreach (GameItem item in items)
                {
                    refusal = GetItemRefusal(item, allowContainer: false);
                    if (refusal == Refusal.None && NativeAccepts(item, grid)) continue;
                    child = item;
                    return refusal == Refusal.None ? Refusal.Rejected : refusal;
                }
                return Refusal.None;
            }
        }
    }
}
