using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackCompatibility
    {
        private const string PatchId = ModEntry.Id + ".pack_compatibility";
        private const string CustomerBuyingGroup = "customer_buying";
        private const string IceCreamPackId = ModEntry.Id + "_beis_icecream_pack";
        private const string SealedIceCreamPackId = IceCreamPackId + SealedPacks.SealedSuffix;
        private static readonly HashSet<string> InstalledGroups = new HashSet<string>(StringComparer.Ordinal);
        private static bool customerBuyingAdapted;

        internal static string CustomerBuyingStatus => !InstalledGroups.Contains(CustomerBuyingGroup)
            ? "unavailable"
            : customerBuyingAdapted ? "ready" : "skipped (expected buying checks not found)";
        [ThreadStatic] private static bool checkingPermitType;
        [ThreadStatic] private static bool trackingPackChildren;
        [ThreadStatic] private static SoldPackContext currentSoldContext;
        [ThreadStatic] private static GameItem activeSealedProbe;
        [ThreadStatic] private static int activeSealedProbeValue;
        [ThreadStatic] private static GameItem activeBuyRepPack;
        [ThreadStatic] private static int activeBuyRepHeat;

        private sealed class SoldPackContext
        {
            internal GameItem OuterPack;
            internal long ExtraMarketMod;
            internal double FinalFactor;
            internal bool IsVending;
            internal SoldPackContext Previous;
        }

        internal static void Install()
        {
            InstallGroup("shell_value", patches => patches.Patch(AccessTools.Method(typeof(StorageExpansionHelper),
                nameof(StorageExpansionHelper.RestoreTabs), new[] { typeof(GameItem) }),
                postfix: Hook(nameof(RestorePackShellValue))));
            InstallGroup("empty_shell_metadata", patches => patches.Patch(AccessTools.Method(typeof(SaveManager),
                nameof(SaveManager.DecodeNodes), new[] { typeof(List<SaveItemNode>) }),
                postfix: Hook(nameof(RefreshLoadedPackMetadata))));
            InstallGroup("hydroponic_slots", patches => patches.Patch(AccessTools.Method(typeof(MachineHydroponic),
                "SetupInputSlot", new[] { typeof(GameSlotInventory) }), postfix: Hook(nameof(BlockSealedPacksInSeedSlot))));
            InstallGroup("item_type_tooltip", patches => patches.Patch(AccessTools.Method(typeof(CommonTooltipHelper),
                nameof(CommonTooltipHelper.CreateItemTypeTooltip), new[] { typeof(RichTextBuilder), typeof(GameItem) }),
                prefix: new HarmonyMethod(typeof(PackTypeTooltip), nameof(PackTypeTooltip.ShowItemTypes))));
            InstallGroup("packing_premium", patches => patches.Patch(AccessTools.Method(typeof(GameItem),
                nameof(GameItem.GetNegociatedValue), Type.EmptyTypes), postfix: Hook(nameof(AddPackingPremium))));
            InstallGroup("specialized_storage", patches => patches.Patch(AccessTools.Method(typeof(ContainerHelper),
                nameof(ContainerHelper.InitContainerItem)), postfix: Hook(nameof(AllowPacksInSpecializedStorage))));
            InstallGroup("backpacks", patches => patches.Patch(AccessTools.Method(typeof(ContainerHelper),
                nameof(ContainerHelper.IsNestingAllowed), new[] { typeof(GameItem), typeof(GameItem) }),
                postfix: Hook(nameof(AllowPacksInBackpacks))));
            InstallGroup(CustomerBuyingGroup, patches => patches.Patch(AccessTools.Method(typeof(StoreClient),
                nameof(StoreClient.IsClientBuyingThisItem), new[] { typeof(GameItem), typeof(bool) }),
                transpiler: Hook(nameof(AcceptWorkshopPackAfterRefusalChecks))), reportSuccess: false);
            InstallGroup("sealed_sale_fallback", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.CanSellThisItem),
                    new[] { typeof(GameItem), typeof(bool) }), postfix: Hook(nameof(RejectUnavailableSealedOffer)));
                patches.Patch(AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.SellItem),
                    new[] { typeof(GameItem) }), prefix: Hook(nameof(AllowSealedSale)));
            }, reportSuccess: false);
            InstallGroup("sealed_barter_fallback", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(BarterCondition), nameof(BarterCondition.IsItemValid),
                    new[] { typeof(GameItem) }), postfix: Hook(nameof(RejectUnavailableSealedOffer)));
                patches.Patch(AccessTools.Method(typeof(BarterOffer), nameof(BarterOffer.IsBarterAcceptable),
                    Type.EmptyTypes), postfix: Hook(nameof(RejectUnavailableSealedBarter)));
                patches.Patch(AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.AcceptBarter),
                    Type.EmptyTypes), prefix: Hook(nameof(AllowSealedBarter)));
            }, reportSuccess: false);
            InstallGroup("sealed_seizure_fallback", patches =>
            {
                var signature = new[] { typeof(List<GameItem>) };
                var filter = Hook(nameof(ExcludeUnavailableSealedPacks));
                patches.Patch(AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.DisposeContraband),
                    signature), prefix: filter);
                patches.Patch(AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.GetSeizedItems),
                    signature), prefix: filter);
            }, reportSuccess: false);
            InstallGroup("freezer", patches => patches.Patch(AccessTools.Method(typeof(MachineFridge),
                nameof(MachineFridge.IsFreezable)), postfix: Hook(nameof(RecognizeIceCreamPack))));
            InstallGroup("sale_checks", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.PerformOnSoldCheck),
                    new[] { typeof(GameItem), typeof(StoreClient) }),
                    prefix: Hook(nameof(BeginSoldPackContext)),
                    finalizer: Hook(nameof(EndSoldPackContext)));
                patches.Patch(AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.OnItemsSold),
                    new[] { typeof(List<GameItem>) }), prefix: Hook(nameof(CheckBarteredPackContents)));
                patches.Patch(AccessTools.Method(typeof(SecData), nameof(SecData.CheckSoldContraband),
                    new[] { typeof(GameItem), typeof(StoreClient) }),
                    prefix: Hook(nameof(HandlePackContrabandCrime)));
                patches.Patch(AccessTools.Method(typeof(SecData), nameof(SecData.CheckSoldEndangermentItem),
                    new[] { typeof(GameItem), typeof(StoreClient) }),
                    prefix: Hook(nameof(HandlePackEndangermentCrime)));
            });
            InstallGroup("contraband_inspection", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.InspectItem),
                    new[] { typeof(GameItem) }),
                    prefix: Hook(nameof(SkipNonEmptyContainerPackInspection)));
                patches.Patch(AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.FindAllContrabandItem),
                    new[] { typeof(GameItem), typeof(bool) }),
                    postfix: Hook(nameof(ExcludeNonEmptyContainerPackFromShipContraband)));
            });
            InstallGroup("chemical_sales_tracking", patches => patches.Patch(AccessTools.Method(typeof(SoldItem),
                nameof(SoldItem.TrackItem), new[] { typeof(GameItem), typeof(StoreClient), typeof(int) }),
                postfix: Hook(nameof(TrackPackedChemicalChildren))));
            InstallGroup("stolen_goods_reputation", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(StoreReputation), nameof(StoreReputation.OnItemTraded),
                    new[] { typeof(string), typeof(int), typeof(int), typeof(StoreClient), typeof(bool), typeof(GameItem) }),
                    prefix: Hook(nameof(BeginBuyStolenPackRep)),
                    finalizer: Hook(nameof(EndBuyStolenPackRep)));
                patches.Patch(AccessTools.Method(typeof(StolenHelper), nameof(StolenHelper.IsStolenItem),
                    new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(ExposeStolenPackForBuyRep)));
                patches.Patch(AccessTools.Method(typeof(StolenHelper), nameof(StolenHelper.GetStolenItemTradingRepBonus),
                    new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(ExposeStolenPackRepBonusForBuy)));
            });
            InstallGroup("permits", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.IsCoveredType),
                    new[] { typeof(GameItem), typeof(string) }),
                    postfix: new HarmonyMethod(typeof(PackCompatibility), nameof(DelegatePackPermitCoverage))
                    {
                        priority = Priority.Last
                    });
                patches.Patch(AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.OnPermitRevoked),
                    new[] { typeof(int), typeof(string) }),
                    postfix: Hook(nameof(RevokeCoveredWorkshopPacks)));
            });
        }

        private static void InstallGroup(string group, Action<Harmony> install, bool reportSuccess = true)
        {
            string step = GroupStep(group);
            WorkshopDiagnostics.Initialize(step, () =>
            {
                if (InstalledGroups.Contains(group)) return;
                ModEntry.ApplyPatchGroup(step, GroupId(group), install);
                InstalledGroups.Add(group);
            }, reportSuccess: reportSuccess);
        }

        internal static void Uninstall()
        {
            foreach (string group in InstalledGroups.ToArray())
                WorkshopDiagnostics.Cleanup(GroupStep(group), () =>
                {
                    ModEntry.Unpatch(GroupId(group));
                    InstalledGroups.Remove(group);
                });
        }

        private static string GroupId(string group) => PatchId + "." + group;
        private static string GroupStep(string group) => "pack compatibility: " + group.Replace('_', ' ');
        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackCompatibility), name);

        private static void RestorePackShellValue(GameItem __0)
        {
            if (!ModEntry.Enabled || !SaveManager.IsDecoding || __0?.unitValue != 1L) return;
            // Decode has already restored the old shell price from the save.
            if (PackItemUse.TryGetContents(__0, out _) || SealedPacks.IsRegisteredSealedId(__0.identifier))
                __0.unitValue = 0L;
        }

        private static void RefreshLoadedPackMetadata(List<SaveItemNode> __0)
        {
            if (!ModEntry.Enabled) return;
            foreach (SaveItemNode node in __0)
            {
                GameItem item = node.tempLink;
                PackagingRecipe.ClearEmptyShellMetadata(item);
                if (item?.identifier == CommonChemicalPack.Id)
                    item.shortDescription = CommonChemicalPack.Description();
                else if (item?.identifier == RestrictedChemicalPack.Id)
                    item.shortDescription = RestrictedChemicalPack.Description();
                else if (SealedPacks.IsRegisteredSealedId(item?.identifier))
                    item.shortDescription = PackagingRecipe.SealedPackDescription();
            }
        }

        private static void BlockSealedPacksInSeedSlot(GameSlotInventory __0)
        {
            var nativeFilter = __0.mayInventoryAddItemFunc;
            __0.mayInventoryAddItemFunc = (item, inventory) =>
                (!ModEntry.Enabled || !SealedPacks.IsRegisteredSealedId(item?.identifier)) &&
                nativeFilter(item, inventory);
        }

        private static void AllowPacksInBackpacks(GameItem __0, GameItem __1, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || __0 == null || __1 == null) return;
            if (ContainerHelper.IsStorablePackage(__0) && __1.IsTag("BACKPACK_TAG") &&
                !__1.IsTag("STORABLE_PACKAGE_TAG"))
                __result = true;
        }

        private static void AddPackingPremium(GameItem __instance, ref long __result)
        {
            if (!ModEntry.Enabled || !Options.PackingPremium || __result <= 0 ||
                !PlayerStore.HasInstance || !__instance.IsRootedInBackInv() ||
                !GeneralHelper.IsItemEffectivelyOwned(__instance)) return;
            var client = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint();
            if (client == null || (client.clientIntent != StoreClient.ClientIntent.BUY &&
                                   client.clientIntent != StoreClient.ClientIntent.SELLNBUY)) return;
            if (IsNonEmptyContainerPack(__instance) || IsNonEmptySealedPack(__instance) ||
                (PackHeat.IsWorkshopNativePack(__instance) && __instance.FindAllChildItems().Count > 0))
                __result += (long)Math.Round(__result / 20.0);
        }

        internal static double ComputeFinalFactor(GameItem item, bool skipEventFeatures = false)
        {
            if (item?.itemFeatures == null) return 1.0;
            double factor = 1.0;
            foreach (ItemFeature feature in item.itemFeatures)
            {
                if (feature == null || feature.isDisabled) continue;
                if (skipEventFeatures && feature.featureType == ItemFeature.FeatureType.Event) continue;
                if (feature.GetValueStage() == ItemFeature.ValueStage.Final)
                    factor *= Math.Max(0.0, 1.0 + feature.GetCurrentValueMod() / 100.0);
            }
            return factor;
        }

        private static bool AllowSealedSale(GameItem __0) => !SealedPacks.ContainsUnavailableSealedPack(__0);

        private static void RejectUnavailableSealedOffer(GameItem __0, ref bool __result)
        {
            if (__result && !AllowSealedSale(__0)) __result = false;
        }

        private static bool AllowSealedBarter()
        {
            if (!ModEntry.Enabled || SealedPacks.IsReady || EmporiumEntry.Instance == null) return true;
            var table = EmporiumEntry.Instance;
            return !table.frontInvinvElement.childItems.Any(SealedPacks.ContainsUnavailableSealedPack) &&
                   !table.backInvinvElement.childItems.Any(SealedPacks.ContainsUnavailableSealedPack);
        }

        private static void RejectUnavailableSealedBarter(ref bool __result)
        {
            if (__result && !AllowSealedBarter()) __result = false;
        }

        private static void ExcludeUnavailableSealedPacks(ref List<GameItem> __0)
        {
            if (!ModEntry.Enabled || SealedPacks.IsReady || __0 == null) return;
            if (__0.Any(SealedPacks.ContainsUnavailableSealedPack))
                __0 = __0.Where(AllowSealedSale).ToList();
        }

        internal static void SetActiveSealedProbe(GameItem probe, int soldValue)
        {
            activeSealedProbe = probe;
            activeSealedProbeValue = soldValue;
        }

        internal static void ClearActiveSealedProbe()
        {
            activeSealedProbe = null;
            activeSealedProbeValue = 0;
        }

        private static bool IsNonEmptyContainerPack(GameItem item) =>
            item != null && PackItemUse.TryGetContents(item, out var contents) && contents.childItems.Count > 0;

        private static bool IsNonEmptySealedPack(GameItem item) =>
            item != null && SealedPacks.TryGetPayload(item, out var payload) && payload.TotalItemCount() > 0;

        private static bool IsDescendantOf(GameItem item, GameItem ancestor)
        {
            if (item == null || ancestor == null) return false;
            GameItem parent = item.parentInventory?.GetParentItem();
            int guard = 0;
            while (parent != null && guard++ < 16)
            {
                if (ReferenceEquals(parent, ancestor)) return true;
                parent = parent.parentInventory?.GetParentItem();
            }
            return false;
        }

        private static void BeginSoldPackContext(GameItem __0, StoreClient __1)
        {
            if (!ModEntry.Enabled || __0 == null) return;
            if (!IsNonEmptyContainerPack(__0) && !IsNonEmptySealedPack(__0)) return;

            bool isVending = __1 == null;
            currentSoldContext = new SoldPackContext
            {
                OuterPack = __0,
                ExtraMarketMod = __0.GetInheritableClientMarketMod(),
                FinalFactor = ComputeFinalFactor(__0, skipEventFeatures: isVending),
                IsVending = isVending,
                Previous = currentSoldContext
            };
        }

        private static void EndSoldPackContext(GameItem __0, Exception __exception)
        {
            if (currentSoldContext != null && ReferenceEquals(currentSoldContext.OuterPack, __0))
            {
                currentSoldContext = currentSoldContext.Previous;
                string outcome = __exception == null ? "complete" : __exception.GetType().Name;
                WorkshopDiagnostics.Record($"pack sale checks id={__0.identifier} result={outcome}");
            }
        }

        private static void CheckBarteredPackContents(PlayerStore __instance, List<GameItem> __0)
        {
            if (!ModEntry.Enabled || __0 == null) return;
            StoreClient client = __instance.currentClientInstance?.GetClientBlueprint();
            if (client == null) return;

            HashSet<GameItem> checkedItems = null;
            foreach (GameItem pack in __0)
            {
                bool isContainer = IsNonEmptyContainerPack(pack);
                bool isSealed = !isContainer && IsNonEmptySealedPack(pack);
                if (!isContainer && !isSealed) continue;

                if (isSealed)
                {
                    SealedPacks.CheckSealedSoldContents(__instance.secData, pack, client, isBarter: true);
                    continue;
                }

                // The original method processes items explicitly listed in the payment.
                if (checkedItems == null) checkedItems = new HashSet<GameItem>(__0);
                var previous = currentSoldContext;
                BeginSoldPackContext(pack, client);
                try
                {
                    foreach (GameItem child in pack.FindAllChildItems())
                    {
                        if (child.IsTag("ITEM_BEHIND_LOCK_TAG") || !checkedItems.Add(child)) continue;
                        if (IsNonEmptySealedPack(child))
                            SealedPacks.CheckSealedSoldContents(__instance.secData, child, client, isBarter: true,
                                priceParent: pack);
                        else
                        {
                            __instance.secData.CheckSoldContraband(child, client);
                            __instance.secData.CheckSoldDirtyWater(child, client);
                        }
                    }
                }
                finally
                {
                    currentSoldContext = previous;
                }
            }
        }

        private static bool TryGetInheritedSoldValue(GameItem item, out int effectiveValue)
        {
            if (activeSealedProbe != null && ReferenceEquals(item, activeSealedProbe))
            {
                effectiveValue = activeSealedProbeValue;
                return true;
            }
            var ctx = currentSoldContext;
            if (ctx != null && !ReferenceEquals(item, ctx.OuterPack) && IsDescendantOf(item, ctx.OuterPack))
            {
                long preFinal = item.GetCurrentValue(
                    useRetailMarkup: true,
                    withChild: false,
                    includeEvents: !ctx.IsVending,
                    forceMarkup: ctx.IsVending,
                    extraMarketMod: ctx.ExtraMarketMod);
                effectiveValue = (int)GameItem.CheckValueSafe((long)Math.Round(preFinal * ctx.FinalFactor));
                return true;
            }
            effectiveValue = 0;
            return false;
        }

        private static bool HandlePackContrabandCrime(SecData __instance, GameItem __0, StoreClient __1)
        {
            if (!ModEntry.Enabled || __0 == null) return true;
            if (IsNonEmptyContainerPack(__0) || IsNonEmptySealedPack(__0))
                return false;
            if (!TryGetInheritedSoldValue(__0, out int effectiveValue))
                return true;

            if (__1 != null && __1.isNoContributeToEvidence)
                return false;

            if (__0.IsTag("STOLEN_TAG"))
                RecordFencing(__instance, __1, effectiveValue, __0.GetTagReadonly("STOLEN_VALUE_INT").GetInt());
            if (__0.IsTag("CONTRABAND_ITEM_TAG"))
                RecordTrafficking(__instance, __1, effectiveValue, GetTraffickingCrime(__0.IsGameItemType));
            return false;
        }

        internal static string GetTraffickingCrime(Func<string, bool> hasType)
        {
            if (hasType("SUBSTANCE")) return "DRUG_TRAFFICKING";
            if (hasType("WEAPON")) return "WEAPON_TRAFFICKING";
            if (hasType("ACCESS_CARD")) return "CARD_TRAFFICKING";
            return "CONTRABAND_TRAFFICKING";
        }

        internal static void RecordFencing(SecData secData, StoreClient client, int soldValue, int heat)
        {
            int fencing = RNG.MultiplyAndRound(soldValue, heat / 100f);
            secData.CommitCrime("FENCING", secData.ApplyCrimeModifier(client, fencing));
        }

        internal static void RecordTrafficking(SecData secData, StoreClient client, int soldValue, string crime)
        {
            int amount = client == null ? soldValue : secData.ApplyCrimeModifier(client, soldValue);
            secData.CommitCrime(crime, amount);
        }

        private static bool HandlePackEndangermentCrime(SecData __instance, GameItem __0, StoreClient __1)
        {
            if (!ModEntry.Enabled || __0 == null) return true;
            if (IsNonEmptyContainerPack(__0) || IsNonEmptySealedPack(__0))
                return false;
            if (!TryGetInheritedSoldValue(__0, out int effectiveValue))
                return true;

            if ((__1 == null || !__1.isNoContributeToEvidence) && __0.IsTag("ENDANGERMENT_ITEM_TAG"))
                __instance.endangermentItemTracker += effectiveValue;
            return false;
        }

        private static bool SkipNonEmptyContainerPackInspection(GameItem __0, ref bool __result)
        {
            if (!ModEntry.Enabled || !IsNonEmptyContainerPack(__0)) return true;
            __result = false;
            return false;
        }

        private static void ExcludeNonEmptyContainerPackFromShipContraband(ref List<GameItem> __result)
        {
            if (!ModEntry.Enabled || __result == null || __result.Count == 0) return;
            for (int i = __result.Count - 1; i >= 0; i--)
            {
                if (IsNonEmptyContainerPack(__result[i]))
                    __result.RemoveAt(i);
            }
        }

        private static void BeginBuyStolenPackRep(bool __4, GameItem __5)
        {
            if (!ModEntry.Enabled || __4 || __5 == null || StolenHelper.IsStolenItem(__5)) return;
            int heat = PackHeat.GetMaxStolenHeat(__5);
            if (heat <= 0) return;
            activeBuyRepPack = __5;
            activeBuyRepHeat = heat;
        }

        private static void EndBuyStolenPackRep(GameItem __5)
        {
            if (activeBuyRepPack != null && ReferenceEquals(activeBuyRepPack, __5))
            {
                activeBuyRepPack = null;
                activeBuyRepHeat = 0;
            }
        }

        private static void ExposeStolenPackForBuyRep(GameItem __0, ref bool __result)
        {
            if (!__result && activeBuyRepPack != null && ReferenceEquals(__0, activeBuyRepPack))
                __result = true;
        }

        private static void ExposeStolenPackRepBonusForBuy(GameItem __0, ref float __result)
        {
            if (activeBuyRepPack == null || !ReferenceEquals(__0, activeBuyRepPack)) return;
            if (activeBuyRepHeat <= 25) __result = 1.5f;
            else if (activeBuyRepHeat <= 50) __result = 2f;
            else if (activeBuyRepHeat <= 75) __result = 2.5f;
            else __result = 3f;
        }

        private static void TrackPackedChemicalChildren(GameItem __0, StoreClient __1, int __2)
        {
            if (trackingPackChildren || !ModEntry.Enabled || __0 == null || __1 == null) return;

            if (PackItemUse.TryGetContents(__0, out var contents))
            {
                int totalItems = contents.childItems.Count;
                if (totalItems <= 0) return;
                var chemChildren = new List<GameItem>();
                foreach (GameItem child in contents.childItems)
                {
                    if (child != null && child.IsTag("CHEMICAL_INTENT_TAG"))
                        chemChildren.Add(child);
                }
                if (chemChildren.Count == 0) return;

                int baseShare = Math.Max(0, __2 / totalItems);
                int remainder = Math.Max(0, __2 % totalItems);
                trackingPackChildren = true;
                try
                {
                    for (int i = 0; i < chemChildren.Count; i++)
                    {
                        GameItem child = chemChildren[i];
                        int share = Math.Max(1, baseShare + (i < remainder ? 1 : 0));
                        GeneralHelper.SetItemOwned(child, own: false);
                        SoldItem.TrackItem(child, __1, share);
                    }
                }
                finally
                {
                    trackingPackChildren = false;
                }
                return;
            }

            if (SealedPacks.TryGetPayload(__0, out var payload))
            {
                int totalItems = payload.TotalItemCount();
                if (totalItems <= 0) return;
                bool hasChem = false;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity > 0 && entry.HasTag("CHEMICAL_INTENT_TAG"))
                    {
                        hasChem = true;
                        break;
                    }
                }
                if (!hasChem) return;

                int baseShare = Math.Max(0, __2 / totalItems);
                int remainder = Math.Max(0, __2 % totalItems);
                int index = 0;
                trackingPackChildren = true;
                try
                {
                    foreach (var entry in payload.Entries)
                    {
                        if (entry.Quantity <= 0) continue;
                        if (!entry.HasTag("CHEMICAL_INTENT_TAG"))
                        {
                            index += entry.Quantity;
                            continue;
                        }
                        for (int q = 0; q < entry.Quantity; q++)
                        {
                            GameItem child = SealedPacks.InstantiateEntry(entry, isOwned: false);
                            int share = Math.Max(1, baseShare + (index < remainder ? 1 : 0));
                            index++;
                            if (child == null) continue;
                            SoldItem.TrackItem(child, __1, share);
                        }
                    }
                }
                finally
                {
                    trackingPackChildren = false;
                }
            }
        }

        private static void DelegatePackPermitCoverage(GameItem __0, string __1, ref bool __result)
        {
            if (__result || checkingPermitType || !ModEntry.Enabled || __0 == null || string.IsNullOrEmpty(__1))
                return;

            checkingPermitType = true;
            try
            {
                if (__0.identifier == RestrictedChemicalPack.Id)
                {
                    __result = IsSampleIdCoveredByPermit(RestrictedChemicalPack.InputId, __1);
                    return;
                }

                if (PackItemUse.TryGetContents(__0, out var contents))
                {
                    var items = contents.childItems;
                    if (items.Count > 0)
                    {
                        __result = items.All(child => PermitHelper.IsCoveredType(child, __1));
                        return;
                    }
                    var containerRecipe = PackagingRecipe.FindByOutputId(__0.identifier);
                    if (containerRecipe != null && containerRecipe.InputId != PackagingRecipe.LotteryTicketId)
                        __result = IsSampleIdCoveredByPermit(containerRecipe.SampleInputId, __1);
                    return;
                }

                if (SealedPacks.TryGetPayload(__0, out var payload) && payload.Entries.Count > 0)
                {
                    __result = SealedPacks.AllEntriesCoveredByPermit(payload, __1);
                    return;
                }

                var recipe = PackagingRecipe.FindByOutputId(__0.identifier);
                if (recipe != null && !recipe.UsesNativeOutput)
                    __result = IsSampleIdCoveredByPermit(recipe.SampleInputId, __1);
            }
            finally
            {
                checkingPermitType = false;
            }
        }

        private static bool IsSampleIdCoveredByPermit(string sampleId, string itemType)
        {
            if (string.IsNullOrEmpty(sampleId)) return false;
            GameItem sample = null;
            try
            {
                sample = DirectoryMaster.Create<GameItem>(sampleId);
                return sample != null && PermitHelper.IsCoveredType(sample, itemType);
            }
            finally
            {
                sample?.Destroy();
            }
        }

        private static void RevokeCoveredWorkshopPacks(int __0, string __1)
        {
            if (!ModEntry.Enabled || __0 <= 0 || string.IsNullOrEmpty(__1) || EmporiumEntry.Instance == null)
                return;

            foreach (GameItem item in EmporiumEntry.Instance.GetAllOwnedItems())
            {
                if (item == null || ContrabandHelper.GetRestrictedLevel(item) != __0) continue;
                if (!PackHeat.IsWorkshopPack(item) && item.identifier != RestrictedChemicalPack.Id) continue;
                if (PermitHelper.IsCoveredType(item, __1))
                    PermitHelper.RemoveRestrictedClass(item);
            }
        }

        private static void AllowPacksInSpecializedStorage(GameInventory itemInventory,
            List<string> allowedTags, List<string> allowedId)
        {
            if (allowedTags == null && allowedId == null) return;
            var nativeFilter = itemInventory.mayInventoryAddItemFunc;
            // Some containers wrap and invoke this delegate directly, so expose the combined result.
            itemInventory.mayInventoryAddItemFunc = (item, inventory) =>
            {
                if (nativeFilter.InvokeAllReduce(item, inventory, InvokeFuncExtensions.BoolReduceOR)) return true;

                var parent = inventory.GetParentItem();
                if (!ModEntry.Enabled || parent == null || !GeneralHelper.IsItemOwned(item, parent) ||
                    !ContainerHelper.IsNestingAllowed(item, parent))
                    return false;

                if (PackItemUse.TryGetContents(item, out var contents))
                {
                    var items = contents.childItems;
                    return items.Count != 0 && items.All(child =>
                        nativeFilter.InvokeAllReduce(child, inventory, InvokeFuncExtensions.BoolReduceOR));
                }

                if (SealedPacks.TryGetPayload(item, out var payload) && payload.Entries.Count != 0)
                {
                    foreach (var entry in payload.Entries)
                    {
                        if (entry.Quantity <= 0) continue;
                        GameItem probe = null;
                        try
                        {
                            probe = SealedPacks.InstantiateEntry(entry, isOwned: true);
                            if (probe == null || !nativeFilter.InvokeAllReduce(probe, inventory, InvokeFuncExtensions.BoolReduceOR))
                                return false;
                        }
                        finally
                        {
                            probe?.Destroy();
                        }
                    }
                    return true;
                }

                return false;
            };
        }

        private static IEnumerable<CodeInstruction> AcceptWorkshopPackAfterRefusalChecks(
            IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var refuse = AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientRefusingItem),
                new[] { typeof(GameItem), typeof(bool) });
            var preference = AccessTools.Field(typeof(StoreClient), "willAcceptItemPreference");
            int check = refuse == null ? -1 : code.FindLastIndex(instruction => instruction.Calls(refuse));
            int preferenceCheck = preference == null ? -1 :
                code.FindLastIndex(instruction => instruction.LoadsField(preference));
            int noMatch = code.FindLastIndex(instruction => instruction.opcode == OpCodes.Ldc_I4_0);
            if (check < 0 || preferenceCheck <= check || noMatch <= preferenceCheck ||
                noMatch + 1 >= code.Count || code[noMatch + 1].opcode != OpCodes.Ret)
            {
                customerBuyingAdapted = false;
                UnityEngine.Debug.LogWarning("[ArtisanWorkshop] Skipped Workshop customer buying adaptation: expected buying checks not found.");
                return code;
            }

            var acceptPack = AccessTools.Method(typeof(PackCompatibility), nameof(AcceptCheckedWorkshopPack));
            // Native refusal already checked the shell and its contents.
            code[noMatch].opcode = OpCodes.Ldarg_1;
            code.Insert(noMatch + 1, new CodeInstruction(OpCodes.Ldarg_2));
            code.Insert(noMatch + 2, new CodeInstruction(OpCodes.Call, acceptPack));
            customerBuyingAdapted = true;
            return code;
        }

        private static bool AcceptCheckedWorkshopPack(GameItem item, bool ignoreContents)
        {
            if (ignoreContents || !ModEntry.Enabled || item == null ||
                !GeneralHelper.IsItemOwned(item) || LockHelper.IsCurrentlyLocked(item)) return false;

            if (PackItemUse.TryGetContents(item, out var contents))
                return item.contentWindow != null && !item.IsTag("ADV_GUN_TAG") && contents.childItems.Count > 0;

            return SealedPacks.TryGetPayload(item, out var payload) && payload.TotalItemCount() > 0;
        }

        private static void RecognizeIceCreamPack(GameItem __0, ref bool __result)
        {
            if (__0.identifier == IceCreamPackId || __0.identifier == SealedIceCreamPackId)
                __result = true;
        }
    }
}
