using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class JacksonSale
    {
        private const string ClientId = "artisan_workshop_jackson_intro";
        private const string CompletedKey = "artisan_workshop_jackson_intro_completed";
        private const string BoughtKey = "packaging_machine_bought";
        private const string PatchId = ModEntry.Id + ".jackson_sale";
        private const int RestockChance = 25;
        private const int NormalVisitCashThreshold = 500;
        private const int HardcoreVisitCashThreshold = 1000;
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            patches.Patch(AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.OnItemBought),
                new[] { typeof(GameItem), typeof(int) }),
                postfix: new HarmonyMethod(typeof(JacksonSale), nameof(RecordPurchase)));
            harmony = patches;
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        private static bool IsPackagingMachine(GameItem item) => item?.identifier == PackagingMachine.Id;

        private static bool HasBought() => ModHelper.GetModDataInt(ModEntry.Id, BoughtKey) != 0;

        private static void RecordPurchase(GameItem __0)
        {
            if (IsPackagingMachine(__0) && GeneralHelper.IsItemOwned(__0))
                ModHelper.SetModDataInt(ModEntry.Id, BoughtKey, 1);
        }

        internal static void RestorePurchase()
        {
            if (HasBought()) return;
            // Old saves can prove a purchase through the price tag on a machine they still own.
            if (EmporiumEntry.Instance.GetAllOwnedItems().Any(item =>
                IsPackagingMachine(item) && item.IsTag("BOUGHT_PRICE_TAG")))
                ModHelper.SetModDataInt(ModEntry.Id, BoughtKey, 1);
        }

        private static bool IsIntro(StoreClient client)
        {
            return client?.identifier == ClientId;
        }

        private static bool Completed(StoreClientManager manager)
        {
            return manager.permanentClientTracker.TryGetValue(CompletedKey, out int flag) && flag > 0;
        }

        internal static void Queue(StoreClientManager manager)
        {
            PlayerStore store = PlayerStore.Instance;
            int requiredCash = Options.HardcorePackingActive ? HardcoreVisitCashThreshold : NormalVisitCashThreshold;
            if (Completed(manager) || manager.clientStack.Exists(IsIntro) ||
                (!store.skipIntro && store.enableStoryClient && StoreStation.Instance.dayCounter == 1) ||
                store.GetCash() < requiredCash) return;
            ModEntry.RegisterItems();
            if (!DirectoryMaster.Has<GameItem>(PackagingMachine.Id)) return;

            string name = LocHelper.GetLocalizedClientName("name_dr._jackson");
            var greeting = new Dialogue { priority = 6 };
            greeting.SetText(name, Loc.Get("dialogue_jackson_1",
                "我做了台小机器，能把散货装成一袋。今天带了一台来，你可以看看。",
                "I built a little machine for bagging loose goods. I brought one along if you'd like a look."));
            greeting.NextDialogue().SetText(name, Loc.Get("dialogue_jackson_2",
                "把要打包的东西放进投料格，够一批了就按中间的按钮。成品会从右边出来。",
                "Load the input, then press the center button when you have enough for a batch. The pack comes out on the right."))
                .NextDialogue().SetText(name, Loc.Get("dialogue_jackson_3",
                    "这台我给你摆在柜台上。以后打烊来我店里，也可以看看有没有到货。",
                    "I'll put this one on the counter. You can also check my shop after closing to see if I have another."))
                .SetEndAction(() => Offer(store, manager));

            manager.clientStack.Add(new StoreClient
            {
                identifier = ClientId,
                displayName = name,
                spriteName = SpriteDict.GetInventorSpriteName(),
                clientFaction = "FACTION_LOWER_LEVEL",
                clientIntent = StoreClient.ClientIntent.SELL,
                isBargainAvailable = false,
                nonShootable = true,
                mainDialogue = greeting
            });
        }

        private static void Offer(PlayerStore store, StoreClientManager manager)
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || store != PlayerStore.Instance) return;
            if (Completed(manager))
            {
                WorkshopDiagnostics.Record("jackson intro offer skipped: already-completed");
                return;
            }
            StoreClient activeClient = store.currentClientInstance?.GetClientBlueprint();
            if (!IsIntro(activeClient))
            {
                WorkshopDiagnostics.Record("jackson intro offer skipped: client=" + (activeClient?.identifier ?? "none"));
                return;
            }

            GameItem machine = null;
            try
            {
                machine = PackagingMachine.CreateWithGuide();
                if (machine == null)
                {
                    WorkshopDiagnostics.Record("jackson intro offer skipped: null-machine");
                    return;
                }
                if (store.TryAddDirectSellingItemToTable(machine))
                {
                    manager.permanentClientTracker[CompletedKey] = 1;
                    WorkshopDiagnostics.Record("jackson intro offer placed");
                    activeClient.OnDismiss += () =>
                    {
                        if (GeneralHelper.IsItemOwned(machine)) return;
                        DestroyContents(machine);
                    };
                }
                else
                {
                    int frontItems = EmporiumEntry.Instance?.frontInvinvElement?.childItems?.Count ?? -1;
                    WorkshopDiagnostics.Record($"jackson intro offer rejected: frontItems={frontItems}");
                    DestroyContents(machine);
                    machine.Destroy();
                }
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record("jackson intro offer failed: " + error.GetType().Name + ": " + error.Message);
                Debug.LogException(error);
                if (machine != null && machine.parentInventory == null)
                {
                    DestroyContents(machine);
                    machine.Destroy();
                }
            }
        }

        internal static void AddGuaranteedStock(List<GameItem> _)
        {
            if (AtAfterhoursShop() && !HasBought())
                TryStockMachine();
        }

        internal static void AddAfterhoursStock(List<GameItem> _)
        {
            if (AtAfterhoursShop() && HasBought() && RNG.Roll(RestockChance))
                TryStockMachine();
        }

        private static bool AtAfterhoursShop()
        {
            PlayerStore store = PlayerStore.Instance;
            return store.storeState == PlayerStore.StoreState.CLOSED &&
                store.playerLocation == PlayerStore.PlayerLocation.INVENTOR &&
                MapUIManager.Instance?.Current?.Id == "dr_jackson" &&
                DirectoryMaster.Has<GameItem>(PackagingMachine.Id);
        }

        private static void TryStockMachine()
        {
            EmporiumEntry shop = EmporiumEntry.Instance;
            if (shop.frontInvinvElement.childItems.Any(IsUnsoldMachine) ||
                shop.backInvinvElement.childItems.Any(IsUnsoldMachine)) return;

            GameItem machine = null;
            try
            {
                machine = PackagingMachine.CreateWithGuide();
                if (machine == null)
                {
                    WorkshopDiagnostics.Record("jackson shop stock skipped: null-machine");
                    return;
                }
                if (PlayerStore.Instance.TryAddDirectSellingItemToTable(machine))
                {
                    WorkshopDiagnostics.Record("jackson shop stock placed");
                }
                else
                {
                    int frontItems = shop.frontInvinvElement?.childItems?.Count ?? -1;
                    WorkshopDiagnostics.Record($"jackson shop stock rejected: frontItems={frontItems}");
                    DestroyContents(machine);
                    machine.Destroy();
                }
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record("jackson shop stock failed: " + error.GetType().Name + ": " + error.Message);
                Debug.LogException(error);
                if (machine != null && machine.parentInventory == null)
                {
                    DestroyContents(machine);
                    machine.Destroy();
                }
            }
        }

        private static bool IsUnsoldMachine(GameItem item) =>
            IsPackagingMachine(item) && !GeneralHelper.IsItemOwned(item);

        private static void DestroyContents(GameItem container)
        {
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(container))
                child.Destroy();
        }

        internal static void RemoveQueuedVisit()
        {
            if (PlayerStore.HasInstance)
                PlayerStore.Instance.storeClientManager?.clientStack.RemoveAll(IsIntro);
        }
    }
}
