using System;
using System.Collections.Generic;
using System.Linq;

namespace ArtisanWorkshop
{
    internal static class ThiefPackOffers
    {
        private const int OfferRolls = 4;
        private const float OfferChance = 30f;
        private const int FoodThiefHeat = 25;
        private const int StockPerPack = 2;
        private const string FoodThiefId = "foodThief";
        private const string PettyThiefId = "pettyThief";
        private static readonly List<(StoreClient client, Dialogue line, Action callback)> Pending =
            new List<(StoreClient, Dialogue, Action)>();

        internal static void Attach(StoreClientManager manager)
        {
            var current = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint();
            for (int i = Pending.Count - 1; i >= 0; i--)
            {
                var visit = Pending[i];
                if (visit.client != current && !manager.clientStack.Contains(visit.client))
                    DetachAt(i);
            }

            foreach (StoreClient client in manager.clientStack)
            {
                if (client?.attractedItemId != "black_lamp" ||
                    (client.identifier != FoodThiefId && client.identifier != PettyThiefId) ||
                    Pending.Any(visit => visit.client == client)) continue;

                Dialogue line = client.mainDialogue;
                while (line?.nextDialogue != null) line = line.nextDialogue;
                if (line?.endAction == null) continue;

                Action callback = () => Offer(client);
                line.endAction += callback;
                Pending.Add((client, line, callback));
            }
        }

        internal static void DetachAll()
        {
            for (int i = Pending.Count - 1; i >= 0; i--) DetachAt(i);
        }

        private static void DetachAt(int index)
        {
            var visit = Pending[index];
            visit.line.endAction -= visit.callback;
            Pending.RemoveAt(index);
        }

        private static void Offer(StoreClient client)
        {
            int pending = Pending.FindIndex(visit => visit.client == client);
            if (pending < 0) return;
            DetachAt(pending);

            PlayerStore store = PlayerStore.Instance;
            if (!ModEntry.Enabled || store?.currentClientInstance?.GetClientBlueprint() != client) return;

            bool foodThief = client.identifier == FoodThiefId;
            float multiplier = StoreClientList.GetBMRepStockMult();
            Dictionary<string, float> weights = GetWeights(foodThief, multiplier);
            var candidates = new List<(PackagingRecipe recipe, float weight)>();
            float total = 0f;
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                if (recipe.Count <= 0 || recipe.ConsumesInputs ||
                    !weights.TryGetValue(recipe.InputId, out float weight)) continue;
                candidates.Add((recipe, weight));
                total += weight;
            }
            if (candidates.Count == 0) return;

            bool deductedStock = false;
            for (int i = 0; i < OfferRolls; i++)
            {
                if (!RNG.Roll(OfferChance * multiplier)) continue;
                if (!EmporiumEntry.Instance.frontInvinvElement.CanTakeAnything()) break;

                float pick = RNG.GetRandomFloat(0f, total);
                PackagingRecipe selected = candidates[candidates.Count - 1].recipe;
                foreach (var candidate in candidates)
                {
                    pick -= candidate.weight;
                    if (pick >= 0f) continue;
                    selected = candidate.recipe;
                    break;
                }

                if (TryPlacePack(store, client, selected, foodThief) && foodThief)
                    deductedStock |= DeductStock(store, selected.InputId);
            }

            if (deductedStock) AfterhourEvents.Start("commissary_burglary");
        }

        private static Dictionary<string, float> GetWeights(bool foodThief, float multiplier)
        {
            if (foodThief)
            {
                // Expected loose stock per visit, including the guaranteed nutrifruit.
                return new Dictionary<string, float>
                {
                    ["processed_meat"] = 0.40f * multiplier,
                    ["processed_milk"] = 0.38f * multiplier,
                    ["galaxy_blend"] = 0.33f * multiplier,
                    ["processed_juice"] = 0.25f * multiplier,
                    ["nutrifruit"] = 1f + 0.60f * multiplier
                };
            }

            var weights = new Dictionary<string, float>();
            AddTableWeights(weights, "packedFoodTable", 1f + multiplier);
            AddTableWeights(weights, "householdTable", multiplier);
            AddTableWeights(weights, "medicalTable", 0.50f * multiplier);
            if (NetworkUpgrade.IsWinemakerUnlocked())
            {
                weights.TryGetValue("wine_yeast_red", out float weight);
                weights["wine_yeast_red"] = weight + 0.75f * multiplier;
            }
            return weights;
        }

        private static void AddTableWeights(Dictionary<string, float> weights, string tableId, float expectedRolls)
        {
            var entries = LootRegistry.GetTableEntries(tableId)
                .Where(entry => string.IsNullOrEmpty(entry.sourceModId) && entry.weight > 0f).ToList();
            float total = entries.Sum(entry => entry.weight);
            foreach (LootEntry entry in entries)
            {
                weights.TryGetValue(entry.id, out float weight);
                weights[entry.id] = weight + expectedRolls * (entry.weight / total);
            }
        }

        private static bool TryPlacePack(PlayerStore store, StoreClient client, PackagingRecipe recipe, bool foodThief)
        {
            GameItem pack = DirectoryMaster.Item(recipe.OutputId);
            if (pack == null) return false;

            // Native containers accept owned contents. The offer marks the root unowned.
            // Native removal rules bar access to the contents until the root is bought.
            var contents = new List<GameItem>();
            bool placed = false;
            try
            {
                int heat = 0;
                for (int i = 0; i < recipe.Count; i++)
                {
                    GameItem item = DirectoryMaster.Item(recipe.InputId);
                    if (item == null) return false;
                    contents.Add(item);
                    if (!PackagingMachine.TryMoveWholeItem(pack, item)) return false;
                    if (!store.isStolenItemIntroduced) continue;

                    StolenHelper.InitStolenItem(item, foodThief ? FoodThiefHeat : 0);
                    if (item.IsTag("STOLEN_TAG"))
                        heat = Math.Max(heat, item.GetTagReadonly("STOLEN_VALUE_INT").GetInt());
                }
                placed = store.TryAddDirectSellingItemToTable(pack, isStolen: heat > 0, forcedHeat: heat);
                if (placed)
                {
                    DoubleClickUnpack.MarkIfEnabled(pack);
                    // The game's dismissal routine destroys the unbought root after this callback.
                    client.OnDismiss += () =>
                    {
                        if (GeneralHelper.IsItemOwned(pack)) return;
                        foreach (GameItem item in contents) item.Destroy();
                    };
                }
                return placed;
            }
            finally
            {
                if (!placed)
                {
                    foreach (GameItem item in contents) item.Destroy();
                    pack.Destroy();
                }
            }
        }

        private static bool DeductStock(PlayerStore store, string inputId)
        {
            var stock = store.commissaryData.GetItemData(inputId);
            if (stock == null || stock.StockCount <= 0) return false;
            stock.StockCount = Math.Max(0, stock.StockCount - StockPerPack);
            return true;
        }
    }
}
