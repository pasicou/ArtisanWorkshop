using System;
using System.Collections.Generic;

namespace ArtisanWorkshop
{
    internal sealed class MachinePackInput
    {
        private readonly GameItem pack;
        private readonly SealedPacks.SealedPayload payload;
        private bool changed;

        // What a machine may use. A record whose item's mod is not loaded stays in the pack.
        internal IEnumerable<SealedPacks.SealedEntry> Entries
        {
            get
            {
                foreach (var entry in payload.Entries)
                    if (SealedPacks.IsLoaded(entry)) yield return entry;
            }
        }

        private MachinePackInput(GameItem pack, SealedPacks.SealedPayload payload)
        {
            this.pack = pack;
            this.payload = payload;
        }

        internal static bool TryRead(GameItem pack, out MachinePackInput input)
        {
            input = null;
            if (pack == null || !SealedPacks.IsRegisteredSealedId(pack.identifier) ||
                !SealedPacks.TryGetPayload(pack, out var payload)) return false;
            input = new MachinePackInput(pack, payload);
            return true;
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
            input = new MachinePackInput(pack, payload);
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
            if (remaining > 0 && entry.Quantity == 1)
            {
                Edit();
                entry.UnitCount = remaining;
                return;
            }
            Consume(entry, 1);
            if (remaining <= 0) return;
            var remainder = entry.Copy(1);
            remainder.UnitCount = remaining;
            payload.InsertBefore(entry, remainder);
        }

        internal bool Any(Func<SealedPacks.SealedEntry, bool> match)
        {
            foreach (var entry in Entries)
                if (entry.Quantity > 0 && entry.Descendants == null && match(entry)) return true;
            return false;
        }

        internal void Consume(SealedPacks.SealedEntry entry, int count)
        {
            if (count <= 0) return;
            Edit();
            payload.SetQuantity(entry, entry.Quantity - count);
        }

        // This is the pack's cached record. Until Finish writes it, the pack still holds the old one, so the cache
        // lets go of it: if Finish never comes, the pack is read again from its tag.
        private void Edit()
        {
            if (!changed) SealedPacks.ForgetCachedPayload(pack);
            changed = true;
        }

        internal void Finish()
        {
            if (!changed) return;
            payload.RemoveDepletedEntries();
            if (payload.TotalItemCount() == 0 && Options.DiscardEmptyPacks)
                pack.Destroy();
            else
                SealedPacks.WritePayload(pack, payload, recordOnly: true);
            changed = false;
        }
    }
}
