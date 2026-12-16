using System;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private static GameItem doubleClickWithdrawalTarget;

        internal static void InstallWithdrawal(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(ItemMouseDoubleClickHandler), "DoubleClickAction",
                new[] { typeof(GameItem), typeof(Vector2) }),
                prefix: Hook(nameof(BeginDoubleClickWithdrawal)),
                finalizer: Hook(nameof(EndDoubleClickWithdrawal)));
            patches.Patch(AccessTools.Method(typeof(ItemMouseDoubleClickHandler), "ClickAction",
                new[] { typeof(GameItem), typeof(Vector2), typeof(bool), typeof(bool) }),
                prefix: Hook(nameof(RouteSealedClick)));
            // The game offers Open and Unload only for an item with a content window.
            var conditions = AccessTools.Method(typeof(ItemContextHandler), "UpdateConditions", Type.EmptyTypes);
            if (conditions != null)
                patches.Patch(conditions, postfix: Hook(nameof(OfferSealedOpenAndUnload)));
            var label = AccessTools.Method(typeof(ItemContextHandler), "SetButtonColor",
                new[] { typeof(RichTextElement), typeof(RichTextElement), typeof(bool) });
            if (label != null)
                patches.Patch(label, postfix: Hook(nameof(NameSealedActivate)));
            patches.Patch(AccessTools.Method(typeof(ItemMouseDoubleClickHandler),
                nameof(ItemMouseDoubleClickHandler.OpenContentAction), new[] { typeof(GameItem), typeof(Vector2) }),
                prefix: Hook(nameof(OpenSealedPack)));
            patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.TryUnloadAll), new[] { typeof(bool) }),
                prefix: Hook(nameof(UnloadSealedPack)));
            // Every way into an inventory asks it first, slot searches included. Each type is named
            // in its own call: the game's mod scanner refuses a lookup on a computed type.
            KeepShut(patches, AccessTools.DeclaredMethod(typeof(GameGridInventory),
                nameof(GameInventory.MayHaveValidInventorySlot), new[] { typeof(GameItem) }));
            KeepShut(patches, AccessTools.DeclaredMethod(typeof(GameSlotInventory),
                nameof(GameInventory.MayHaveValidInventorySlot), new[] { typeof(GameItem) }));
            KeepShut(patches, AccessTools.DeclaredMethod(typeof(GameGridScrollableInventory),
                nameof(GameInventory.MayHaveValidInventorySlot), new[] { typeof(GameItem) }));
        }

        private static void KeepShut(Harmony patches, System.Reflection.MethodInfo check)
        {
            if (check != null) patches.Patch(check, postfix: Hook(nameof(KeepPackViewItemsShut)));
        }

        // An item in a pack's window stays as it was packed: nothing goes into it where it lies.
        private static void KeepPackViewItemsShut(GameInventory __instance, ref bool __result)
        {
            if (__result && PackViews.Count != 0 && IsInsidePackViewItem(__instance)) __result = false;
        }

        private static void OfferSealedOpenAndUnload(GameItem ___currentItem, ref bool ___canOpen, ref bool ___canUnload)
        {
            if (IsInPackView(___currentItem)) ___canOpen = false;
            if (___currentItem == null || !IsSealedPack(___currentItem)) return;
            ___canOpen = TryGetOpenablePayload(___currentItem, out _);
            ___canUnload = !___currentItem.IsTag("IS_UNLOAD_DISABLED_TAG") &&
                TryGetUnpackablePayload(___currentItem, out _);
        }

        // A pack carries the item types of its contents, and the game names the button after
        // them: Consume on a pack of pills. Activating a pack takes one item out.
        private static void NameSealedActivate(RichTextElement button, RichTextElement selectedButton, bool isEnabled,
            GameItem ___currentItem, RichTextElement ___buttonActivate,
            RenderHandler.ColorPalette ___textColor, RenderHandler.ColorPalette ___textSelectColor,
            RenderHandler.ColorPalette ___textDisabledColor, RenderHandler.ColorPalette ___textSelectDisabledColor)
        {
            if (button == null || button != ___buttonActivate || ___currentItem == null ||
                !IsSealedPack(___currentItem)) return;
            bool selected = button == selectedButton;
            var color = isEnabled
                ? (selected ? ___textSelectColor : ___textColor)
                : (selected ? ___textSelectDisabledColor : ___textDisabledColor);
            button.SetText(LocHelper.GetLocalizedMechanic("handler_btn_activate"), 10000, color);
        }

        private static bool OpenSealedPack(GameItem newItem)
        {
            if (ModEntry.Enabled && IsInPackView(newItem)) return false;
            if (!ModEntry.Enabled || newItem == null || !IsSealedPack(newItem)) return true;
            ShowPackView(newItem, toggle: false);
            return false;
        }

        private static bool UnloadSealedPack(GameItem __instance, ref GameItem __result)
        {
            if (!ModEntry.Enabled || !IsSealedPack(__instance)) return true;
            __result = __instance;
            if (!__instance.IsTag("IS_UNLOAD_DISABLED_TAG")) UnloadPack(__instance);
            return false;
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

        // A click that would open a container opens the pack. Set to unpack, the double click
        // unloads it instead: what finds no room stays. Neither also activates the pack.
        private static void RouteSealedClick(GameItem __0, ref bool __2, ref bool __3)
        {
            if (!ModEntry.Enabled) return;
            // Taken out first, then opened.
            if (IsInPackView(__0))
            {
                __2 = false;
                return;
            }
            if (!IsSealedPack(__0)) return;
            if (ReferenceEquals(doubleClickWithdrawalTarget, __0))
            {
                __2 = __3 = false;
                UnloadPack(__0);
                return;
            }
            // The game's single-click activation can run before the second click arrives.
            if (Options.DoubleClickUnpack) __3 = false;
            if (!__2) return;
            __2 = __3 = false;
            ShowPackView(__0, toggle: true);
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
    }
}
