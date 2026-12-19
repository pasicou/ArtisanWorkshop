using System.Globalization;
using TMPro;

namespace ArtisanWorkshop
{
    internal static class PackagingChangeNotice
    {
        private const string SeenKey = "packaging_change_notice_seen";
        private const string LegacyReadKey = "packaging_change_notice_read_version_0.2.6";
        private const string WindowId = ModEntry.Id + "_changelog";
        private static CustomUIWindow changelogWindow;

        internal static void Show(PixelWindow machineWindow, bool requested = false)
        {
            string version = ModEntry.ModVersion;
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !PlayerStore.HasInstance ||
                string.IsNullOrEmpty(version) || changelogWindow?.IsVisible == true) return;

            if (!requested && ModHelper.GetModDataBool(ModEntry.Id, SeenKey)) return;
            if (!requested && ModHelper.GetModDataBool(ModEntry.Id, LegacyReadKey))
            {
                ModHelper.SetModDataBool(ModEntry.Id, SeenKey, true);
                return;
            }

            var dialog = GenericConfirmationUIManager.Instance;
            if (dialog == null || dialog.panel == null || dialog.panel.activeSelf) return;

            var store = PlayerStore.Instance;
            string body = Loc.Get("machine_packaging_change_notice",
                "包装用法\n\n双击或右键「打开」包装，可逐件取放；也可把同类物品拖到包上直接添加。\n\n右键「激活」取出一件，「卸载」取出全部物品，放不下的留在包内。双击的作用可在设置的「双击包装」中更改。",
                "Using packs\n\nDouble-click a pack or right-click and select Open to take out or add items. You can also refill a pack by dropping matching items onto it.\n\nActivate takes out one item. Unload takes out all that fit in your inventory; the rest stays inside. Change what a double-click does under Double-Click a Pack in the settings.");
            string message = body;
            var labelPrefab = CustomUIManager.Instance?.GetPrefab(CustomUIManager.ElementKind.Label, meta: true);
            if (labelPrefab != null &&
                labelPrefab.GetComponentInChildren<TextMeshProUGUI>(includeInactive: true) is TextMeshProUGUI logLabel)
            {
                string fontSize = logLabel.fontSize.ToString(CultureInfo.InvariantCulture);
                message = "<size=" + fontSize + ">" + message + "</size>";
            }

            dialog.OpenPanel(message,
                ChangelogLabel(), Loc.Get("machine_packaging_change_acknowledge", "知道了", "Got it"),
                () => ModHelper.Delay(ModEntry.Id, 0f, () => OpenChangelog(machineWindow, store, version)));
            PackagingNoticeLayout.Apply(dialog);
            if (IsCurrentStore(store))
                ModHelper.SetModDataBool(ModEntry.Id, SeenKey, true);
        }

        internal static string ChangelogLabel() =>
            Loc.Get("machine_packaging_change_log", "更新日志", "Changelog");

        private static bool IsCurrentStore(PlayerStore store) =>
            ModEntry.Enabled && !SaveManager.IsDecoding && PlayerStore.HasInstance &&
            ReferenceEquals(store, PlayerStore.Instance);

        private static void OpenChangelog(PixelWindow machineWindow, PlayerStore store, string version)
        {
            if (!IsCurrentStore(store) || !machineWindow.IsVisible() || changelogWindow?.IsVisible == true) return;
            var ui = CustomUIManager.Instance;
            if (ui == null) return;

            string locale = Loc.IsChinese ? "zh-cn" : "en-us";
            string log = ModHelper.ReadModFileText(ModEntry.Id, "changelog/" + locale + ".txt");
            var builder = ui.CreateWindow(WindowId, ChangelogLabel() + " · " + version, "meta")
                .SetSize(600f, 440f).SetCloseOnEscape();
            builder.BeginScrollFlexible().AddLabel("<noparse>" + log + "</noparse>").End();
            changelogWindow = builder.OnClose(() =>
            {
                changelogWindow = null;
                if (IsCurrentStore(store) && machineWindow.IsVisible())
                    ModHelper.Delay(ModEntry.Id, 0f, () =>
                    {
                        if (IsCurrentStore(store) && machineWindow.IsVisible()) Show(machineWindow, requested: true);
                    });
            }).Show();
        }

        internal static void Close()
        {
            changelogWindow?.Close();
            var dialog = GenericConfirmationUIManager.Instance;
            if (dialog != null && dialog.panel != null &&
                dialog.panel.GetComponent<PackagingNoticeLayout>()?.IsShowing == true)
                dialog.ClosePanel();
        }
    }
}
