using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class NightInventoryDiagnostics
    {
        private const int ChangeLimit = 12;
        private const string ChemFinisherId = "chem_finisher";
        private static readonly List<Snapshot> Night = new List<Snapshot>(4);
        private static readonly HashSet<int> Tracked = new HashSet<int>();
        private static ConditionalWeakTable<object, Identity> identities = new ConditionalWeakTable<object, Identity>();
        private static int lastIdentity;
        private static bool started;
        internal static bool IsArmed { get; private set; }
        internal static bool CanArm => ModEntry.Enabled && PlayerStore.HasInstance && EmporiumEntry.Instance != null;

        private sealed class Identity
        {
            internal int Number;
        }

        private sealed class Snapshot
        {
            internal string Label;
            internal string Error;
            internal Dictionary<int, ItemState> Items;
        }

        private sealed class ItemState
        {
            internal string Id;
            internal int Uid;
            internal string Location;
            internal int Units;
            internal bool Owned;
            internal int? Contents;
            internal (long Input, long Output, int? Liquid) Stock;
            internal bool IsMachine;
            internal bool IsYeast;
            internal bool BaseBlendable;
            internal bool Blendable;
            internal string Grade;

            internal bool SameAs(ItemState other) =>
                Id == other.Id && Uid == other.Uid && Location == other.Location &&
                Units == other.Units && Owned == other.Owned && Contents == other.Contents &&
                Stock == other.Stock && IsMachine == other.IsMachine && IsYeast == other.IsYeast &&
                BaseBlendable == other.BaseBlendable && Blendable == other.Blendable && Grade == other.Grade;

            internal void Append(StringBuilder report)
            {
                report.Append(FormattableString.Invariant(
                    $"{WorkshopDiagnostics.SafeToken(Id)} uid={Uid} at={Location} units={Units} owned={Owned}"));
                if (Contents.HasValue) report.Append(" contents=").Append(Contents.Value);
                if (IsMachine)
                {
                    report.Append(FormattableString.Invariant($" input={Stock.Input} output={Stock.Output}"));
                    if (Stock.Liquid.HasValue) report.Append(" input-liquid-uL=").Append(Stock.Liquid.Value);
                }
                if (IsYeast)
                    report.Append(FormattableString.Invariant($" base-blendable={BaseBlendable} blendable={Blendable}"));
                if (Grade != null) report.Append(" grade=").Append(WorkshopDiagnostics.SafeToken(Grade));
            }
        }

        internal static int ObjectNumber(object item) =>
            identities.GetValue(item, _ => new Identity { Number = ++lastIdentity }).Number;

        internal static void Reset()
        {
            Disarm();
            Night.Clear();
            Tracked.Clear();
            identities = new ConditionalWeakTable<object, Identity>();
            lastIdentity = 0;
        }

        internal static bool Arm()
        {
            if (IsArmed || !CanArm) return false;
            ModHook.OnGoingSleepEarly += BeginNight;
            ModHook.OnHandlingNightlyServicesEarly += BeforeNightServices;
            ModHook.OnHandlingNightlyServicesLate += AfterNightServices;
            ModHook.OnGoingSleepLate += EndNight;
            IsArmed = true;
            return true;
        }

        private static void Disarm()
        {
            if (!IsArmed) return;
            ModHook.OnGoingSleepEarly -= BeginNight;
            ModHook.OnHandlingNightlyServicesEarly -= BeforeNightServices;
            ModHook.OnHandlingNightlyServicesLate -= AfterNightServices;
            ModHook.OnGoingSleepLate -= EndNight;
            IsArmed = false;
            started = false;
        }

        private static void BeginNight()
        {
            if (started)
            {
                Disarm();
                return;
            }
            Night.Clear();
            Tracked.Clear();
            started = true;
            Record("before sleep");
        }

        private static void BeforeNightServices() => Record("before night services");
        private static void AfterNightServices() => Record("after night services");

        private static void EndNight()
        {
            try { Record("after sleep"); }
            finally { Disarm(); }
        }

        private static void Record(string phase)
        {
            if (started && CanArm)
                Night.Add(Capture(phase));
        }

        private static Snapshot Capture(string phase)
        {
            var snapshot = new Snapshot
            {
                Label = FormattableString.Invariant($"[{Time.realtimeSinceStartup:F1}s] {phase}")
            };
            try
            {
                snapshot.Label += FormattableString.Invariant($" day={StoreStation.GetDayCounter()}");
                List<GameItem> items = PlayerStore.Instance.FindAllItem(isOwn: false);
                var slots = new Dictionary<GameInventory, string>();
                var machines = new Dictionary<GameItem, (long Input, long Output, int? Liquid)>();
                foreach (GameItem item in items)
                {
                    if (item?.identifier != PackagingMachine.Id && item?.identifier != ChemFinisherId) continue;
                    machines.Add(item, ReadMachineStock(item, slots));
                }

                var trackedItems = new Dictionary<int, ItemState>();
                foreach (GameItem item in items)
                {
                    if (string.IsNullOrEmpty(item?.identifier)) continue;
                    string id = item.identifier;
                    GameInventory inventory = item.parentInventory;
                    string slot = null;
                    if (inventory != null) slots.TryGetValue(inventory, out slot);
                    bool isYeast = BlenderDiagnostics.IsYeastInput(id);
                    string grade = item.IsTag("CHEMICAL_PRODUCT_TAG")
                        ? ChemicalProductHelper.GetChemicalFeature(item)?.realCondition?.identifier : null;
                    bool isMachine = machines.TryGetValue(item, out var stock);
                    if (slot == null && !isYeast && grade != PureGrade.GradeId && !isMachine &&
                        !IsWorkshopItem(item) &&
                        !(identities.TryGetValue(item, out var seen) && Tracked.Contains(seen.Number))) continue;

                    int number = ObjectNumber(item);
                    trackedItems.Add(number, new ItemState
                    {
                        Id = id,
                        Uid = item.uniqueId,
                        Location = Locate(inventory, slot),
                        Units = item.unitCount,
                        Owned = GeneralHelper.IsItemOwned(item),
                        Contents = CountPack(item),
                        IsMachine = isMachine,
                        Stock = stock,
                        IsYeast = isYeast,
                        BaseBlendable = isYeast && item.state?.IsTag(ChemicalHelper.BLENDABLE_TAG) == true,
                        Blendable = isYeast && item.IsTag(ChemicalHelper.BLENDABLE_TAG),
                        Grade = grade
                    });
                }
                Tracked.UnionWith(trackedItems.Keys);
                snapshot.Items = trackedItems;
            }
            catch (Exception error)
            {
                snapshot.Error = error.GetType().Name;
            }
            return snapshot;
        }

        private static bool IsWorkshopItem(GameItem item)
        {
            string id = item.identifier;
            return id.StartsWith(ModEntry.Id + "_", StringComparison.Ordinal) ||
                (id == PackagingRecipe.NativeSeedPacketId ? PackHeat.IsWorkshopNativePack(item) :
                    PackagingRecipe.FindByOutputId(id) != null) ||
                item.IsTag(PureGrade.AddedLuxury) ||
                ((id == "water_jug" || id == "water_tank") && FilterContainers.HasFilterBank(item)) ||
                (id == "ras_water_tank" && Options.RasTankUpgradeActive);
        }

        private static (long Input, long Output, int? Liquid) ReadMachineStock(GameItem item, Dictionary<GameInventory, string> slots)
        {
            if (!(item.contentWindow?.childElement is MachineryPanelRow row)) return (0, 0, null);
            string inputId = item.identifier == ChemFinisherId ? "container" : "storage";
            var input = GetPanelInventory(row, inputId);
            var output = GetPanelInventory(row, "output");
            if (input != null) slots[input] = "input";
            if (output != null) slots[output] = "output";
            GameItem vessel = (input as GameSlotInventory)?.childItem;
            return (CountUnits(input?.childItems), CountUnits(output?.childItems),
                vessel != null && vessel.IsTag("LIQUID_CONTAINER_TAG") ? WaterHelper.GetCurrentCapacityUL(vessel) : (int?)null);
        }

        private static GameInventory GetPanelInventory(MachineryPanelRow row, string role) =>
            (row.GetPanel(role)?.content as MachineryIntake)?.content as GameInventory;

        private static string Locate(GameInventory inventory, string slot)
        {
            if (inventory == null) return "(no slot)";
            var parent = inventory.GetParentItem();
            string invId = slot ?? WorkshopDiagnostics.SafeToken(inventory.identifier);
            int grid = ObjectNumber(inventory);
            return parent == null
                ? FormattableString.Invariant($"{invId}#{grid}")
                : FormattableString.Invariant(
                    $"{WorkshopDiagnostics.SafeToken(parent.identifier)}#{parent.uniqueId}/{invId}#{grid}");
        }

        private static int? CountPack(GameItem item)
        {
            if (PackContentsView.TryRead(item, out var view)) return view.CountUnits();
            if (SealedPacks.IsRegisteredSealedId(item.identifier))
                return item.IsTag(SealedPacks.PayloadTag) ? (int?)null : 0;
            return PackHeat.IsWorkshopNativePack(item) ? (int?)CountUnits(item.FindAllChildItems()) : null;
        }

        private static long CountUnits(IReadOnlyList<GameItem> items)
        {
            long count = 0;
            if (items == null) return count;
            foreach (GameItem item in items)
                if (item != null) count += Math.Max(0, item.unitCount);
            return count;
        }

        internal static void AppendReport(StringBuilder report)
        {
            report.AppendLine("Workshop inventory across the last recorded night (left = no longer observed):");
            if (IsArmed && !started) report.AppendLine("(next night queued for recording)");
            if (Night.Count == 0)
            {
                report.AppendLine("(no night recorded in this session)");
                return;
            }

            Snapshot previous = null;
            foreach (Snapshot snapshot in Night)
                AppendStage(report, snapshot, ref previous);
            if (PlayerStore.HasInstance && EmporiumEntry.Instance != null)
                AppendStage(report, Capture("at report"), ref previous);
        }

        private static void AppendStage(StringBuilder report, Snapshot snapshot, ref Snapshot previous)
        {
            report.Append(snapshot.Label);
            if (snapshot.Items == null)
            {
                report.Append(" snapshot unavailable: ").AppendLine(snapshot.Error);
                return;
            }

            report.Append(" tracked=").Append(snapshot.Items.Count);
            if (previous == null)
            {
                report.AppendLine(" (baseline)");
            }
            else
            {
                AppendChanges(report, previous.Items, snapshot.Items);
            }
            previous = snapshot;
        }

        private static void AppendChanges(StringBuilder report, Dictionary<int, ItemState> before,
            Dictionary<int, ItemState> after)
        {
            int added = 0, left = 0, changed = 0, shown = 0;
            var detail = new StringBuilder();
            // Yeast changes appear first so a busy packaging run cannot displace the original failure.
            foreach (bool yeast in new[] { true, false })
            {
                foreach (var pair in before)
                {
                    ItemState old = pair.Value;
                    if (old.IsYeast != yeast) continue;
                    if (!after.TryGetValue(pair.Key, out var next))
                    {
                        left++;
                        AppendChange(detail, ref shown, "left", pair.Key, old, null);
                    }
                    else if (!old.SameAs(next))
                    {
                        changed++;
                        AppendChange(detail, ref shown, "changed", pair.Key, old, next);
                    }
                }
                foreach (var pair in after)
                {
                    if (pair.Value.IsYeast != yeast || before.ContainsKey(pair.Key)) continue;
                    added++;
                    AppendChange(detail, ref shown, "entered", pair.Key, null, pair.Value);
                }
            }
            report.AppendLine(FormattableString.Invariant($" entered={added} left={left} changed={changed}"));
            report.Append(detail);
            int omitted = added + left + changed - shown;
            if (omitted > 0) report.Append("  further changes omitted: ").AppendLine(omitted.ToString());
        }

        private static void AppendChange(StringBuilder detail, ref int shown, string kind, int number,
            ItemState before, ItemState after)
        {
            if (shown >= ChangeLimit) return;
            shown++;
            detail.Append("  ").Append(kind).Append(" object=").Append(number).Append(' ');
            before?.Append(detail);
            if (before != null && after != null) detail.Append(" -> ");
            after?.Append(detail);
            detail.AppendLine();
        }
    }
}
