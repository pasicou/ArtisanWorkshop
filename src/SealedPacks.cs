using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        internal const string PayloadTag = ModEntry.Id + "_sealed_payload";
        private const string ItemCountTag = ModEntry.Id + "_sealed_count";
        // On a pack the machine would ship (PackFill.Ready or Full) and on every product that consumes its
        // inputs (their factories set it), for hopper filters that read tags.
        internal const string FullTag = ModEntry.Id + "_pack_full";
        // How many of its recipe's boxes a pack holds (PackPages). Written once, by the machine, and
        // only above one: a pack without it holds what its recipe says now.
        private const string PagesTag = ModEntry.Id + "_capacity_multiplier";
        internal const string SealedSuffix = "_sealed";
        private const string BoughtPriceTag = "BOUGHT_PRICE_TAG";
        private const string PatchId = ModEntry.Id + ".sealed_packs";
        private const string NestedValuePatchId = ModEntry.Id + ".sealed_nested_value";
        private static bool nestedValueInstalled;

        private static readonly HashSet<string> TransientTagExclusions = new HashSet<string>(StringComparer.Ordinal)
        {
            "IS_OWNED_TAG",
            "ALREADY_CONFRONTED_TAG",
            "JUST_SOLD_TAG"
        };

        // The fridge's marks of the night, in the order of the bits of ColdFlags. A record holds them there and
        // nowhere else: the fridge and the night change that field without building the item, and a copy of the
        // tags in the record's tag list said something else from then on.
        private static readonly string[] ColdMarkTags =
        {
            "CHILLED_KEPT_COLD_TAG", "FROZEN_KEPT_FROZEN_TAG", "ICE_COLD_KEPT_TAG"
        };

        internal static bool IsColdMarkTag(string key) => Array.IndexOf(ColdMarkTags, key) >= 0;

        private static long lastRevision;
        private static readonly ConditionalWeakTable<GameItem, CachedPayload> PayloadCache =
            new ConditionalWeakTable<GameItem, CachedPayload>();
        private static readonly ConditionalWeakTable<GameItem, BuyingState> BuyingStates =
            new ConditionalWeakTable<GameItem, BuyingState>();
        private static ConditionalWeakTable<GameItem, object> contrabandMarkupPacks =
            new ConditionalWeakTable<GameItem, object>();
        private static ConditionalWeakTable<GameItem, object> restrictedMarkupPacks =
            new ConditionalWeakTable<GameItem, object>();
        private static Func<GameItem, double> nativeDealFactor;
        private static Func<GameItem, int> nativeContainerSalePrice;
        private static Func<ItemFeature, bool> nativeIsShellWear;
        private static Func<StoreEventManager, IReadOnlyList<StoreEvent>> nativePricingEvents;
        private static bool hasNativeRestrictedCleanup;
        internal static bool HasNativeDealFactor => nativeDealFactor != null;
        internal static bool HasNativeRestrictedCleanup => hasNativeRestrictedCleanup;
        internal static double GetNativeDealFactor(GameItem item) =>
            item != null && nativeDealFactor != null ? nativeDealFactor(item) : 1.0;
        private static readonly Dictionary<string, FactoryBaseline> Baselines =
            new Dictionary<string, FactoryBaseline>(StringComparer.Ordinal);

        private static Harmony harmony;
        internal static bool IsReady => ModEntry.Enabled && harmony != null;
        private static bool unpacking;
        [ThreadStatic] private static bool inFormalInspection;
        [ThreadStatic] private static int pendingInspectionExtraRepLoss;

        internal static bool IsUnpacking => unpacking;

        internal sealed class BuyingState
        {
            internal bool StolenDiscountActive;
        }

        private sealed class CachedPayload
        {
            internal string Raw;
            internal SealedPayload Payload;
        }

        private sealed class FactoryBaseline
        {
            internal string Name;
            internal string ShortDescription;
            internal string FlavorText;
            internal string SpriteAtlasPath;
            internal string SpritePath;
            internal GridShape Shape;
            internal Dictionary<string, SealedTag> Tags;
            internal BuyerFactorySnapshot BuyerSnapshot;
            internal string[] SampleItemTypes;
            internal string SampleManufacturer;
            internal int SampleContrabandLevel;
            internal bool SampleBlendable;
        }

        internal sealed partial class SealedPayload
        {
            private IReadOnlyList<SealedEntry> tooltipEntries;

            internal IReadOnlyList<SealedEntry> GetTooltipEntries()
            {
                if (tooltipEntries != null) return tooltipEntries;
                if (entries.Count < 2 || !entries.Exists(entry => entry.HasBoughtPriceTag()))
                    return tooltipEntries = entries;

                var grouped = new SealedPayload();
                var merge = new SealedEntryMerge(grouped, compareDescendantValues: false);
                foreach (var entry in entries)
                    merge.Add(entry.CopyForTooltip());
                return tooltipEntries = grouped.Entries;
            }

            // What is worked out from the entries goes with every write of the record.
            internal void ForgetDerived()
            {
                tooltipEntries = null;
                foreach (SealedEntry entry in entries) entry.ForgetContainerSale();
            }
        }

        internal sealed partial class SealedEntry
        {
            internal bool HasBoughtPriceTag() => Tags?.Exists(tag => tag.Key == BoughtPriceTag) == true;

            internal SealedEntry CopyForTooltip()
            {
                var entry = (SealedEntry)MemberwiseClone();
                if (HasBoughtPriceTag())
                {
                    entry.Tags = Tags.FindAll(tag => tag.Key != BoughtPriceTag);
                    if (entry.Tags.Count == 0) entry.Tags = null;
                }
                return entry;
            }

            internal bool HasTag(string tag)
            {
                if (string.IsNullOrEmpty(tag)) return false;
                if (tag == "STOLEN_TAG") return StolenHeat > 0;
                if (tag == "CONTRABAND_ITEM_TAG" || tag == "CONTRABAND") return ContrabandLevel > 0;
                if (tag == "CHILLED_KEPT_COLD_TAG") return (ColdFlags & 1) != 0;
                if (tag == "FROZEN_KEPT_FROZEN_TAG") return (ColdFlags & 2) != 0;
                if (tag == "ICE_COLD_KEPT_TAG") return (ColdFlags & 4) != 0;
                if (ItemTypes != null && ItemTypes.Contains(tag)) return true;
                if (Tags != null)
                {
                    foreach (var t in Tags)
                        if (t.Key == tag) return t.Enabled;
                }
                if (FullTags) return false;
                var baseline = GetBaseline(Identifier);
                if (baseline?.Tags != null && baseline.Tags.TryGetValue(tag, out var baseTag))
                    return baseTag.Enabled;
                return false;
            }

            internal string GetTagString(string tag)
            {
                if (Tags != null)
                {
                    foreach (var t in Tags)
                        if (t.Key == tag) return t.StringValue ?? "";
                }
                if (FullTags) return "";
                var baseline = GetBaseline(Identifier);
                if (baseline?.Tags != null && baseline.Tags.TryGetValue(tag, out var baseTag))
                    return baseTag.StringValue ?? "";
                return "";
            }

            internal bool IsGameItemType(string type) => ItemTypes != null && ItemTypes.Contains(type);

            internal bool IsChillable() =>
                IsGameItemType("BREVAGE") || IsGameItemType("WATER_RATION") || Identifier == "bottled_water_premium";

            internal bool IsFreezable() => Identifier == "beis_icecream";

            internal bool IsSpirit() => Identifier == "nudka";

            internal SealedFeature FindFeatureById(string id)
            {
                if (Features == null) return null;
                foreach (var f in Features)
                    if (f.Id == id) return f;
                return null;
            }

            internal SealedFeature FindFeatureByCategory(string category)
            {
                if (Features == null) return null;
                foreach (var f in Features)
                    if (f.Category == category) return f;
                return null;
            }

            internal void RemoveFeatureById(string id)
            {
                if (Features == null) return;
                Features.RemoveAll(f => f.Id == id);
            }
        }

        internal sealed partial class SealedFeature
        {
            internal int GetCurrentMod()
            {
                if (!UseCondition)
                {
                    if (Exposed) return ValueModifier;
                    return UsePreExposeValue ? PreExposeValueModifier : 0;
                }
                return Exposed ? RealConditionMod : FakeConditionMod;
            }

            internal ItemFeature.ValueStage EffectiveStage()
            {
                var stage = (ItemFeature.ValueStage)ValueStage;
                if (stage == ItemFeature.ValueStage.Innate && (ItemFeature.FeatureType)FeatureType == ItemFeature.FeatureType.Event)
                    return ItemFeature.ValueStage.Market;
                return stage;
            }

            internal bool IsMatchEffective()
            {
                if (UseCondition)
                    return string.Equals(RealConditionId, FakeConditionId, StringComparison.Ordinal);
                return FeatureMatch;
            }

            internal bool IsRealCheaperEffective()
            {
                if (UseCondition)
                {
                    if (FakeConditionMod == 0 && RealConditionMod == 0)
                        return FakeConditionCompare > RealConditionCompare;
                    return FakeConditionMod > RealConditionMod;
                }
                if (UsePreExposeValue)
                    return PreExposeValueModifier <= ValueModifier;
                return ValueModifier > 0;
            }
        }

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                BindPricingMethods();
                patches.Patch(
                    AccessTools.Method(typeof(GunModHelper), nameof(GunModHelper.PlayEffect), new[] { typeof(string) }),
                    prefix: Hook(nameof(IsNotRestoring)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.GetItemMiscValue),
                        new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(bool) }),
                    postfix: Hook(nameof(AddSealedOwnValue)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.GetRefreshedValue), Type.EmptyTypes),
                    postfix: Hook(nameof(AddSealedRefreshedValue)));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.ApplyContrabandFeatureToChildren), Type.EmptyTypes),
                    postfix: Hook(nameof(ApplyContrabandMarkupToSealedContents)));
                var clearContrabandMarkup = Hook(nameof(ClearContrabandMarkupFromSealedContents));
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.RemoveContrabandFeature), Type.EmptyTypes),
                    postfix: clearContrabandMarkup);
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.RemoveContrabandFeatureFromChildren), Type.EmptyTypes),
                    postfix: clearContrabandMarkup);
                patches.Patch(
                    AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.ApplyRestrictedFeature),
                        new[] { typeof(GameItem) }), postfix: Hook(nameof(ApplyRestrictedMarkupToSealedContents)));
                var removeRestricted = AccessTools.Method(typeof(GameItem), "RemoveRestrictedFeature", Type.EmptyTypes);
                var removeRestrictedChildren = AccessTools.Method(typeof(GameItem), "RemoveRestrictedFeatureFromChildren", Type.EmptyTypes);
                hasNativeRestrictedCleanup = removeRestricted != null;
                if (removeRestricted != null)
                {
                    var clearRestrictedMarkup = Hook(nameof(ClearRestrictedMarkupFromSealedContents));
                    patches.Patch(removeRestricted, postfix: clearRestrictedMarkup);
                    if (removeRestrictedChildren != null)
                        patches.Patch(removeRestrictedChildren, postfix: clearRestrictedMarkup);
                }
                patches.Patch(
                    AccessTools.Method(typeof(StoreClient), nameof(StoreClient.IsClientRefusingItem),
                        new[] { typeof(GameItem), typeof(bool) }),
                    postfix: Hook(nameof(CheckSealedClientRefusal)));
                patches.Patch(
                    AccessTools.Method(typeof(StoreClient), nameof(StoreClient.CanClientExposeAnyFeatureDeep),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(CheckSealedClientCanExpose)));
                patches.Patch(
                    AccessTools.Method(typeof(StoreClient), nameof(StoreClient.InspectItemDeep),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(InspectSealedPackDeep)));
                patches.Patch(
                    AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.PlacedItemForSelling),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(InspectSealedPackOnPlace)));
                patches.Patch(
                    AccessTools.Method(typeof(PlayerStore), nameof(PlayerStore.PerformOnSoldCheck),
                        new[] { typeof(GameItem), typeof(StoreClient) }),
                    postfix: Hook(nameof(CheckSealedSold)));
                patches.Patch(
                    AccessTools.Method(typeof(SoldItem), nameof(SoldItem.MarkStolenOrContrabandSale),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(MarkSealedStolenOrContrabandSale)));
                patches.Patch(
                    AccessTools.Method(typeof(StolenHelper), nameof(StolenHelper.UpdateStolenItem),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(CoolSealedStolenHeat)));
                patches.Patch(
                    AccessTools.Method(typeof(StolenHelper), nameof(StolenHelper.GetFoundChance),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(GetSealedInspectionHeat)));
                patches.Patch(
                    AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.StartInspection),
                        new[] { typeof(int), typeof(bool) }),
                    prefix: Hook(nameof(BeginFormalInspection)),
                    finalizer: Hook(nameof(EndFormalInspection)));
                patches.Patch(
                    AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.InspectItem),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(InspectSealedPack)));
                patches.Patch(
                    AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.IsFlaggableItem),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(FlagSealedStolenPack)));
                patches.Patch(
                    AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.GetHighestContrabandLevel),
                        new[] { typeof(List<GameItem>) }),
                    postfix: Hook(nameof(IncludeSealedStolenInInspectionLevel)));
                patches.Patch(
                    AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.GetFineAmount),
                        new[] { typeof(List<GameItem>) }),
                    postfix: Hook(nameof(AddSealedInspectionFine)));
                patches.Patch(
                    AccessTools.Method(typeof(ContrabandHelper), nameof(ContrabandHelper.GetAllContrabandItemValue),
                        new[] { typeof(GameItem), typeof(bool), typeof(List<GameItem>) }),
                    postfix: Hook(nameof(AddSealedShipContrabandValue)));
                patches.Patch(
                    AccessTools.Method(typeof(StoreReputation), nameof(StoreReputation.ModSecReputation),
                        new[] { typeof(int) }),
                    prefix: Hook(nameof(ApplySealedInspectionRepDelta)));
                patches.Patch(
                    AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.ChillItem),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(ChillSealedPack)));
                patches.Patch(
                    AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.FreezeItem),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(FreezeSealedPack)));
                patches.Patch(
                    AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.IceColdItem),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(IceColdSealedPack)));
                patches.Patch(
                    AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.ClearColdMarkers), Type.EmptyTypes),
                    postfix: Hook(nameof(ClearSealedColdMarkers)));
                patches.Patch(
                    AccessTools.Method(typeof(MachineFridge), nameof(MachineFridge.HandleColdFeatureExpiry), Type.EmptyTypes),
                    postfix: Hook(nameof(ExpireSealedColdFeatures)));
                patches.Patch(
                    AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.GrantedFromPermit),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(SyncSealedPermits)));
                patches.Patch(
                    AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.OnPermitGranted),
                        new[] { typeof(int), typeof(string) }),
                    postfix: Hook(nameof(SyncSealedPermitsByType)));
                patches.Patch(
                    AccessTools.Method(typeof(PermitHelper), nameof(PermitHelper.OnPermitRevoked),
                        new[] { typeof(int), typeof(string) }),
                    postfix: Hook(nameof(RevokeSealedPermitsByType)));
                patches.Patch(
                    AccessTools.Method(typeof(VendingMachineHelper), nameof(VendingMachineHelper.IsMislabelled),
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(CheckSealedVendingMislabel)));
                patches.Patch(
                    AccessTools.Method(typeof(VendingMachineHelper), "IsDangerousMislabel",
                        new[] { typeof(GameItem) }),
                    postfix: Hook(nameof(CheckSealedDangerousMislabel)));
                harmony = patches;
                ClearPatchCheckCache();
                InvalidateBuyerCache();
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            DropPackViews();
            var patches = harmony;
            harmony = null;
            patches?.UnpatchAll(PatchId);
            ClearPatchCheckCache();
            InvalidateBuyerCache();
            Baselines.Clear();
            contrabandMarkupPacks = new ConditionalWeakTable<GameItem, object>();
            restrictedMarkupPacks = new ConditionalWeakTable<GameItem, object>();
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(SealedPacks), name);

        internal static void InitSealedItem(GameItem pack, PackagingRecipe recipe)
        {
            pack.activateDefault = false;
            pack.mayActivateSlotItemFunc = (item, _, __) => TryGetUnpackablePayload(item, out SealedPayload ignored);
            pack.canActivateSlotItemFunc = (item, _, __) => TryGetUnpackablePayload(item, out SealedPayload ignored);
            pack.onActivateSlotItemFunc = (item, _, __) => TakeOneFromPack(item);
            if (recipe.HoldsBottles)
                pack.onCycleEndSlotItemFunc = (item, _, __) => LetWineAge(item);
            // The save keeps the picture and the tag; a pack saved before they existed gets them here.
            pack.onLoaded += FollowFillOnLoad;
        }

        internal static int Pages(GameItem pack) => Math.Max(1, pack.ReadTagInt(PagesTag));

        // What the pack holds: items for a count recipe, cells for a grid recipe.
        internal static int Capacity(GameItem pack, PackagingRecipe recipe) => recipe.SealedCapacity * Pages(pack);

        internal static void SetPages(GameItem pack, int pages)
        {
            if (pages <= 1) return;
            pack.ModifyTag(PagesTag, tag => tag.Enable().SetInt(pages), skipValidate: true);
            pack.SyncModifiedState();
        }

        private static void FollowFillOnLoad(GameItem pack)
        {
            if (!TryGetPayload(pack, out var payload)) return;
            FollowFill(pack, payload);
            pack.SyncModifiedState();
        }

        // The pack's picture and full tag follow how full its record is. A record too old to say leaves both.
        private static void FollowFill(GameItem pack, SealedPayload payload)
        {
            var recipe = PackagingRecipe.FindByOutputId(pack.identifier);
            if (recipe == null || !TryGetCapacityUsed(recipe, payload, out int used, allowFactory: false)) return;
            // The same size as the full picture (checked by the build), so the pack keeps its shape.
            string picture = recipe.PictureAt(used, Capacity(pack, recipe));
            if (picture != null && picture != pack.spritePath) pack.SetSprite(ModEntry.Id, picture);
            if (recipe.FillAt(used, Capacity(pack, recipe)) >= PackFill.Ready) pack.EnableTag(FullTag, skipValidate: true);
            else pack.DisableTag(FullTag, skipValidate: true);
        }

        internal static bool IsRegisteredSealedId(string id) =>
            id != null && id.EndsWith(SealedSuffix, StringComparison.Ordinal) &&
            PackagingRecipe.FindByOutputId(id)?.SealedOutputId == id;

        internal static bool IsSealedPack(GameItem item) =>
            item != null && item.identifier != null &&
            item.identifier.EndsWith(SealedSuffix, StringComparison.Ordinal) &&
            item.IsTag(PayloadTag);

        internal static bool ContainsUnavailableSealedPack(GameItem item)
        {
            if (!ModEntry.Enabled || IsReady || item == null) return false;
            if (IsSealedPack(item)) return true;
            return item.FindAllChildItems().Any(IsSealedPack);
        }

        private static string ReadRecord(GameItem pack) =>
            pack.IsTag(PayloadTag) ? pack.GetTagReadonly(PayloadTag).GetString() : null;

        internal static bool TryGetPayload(GameItem item, out SealedPayload payload)
        {
            payload = null;
            if (item == null) return false;
            string raw = ReadRecord(item);
            if (string.IsNullOrEmpty(raw)) return false;

            if (PayloadCache.TryGetValue(item, out var cached) && string.Equals(cached.Raw, raw, StringComparison.Ordinal))
            {
                payload = cached.Payload;
                return payload != null;
            }

            try
            {
                var decoded = DecodePayload(raw);
                if (decoded == null || decoded.Version < 1 || decoded.Version > CurrentVersion) return false;
                if (cached == null)
                {
                    cached = new CachedPayload();
                    PayloadCache.Add(item, cached);
                }
                decoded.Revision = ++lastRevision;
                cached.Raw = raw;
                cached.Payload = payload = decoded;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Failed to parse sealed pack payload: " + error.Message);
                return false;
            }
        }

        internal static bool TryGetItemCount(GameItem pack, out int count)
        {
            count = 0;
            if (!IsSealedPack(pack)) return false;
            if (pack.IsTag(ItemCountTag))
            {
                count = pack.GetTagReadonly(ItemCountTag).GetInt();
                return count >= 0;
            }
            if (!TryGetPayload(pack, out var payload)) return false;
            count = payload.TotalItemCount();
            return true;
        }

        internal static void ForgetCachedPayload(GameItem pack) => PayloadCache.Remove(pack);

        // Changes a pack's record entry by entry: change says whether it changed the entry, and
        // a changed record is then written. Returns whether it was.
        internal static bool EditEntries(GameItem pack, Func<SealedEntry, bool> change)
        {
            if (!TryGetPayload(pack, out var payload)) return false;
            bool changed = false;
            try
            {
                foreach (SealedEntry entry in payload.Entries)
                    if (entry.Quantity > 0) changed |= change(entry);
            }
            catch
            {
                // The decoded record may be half changed. The stored one is read again.
                PayloadCache.Remove(pack);
                throw;
            }
            if (changed) WritePayload(pack, payload);
            return changed;
        }

        internal static void WritePayload(GameItem pack, SealedPayload payload, bool recordOnly = false)
        {
            if (pack == null || payload == null) return;
            WriteRecord(pack, payload, EncodeForWriting(payload), recordOnly);
        }

        // Writes the record unless the pack already holds the same one. False when it does.
        internal static bool WritePayloadIfChanged(GameItem pack, SealedPayload payload)
        {
            string raw = EncodeForWriting(payload);
            if (string.Equals(ReadRecord(pack), raw, StringComparison.Ordinal)) return false;
            WriteRecord(pack, payload, raw, recordOnly: false);
            return true;
        }

        private static string EncodeForWriting(SealedPayload payload)
        {
            payload.ForgetDerived();
            Normalize(payload);
            payload.Version = CurrentVersion;
            return EncodePayload(payload);
        }

        private static void WriteRecord(GameItem pack, SealedPayload payload, string raw, bool recordOnly)
        {
            FollowLayout(pack, payload);
            // Before the tags below, which follow the entries.
            if (!SaveManager.IsDecoding)
                PackagingRecipe.FollowSealedCount(pack,
                    TryGetItemCount(pack, out int before) && before == 0, payload.TotalItemCount());
            bool blendable = false;
            bool unknownBlendable = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.Descendants != null) continue;
                if (MachinePackInput.TryGetStoredTag(entry, ChemicalHelper.BLENDABLE_TAG, out var tag))
                    blendable |= tag?.Enabled == true;
                else if (recordOnly)
                    unknownBlendable = true;
                else
                    blendable |= entry.HasTag(ChemicalHelper.BLENDABLE_TAG);
                if (blendable) break;
            }
            if (!blendable && unknownBlendable) blendable = pack.IsTag(ChemicalHelper.BLENDABLE_TAG);
            pack.ModifyTag(PayloadTag, tag => tag.Enable().SetString(raw), skipValidate: true);
            pack.ModifyTag(ItemCountTag, tag => tag.Enable().SetInt(payload.TotalItemCount()), skipValidate: true);
            if (blendable) pack.EnableTag(ChemicalHelper.BLENDABLE_TAG, skipValidate: true);
            else pack.DisableTag(ChemicalHelper.BLENDABLE_TAG, skipValidate: true);
            if (!SaveManager.IsDecoding && payload.TotalItemCount() > 0)
                PackagingRecipe.FollowSealedContents(pack, payload);
            FollowFill(pack, payload);
            pack.SyncModifiedState();
            if (!PayloadCache.TryGetValue(pack, out var cached))
            {
                cached = new CachedPayload();
                PayloadCache.Add(pack, cached);
            }
            // The same record again keeps its number, so what was worked out from it stays good.
            payload.Revision = cached.Payload != null && string.Equals(cached.Raw, raw, StringComparison.Ordinal)
                ? cached.Payload.Revision : ++lastRevision;
            cached.Raw = raw;
            cached.Payload = payload;
            if (!SaveManager.IsDecoding && pack.parentInventory != null)
                pack.Validate();
        }

        internal static void SetBuyingStolenDiscount(GameItem pack, bool active)
        {
            if (pack == null) return;
            if (!active)
            {
                BuyingStates.Remove(pack);
                return;
            }
            if (!BuyingStates.TryGetValue(pack, out var state))
            {
                state = new BuyingState();
                BuyingStates.Add(pack, state);
            }
            state.StolenDiscountActive = true;
        }

        internal static bool IsBuyingStolenDiscountActive(GameItem pack) =>
            pack != null && BuyingStates.TryGetValue(pack, out var state) && state.StolenDiscountActive;

        internal static int GetMaxStolenHeat(GameItem pack)
        {
            if (!TryGetPayload(pack, out var payload)) return -1;
            int highest = -1;
            foreach (var entry in WithContents(payload))
                if (entry.StolenHeat > highest) highest = entry.StolenHeat;
            return highest > 0 ? highest : -1;
        }

        internal static int GetMaxContrabandLevel(GameItem pack)
        {
            if (!TryGetPayload(pack, out var payload)) return 0;
            int highest = 0;
            foreach (var entry in WithContents(payload))
                if (entry.ContrabandLevel > highest) highest = entry.ContrabandLevel;
            return highest;
        }

        // Every packed item and what lies inside it (illegal yeast in a wine bottle), as an inspection finds them.
        private static IEnumerable<SealedEntry> WithContents(SealedPayload payload)
        {
            foreach (var entry in payload.Entries)
                if (entry.Quantity > 0)
                    foreach (var item in WithContents(entry)) yield return item;
        }

        private static IEnumerable<SealedEntry> WithContents(SealedEntry entry)
        {
            yield return entry;
            if (entry.Descendants == null) yield break;
            IReadOnlyList<SealedChild> children;
            try { children = ReadDescendants(entry); }
            // A record that cannot be read stays packed (RestoreOrKeep).
            catch (Exception) { yield break; }
            foreach (SealedChild child in children) yield return child.Entry;
        }

        internal static void GetStolenSummaryCounts(GameItem pack, out int stolenCount, out int totalCount, out int maxHeat)
        {
            stolenCount = 0;
            totalCount = 0;
            maxHeat = 0;
            if (!TryGetPayload(pack, out var payload)) return;
            totalCount = payload.TotalItemCount();
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                if (entry.StolenHeat > 0)
                {
                    stolenCount += entry.Quantity;
                    if (entry.StolenHeat > maxHeat) maxHeat = entry.StolenHeat;
                }
            }
        }

        // kept: records of units that could not be restored, written back as they are.
        internal static SealedPayload BuildPayloadFromItems(IEnumerable<GameItem> items,
            IEnumerable<SealedEntry> kept = null)
        {
            var payload = new SealedPayload();
            var merge = new SealedEntryMerge(payload);
            foreach (GameItem item in items)
            {
                if (item == null) continue;
                merge.Add(CaptureEntry(item, 1));
            }
            if (kept == null) return payload;
            var units = new Dictionary<SealedEntry, int>();
            var order = new List<SealedEntry>();
            foreach (SealedEntry entry in kept)
            {
                if (units.TryGetValue(entry, out int count)) units[entry] = count + 1;
                else
                {
                    units.Add(entry, 1);
                    order.Add(entry);
                }
            }
            foreach (SealedEntry entry in order) payload.AddEntry(entry.Copy(units[entry]));
            return payload;
        }

        internal static SealedEntry CaptureEntry(GameItem item, int quantity)
        {
            var entry = CaptureItem(item, quantity, preservePosition: false);
            entry.Descendants = CaptureDescendants(item);
            entry.OccupiedCells = item.modifiedShape == null ? 0 : GridPacking.GetArea(item.modifiedShape);
            return entry;
        }

        private static SealedEntry CaptureItem(GameItem item, int quantity, bool preservePosition)
        {
            if (!DirectoryMaster.Has<GameItem>(item.identifier))
                throw new InvalidOperationException("Sealed item has no ordinary item factory: " + item.identifier);
            var baseline = GetAuditedBuyerFactory(item.identifier) != null ? GetBaseline(item.identifier) : null;
            if (baseline?.BuyerSnapshot == null) baseline = null;
            var entry = new SealedEntry
            {
                Quantity = quantity,
                ExactState = true,
                FullTags = true,
                ItemClass = item.GetType() == typeof(GameItemElement) ? null : item.GetType().FullName,
                Identifier = item.identifier,
                UnitCount = item.unitCount,
                UnitValue = item.unitValue,
                UnitBaseValue = item.unitBaseValue,
                LateUnitValue = item.lateUnitValue,
                BackupUnitValue = item.backupUnitValue,
                ComplexValue = item.GetComplexeItemValue(),
                ContainerPrice = WaterHelper.GetContainerPrice(item),
                DisplayName = item.GetDisplayName(),
                StolenHeat = StolenHelper.IsStolenItem(item) ? StolenHelper.GetFoundChance(item) : 0,
                ContrabandLevel = ContrabandHelper.IsContraband(item) ? ContrabandHelper.GetContrabandLevel(item) : 0,
                ColdFlags =
                    (item.IsTag("CHILLED_KEPT_COLD_TAG") ? 1 : 0) |
                    (item.IsTag("FROZEN_KEPT_FROZEN_TAG") ? 2 : 0) |
                    (item.IsTag("ICE_COLD_KEPT_TAG") ? 4 : 0)
            };

            if (baseline == null || item.name != baseline.Name)
            {
                entry.LabelOverrides |= 1;
                entry.Name = item.name;
            }
            if (baseline == null || item.shortDescription != baseline.ShortDescription)
            {
                entry.LabelOverrides |= 2;
                entry.ShortDescription = item.shortDescription;
            }
            if (baseline == null || item.flavorText != baseline.FlavorText)
            {
                entry.LabelOverrides |= 4;
                entry.FlavorText = item.flavorText;
            }
            if (!preservePosition || baseline == null ||
                item.spriteAtlasPath != baseline.SpriteAtlasPath || item.spritePath != baseline.SpritePath)
            {
                entry.SpriteAtlasPath = item.spriteAtlasPath;
                entry.SpritePath = item.spritePath;
            }

            // Native default shapes can differ between game branches.
            if (item.shape != null)
                entry.Shape = CaptureShape(item.shape, preservePosition: true);
            // How a packed item is turned is not recorded (Normalize).
            if (item.modifiedShape != null &&
                (preservePosition || item.shape == null || !GridPacking.SameFootprint(item.modifiedShape, item.shape)))
            {
                entry.ModifiedShape = CaptureShape(item.modifiedShape, preservePosition);
                entry.ModifiedXOrigin = item.modifiedXOrigin;
                entry.ModifiedYOrigin = item.modifiedYOrigin;
            }
            if (item.itemTypes != null)
                entry.ItemTypes = new List<string>(item.itemTypes);

            entry.Tags = CaptureTags(item);

            entry.MachineTags = CaptureMachineTags(item, out entry.MachineTagCoverage);

            // Capture persistent features (excluding transient buying/selling/event/temporary features).
            if (item.itemFeatures != null && item.itemFeatures.Count > 0)
            {
                var features = new List<SealedFeature>();
                foreach (ItemFeature f in item.itemFeatures)
                {
                    if (f == null || IsTransientFeature(f)) continue;
                    features.Add(CaptureFeature(f));
                }
                if (features.Count > 0) entry.Features = features;
            }

            return entry;
        }

        // Every saved tag, as the game saves the item (sorted, so equal items give equal
        // records). Not only what differs from a factory sample: a factory can roll a tag at
        // random, a berry's quality for one, so its sample says nothing about this item.
        private static List<SealedTag> CaptureTags(GameItem item)
        {
            if (item.state?.dict == null) return null;
            var tags = new List<SealedTag>();
            foreach (string key in item.state.dict.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                if (TransientTagExclusions.Contains(key) || IsColdMarkTag(key)) continue;
                var captured = CaptureTag(key, item.state.dict[key]);
                if (!captured.IsEmptyLiquidPart()) tags.Add(captured);
            }
            return tags.Count > 0 ? tags : null;
        }

        private static bool IsTransientFeature(ItemFeature feature) =>
            feature.featureType == ItemFeature.FeatureType.Event ||
            feature.featureType == ItemFeature.FeatureType.Temporary ||
            feature.featureType == ItemFeature.FeatureType.TemporaryBuying ||
            feature.featureType == ItemFeature.FeatureType.TemporarySelling ||
            feature.featureType == ItemFeature.FeatureType.ClientTemporary ||
            feature.category == "contrabandMarkUp" ||
            feature.category == "restritedMarkUp";

        internal static readonly string[] MachineFoodTags =
        {
            "CALORIE_VALUE_TAG", "MEAT_TYPE_TAG", "MEAT_FOOD_TAG", "ANIMAL_PRION_TAG",
            "GUTTERFLOW_PELLET_TAG", "INDUSTRIAL_FISH_FEED_TAG"
        };

        private static List<SealedTag> CaptureMachineTags(GameItem item, out MachineFields coverage)
        {
            coverage = 0;
            var state = item.modifiedState?.dict;
            if (state == null) return null;
            var tags = new List<SealedTag>();
            coverage |= MachineFields.Common;
            if (item.IsTag("CALORIE_VALUE_TAG"))
            {
                coverage |= MachineFields.Food;
                foreach (string key in MachineFoodTags) Add(key);
            }
            else Add("CALORIE_VALUE_TAG");
            Add(ChemicalHelper.BLENDABLE_TAG);
            if (item.IsTag(ChemicalHelper.BLENDABLE_TAG))
            {
                coverage |= MachineFields.LiquidParts;
                foreach (string key in state.Keys.Where(IsLiquidPartTag).OrderBy(key => key, StringComparer.Ordinal))
                    Add(key);
            }
            Add("INGOT_PURITY_TAG");
            if (item.IsID("junk") || item.IsID("glass_shard") || item.IsID("glass_shard_shiv"))
            {
                coverage |= MachineFields.Recycler;
                Add("RELOAD_COMPONENT_TAG");
            }
            return tags.Count == 0 ? null : tags;

            void Add(string key)
            {
                if (!state.TryGetValue(key, out var tag)) return;
                var captured = CaptureTag(key, tag);
                if (!captured.IsEmptyLiquidPart()) tags.Add(captured);
            }
        }

        internal static bool IsLiquidPartTag(string key) => key.StartsWith("CURRENT_PART_", StringComparison.Ordinal);

        private static SealedTag CaptureTag(string key, TagState state) => new SealedTag
        {
            Key = key,
            Identifier = state.identifier,
            Display = state.identifierName,
            Enabled = state.IsEnabled(),
            StringValue = state.valueString,
            IntValue = state.valueInt,
            FloatValue = state.valueFloat,
            LongValue = state.valueLong,
            DoubleValue = state.valueDouble,
            BoolValue = state.valueBool
        };

        private static SealedFeature CaptureFeature(ItemFeature f) =>
            new SealedFeature
            {
                ExactState = true,
                Id = f.identifier,
                Category = f.category,
                FeatureType = (int)f.featureType,
                ValueStage = (int)f.valueStage,
                PublicDisplay = (string)FeaturePublicDisplay.GetValue(f),
                ActualDisplay = (string)FeatureActualDisplay.GetValue(f),
                Tool = f.GetToolNeeded(),
                ValueModifier = (int)FeatureValueModifier.GetValue(f),
                PreExposeValueModifier = (int)FeaturePreExposeValueModifier.GetValue(f),
                UsePreExposeValue = (bool)FeatureUsePreExposeValue.GetValue(f),
                UseCondition = f.useCondition,
                Exposed = f.IsExposed(),
                Discovered = f.IsFeatureDiscovered(),
                FeatureMatch = f.isFeatureMatch,
                Exposable = f.isExposable,
                PublicHidden = f.isPublicHidden,
                CustomInt1 = f.customIntValue1,
                Disabled = f.isDisabled,
                InitiallyHidden = !f.IsInitiallyShown(),
                IsExposing = f.isExposing,
                Real = CaptureCondition(f.realCondition),
                Fake = CaptureCondition(f.fakeCondition)
            };
        internal static bool TryGetCachedSampleMetadata(string identifier, out string[] itemTypes,
            out string manufacturer, out int contrabandLevel, out bool blendable)
        {
            itemTypes = null;
            manufacturer = null;
            contrabandLevel = 0;
            blendable = false;
            if (string.IsNullOrEmpty(identifier) || !Baselines.TryGetValue(identifier, out var baseline))
                return false;
            itemTypes = baseline.SampleItemTypes ?? Array.Empty<string>();
            manufacturer = baseline.SampleManufacturer;
            contrabandLevel = baseline.SampleContrabandLevel;
            blendable = baseline.SampleBlendable;
            return true;
        }

        internal static void PrimeBaselineFromSample(string identifier, GameItem sample)
        {
            if (!IsReady || string.IsNullOrEmpty(identifier) || sample == null ||
                Baselines.ContainsKey(identifier) || GetAuditedBuyerFactory(identifier) == null)
                return;
            if (PlantHarvest.isHarvesting && UsesBuyerFactoryGenetics(identifier))
                return;
            try
            {
                Baselines[identifier] = BuildBaselineFromSample(identifier, sample);
            }
            catch
            {
            }
        }

        private static FactoryBaseline BuildBaselineFromSample(string identifier, GameItem sample)
        {
            var tags = new Dictionary<string, SealedTag>(StringComparer.Ordinal);
            if (sample.state?.dict != null)
            {
                foreach (var pair in sample.state.dict)
                {
                    if (TransientTagExclusions.Contains(pair.Key)) continue;
                    tags[pair.Key] = CaptureTag(pair.Key, pair.Value);
                }
            }
            return new FactoryBaseline
            {
                Name = sample.name,
                ShortDescription = sample.shortDescription,
                FlavorText = sample.flavorText,
                SpriteAtlasPath = sample.spriteAtlasPath,
                SpritePath = sample.spritePath,
                Shape = sample.shape == null ? null : new GridShapeBuilder(sample.shape).Build(),
                Tags = tags,
                BuyerSnapshot = CaptureBuyerFactory(identifier, sample),
                SampleItemTypes = PackagingRecipe.ReadInheritedTypes(sample),
                SampleManufacturer = sample.IsTag("manufacturer") ? sample.GetTagReadonly("manufacturer").GetString() : null,
                SampleContrabandLevel = ContrabandHelper.GetContrabandLevel(sample),
                SampleBlendable = sample.IsTag(ChemicalHelper.BLENDABLE_TAG)
            };
        }

        private static FactoryBaseline GetBaseline(string identifier)
        {
            if (string.IsNullOrEmpty(identifier)) return null;
            if (Baselines.TryGetValue(identifier, out var existing)) return existing;

            GameItem sample = null;
            try
            {
                sample = DirectoryMaster.Create<GameItem>(identifier);
                if (sample == null) return null;
                var baseline = BuildBaselineFromSample(identifier, sample);
                // A crop factory can omit its normal tags and features during a harvest.
                if (!PlantHarvest.isHarvesting || !UsesBuyerFactoryGenetics(identifier))
                    Baselines[identifier] = baseline;
                return baseline;
            }
            catch
            {
                return null;
            }
            finally
            {
                sample?.Destroy();
            }
        }

        internal static GameItem InstantiateEntry(SealedEntry entry, bool isOwned = true)
        {
            // The game makes a blank stand-in for an unknown item (its mod is not loaded), which
            // would be written back over the record.
            if (!DirectoryMaster.Has<GameItem>(entry.Identifier)) return null;
            GameItem item = DirectoryMaster.Item(entry.Identifier, isOwned);
            if (item == null) return null;

            bool restored = false;
            try
            {
                if (entry.ExactState && item.GetType().FullName != (entry.ItemClass ?? typeof(GameItemElement).FullName))
                    throw new InvalidOperationException("Sealed item factory type changed: " + entry.Identifier);
                RestoreEntryState(item, entry);
                RestoreDescendants(item, entry, isOwned);
                // As the game does for every item it loads: a factory's load callback redoes from the restored tags
                // what they do not hold themselves (fertilized roe, finished wine, tainted fish, cooked noodles).
                item.onLoaded?.Invoke(item);
                PackagingRecipe.ClearEmptyShellMetadata(item);
                restored = true;
                return item;
            }
            finally
            {
                if (!restored) item.Destroy();
            }
        }

        private static void RestoreEntryValues(GameItem item, SealedEntry entry)
        {
            item.unitCount = Math.Max(1, entry.UnitCount);
            if (entry.Name != null || (entry.LabelOverrides & 1) != 0) item.name = entry.Name;
            if (entry.ShortDescription != null || (entry.LabelOverrides & 2) != 0) item.shortDescription = entry.ShortDescription;
            if (entry.FlavorText != null || (entry.LabelOverrides & 4) != 0) item.flavorText = entry.FlavorText;
            item.unitValue = entry.UnitValue;
            item.unitBaseValue = entry.UnitBaseValue;
            item.lateUnitValue = entry.LateUnitValue;
            item.backupUnitValue = entry.BackupUnitValue;
        }

        private static void RestoreEntryState(GameItem item, SealedEntry entry)
        {
            RestoreEntryValues(item, entry);

            if (entry.Shape?.Cells != null)
                item.SetShape(RestoreShape(entry.Shape));
            else if (entry.Shape != null && entry.Shape.Width > 0 && entry.Shape.Height > 0 &&
                !string.IsNullOrEmpty(entry.Shape.Data) &&
                entry.Shape.Data.Length == entry.Shape.Width * entry.Shape.Height)
            {
                item.SetShape(new GridShapeBuilder().SetData(entry.Shape.Data, entry.Shape.Width));
            }

            if (entry.ModifiedShape != null)
            {
                item.modifiedShape = RestoreShape(entry.ModifiedShape);
                item.modifiedXOrigin = entry.ModifiedXOrigin;
                item.modifiedYOrigin = entry.ModifiedYOrigin;
            }
            RestoreEntryTagsAndStatus(item, entry);
            RestoreEntryFeatures(item, entry);
            // Set last: the shape above already drew the item, with the factory's tags, and a
            // picture can follow the tags (a mod draws a berry by its quality). Setting the sprite
            // makes the game draw it again, with the restored ones.
            if (!string.IsNullOrEmpty(entry.SpriteAtlasPath) && !string.IsNullOrEmpty(entry.SpritePath))
                item.SetSprite(entry.SpriteAtlasPath, entry.SpritePath);
            else if (!string.IsNullOrEmpty(item.spriteAtlasPath) && !string.IsNullOrEmpty(item.spritePath))
                item.SetSprite(item.spriteAtlasPath, item.spritePath);
            item.ValidateShapeState();
        }

        private static void RestoreEntryTags(GameItem item, SealedEntry entry)
        {
            if (entry.FullTags)
            {
                var state = new TagSystem();
                foreach (string key in TransientTagExclusions)
                    if (item.state.dict.TryGetValue(key, out var tag))
                        state.dict.Add(key, tag);
                // A record leaves out empty liquid amounts (IsEmptyLiquidPart), but the item needs them: pouring
                // writes the amounts without redrawing the item, and one it did not have would go unseen, so
                // the same bottle could be filled again and again.
                foreach (var pair in item.state.dict)
                    if (IsLiquidPartTag(pair.Key) && !state.dict.ContainsKey(pair.Key))
                        state.dict.Add(pair.Key, new TagState(pair.Value.identifier, pair.Value.identifierName)
                            .SetEnabled(pair.Value.IsEnabled()));
                item.state = state;
            }
            if (entry.Tags != null)
            {
                foreach (var t in entry.Tags)
                {
                    if (t.Removed)
                    {
                        item.state.dict.Remove(t.Key);
                        continue;
                    }
                    if (entry.ExactState)
                    {
                        item.state.dict[t.Key] = new TagState(t.Identifier, t.Display)
                        {
                            valueString = t.StringValue,
                            valueInt = t.IntValue,
                            valueFloat = t.FloatValue,
                            valueLong = t.LongValue,
                            valueDouble = t.DoubleValue,
                            valueBool = t.BoolValue
                        }.SetEnabled(t.Enabled);
                        continue;
                    }
                    item.ModifyTag(t.Key, state =>
                    {
                        if (t.Enabled) state.Enable();
                        else state.Disable();
                        state.SetString(t.StringValue ?? "");
                        state.SetInt(t.IntValue);
                        state.SetFloat(t.FloatValue);
                        state.SetLong(t.LongValue);
                        state.SetDouble(t.DoubleValue);
                        state.SetBool(t.BoolValue);
                    }, skipValidate: true);
                }
            }

            for (int i = 0; i < ColdMarkTags.Length; i++)
            {
                if ((entry.ColdFlags & (1 << i)) != 0) item.EnableTag(ColdMarkTags[i], skipValidate: true);
                else item.DisableTag(ColdMarkTags[i], skipValidate: true);
            }

            if (entry.ExactState)
                item.modifiedState = item.state;
        }

        private static void RestoreEntryTagsAndStatus(GameItem item, SealedEntry entry)
        {
            if (entry.ItemTypes != null)
                item.itemTypes = new List<string>(entry.ItemTypes);
            RestoreEntryTags(item, entry);

            if (entry.StolenHeat <= 0)
                StolenHelper.RemoveStolenStatus(item);
            else if (!entry.ExactState || !StolenHelper.IsStolenItem(item) ||
                     StolenHelper.GetFoundChance(item) != entry.StolenHeat)
                StolenHelper.SetHeat(item, entry.StolenHeat);

            if (entry.ExactState)
            {
                if (ContrabandHelper.IsContraband(item) && ContrabandHelper.GetContrabandLevel(item) > 0)
                    PermitHelper.OnNewItemCreated(item);
                return;
            }

            if (entry.ContrabandLevel > 0)
            {
                ContrabandHelper.InitContrabandItem(item, entry.ContrabandLevel);
                PermitHelper.OnNewItemCreated(item);
            }
            else if (ContrabandHelper.IsContraband(item))
            {
                ContrabandHelper.RemoveContrabandStatus(item);
            }
        }

        private static void RestoreEntryFeatures(GameItem item, SealedEntry entry)
        {
            // Match native save loading: attach saved features without replaying condition actions.
            item.itemFeatures.RemoveAll(f => !IsTransientFeature(f));
            if (entry.Features != null)
            {
                foreach (var sf in entry.Features)
                {
                    var feature = RestoreFeature(sf);
                    feature.parentItemUniqueId = item.GetUniqueID();
                    item.itemFeatures.Add(feature);
                }
            }
        }

        private static ItemFeature RestoreFeature(SealedFeature sf)
        {
            var feature = new ItemFeature((ItemFeature.FeatureType)sf.FeatureType)
            {
                identifier = sf.ExactState ? sf.Id : sf.Id ?? "",
                category = sf.ExactState ? sf.Category : sf.Category ?? "",
                valueStage = (ItemFeature.ValueStage)sf.ValueStage,
                isFeatureMatch = sf.FeatureMatch,
                isExposable = sf.Exposable,
                isPublicHidden = sf.PublicHidden,
                customIntValue1 = sf.CustomInt1,
                isDisabled = sf.Disabled
            };
            if (!string.IsNullOrEmpty(sf.Tool)) feature.SetTool(sf.Tool);
            feature.SetFeatureDiscovered(sf.Discovered);

            // Set the saved flag while the feature has no condition action to execute.
            if (sf.Exposed) feature.SetExposed(true);
            if (sf.ExactState)
            {
                feature.SetPublicDisplay(sf.PublicDisplay);
                feature.SetActualDisplay(sf.ActualDisplay);
                feature.SetValueModifier(sf.ValueModifier);
                feature.SetPreExposedValueMod(sf.PreExposeValueModifier, sf.UsePreExposeValue);
                feature.SetTool(sf.Tool);
                FeatureInitiallyShown.SetValue(feature, !sf.InitiallyHidden);
                feature.isExposing = sf.IsExposing;
                feature.useCondition = sf.UseCondition;
                feature.realCondition = RestoreCondition(sf.Real);
                feature.fakeCondition = RestoreCondition(sf.Fake);
                return feature;
            }
            if (sf.UseCondition)
            {
                ItemCondition real = ResolveCondition(sf.Category, sf.RealConditionId, sf.RealConditionDisplay,
                    sf.RealConditionMod, sf.RealConditionCompare);
                ItemCondition fake = ResolveCondition(sf.Category, sf.FakeConditionId, sf.FakeConditionDisplay,
                    sf.FakeConditionMod, sf.FakeConditionCompare);
                feature.SetConditions(fake, real);
            }
            else
            {
                feature.SetPublicDisplay(sf.PublicDisplay ?? "");
                feature.SetActualDisplay(sf.ActualDisplay ?? "");
                feature.SetValueModifier(sf.ValueModifier);
                feature.SetPreExposedValueMod(sf.PreExposeValueModifier, sf.UsePreExposeValue);
            }

            return feature;
        }

        private static ItemCondition ResolveCondition(string category, string id, string display, int modValue, int compareValue)
        {
            if (!string.IsNullOrEmpty(category) && !string.IsNullOrEmpty(id) &&
                ItemConditionList.conditionLookup.TryGetValue(category, out var list))
            {
                foreach (var c in list)
                    if (c.identifier == id) return c;
            }
            if (!string.IsNullOrEmpty(id))
            {
                foreach (var pair in ItemConditionList.conditionLookup)
                    foreach (var c in pair.Value)
                        if (c.identifier == id) return c;
            }
            return new ItemCondition
            {
                category = category ?? "",
                identifier = id ?? "",
                display = display ?? id ?? "",
                modValue = modValue,
                compareValue = compareValue
            };
        }

        private static bool TryGetUnpackablePayload(GameItem pack, out SealedPayload payload) =>
            TryGetOpenablePayload(pack, out payload) && payload.TotalItemCount() > 0;

        // A pack saved while its window stood open and empty can be opened again.
        private static bool TryGetOpenablePayload(GameItem pack, out SealedPayload payload)
        {
            payload = null;
            return ModEntry.Enabled && !SaveManager.IsDecoding && !unpacking && pack != null &&
                !(pack is GameItemElement element && element.IsDestroyed()) &&
                !pack.forceDisableActivate && pack.parentInventory != null &&
                GeneralHelper.IsItemEffectivelyOwned(pack) &&
                TryGetPayload(pack, out payload);
        }

        private static bool TryWithdraw(GameItem pack, SealedPayload payload,
            IEnumerable<SealedEntry> entries, int quantity, bool fromActivation = false)
        {
            long started = Stopwatch.GetTimestamp();

            var destinations = BuildDestinations(pack);
            if (destinations.Count == 0)
            {
                WorkshopDiagnostics.Record($"sealed unpack blocked id={pack.identifier} reason=no-destination");
                return false;
            }

            var created = new List<GameItem>(quantity);
            var removed = new Dictionary<SealedEntry, int>();
            long createTicks = 0, placeTicks = 0;
            bool committed = false;
            unpacking = true;
            try
            {
                foreach (SealedEntry entry in entries)
                {
                    int remaining = quantity - created.Count;
                    if (remaining <= 0) break;
                    if (entry.Quantity <= 0) continue;
                    int count = Math.Min(entry.Quantity, remaining);
                    for (int i = 0; i < count; i++)
                    {
                        long createStarted = Stopwatch.GetTimestamp();
                        GameItem item = RestoreOrKeep(entry, isOwned: true);
                        long placeStarted = Stopwatch.GetTimestamp();
                        createTicks += placeStarted - createStarted;
                        // Stays in the pack; the next record is taken instead.
                        if (item == null) break;
                        created.Add(item);
                        removed.TryGetValue(entry, out int taken);
                        removed[entry] = taken + 1;
                        bool placed = TryPlaceItem(destinations, item);
                        placeTicks += Stopwatch.GetTimestamp() - placeStarted;
                        if (!placed)
                        {
                            WorkshopDiagnostics.Record($"sealed unpack rolled back id={pack.identifier} reason=no-space");
                            return false;
                        }
                    }
                }

                if (created.Count == 0)
                    WorkshopDiagnostics.Record($"sealed unpack kept id={pack.identifier} reason=unrestorable");
                if (created.Count == 0 || !TryGetPayload(pack, out var current) ||
                    !ReferenceEquals(current, payload)) return false;
                var remainder = new SealedPayload();
                foreach (SealedEntry entry in payload.Entries)
                {
                    removed.TryGetValue(entry, out int count);
                    if (entry.Quantity > count) remainder.AddEntry(entry.Copy(entry.Quantity - count));
                }
                if (remainder.TotalItemCount() == 0 && Options.DiscardEmptyPacks) pack.Destroy();
                else WritePayload(pack, remainder);
                committed = true;
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record($"sealed unpack exception id={pack.identifier} type={error.GetType().Name}");
                Debug.LogWarning("[ArtisanWorkshop] Sealed unpack failed: " + error.Message);
                return false;
            }
            finally
            {
                try
                {
                    if (!committed)
                    {
                        for (int i = created.Count - 1; i >= 0; i--)
                            created[i]?.Destroy();
                    }
                }
                finally
                {
                    unpacking = false;
                }
            }

            if (!fromActivation)
            {
                AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
                OverlayHandler.current?.UpdateInventoryStateUI();
            }

            double ms = 1000.0 / Stopwatch.Frequency;
            double unpackMs = (Stopwatch.GetTimestamp() - started) * ms;
            WorkshopDiagnostics.Record($"sealed unpack id={pack.identifier} contents={created.Count}");
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Unpack mode=sealed id={pack.identifier} items={created.Count} entries={payload.Entries.Count} unpackMs={unpackMs:F2} createMs={createTicks * ms:F2} placeMs={placeTicks * ms:F2} frameMs={Time.unscaledDeltaTime * 1000f:F2}"));
            return true;
        }

        private static List<GraphNodeStorage> BuildDestinations(GameItem pack)
        {
            var destinations = new List<GraphNodeStorage>(6);
            AddDestination(destinations, pack.parentInventory, pack);
            var store = EmporiumEntry.Instance;
            if (store != null)
            {
                if (MapUIManager.Instance != null && MapUIManager.Instance.isOutside)
                    AddDestination(destinations, store.afterhourWindow, pack);
                AddDestination(destinations, store.backInvinvElement, pack);
                AddDestination(destinations, store.invElement, pack);
                AddDestination(destinations, store.showcaseElement, pack);
                AddDestination(destinations, store.frontInvinvElement, pack);
            }
            return destinations;
        }

        private static void AddDestination(List<GraphNodeStorage> destinations, GraphNodeStorage candidate, GameItem pack)
        {
            if (candidate == null || ReferenceEquals(candidate, pack)) return;
            if (!destinations.Contains(candidate)) destinations.Add(candidate);
        }

        private static bool TryPlaceItem(List<GraphNodeStorage> destinations, GameItem item)
        {
            foreach (GraphNodeStorage destination in destinations)
            {
                SlotMarker slot = destination.TryFindOneValidInventorySlot(item);
                if (slot?.targetItem != null && slot.inventory != null)
                {
                    if (slot.inventory is GameGridInventory grid)
                        slot = FindEmptyWithdrawalSlot(grid, item, grid.inventoryShape.width, grid.inventoryShape.height);
                    else if (slot.inventory is GameGridScrollableInventory scrollable)
                        slot = FindEmptyWithdrawalSlot(scrollable, item, scrollable.width, scrollable.height);
                }
                if (!PackagingMachine.CanMoveWholeItem(slot, item) || slot.inventory == null || slot.itemGridShape == null)
                    continue;
                int count = item.unitCount;
                if (slot.TryAcceptOnce(count) == count && ReferenceEquals(item.parentInventory, slot.inventory))
                    return true;
            }
            return false;
        }

        private static SlotMarker FindEmptyWithdrawalSlot(GameInventory grid, GameItem item, int width, int height)
        {
            // Native lookup returns a stack before trying empty cells. Keep the stack untouched for rollback.
            var shape = new GridShapeBuilder(item.modifiedShape);
            for (int flip = 0; flip < 2; flip++)
            for (int rotation = 4; rotation > 0; rotation--)
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                shape.SetTransform(x, y, flip != 0, rotation);
                SlotMarker slot = grid.TryInventorySlot(item, item.unitCount, shape);
                if (PackagingMachine.CanMoveWholeItem(slot, item)) return slot;
            }
            return null;
        }

        // --- Valuation ---

        private static void BindPricingMethods()
        {
            var deal = AccessTools.Method(typeof(GameItem), "GetOwnDealFactor", Type.EmptyTypes);
            var container = AccessTools.Method(typeof(WaterHelper), "GetContainerSalePrice", new[] { typeof(GameItem) });
            var wear = AccessTools.Method(typeof(WaterHelper), "IsShellWearFeature", new[] { typeof(ItemFeature) });
            var events = AccessTools.Method(typeof(StoreEventManager), "GetActiveEventsForPricing", Type.EmptyTypes);
            if (deal == null && container == null && wear == null && events == null) return;
            if (deal == null || container == null || wear == null || events == null)
                throw new InvalidOperationException("Incomplete native sealed pricing contract.");
            nativeDealFactor = (Func<GameItem, double>)deal.CreateDelegate(typeof(Func<GameItem, double>));
            nativeContainerSalePrice = (Func<GameItem, int>)container.CreateDelegate(typeof(Func<GameItem, int>));
            nativeIsShellWear = (Func<ItemFeature, bool>)wear.CreateDelegate(typeof(Func<ItemFeature, bool>));
            nativePricingEvents = (Func<StoreEventManager, IReadOnlyList<StoreEvent>>)events.CreateDelegate(
                typeof(Func<StoreEventManager, IReadOnlyList<StoreEvent>>));
        }

        private static IReadOnlyList<StoreEvent> GetSealedPricingEvents(bool includeEvents)
        {
            var manager = StoreStation.Instance?.storeEventManager;
            if (!includeEvents || manager == null) return null;
            return nativePricingEvents != null ? nativePricingEvents(manager) : manager.GetActiveEvents();
        }

        internal static void MarkRestrictedMarkup(GameItem item)
        {
            if (ModEntry.Enabled && IsSealedPack(item))
                restrictedMarkupPacks.GetValue(item, _ => new object());
        }

        internal static void ClearRestrictedMarkup(GameItem item)
        {
            if (item != null) restrictedMarkupPacks.Remove(item);
        }

        private static void ApplyRestrictedMarkupToSealedContents(GameItem __0)
        {
            if (!ModEntry.Enabled || __0 == null) return;
            if (IsSealedPack(__0))
                restrictedMarkupPacks.GetValue(__0, _ => new object());
            else if (!hasNativeRestrictedCleanup && __0.contentWindow != null)
            {
                foreach (GameItem child in __0.FindAllChildItems())
                    if (IsSealedPack(child))
                        restrictedMarkupPacks.GetValue(child, _ => new object());
            }
        }

        private static void ClearRestrictedMarkupFromSealedContents(GameItem __instance) =>
            restrictedMarkupPacks.Remove(__instance);

        private static void ApplyContrabandMarkupToSealedContents(GameItem __instance)
        {
            if (!ModEntry.Enabled) return;
            if (IsRegisteredSealedId(__instance.identifier))
                contrabandMarkupPacks.GetValue(__instance, _ => new object());
            else if (__instance.contentWindow != null)
            {
                foreach (GameItem child in __instance.FindAllChildItems())
                    if (IsRegisteredSealedId(child.identifier))
                        contrabandMarkupPacks.GetValue(child, _ => new object());
            }
        }

        private static void ClearContrabandMarkupFromSealedContents(GameItem __instance)
        {
            if (IsRegisteredSealedId(__instance.identifier))
                contrabandMarkupPacks.Remove(__instance);
        }

        // Apart from the other sealed patches: if the game's child valuation changes, a pack inside a container is
        // valued with its own customer modifiers (AddSealedOwnValue) and everything else keeps working.
        internal static void InstallNestedValue()
        {
            if (nestedValueInstalled) return;
            ModEntry.ApplyPatchGroup("sealed nested value", NestedValuePatchId, patches => patches.Patch(
                AccessTools.Method(typeof(GameItem), nameof(GameItem.GetCurrentChildValue),
                    new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool) }),
                transpiler: Hook(nameof(ValueNestedSealedContents))));
            nestedValueInstalled = true;
        }

        internal static void UninstallNestedValue()
        {
            if (!nestedValueInstalled) return;
            ModEntry.Unpatch(NestedValuePatchId);
            nestedValueInstalled = false;
        }

        private static IEnumerable<CodeInstruction> ValueNestedSealedContents(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getValue = AccessTools.Method(typeof(GameItem), nameof(GameItem.GetCurrentValue),
                new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(long) });
            var calls = code.Where(instruction => instruction.Calls(getValue)).ToArray();
            if (calls.Length != 1)
                throw new InvalidOperationException("Native child valuation call changed.");
            var loadParent = new CodeInstruction(OpCodes.Ldarg_0);
            loadParent.labels.AddRange(calls[0].labels);
            loadParent.blocks.AddRange(calls[0].blocks);
            calls[0].labels.Clear();
            calls[0].blocks.Clear();
            int index = code.IndexOf(calls[0]);
            code.Insert(index, loadParent);
            code.Insert(index + 1, new CodeInstruction(OpCodes.Ldarg_S, (byte)4));
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.Method(typeof(SealedPacks), nameof(GetNestedItemValue));
            return code;
        }

        // The pack that a container is valuing as one of its items, and what the container hands
        // down to its items: its customer's market modifier and its deal factor.
        private static GameItem nestedPack;
        private static long nestedMarketMod;
        private static double nestedDeal;

        private static long GetNestedItemValue(GameItem child, bool useMarkup, bool withChild, bool includeEvents,
            bool forceMarkup, long extraMarketMod, GameItem parent, bool inheritClientMods)
        {
            bool isSealed = ModEntry.Enabled && !withChild && IsSealedPack(child);
            if (isSealed)
            {
                // The pack adds its contents itself (AddSealedOwnValue), with these.
                nestedPack = child;
                nestedMarketMod = extraMarketMod;
                nestedDeal = inheritClientMods ? nativeDealFactor?.Invoke(parent) ?? 1.0 : 1.0;
            }
            long value;
            try
            {
                value = child.GetCurrentValue(useMarkup, withChild, includeEvents, forceMarkup, extraMarketMod);
            }
            finally
            {
                if (isSealed) nestedPack = null;
            }
            if (ModEntry.Enabled && value > 0L)
                PackCompatibility.RecordNestedPremiumChild(parent, child, isSealed, value);
            return value;
        }

        // GameItem.GetItemMiscValue: what GetCurrentValue, GetNegociatedValue and GetBaseValue add
        // to an item after its multipliers. The game puts the value of an item's children there.
        // A pack has no items inside: its contents are part of the pack itself. So they are added
        // here whether the caller asks for children or not, and nowhere else. Being inside those
        // methods, they are reached by a mod that changes a pack's value there (a count for a
        // stack of identical packs).
        private static void AddSealedOwnValue(GameItem __instance, bool useMarkup, bool includeEvents, bool forceMarkup,
            bool inheritClientMods, ref int __result)
        {
            if (!ModEntry.Enabled || !IsSealedPack(__instance)) return;
            long marketMod;
            double deal;
            if (ReferenceEquals(__instance, nestedPack))
            {
                // Valued as an item of a container: with what the container hands down.
                marketMod = nestedMarketMod;
                deal = nestedDeal;
                nestedPack = null;
            }
            else
            {
                marketMod = inheritClientMods ? __instance.GetInheritableClientMarketMod() : 0L;
                deal = inheritClientMods ? nativeDealFactor?.Invoke(__instance) ?? 1.0 : 1.0;
            }
            long total = __result + GetSealedContentsValue(__instance, useMarkup, includeEvents, forceMarkup, marketMod, deal);
            __result = (int)Math.Min(int.MaxValue, total);
        }

        private static long GetSealedContentsValue(GameItem pack, bool useMarkup, bool includeEvents, bool forceMarkup,
            long extraMarketMod, double inheritedDeal)
        {
            if (!TryGetPayload(pack, out var payload) || payload.Entries.Count == 0) return 0L;
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(pack, out _);
            bool applyRestrictedMarkup = restrictedMarkupPacks.TryGetValue(pack, out _);
            bool applyStolenDiscount = !GeneralHelper.IsItemOwned(pack) && IsBuyingStolenDiscountActive(pack);
            bool applyRetailMarkup = forceMarkup || (useMarkup && pack.IsApplyMarkUp());
            var activeEvents = GetSealedPricingEvents(includeEvents);

            long total = 0L;
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                long unitVal = EvaluateEntryValue(entry, activeEvents, applyRetailMarkup, extraMarketMod,
                    applyContrabandMarkup, applyStolenDiscount, inheritedDeal: inheritedDeal,
                    applyRestrictedMarkup: applyRestrictedMarkup);
                total += unitVal * entry.Quantity;
            }
            return total;
        }

        private static void AddSealedRefreshedValue(GameItem __instance, ref long __result)
        {
            if (!ModEntry.Enabled || (!IsSealedPack(__instance) && __instance.contentWindow == null)) return;
            List<StoreEvent> activeEvents = StoreStation.Instance?.storeEventManager != null
                ? StoreStation.Instance.storeEventManager.GetActiveEvents()
                : null;
            if (IsSealedPack(__instance)) __result += GetSealedRefreshedContents(__instance, activeEvents);
            if (__instance.contentWindow != null)
                foreach (GameItem child in __instance.FindAllChildItems())
                    if (IsSealedPack(child)) __result += GetSealedRefreshedContents(child, activeEvents);
        }

        private static long GetSealedRefreshedContents(GameItem pack, List<StoreEvent> activeEvents)
        {
            if (!TryGetPayload(pack, out var payload)) return 0L;
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(pack, out _);
            bool applyRestrictedMarkup = restrictedMarkupPacks.TryGetValue(pack, out _);
            long total = 0L;
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                total += EvaluateEntryValue(entry, activeEvents, applyRetailMarkup: false, extraMarketMod: 0L,
                    applyContrabandMarkup, applyStolenDiscount: false, includeLockedChildren: true,
                    applyRestrictedMarkup: applyRestrictedMarkup) * entry.Quantity;
            }
            return total;
        }

        private static long EvaluateEntryValue(SealedEntry entry, IReadOnlyList<StoreEvent> activeEvents,
            bool applyRetailMarkup, long extraMarketMod, bool applyContrabandMarkup, bool applyStolenDiscount,
            bool includeLockedChildren = false, double inheritedDeal = 1.0, bool applyRestrictedMarkup = false)
        {
            long value = EvaluateSingleEntryValue(entry, activeEvents, applyRetailMarkup, extraMarketMod,
                applyContrabandMarkup, applyStolenDiscount, inheritedDeal, applyRestrictedMarkup);
            // Native child pricing visits the flat child tree and checks the lock tag on each item.
            if (entry.Descendants != null)
                foreach (SealedChild child in ReadDescendants(entry))
                    if (includeLockedChildren || !child.BehindLock)
                        value += EvaluateSingleEntryValue(child.Entry, activeEvents, applyRetailMarkup, extraMarketMod,
                            applyContrabandMarkup, applyStolenDiscount, inheritedDeal, applyRestrictedMarkup);
            return value;
        }

        private static long EvaluateSingleEntryValue(SealedEntry entry, IReadOnlyList<StoreEvent> activeEvents,
            bool applyRetailMarkup, long extraMarketMod, bool applyContrabandMarkup, bool applyStolenDiscount,
            double inheritedDeal = 1.0, bool applyRestrictedMarkup = false, GameItem liquidProbe = null)
        {
            long totalBase = entry.UnitValue + entry.ComplexValue;
            long innateMult = 0L;
            long marketMult = 0L;
            double finalFactor = 1.0;

            if (activeEvents != null)
            {
                foreach (StoreEvent ev in activeEvents)
                {
                    if (ev?.negociationDatas == null) continue;
                    for (int i = 0; i < ev.negociationDatas.Count; i++)
                    {
                        if (entry.HasTag(ev.negociationDatas[i].itemType))
                            marketMult += ev.negociationDatas[i].value;
                    }
                }
            }

            long eventMult = marketMult;
            bool hasRetailMarkupFeature = false;
            if (entry.Features != null)
            {
                foreach (SealedFeature f in entry.Features)
                {
                    if (f.Id == "retailMarkUp") hasRetailMarkupFeature = true;
                    if (f.Disabled || (ItemFeature.FeatureType)f.FeatureType == ItemFeature.FeatureType.Event ||
                        f.Category == "restritedMarkUp" ||
                        (entry.ContainerPrice > 0 && nativeIsShellWear != null && nativeIsShellWear(RestoreFeature(f))))
                        continue;
                    int mod = f.GetCurrentMod();
                    switch (f.EffectiveStage())
                    {
                        case ItemFeature.ValueStage.Market:
                            marketMult += mod;
                            break;
                        case ItemFeature.ValueStage.Final:
                            finalFactor *= Math.Max(0.0, 1.0 + mod / 100.0);
                            break;
                        default:
                            innateMult += mod;
                            break;
                    }
                }
            }

            if (applyRetailMarkup && !hasRetailMarkupFeature && PlayerStore.HasInstance)
                marketMult += PlayerStore.Instance.retailMarkup;

            if (applyContrabandMarkup && entry.ContrabandLevel > 0 && PlayerStore.HasInstance)
                marketMult += GetContrabandMarkup(entry.ContrabandLevel);

            if (applyRestrictedMarkup && PlayerStore.HasInstance)
                marketMult += GetRestrictedMarkup(entry);

            if (applyStolenDiscount && entry.StolenHeat > 0)
            {
                ThiefPackOffers.GetStolenTier(entry.StolenHeat, out _, out int stolenDiscount);
                marketMult += stolenDiscount;
            }

            marketMult += extraMarketMod;

            double innateAdjusted = Math.Max(0.0, totalBase * (1.0 + innateMult / 100.0));
            double marketFactor = Math.Max(0.0, 1.0 + marketMult / 100.0);
            int containerPrice = entry.ContainerPrice;
            bool separateLiquidPrice = false;
            if (nativeContainerSalePrice != null && (containerPrice > 0 || entry.HasTag("LIQUID_CONTAINER_TAG")) &&
                TryGetContainerSale(entry, liquidProbe, out int salePrice, out bool liquidEmpty))
            {
                containerPrice = salePrice;
                separateLiquidPrice = eventMult != 0L && containerPrice > 0 && !liquidEmpty;
            }
            double marketValue = separateLiquidPrice
                ? innateAdjusted * marketFactor + containerPrice * Math.Max(0.0, 1.0 + (marketMult - eventMult) / 100.0)
                : (innateAdjusted + containerPrice) * marketFactor;
            long value = (long)Math.Round((marketValue + (int)entry.LateUnitValue) * (finalFactor * inheritedDeal));
            return GameItem.CheckValueSafe(value);
        }

        // The game's price for the container itself, asked of a restored item. Restoring one costs
        // a whole item (a wine bottle builds its fermenter window), and a tooltip prices the pack
        // several times a frame while it is hovered: the answer is kept until the record changes.
        private static bool TryGetContainerSale(SealedEntry entry, GameItem liquidProbe, out int price, out bool empty)
        {
            if (liquidProbe == null && entry.TryGetContainerSale(out price, out empty)) return true;
            var probe = liquidProbe ?? InstantiateEntry(entry, isOwned: false);
            price = 0;
            empty = true;
            if (probe == null) return false;
            try
            {
                price = nativeContainerSalePrice(probe);
                empty = WaterHelper.IsEmpty(probe);
            }
            finally
            {
                if (liquidProbe == null) probe.Destroy();
            }
            if (liquidProbe == null) entry.KeepContainerSale(price, empty);
            return true;
        }

        private static int GetRestrictedMarkup(SealedEntry entry)
        {
            var snapshot = GetTradeSnapshot(entry);
            var effective = entry;
            if (snapshot != null && TryProjectTradePermit(entry, snapshot, out var projected))
                effective = projected;
            var types = effective.ItemTypes ?? snapshot?.Types;
            if (types == null) return 0;
            if (types.Contains("RESTRICTED_1")) return ItemFeatureList.RestrictedLowMarkUp().GetCurrentValueMod();
            if (types.Contains("RESTRICTED_2")) return ItemFeatureList.RestrictedMidMarkUp().GetCurrentValueMod();
            if (types.Contains("RESTRICTED_3")) return ItemFeatureList.RestrictedHighMarkUp().GetCurrentValueMod();
            return 0;
        }

        private static int GetContrabandMarkup(int level)
        {
            var store = PlayerStore.Instance;
            return level switch
            {
                1 => store.contrabandMarkupLow,
                2 => store.contrabandMarkupMid,
                3 => store.contrabandMarkupHigh,
                4 => store.contrabandMarkupCritial,
                _ => 0
            };
        }

        internal static long EvaluateLiveChildSoldValue(GameItem item, long extraMarketMod, double inheritedDeal,
            bool includeEvents, bool forceMarkup)
        {
            long totalBase = item.unitValue + item.GetComplexeItemValue();
            long innateMult = 0L;
            long marketMult = 0L;
            double finalFactor = 1.0;

            var activeEvents = GetSealedPricingEvents(includeEvents);
            if (activeEvents != null)
            {
                for (int i = 0; i < activeEvents.Count; i++)
                {
                    var ev = activeEvents[i];
                    if (ev?.negociationDatas == null) continue;
                    for (int j = 0; j < ev.negociationDatas.Count; j++)
                    {
                        if (item.IsTag(ev.negociationDatas[j].itemType))
                            marketMult += ev.negociationDatas[j].value;
                    }
                }
            }

            long eventMult = marketMult;
            int rawContainerPrice = WaterHelper.GetContainerPrice(item);
            bool hasRetailMarkupFeature = false;
            if (item.itemFeatures != null)
            {
                foreach (ItemFeature feature in item.itemFeatures)
                {
                    if (feature == null) continue;
                    if (feature.identifier == "retailMarkUp") hasRetailMarkupFeature = true;
                    if (feature.isDisabled || feature.featureType == ItemFeature.FeatureType.Event ||
                        (rawContainerPrice > 0 && nativeIsShellWear != null && nativeIsShellWear(feature)))
                        continue;
                    int mod = feature.GetCurrentValueMod();
                    switch (feature.GetValueStage())
                    {
                        case ItemFeature.ValueStage.Market:
                            marketMult += mod;
                            break;
                        case ItemFeature.ValueStage.Final:
                            finalFactor *= Math.Max(0.0, 1.0 + mod / 100.0);
                            break;
                        default:
                            innateMult += mod;
                            break;
                    }
                }
            }

            finalFactor *= inheritedDeal;
            if ((item.IsApplyMarkUp() || forceMarkup) && !hasRetailMarkupFeature && PlayerStore.HasInstance)
                marketMult += PlayerStore.Instance.retailMarkup;
            marketMult += extraMarketMod;

            double innateAdjusted = Math.Max(0.0, totalBase * (1.0 + innateMult / 100.0));
            double marketFactor = Math.Max(0.0, 1.0 + marketMult / 100.0);
            int containerPrice = nativeContainerSalePrice != null ? nativeContainerSalePrice(item) : rawContainerPrice;
            bool separateLiquidPrice = nativeContainerSalePrice != null && eventMult != 0L && containerPrice > 0 &&
                !WaterHelper.IsEmpty(item);
            double marketValue = separateLiquidPrice
                ? innateAdjusted * marketFactor + containerPrice * Math.Max(0.0, 1.0 + (marketMult - eventMult) / 100.0)
                : (innateAdjusted + containerPrice) * marketFactor;
            long value = (long)Math.Round((marketValue + (int)item.lateUnitValue) * finalFactor);
            return GameItem.CheckValueSafe(value);
        }

        internal static bool TryComputeWeightedBuyStolenRepBonus(GameItem pack, out float bonus)
        {
            bonus = 1f;
            if (pack == null || !TryGetPayload(pack, out var payload) || payload.Entries.Count == 0)
                return false;

            float firstBonus = 0f;
            bool anyActive = false;
            bool anyStolen = false;
            bool mixedTiers = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                float entryBonus = PackCompatibility.HeatToStolenRepBonus(entry.StolenHeat);
                if (entryBonus > 1f) anyStolen = true;
                if (!anyActive)
                {
                    anyActive = true;
                    firstBonus = entryBonus;
                }
                else if (entryBonus != firstBonus)
                {
                    mixedTiers = true;
                }
            }
            if (!anyStolen) return false;
            if (!mixedTiers)
            {
                bonus = firstBonus;
                return bonus > 1f;
            }

            long extraMarketMod = pack.GetInheritableClientMarketMod();
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(pack, out _);
            bool applyRestrictedMarkup = restrictedMarkupPacks.TryGetValue(pack, out _);
            bool applyStolenDiscount = !GeneralHelper.IsItemOwned(pack) && IsBuyingStolenDiscountActive(pack);
            double inheritedDeal = nativeDealFactor?.Invoke(pack) ?? 1.0;
            var activeEvents = GetSealedPricingEvents(includeEvents: true);

            double weightedBonus = 0.0;
            double totalWeight = 0.0;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                long unitVal = EvaluateEntryValue(entry, activeEvents, applyRetailMarkup: false, extraMarketMod,
                    applyContrabandMarkup, applyStolenDiscount, inheritedDeal: inheritedDeal,
                    applyRestrictedMarkup: applyRestrictedMarkup);
                double weight = Math.Max(0L, unitVal) * (double)entry.Quantity;
                if (weight <= 0.0) continue;
                weightedBonus += weight * PackCompatibility.HeatToStolenRepBonus(entry.StolenHeat);
                totalWeight += weight;
            }
            if (totalWeight <= 0.0) return false;
            bonus = (float)(weightedBonus / totalWeight);
            return bonus > 1f;
        }

        internal static long[] ComputeEntryTrackWeights(GameItem pack, SealedPayload payload, bool applyRetailMarkup)
        {
            if (pack == null || payload == null || payload.Entries.Count == 0) return null;
            var weights = new long[payload.Entries.Count];
            long extraMarketMod = pack.GetInheritableClientMarketMod();
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(pack, out _);
            bool applyRestrictedMarkup = restrictedMarkupPacks.TryGetValue(pack, out _);
            double inheritedDeal = nativeDealFactor?.Invoke(pack) ?? 1.0;
            var activeEvents = GetSealedPricingEvents(includeEvents: true);
            for (int i = 0; i < payload.Entries.Count; i++)
            {
                var entry = payload.Entries[i];
                if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                weights[i] = Math.Max(0L, EvaluateEntryValue(entry, activeEvents, applyRetailMarkup, extraMarketMod,
                    applyContrabandMarkup, applyStolenDiscount: false, inheritedDeal: inheritedDeal,
                    applyRestrictedMarkup: applyRestrictedMarkup));
            }
            return weights;
        }

        // --- Customer Buying, Refusal, Inspection & Post-Sale ---

        private static void CheckSealedClientRefusal(StoreClient __instance, GameItem __0, bool __1, ref bool __result)
        {
            if (__result || __1 || !ModEntry.Enabled || __0 == null || LockHelper.IsCurrentlyLocked(__0)) return;
            if (TryGetPayload(__0, out var payload) && payload.TotalItemCount() > 0)
            {
                PackTradeTiming.Begin(__instance, __0, saleCheckDepth > 0);
                __result = !ClientBuysAllEntries(__instance, __0, payload);
            }
        }

        // Every group of records the customer cannot tell apart is asked once, on a real restored item.
        private static bool ClientBuysAllEntries(StoreClient client, GameItem pack, SealedPayload payload)
        {
            int[] groups = GetBuyerGroups(payload);
            for (int index = 0; index < payload.Entries.Count; index++)
            {
                if (payload.Entries[index].Quantity <= 0) continue;
                // The first record of its group was asked above and accepted.
                if (groups != null && groups[index] != index)
                {
                    PackTradeTiming.AddSharedCheck();
                    continue;
                }
                if (!ClientBuysEntry(client, pack, payload, index)) return false;
            }
            return true;
        }

        private static bool ClientBuysEntry(StoreClient client, GameItem pack, SealedPayload payload, int index)
        {
            // Match the ordinary container path using one native item per distinct payload entry.
            SealedEntry entry = payload.Entries[index];
            long start = Stopwatch.GetTimestamp();
            long restored = start;
            GameItem probe = FindBuyerProbe(pack, payload, index);
            bool kept = probe != null;
            bool asked = false;
            try
            {
                if (!kept)
                {
                    probe = InstantiateEntry(entry, isOwned: true);
                    restored = Stopwatch.GetTimestamp();
                }
                bool accepted = probe != null && client.IsClientBuyingThisItem(probe);
                asked = true;
                return accepted;
            }
            catch (Exception error) when (probe == null && entry.ExactState)
            {
                Debug.LogWarning("[ArtisanWorkshop] Cannot restore a sealed item for buyer inspection: " + error.Message);
                return false;
            }
            finally
            {
                long decided = Stopwatch.GetTimestamp();
                if (restored == start && probe == null) restored = decided;
                try
                {
                    if (kept)
                    {
                        if (!asked) DropBuyerProbes(pack);
                    }
                    else if (probe != null &&
                        !(asked && KeepBuyerProbe(pack, payload, index, probe)))
                        probe.Destroy();
                }
                finally
                {
                    if (kept) PackTradeTiming.AddKeptProbe(decided - start);
                    else PackTradeTiming.AddProbe(start, restored, decided, Stopwatch.GetTimestamp());
                }
            }
        }

        private static bool MayExposeSealedFeature(SealedFeature sf) =>
            !sf.Disabled && !sf.Exposed && !sf.IsMatchEffective() &&
            (sf.UseCondition ? sf.IsRealCheaperEffective() : sf.Exposable && !sf.IsRealCheaperEffective());

        private static bool CanClientExposeSealedFeature(StoreClient client, PurityExposure rule,
            SealedEntry entry, SealedFeature sf)
        {
            if (client.canClientExposeFeature == null) return false;
            if (TryCheckPurityExposure(client, rule, entry, sf, out bool expose)) return expose;
            return MayExposeSealedFeature(sf) && client.CanClientExposeThisFeature(RestoreFeature(sf));
        }

        private static void CheckSealedClientCanExpose(StoreClient __instance, GameItem __0, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || __0 == null || LockHelper.IsCurrentlyLocked(__0)) return;
            if (__instance.canClientExposeFeature == null || !TryGetPayload(__0, out var payload)) return;

            var rule = GetPurityExposure(__instance);
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.Features == null) continue;
                foreach (var sf in entry.Features)
                {
                    if (CanClientExposeSealedFeature(__instance, rule, entry, sf))
                    {
                        __result = true;
                        return;
                    }
                }
            }
        }

        private static void InspectSealedPackDeep(StoreClient __instance, GameItem __0) =>
            ExposeSealedPackFeatures(__instance, __0);

        private static void InspectSealedPackOnPlace(GameItem targetItem)
        {
            // A pinned item is not for sale: the game inspects nothing on it (PlacedItemForSelling).
            if (!ModEntry.Enabled || targetItem == null || ItemPinHelper.IsPinned(targetItem) ||
                LockHelper.IsCurrentlyLocked(targetItem)) return;
            StoreClient client = PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
            if (client?.canClientExposeFeature != null && TryGetPayload(targetItem, out var payload) &&
                payload.TotalItemCount() > 0 && client.IsClientBuyingThisItem(targetItem))
                ExposeSealedPackFeatures(client, targetItem);
        }

        private static void ExposeSealedPackFeatures(StoreClient client, GameItem pack)
        {
            if (!ModEntry.Enabled || client?.canClientExposeFeature == null ||
                pack == null || LockHelper.IsCurrentlyLocked(pack)) return;
            long start = Stopwatch.GetTimestamp();
            if (!TryGetPayload(pack, out var payload)) return;

            var rule = GetPurityExposure(client);
            SealedPayload revealed = null;
            var confrontations = new List<Dialogue>();
            bool isOwned = GeneralHelper.IsItemOwned(pack);
            int directGroups = 0, probes = 0;
            for (int index = 0; index < payload.Entries.Count; index++)
            {
                var entry = payload.Entries[index];
                if (entry.Quantity <= 0 || entry.Features == null)
                {
                    revealed?.AddEntry(entry);
                    continue;
                }

                SealedEntry updated;
                if (rule != PurityExposure.NativeFallback &&
                    TryRevealPurityEntry(client, rule, entry, confrontations, out updated))
                {
                    if (updated != entry) directGroups++;
                }
                else
                {
                    updated = RevealEntry(client, rule, entry, isOwned, confrontations, ref probes);
                }
                if (revealed == null && updated != entry)
                {
                    revealed = new SealedPayload { Version = payload.Version };
                    for (int previous = 0; previous < index; previous++)
                        revealed.AddEntry(payload.Entries[previous]);
                }
                revealed?.AddEntry(updated);
            }

            if (confrontations.Count > 0)
            {
                WritePayload(pack, revealed);
                foreach (Dialogue confront in confrontations)
                {
                    if (confront != null)
                        DialogUIManager.Instance.StartDialogue(client.AttachConfrontResume(confront));
                    if (!client.isAug)
                        StoreReputation.ModReputation(client.clientFaction, -4);
                    EmporiumAudioPlayer.Instance?.audioExposeScam?.Play();
                }
                NegociationUIManager.Instance?.RefreshUI();
            }
            PackTradeTiming.RecordExposure(Stopwatch.GetTimestamp() - start, payload.Entries.Count,
                directGroups, probes, confrontations.Count);
        }

        private static SealedEntry RevealEntry(StoreClient client, PurityExposure rule, SealedEntry entry,
            bool isOwned, List<Dialogue> confrontations, ref int probes)
        {
            GameItem probe = null;
            bool changed = false;
            try
            {
                foreach (var saved in entry.Features)
                {
                    if (!CanClientExposeSealedFeature(client, rule, entry, saved)) continue;
                    if (probe == null)
                    {
                        probes++;
                        probe = InstantiateEntry(entry, isOwned);
                    }
                    if (probe == null) return entry;
                    var feature = probe.FindItemFeatureByID(saved.Id);
                    if (feature == null || feature.IsExposed()) continue;

                    // The vanilla cigarette dialogue otherwise searches the store for this detached item.
                    Dialogue confront = feature.category == "CATEGORY_GENUINE_CIGARETTE"
                        ? InsCigaretteHelper.GetCustomerConfrontDialogue(probe)
                        : feature.GetClientExposeDialog();
                    var condition = feature.useCondition ? feature.realCondition : null;
                    bool usesCondition = feature.useCondition;
                    feature.useCondition = false;
                    feature.SetExposed(true);
                    feature.useCondition = usesCondition;
                    feature.isExposing = false;
                    condition?.ExecuteOnActivateAction(probe);
                    confrontations.Add(confront);
                    changed = true;
                }
                return changed ? CaptureEntry(probe, entry.Quantity) : entry;
            }
            finally
            {
                probe?.Destroy();
            }
        }

        private static void CheckSealedSold(PlayerStore __instance, GameItem item, StoreClient currentClient)
        {
            if (IsSealedPack(item))
                CheckSealedSoldContents(__instance.secData, item, currentClient, isBarter: false);
            else if (item?.contentWindow != null)
                foreach (GameItem child in item.FindAllChildItems())
                    if (IsSealedPack(child) && !child.IsTag("ITEM_BEHIND_LOCK_TAG"))
                        CheckSealedSoldContents(__instance.secData, child, currentClient, isBarter: false,
                            priceParent: item);
        }

        internal static void CheckSealedSoldContents(SecData secData, GameItem item, StoreClient currentClient,
            bool isBarter, GameItem priceParent = null)
        {
            if (!IsReady || item == null || !TryGetPayload(item, out var payload)) return;

            priceParent = priceParent ?? item;
            bool isVending = currentClient == null;
            long extraMarketMod = priceParent.GetInheritableClientMarketMod();
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(item, out _);
            bool applyRestrictedMarkup = restrictedMarkupPacks.TryGetValue(item, out _);
            bool applyRetailMarkup = item.IsApplyMarkUp() || isVending;
            bool applyPackingPremium = !isVending && !isBarter &&
                PackCompatibility.IsPackingPremiumActive(priceParent) &&
                PackCompatibility.QualifiesForPackingPremium(item);
            double inheritedDeal = nativeDealFactor?.Invoke(priceParent) ?? 1.0;
            double formalDeal = nativeDealFactor == null
                ? PackCompatibility.ComputeFinalFactor(priceParent, skipEventFeatures: isVending)
                : 1.0;
            var activeEvents = GetSealedPricingEvents(!isVending);

            long start = Stopwatch.GetTimestamp();
            bool useSaleEffects = CanApplySealedSaleEffects();
            int directGroups = 0, probes = 0;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                long preFinal = EvaluateSingleEntryValue(entry, activeEvents, applyRetailMarkup, extraMarketMod,
                    applyContrabandMarkup, applyStolenDiscount: false, inheritedDeal, applyRestrictedMarkup);
                int entrySoldValue = (int)GameItem.CheckValueSafe((long)Math.Round(preFinal * formalDeal));
                if (applyPackingPremium) entrySoldValue = PackCompatibility.ApplyPackingPremiumToSoldValue(entrySoldValue);
                if (useSaleEffects && TryApplySealedSaleEffects(secData, currentClient, isBarter, entry, entrySoldValue))
                {
                    directGroups++;
                    continue;
                }
                GameItem probe = null;
                try
                {
                    probes++;
                    probe = InstantiateEntry(entry, isOwned: false);
                    if (probe == null) continue;
                    ApplySealedSaleChecks(secData, currentClient, isBarter, probe, entrySoldValue, entry.Quantity);
                    if (entry.Descendants == null) continue;
                    foreach (GameItem child in probe.FindAllChildItems())
                    {
                        if (child.IsTag("ITEM_BEHIND_LOCK_TAG")) continue;
                        long childValue = EvaluateSingleEntryValue(CaptureItem(child, 1, preservePosition: false),
                            activeEvents, applyRetailMarkup, extraMarketMod, applyContrabandMarkup,
                            applyStolenDiscount: false, inheritedDeal, applyRestrictedMarkup, liquidProbe: child);
                        int soldValue = (int)GameItem.CheckValueSafe((long)Math.Round(childValue * formalDeal));
                        if (applyPackingPremium) soldValue = PackCompatibility.ApplyPackingPremiumToSoldValue(soldValue);
                        ApplySealedSaleChecks(secData, currentClient, isBarter, child, soldValue, entry.Quantity);
                    }
                }
                finally
                {
                    PackCompatibility.ClearActiveSealedProbe();
                    probe?.Destroy();
                }
            }
            PackTradeTiming.RecordSale(Stopwatch.GetTimestamp() - start, directGroups, probes);
        }

        private static void ApplySealedSaleChecks(SecData secData, StoreClient client, bool isBarter, GameItem probe,
            int soldValue, int quantity)
        {
            PackCompatibility.SetActiveSealedProbe(probe, soldValue);
            for (int i = 0; i < quantity; i++)
            {
                if (!isBarter) StoreReputation.CheckSoldNaloxgone(probe);
                secData.CheckSoldContraband(probe, client);
                secData.CheckSoldDirtyWater(probe, client);
                if (isBarter) continue;
                secData.CheckSoldEndangermentItem(probe, client);
                AmmoBoxHelper.CheckSoldAmmoBox(probe, client);
            }
        }

        private static void MarkSealedStolenOrContrabandSale(GameItem gameItem)
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || gameItem == null ||
                !TryGetPayload(gameItem, out var payload)) return;

            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                if (entry.StolenHeat > 0 || entry.ContrabandLevel > 0 ||
                    (entry.Descendants != null && ReadDescendants(entry).Any(child =>
                        child.Entry.StolenHeat > 0 || child.Entry.ContrabandLevel > 0)))
                {
                    PlayerStore.Instance.soldStolenOrContrabandThisRun = true;
                    return;
                }
            }
        }

        // --- Overnight Stolen Heat Decay & Formal Inspection ---

        private static void CoolSealedStolenHeat(GameItem item)
        {
            if (!ModEntry.Enabled) return;
            EditEntries(item, entry =>
            {
                bool changed = CoolSealedEntry(entry);
                if (entry.Descendants == null) return changed;
                var children = ReadDescendants(entry);
                bool childrenChanged = false;
                foreach (var child in children)
                    childrenChanged |= CoolSealedEntry(child.Entry);
                if (!childrenChanged) return changed;
                entry.Descendants = EncodeDescendants(children);
                return true;
            });
        }

        private static bool CoolSealedEntry(SealedEntry entry)
        {
            if (entry.StolenHeat <= 0) return false;
            int reduction = 18;
            if (entry.HasTag("CONTRABAND_LEVEL_LOW")) reduction = 16;
            else if (entry.HasTag("CONTRABAND_LEVEL_MID")) reduction = 14;
            else if (entry.HasTag("CONTRABAND_LEVEL_HIGH")) reduction = 12;
            else if (entry.HasTag("CONTRABAND_LEVEL_CRITICAL")) reduction = 10;
            entry.StolenHeat = Math.Max(0, entry.StolenHeat - reduction);
            return true;
        }

        private static void BeginFormalInspection()
        {
            inFormalInspection = true;
            pendingInspectionExtraRepLoss = 0;
        }

        private static void EndFormalInspection()
        {
            inFormalInspection = false;
            pendingInspectionExtraRepLoss = 0;
        }

        private static void InspectSealedPack(GameItem __0, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || __0 == null) return;
            if (__0.IsTag("ITEM_BEHIND_LOCK_TAG") || __0.IsTag("ITEM_HIDDEN_TAG") || __0.IsTag("LOCKED_TAG")) return;
            if (GetMaxStolenHeat(__0) > 0 || GetMaxContrabandLevel(__0) > 0)
                __result = true;
        }

        private static void GetSealedInspectionHeat(GameItem item, ref int __result)
        {
            if (!inFormalInspection || __result > 0 || !ModEntry.Enabled) return;
            int heat = GetMaxStolenHeat(item);
            if (heat > 0) __result = heat;
        }

        private static void FlagSealedStolenPack(GameItem gameItem, ref bool __result)
        {
            if (__result || !ModEntry.Enabled) return;
            if (GetMaxStolenHeat(gameItem) > 0 || GetMaxContrabandLevel(gameItem) > 0) __result = true;
        }

        private static void IncludeSealedStolenInInspectionLevel(List<GameItem> contraband, ref string __result)
        {
            if (!ModEntry.Enabled || contraband == null) return;
            int current = __result switch
            {
                "CONTRABAND_LEVEL_NONE" => 0,
                "CONTRABAND_LEVEL_LOW" => 1,
                "STOLEN_TAG" => 2,
                "CONTRABAND_LEVEL_MID" => 3,
                "CONTRABAND_LEVEL_HIGH" => 4,
                "CONTRABAND_LEVEL_CRITICAL" => 5,
                _ => 5
            };
            int highest = current;
            foreach (GameItem item in contraband)
            {
                int level = GetMaxContrabandLevel(item);
                highest = Math.Max(highest, level >= 2 ? Math.Min(5, level + 1) : level);
                if (highest < 2 && GetMaxStolenHeat(item) > 0) highest = 2;
            }
            if (highest > current)
                __result = highest switch
                {
                    1 => "CONTRABAND_LEVEL_LOW",
                    2 => "STOLEN_TAG",
                    3 => "CONTRABAND_LEVEL_MID",
                    4 => "CONTRABAND_LEVEL_HIGH",
                    _ => "CONTRABAND_LEVEL_CRITICAL"
                };
        }

        private static void AddSealedInspectionFine(List<GameItem> __0, ref int __result)
        {
            if (!ModEntry.Enabled || __0 == null || __0.Count == 0) return;

            int extraRepLoss = 0;
            foreach (GameItem item in __0)
            {
                if (!TryGetPayload(item, out var payload) || payload.Entries.Count == 0) continue;

                long entryFineSum = 0L;
                int entryRepSum = 0;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0) continue;
                    foreach (var found in WithContents(entry))
                    {
                        if (found.ContrabandLevel <= 0 && found.StolenHeat <= 0) continue;
                        entryFineSum += Math.Max(0L, found.UnitValue) * entry.Quantity;
                        int perItemRep = 1 + Math.Max(0, found.ContrabandLevel);
                        if (found.StolenHeat > 0)
                            perItemRep += GetInspectionStolenValueTier(GetSealedInspectionBaseValue(found));
                        entryRepSum += perItemRep * entry.Quantity;
                    }
                }

                if (entryFineSum > 0L)
                {
                    long delta = entryFineSum - Math.Max(0L, item.unitValue);
                    if (delta > 0L) __result += (int)delta;
                }

                if (inFormalInspection && entryRepSum > 0)
                {
                    int shellRep = 1 + ContrabandHelper.GetContrabandLevel(item);
                    if (item.IsTag("STOLEN_TAG"))
                        shellRep += GetInspectionStolenValueTier(item.GetBaseValue());
                    if (entryRepSum > shellRep)
                        extraRepLoss += entryRepSum - shellRep;
                }
            }

            if (inFormalInspection)
                pendingInspectionExtraRepLoss = extraRepLoss;
        }

        private static void ApplySealedInspectionRepDelta(ref int __0)
        {
            if (!inFormalInspection || !ModEntry.Enabled || __0 >= 0 || pendingInspectionExtraRepLoss <= 0) return;
            __0 = Math.Max(-25, __0 - pendingInspectionExtraRepLoss);
            pendingInspectionExtraRepLoss = 0;
        }

        private static long GetSealedInspectionBaseValue(SealedEntry entry)
        {
            long baseValue = GameItem.CheckValueSafe(entry.UnitValue + entry.ComplexValue +
                (int)entry.LateUnitValue + entry.ContainerPrice);
            if (entry.Descendants == null) return baseValue;
            var probe = InstantiateEntry(entry);
            if (probe == null) return baseValue;
            try { return probe.GetBaseValue(); }
            finally { probe.Destroy(); }
        }

        private static int GetInspectionStolenValueTier(long baseValue) =>
            baseValue >= 140 ? 4 : baseValue >= 85 ? 3 : baseValue >= 50 ? 2 : baseValue >= 18 ? 1 : 0;

        private static void AddSealedShipContrabandValue(GameItem __0, bool __1, List<GameItem> __2, ref int __result)
        {
            if (!ModEntry.Enabled || (__0 == null && __2 == null)) return;
            List<GameItem> list = __2 ?? ContrabandHelper.FindAllContrabandItem(__0, __1);
            if (list == null || list.Count == 0) return;

            foreach (GameItem item in list)
            {
                if (!TryGetPayload(item, out var payload) || payload.Entries.Count == 0) continue;
                long entrySum = 0L;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0) continue;
                    foreach (var found in WithContents(entry))
                        if (found.ContrabandLevel > 0) entrySum += Math.Max(0L, found.UnitValue) * entry.Quantity;
                }
                if (entrySum <= 0L) continue;
                long shellVal = Math.Max(0L, item.GetValue());
                if (entrySum > shellVal)
                    __result += (int)(entrySum - shellVal);
            }
        }

        // --- Fridge Chilling & Freezing ---

        private static void ChillSealedPack(GameItem item)
        {
            if (!ModEntry.Enabled) return;
            EditEntries(item, entry =>
            {
                // The fridge chills a spirit in its chill zone only, and calls this for nothing else there.
                if (!entry.IsChillable() && !entry.IsSpirit()) return false;
                entry.ColdFlags = (entry.ColdFlags & ~4) | 1;
                entry.RemoveFeatureById("iceCold");
                if (entry.FindFeatureById("chilled") == null)
                {
                    if (entry.Features == null) entry.Features = new List<SealedFeature>();
                    entry.Features.Add(CaptureFeature(MachineFridge.CreateChilledFeature()));
                }
                return true;
            });
        }

        private static void FreezeSealedPack(GameItem item)
        {
            if (!ModEntry.Enabled) return;
            EditEntries(item, entry =>
            {
                if (!entry.IsFreezable()) return false;
                entry.ColdFlags |= 2;
                if (entry.FindFeatureById("frozen") == null)
                {
                    if (entry.Features == null) entry.Features = new List<SealedFeature>();
                    entry.Features.Add(CaptureFeature(MachineFridge.CreateFrozenFeature()));
                }
                return true;
            });
        }

        private static void IceColdSealedPack(GameItem item)
        {
            if (!ModEntry.Enabled) return;
            EditEntries(item, entry =>
            {
                if (!entry.IsSpirit()) return false;
                entry.ColdFlags = (entry.ColdFlags & ~1) | 4;
                entry.RemoveFeatureById("chilled");
                if (entry.FindFeatureById("iceCold") == null)
                {
                    if (entry.Features == null) entry.Features = new List<SealedFeature>();
                    entry.Features.Add(CaptureFeature(MachineFridge.CreateIceColdFeature()));
                }
                return true;
            });
        }

        private static void ClearSealedColdMarkers()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem())
                EditEntries(item, entry =>
                {
                    if (entry.ColdFlags == 0) return false;
                    entry.ColdFlags = 0;
                    return true;
                });
        }

        private static void ExpireSealedColdFeatures()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem())
                EditEntries(item, entry =>
                    ExpireColdFeature(entry, 1, "chilled") | ExpireColdFeature(entry, 2, "frozen") |
                    ExpireColdFeature(entry, 4, "iceCold"));
        }

        // Clears the entry's mark if it is set, otherwise removes the feature. True if either was there.
        private static bool ExpireColdFeature(SealedEntry entry, int flag, string feature)
        {
            if ((entry.ColdFlags & flag) != 0) entry.ColdFlags &= ~flag;
            else if (entry.FindFeatureById(feature) != null) entry.RemoveFeatureById(feature);
            else return false;
            return true;
        }

        // --- Permit Legalization Sync ---

        internal static bool AllEntriesCoveredByPermit(SealedPayload payload, string itemType)
        {
            if (payload == null || payload.Entries.Count == 0 || string.IsNullOrEmpty(itemType))
                return false;

            bool any = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                any = true;
                if (!IsEntryCoveredByPermit(entry, itemType)) return false;
            }
            return any;
        }

        private static bool IsEntryCoveredByPermit(SealedEntry entry, string itemType)
        {
            if (entry == null || string.IsNullOrEmpty(itemType)) return false;
            if (entry.ItemTypes != null && entry.ItemTypes.Contains(itemType)) return true;

            if (CanUseDirectBuyerRules() && !IsWorkshopYeast(entry.Identifier))
            {
                var snapshot = GetTradeSnapshot(entry);
                if (snapshot != null && TryProjectTradePermit(entry, snapshot, out var effective))
                    return (effective.ItemTypes ?? snapshot.Types).Contains(itemType) ||
                        (itemType == "FIREARM" && HasBuyerTag(effective, snapshot, GunFrameTag));
            }

            GameItem probe = null;
            try
            {
                probe = InstantiateEntry(entry, isOwned: true);
                return probe != null && PermitHelper.IsCoveredType(probe, itemType);
            }
            finally
            {
                probe?.Destroy();
            }
        }

        private static void SyncSealedPermits(GameItem permit)
        {
            if (!ModEntry.Enabled || permit == null || !permit.IsTag("PERMIT_ITEM_TAG") ||
                EmporiumEntry.Instance == null) return;

            int level = permit.GetTagReadonly("PERMIT_ITEM_LEVEL").GetInt();
            int count = permit.GetTagReadonly("PERMIT_ITEM_COUNT").GetInt();
            if (level <= 0 || count <= 0) return;

            for (int i = 1; i <= count; i++)
            {
                string type = permit.GetTagReadonly($"PERMIT_ITEM_TAG{i}").GetString();
                if (!string.IsNullOrEmpty(type))
                    SyncSealedPermitsByType(level, type);
            }
        }

        private static void SyncSealedPermitsByType(int __0, string __1)
        {
            InvalidateBuyerCache();
            if (!ModEntry.Enabled || __0 <= 0 || string.IsNullOrEmpty(__1) || EmporiumEntry.Instance == null)
                return;

            string restrictedTag = RestrictedTagForLevel(__0);
            if (restrictedTag == null) return;

            Func<SealedEntry, bool> legalize = entry =>
            {
                if (entry.ContrabandLevel != __0 || !IsEntryCoveredByPermit(entry, __1)) return false;

                entry.ContrabandLevel = 0;
                entry.ItemTypes ??= new List<string>();
                ApplyTradePermitTypes(entry.ItemTypes, __0, granted: true);
                if (entry.ExactState)
                {
                    Baselines.TryGetValue(entry.Identifier, out var baseline);
                    ApplyTradePermitTags(entry, baseline?.BuyerSnapshot, __0, granted: true);
                }
                return true;
            };
            foreach (GameItem item in EmporiumEntry.Instance.GetAllOwnedItems())
                EditEntries(item, legalize);
        }

        private static void RevokeSealedPermitsByType(int __0, string __1)
        {
            InvalidateBuyerCache();
            if (!ModEntry.Enabled || __0 <= 0 || string.IsNullOrEmpty(__1) || EmporiumEntry.Instance == null)
                return;

            string restrictedTag = RestrictedTagForLevel(__0);
            if (restrictedTag == null) return;

            Func<SealedEntry, bool> restrict = entry =>
            {
                if (entry.ItemTypes == null || !entry.ItemTypes.Contains(restrictedTag)) return false;
                if (!IsEntryCoveredByPermit(entry, __1)) return false;

                entry.ContrabandLevel = __0;
                ApplyTradePermitTypes(entry.ItemTypes, __0, granted: false);
                if (entry.ExactState)
                {
                    Baselines.TryGetValue(entry.Identifier, out var baseline);
                    ApplyTradePermitTags(entry, baseline?.BuyerSnapshot, __0, granted: false, revoked: true);
                }
                return true;
            };
            foreach (GameItem item in EmporiumEntry.Instance.GetAllOwnedItems())
                EditEntries(item, restrict);
        }

        private static string RestrictedTagForLevel(int level) => level switch
        {
            1 => "RESTRICTED_1",
            2 => "RESTRICTED_2",
            3 => "RESTRICTED_3",
            _ => null
        };

        // --- Vending Machine Mislabel Checks ---

        private static void CheckSealedVendingMislabel(GameItem item, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || item == null || !TryGetPayload(item, out var payload)) return;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.Features == null) continue;
                foreach (var sf in entry.Features)
                {
                    if (sf.Disabled || sf.Exposed || sf.IsMatchEffective()) continue;
                    if (sf.UseCondition && sf.IsRealCheaperEffective())
                    {
                        __result = true;
                        return;
                    }
                    if (!sf.UseCondition && sf.Exposable && !sf.IsRealCheaperEffective())
                    {
                        __result = true;
                        return;
                    }
                }
            }
        }

        private static void CheckSealedDangerousMislabel(GameItem item, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || item == null || !TryGetPayload(item, out var payload)) return;
            bool? useToxicityRules = null;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                var inj = entry.FindFeatureByCategory("CATEGORY_GENUINE_INJECTOR");
                if (inj != null && inj.UseCondition && inj.RealConditionId != "genuineInjector" && !inj.IsMatchEffective())
                {
                    __result = true;
                    return;
                }
                if (!entry.HasTag("CHEMICAL_PRODUCT_TAG")) continue;
                if ((useToxicityRules ??= CanCheckSealedToxicity()) && TryCheckSealedToxicity(entry, out bool dangerous))
                {
                    if (!dangerous) continue;
                    __result = true;
                    return;
                }

                GameItem probe = null;
                try
                {
                    probe = InstantiateEntry(entry, isOwned: true);
                    if (probe != null && (ChemicalFeedbackHelper.IsToxic(probe) || ChemicalFeedbackHelper.IsLethal(probe)))
                    {
                        __result = true;
                        return;
                    }
                }
                finally
                {
                    probe?.Destroy();
                }
            }
        }

        // --- Tooltip Summary ---

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || item == null) return;
            if (!TryGetPayload(item, out var payload))
            {
                if (!IsRegisteredSealedId(item.identifier)) return;
                builder.AddLine(Loc.Get("tooltip_sealed_unreadable", "无法读取包装内的物品。",
                    "Cannot read the contents of this pack."),
                    color: RenderHandler.ColorPalette.LightCyan);
                return;
            }
            if (payload.Entries.Count == 0)
            {
                if (!IsRegisteredSealedId(item.identifier)) return;
                builder.AddLine(Loc.Get("tooltip_sealed_missing", "包装是空的。",
                    "This pack is empty."),
                    color: RenderHandler.ColorPalette.LightCyan);
                return;
            }

            int total = payload.TotalItemCount();
            bool cjk = Loc.IsCjk;
            var entries = payload.GetTooltipEntries();
            // One purity grade for the whole pack is shown once, on the pack. A mixed pack names it per item.
            string packGrade = null;
            bool sameGrade = true;
            foreach (var entry in entries)
            {
                if (entry.Quantity <= 0) continue;
                string grade = DescribeEntryPurity(entry);
                if (string.IsNullOrEmpty(grade) || (packGrade != null && packGrade != grade))
                {
                    sameGrade = false;
                    break;
                }
                packGrade = grade;
            }
            if (!sameGrade) packGrade = null;

            // Records that read the same share one "name ×count".
            var labels = new List<string>(entries.Count);
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                if (entry.Quantity <= 0) continue;
                string name = !string.IsNullOrEmpty(entry.DisplayName) ? entry.DisplayName : entry.Identifier;
                string grade = DescribeEntryCondition(entry, includePurity: packGrade == null);
                string label = string.IsNullOrEmpty(grade) ? name : cjk ? $"{name}（{grade}）" : $"{name} ({grade})";
                if (counts.TryGetValue(label, out int count)) counts[label] = count + entry.Quantity;
                else
                {
                    labels.Add(label);
                    counts.Add(label, entry.Quantity);
                }
            }
            var parts = new List<string>(labels.Count);
            foreach (string label in labels)
            {
                // Chinese closes a grade with a full-width bracket, which already sets the count apart.
                string gap = cjk && label.EndsWith("）", StringComparison.Ordinal) ? "" : " ";
                parts.Add(label + gap + (cjk ? "×" : "x") + counts[label]);
            }
            string summary = string.Join(cjk ? "，" : ", ", parts);

            // How full the pack is rides on the same line: "name ×9/9" for one kind of item,
            // the total against the capacity after several kinds.
            var recipe = PackagingRecipe.FindByOutputId(item.identifier);
            if (recipe != null && TryGetCapacityUsed(recipe, payload, out int used, allowFactory: false))
            {
                int capacity = Capacity(item, recipe);
                int each = 0;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0) continue;
                    int cost = EntryCapacity(recipe, entry, allowFactory: false);
                    if (each == 0) each = cost;
                    else if (each != cost) each = -1;
                }
                if (parts.Count == 1 && each > 0)
                    summary += "/" + capacity / each;
                else if (!recipe.UsesGridPacking)
                    summary += cjk ? $"（{total}/{capacity}）" : $" ({total}/{capacity})";
                else
                {
                    string cells = Loc.Get("ui_sealed_cells", "占格", "Cells");
                    summary += cjk ? $"（{cells} {used}/{capacity}）" : $" ({cells} {used}/{capacity})";
                }
            }

            // The game's own name for the purity of a chemical product, in every language it has.
            if (packGrade != null)
                builder.AddLine(LocHelper.GetLocalizedMechanic("item_feature_category_chemical_purity") +
                    (cjk ? "：" : ": ") + packGrade, color: RenderHandler.ColorPalette.LightCyan);
            builder.AddLine(summary, color: RenderHandler.ColorPalette.LightCyan);
            AddKeptLine(builder, payload, cjk);
        }

        private static string DescribeEntryPurity(SealedEntry entry)
        {
            var purity = entry.Features == null ? null : entry.FindFeatureByCategory("CATEGORY_CHEMICAL_PURITY");
            if (purity == null) return null;
            return purity.Exposed ? purity.RealConditionDisplay : purity.FakeConditionDisplay;
        }

        private static string DescribeEntryCondition(SealedEntry entry, bool includePurity)
        {
            if (IsFermenting(entry)) return LocHelper.GetLocalizedMechanic("mech_wine_fermenting_status").TrimEnd('.', '…', ' ');
            if (entry.Features == null) return null;
            var labels = new List<string>();
            if (includePurity)
            {
                string display = DescribeEntryPurity(entry);
                if (!string.IsNullOrEmpty(display)) labels.Add(display);
            }
            if (entry.FindFeatureById("frozen") != null)
                labels.Add(LocHelper.GetLocalizedMechanic("item_feature_frozen"));
            else if (entry.FindFeatureById("iceCold") != null)
                labels.Add(LocHelper.GetLocalizedMechanic("item_feature_ice_cold"));
            else if (entry.FindFeatureById("chilled") != null)
                labels.Add(LocHelper.GetLocalizedMechanic("item_feature_chilled"));
            return labels.Count == 0 ? null : string.Join("/", labels);
        }
    }
}
