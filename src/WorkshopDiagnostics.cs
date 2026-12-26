using System;
using System.Collections.Generic;
using System.Linq;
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
        private static readonly Dictionary<string, string> Startup = new Dictionary<string, string>();
        private static readonly Dictionary<string, string> Initialization = new Dictionary<string, string>();
        private static string session;
        private static string returnBefore;
        private static string returnAfter;
        private static CustomUIWindow window;

        internal static void Register()
        {
            ModHook.OnAfterhourArriveLate += AfterArrival;
            ModHook.OnAfterhourLeaveEarly += BeforeReturn;
            ModHook.OnAfterhourLeaveLate += AfterReturn;
        }

        internal static void Unregister()
        {
            ModHook.OnAfterhourArriveLate -= AfterArrival;
            ModHook.OnAfterhourLeaveEarly -= BeforeReturn;
            ModHook.OnAfterhourLeaveLate -= AfterReturn;
            Startup.Clear();
            ResetReport(null);
            Cleanup("blender diagnostics", BlenderDiagnostics.Reset);
            Cleanup("night inventory diagnostics", NightInventoryDiagnostics.Reset);
            Cleanup("pack trade timing", PackTradeTiming.Reset);
            Cleanup("feedback window", CloseWindow);
        }

        private static void ResetReport(string kind)
        {
            Events.Clear();
            Initialization.Clear();
            session = kind;
            returnBefore = null;
            returnAfter = null;
        }

        private static void CloseWindow()
        {
            var openWindow = window;
            window = null;
            openWindow?.Close();
        }

        internal static void BeginInitialization(string kind)
        {
            ResetReport(kind);
            Record("initialization started: " + kind);
            Initialize("reset blender diagnostics", BlenderDiagnostics.Reset);
            Initialize("reset night inventory diagnostics", NightInventoryDiagnostics.Reset);
            Initialize("reset pack trade timing", PackTradeTiming.Reset);
            Initialize("close feedback window", CloseWindow);
        }

        internal static bool Initialize(string step, Action action, bool enabled = true, string blockedBy = null,
            bool startup = false, bool reportSuccess = true)
        {
            var results = startup ? Startup : Initialization;
            if (blockedBy != null || !enabled)
            {
                results[step] = blockedBy == null ? "disabled" : "blocked by " + blockedBy;
                return false;
            }

            try
            {
                action();
                if (reportSuccess) results[step] = "completed";
                else results.Remove(step);
                return true;
            }
            catch (Exception error)
            {
                var root = error.GetBaseException();
                string detail = error == root ? error.Message :
                    $"{error.Message} ({root.GetType().Name}: {root.Message})";
                detail = detail.Replace('\r', ' ').Replace('\n', ' ').Replace('<', '‹').Replace('>', '›');
                if (detail.Length > 350) detail = detail.Substring(0, 350) + "...";
                results[step] = $"failed ({error.GetType().Name}): {detail}";
                if (!startup) Record("initialization failed: " + step);
                Debug.LogError($"[ArtisanWorkshop] Initialization failed at {step}: {error}");
                return false;
            }
        }

        internal static void Cleanup(string step, Action action) => Run("Cleanup failed at " + step, action);

        internal static void Run(string failureContext, Action action)
        {
            try { action(); }
            catch (Exception error) { Debug.LogError($"[ArtisanWorkshop] {failureContext}: {error}"); }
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
            var mods = ModLoader.Mods;
            var mod = mods.Find(loaded => loaded.Manifest.ID == ModEntry.Id);
            var report = new StringBuilder();
            report.AppendLine("Artisan Workshop diagnostics");
            report.AppendLine($"Game {SafeToken(Application.version)} | " +
                $"Artisan Workshop {SafeToken(mod?.Manifest.ModVersion)} | {session ?? "no save initialization observed"}");
            report.AppendLine($"Absolute Pure: configured={Options.PureGradeConfigured}, " +
                $"session-active={Options.PureGradeActive}");
            var purityConditions = ItemConditionList.conditionChemicalPurity;
            List<ItemCondition> labelerConditions = null;
            ItemConditionList.conditionLookup?.TryGetValue("CATEGORY_CHEMICAL_PURITY", out labelerConditions);
            report.AppendLine($"Absolute Pure registry: {DescribePureGrade(purityConditions)}; " +
                $"labeler source registry: {DescribePureGrade(labelerConditions)}");
            report.AppendLine($"Catalog rows: {PackagingRecipe.All.Count}; " +
                $"packaging machine factory={DirectoryMaster.Has<GameItem>(PackagingMachine.Id)}, " +
                $"coffee factory={DirectoryMaster.Has<GameItem>(CoffeeRecipe.Id)}");
            report.AppendLine($"Session settings (configured/active): " +
                $"drug-recipes={Options.DrugRecipesConfigured}/{Options.DrugRecipesActive}, " +
                $"filter-containers={Options.FilterContainersConfigured}/{Options.FilterContainersActive}, " +
                $"ras-tank={Options.RasTankUpgradeConfigured}/{Options.RasTankUpgradeActive}");
            report.AppendLine($"Settings: sealed-ready={SealedPacks.IsReady}, " +
                $"hardcore={Options.HardcorePackingActive}, " +
                $"whole-pack-heat={Options.WholePackHeat}, packing-premium={Options.PackingPremiumMode}, " +
                $"double-click={Options.DoubleClickUnpack}, discard-empty={Options.DiscardEmptyPacks}, " +
                $"packed-chemistry={Options.PackedChemRecipes}, count-badge={Options.ShowPackCountBadge}, " +
                $"storage-tooltip={Options.OptimizeStorageTooltip}, on-demand-value={Options.OnDemandContainerEstimate}");
            report.AppendLine("Pack customer buying: " + PackCompatibility.CustomerBuyingStatus);
            AppendInitialization(report, "Startup and item registration", Startup);
            AppendInitialization(report, "Save initialization", Initialization);
            report.AppendLine("Recent workshop events:");
            foreach (string entry in Events) report.AppendLine(entry);
            report.AppendLine("Current store: " + Snapshot());
            report.AppendLine("Most recent return:");
            report.AppendLine(returnBefore ?? "(no beginning observed)");
            report.AppendLine(returnAfter ?? "(no ending observed)");
            NightInventoryDiagnostics.AppendReport(report);
            BlenderDiagnostics.AppendReport(report);
            PackTradeTiming.AppendReport(report);
            report.AppendLine("Enabled mods:");
            foreach (LoadedMod loaded in mods)
                if (loaded.IsEnabled)
                    report.AppendLine(SafeToken(loaded.Manifest.ID) + " " + SafeToken(loaded.Manifest.ModVersion));
            return report.ToString();
        }

        private static string DescribePureGrade(List<ItemCondition> conditions)
        {
            if (conditions == null) return "unavailable";
            return conditions.Any(condition => condition?.identifier == PureGrade.GradeId) ? "present" : "absent";
        }

        private static void AppendInitialization(StringBuilder report, string title, Dictionary<string, string> results)
        {
            report.AppendLine(title + ":");
            if (results.Count == 0) report.AppendLine("(not observed)");
            foreach (var step in results.OrderBy(entry => entry.Value == "completed" || entry.Value == "disabled"))
                report.AppendLine($"  {step.Key}: {step.Value}");
        }

        private static void Open()
        {
            if (CustomUIManager.Instance == null) return;
            window?.Close();
            string report = BuildReport();
            string layer = StoreUIManager.Instance == null ? "menu" : "meta";
            var builder = CustomUIManager.Instance.CreateWindow(WindowId,
                Loc.Get("diagnostics_title", "问题反馈", "Issue report"), layer)
                .SetSize(680f, 500f).SetCloseOnEscape();
            builder.AddLabel(Loc.Get("diagnostics_preview", "请预览以下内容，复制后可粘贴到反馈帖。",
                "Review the report below before copying it into your feedback post."));
            if (NightInventoryDiagnostics.CanArm)
            {
                string queuedText = Loc.Get("diagnostics_night_queued", "已预约记录下一夜，过夜后重新打开报告。",
                    "Next night queued. Reopen this report after sleeping.");
                CustomUIElement captureButton = null;
                builder.AddButton(Loc.Get("diagnostics_record_night", "记录下一夜库存", "Record next night's inventory"), () =>
                {
                    if (!NightInventoryDiagnostics.Arm()) return;
                    // Its patches sit on every blend and machine button, so they wait for this request too.
                    Initialize("blender diagnostics patches", BlenderDiagnostics.Install, Options.DrugRecipesActive);
                    captureButton.SetText(queuedText).SetInteractable(false);
                });
                captureButton = builder.Last;
                if (NightInventoryDiagnostics.IsArmed)
                    captureButton.SetText(queuedText).SetInteractable(false);
            }
            builder.BeginScrollFlexible().AddLabel("<noparse>" + report + "</noparse>").End();
            builder.AddLabel(" ");
            var copyStatus = builder.Last;
            builder.BeginRow(12f, TextAnchor.MiddleCenter);
            builder.AddButton(Loc.Get("diagnostics_copy", "复制诊断报告", "Copy diagnostic report"), () =>
            {
                GUIUtility.systemCopyBuffer = report;
                copyStatus.SetText(
                    Loc.Get("diagnostics_copied", "已复制，可粘贴到反馈帖。", "Copied. Paste it into your feedback post."));
            });
            builder.AddButton(Loc.Get("diagnostics_copy_log_path", "复制 Player.log 路径", "Copy Player.log path"), () =>
            {
                string path = Application.consoleLogPath;
                if (string.IsNullOrEmpty(path))
                {
                    copyStatus.SetText(Loc.Get("diagnostics_log_path_unavailable", "Unity 未提供当前日志路径。",
                        "Unity did not provide a log path."));
                    return;
                }

                GUIUtility.systemCopyBuffer = path;
                copyStatus.SetText(Loc.Get("diagnostics_log_path_copied", "已复制日志路径，可粘贴到上传窗口的文件名栏。",
                    "Log path copied. Paste it into the upload dialog's file name field."));
            });
            builder.End();
            window = builder.OnClose(() => window = null).Show();
        }

        internal static void InstallMenu(Harmony patches) =>
            patches.Patch(AccessTools.Method(typeof(GameOptionUIManager), "BuildSection"),
                postfix: new HarmonyMethod(typeof(WorkshopDiagnostics), nameof(AddFeedbackOption)));

        private static void AddFeedbackOption(CustomUIBuilder __0, GameOptionRegistry.Section __1)
        {
            if (!ModEntry.Enabled || __1.id != ModEntry.Id) return;
            __0.AddButton(Loc.Get("diagnostics_title", "问题反馈", "Issue report"), Open);
            __0.AddSpace(12f);
        }
    }
}
