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
            // The game offers Unload only for an item with a content window.
            var conditions = AccessTools.Method(typeof(ItemContextHandler), "UpdateConditions", Type.EmptyTypes);
            if (conditions != null)
                patches.Patch(conditions, postfix: Hook(nameof(OfferSealedUnload)));
            patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.TryUnloadAll), new[] { typeof(bool) }),
                prefix: Hook(nameof(UnloadSealedPack)));
        }

        private static void OfferSealedUnload(GameItem ___currentItem, ref bool ___canUnload)
        {
            if (___currentItem != null && IsSealedPack(___currentItem))
                ___canUnload = !___currentItem.IsTag("IS_UNLOAD_DISABLED_TAG") &&
                    TryGetUnpackablePayload(___currentItem, out _);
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
                TogglePackView(pack);
        }

        private static bool TryWithdrawAll(GameItem pack, bool fromActivation = false) =>
            TryGetUnpackablePayload(pack, out var payload) &&
            TryWithdraw(pack, payload, payload.Entries, payload.TotalItemCount(), fromActivation);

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
