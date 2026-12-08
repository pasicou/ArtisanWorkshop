using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private static CustomUIWindow withdrawalWindow;

        internal static void CloseWithdrawal() => withdrawalWindow?.Close();

        private static GridShape GetEntryShape(SealedEntry entry)
        {
            if (entry.ModifiedShape != null) return RestoreShape(entry.ModifiedShape);
            if (entry.Shape?.Cells != null) return RestoreShape(entry.Shape);
            if (entry.Shape != null)
            {
                if (entry.Shape.Width <= 0 || entry.Shape.Height <= 0 || entry.Shape.Data == null ||
                    entry.Shape.Data.Length != (long)entry.Shape.Width * entry.Shape.Height) return null;
                return new GridShapeBuilder().SetData(entry.Shape.Data, entry.Shape.Width);
            }
            return GetBaseline(entry.Identifier)?.Shape;
        }

        internal static int GetOccupiedCells(SealedEntry entry)
        {
            if (entry.OccupiedCells > 0) return entry.OccupiedCells;
            try
            {
                GridShape shape = GetEntryShape(entry);
                return shape == null ? 0 : GridPacking.GetArea(shape);
            }
            catch (InvalidOperationException)
            {
                return 0;
            }
        }

        internal static (string Id, string Atlas, string Sprite, int Cells) GetSpecification(SealedEntry entry)
        {
            int cells = GetOccupiedCells(entry);
            if (!string.IsNullOrEmpty(entry.SpriteAtlasPath) && !string.IsNullOrEmpty(entry.SpritePath))
                return (entry.Identifier, entry.SpriteAtlasPath, entry.SpritePath, cells);

            var defaults = GetBaseline(entry.Identifier);
            return (entry.Identifier, defaults?.SpriteAtlasPath, defaults?.SpritePath, cells);
        }

        private static void OpenWithdrawalWindow(GameItem pack,
            (string Id, string Atlas, string Sprite, int Cells)? desiredGroup = null)
        {
            var manager = CustomUIManager.Instance;
            if (manager == null || !TryGetUnpackablePayload(pack, out var payload)) return;
            string raw = pack.GetTagReadonly(PayloadTag).GetString();
            var groups = payload.Entries.Where(entry => entry.Quantity > 0).GroupBy(GetSpecification).ToArray();
            if (groups.Length == 0) return;
            int selected = desiredGroup.HasValue
                ? Math.Max(0, Array.FindIndex(groups, group => group.Key.Equals(desiredGroup.Value)))
                : 0;
            int quantity = 1;
            bool updating = false;
            CustomUIElement slider = null;
            CustomUIElement input = null;

            int Available() => groups[selected].Sum(entry => entry.Quantity);

            void SetQuantity(int value, bool writeInput)
            {
                if (updating || input?.input == null) return;
                updating = true;
                try
                {
                    quantity = Math.Max(1, Math.Min(value, Available()));
                    if (slider?.slider != null)
                    {
                        slider.slider.maxValue = Available();
                        slider.SetFloat(quantity, notify: false);
                    }
                    if (writeInput) input.SetString(quantity.ToString(CultureInfo.InvariantCulture), notify: false);
                }
                finally { updating = false; }
            }

            void Confirm()
            {
                if (!TryGetUnpackablePayload(pack, out var current))
                {
                    CloseWithdrawal();
                    return;
                }
                var key = groups[selected].Key;
                if (!ReferenceEquals(current, payload) ||
                    !string.Equals(raw, pack.GetTagReadonly(PayloadTag).GetString(), StringComparison.Ordinal))
                {
                    OpenWithdrawalWindow(pack, key);
                    return;
                }
                if (input?.input == null || !int.TryParse(input.input.text, out int requested) ||
                    requested < 1 || requested > Available())
                {
                    SetQuantity(quantity, true);
                    return;
                }
                if (!TryWithdraw(pack, current, groups[selected], requested)) return;
                if (TryGetUnpackablePayload(pack, out _)) OpenWithdrawalWindow(pack, key);
                else CloseWithdrawal();
            }

            string Label(SealedEntry entry) => string.IsNullOrEmpty(entry.DisplayName)
                ? entry.Name ?? entry.Identifier
                : entry.DisplayName;

            CloseWithdrawal();
            var builder = manager.CreateWindow(ModEntry.Id + "_sealed_withdrawal", pack.GetDisplayName())
                .SetSize(425f, groups.Length > 1 ? 132f : 100f).SetCloseOnEscape();
            if (groups.Length > 1)
            {
                var labels = groups.Select(group => Label(group.First())).ToArray();
                var choices = groups.Select((group, index) =>
                {
                    string label = labels[index];
                    if (group.Key.Cells > 0 && Array.IndexOf(labels, label) != Array.LastIndexOf(labels, label))
                        label += " · " + Loc.Get("ui_sealed_cells", "占格", "Cells") + " " + group.Key.Cells;
                    return label + " ×" + group.Sum(entry => entry.Quantity);
                }).ToArray();
                builder.AddDropdown(choices, selected, index =>
                {
                    if (updating || input?.input == null || index < 0 || index >= groups.Length) return;
                    selected = index;
                    SetQuantity(quantity, true);
                });
            }

            builder.BeginRow();
            if (manager.GetPrefab(CustomUIManager.ElementKind.Slider, meta: false) != null)
            {
                builder.AddSlider(1, Available(), 1, value => SetQuantity((int)value, true), wholeNumbers: true);
                slider = builder.Last;
            }
            builder.AddInput("", "1", onChanged: value =>
            {
                if (input != null) SetQuantity(int.TryParse(value, out int parsed) ? parsed : quantity, true);
            }, onTyping: value =>
            {
                if (input != null && int.TryParse(value, out int parsed)) SetQuantity(parsed, false);
            });
            input = builder.Last?.SetFixedWidth(56f);
            builder.AddButton(Loc.Get("ui_sealed_take", "取出", "Take Out"), Confirm).End();
            CustomUIWindow window = null;
            window = builder.OnClose(() =>
            {
                if (ReferenceEquals(withdrawalWindow, window)) withdrawalWindow = null;
            }).Show();
            withdrawalWindow = window;
        }
    }
}
