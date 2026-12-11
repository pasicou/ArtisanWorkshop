using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private static SealedWithdrawalPanel withdrawalWindow;
        private static int withdrawalEscapeFrame = -1;
        private static GameItem doubleClickWithdrawalTarget;

        internal static void CloseWithdrawal()
        {
            var panel = withdrawalWindow;
            withdrawalWindow = null;
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(panel.gameObject);
            }
        }

        internal static void InstallWithdrawal(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction",
                new[] { typeof(GameItem), typeof(Vector2) }),
                prefix: Hook(nameof(BeginDoubleClickWithdrawal)),
                finalizer: Hook(nameof(EndDoubleClickWithdrawal)));
            patches.Patch(AccessTools.Method(typeof(ItemMouseDoubleClickHandler), "ClickAction",
                new[] { typeof(GameItem), typeof(Vector2), typeof(bool), typeof(bool) }),
                prefix: Hook(nameof(RouteSealedClick)));
            patches.Patch(AccessTools.Method(typeof(StoreUIManager), nameof(StoreUIManager.CheckRaycast), Type.EmptyTypes),
                postfix: Hook(nameof(WithdrawalRaycast)));
            patches.Patch(AccessTools.Method(typeof(StoreUIManager), nameof(StoreUIManager.ResolveEscape), Type.EmptyTypes),
                prefix: Hook(nameof(WithdrawalEscape)));
            patches.Patch(AccessTools.Method(typeof(PixelWindow), nameof(PixelWindow.NextFocusStamp), Type.EmptyTypes),
                postfix: Hook(nameof(WithdrawalFocusChanged)));
        }

        private static bool UsesDoubleClickWithdrawal(GameItem item) =>
            ModEntry.Enabled && Options.DoubleClickUnpack && IsSealedPack(item);

        private static void BeginDoubleClickWithdrawal(GameItem __0, out GameItem __state)
        {
            __state = doubleClickWithdrawalTarget;
            doubleClickWithdrawalTarget = UsesDoubleClickWithdrawal(__0) ? __0 : null;
        }

        private static void EndDoubleClickWithdrawal(GameItem __state) =>
            doubleClickWithdrawalTarget = __state;

        private static void RouteSealedClick(GameItem __0, ref bool __2, ref bool __3)
        {
            if (!UsesDoubleClickWithdrawal(__0)) return;
            // The game's single-click activation can run before the second click arrives.
            __3 = ReferenceEquals(doubleClickWithdrawalTarget, __0);
            if (__3) __2 = false;
        }

        private static void ActivateWithdrawal(GameItem pack)
        {
            if (ReferenceEquals(doubleClickWithdrawalTarget, pack))
                TryWithdrawAll(pack, fromActivation: true);
            else
                OpenWithdrawalWindow(pack);
        }

        private static bool TryWithdrawAll(GameItem pack, bool fromActivation = false) =>
            TryGetUnpackablePayload(pack, out var payload) &&
            TryWithdraw(pack, payload, payload.Entries, payload.TotalItemCount(), fromActivation);

        private static void WithdrawalRaycast(StoreUIManager __instance)
        {
            if (withdrawalWindow != null && withdrawalWindow.ContainsPointer())
                __instance.hoveringStoreUI = true;
        }

        private static bool WithdrawalEscape(ref bool __result)
        {
            if (withdrawalWindow == null && withdrawalEscapeFrame != Time.frameCount) return true;
            withdrawalEscapeFrame = Time.frameCount;
            CloseWithdrawal();
            __result = true;
            return false;
        }

        private static void WithdrawalFocusChanged()
        {
            if (withdrawalWindow != null && Input.anyKeyDown) withdrawalWindow.ObserveNativeFocus();
        }

        private static GridShape GetEntryShape(SealedEntry entry, bool allowFactory = true)
        {
            if (entry.ModifiedShape != null) return RestoreShape(entry.ModifiedShape);
            if (entry.Shape?.Cells != null) return RestoreShape(entry.Shape);
            if (entry.Shape != null)
            {
                if (entry.Shape.Width <= 0 || entry.Shape.Height <= 0 || entry.Shape.Data == null ||
                    entry.Shape.Data.Length != (long)entry.Shape.Width * entry.Shape.Height) return null;
                return new GridShapeBuilder().SetData(entry.Shape.Data, entry.Shape.Width);
            }
            return allowFactory ? GetBaseline(entry.Identifier)?.Shape : null;
        }

        internal static int GetOccupiedCells(SealedEntry entry, bool allowFactory = true)
        {
            if (entry.OccupiedCells > 0) return entry.OccupiedCells;
            if (!allowFactory)
            {
                SealedShape saved = entry.ModifiedShape ?? entry.Shape;
                if (saved == null || saved.Width <= 0 || saved.Height <= 0) return 0;
                long size = (long)saved.Width * saved.Height;
                int area = 0;
                if (saved.Cells?.LongLength == size)
                {
                    foreach (byte cell in saved.Cells)
                        if (cell == 1) area++;
                }
                else if (entry.ModifiedShape == null && saved.Cells == null && saved.Data?.Length == size)
                {
                    foreach (char cell in saved.Data)
                        if (cell == '1') area++;
                }
                return area;
            }
            try
            {
                GridShape shape = GetEntryShape(entry, allowFactory);
                return shape == null ? 0 : GridPacking.GetArea(shape);
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        }

        internal static (string Id, string Atlas, string Sprite, int Cells) GetSpecification(SealedEntry entry) =>
            (entry.Identifier, entry.SpriteAtlasPath, entry.SpritePath, GetOccupiedCells(entry, allowFactory: false));

        private static int WithdrawalSize(string id, string sprite)
        {
            switch (id)
            {
                case "large_fish_fillet": return 4;
                case "fish_fillet":
                case "raw_meat":
                case "eel_fillet": return 3;
                case "small_fish_fillet":
                case "small_raw_meat":
                case "small_eel_fillet": return 2;
                case "tiny_fish_fillet": return 1;
                case "nutrifruit":
                case "fillerweed":
                case "kotton_fiber":
                case "meal_cap":
                case "dream_cap":
                    if (sprite == null) return 0;
                    if (sprite.EndsWith("_xl", StringComparison.Ordinal)) return 5;
                    if (sprite.EndsWith("_l", StringComparison.Ordinal)) return 4;
                    return sprite.EndsWith("_s", StringComparison.Ordinal) ? 2 : 3;
                default: return 0;
            }
        }

        private static string WithdrawalSizeLabel(int size)
        {
            switch (size)
            {
                case 5: return Loc.Get("ui_sealed_size_huge", "超大", "XL");
                case 4: return Loc.Get("ui_sealed_size_large", "大", "L");
                case 3: return Loc.Get("ui_sealed_size_medium", "中", "M");
                case 2: return Loc.Get("ui_sealed_size_small", "小", "S");
                case 1: return Loc.Get("ui_sealed_size_tiny", "极小", "XS");
                default: return "";
            }
        }

        private static void OpenWithdrawalWindow(GameItem pack)
        {
            var manager = CustomUIManager.Instance;
            if (manager == null || !(pack is GameItemElement item) ||
                !TryGetUnpackablePayload(pack, out _)) return;
            var layer = manager.GetLayerRoot("overlay");
            if (layer == null) return;

            IGrouping<(string Id, string Atlas, string Sprite, int Cells), SealedEntry>[] groups = null;
            string raw = null;
            SealedWithdrawalPanel panel = null;
            bool Refresh()
            {
                if (!TryGetUnpackablePayload(pack, out var current)) return false;
                string latest = pack.GetTagReadonly(PayloadTag).GetString();
                if (groups != null && string.Equals(raw, latest, StringComparison.Ordinal)) return true;

                var previous = panel.Selected;
                var key = groups != null && previous >= 0 ? groups[previous].Key : default;
                var oldQuantity = groups == null ? 1 : panel.Quantity;
                var fresh = current.Entries.Where(entry => entry.Quantity > 0).GroupBy(GetSpecification)
                    .OrderByDescending(group => WithdrawalSize(group.Key.Id, group.Key.Sprite)).ToArray();
                if (fresh.Length == 0) return false;
                var sizes = fresh.Select(group => WithdrawalSize(group.Key.Id, group.Key.Sprite)).ToArray();
                var labels = fresh.Select((group, index) =>
                {
                    int size = sizes[index];
                    if (size > 0 && Array.IndexOf(sizes, size) == Array.LastIndexOf(sizes, size))
                        return WithdrawalSizeLabel(size);
                    var entry = group.First();
                    return string.IsNullOrEmpty(entry.DisplayName) ? entry.Name ?? entry.Identifier : entry.DisplayName;
                }).ToArray();
                var distinctLabels = (string[])labels.Clone();
                for (int i = 0; i < labels.Length; i++)
                {
                    if (Array.IndexOf(labels, labels[i]) == Array.LastIndexOf(labels, labels[i])) continue;
                    string id = fresh[i].Key.Id;
                    if (id == "meal_cap" || id == "dream_cap")
                    {
                        distinctLabels[i] += id == "meal_cap"
                            ? Loc.Get("ui_sealed_source_catalog", " · 目录", " · Catalog")
                            : Loc.Get("ui_sealed_source_hydro", " · 水培", " · Hydroponic");
                    }
                    else
                    {
                        distinctLabels[i] += " · " + fresh[i].Key.Cells;
                    }
                }
                int selected = groups == null ? 0 : Array.FindIndex(fresh, group => group.Key.Equals(key));
                int quantity = selected < 0 ? 0 : oldQuantity;
                groups = fresh;
                raw = latest;
                panel.ShowGroups(distinctLabels, groups.Select(group => group.Sum(entry => entry.Quantity)).ToArray(),
                    Math.Max(0, selected), quantity);
                return true;
            }

            void Confirm()
            {
                string before = raw;
                if (!Refresh())
                {
                    CloseWithdrawal();
                    return;
                }
                if (!string.Equals(before, raw, StringComparison.Ordinal) || panel.Quantity <= 0 ||
                    !TryGetUnpackablePayload(pack, out var current)) return;
                if (TryWithdraw(pack, current, groups[panel.Selected], panel.Quantity) && !Refresh()) CloseWithdrawal();
            }

            CloseWithdrawal();
            panel = SealedWithdrawalPanel.Create(layer, item, Refresh, Confirm, () =>
            {
                if (TryWithdrawAll(pack) || !Refresh()) CloseWithdrawal();
            }, CloseWithdrawal);
            withdrawalWindow = panel;
            if (!Refresh()) CloseWithdrawal();
        }
    }
}
