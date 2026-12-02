using System.Collections.Generic;

namespace ArtisanWorkshop
{
    internal static class JacksonSale
    {
        private const string ClientId = "artisan_workshop_jackson_intro";
        private const string CompletedKey = "artisan_workshop_jackson_intro_completed";
        private const int RestockChance = 25;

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
            if (Completed(manager) || manager.clientStack.Exists(IsIntro) ||
                (!store.skipIntro && store.enableStoryClient && StoreStation.Instance.dayCounter == 1)) return;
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
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || store != PlayerStore.Instance ||
                Completed(manager) || !IsIntro(store.currentClientInstance?.GetClientBlueprint())) return;
            GameItem machine = PackagingMachine.CreateWithGuide();
            if (machine == null) return;
            if (store.TryAddDirectSellingItemToTable(machine))
            {
                manager.permanentClientTracker[CompletedKey] = 1;
                StoreClient client = store.currentClientInstance?.GetClientBlueprint();
                if (client != null)
                {
                    client.OnDismiss += () =>
                    {
                        if (GeneralHelper.IsItemOwned(machine)) return;
                        DestroyContents(machine);
                    };
                }
            }
            else
            {
                DestroyContents(machine);
                machine.Destroy();
            }
        }

        internal static void AddAfterhoursStock(List<GameItem> _)
        {
            PlayerStore store = PlayerStore.Instance;
            if (store.storeState != PlayerStore.StoreState.CLOSED ||
                store.playerLocation != PlayerStore.PlayerLocation.INVENTOR ||
                MapUIManager.Instance?.Current?.Id != "dr_jackson" ||
                !Completed(store.storeClientManager) ||
                !DirectoryMaster.Has<GameItem>(PackagingMachine.Id) || !RNG.Roll(RestockChance)) return;
            GameItem machine = PackagingMachine.CreateWithGuide();
            if (machine == null) return;
            if (!store.TryAddDirectSellingItemToTable(machine))
            {
                DestroyContents(machine);
                machine.Destroy();
            }
        }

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
