using System;

namespace ArtisanWorkshop
{
    internal readonly struct PackContentsView
    {
        internal readonly GameInventory Inventory;
        internal readonly SealedPacks.SealedPayload Payload;

        private PackContentsView(GameInventory inventory, SealedPacks.SealedPayload payload)
        {
            Inventory = inventory;
            Payload = payload;
        }

        internal static bool TryRead(GameItem item, out PackContentsView view)
        {
            view = default;
            if (item == null) return false;
            if (PackItemUse.TryGetContents(item, out var inventory))
                view = new PackContentsView(inventory, null);
            else if (SealedPacks.TryGetPayload(item, out var payload))
                view = new PackContentsView(null, payload);
            else return false;
            return true;
        }

        internal int CountUnits()
        {
            if (Payload != null) return Payload.TotalItemCount();
            int count = 0;
            foreach (GameItem child in Inventory.childItems)
                if (child != null) count += Math.Max(1, child.unitCount);
            return count;
        }
    }
}
