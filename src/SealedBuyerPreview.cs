using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const string BuyerPreviewPatchId = ModEntry.Id + ".sealed_buyer_preview";
        private static readonly MethodInfo RefreshBuyerUi =
            AccessTools.DeclaredMethod(typeof(NegociationUIManager), "RefreshNow", Type.EmptyTypes);
        private static bool buyerPreviewInstalled;
        [ThreadStatic] private static BuyerPreview buyerPreview;

        private sealed class BuyerPreview
        {
            internal readonly BuyerPreview Previous;
            internal Dictionary<GameItem, BuyerPreviewResult> Results;
            internal bool Disabled;

            internal BuyerPreview(BuyerPreview previous) => Previous = previous;

            internal void Invalidate()
            {
                Results = null;
                Disabled = true;
            }
        }

        private readonly struct BuyerPreviewResult
        {
            internal readonly StoreClient Client;
            internal readonly string Raw;
            internal readonly bool Accepted;

            internal BuyerPreviewResult(StoreClient client, string raw, bool accepted)
            {
                Client = client;
                Raw = raw;
                Accepted = accepted;
            }
        }

        internal static void InstallBuyerPreview()
        {
            if (buyerPreviewInstalled) return;
            ModEntry.ApplyPatchGroup("sealed buyer preview", BuyerPreviewPatchId, patches =>
            {
                patches.Patch(RefreshBuyerUi,
                    prefix: Hook(nameof(BeginBuyerPreview)), finalizer: Hook(nameof(EndBuyerPreview)));
                patches.Patch(AccessTools.DeclaredMethod(typeof(PlayerStore), nameof(PlayerStore.CanSellThisItem),
                    new[] { typeof(GameItem), typeof(bool) }),
                    prefix: new HarmonyMethod(typeof(SealedPacks), nameof(DisableBuyerPreviewForSale)) { priority = Priority.First });
            });
            buyerPreviewInstalled = true;
        }

        internal static void UninstallBuyerPreview()
        {
            DisableBuyerPreviewForSale();
            buyerPreview = null;
            if (!buyerPreviewInstalled) return;
            ModEntry.Unpatch(BuyerPreviewPatchId);
            buyerPreviewInstalled = false;
        }

        private static void BeginBuyerPreview(out BuyerPreview __state)
        {
            __state = null;
            if (!ModEntry.Enabled || !AuditedBuyerAssembly || HasExternalPatches(RefreshBuyerUi)) return;
            // A nested refresh can see changed negotiation state.
            buyerPreview?.Invalidate();
            buyerPreview = __state = new BuyerPreview(buyerPreview);
        }

        private static void EndBuyerPreview(BuyerPreview __state)
        {
            if (__state == null) return;
            __state.Invalidate();
            if (ReferenceEquals(buyerPreview, __state))
                buyerPreview = __state.Previous;
        }

        private static void DisableBuyerPreviewForSale()
        {
            for (var scope = buyerPreview; scope != null; scope = scope.Previous)
                scope.Invalidate();
        }
    }
}
