using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class WorkshopDiagnostics
    {
        private const string WindowId = ModEntry.Id + "_diagnostics";
        private const int EventLimit = 32;
        private static readonly Queue<string> Events = new Queue<string>(EventLimit);
        private static string returnBefore;
        private static string returnAfter;
        private static CustomUIWindow window;

        internal static void Register()
        {
            ModHook.OnAfterhourArriveLate += AfterArrival;
            ModHook.OnAfterhourLeaveEarly += BeforeReturn;
            ModHook.OnAfterhourLeaveLate += AfterReturn;
            ModHook.OnGoingSleepEarly += NightInventoryDiagnostics.BeginNight;
            ModHook.OnHandlingNightlyServicesEarly += BeforeNightServices;
            ModHook.OnHandlingNightlyServicesLate += AfterNightServices;
            ModHook.OnGoingSleepLate += AfterSleep;
        }

        internal static void Unregister()
        {
            ModHook.OnAfterhourArriveLate -= AfterArrival;
            ModHook.OnAfterhourLeaveEarly -= BeforeReturn;
            ModHook.OnAfterhourLeaveLate -= AfterReturn;
            ModHook.OnGoingSleepEarly -= NightInventoryDiagnostics.BeginNight;
            ModHook.OnHandlingNightlyServicesEarly -= BeforeNightServices;
            ModHook.OnHandlingNightlyServicesLate -= AfterNightServices;
            ModHook.OnGoingSleepLate -= AfterSleep;
            Reset();
        }

        private static void BeforeNightServices() => NightInventoryDiagnostics.Record("before night services");
        private static void AfterNightServices() => NightInventoryDiagnostics.Record("after night services");
        private static void AfterSleep() => NightInventoryDiagnostics.Record("after sleep");

        internal static void Reset()
        {
            Events.Clear();
            BlenderDiagnostics.Reset();
            NightInventoryDiagnostics.Reset();
            PackTradeTiming.Reset();
            returnBefore = null;
            returnAfter = null;
            window?.Close();
            window = null;
        }

        internal static void Record(string description)
        {
            if (!ModEntry.Enabled) return;
            if (Events.Count == EventLimit) Events.Dequeue();
            Events.Enqueue(FormattableString.Invariant($"[{Time.realtimeSinceStartup:F1}s] {description}"));
        }

        private static void AfterArrival(string location) =>
            Record($"away arrived ({SafeToken(location)}): {Snapshot()}");

        private static void BeforeReturn(string location)
        {
            returnBefore = $"return begin ({SafeToken(location)}): {Snapshot()}";
            returnAfter = null;
            Record(returnBefore);
        }

        private static void AfterReturn(string location)
        {
            returnAfter = $"return end ({SafeToken(location)}): {Snapshot()}";
            Record(returnAfter);
        }

        private static string Snapshot()
        {
            if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null) return "no active store";
            try
            {
                var storeItems = PlayerStore.Instance.FindAllItem(isOwn: false);
                var entry = EmporiumEntry.Instance;
                var carrySlots = new HashSet<GameItem>(GraphUtils.FindAllChildrenType<GameItem>(entry.invElement));
                carrySlots.UnionWith(GraphUtils.FindAllChildrenType<GameItem>(entry.afterhourPocketSlotInvLeft));
                carrySlots.UnionWith(GraphUtils.FindAllChildrenType<GameItem>(entry.afterhourPocketSlotInvBackpack));
                carrySlots.UnionWith(GraphUtils.FindAllChildrenType<GameItem>(entry.afterhourPocketSlotInvRight));
                var groundSlots = new HashSet<GameItem>(GraphUtils.FindAllChildrenType<GameItem>(entry.afterhourInventory));
                var machineInput = new HashSet<GameItem>();
                var machineOutput = new HashSet<GameItem>();
                int machines = 0;
                foreach (GameItem item in storeItems)
                {
                    if (item.identifier != PackagingMachine.Id) continue;
                    machines++;
                    if (item.contentWindow?.childElement is MachineryPanelRow row)
                    {
                        CollectPanelItems(row, "storage", machineInput);
                        CollectPanelItems(row, "output", machineOutput);
                    }
                }

                var pockets = new PackCounts();
                var ground = new PackCounts();
                var inputPacks = new PackCounts();
                var outputPacks = new PackCounts();
                var other = new PackCounts();
                foreach (GameItem item in storeItems)
                {
                    if (machineOutput.Contains(item)) outputPacks.Add(item);
                    else if (machineInput.Contains(item)) inputPacks.Add(item);
                    else if (carrySlots.Contains(item)) pockets.Add(item);
                    else if (groundSlots.Contains(item)) ground.Add(item);
                    else other.Add(item);
                }
                return $"carried {pockets}, outing ground {ground}, packaging machines {machines}, " +
                    $"input {inputPacks}, output {outputPacks}, other store slots {other}";
            }
            catch (Exception error)
            {
                return "snapshot unavailable (" + error.GetType().Name + ")";
            }
        }

        private static void CollectPanelItems(MachineryPanelRow row, string panelId, HashSet<GameItem> items)
        {
            if (!(row.GetPanel(panelId) is MachineryPanel panel)) return;
            var storage = new List<GraphNodeStorage>();
            panel.CollectStorage(storage);
            foreach (GraphNodeStorage node in storage)
                if (node is GameInventory inventory) items.UnionWith(inventory.childItems);
        }

        private struct PackCounts
        {
            private int packs;
            private int items;
            private int emptySealed;

            internal void Add(GameItem item)
            {
                if (SealedPacks.TryGetPayload(item, out var payload) || SealedPacks.IsRegisteredSealedId(item.identifier))
                {
                    packs++;
                    int count = payload?.TotalItemCount() ?? 0;
                    items += count;
                    if (count <= 0) emptySealed++;
                }
                else if (PackItemUse.TryGetContents(item, out var contents))
                {
                    packs++;
                    foreach (GameItem child in contents.childItems)
                        items += Math.Max(0, child.unitCount);
                }
            }

            public override string ToString() => $"{packs} packs / {items} contents / {emptySealed} empty sealed";
        }

        internal static string SafeToken(string value)
        {
            if (string.IsNullOrEmpty(value)) return "(unknown)";
            var token = new StringBuilder();
            foreach (char character in value)
            {
                if (token.Length == 100) break;
                token.Append(char.IsLetterOrDigit(character) || character == '_' || character == '-' ||
                    character == '.' ? character : '_');
            }
            return token.ToString();
        }

        private static string BuildReport()
        {
            var report = new StringBuilder();
            report.AppendLine("Artisan Workshop diagnostics");
            report.AppendLine("Game " + SafeToken(Application.version));
            report.AppendLine($"Settings: sealed={Options.SealedPacks}, hardcore={Options.HardcorePackingActive}, " +
                $"whole-pack-heat={Options.WholePackHeat}, packing-premium={Options.PackingPremium}, " +
                $"double-click={Options.DoubleClickUnpack}, discard-empty={Options.DiscardEmptyPacks}, " +
                $"packed-chemistry={Options.PackedChemRecipes}, pure-grade={Options.PureGradeActive}, " +
                $"drug-recipes={Options.DrugRecipesActive}, filter-containers={Options.FilterContainersActive}, " +
                $"ras-tank={Options.RasTankUpgradeActive}, count-badge={Options.ShowPackCountBadge}, " +
                $"storage-tooltip={Options.OptimizeStorageTooltip}, on-demand-value={Options.OnDemandContainerEstimate}");
            report.AppendLine("Enabled mods:");
            foreach (LoadedMod mod in ModLoader.Mods)
                if (mod.IsEnabled)
                    report.AppendLine(SafeToken(mod.Manifest.ID) + " " + SafeToken(mod.Manifest.ModVersion));
            report.AppendLine("Current store: " + Snapshot());
            report.AppendLine("Most recent return:");
            report.AppendLine(returnBefore ?? "(no beginning observed)");
            report.AppendLine(returnAfter ?? "(no ending observed)");
            NightInventoryDiagnostics.AppendReport(report);
            BlenderDiagnostics.AppendReport(report);
            PackTradeTiming.AppendReport(report);
            report.AppendLine("Recent workshop events:");
            foreach (string entry in Events) report.AppendLine(entry);
            return report.ToString();
        }

        private static void Open()
        {
            if (CustomUIManager.Instance == null) return;
            window?.Close();
            string report = BuildReport();
            string layer = StoreUIManager.Instance == null ? "menu" : "meta";
            var builder = CustomUIManager.Instance.CreateWindow(WindowId,
                Loc.Get("diagnostics_title", "问题反馈", "Issue report"), layer)
                .SetSize(650f, 440f).SetCloseOnEscape();
            builder.AddLabel(Loc.Get("diagnostics_preview", "请预览以下内容，复制后可粘贴到反馈帖。",
                "Review the report below, then copy it to your feedback post."));
            builder.BeginScrollFlexible().AddLabel("<noparse>" + report + "</noparse>").End();
            builder.AddButton(Loc.Get("diagnostics_copy", "复制诊断报告", "Copy diagnostic report"), () =>
            {
                GUIUtility.systemCopyBuffer = report;
                window?.Close();
                GenericConfirmationUIManager.Instance?.OpenPanelSingleButton(
                    Loc.Get("diagnostics_copied", "已复制，可粘贴到反馈帖。", "Copied. Paste it into your feedback post."),
                    LocHelper.GetLocalizedMainMenu("confirm"));
            });
            window = builder.OnClose(() => window = null).Show();
        }

        [HarmonyPatch(typeof(GameOptionUIManager), "BuildSection")]
        private static class FeedbackOption
        {
            private static void Postfix(CustomUIBuilder __0, GameOptionRegistry.Section __1)
            {
                if (!ModEntry.Enabled || __1.id != ModEntry.Id) return;
                __0.AddButton(Loc.Get("diagnostics_title", "问题反馈", "Issue report"), Open);
                __0.AddSpace(12f);
            }
        }
    }
}
