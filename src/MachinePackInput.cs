using System;
using System.Collections.Generic;

namespace ArtisanWorkshop
{
    internal sealed class MachinePackInput
    {
        private readonly GameItem pack;
        private readonly SealedPacks.SealedPayload payload;
        private List<SealedPacks.SealedEntry> orderedEntries;
        private Dictionary<SealedPacks.SealedEntry, (SealedPacks.SealedEntry group, int position)> orderedPieces;
        private bool changed;

        internal GameInventory Contents { get; }
        internal IReadOnlyList<SealedPacks.SealedEntry> Entries
        {
            get
            {
                if (orderedEntries != null) return orderedEntries;
                if (!payload.HasMachineOrder) return payload.Entries;
                orderedEntries = new List<SealedPacks.SealedEntry>();
                orderedPieces = new Dictionary<SealedPacks.SealedEntry, (SealedPacks.SealedEntry, int)>();
                foreach (var part in payload.GetMachineOrder())
                {
                    var piece = part.entry.Copy(1);
                    orderedEntries.Add(piece);
                    orderedPieces.Add(piece, (part.entry, part.position));
                }
                return orderedEntries;
            }
        }

        private MachinePackInput(GameItem pack, GameInventory contents, SealedPacks.SealedPayload payload)
        {
            this.pack = pack;
            Contents = contents;
            this.payload = payload;
        }

        internal static bool TryRead(GameItem pack, out MachinePackInput input)
        {
            input = null;
            if (pack == null) return false;
            if (PackItemUse.TryGetContents(pack, out var contents))
                input = new MachinePackInput(pack, contents, null);
            else if (SealedPacks.IsRegisteredSealedId(pack.identifier) && SealedPacks.TryGetPayload(pack, out var payload))
                input = new MachinePackInput(pack, null, payload);
            return input != null;
        }

        internal static bool TryOpen(GameItem pack, out MachinePackInput input)
        {
            input = null;
            if (SaveManager.IsDecoding || pack == null || pack.parentInventory == null ||
                (pack is GameItemElement element && element.IsDestroyed()) ||
                !SealedPacks.IsRegisteredSealedId(pack.identifier) ||
                !GeneralHelper.IsItemEffectivelyOwned(pack) ||
                !SealedPacks.TryGetPayload(pack, out var payload) || payload.TotalItemCount() <= 0)
                return false;
            input = new MachinePackInput(pack, null, payload);
            return true;
        }

        // Unlike SealedEntry.HasTag, this lookup never consults the item factory.
        // A missing field in a legacy delta is unknown, while a removed tag is known absent.
        internal static bool TryGetStoredTag(SealedPacks.SealedEntry entry, string key, out SealedPacks.SealedTag tag)
        {
            tag = null;
            var stored = entry.MachineTags?.Find(value => value.Key == key);
            if (stored == null && !CoversTag(entry.MachineTagCoverage, key))
                stored = entry.Tags?.Find(value => value.Key == key);
            if (stored != null && !stored.Removed) tag = stored;
            return stored != null || entry.FullTags || CoversTag(entry.MachineTagCoverage, key);
        }

        private static bool CoversTag(SealedPacks.MachineFields fields, string key) =>
            ((fields & SealedPacks.MachineFields.Common) != 0 &&
                (key == "CALORIE_VALUE_TAG" || key == ChemicalHelper.BLENDABLE_TAG || key == "INGOT_PURITY_TAG")) ||
            ((fields & SealedPacks.MachineFields.Food) != 0 && Array.IndexOf(SealedPacks.MachineFoodTags, key) >= 0) ||
            ((fields & SealedPacks.MachineFields.LiquidParts) != 0 && SealedPacks.IsLiquidPartTag(key)) ||
            ((fields & SealedPacks.MachineFields.Recycler) != 0 && key == "RELOAD_COMPONENT_TAG");

        internal static bool HasStoredTag(SealedPacks.SealedEntry entry, string key) =>
            TryGetStoredTag(entry, key, out var tag) && tag?.Enabled == true;

        internal void ConsumeOneUnit(SealedPacks.SealedEntry entry) =>
            ReplaceOneWithRemainder(entry, entry.UnitCount - 1);

        internal void ConsumeUnits(SealedPacks.SealedEntry entry, int count)
        {
            if (count <= 0) return;
            Consume(entry, count / entry.UnitCount);
            int partial = count % entry.UnitCount;
            if (partial > 0) ReplaceOneWithRemainder(entry, entry.UnitCount - partial);
        }

        private void ReplaceOneWithRemainder(SealedPacks.SealedEntry entry, int remaining)
        {
            if (orderedPieces != null && orderedPieces.TryGetValue(entry, out var piece))
            {
                Consume(entry, 1);
                if (remaining <= 0) return;
                var partial = entry.Copy(1);
                partial.UnitCount = remaining;
                partial.MachineOrder = new List<int> { piece.position };
                payload.InsertBefore(piece.group, partial);
                return;
            }
            if (remaining > 0 && entry.Quantity == 1)
            {
                entry.UnitCount = remaining;
                changed = true;
                return;
            }
            Consume(entry, 1);
            if (remaining <= 0) return;
            var remainder = entry.Copy(1);
            remainder.UnitCount = remaining;
            payload.InsertBefore(entry, remainder);
        }

        internal bool Any(Func<GameItem, bool> containerMatch, Func<SealedPacks.SealedEntry, bool> sealedMatch)
        {
            if (Contents != null)
            {
                foreach (GameItem item in Contents.childItems)
                    if (item != null && containerMatch(item)) return true;
                return false;
            }

            foreach (var entry in payload.Entries)
                if (entry.Quantity > 0 && entry.Descendants == null && sealedMatch(entry)) return true;
            return false;
        }

        internal void Consume(SealedPacks.SealedEntry entry, int count)
        {
            if (count <= 0) return;
            if (orderedPieces != null && orderedPieces.TryGetValue(entry, out var piece))
            {
                if (entry.Quantity == 0) return;
                piece.group.MachineOrder.Remove(piece.position);
                payload.SetQuantity(piece.group, piece.group.Quantity - 1);
                entry.Quantity = 0;
            }
            else
                payload.SetQuantity(entry, entry.Quantity - count);
            changed = true;
        }

        internal void Finish()
        {
            if (!changed) return;
            payload.RemoveDepletedEntries();
            if (payload.TotalItemCount() == 0)
                pack.Destroy();
            else
                SealedPacks.WritePayload(pack, payload, recordOnly: true);
            changed = false;
        }
    }
}
