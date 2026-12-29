using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackCompatibility
    {
        private const string PatchId = ModEntry.Id + ".pack_compatibility";
        private const string CustomerBuyingGroup = "customer_buying";
        private const string PackingPremiumGroup = "packing_premium";
        private const string IceCreamPackId = ModEntry.Id + "_beis_icecream_pack";
        private const string SealedIceCreamPackId = IceCreamPackId + SealedPacks.SealedSuffix;
        private const string SealedSpiritPackId = ModEntry.Id + "_nudka_pack" + SealedPacks.SealedSuffix;
        private static readonly HashSet<string> InstalledGroups = new HashSet<string>(StringComparer.Ordinal);
        private static bool legacyRestrictedShimActive;

        internal static string CustomerBuyingStatus => InstalledGroups.Contains(CustomerBuyingGroup) ? "ready" : "unavailable";
        [ThreadStatic] private static bool checkingPermitType;
        [ThreadStatic] private static bool trackingPackChildren;
        [ThreadStatic] private static SoldPackContext currentSoldContext;
        [ThreadStatic] private static NestedPremiumScope activeNestedPremium;
        [ThreadStatic] private static GameItem activeSealedProbe;
        [ThreadStatic] private static int activeSealedProbeValue;
        [ThreadStatic] private static GameItem activeBuyRepPack;
        [ThreadStatic] private static float activeBuyRepBonus;
        // The last refusal check and its answer, for the buying check that made it (AcceptCheckedWorkshopPack).
        [ThreadStatic] private static StoreClient refusalClient;
        [ThreadStatic] private static GameItem refusalItem;
        [ThreadStatic] private static bool refusalIgnoreContents;
        [ThreadStatic] private static bool refused;

        private sealed class NestedPremiumScope
        {
            internal GameItem Parent;
            internal long Subtotal;
            internal NestedPremiumScope Previous;
        }

        private sealed class SoldPackContext
        {
            internal GameItem OuterPack;
            internal bool OuterIsContainerPack;
            internal long ExtraMarketMod;
            internal double FinalFactor;
            internal bool IsVending;
            internal bool IsBarter;
            internal bool ApplyPackingPremium;
            internal bool OuterQualifiesForPremium;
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
            UpdatePackingPremium(Options.PackingPremium);
            InstallGroup("specialized_storage", patches => patches.Patch(AccessTools.Method(typeof(ContainerHelper),
                nameof(ContainerHelper.InitContainerItem)), postfix: Hook(nameof(AllowPacksInSpecializedStorage))));
            InstallGroup("backpacks", patches => patches.Patch(AccessTools.Method(typeof(ContainerHelper),
                nameof(ContainerHelper.IsNestingAllowed), new[] { typeof(GameItem), typeof(GameItem) }),
                postfix: Hook(nameof(AllowPacksInBackpacks))));
            InstallGroup(CustomerBuyingGroup, patches =>
            {
                var signature = new[] { typeof(GameItem), typeof(bool) };
                // Last: the answer after every mod's refusal rules, Workshop packs' contents included.
                patches.Patch(AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientRefusingItem), signature),
                    postfix: new HarmonyMethod(typeof(PackCompatibility), nameof(RecordRefusal)) { priority = Priority.Last });
                // First: other mods' postfixes see the pack bought, as they did when this was inside the method.
                patches.Patch(AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientBuyingThisItem), signature),
                    prefix: Hook(nameof(ForgetRefusal)),
                    postfix: new HarmonyMethod(typeof(PackCompatibility), nameof(AcceptCheckedWorkshopPack)) { priority = Priority.First });
            }, reportSuccess: false);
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
            InstallGroup("freezer", patches =>
            {
                patches.Patch(AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.IsFreezable)),
                    postfix: Hook(nameof(RecognizeIceCreamPack)));
                patches.Patch(AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.IsSpirit)),
                    postfix: Hook(nameof(RecognizeSpiritPack)));
            });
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
            legacyRestrictedShimActive = AccessTools.Method(typeof(GameItem), "RemoveRestrictedFeature", Type.EmptyTypes) == null;
            if (legacyRestrictedShimActive)
            {
                InstallGroup("restricted_markup_046d", patches =>
                {
                    patches.Patch(AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.ApplyRestrictedFeature),
                        new[] { typeof(GameItem) }), prefix: Hook(nameof(DedupeRestrictedFeatureOn046D)));
                    patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.ApplyContrabandFeatureToChildren),
                        Type.EmptyTypes), postfix: Hook(nameof(ApplyRestrictedFeatureToChildrenOn046D)));
                    patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.OnRemovedFromWeightedArea),
                        Type.EmptyTypes), postfix: Hook(nameof(ClearRestrictedOnRemovedFromCounter046D)));
                    patches.Patch(AccessTools.Method(typeof(GameItem), nameof(GameItem.RemoveContrabandFeature),
                        Type.EmptyTypes), postfix: Hook(nameof(ClearRestrictedWithContraband046D)));
                    patches.Patch(AccessTools.Method(typeof(EmporiumEntry), nameof(EmporiumEntry.RemoveTemporaryClientFeatureFromItems),
                        Type.EmptyTypes), postfix: Hook(nameof(ClearCounterMarkupsOnClientLeave046D)));
                    patches.Patch(AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.RemoveRestrictedClass),
                        new[] { typeof(GameItem) }), postfix: Hook(nameof(ClearRestrictedOnRevoke046D)));
                }, reportSuccess: false);
            }
        }

        // Only while the setting is on: these hooks sit on the negotiated value of every item. Both settings
        // windows change the value through the config entry, whose OnChanged calls this.
        internal static void UpdatePackingPremium(bool on)
        {
            if (on)
                InstallGroup(PackingPremiumGroup, patches => patches.Patch(AccessTools.Method(typeof(GameItem),
                    nameof(GameItem.GetNegociatedValue), Type.EmptyTypes),
                    prefix: Hook(nameof(BeginPackingPremiumScope)),
                    postfix: Hook(nameof(AddPackingPremium)),
                    finalizer: Hook(nameof(EndPackingPremiumScope))));
            else if (InstalledGroups.Contains(PackingPremiumGroup))
                WorkshopDiagnostics.Cleanup(GroupStep(PackingPremiumGroup), () =>
                {
                    ModEntry.Unpatch(GroupId(PackingPremiumGroup));
                    InstalledGroups.Remove(PackingPremiumGroup);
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
            SamplePermits.Clear();
            legacyRestrictedShimActive = false;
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
                if (legacyRestrictedShimActive) RemoveRestrictedFeaturesOn046D(item);
                PackagingRecipe.ClearEmptyShellMetadata(item);
                // Saved before packs carried their contents' shared types, or by another version.
                if (SealedPacks.IsSealedPack(item) && SealedPacks.TryGetPayload(item, out var payload) &&
                    payload.TotalItemCount() > 0)
                    PackagingRecipe.FollowSealedContents(item, payload);
                if (item?.identifier == CommonChemicalPack.Id)
                    item.shortDescription = CommonChemicalPack.Description();
                else if (item?.identifier == RestrictedChemicalPack.Id)
                    item.shortDescription = RestrictedChemicalPack.Description();
                else if (SealedPacks.IsRegisteredSealedId(item?.identifier))
                    item.shortDescription = PackagingRecipe.SealedPackDescription();
            }
        }

        private static void RemoveRestrictedFeaturesOn046D(GameItem item)
        {
            if (item == null) return;
            if (item.itemFeatures != null && item.itemFeatures.Count > 0)
                item.itemFeatures.RemoveAll(feature => feature != null && feature.category == "restritedMarkUp");
            SealedPacks.ClearRestrictedMarkup(item);
        }

        private static void DedupeRestrictedFeatureOn046D(GameItem __0)
        {
            if (!ModEntry.Enabled || __0?.itemFeatures == null || __0.itemFeatures.Count == 0) return;
            __0.itemFeatures.RemoveAll(feature => feature != null && feature.category == "restritedMarkUp");
        }

        private static void ApplyRestrictedFeatureToChildrenOn046D(GameItem __instance)
        {
            if (!ModEntry.Enabled || __instance == null) return;
            if (__instance.IsInsideContainerPlacedForSelling())
                PermitHelper.ApplyRestrictedFeature(__instance);
            if (__instance.contentWindow == null) return;
            foreach (GameItem child in __instance.FindAllChildItems())
                PermitHelper.ApplyRestrictedFeature(child);
        }

        private static void ClearRestrictedOnRemovedFromCounter046D(GameItem __instance)
        {
            if (!ModEntry.Enabled || __instance == null || !__instance.IsTag("IS_OWNED_TAG")) return;
            RemoveRestrictedFeaturesOn046D(__instance);
            if (__instance.contentWindow == null) return;
            foreach (GameItem child in __instance.FindAllChildItems())
                RemoveRestrictedFeaturesOn046D(child);
        }

        private static void ClearRestrictedWithContraband046D(GameItem __instance)
        {
            if (!ModEntry.Enabled) return;
            RemoveRestrictedFeaturesOn046D(__instance);
        }

        private static void ClearCounterMarkupsOnClientLeave046D(EmporiumEntry __instance)
        {
            if (!ModEntry.Enabled || __instance == null) return;
            foreach (GameItem allItem in __instance.GetAllItems())
            {
                if (allItem == null) continue;
                allItem.RemoveContrabandFeature();
                RemoveRestrictedFeaturesOn046D(allItem);
            }
        }

        private static void ClearRestrictedOnRevoke046D(GameItem __0)
        {
            if (!ModEntry.Enabled) return;
            RemoveRestrictedFeaturesOn046D(__0);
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

        private static bool IsDirectPremiumPack(GameItem item) =>
            IsNonEmptyContainerPack(item) || IsNonEmptySealedPack(item) ||
            (PackHeat.IsWorkshopNativePack(item) && item.FindAllChildItems().Count > 0);

        internal static bool QualifiesForPackingPremium(GameItem item)
        {
            if (!IsDirectPremiumPack(item)) return false;
            if (!Options.PackingPremiumRequiresFull) return true;
            var recipe = PackagingRecipe.FindByOutputId(item.identifier);
            var fill = PackagingApi.GetFill(item);
            return recipe != null && fill.HasValue && fill.Value.Capacity > 0 &&
                recipe.FillAt(fill.Value.Used, fill.Value.Capacity) >= PackFill.Ready;
        }

        private static bool IsPremiumContainerPack(GameItem item) =>
            item != null && (PackItemUse.TryGetContents(item, out _) || PackHeat.IsWorkshopNativePack(item));

        private static bool IsInsideQualifyingContainerPack(GameItem item, GameItem stopAt)
        {
            if (item == null) return false;
            GameItem parent = item.parentInventory?.GetParentItem();
            int guard = 0;
            while (parent != null && !ReferenceEquals(parent, stopAt) && guard++ < 16)
            {
                if (IsPremiumContainerPack(parent) && QualifiesForPackingPremium(parent)) return true;
                parent = parent.parentInventory?.GetParentItem();
            }
            return false;
        }

        internal static bool IsPackingPremiumActive(GameItem rootItem)
        {
            if (!ModEntry.Enabled || !Options.PackingPremium || rootItem == null ||
                !PlayerStore.HasInstance || !rootItem.IsRootedInBackInv() ||
                !GeneralHelper.IsItemEffectivelyOwned(rootItem)) return false;
            var client = PlayerStore.Instance.currentClientInstance?.GetClientBlueprint();
            return client != null && (client.clientIntent == StoreClient.ClientIntent.BUY ||
                                      client.clientIntent == StoreClient.ClientIntent.SELLNBUY);
        }

        internal static int ApplyPackingPremiumToSoldValue(int soldValue) =>
            soldValue > 0 ? (int)GameItem.CheckValueSafe(soldValue + (long)Math.Round(soldValue / 20.0)) : soldValue;

        internal static void RecordNestedPremiumChild(GameItem parent, GameItem child, bool isSealed, long value)
        {
            var scope = activeNestedPremium;
            if (scope == null || !ReferenceEquals(parent, scope.Parent) || value <= 0L) return;
            if ((isSealed && QualifiesForPackingPremium(child)) || IsInsideQualifyingContainerPack(child, parent))
                scope.Subtotal += value;
        }

        private static void BeginPackingPremiumScope(GameItem __instance, out NestedPremiumScope __state)
        {
            __state = null;
            if (!ModEntry.Enabled || __instance == null ||
                __instance.contentWindow == null || IsDirectPremiumPack(__instance) ||
                !IsPackingPremiumActive(__instance)) return;
            var scope = new NestedPremiumScope
            {
                Parent = __instance,
                Subtotal = 0L,
                Previous = activeNestedPremium
            };
            activeNestedPremium = scope;
            __state = scope;
        }

        private static void AddPackingPremium(GameItem __instance, ref long __result, NestedPremiumScope __state)
        {
            if (!ModEntry.Enabled || __result <= 0L || __instance == null) return;
            if (__state != null)
            {
                long subtotal = __state.Subtotal;
                if (subtotal <= 0L) return;
                if (!SealedPacks.HasNativeDealFactor)
                    subtotal = (long)Math.Round(subtotal * ComputeFinalFactor(__instance));
                if (subtotal > __result) subtotal = __result;
                if (subtotal > 0L)
                    __result += (long)Math.Round(subtotal / 20.0);
                return;
            }
            if (!IsPackingPremiumActive(__instance)) return;
            if (QualifiesForPackingPremium(__instance))
                __result += (long)Math.Round(__result / 20.0);
            else if (LargeWaterFilter.TryGetCounterBonus(__instance, out int lasts, out int made))
                __result = (long)Math.Round(__result * (double)lasts / made, MidpointRounding.AwayFromZero);
        }

        // What the premium adds for a counter customer, said under the item's estimate, which leaves it
        // out: the estimate is read by much besides the counter. Only while the setting is on.
        internal static void AddPremiumTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || !Options.PackingPremium || builder == null || item == null ||
                !GeneralHelper.IsItemEffectivelyOwned(item)) return;
            int lasts = 21, made = 20;
            if (!LargeWaterFilter.TryGetCounterBonus(item, out lasts, out made))
            {
                // A pack of real items is priced through all of them: left alone while the player has
                // asked for its estimate to be spared.
                bool sealedPack = IsNonEmptySealedPack(item);
                if (!sealedPack && (Options.OptimizeStorageTooltip || Options.OnDemandContainerEstimate))
                    return;
                if (!QualifiesForPackingPremium(item))
                    return;
                lasts = 21;
                made = 20;
            }
            long estimate = item.GetCurrentValue(useRetailMarkup: false, withChild: true, includeEvents: true, forceMarkup: false, 0L);
            long gain = (long)Math.Round(estimate * (double)(lasts - made) / made, MidpointRounding.AwayFromZero);
            if (gain > 0)
                builder.AddLine(Loc.Format("tooltip_packing_premium_gain", "因整包溢价，售价会增加 {0}",
                    "The counter premium adds {0} to the sell price", gain), ignoreEmpty: true, RenderHandler.ColorPalette.LightTurquoise);
        }

        private static void EndPackingPremiumScope(NestedPremiumScope __state)
        {
            if (__state != null && ReferenceEquals(activeNestedPremium, __state))
                activeNestedPremium = __state.Previous;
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

        private static bool ContainsNonEmptyContainerPack(GameItem outer)
        {
            if (outer?.contentWindow == null) return false;
            foreach (GameItem child in outer.FindAllChildItems())
                if (IsNonEmptyContainerPack(child)) return true;
            return false;
        }

        private static bool IsInsideContainerPack(GameItem item, GameItem ancestor)
        {
            if (item == null || ancestor == null) return false;
            GameItem parent = item.parentInventory?.GetParentItem();
            int guard = 0;
            while (parent != null && !ReferenceEquals(parent, ancestor) && guard++ < 16)
            {
                if (IsNonEmptyContainerPack(parent)) return true;
                parent = parent.parentInventory?.GetParentItem();
            }
            return false;
        }

        private static void BeginSoldPackContext(GameItem __0, StoreClient __1) =>
            BeginSoldPackContextInternal(__0, __1, isBarter: false);

        private static void BeginSoldPackContextInternal(GameItem outer, StoreClient client, bool isBarter)
        {
            if (!ModEntry.Enabled || outer == null) return;
            bool outerIsContainer = IsNonEmptyContainerPack(outer);
            bool outerIsSealed = !outerIsContainer && IsNonEmptySealedPack(outer);
            if (!outerIsContainer && !outerIsSealed && !ContainsNonEmptyContainerPack(outer)) return;

            bool isVending = client == null;
            double dealFactor = SealedPacks.HasNativeDealFactor
                ? SealedPacks.GetNativeDealFactor(outer)
                : ComputeFinalFactor(outer, skipEventFeatures: isVending);
            currentSoldContext = new SoldPackContext
            {
                OuterPack = outer,
                OuterIsContainerPack = outerIsContainer,
                ExtraMarketMod = outer.GetInheritableClientMarketMod(),
                FinalFactor = dealFactor,
                IsVending = isVending,
                IsBarter = isBarter,
                ApplyPackingPremium = !isVending && !isBarter && IsPackingPremiumActive(outer),
                OuterQualifiesForPremium = outerIsContainer && QualifiesForPackingPremium(outer),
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
                BeginSoldPackContextInternal(pack, client, isBarter: true);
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
            if (ctx != null && !ReferenceEquals(item, ctx.OuterPack) && IsDescendantOf(item, ctx.OuterPack) &&
                (ctx.OuterIsContainerPack || IsInsideContainerPack(item, ctx.OuterPack)))
            {
                if (SealedPacks.HasNativeDealFactor)
                {
                    effectiveValue = (int)SealedPacks.EvaluateLiveChildSoldValue(
                        item,
                        extraMarketMod: ctx.ExtraMarketMod,
                        inheritedDeal: ctx.FinalFactor,
                        includeEvents: !ctx.IsVending,
                        forceMarkup: ctx.IsVending);
                }
                else
                {
                    long preFinal = item.GetCurrentValue(
                        useRetailMarkup: true,
                        withChild: false,
                        includeEvents: !ctx.IsVending,
                        forceMarkup: ctx.IsVending,
                        extraMarketMod: ctx.ExtraMarketMod);
                    effectiveValue = (int)GameItem.CheckValueSafe((long)Math.Round(preFinal * ctx.FinalFactor));
                }
                if (ctx.ApplyPackingPremium &&
                    (ctx.OuterIsContainerPack ? ctx.OuterQualifiesForPremium : IsInsideQualifyingContainerPack(item, ctx.OuterPack)))
                    effectiveValue = ApplyPackingPremiumToSoldValue(effectiveValue);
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

        internal static float HeatToStolenRepBonus(int heat)
        {
            if (heat <= 0) return 1f;
            if (heat <= 25) return 1.5f;
            if (heat <= 50) return 2f;
            if (heat <= 75) return 2.5f;
            return 3f;
        }

        private static bool TryComputeWeightedBuyStolenRepBonus(GameItem pack, out float bonus)
        {
            bonus = 1f;
            return SealedPacks.IsSealedPack(pack) &&
                SealedPacks.TryComputeWeightedBuyStolenRepBonus(pack, out bonus);
        }

        private static void BeginBuyStolenPackRep(bool __4, GameItem __5)
        {
            if (!ModEntry.Enabled || __4 || __5 == null || StolenHelper.IsStolenItem(__5)) return;
            if (!TryComputeWeightedBuyStolenRepBonus(__5, out float bonus)) return;
            activeBuyRepPack = __5;
            activeBuyRepBonus = bonus;
        }

        private static void EndBuyStolenPackRep(GameItem __5)
        {
            if (activeBuyRepPack != null && ReferenceEquals(activeBuyRepPack, __5))
            {
                activeBuyRepPack = null;
                activeBuyRepBonus = 1f;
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
            __result = activeBuyRepBonus;
        }

        private static int[] AllocateWeightedShares(int totalPaid, long[] weights)
        {
            int count = weights.Length;
            var shares = new int[count];
            if (count == 0) return shares;
            int total = Math.Max(0, totalPaid);
            long weightSum = 0L;
            for (int i = 0; i < count; i++)
                if (weights[i] > 0L) weightSum += weights[i];
            if (weightSum <= 0L)
            {
                int baseShare = total / count;
                int remainder = total % count;
                for (int i = 0; i < count; i++)
                    shares[i] = Math.Max(1, baseShare + (i < remainder ? 1 : 0));
                return shares;
            }

            var fractions = new double[count];
            int assigned = 0;
            for (int i = 0; i < count; i++)
            {
                if (weights[i] <= 0L) continue;
                double exact = total * (weights[i] / (double)weightSum);
                int floor = (int)Math.Floor(exact);
                shares[i] = floor;
                fractions[i] = exact - floor;
                assigned += floor;
            }
            int leftover = total - assigned;
            while (leftover > 0)
            {
                int best = -1;
                double bestFrac = -1.0;
                for (int i = 0; i < count; i++)
                {
                    if (weights[i] <= 0L || fractions[i] <= bestFrac) continue;
                    bestFrac = fractions[i];
                    best = i;
                }
                if (best < 0) break;
                shares[best]++;
                fractions[best] = -1.0;
                leftover--;
            }
            for (int i = 0; i < count; i++)
                if (shares[i] < 1) shares[i] = 1;
            return shares;
        }

        private static bool ShouldUseRetailMarkupForTrack(GameItem pack, StoreClient client) =>
            pack.FindItemFeatureByID("retailMarkUp") != null ||
            (client != null && client.acceptRetailMarkup && Difficulty.Rules.retailMarkup > 0);

        private static void TrackPackedChemicalChildren(GameItem __0, StoreClient __1, int __2)
        {
            if (trackingPackChildren || !ModEntry.Enabled || __0 == null || __1 == null) return;

            if (SealedPacks.TryGetPayload(__0, out var payload))
            {
                int totalItems = payload.TotalItemCount();
                if (totalItems <= 0) return;
                bool hasChem = false;
                int activeGroups = 0;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                    activeGroups++;
                    if (entry.HasTag("CHEMICAL_INTENT_TAG")) hasChem = true;
                }
                if (!hasChem) return;

                int[] shares = null;
                if (activeGroups > 1)
                {
                    bool applyRetail = ShouldUseRetailMarkupForTrack(__0, __1);
                    long[] entryWeights = SealedPacks.ComputeEntryTrackWeights(__0, payload, applyRetail);
                    if (entryWeights != null)
                    {
                        var perItemWeights = new long[totalItems];
                        int cursor = 0;
                        for (int i = 0; i < payload.Entries.Count; i++)
                        {
                            var entry = payload.Entries[i];
                            if (entry.Quantity <= 0) continue;
                            long w = entryWeights[i];
                            for (int q = 0; q < entry.Quantity && cursor < perItemWeights.Length; q++)
                                perItemWeights[cursor++] = w;
                        }
                        shares = AllocateWeightedShares(__2, perItemWeights);
                    }
                }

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
                            int share = shares != null && index < shares.Length
                                ? shares[index]
                                : Math.Max(1, baseShare + (index < remainder ? 1 : 0));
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

        // What a permit type says about a fresh item of an ID. The game asks once for every active permit each
        // time a pack is made, and a sample gun builds its window, so one sample answers for all of them.
        private static readonly Dictionary<(string Id, string Type), bool> SamplePermits =
            new Dictionary<(string, string), bool>();

        private static bool IsSampleIdCoveredByPermit(string sampleId, string itemType)
        {
            if (string.IsNullOrEmpty(sampleId)) return false;
            if (SamplePermits.TryGetValue((sampleId, itemType), out bool covered)) return covered;
            GameItem sample = null;
            try
            {
                sample = DirectoryMaster.Create<GameItem>(sampleId);
                if (sample == null) return false;
                if (PlayerStore.HasInstance)
                    foreach (var permit in PlayerStore.Instance.ActivePermits)
                        SamplePermits[(sampleId, permit.Item1)] = PermitHelper.IsCoveredType(sample, permit.Item1);
                return SamplePermits[(sampleId, itemType)] = PermitHelper.IsCoveredType(sample, itemType);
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
            var rules = nativeFilter.GetInvocationList();
            // Another mod's rule can read anything, so its items are restored and asked.
            bool isGameRule = rules.Length == 1 && rules[0].Method.DeclaringType?.DeclaringType == typeof(ContainerHelper);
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
                        bool? stored = isGameRule ? MayStoreEntry(entry, allowedTags, allowedId) : null;
                        if (stored == false) return false;
                        if (stored == true) continue;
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

        // The game's rule (ContainerHelper.InitContainerItem) read from the record: every bay asks while a pack is
        // carried, and restoring a gun builds its window. Null when the record does not tell.
        private static bool? MayStoreEntry(SealedPacks.SealedEntry entry, List<string> allowedTags, List<string> allowedId)
        {
            if (!SealedPacks.IsLoaded(entry)) return false;
            if (!entry.FullTags || entry.HasTag("BACKPACK_TAG") || entry.HasTag("CONTAINER_TAG") ||
                entry.IsGameItemType("MACHINE")) return null;
            return allowedTags == null || allowedTags.Exists(entry.HasTag) ||
                (allowedId != null && allowedId.Contains(entry.Identifier));
        }

        private static void ForgetRefusal() => refusalItem = null;

        private static void RecordRefusal(StoreClient __instance, GameItem __0, bool __1, bool __result)
        {
            refusalClient = __instance;
            refusalItem = __0;
            refusalIgnoreContents = __1;
            refused = __result;
        }

        // The game answers no when nothing the customer asks for matches. A Workshop pack that passed its refusal
        // check (contents included) is bought. The checks of its contents run inside that refusal check, so the
        // last one recorded is this item's own.
        private static void AcceptCheckedWorkshopPack(StoreClient __instance, GameItem __0, bool __1, bool __runOriginal,
            ref bool __result)
        {
            bool passed = ReferenceEquals(refusalItem, __0) && ReferenceEquals(refusalClient, __instance) &&
                refusalIgnoreContents == __1 && !refused;
            refusalItem = null;
            if (__result || !__runOriginal || !passed || !ModEntry.Enabled || __1 ||
                !GeneralHelper.IsItemOwned(__0) || LockHelper.IsCurrentlyLocked(__0)) return;
            // This customer's no to contraband comes before the end of the game's checks.
            if (__instance.clientBuyingTagList.Contains("ALL_TYPE_EXCEPT_CONTRABAND") && __0.IsTag("CONTRABAND")) return;

            if (PackItemUse.TryGetContents(__0, out var contents))
                __result = __0.contentWindow != null && !__0.IsTag("ADV_GUN_TAG") && contents.childItems.Count > 0;
            else
                __result = SealedPacks.TryGetPayload(__0, out var payload) && payload.TotalItemCount() > 0;
        }

        private static void RecognizeIceCreamPack(GameItem __0, ref bool __result)
        {
            if (__0.identifier == IceCreamPackId || __0.identifier == SealedIceCreamPackId)
                __result = true;
        }

        // The fridge knows a spirit by its id, as it knows ice cream: a crate of them goes in as a bottle does,
        // chilled in the one zone and ice cold in the other. Only the sealed crate: in a container of bottles the
        // game would chill the container and leave the bottles.
        private static void RecognizeSpiritPack(GameItem __0, ref bool __result)
        {
            if (__0.identifier == SealedSpiritPackId) __result = true;
        }
    }
}
