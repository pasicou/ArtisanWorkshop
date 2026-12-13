using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class ThiefPackOffers
    {
        private const string PatchId = ModEntry.Id + ".visitor_pack_offers";
        private const string SummaryFeatureId = ModEntry.Id + "_pack_stolen_summary";
        private const int DefaultOfferRolls = 4;
        private const float DefaultOfferChance = 30f;
        private const int FoodThiefHeat = 25;
        private const int StockPerPack = 2;
        private const string FoodThiefId = "foodThief";
        private const string PettyThiefId = "pettyThief";

        private enum StolenMode
        {
            None,
            NativeByValue,
            ForcedHeat
        }

        private sealed class VisitorProfile
        {
            internal readonly string ClientId;
            internal readonly Func<StoreClient, bool> MatchesVisit;
            internal readonly int OfferRolls;
            internal readonly Func<StoreClient, float> RollChance;
            internal readonly Func<StoreClient, Dictionary<string, float>> GetWeights;
            internal readonly StolenMode StolenMode;
            internal readonly int ForcedHeat;
            internal readonly Func<PlayerStore, StoreClient, PackagingRecipe, bool> OnPackPlaced;
            internal readonly Action<PlayerStore, StoreClient, bool> OnOffersFinished;

            internal VisitorProfile(
                string clientId,
                Func<StoreClient, bool> matchesVisit,
                int offerRolls,
                Func<StoreClient, float> rollChance,
                Func<StoreClient, Dictionary<string, float>> getWeights,
                StolenMode stolenMode,
                int forcedHeat = 0,
                Func<PlayerStore, StoreClient, PackagingRecipe, bool> onPackPlaced = null,
                Action<PlayerStore, StoreClient, bool> onOffersFinished = null)
            {
                ClientId = clientId;
                MatchesVisit = matchesVisit;
                OfferRolls = offerRolls;
                RollChance = rollChance;
                GetWeights = getWeights;
                StolenMode = stolenMode;
                ForcedHeat = forcedHeat;
                OnPackPlaced = onPackPlaced;
                OnOffersFinished = onOffersFinished;
            }
        }

        private static readonly VisitorProfile[] Profiles =
        {
            new VisitorProfile(
                clientId: FoodThiefId,
                matchesVisit: IsBlackLampVisit,
                offerRolls: DefaultOfferRolls,
                rollChance: _ => DefaultOfferChance * StoreClientList.GetBMRepStockMult(),
                getWeights: _ => GetFoodThiefWeights(StoreClientList.GetBMRepStockMult()),
                stolenMode: StolenMode.ForcedHeat,
                forcedHeat: FoodThiefHeat,
                onPackPlaced: (store, _, recipe) => DeductStock(store, recipe.InputId),
                onOffersFinished: (_, __, deducted) =>
                {
                    if (deducted) AfterhourEvents.Start("commissary_burglary");
                }),
            new VisitorProfile(
                clientId: PettyThiefId,
                matchesVisit: IsBlackLampVisit,
                offerRolls: DefaultOfferRolls,
                rollChance: _ => DefaultOfferChance * StoreClientList.GetBMRepStockMult(),
                getWeights: _ => GetPettyThiefWeights(StoreClientList.GetBMRepStockMult()),
                stolenMode: StolenMode.NativeByValue)
        };

        private static readonly List<(StoreClient client, Dialogue line, Action callback)> Pending =
            new List<(StoreClient, Dialogue, Action)>();
        private static Harmony harmony;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(
                    AccessTools.Method(typeof(StolenHelper), nameof(StolenHelper.ApplyStolenDiscount),
                        new[] { typeof(GameItem) }),
                    postfix: new HarmonyMethod(typeof(ThiefPackOffers), nameof(ApplyPackStolenDiscount)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.RemoveFeatureTemporaryBuying),
                        Type.EmptyTypes),
                    postfix: new HarmonyMethod(typeof(ThiefPackOffers), nameof(RemoveChildTemporaryBuying)));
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
                VisitorProfile profile = FindProfile(client);
                if (profile == null || Pending.Any(visit => visit.client == client)) continue;

                Dialogue line = client.mainDialogue;
                while (line?.nextDialogue != null) line = line.nextDialogue;
                if (line?.endAction == null) continue;

                Action callback = () => Offer(client, profile);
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

        private static bool IsBlackLampVisit(StoreClient client) => client?.attractedItemId == "black_lamp";

        private static VisitorProfile FindProfile(StoreClient client)
        {
            if (client == null) return null;
            foreach (VisitorProfile profile in Profiles)
            {
                if (profile.ClientId == client.identifier && profile.MatchesVisit(client))
                    return profile;
            }
            return null;
        }

        private static void Offer(StoreClient client, VisitorProfile profile)
        {
            int pending = Pending.FindIndex(visit => visit.client == client);
            if (pending < 0) return;
            DetachAt(pending);

            PlayerStore store = PlayerStore.Instance;
            if (!ModEntry.Enabled || store?.currentClientInstance?.GetClientBlueprint() != client) return;

            Dictionary<string, float> weights = profile.GetWeights(client);
            var candidates = new List<(PackagingRecipe recipe, float weight)>();
            float total = 0f;
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                if (!recipe.CanOfferFactoryItem || recipe.Count <= 0 || recipe.ConsumesInputs ||
                    !weights.TryGetValue(recipe.InputId, out float weight) || weight <= 0f) continue;
                candidates.Add((recipe, weight));
                total += weight;
            }
            if (candidates.Count == 0 || total <= 0f) return;

            bool hookTriggered = false;
            float rollChance = profile.RollChance(client);
            for (int i = 0; i < profile.OfferRolls; i++)
            {
                if (!RNG.Roll(rollChance)) continue;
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

                if (TryPlaceSealedPack(store, selected, profile) && profile.OnPackPlaced != null)
                    hookTriggered |= profile.OnPackPlaced(store, client, selected);
            }

            profile.OnOffersFinished?.Invoke(store, client, hookTriggered);
        }

        private static Dictionary<string, float> GetFoodThiefWeights(float multiplier)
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

        private static Dictionary<string, float> GetPettyThiefWeights(float multiplier)
        {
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
            if (total <= 0f) return;
            foreach (LootEntry entry in entries)
            {
                weights.TryGetValue(entry.id, out float weight);
                weights[entry.id] = weight + expectedRolls * (entry.weight / total);
            }
        }

        private static int? GetSharedOfferHeat(PlayerStore store, VisitorProfile profile, GameItem pack)
        {
            if (profile.StolenMode == StolenMode.None || !store.isStolenItemIntroduced) return 0;
            if (profile.StolenMode == StolenMode.ForcedHeat) return profile.ForcedHeat;
            if (!Options.WholePackHeat) return null;

            // Use the native thresholds on the filled pack before applying any buying discounts.
            StolenHelper.InitStolenItem(pack);
            int heat = StolenHelper.GetFoundChance(pack);
            StolenHelper.RemoveStolenStatus(pack);
            pack.DisableTag("STOLEN_VALUE_INT");
            return heat;
        }

        private static void ApplyOfferHeat(GameItem item, int? heat)
        {
            if (heat == null) StolenHelper.InitStolenItem(item);
            else if (heat > 0) StolenHelper.InitStolenItem(item, heat.Value);
        }

        private static bool TryPlaceSealedPack(PlayerStore store, PackagingRecipe recipe, VisitorProfile profile)
        {
            GameItem pack = recipe.CreateForProduction(sealedPack: true);
            if (pack == null) return false;

            GameItem sample = null;
            bool placed = false;
            try
            {
                sample = DirectoryMaster.Item(recipe.InputId);
                if (sample == null) return false;
                var payload = new SealedPacks.SealedPayload();
                var entry = SealedPacks.CaptureEntry(sample, recipe.Count);
                payload.AddEntry(entry);
                SealedPacks.WritePayload(pack, payload);
                ApplyOfferHeat(sample, GetSharedOfferHeat(store, profile, pack));
                int heat = StolenHelper.IsStolenItem(sample) ? StolenHelper.GetFoundChance(sample) : 0;
                if (entry.StolenHeat != heat)
                {
                    entry.StolenHeat = heat;
                    SealedPacks.WritePayload(pack, payload);
                }

                placed = store.TryAddDirectSellingItemToTable(pack);
                if (placed)
                {
                    ApplyPackStolenDiscount(pack);
                    WorkshopDiagnostics.Record($"visitor offer id={pack.identifier} mode=sealed");
                }
                return placed;
            }
            finally
            {
                sample?.Destroy();
                if (!placed) pack.Destroy();
            }
        }

        private static bool DeductStock(PlayerStore store, string inputId)
        {
            var stock = store.commissaryData.GetItemData(inputId);
            if (stock == null || stock.StockCount <= 0) return false;
            stock.StockCount = Math.Max(0, stock.StockCount - StockPerPack);
            return true;
        }

        internal static void ApplyPackStolenDiscount(GameItem item)
        {
            if (!ModEntry.Enabled || item == null || GeneralHelper.IsItemOwned(item)) return;
            if (!SealedPacks.IsSealedPack(item)) return;

            SealedPacks.GetStolenSummaryCounts(item, out int stolen, out int total, out int maxHeat);
            SealedPacks.SetBuyingStolenDiscount(item, stolen > 0 && maxHeat > 0);
            SyncPackStolenSummary(item, stolen, total, maxHeat);
        }

        private static void RemoveChildTemporaryBuying(GameItem __instance)
        {
            if (ModEntry.Enabled && __instance != null && SealedPacks.IsSealedPack(__instance))
                SealedPacks.SetBuyingStolenDiscount(__instance, false);
        }

        internal static void SyncPackStolenSummary(GameItem pack, int stolenCount, int totalCount, int maxHeat)
        {
            pack.RemoveItemFeatureByID(SummaryFeatureId);
            if (stolenCount <= 0 || maxHeat <= 0) return;

            GetStolenTier(maxHeat, out string locKey, out int tierDiscount);
            string baseLabel = LocHelper.GetLocalizedMechanic(locKey);
            string suffix = stolenCount < totalCount
                ? Loc.Format("ui_thief_pack_partial_stolen", "（{0}/{1} 件赃物，最高热度 {2}%）",
                    " ({0}/{1} stolen, max heat {2}%)", stolenCount, totalCount, maxHeat)
                : Loc.Format("ui_thief_pack_max_heat", "（最高热度 {0}%）", " (Max heat {0}%)", maxHeat);
            string display = baseLabel + suffix;

            // Display-only summary on the outer box (usePreExposeValue = false -> 0% modifier)
            // so the highest heat discount is never applied to clean or lower-heat inner items.
            var summary = new ItemFeature(ItemFeature.FeatureType.TemporaryBuying)
            {
                identifier = SummaryFeatureId,
                category = SummaryFeatureId,
                valueStage = ItemFeature.ValueStage.Market,
                isFeatureMatch = true,
                isExposable = false
            };
            summary.SetPublicDisplay(display);
            summary.SetActualDisplay(display);
            summary.SetPreExposedValueMod(tierDiscount, flag: false);
            pack.AddItemFeature(summary);
        }

        internal static void GetStolenTier(int heat, out string locKey, out int discountPercent)
        {
            if (heat <= 25)
            {
                locKey = "item_feature_five_finger_i";
                discountPercent = -10;
            }
            else if (heat <= 50)
            {
                locKey = "item_feature_five_finger_ii";
                discountPercent = -15;
            }
            else if (heat <= 75)
            {
                locKey = "item_feature_five_finger_iii";
                discountPercent = -20;
            }
            else
            {
                locKey = "item_feature_five_finger_iv";
                discountPercent = -25;
            }
        }
    }
}
