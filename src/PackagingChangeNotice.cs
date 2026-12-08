namespace ArtisanWorkshop
{
    internal static class PackagingChangeNotice
    {
        private const string ReadKeyPrefix = "packaging_change_notice_read_version_";
        private const string WindowId = ModEntry.Id + "_changelog";
        private static CustomUIWindow changelogWindow;

        internal static void Show(PixelWindow machineWindow)
        {
            string version = ModEntry.ModVersion;
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !PlayerStore.HasInstance ||
                string.IsNullOrEmpty(version) || changelogWindow?.IsVisible == true) return;

            string readKey = ReadKeyPrefix + version;
            if (ModHelper.GetModDataBool(ModEntry.Id, readKey)) return;

            var dialog = GenericConfirmationUIManager.Instance;
            if (dialog == null || dialog.panel == null || dialog.panel.activeSelf) return;

            var store = PlayerStore.Instance;
            string body = Loc.Get("machine_packaging_change_notice",
                "包装已更新\n\n旧包装可以继续使用。开启「密封包装」后，一件即可成包。把半包放在成品区，就能用散件或投料区的同配方密封包补货。激活密封包可按规格和数量取出。",
                "Packaging updated\n\nExisting packs still work. With Seal Packs on, one item can start a pack. Put a partial pack in Output to refill it with loose goods or a matching sealed pack in Input. Activate a sealed pack to choose a size and quantity.");
            string reason = Loc.Get("machine_packaging_change_reason",
                "本工坊密封包与 beta 新压缩品相似，因此近期密封包改动较多。",
                "Workshop sealed packs are similar to the new beta compacted items, so sealed packs have changed quite a bit recently.");
            dialog.OpenPanel(body + "\n\n<color=#C83D39>" + reason + "</color>",
                Loc.Get("machine_packaging_change_log", "更新日志", "Changelog"),
                Loc.Get("machine_packaging_change_acknowledge", "知道了", "Got it"),
                () => ModHelper.Delay(ModEntry.Id, 0f, () => OpenChangelog(machineWindow, store, version)),
                () =>
                {
                    if (IsCurrentStore(store))
                        ModHelper.SetModDataBool(ModEntry.Id, readKey, true);
                });
        }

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
            string title = Loc.Get("machine_packaging_change_log", "更新日志", "Changelog");
            var builder = ui.CreateWindow(WindowId, title + " · " + version, "meta")
                .SetSize(600f, 440f).SetCloseOnEscape();
            builder.BeginScrollFlexible().AddLabel("<noparse>" + log + "</noparse>").End();
            changelogWindow = builder.OnClose(() =>
            {
                changelogWindow = null;
                if (IsCurrentStore(store) && machineWindow.IsVisible())
                    ModHelper.Delay(ModEntry.Id, 0f, () =>
                    {
                        if (IsCurrentStore(store) && machineWindow.IsVisible()) Show(machineWindow);
                    });
            }).Show();
        }

        internal static void Close() => changelogWindow?.Close();
    }
}
