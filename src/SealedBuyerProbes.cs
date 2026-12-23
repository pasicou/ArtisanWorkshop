using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // A record that needs full restoration is restored once and the item is kept
        // while its pack is unchanged. The customer is still asked on every check, so
        // outside buyer, permit and factory patches keep seeing a real item.
        private const int MaxBuyerProbes = 512;
        private const float BuyerProbeIdleSeconds = 2f;
        private const float BuyerProbeSweepSeconds = 0.5f;

        private sealed class BuyerProbeSet
        {
            internal long Revision;
            internal GameItemElement[] Items;
            internal float LastUse;
        }

        private static readonly Dictionary<GameItem, BuyerProbeSet> BuyerProbes =
            new Dictionary<GameItem, BuyerProbeSet>();
        private static readonly List<GameItem> IdleBuyerProbePacks = new List<GameItem>();
        private static int buyerProbeCount;
        private static PlayerStore buyerProbeStore;
        private static int buyerProbePermits;
        private static int buyerProbeSweepId;
        private static float buyerProbeSweepSeen;

        // A sale is judged on a fresh item. A crop factory can omit tags during a harvest.
        private static bool CanKeepBuyerProbes() => saleCheckDepth == 0 && !PlantHarvest.isHarvesting;

        private static GameItem FindBuyerProbe(GameItem pack, SealedPayload payload, int index)
        {
            if (BuyerProbes.Count == 0 || !CanKeepBuyerProbes()) return null;
            SyncBuyerProbeScope();
            if (!BuyerProbes.TryGetValue(pack, out var set)) return null;
            if (!EnsureBuyerProbeSweep())
            {
                DropBuyerProbes();
                return null;
            }
            if (set.Revision != payload.Revision || index >= set.Items.Length)
            {
                DropBuyerProbes(pack);
                return null;
            }

            set.LastUse = Time.unscaledTime;
            var probe = set.Items[index];
            if (probe == null) return null;
            if (!probe.IsDestroyed() && probe.parentInventory == null) return probe;
            set.Items[index] = null;
            buyerProbeCount--;
            DestroyBuyerProbe(probe);
            return null;
        }

        private static bool KeepBuyerProbe(GameItem pack, SealedPayload payload, int index, GameItem item)
        {
            int entries = payload.Entries.Count;
            // A gun or a wine bottle is kept with its window, which is hidden: building it is most of what
            // restoring one costs, and the trade panel asks five times a second.
            if (!(item is GameItemElement probe) || probe.parentInventory != null ||
                probe.IsDestroyed() || buyerProbeCount >= MaxBuyerProbes || !CanKeepBuyerProbes())
                return false;

            // Kept items exist only while the routine that releases idle ones is running.
            SyncBuyerProbeScope();
            if (!EnsureBuyerProbeSweep()) return false;
            if (BuyerProbes.TryGetValue(pack, out var set) &&
                (set.Revision != payload.Revision || set.Items.Length != entries))
            {
                DropBuyerProbes(pack);
                set = null;
            }
            if (set == null)
                BuyerProbes[pack] = set = new BuyerProbeSet { Revision = payload.Revision, Items = new GameItemElement[entries] };
            set.LastUse = Time.unscaledTime;
            if (index >= entries || set.Items[index] != null) return false;

            probe.handler.gameObject.SetActive(false);
            set.Items[index] = probe;
            buyerProbeCount++;
            return true;
        }

        private static void SyncBuyerProbeScope()
        {
            var store = PlayerStore.HasInstance ? PlayerStore.Instance : null;
            int permits = store?.ActivePermits?.Count ?? 0;
            if (ReferenceEquals(buyerProbeStore, store) && buyerProbePermits == permits) return;
            if (BuyerProbes.Count > 0) DropBuyerProbes();
            buyerProbeStore = store;
            buyerProbePermits = permits;
        }

        private static void DropBuyerProbes(GameItem pack)
        {
            if (!BuyerProbes.TryGetValue(pack, out var set)) return;
            BuyerProbes.Remove(pack);
            foreach (var probe in set.Items)
            {
                if (probe == null) continue;
                buyerProbeCount--;
                DestroyBuyerProbe(probe);
            }
        }

        internal static void DropBuyerProbes()
        {
            buyerProbeSweepId++;
            buyerProbeSweepSeen = 0f;
            buyerProbeStore = null;
            buyerProbeCount = 0;
            if (BuyerProbes.Count == 0) return;
            var sets = new List<BuyerProbeSet>(BuyerProbes.Values);
            BuyerProbes.Clear();
            if (ModEntry.Quitting) return;
            foreach (var set in sets)
                foreach (var probe in set.Items)
                    if (probe != null) DestroyBuyerProbe(probe);
        }

        private static void DestroyBuyerProbe(GameItemElement probe)
        {
            try
            {
                // Unloading a save can remove the Unity object first.
                if (!probe.IsDestroyed()) probe.Destroy();
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot release a restored sealed item: " + error.Message);
            }
        }

        private static bool EnsureBuyerProbeSweep()
        {
            float now = Time.unscaledTime;
            if (buyerProbeSweepSeen > 0f && now - buyerProbeSweepSeen < BuyerProbeIdleSeconds + 1f) return true;
            int id = ++buyerProbeSweepId;
            buyerProbeSweepSeen = now;
            if (ModHelper.StartCoroutine(ModEntry.Id, SweepBuyerProbes(id)) != null) return true;
            buyerProbeSweepSeen = 0f;
            return false;
        }

        private static IEnumerator SweepBuyerProbes(int id)
        {
            var delay = new WaitForSecondsRealtime(BuyerProbeSweepSeconds);
            do
            {
                yield return delay;
                if (id != buyerProbeSweepId) yield break;
                float now = Time.unscaledTime;
                buyerProbeSweepSeen = now;
                foreach (var pair in BuyerProbes)
                    if (now - pair.Value.LastUse > BuyerProbeIdleSeconds) IdleBuyerProbePacks.Add(pair.Key);
                foreach (var pack in IdleBuyerProbePacks) DropBuyerProbes(pack);
                IdleBuyerProbePacks.Clear();
            }
            while (BuyerProbes.Count > 0);
            buyerProbeSweepSeen = 0f;
        }
    }
}
