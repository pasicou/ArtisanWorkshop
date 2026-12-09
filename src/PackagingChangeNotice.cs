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
                "包装已更新\n\n取货窗新增「全部取出」。开启「双击拆包」后，双击密封包即可直接取尽，右键「激活」仍可开窗选数量。\n\n新密封包一件即可成包，半包放在成品区可以补货。打包机还可单独开启「满包出货」和「禁止包装投料」。",
                "Packaging updated\n\nThe sealed pack window now has Take All. With Double-Click to Unpack enabled, double-click a sealed pack to empty it. Right-click and select Activate to choose a quantity.\n\nOne item can start a sealed pack, and partial packs can be refilled in Output. Each machine has Full Pack Output and Block Packaged Input options.");
            string reason = Loc.Get("machine_packaging_change_reason",
                "本工坊密封包与 beta 新压缩品相似，因此近期密封包改动较多。",
                "Workshop sealed packs are similar to the new beta compacted items, so sealed packs have changed quite a bit recently.");
            string message = body + "\n\n<color=#C83D39>" + reason + "</color>";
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
