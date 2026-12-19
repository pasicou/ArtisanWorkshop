using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static class DoubleClickUnpack
    {
        internal const string Tag = "artisan_workshop_double_click_unpack";
        private const string PatchId = ModEntry.Id + ".double_click_unpack";
        private static Harmony harmony;

        internal static bool IsUnpacking { get; private set; }

        private struct UnpackEntry
        {
            internal readonly GameItem Item;
            internal readonly GameInventory OriginalParent;
            internal readonly GridShape OriginalShape;

            internal UnpackEntry(GameItem item, GameInventory originalParent)
            {
                Item = item;
                OriginalParent = originalParent;
                OriginalShape = item.modifiedShape?.Clone();
            }
        }

        internal static bool IsMarked(GameItem item) => item != null && item.IsTag(Tag);

        internal static void MarkIfEnabled(GameItem pack)
        {
            if (!Options.DoubleClickUnpack || pack == null) return;
            pack.EnableTag(Tag);
            ApplyRuntimeState(pack);
        }

        private static void ApplyRuntimeState(GameItem pack)
        {
            pack.activateDefault = false;
            pack.EnableTag("IS_UNLOAD_DISABLED_TAG");
            pack.shortDescription = Loc.Get("item_double_click_pack_desc",
                "激活拆开后直接取出里面的全部物品。",
                "Activate to unpack all contents.");
        }

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(
                    AccessTools.Method(typeof(StorageExpansionHelper), nameof(StorageExpansionHelper.RestoreTabs),
                        new[] { typeof(GameItem) }),
                    postfix: new HarmonyMethod(typeof(DoubleClickUnpack), nameof(RestoreMarkedPack)));
                patches.Patch(
                    AccessTools.Method(typeof(ItemMouseDoubleClickHandler), nameof(ItemMouseDoubleClickHandler.OpenContentAction),
                        new[] { typeof(GameItem), typeof(Vector2) }),
                    prefix: new HarmonyMethod(typeof(DoubleClickUnpack), nameof(BlockOpenContent)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.MayActivateSlotItem), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(DoubleClickUnpack), nameof(MayActivate)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.CanActivateSlotItem), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(DoubleClickUnpack), nameof(CanActivate)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.ActivateSlotItem), Type.EmptyTypes),
                    prefix: new HarmonyMethod(typeof(DoubleClickUnpack), nameof(Activate)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        private static void RestoreMarkedPack(GameItem item)
        {
            if (ModEntry.Enabled && IsMarked(item))
                ApplyRuntimeState(item);
        }

        private static bool BlockOpenContent(GameItem newItem)
        {
            return !(ModEntry.Enabled && IsMarked(newItem));
        }

        private static bool MayActivate(GameItem __instance, ref bool __result)
        {
            if (!ModEntry.Enabled || !IsMarked(__instance)) return true;
            __result = CanUnpack(__instance);
            return false;
        }

        private static bool CanActivate(GameItem __instance, ref bool __result)
        {
            if (!ModEntry.Enabled || !IsMarked(__instance)) return true;
            __result = CanUnpack(__instance);
            return false;
        }

        private static bool Activate(GameItem __instance)
        {
            if (!ModEntry.Enabled || !IsMarked(__instance)) return true;
            TryUnpack(__instance);
            return false;
        }

        private static bool CanUnpack(GameItem pack) =>
            ModEntry.Enabled && !SaveManager.IsDecoding && !IsUnpacking && pack != null &&
            !(pack is GameItemElement element && element.IsDestroyed()) &&
            !pack.forceDisableActivate && pack.parentInventory != null &&
            GeneralHelper.IsItemEffectivelyOwned(pack);

        private static void TryUnpack(GameItem pack)
        {
            if (!CanUnpack(pack)) return;
            long started = Stopwatch.GetTimestamp();

            var entries = CollectDirectContents(pack);
            foreach (UnpackEntry entry in entries)
            {
                if (entry.OriginalShape == null || entry.Item.unitCount <= 0 ||
                    entry.Item.MaxNumRemove() < entry.Item.unitCount)
                    return;
            }

            var destinations = BuildDestinations(pack);
            if (entries.Count > 0 && destinations.Count == 0) return;

            int attemptedCount = 0;
            bool contentsPlaced = false;
            IsUnpacking = true;
            try
            {
                foreach (UnpackEntry entry in entries)
                {
                    attemptedCount++;
                    if (!TryMoveToDestinations(destinations, pack, entry.Item)) return;
                }

                pack.CloseContentWindow();
                contentsPlaced = true;
                pack.Destroy();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Double-click unpack failed: " + error.Message);
                return;
            }
            finally
            {
                try
                {
                    if (!contentsPlaced) Rollback(entries, attemptedCount);
                }
                finally
                {
                    IsUnpacking = false;
                }
            }

            AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
            OverlayHandler.current?.UpdateInventoryStateUI();
            double unpackMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Unpack mode=doubleClick id={pack.identifier} items={entries.Count} unpackMs={unpackMs:F2} frameMs={Time.unscaledDeltaTime * 1000f:F2}"));
            WorkshopDiagnostics.Record($"container unpack id={pack.identifier} contents={entries.Count}");
        }

        private static List<UnpackEntry> CollectDirectContents(GameItem pack)
        {
            var entries = new List<UnpackEntry>();
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(pack))
            {
                if (child == null || child.parentInventory == null) continue;
                if (!ReferenceEquals(child.parentInventory.GetParentItem(), pack)) continue;
                entries.Add(new UnpackEntry(child, child.parentInventory));
            }
            return entries;
        }

        private static List<GraphNodeStorage> BuildDestinations(GameItem pack)
        {
            var destinations = new List<GraphNodeStorage>(6);
            AddDestination(destinations, pack.parentInventory, pack);
            var store = EmporiumEntry.Instance;
            if (store != null)
            {
                if (MapUIManager.Instance != null && MapUIManager.Instance.isOutside)
                    AddDestination(destinations, store.afterhourWindow, pack);
                AddDestination(destinations, store.backInvinvElement, pack);
                AddDestination(destinations, store.invElement, pack);
                AddDestination(destinations, store.showcaseElement, pack);
                AddDestination(destinations, store.frontInvinvElement, pack);
            }
            return destinations;
        }

        private static void AddDestination(List<GraphNodeStorage> destinations, GraphNodeStorage candidate, GameItem pack)
        {
            if (candidate == null || ReferenceEquals(candidate, pack)) return;
            if (candidate is GameInventory inv && IsInsidePack(inv, pack)) return;
            if (!destinations.Contains(candidate)) destinations.Add(candidate);
        }

        private static bool IsInsidePack(GameInventory inventory, GameItem pack)
        {
            for (GameItem current = inventory?.GetParentItem(); current != null; current = current.parentInventory?.GetParentItem())
            {
                if (ReferenceEquals(current, pack)) return true;
            }
            return false;
        }

        private static bool TryMoveToDestinations(List<GraphNodeStorage> destinations, GameItem pack, GameItem item)
        {
            foreach (GraphNodeStorage destination in destinations)
            {
                SlotMarker slot = destination.TryFindOneValidInventorySlot(item);
                if (!PackagingMachine.CanMoveWholeItem(slot, item) || slot.inventory == null || slot.itemGridShape == null ||
                    IsInsidePack(slot.inventory, pack)) continue;

                // A failed native transfer can already have detached the item.
                int count = item.unitCount;
                return slot.TryAcceptOnce(count) == count && ReferenceEquals(item.parentInventory, slot.inventory);
            }
            return false;
        }

        private static void Rollback(List<UnpackEntry> entries, int attemptedCount)
        {
            for (int i = attemptedCount - 1; i >= 0; i--)
            {
                UnpackEntry entry = entries[i];
                try
                {
                    if (RestoreOriginalPosition(entry)) continue;
                    Debug.LogError("[ArtisanWorkshop] Could not restore " + entry.Item.identifier + " during unpack rollback.");
                }
                catch (Exception error)
                {
                    Debug.LogError("[ArtisanWorkshop] Could not restore " + entry.Item.identifier + " during unpack rollback: " + error.Message);
                }
            }
        }

        private static bool RestoreOriginalPosition(UnpackEntry entry)
        {
            GameItem item = entry.Item;
            GameInventory current = item.parentInventory;
            GridShape original = entry.OriginalShape;
            if (ReferenceEquals(current, entry.OriginalParent))
            {
                GridShape shape = item.modifiedShape;
                if (shape == null || shape.minX != original.minX || shape.minY != original.minY ||
                    shape.orientation != original.orientation || shape.flipped != original.flipped)
                {
                    item.modifiedShape = original;
                    item.ValidateShapeState();
                }
                return true;
            }

            if (current != null && !current.Expel(item)) return false;
            // Restore a known previous slot, including contents that no longer pass admission.
            item.modifiedShape = original;
            return entry.OriginalParent.UncheckedAccept(item);
        }
    }
}
