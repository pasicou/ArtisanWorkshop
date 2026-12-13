using System;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const string BuyerPreviewPatchId = ModEntry.Id + ".sealed_buyer_preview";
        private static bool buyerPreviewInstalled;
        [ThreadStatic] private static int saleCheckDepth;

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
            });
            buyerPreviewInstalled = true;
        }

        internal static void UninstallBuyerPreview()
        {
            ClearPatchCheckCache();
            InvalidateBuyerCache();
            saleCheckDepth = 0;
            if (!buyerPreviewInstalled) return;
            ModEntry.Unpatch(BuyerPreviewPatchId);
            buyerPreviewInstalled = false;
        }

        // What a buyer check keeps between calls is the restored items.
        internal static void InvalidateBuyerCache() => DropBuyerProbes();

        // The sale restores fresh items. Kept ones stay for the next panel refresh.
        private static void BeginSaleVerification() => saleCheckDepth++;

        private static void EndSaleVerification()
        {
            if (saleCheckDepth > 0) saleCheckDepth--;
        }
    }
}
