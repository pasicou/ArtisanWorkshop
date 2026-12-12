using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const string BuyerPreviewPatchId = ModEntry.Id + ".sealed_buyer_preview";
        private static bool buyerPreviewInstalled;
        [ThreadStatic] private static int saleCheckDepth;
        [ThreadStatic] private static int refreshDepth;

        private static readonly Dictionary<GameItem, BuyerDecision> BuyerDecisionCache =
            new Dictionary<GameItem, BuyerDecision>();
        private static StoreClient cachedBuyerClient;
        private static PlayerStore cachedBuyerStore;
        private static object cachedBuyerVisit;
        private static BuyerClientSignature cachedBuyerSignature;
        private static int buyerCacheVersion;

        private readonly struct BuyerDecision
        {
            internal readonly string Raw;
            internal readonly bool Accepted;

            internal BuyerDecision(string raw, bool accepted)
            {
                Raw = raw;
                Accepted = accepted;
            }
        }

        private readonly struct BuyerClientSignature : IEquatable<BuyerClientSignature>
        {
            private readonly int buyingTags;
            private readonly int buyingIds;
            private readonly int blackTags;
            private readonly int blackIds;
            private readonly int varietyCount;
            private readonly int chemicalGrade;
            private readonly int permitCount;
            private readonly int version;
            private readonly bool noContraband;
            private readonly bool requireVariety;
            private readonly bool refuseHazardousWater;

            internal BuyerClientSignature(StoreClient client, int permitCount, int version)
            {
                buyingTags = client.clientBuyingTagList?.Count ?? 0;
                buyingIds = client.clientBuyingIdList?.Count ?? 0;
                blackTags = client.clientBlackTagList?.Count ?? 0;
                blackIds = client.clientBlackIdList?.Count ?? 0;
                varietyCount = client.varietyTrackingList?.Count ?? 0;
                chemicalGrade = client.acceptedChemicalProductGrade;
                this.permitCount = permitCount;
                this.version = version;
                noContraband = client.noAcceptingContraband;
                requireVariety = client.isRequireVariety;
                refuseHazardousWater = client.refusesHazardousWaterLabel;
            }

            public bool Equals(BuyerClientSignature other) =>
                buyingTags == other.buyingTags && buyingIds == other.buyingIds &&
                blackTags == other.blackTags && blackIds == other.blackIds &&
                varietyCount == other.varietyCount && chemicalGrade == other.chemicalGrade &&
                permitCount == other.permitCount && version == other.version &&
                noContraband == other.noContraband && requireVariety == other.requireVariety &&
                refuseHazardousWater == other.refuseHazardousWater;
        }

        internal static void InstallBuyerPreview()
        {
            ClearPatchCheckCache();
            InvalidateBuyerCache();
            if (buyerPreviewInstalled) return;
            ModEntry.ApplyPatchGroup("sealed buyer preview", BuyerPreviewPatchId, patches =>
            {
                patches.Patch(AccessTools.DeclaredMethod(typeof(PlayerStore), nameof(PlayerStore.CanSellThisItem),
                    new[] { typeof(GameItem), typeof(bool) }),
                    prefix: new HarmonyMethod(typeof(SealedPacks), nameof(BeginSaleVerification)) { priority = Priority.First },
                    finalizer: new HarmonyMethod(typeof(SealedPacks), nameof(EndSaleVerification)) { priority = Priority.Last });
                var refresh = AccessTools.DeclaredMethod(typeof(NegociationUIManager), "RefreshNow", Type.EmptyTypes);
                if (refresh != null)
                    patches.Patch(refresh,
                        prefix: new HarmonyMethod(typeof(SealedPacks), nameof(BeginBuyerRefresh)) { priority = Priority.First },
                        finalizer: new HarmonyMethod(typeof(SealedPacks), nameof(EndBuyerRefresh)) { priority = Priority.Last });
            });
            buyerPreviewInstalled = true;
        }

        internal static void UninstallBuyerPreview()
        {
            ClearPatchCheckCache();
            InvalidateBuyerCache();
            saleCheckDepth = 0;
            refreshDepth = 0;
            if (!buyerPreviewInstalled) return;
            ModEntry.Unpatch(BuyerPreviewPatchId);
            buyerPreviewInstalled = false;
        }

        internal static void InvalidateBuyerCache()
        {
            ClearBuyerDecisions();
            DropBuyerProbes();
        }

        private static void ClearBuyerDecisions()
        {
            buyerCacheVersion++;
            BuyerDecisionCache.Clear();
            cachedBuyerClient = null;
            cachedBuyerStore = null;
            cachedBuyerVisit = null;
        }

        private static bool TryReadBuyerCache(StoreClient client, GameItem pack, string raw,
            out PlayerStore store, out object visit, out BuyerClientSignature signature, out bool accepted)
        {
            accepted = false;
            store = PlayerStore.HasInstance ? PlayerStore.Instance : null;
            visit = store?.currentClientInstance;
            signature = default;
            if (saleCheckDepth > 0 || !IsBuyerCacheAllowedThisFrame()) return false;

            int permitCount = store?.ActivePermits?.Count ?? 0;
            signature = new BuyerClientSignature(client, permitCount, buyerCacheVersion);
            if (!ReferenceEquals(cachedBuyerClient, client) || !ReferenceEquals(cachedBuyerStore, store) ||
                !ReferenceEquals(cachedBuyerVisit, visit) || !cachedBuyerSignature.Equals(signature))
            {
                BuyerDecisionCache.Clear();
                cachedBuyerClient = client;
                cachedBuyerStore = store;
                cachedBuyerVisit = visit;
                cachedBuyerSignature = signature;
                return false;
            }

            if (BuyerDecisionCache.TryGetValue(pack, out var previous) &&
                (ReferenceEquals(previous.Raw, raw) || string.Equals(previous.Raw, raw, StringComparison.Ordinal)))
            {
                accepted = previous.Accepted;
                return true;
            }
            return false;
        }

        private static void StoreBuyerCache(StoreClient client, GameItem pack, string raw, bool accepted,
            PlayerStore store, object visit, BuyerClientSignature signature)
        {
            if (saleCheckDepth > 0 || !IsBuyerCacheAllowedThisFrame()) return;
            var currentStore = PlayerStore.HasInstance ? PlayerStore.Instance : null;
            if (!ReferenceEquals(cachedBuyerClient, client) || !ReferenceEquals(cachedBuyerStore, store) ||
                !ReferenceEquals(currentStore, store) || !ReferenceEquals(cachedBuyerVisit, visit) ||
                !ReferenceEquals(currentStore?.currentClientInstance, visit))
                return;
            var latest = new BuyerClientSignature(client, currentStore?.ActivePermits?.Count ?? 0, buyerCacheVersion);
            if (!cachedBuyerSignature.Equals(signature) || !latest.Equals(signature)) return;
            BuyerDecisionCache[pack] = new BuyerDecision(raw, accepted);
        }

        private static void BeginBuyerRefresh() => refreshDepth++;

        private static void EndBuyerRefresh()
        {
            if (refreshDepth > 0) refreshDepth--;
        }

        private static void BeginSaleVerification()
        {
            saleCheckDepth++;
            // The sale restores fresh items. Kept ones stay for the next panel refresh.
            ClearBuyerDecisions();
        }

        private static void EndSaleVerification()
        {
            if (saleCheckDepth > 0) saleCheckDepth--;
        }
    }
}
