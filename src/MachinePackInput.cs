using System;
using System.Collections.Generic;

namespace ArtisanWorkshop
{
    internal sealed class MachinePackInput
    {
        private readonly GameItem pack;
        private readonly SealedPacks.SealedPayload payload;
        private bool changed;

        internal GameInventory Contents { get; }
        internal IReadOnlyList<SealedPacks.SealedEntry> Entries => payload.Entries;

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
            else if (SealedPacks.TryGetPayload(pack, out var payload))
                input = new MachinePackInput(pack, null, payload);
            return input != null;
        }

        internal static bool TryOpen(GameItem pack, out MachinePackInput input)
        {
            input = null;
            if (pack == null || pack.parentInventory == null ||
                (pack is GameItemElement element && element.IsDestroyed()) ||
                !SealedPacks.IsRegisteredSealedId(pack.identifier) ||
                !GeneralHelper.IsItemEffectivelyOwned(pack) ||
                !SealedPacks.TryGetPayload(pack, out var payload) || payload.TotalItemCount() <= 0)
                return false;
            input = new MachinePackInput(pack, null, payload);
            return true;
        }

        internal void SettleProbe(SealedPacks.SealedEntry entry, GameItemElement probe, int initialUnits)
        {
            if (probe.IsDestroyed())
            {
                Consume(entry, 1);
                return;
            }
            if (probe.unitCount < initialUnits) ReplaceOneWithRemainder(entry, probe.unitCount);
        }

        internal void ConsumeOneUnit(SealedPacks.SealedEntry entry) =>
            ReplaceOneWithRemainder(entry, entry.UnitCount - 1);

        private void ReplaceOneWithRemainder(SealedPacks.SealedEntry entry, int remaining)
        {
            Consume(entry, 1);
            if (remaining <= 0) return;
            var remainder = entry.Copy(1);
            remainder.UnitCount = remaining;
            payload.AddEntry(remainder);
        }

        internal bool Any(Func<GameItem, bool> containerMatch, Func<SealedPacks.SealedEntry, bool> sealedMatch)
        {
            if (Contents != null)
            {
                foreach (GameItem item in Contents.childItems)
                    if (item != null && containerMatch(item)) return true;
                return false;
            }

            foreach (var entry in Entries)
                if (entry.Quantity > 0 && entry.Descendants == null && sealedMatch(entry)) return true;
            return false;
        }

        internal void Consume(SealedPacks.SealedEntry entry, int count)
        {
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
                SealedPacks.WritePayload(pack, payload);
            changed = false;
        }
    }
}
