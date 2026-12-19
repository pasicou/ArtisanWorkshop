using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class CartelDreamDustPacks
    {
        private const string PatchId = ModEntry.Id + ".cartel_dream_dust_packs";
        private const string DustId = "dream_dust";
        private const string PackId = ModEntry.Id + "_dream_dust_pack";
        private const string PurityTag = ChemicalProductHelper.CHEMICAL_PRODUCT_PURITY_TAG;
        private static Harmony harmony;
        [ThreadStatic] private static bool collecting;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                var consumeDust = AccessTools.Method(typeof(StoreClientListCartel), "ConsumeDust",
                    new[] { typeof(List<GameItem>) });
                var counters = AccessTools.Method(typeof(EmporiumEntry), nameof(EmporiumEntry.GetCountersItems), Type.EmptyTypes);
                var confirmDelivery = WorkshopChemistry.FindCallbackWithCall(
                    AccessTools.Method(typeof(StoreClientListCartel), nameof(StoreClientListCartel.CreateCartelHandlerWeekly)),
                    counters);
                patches.Patch(consumeDust, postfix: Hook(nameof(ConsumeSealedDeliveries)));
                patches.Patch(confirmDelivery, prefix: Hook(nameof(BeginDelivery)), finalizer: Hook(nameof(EndDelivery)));
                // Last, so the list already holds what other mods add (Item Drawer: a drawer's units).
                patches.Patch(counters, postfix: new HarmonyMethod(typeof(CartelDreamDustPacks), nameof(AddSealedDust))
                {
                    priority = Priority.Last
                });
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

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(CartelDreamDustPacks), name);

        // The weekly collection reads the counters once; packed dream dust joins that one list.
        private static void BeginDelivery(out bool __state)
        {
            __state = collecting;
            collecting = true;
        }

        private static void EndDelivery(bool __state) => collecting = __state;

        private static void AddSealedDust(List<GameItem> __result)
        {
            if (!collecting) return;
            collecting = false;
            if (!ModEntry.Enabled) return;

            var seen = new HashSet<GameItem>();
            var sealedDeliveries = new List<GameItem>();
            int counterItemCount = __result.Count;
            for (int i = 0; i < counterItemCount; i++)
            {
                GameItem pack = __result[i];
                // Another mod can list one pack several times; its dust is handed over once.
                if (pack.identifier != PackId + SealedPacks.SealedSuffix || !seen.Add(pack)) continue;
                if (SealedPacks.TryGetPayload(pack, out var payload) && AddSealedBottles(__result, pack, payload))
                    sealedDeliveries.Add(pack);
            }
            // Only reserve the source packs once the whole counter snapshot is ready.
            foreach (GameItem pack in sealedDeliveries)
                GeneralHelper.SetItemOwned(pack, own: false);
        }

        private static bool AddSealedBottles(List<GameItem> items, GameItem pack, SealedPacks.SealedPayload payload)
        {
            var delivery = new SealedDelivery(pack, payload);
            var bottles = new List<GameItem>();
            foreach (var entry in payload.Entries)
            {
                if (entry.Identifier != DustId || entry.Quantity <= 0 || entry.Descendants != null) continue;
                // Restore against the item factory; the snapshot can omit the default purity tag.
                GameItem sample = SealedPacks.InstantiateEntry(entry);
                if (sample == null) return false;
                double purity;
                try
                {
                    purity = sample.GetTagReadonly(PurityTag).GetDouble();
                }
                finally
                {
                    sample.Destroy();
                }
                var bottle = new SealedBottle(delivery, purity);
                for (int i = 0; i < entry.Quantity; i++) bottles.Add(bottle);
            }
            items.AddRange(bottles);
            return bottles.Count != 0;
        }

        private static void ConsumeSealedDeliveries(List<GameItem> __0)
        {
            foreach (GameItem item in __0)
                if (item is SealedBottle bottle) bottle.Delivery.Consume();
        }

        // The weekly callback reads only the ID and purity and changes ownership on its list entries.
        // These detached entries carry no inventory or render objects.
        private sealed class SealedBottle : GameItem
        {
            internal readonly SealedDelivery Delivery;

            internal SealedBottle(SealedDelivery delivery, double purity) : base(DustId)
            {
                Delivery = delivery;
                ModifyTag(PurityTag, tag => tag.Enable().SetDouble(purity));
            }

            public override void Validate() { }
            public override void Destroy() { }
        }

        private sealed class SealedDelivery
        {
            private readonly GameItem pack;
            private readonly SealedPacks.SealedPayload payload;
            private readonly string snapshot;
            private readonly bool wasOwned;
            private bool consumed;

            internal SealedDelivery(GameItem pack, SealedPacks.SealedPayload payload)
            {
                this.pack = pack;
                this.payload = payload;
                snapshot = pack.GetTagReadonly(SealedPacks.PayloadTag).GetString();
                wasOwned = GeneralHelper.IsItemOwned(pack);
            }

            internal void Consume()
            {
                if (consumed) return;
                consumed = true;
                if (pack.parentInventory == null) return;
                if (pack.IsTag(SealedPacks.PayloadTag) &&
                    string.Equals(pack.GetTagReadonly(SealedPacks.PayloadTag).GetString(), snapshot, StringComparison.Ordinal))
                {
                    foreach (var entry in payload.Entries)
                        if (entry.Identifier == DustId && entry.Descendants == null) payload.SetQuantity(entry, 0);
                    payload.RemoveDepletedEntries();
                    if (payload.TotalItemCount() == 0 && Options.DiscardEmptyPacks)
                    {
                        pack.Destroy();
                        return;
                    }
                    SealedPacks.WritePayload(pack, payload);
                }
                GeneralHelper.SetItemOwned(pack, wasOwned);
            }
        }
    }
}
