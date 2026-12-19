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
            Rejected,
            ModMissing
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

        internal static bool IsInstalled => harmony != null;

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
            StockFilter filter = null;
            if (grid != null) Filters.TryGetValue(grid, out filter);
            if (filter == null && SealedPacks.IsReady) return;

            List<GameItem> eligible = null;
            for (int i = 0; i < __1.Count; i++)
            {
                var item = __1[i];
                bool refused = SealedPacks.ContainsUnavailableSealedPack(item);
                if (!refused && filter != null && PackItemUse.TryGetContents(item, out var contents))
                    refused = filter.GetRefusal(item, grid, contents, out _) != Refusal.None;
                else if (!refused && filter != null && SealedPacks.TryGetPayload(item, out var payload))
                    refused = filter.GetSealedRefusal(item, grid, payload, out _) != Refusal.None;

                if (refused)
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
            if (!(pack.parentInventory is GameGridInventory grid) || !Filters.TryGetValue(grid, out var filter))
                return;

            Refusal refusal;
            string childName = null;
            if (PackItemUse.TryGetContents(pack, out var contents))
            {
                refusal = filter.GetRefusal(pack, grid, contents, out var child);
                childName = child?.GetDisplayName();
            }
            else if (SealedPacks.TryGetPayload(pack, out var payload))
            {
                refusal = filter.GetSealedRefusal(pack, grid, payload, out childName);
            }
            else
            {
                return;
            }
            if (refusal == Refusal.None) return;

            string reason = refusal switch
            {
                Refusal.Blacklisted => Loc.Get("vending_refuse_blacklisted", "该物品被售卖机禁售", "item is blacklisted"),
                Refusal.Unowned => Loc.Get("vending_refuse_unowned", "该物品不属于你", "item is not owned"),
                Refusal.Contraband => Loc.Get("vending_refuse_contraband", "该物品属于违禁品", "item is contraband"),
                Refusal.Machine => Loc.Get("vending_refuse_machine", "售卖机不接收机器", "machines are refused"),
                Refusal.Container => Loc.Get("vending_refuse_container", "售卖机不接收包装内的容器", "containers inside packs are refused"),
                Refusal.Liquid => Loc.Get("vending_refuse_liquid", "售卖机不接收非酒类液体容器", "non-wine liquid containers are refused"),
                Refusal.Empty => Loc.Get("vending_refuse_empty", "包装是空的", "pack is empty"),
                Refusal.ModMissing => Loc.Get("tooltip_sealed_kept_missing", "模组未加载", "mod not loaded"),
                _ => Loc.Get("vending_refuse_other", "售卖机拒收该物品", "item is refused by the vending machine")
            };
            if (!string.IsNullOrEmpty(childName))
                reason = Loc.Format("vending_refuse_child", "包装内的{0}：{1}", "{0} inside: {1}", childName, reason);
            builder.AddLine(Loc.Format("vending_sale_paused", "暂停销售：{0}", "Sale paused: {0}", reason),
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

        private static Refusal GetSealedEntryRefusal(SealedPacks.SealedEntry entry)
        {
            // Sold, the pack would take with it what cannot be taken out of it.
            if (!SealedPacks.IsLoaded(entry)) return Refusal.ModMissing;
            if (entry.HasTag("VENDING_BLACKLISTED_TAG")) return Refusal.Blacklisted;
            if (entry.ContrabandLevel > 0) return Refusal.Contraband;
            if (entry.HasTag("CONTAINER_TAG")) return Refusal.Container;
            if (entry.IsGameItemType("MACHINE")) return Refusal.Machine;
            if (entry.HasTag("LIQUID_CONTAINER_TAG") && !entry.HasTag("WINE_CONTAINER_TAG")) return Refusal.Liquid;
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
                if (ModEntry.Enabled)
                {
                    if (PackItemUse.TryGetContents(item, out var contents))
                        return GetRefusal(item, grid, contents, out _) == Refusal.None;
                    if (SealedPacks.TryGetPayload(item, out var payload))
                        return GetSealedRefusal(item, grid, payload, out _) == Refusal.None;
                }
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

            internal Refusal GetSealedRefusal(GameItem pack, GameInventory grid, SealedPacks.SealedPayload payload, out string childName)
            {
                childName = null;
                Refusal refusal = GetItemRefusal(pack, allowContainer: true);
                if (refusal != Refusal.None) return refusal;

                if (payload == null || payload.TotalItemCount() == 0) return Refusal.Empty;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0) continue;
                    refusal = GetSealedEntryRefusal(entry);
                    if (refusal != Refusal.None)
                    {
                        childName = !string.IsNullOrEmpty(entry.DisplayName) ? entry.DisplayName : entry.Identifier;
                        return refusal;
                    }
                }
                return Refusal.None;
            }
        }
    }
}
