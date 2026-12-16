using System;
using System.Collections.Generic;
using HarmonyLib;
using Newtonsoft.Json;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private static readonly string[] FactoryPermitTags =
            { "CONTRABAND_ITEM_TAG", "CONTRABAND_LEVEL", "RESTRICTED_LOW", "RESTRICTED_MID", "RESTRICTED_HIGH",
              "RESTRICTED_CRITICAL" };

        private static bool KeepExplicitTag(string key) =>
            key == ChemicalHelper.CONTAINER_TEMP_TAG || key == ChemicalProductHelper.CHEMICAL_PRODUCT_PURITY_TAG ||
            Array.IndexOf(FactoryPermitTags, key) >= 0;

        private static readonly System.Reflection.FieldInfo FeaturePublicDisplay =
            AccessTools.Field(typeof(ItemFeature), "publicDisplay");
        private static readonly System.Reflection.FieldInfo FeatureActualDisplay =
            AccessTools.Field(typeof(ItemFeature), "actualDisplay");
        private static readonly System.Reflection.FieldInfo FeatureValueModifier =
            AccessTools.Field(typeof(ItemFeature), "valueModifier");
        private static readonly System.Reflection.FieldInfo FeaturePreExposeValueModifier =
            AccessTools.Field(typeof(ItemFeature), "preExposeValueModifier");
        private static readonly System.Reflection.FieldInfo FeatureUsePreExposeValue =
            AccessTools.Field(typeof(ItemFeature), "usePreExposeValue");
        private static readonly System.Reflection.FieldInfo FeatureInitiallyShown =
            AccessTools.Field(typeof(ItemFeature), "initiallyShown");

        private static SealedCondition CaptureCondition(ItemCondition condition) => condition == null ? null :
            new SealedCondition
            {
                Display = condition.display,
                Identifier = condition.identifier,
                ModValue = condition.modValue,
                ModValueDisplay = condition.modValueDisplay,
                Transformative = condition.isTransformative,
                Category = condition.category,
                HiddenAsPublic = condition.hiddenAsPublic,
                CustomValue = condition.customValue,
                ActionId = condition.onActivateActionId,
                CompareValue = condition.compareValue
            };

        private static ItemCondition RestoreCondition(SealedCondition condition) => condition == null ? null :
            new ItemCondition
            {
                display = condition.Display,
                identifier = condition.Identifier,
                modValue = condition.ModValue,
                modValueDisplay = condition.ModValueDisplay,
                isTransformative = condition.Transformative,
                category = condition.Category,
                hiddenAsPublic = condition.HiddenAsPublic,
                customValue = condition.CustomValue,
                onActivateActionId = condition.ActionId,
                compareValue = condition.CompareValue
            };

        private static SealedShape CaptureShape(GridShape shape, bool preservePosition)
        {
            var cells = new byte[shape.width * shape.height];
            for (int y = 0; y < shape.height; y++)
                for (int x = 0; x < shape.width; x++)
                    cells[y * shape.width + x] = shape.GetLocal(x, y);
            return new SealedShape
            {
                Width = shape.width,
                Height = shape.height,
                Cells = cells,
                X = preservePosition ? shape.minX : 0,
                Y = preservePosition ? shape.minY : 0,
                Orientation = shape.orientation,
                Flipped = shape.flipped,
                Outside = shape.GetOutsideBounds()
            };
        }

        private static bool SameSavedShape(GridShape first, GridShape second, bool comparePosition = true)
        {
            if (ReferenceEquals(first, second)) return true;
            if (first == null || second == null || first.width != second.width || first.height != second.height ||
                first.orientation != second.orientation || first.flipped != second.flipped ||
                first.GetOutsideBounds() != second.GetOutsideBounds() ||
                (comparePosition && (first.minX != second.minX || first.minY != second.minY))) return false;
            for (int y = 0; y < first.height; y++)
                for (int x = 0; x < first.width; x++)
                    if (first.GetLocal(x, y) != second.GetLocal(x, y)) return false;
            return true;
        }

        private static GridShape RestoreShape(SealedShape saved)
        {
            if (saved.Width <= 0 || saved.Height <= 0 || saved.Cells == null ||
                saved.Cells.LongLength != (long)saved.Width * saved.Height)
                throw new InvalidOperationException("Invalid sealed item shape.");
            return new GridShapeBuilder(saved.X, saved.Y, saved.Width, saved.Height, saved.Flipped,
                saved.Orientation).SetData(saved.Cells, saved.Width).SetDataOutside(saved.Outside);
        }

        // The native save assigns breadth-first indices to non-item nodes below each item.
        private static List<GraphNodeStorage> GetInventoryNodes(GameItem item)
        {
            var nodes = new List<GraphNodeStorage>();
            var visited = new HashSet<GraphNodeStorage>();
            var pending = new Queue<GraphNodeStorage>(item.children);
            while (pending.Count != 0)
            {
                GraphNodeStorage node = pending.Dequeue();
                if (node is GameItem || !visited.Add(node)) continue;
                nodes.Add(node);
                foreach (GraphNodeStorage child in node.children) pending.Enqueue(child);
            }
            return nodes;
        }

        private static string CaptureDescendants(GameItem root)
        {
            if (root.contentWindow == null && root.children.Count == 0) return null;
            var saved = new List<SealedChild>();
            var items = new List<GameItem> { root };
            var visited = new HashSet<GameItem> { root };
            for (int parent = 0; parent < items.Count; parent++)
            {
                foreach (GraphNodeStorage node in items[parent].children)
                    if (node is GameItem)
                        throw new InvalidOperationException("Cannot capture an item attached outside a native inventory.");
                var nodes = GetInventoryNodes(items[parent]);
                for (int slot = 0; slot < nodes.Count; slot++)
                {
                    if (!(nodes[slot] is GameInventory inventory)) continue;
                    foreach (GameItem item in inventory.childItems)
                    {
                        if (item == null || item.parentInventory != inventory || !visited.Add(item))
                            throw new InvalidOperationException("Cannot capture the sealed item's inventory tree.");
                        if (!IsSupportedSealedInventory(inventory))
                            throw new InvalidOperationException("Cannot preserve a sealed item's inventory: " + inventory.GetType().FullName);
                        items.Add(item);
                        saved.Add(new SealedChild
                        {
                            Parent = parent,
                            Slot = slot,
                            InventoryType = inventory.GetType().FullName,
                            BehindLock = item.IsTag("ITEM_BEHIND_LOCK_TAG"),
                            Entry = CaptureItem(item, 1, preservePosition: true)
                        });
                    }
                }
            }
            return saved.Count == 0 ? null : EncodeDescendants(saved);
        }

        private static string EncodeDescendants(IReadOnlyList<SealedChild> children) =>
            JsonConvert.SerializeObject(children, JsonSettings);

        private static IReadOnlyList<SealedChild> ReadDescendants(SealedEntry entry)
        {
            if (entry.Descendants == null) return Array.Empty<SealedChild>();
            if (entry.decodedChildren != null) return entry.decodedChildren;
            var children = JsonConvert.DeserializeObject<List<SealedChild>>(entry.Descendants, JsonSettings);
            if (children == null || children.Count == 0)
                throw new InvalidOperationException("Invalid sealed inventory tree.");
            for (int i = 0; i < children.Count; i++)
            {
                var child = children[i];
                if (child?.Entry == null || string.IsNullOrEmpty(child.Entry.Identifier) ||
                    child.Entry.Quantity != 1 || child.Entry.UnitCount < 1 || child.Entry.ModifiedShape == null ||
                    child.Parent < 0 || child.Parent > i || child.Slot < 0 || child.Entry.Descendants != null)
                    throw new InvalidOperationException("Invalid sealed inventory slot record.");
            }
            return entry.decodedChildren = children;
        }

        private static bool IsSupportedSealedInventory(GameInventory inventory) =>
            inventory is GameGridInventory || inventory is GameSlotInventory || inventory is GameGridScrollableInventory;

        private static void RestoreDescendants(GameItem root, SealedEntry entry, bool isOwned)
        {
            if (entry.ExactState && root.contentWindow != null) StorageExpansionHelper.RestoreTabs(root);
            if (entry.Descendants == null) return;
            var children = ReadDescendants(entry);
            var items = new List<GameItem>(children.Count + 1) { root };
            var nodes = new List<List<GraphNodeStorage>>(children.Count + 1) { GetInventoryNodes(root) };
            try
            {
                foreach (SealedChild child in children)
                {
                    GameItem item = InstantiateEntry(child.Entry, isOwned);
                    if (item == null)
                        throw new InvalidOperationException("Missing sealed child factory: " + child.Entry.Identifier);
                    items.Add(item);
                    nodes.Add(GetInventoryNodes(item));
                }
                // Fill deeper inventories first so modifiers from attachments are present when placing a container.
                var childrenByParent = new List<int>[items.Count];
                for (int i = 0; i < children.Count; i++)
                {
                    int parent = children[i].Parent;
                    (childrenByParent[parent] ??= new List<int>()).Add(i);
                }
                for (int parent = items.Count - 1; parent >= 0; parent--)
                {
                    if (childrenByParent[parent] == null) continue;
                    foreach (int index in childrenByParent[parent])
                        AttachSealedChild(children[index], items[index + 1], nodes[parent]);
                }
            }
            catch
            {
                for (int i = items.Count - 1; i >= 1; i--)
                    items[i].Destroy();
                throw;
            }
        }

        private static void AttachSealedChild(SealedChild child, GameItem item, List<GraphNodeStorage> nodes)
        {
            if (child.Slot >= nodes.Count || !(nodes[child.Slot] is GameInventory inventory) ||
                inventory.GetType().FullName != child.InventoryType || !IsSupportedSealedInventory(inventory))
                throw new InvalidOperationException("Saved inventory slot is unavailable: " + child.Entry.Identifier);

            GridShape shape = RestoreShape(child.Entry.ModifiedShape);
            item.modifiedShape = shape;
            item.modifiedXOrigin = child.Entry.ModifiedXOrigin;
            item.modifiedYOrigin = child.Entry.ModifiedYOrigin;
            item.ValidateShapeState();
            if (inventory is GameGridInventory grid)
            {
                if (!item.modifiedShape.FullyIntersects(grid.inventoryShape, (cell, bounds) => cell != 1 || bounds == 0))
                    throw new InvalidOperationException("Saved item no longer fits its inventory.");
                foreach (GameItem existing in inventory.childItems)
                    if (item.modifiedShape.Intersects(existing.modifiedShape))
                        throw new InvalidOperationException("Saved inventory slots overlap.");
            }
            else if (inventory is GameSlotInventory slot && slot.childItem != null)
                throw new InvalidOperationException("Saved inventory slot is occupied.");

            if (!RestoreInventoryPlacement(inventory, item) || item.parentInventory != inventory ||
                !SameSavedShape(item.modifiedShape, shape))
                throw new InvalidOperationException("Unable to restore the saved inventory slot.");
        }

        private static bool RestoreInventoryPlacement(GameInventory inventory, GameItem item)
        {
            if (!(inventory is GameGridScrollableInventory scroll) || !scroll.alwaysStack)
                return inventory.UncheckedAccept(item);
            scroll.alwaysStack = false;
            try { return scroll.UncheckedAccept(item); }
            finally { scroll.alwaysStack = true; }
        }

        internal sealed partial class SealedEntry
        {
            internal IReadOnlyList<SealedChild> decodedChildren;

            // See TryGetContainerSale. Not saved; a copy of the entry carries it, a write drops it.
            private int containerSalePrice = -1;
            private bool containerLiquidEmpty;

            internal bool TryGetContainerSale(out int price, out bool empty)
            {
                price = containerSalePrice;
                empty = containerLiquidEmpty;
                return containerSalePrice >= 0;
            }

            internal void KeepContainerSale(int price, bool empty)
            {
                containerSalePrice = Math.Max(0, price);
                containerLiquidEmpty = empty;
            }

            internal void ForgetContainerSale() => containerSalePrice = -1;
        }
    }
}
