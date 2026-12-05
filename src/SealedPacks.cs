using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    internal static class SealedPacks
    {
        internal const string PayloadTag = ModEntry.Id + "_sealed_payload";
        internal const string SealedSuffix = "_sealed";
        private const string BoughtPriceTag = "BOUGHT_PRICE_TAG";
        private const int CurrentVersion = 1;
        private const string PatchId = ModEntry.Id + ".sealed_packs";

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            DefaultValueHandling = DefaultValueHandling.Ignore
        };

        private static readonly HashSet<string> TransientTagExclusions = new HashSet<string>(StringComparer.Ordinal)
        {
            "IS_OWNED_TAG",
            "ALREADY_CONFRONTED_TAG",
            "JUST_SOLD_TAG",
            "STOLEN_TAG",
            "STOLEN_VALUE_INT",
            "CONTRABAND_ITEM_TAG",
            "CONTRABAND_LEVEL",
            "CHILLED_KEPT_COLD_TAG",
            "FROZEN_KEPT_FROZEN_TAG",
            "ICE_COLD_KEPT_TAG"
        };

        private static readonly ConditionalWeakTable<GameItem, CachedPayload> PayloadCache =
            new ConditionalWeakTable<GameItem, CachedPayload>();
        private static readonly ConditionalWeakTable<GameItem, BuyingState> BuyingStates =
            new ConditionalWeakTable<GameItem, BuyingState>();
        private static ConditionalWeakTable<GameItem, object> contrabandMarkupPacks =
            new ConditionalWeakTable<GameItem, object>();
        private static readonly Dictionary<string, FactoryBaseline> Baselines =
            new Dictionary<string, FactoryBaseline>(StringComparer.Ordinal);

        private static Harmony harmony;
        private static bool unpacking;
        [ThreadStatic] private static bool inFormalInspection;
        [ThreadStatic] private static int pendingInspectionExtraRepLoss;
        private static long loadStartTicks;
        private static float loadMaxFrame;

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
            internal string ShapeSignature;
            internal Dictionary<string, SealedTag> Tags;
        }

        internal sealed class SealedPayload
        {
            [JsonProperty("v")] public int Version = CurrentVersion;
            [JsonProperty("e")] private readonly List<SealedEntry> entries = new List<SealedEntry>();
            private int totalItemCount;
            private IReadOnlyList<SealedEntry> tooltipEntries;

            internal IReadOnlyList<SealedEntry> Entries => entries;

            internal int TotalItemCount() => totalItemCount;

            internal IReadOnlyList<SealedEntry> GetTooltipEntries()
            {
                if (tooltipEntries != null) return tooltipEntries;
                if (entries.Count < 2 || !entries.Exists(entry => entry.HasBoughtPriceTag()))
                    return tooltipEntries = entries;

                var grouped = new SealedPayload();
                var indexByKey = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var entry in entries)
                    AddOrMergeEntry(grouped, indexByKey, entry.CopyForTooltip());
                return tooltipEntries = grouped.Entries;
            }

            internal void InvalidateTooltipEntries() => tooltipEntries = null;

            [OnDeserialized]
            private void CountLoadedEntries(StreamingContext _)
            {
                totalItemCount = 0;
                foreach (SealedEntry entry in entries)
                    totalItemCount += Math.Max(0, entry.Quantity);
            }

            internal void AddEntry(SealedEntry entry)
            {
                entries.Add(entry);
                totalItemCount += Math.Max(0, entry.Quantity);
            }

            internal void SetQuantity(SealedEntry entry, int quantity)
            {
                totalItemCount += Math.Max(0, quantity) - Math.Max(0, entry.Quantity);
                entry.Quantity = quantity;
            }

            internal void RemoveDepletedEntries() => entries.RemoveAll(entry => entry.Quantity <= 0);
        }

        internal sealed class SealedEntry
        {
            [JsonProperty("q")] public int Quantity = 1;
            [JsonProperty("i")] public string Identifier;
            [JsonProperty("uc")] public int UnitCount = 1;
            [JsonProperty("n")] public string Name;
            [JsonProperty("sd")] public string ShortDescription;
            [JsonProperty("ft")] public string FlavorText;
            [JsonProperty("uv")] public long UnitValue;
            [JsonProperty("ubv")] public long UnitBaseValue;
            [JsonProperty("luv")] public long LateUnitValue;
            [JsonProperty("buv")] public long BackupUnitValue;
            [JsonProperty("cv")] public long ComplexValue;
            [JsonProperty("cpv")] public int ContainerPrice;
            [JsonProperty("sa")] public string SpriteAtlasPath;
            [JsonProperty("sp")] public string SpritePath;
            [JsonProperty("sh")] public SealedShape Shape;
            [JsonProperty("ty")] public List<string> ItemTypes;
            [JsonProperty("tg")] public List<SealedTag> Tags;
            [JsonProperty("f")] public List<SealedFeature> Features;
            [JsonProperty("h")] public int StolenHeat;
            [JsonProperty("cl")] public int ContrabandLevel;
            [JsonProperty("ch")] public int ColdFlags;
            [JsonProperty("dn")] public string DisplayName;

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
                var baseline = GetBaseline(Identifier);
                if (baseline?.Tags != null && baseline.Tags.TryGetValue(tag, out var baseTag))
                    return baseTag.StringValue ?? "";
                return "";
            }

            internal bool IsGameItemType(string type) => ItemTypes != null && ItemTypes.Contains(type);

            internal bool IsChillable() =>
                IsGameItemType("BREVAGE") || IsGameItemType("WATER_RATION") || Identifier == "bottled_water_premium";

            internal bool IsFreezable() => Identifier == "beis_icecream";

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

        internal sealed class SealedShape
        {
            [JsonProperty("w")] public int Width;
            [JsonProperty("h")] public int Height;
            [JsonProperty("d")] public string Data;
        }

        internal sealed class SealedTag
        {
            [JsonProperty("k")] public string Key;
            [JsonProperty("en")] public bool Enabled;
            [JsonProperty("s")] public string StringValue;
            [JsonProperty("iv")] public int IntValue;
            [JsonProperty("fv")] public float FloatValue;
            [JsonProperty("lv")] public long LongValue;
            [JsonProperty("dv")] public double DoubleValue;
            [JsonProperty("bv")] public bool BoolValue;

            internal bool ValueEquals(SealedTag other)
            {
                if (other == null) return false;
                return Enabled == other.Enabled &&
                    (StringValue ?? "") == (other.StringValue ?? "") &&
                    IntValue == other.IntValue &&
                    FloatValue.Equals(other.FloatValue) &&
                    LongValue == other.LongValue &&
                    DoubleValue.Equals(other.DoubleValue) &&
                    BoolValue == other.BoolValue;
            }
        }

        internal sealed class SealedFeature
        {
            [JsonProperty("id")] public string Id;
            [JsonProperty("cat")] public string Category;
            [JsonProperty("ft")] public int FeatureType;
            [JsonProperty("vs")] public int ValueStage;
            [JsonProperty("pd")] public string PublicDisplay;
            [JsonProperty("ad")] public string ActualDisplay;
            [JsonProperty("tl")] public string Tool;
            [JsonProperty("vm")] public int ValueModifier;
            [JsonProperty("pvm")] public int PreExposeValueModifier;
            [JsonProperty("upe")] public bool UsePreExposeValue;
            [JsonProperty("uc")] public bool UseCondition;
            [JsonProperty("rc")] public string RealConditionId;
            [JsonProperty("fc")] public string FakeConditionId;
            [JsonProperty("rm")] public int RealConditionMod;
            [JsonProperty("fm")] public int FakeConditionMod;
            [JsonProperty("rd")] public string RealConditionDisplay;
            [JsonProperty("fd")] public string FakeConditionDisplay;
            [JsonProperty("rcmp")] public int RealConditionCompare;
            [JsonProperty("fcmp")] public int FakeConditionCompare;
            [JsonProperty("ex")] public bool Exposed;
            [JsonProperty("di")] public bool Discovered;
            [JsonProperty("fmch")] public bool FeatureMatch;
            [JsonProperty("exp")] public bool Exposable;
            [JsonProperty("ph")] public bool PublicHidden;
            [JsonProperty("c1")] public int CustomInt1;
            [JsonProperty("dis")] public bool Disabled;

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
                patches.Patch(
                    AccessTools.Method(typeof(GameItem), nameof(GameItem.GetCurrentChildValue),
                        new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool) }),
                    postfix: Hook(nameof(AddSealedChildValue)), transpiler: Hook(nameof(ValueNestedSealedContents)));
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
            Baselines.Clear();
            contrabandMarkupPacks = new ConditionalWeakTable<GameItem, object>();
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(SealedPacks), name);

        internal static void BeginLoadTiming()
        {
            loadStartTicks = Stopwatch.GetTimestamp();
            loadMaxFrame = Time.unscaledDeltaTime;
        }

        internal static void LogLoadSummary()
        {
            if (loadStartTicks == 0 || !PlayerStore.HasInstance) return;
            long elapsedTicks = Stopwatch.GetTimestamp() - loadStartTicks;
            loadMaxFrame = Math.Max(loadMaxFrame, Time.unscaledDeltaTime);
            loadStartTicks = 0;

            int containerPacks = 0;
            int containerChildren = 0;
            int sealedPacks = 0;
            int sealedItems = 0;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(isOwn: false))
            {
                if (PackItemUse.TryGetContents(item, out var contents))
                {
                    containerPacks++;
                    containerChildren += contents.childItems.Count;
                }
                else if (TryGetPayload(item, out var payload))
                {
                    sealedPacks++;
                    sealedItems += payload.TotalItemCount();
                }
            }
            if (containerPacks > 0 || sealedPacks > 0)
            {
                double loadMs = elapsedTicks * 1000.0 / Stopwatch.Frequency;
                Debug.Log(FormattableString.Invariant(
                    $"[ArtisanWorkshop] LoadSummary containerPacks={containerPacks} containerChildren={containerChildren} sealedPacks={sealedPacks} sealedItems={sealedItems} loadMs={loadMs:F2} maxFrameMs={loadMaxFrame * 1000f:F2}"));
            }
        }

        internal static void InitSealedItem(GameItem pack)
        {
            pack.activateDefault = false;
            pack.mayActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.canActivateSlotItemFunc = (item, _, __) => CanUnpack(item);
            pack.onActivateSlotItemFunc = (item, _, __) => TryUnpack(item);
        }

        internal static bool IsRegisteredSealedId(string id) =>
            id != null && id.EndsWith(SealedSuffix, StringComparison.Ordinal) &&
            PackagingRecipe.FindByOutputId(id)?.SealedOutputId == id;

        internal static bool IsSealedPack(GameItem item) =>
            item != null && item.identifier != null &&
            item.identifier.EndsWith(SealedSuffix, StringComparison.Ordinal) &&
            item.IsTag(PayloadTag);

        internal static bool TryGetPayload(GameItem item, out SealedPayload payload)
        {
            payload = null;
            if (item == null || !item.IsTag(PayloadTag)) return false;
            string raw = item.GetTagReadonly(PayloadTag).GetString();
            if (string.IsNullOrEmpty(raw)) return false;

            if (PayloadCache.TryGetValue(item, out var cached) && string.Equals(cached.Raw, raw, StringComparison.Ordinal))
            {
                payload = cached.Payload;
                return payload != null;
            }

            try
            {
                payload = JsonConvert.DeserializeObject<SealedPayload>(raw, JsonSettings);
                if (payload == null) return false;
                if (cached == null)
                {
                    cached = new CachedPayload();
                    PayloadCache.Add(item, cached);
                }
                cached.Raw = raw;
                cached.Payload = payload;
                return true;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] Failed to parse sealed pack payload: " + error.Message);
                return false;
            }
        }

        internal static void WritePayload(GameItem pack, SealedPayload payload)
        {
            if (pack == null || payload == null) return;
            payload.InvalidateTooltipEntries();
            string raw = JsonConvert.SerializeObject(payload, JsonSettings);
            pack.ModifyTag(PayloadTag, tag => tag.Enable().SetString(raw), skipValidate: true);
            bool blendable = payload.Entries.Any(entry =>
                entry.Quantity > 0 && entry.HasTag(ChemicalHelper.BLENDABLE_TAG));
            if (blendable) pack.EnableTag(ChemicalHelper.BLENDABLE_TAG, skipValidate: true);
            else pack.DisableTag(ChemicalHelper.BLENDABLE_TAG, skipValidate: true);
            pack.SyncModifiedState();
            if (!PayloadCache.TryGetValue(pack, out var cached))
            {
                cached = new CachedPayload();
                PayloadCache.Add(pack, cached);
            }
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
            foreach (var entry in payload.Entries)
                if (entry.Quantity > 0 && entry.StolenHeat > highest) highest = entry.StolenHeat;
            return highest > 0 ? highest : -1;
        }

        internal static int GetMaxContrabandLevel(GameItem pack)
        {
            if (!TryGetPayload(pack, out var payload)) return 0;
            int highest = 0;
            foreach (var entry in payload.Entries)
                if (entry.Quantity > 0 && entry.ContrabandLevel > highest) highest = entry.ContrabandLevel;
            return highest;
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

        internal static SealedPayload BuildPayloadFromItems(IEnumerable<GameItem> items)
        {
            var payload = new SealedPayload();
            var indexByKey = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (GameItem item in items)
            {
                if (item == null) continue;
                var entry = CaptureEntry(item, 1);
                AddOrMergeEntry(payload, indexByKey, entry);
            }
            return payload;
        }

        internal static void AddOrMergeEntry(SealedPayload payload, Dictionary<string, int> indexByKey, SealedEntry entry)
        {
            if (entry == null || entry.Quantity <= 0) return;
            int qty = entry.Quantity;
            entry.Quantity = 1;
            string key = JsonConvert.SerializeObject(entry, JsonSettings);
            entry.Quantity = qty;

            if (indexByKey.TryGetValue(key, out int idx))
            {
                SealedEntry existing = payload.Entries[idx];
                payload.SetQuantity(existing, existing.Quantity + qty);
            }
            else
            {
                indexByKey.Add(key, payload.Entries.Count);
                payload.AddEntry(entry);
            }
        }

        internal static SealedEntry CaptureEntry(GameItem item, int quantity)
        {
            var baseline = GetBaseline(item.identifier);
            var entry = new SealedEntry
            {
                Quantity = quantity,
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

            if (baseline == null || item.name != baseline.Name) entry.Name = item.name;
            if (baseline == null || item.shortDescription != baseline.ShortDescription) entry.ShortDescription = item.shortDescription;
            if (baseline == null || item.flavorText != baseline.FlavorText) entry.FlavorText = item.flavorText;
            if (baseline == null || item.spriteAtlasPath != baseline.SpriteAtlasPath || item.spritePath != baseline.SpritePath)
            {
                entry.SpriteAtlasPath = item.spriteAtlasPath;
                entry.SpritePath = item.spritePath;
            }

            if (item.shape != null)
            {
                string sig = BuildShapeSignature(item.shape);
                if (baseline == null || sig != baseline.ShapeSignature)
                {
                    entry.Shape = new SealedShape
                    {
                        Width = item.shape.width,
                        Height = item.shape.height,
                        Data = sig
                    };
                }
            }

            if (item.itemTypes != null)
            {
                var types = item.itemTypes.Where(t => !string.IsNullOrEmpty(t)).Distinct(StringComparer.Ordinal).ToList();
                types.Sort(StringComparer.Ordinal);
                entry.ItemTypes = types;
            }

            // Capture tag diffs vs factory baseline (deterministic sorted key order for reliable merging).
            if (item.state?.dict != null)
            {
                var diffs = new List<SealedTag>();
                var keys = item.state.dict.Keys.OrderBy(k => k, StringComparer.Ordinal);
                foreach (string key in keys)
                {
                    if (TransientTagExclusions.Contains(key)) continue;
                    TagState state = item.state.dict[key];
                    var captured = CaptureTag(key, state);
                    if (baseline?.Tags != null && baseline.Tags.TryGetValue(key, out var baseTag) && captured.ValueEquals(baseTag))
                        continue;
                    diffs.Add(captured);
                }
                if (baseline?.Tags != null)
                {
                    foreach (var pair in baseline.Tags.OrderBy(p => p.Key, StringComparer.Ordinal))
                    {
                        if (TransientTagExclusions.Contains(pair.Key)) continue;
                        if (item.state.dict.ContainsKey(pair.Key)) continue;
                        if (pair.Value.Enabled)
                            diffs.Add(new SealedTag { Key = pair.Key, Enabled = false });
                    }
                }
                if (diffs.Count > 0) entry.Tags = diffs;
            }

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

        private static bool IsTransientFeature(ItemFeature feature) =>
            feature.featureType == ItemFeature.FeatureType.Event ||
            feature.featureType == ItemFeature.FeatureType.Temporary ||
            feature.featureType == ItemFeature.FeatureType.TemporaryBuying ||
            feature.featureType == ItemFeature.FeatureType.TemporarySelling ||
            feature.featureType == ItemFeature.FeatureType.ClientTemporary ||
            feature.category == "contrabandMarkUp";

        private static SealedTag CaptureTag(string key, TagState state) => new SealedTag
        {
            Key = key,
            Enabled = state.IsEnabled(),
            StringValue = string.IsNullOrEmpty(state.valueString) ? null : state.valueString,
            IntValue = state.valueInt,
            FloatValue = state.valueFloat,
            LongValue = state.valueLong,
            DoubleValue = state.valueDouble,
            BoolValue = state.valueBool
        };

        private static SealedFeature CaptureFeature(ItemFeature f)
        {
            int fakeMod = f.GetFakeValueModifier();
            int curMod = f.GetCurrentValueMod();
            bool usePre = !f.useCondition && (f.IsExposed() ? fakeMod != 0 : (fakeMod != 0 && curMod == fakeMod));
            var sf = new SealedFeature
            {
                Id = f.identifier,
                Category = f.category,
                FeatureType = (int)f.featureType,
                ValueStage = (int)f.valueStage,
                PublicDisplay = f.useCondition ? null : f.GetBaseFakeDisplay(),
                ActualDisplay = f.useCondition ? null : f.GetBaseRealDisplay(),
                Tool = string.IsNullOrEmpty(f.GetToolNeeded()) ? null : f.GetToolNeeded(),
                ValueModifier = f.useCondition ? 0 : f.GetActualValueModifier(),
                PreExposeValueModifier = f.useCondition ? 0 : fakeMod,
                UsePreExposeValue = usePre,
                UseCondition = f.useCondition,
                Exposed = f.IsExposed(),
                Discovered = f.IsFeatureDiscovered(),
                FeatureMatch = f.isFeatureMatch,
                Exposable = f.isExposable,
                PublicHidden = f.isPublicHidden,
                CustomInt1 = f.customIntValue1,
                Disabled = f.isDisabled
            };
            if (f.useCondition)
            {
                if (f.realCondition != null)
                {
                    sf.RealConditionId = f.realCondition.identifier;
                    sf.RealConditionMod = f.realCondition.modValue;
                    sf.RealConditionDisplay = f.realCondition.display;
                    sf.RealConditionCompare = f.realCondition.compareValue;
                }
                if (f.fakeCondition != null)
                {
                    sf.FakeConditionId = f.fakeCondition.identifier;
                    sf.FakeConditionMod = f.fakeCondition.modValue;
                    sf.FakeConditionDisplay = f.fakeCondition.display;
                    sf.FakeConditionCompare = f.fakeCondition.compareValue;
                }
            }
            return sf;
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
                var tags = new Dictionary<string, SealedTag>(StringComparer.Ordinal);
                if (sample.state?.dict != null)
                {
                    foreach (var pair in sample.state.dict)
                    {
                        if (TransientTagExclusions.Contains(pair.Key)) continue;
                        tags[pair.Key] = CaptureTag(pair.Key, pair.Value);
                    }
                }
                var baseline = new FactoryBaseline
                {
                    Name = sample.name,
                    ShortDescription = sample.shortDescription,
                    FlavorText = sample.flavorText,
                    SpriteAtlasPath = sample.spriteAtlasPath,
                    SpritePath = sample.spritePath,
                    ShapeSignature = sample.shape != null ? BuildShapeSignature(sample.shape) : null,
                    Tags = tags
                };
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

        private static string BuildShapeSignature(GridShape shape)
        {
            int w = shape.width;
            int h = shape.height;
            var chars = new char[w * h];
            int idx = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    chars[idx++] = shape.GetLocal(x, y) != 0 ? '1' : '0';
            return new string(chars);
        }

        internal static GameItem InstantiateEntry(SealedEntry entry, bool isOwned = true)
        {
            GameItem item = DirectoryMaster.Item(entry.Identifier, isOwned);
            if (item == null) return null;

            bool restored = false;
            try
            {
                RestoreEntryState(item, entry);
                restored = true;
                return item;
            }
            finally
            {
                if (!restored) item.Destroy();
            }
        }

        private static void RestoreEntryState(GameItem item, SealedEntry entry)
        {
            item.unitCount = Math.Max(1, entry.UnitCount);
            if (entry.Name != null) item.name = entry.Name;
            if (entry.ShortDescription != null) item.shortDescription = entry.ShortDescription;
            if (entry.FlavorText != null) item.flavorText = entry.FlavorText;
            item.unitValue = entry.UnitValue;
            item.unitBaseValue = entry.UnitBaseValue;
            item.lateUnitValue = entry.LateUnitValue;
            item.backupUnitValue = entry.BackupUnitValue;

            if (!string.IsNullOrEmpty(entry.SpriteAtlasPath) && !string.IsNullOrEmpty(entry.SpritePath))
                item.SetSprite(entry.SpriteAtlasPath, entry.SpritePath);

            if (entry.Shape != null && entry.Shape.Width > 0 && entry.Shape.Height > 0 &&
                !string.IsNullOrEmpty(entry.Shape.Data) &&
                entry.Shape.Data.Length == entry.Shape.Width * entry.Shape.Height)
            {
                item.SetShape(new GridShapeBuilder().SetData(entry.Shape.Data, entry.Shape.Width));
            }

            if (entry.ItemTypes != null)
                item.itemTypes = new List<string>(entry.ItemTypes);

            if (entry.Tags != null)
            {
                foreach (var t in entry.Tags)
                {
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

            if (entry.StolenHeat > 0)
                StolenHelper.SetHeat(item, entry.StolenHeat);
            else
                StolenHelper.RemoveStolenStatus(item);

            if (entry.ContrabandLevel > 0)
            {
                ContrabandHelper.InitContrabandItem(item, entry.ContrabandLevel);
                PermitHelper.OnNewItemCreated(item);
            }
            else if (ContrabandHelper.IsContraband(item))
            {
                ContrabandHelper.RemoveContrabandStatus(item);
            }

            if ((entry.ColdFlags & 1) != 0) item.EnableTag("CHILLED_KEPT_COLD_TAG", skipValidate: true);
            else item.DisableTag("CHILLED_KEPT_COLD_TAG", skipValidate: true);
            if ((entry.ColdFlags & 2) != 0) item.EnableTag("FROZEN_KEPT_FROZEN_TAG", skipValidate: true);
            else item.DisableTag("FROZEN_KEPT_FROZEN_TAG", skipValidate: true);
            if ((entry.ColdFlags & 4) != 0) item.EnableTag("ICE_COLD_KEPT_TAG", skipValidate: true);
            else item.DisableTag("ICE_COLD_KEPT_TAG", skipValidate: true);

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

            item.ValidateShapeState();
        }

        private static ItemFeature RestoreFeature(SealedFeature sf)
        {
            var feature = new ItemFeature((ItemFeature.FeatureType)sf.FeatureType)
            {
                identifier = sf.Id ?? "",
                category = sf.Category ?? "",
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

        internal static bool CanUnpack(GameItem pack) => TryGetUnpackablePayload(pack, out _);

        private static bool TryGetUnpackablePayload(GameItem pack, out SealedPayload payload)
        {
            payload = null;
            return ModEntry.Enabled && !SaveManager.IsDecoding && !unpacking && pack != null &&
                !(pack is GameItemElement element && element.IsDestroyed()) &&
                !pack.forceDisableActivate && pack.parentInventory != null &&
                GeneralHelper.IsItemEffectivelyOwned(pack) &&
                TryGetPayload(pack, out payload) && payload.TotalItemCount() > 0;
        }

        internal static void TryUnpack(GameItem pack)
        {
            if (!TryGetUnpackablePayload(pack, out var payload)) return;
            long started = Stopwatch.GetTimestamp();

            var destinations = BuildDestinations(pack);
            if (destinations.Count == 0)
            {
                WorkshopDiagnostics.Record($"sealed unpack blocked id={pack.identifier} reason=no-destination");
                return;
            }

            var created = new List<GameItem>(payload.TotalItemCount());
            bool committed = false;
            unpacking = true;
            try
            {
                foreach (SealedEntry entry in payload.Entries)
                {
                    for (int i = 0; i < entry.Quantity; i++)
                    {
                        GameItem item = InstantiateEntry(entry, isOwned: true);
                        if (item == null)
                        {
                            WorkshopDiagnostics.Record($"sealed unpack rolled back id={pack.identifier} reason=missing-item");
                            return;
                        }
                        created.Add(item);
                        if (!TryPlaceItem(destinations, item))
                        {
                            WorkshopDiagnostics.Record($"sealed unpack rolled back id={pack.identifier} reason=no-space");
                            return;
                        }
                    }
                }

                committed = true;
                pack.Destroy();
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record($"sealed unpack exception id={pack.identifier} type={error.GetType().Name}");
                Debug.LogWarning("[ArtisanWorkshop] Sealed unpack failed: " + error.Message);
                return;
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

            AudioManager.Instance?.TryPlayOne(pack.soundContainerOpen, pack.soundActivate);
            OverlayHandler.current?.UpdateInventoryStateUI();

            double unpackMs = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            WorkshopDiagnostics.Record($"sealed unpack id={pack.identifier} contents={created.Count}");
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Unpack mode=sealed id={pack.identifier} items={created.Count} entries={payload.Entries.Count} unpackMs={unpackMs:F2} frameMs={Time.unscaledDeltaTime * 1000f:F2}"));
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
                if (!PackagingMachine.CanMoveWholeItem(slot, item) || slot.inventory == null || slot.itemGridShape == null)
                    continue;
                int count = item.unitCount;
                if (slot.TryAcceptOnce(count) == count && ReferenceEquals(item.parentInventory, slot.inventory))
                    return true;
            }
            return false;
        }

        // --- Valuation ---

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

        private static void AddSealedChildValue(GameItem __instance, bool useMarkup, bool includeEvents,
            bool forceMarkup, bool inheritClientMods, ref int __result)
        {
            if (!ModEntry.Enabled || !IsSealedPack(__instance)) return;
            long extraMarketMod = inheritClientMods ? __instance.GetInheritableClientMarketMod() : 0L;
            __result += (int)GetSealedContentsValue(__instance, useMarkup, includeEvents, forceMarkup, extraMarketMod);
        }

        private static IEnumerable<CodeInstruction> ValueNestedSealedContents(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var getValue = AccessTools.Method(typeof(GameItem), nameof(GameItem.GetCurrentValue),
                new[] { typeof(bool), typeof(bool), typeof(bool), typeof(bool), typeof(long) });
            var calls = code.Where(instruction => instruction.Calls(getValue)).ToArray();
            if (calls.Length != 1)
            {
                Debug.LogWarning("[ArtisanWorkshop] Native child valuation changed; nested sealed valuation is unavailable.");
                return code;
            }
            calls[0].opcode = OpCodes.Call;
            calls[0].operand = AccessTools.Method(typeof(SealedPacks), nameof(GetNestedItemValue));
            return code;
        }

        private static long GetNestedItemValue(GameItem child, bool useMarkup, bool withChild, bool includeEvents,
            bool forceMarkup, long extraMarketMod)
        {
            long value = child.GetCurrentValue(useMarkup, withChild, includeEvents, forceMarkup, extraMarketMod);
            if (ModEntry.Enabled && !withChild && IsSealedPack(child))
                value += GetSealedContentsValue(child, useMarkup, includeEvents, forceMarkup, extraMarketMod);
            return value;
        }

        private static long GetSealedContentsValue(GameItem pack, bool useMarkup, bool includeEvents, bool forceMarkup,
            long extraMarketMod)
        {
            if (!TryGetPayload(pack, out var payload) || payload.Entries.Count == 0) return 0L;
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(pack, out _);
            bool applyStolenDiscount = !GeneralHelper.IsItemOwned(pack) && IsBuyingStolenDiscountActive(pack);
            bool applyRetailMarkup = forceMarkup || (useMarkup && pack.IsApplyMarkUp());
            List<StoreEvent> activeEvents = includeEvents && StoreStation.Instance?.storeEventManager != null
                ? StoreStation.Instance.storeEventManager.GetActiveEvents()
                : null;

            long total = 0L;
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.HasTag("ITEM_BEHIND_LOCK_TAG")) continue;
                long unitVal = EvaluateEntryValue(entry, activeEvents, applyRetailMarkup, extraMarketMod,
                    applyContrabandMarkup, applyStolenDiscount);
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
            long total = 0L;
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                total += EvaluateEntryValue(entry, activeEvents, applyRetailMarkup: false, extraMarketMod: 0L,
                    applyContrabandMarkup, applyStolenDiscount: false) * entry.Quantity;
            }
            return total;
        }

        private static long EvaluateEntryValue(SealedEntry entry, List<StoreEvent> activeEvents,
            bool applyRetailMarkup, long extraMarketMod, bool applyContrabandMarkup, bool applyStolenDiscount)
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

            bool hasRetailMarkupFeature = false;
            if (entry.Features != null)
            {
                foreach (SealedFeature f in entry.Features)
                {
                    if (f.Disabled || (ItemFeature.FeatureType)f.FeatureType == ItemFeature.FeatureType.Event) continue;
                    if (f.Id == "retailMarkUp") hasRetailMarkupFeature = true;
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

            if (applyStolenDiscount && entry.StolenHeat > 0)
            {
                ThiefPackOffers.GetStolenTier(entry.StolenHeat, out _, out int stolenDiscount);
                marketMult += stolenDiscount;
            }

            marketMult += extraMarketMod;

            double innateAdjusted = Math.Max(0.0, totalBase * (1.0 + innateMult / 100.0));
            double marketFactor = Math.Max(0.0, 1.0 + marketMult / 100.0);
            long value = (long)Math.Round(((innateAdjusted + entry.ContainerPrice) * marketFactor + entry.LateUnitValue) * finalFactor);
            return GameItem.CheckValueSafe(value);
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

        // --- Customer Buying, Refusal, Inspection & Post-Sale ---

        private static void CheckSealedClientRefusal(StoreClient __instance, GameItem __0, bool __1, ref bool __result)
        {
            if (__result || __1 || !ModEntry.Enabled || __0 == null || LockHelper.IsCurrentlyLocked(__0)) return;
            if (TryGetPayload(__0, out var payload) && payload.TotalItemCount() > 0)
            {
                PackTradeTiming.Begin(__instance, __0);
                __result = !ClientBuysAllEntries(__instance, payload);
            }
        }

        private static bool ClientBuysAllEntries(StoreClient client, SealedPayload payload)
        {
            if (client == null || payload == null || payload.TotalItemCount() <= 0) return false;
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                if (!ClientBuysEntry(client, entry)) return false;
            }
            return true;
        }

        private static bool ClientBuysEntry(StoreClient client, SealedEntry entry)
        {
            // Match the ordinary container path using one native item per distinct payload entry.
            GameItem probe = null;
            long start = Stopwatch.GetTimestamp();
            long restored = start;
            try
            {
                probe = InstantiateEntry(entry, isOwned: true);
                restored = Stopwatch.GetTimestamp();
                return probe != null && client.IsClientBuyingThisItem(probe);
            }
            finally
            {
                long decided = Stopwatch.GetTimestamp();
                if (restored == start && probe == null) restored = decided;
                try { probe?.Destroy(); }
                finally { PackTradeTiming.AddProbe(start, restored, decided, Stopwatch.GetTimestamp()); }
            }
        }

        private static bool CanClientExposeSealedFeature(StoreClient client, SealedFeature sf)
        {
            if (client?.canClientExposeFeature == null || sf.Disabled || sf.Exposed || sf.IsMatchEffective())
                return false;
            if (sf.UseCondition && !sf.IsRealCheaperEffective()) return false;
            if (!sf.UseCondition && (!sf.Exposable || sf.IsRealCheaperEffective())) return false;

            var probeFeature = RestoreFeature(sf);
            return client.CanClientExposeThisFeature(probeFeature);
        }

        private static void CheckSealedClientCanExpose(StoreClient __instance, GameItem __0, ref bool __result)
        {
            if (__result || !ModEntry.Enabled || __0 == null || LockHelper.IsCurrentlyLocked(__0)) return;
            if (!TryGetPayload(__0, out var payload)) return;

            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.Features == null) continue;
                foreach (var sf in entry.Features)
                {
                    if (CanClientExposeSealedFeature(__instance, sf))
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
            if (!ModEntry.Enabled || PlayerStore.Instance?.currentClientInstance == null) return;
            StoreClient client = PlayerStore.Instance.currentClientInstance.GetClientBlueprint();
            if (client != null && client.IsClientBuyingThisItem(targetItem))
                ExposeSealedPackFeatures(client, targetItem);
        }

        private static void ExposeSealedPackFeatures(StoreClient client, GameItem pack)
        {
            if (!ModEntry.Enabled || client == null || pack == null || LockHelper.IsCurrentlyLocked(pack)) return;
            if (!TryGetPayload(pack, out var payload)) return;

            var revealed = new SealedPayload { Version = payload.Version };
            var confrontations = new List<Dialogue>();
            bool isOwned = GeneralHelper.IsItemOwned(pack);
            foreach (var entry in payload.Entries)
            {
                revealed.AddEntry(RevealEntry(client, entry, isOwned, confrontations));
            }
            if (confrontations.Count == 0) return;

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

        private static SealedEntry RevealEntry(StoreClient client, SealedEntry entry, bool isOwned,
            List<Dialogue> confrontations)
        {
            if (entry.Quantity <= 0 || entry.Features == null) return entry;

            GameItem probe = null;
            bool changed = false;
            try
            {
                foreach (var saved in entry.Features)
                {
                    if (!CanClientExposeSealedFeature(client, saved)) continue;
                    probe ??= InstantiateEntry(entry, isOwned);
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

        private static void CheckSealedSold(PlayerStore __instance, GameItem item, StoreClient currentClient) =>
            CheckSealedSoldContents(__instance.secData, item, currentClient, isBarter: false);

        internal static void CheckSealedSoldContents(SecData secData, GameItem item, StoreClient currentClient,
            bool isBarter)
        {
            if (!ModEntry.Enabled || item == null || !TryGetPayload(item, out var payload)) return;

            bool isVending = currentClient == null;
            long extraMarketMod = item.GetInheritableClientMarketMod();
            bool applyContrabandMarkup = contrabandMarkupPacks.TryGetValue(item, out _);
            bool applyRetailMarkup = item.IsApplyMarkUp() || isVending;
            double outerFinalFactor = PackCompatibility.ComputeFinalFactor(item, skipEventFeatures: isVending);
            List<StoreEvent> activeEvents = !isVending && StoreStation.Instance?.storeEventManager != null
                ? StoreStation.Instance.storeEventManager.GetActiveEvents()
                : null;

            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                long preFinal = EvaluateEntryValue(entry, activeEvents, applyRetailMarkup, extraMarketMod,
                    applyContrabandMarkup, applyStolenDiscount: false);
                int entrySoldValue = (int)GameItem.CheckValueSafe((long)Math.Round(preFinal * outerFinalFactor));
                GameItem probe = null;
                try
                {
                    probe = InstantiateEntry(entry, isOwned: false);
                    if (probe == null) continue;
                    PackCompatibility.SetActiveSealedProbe(probe, entrySoldValue);
                    for (int i = 0; i < entry.Quantity; i++)
                    {
                        if (!isBarter) StoreReputation.CheckSoldNaloxgone(probe);
                        secData.CheckSoldContraband(probe, currentClient);
                        secData.CheckSoldDirtyWater(probe, currentClient);
                        if (!isBarter)
                        {
                            secData.CheckSoldEndangermentItem(probe, currentClient);
                            AmmoBoxHelper.CheckSoldAmmoBox(probe, currentClient);
                        }
                    }
                }
                finally
                {
                    PackCompatibility.ClearActiveSealedProbe();
                    probe?.Destroy();
                }
            }
        }

        private static void MarkSealedStolenOrContrabandSale(GameItem gameItem)
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance || gameItem == null ||
                !TryGetPayload(gameItem, out var payload)) return;

            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                if (entry.StolenHeat > 0 || entry.ContrabandLevel > 0)
                {
                    PlayerStore.Instance.soldStolenOrContrabandThisRun = true;
                    return;
                }
            }
        }

        // --- Overnight Stolen Heat Decay & Formal Inspection ---

        private static void CoolSealedStolenHeat(GameItem item)
        {
            if (!ModEntry.Enabled || item == null || !TryGetPayload(item, out var payload)) return;

            bool changed = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || entry.StolenHeat <= 0) continue;
                int reduction = 18;
                switch (entry.ContrabandLevel)
                {
                    case 1: reduction -= 2; break;
                    case 2: reduction -= 4; break;
                    case 3: reduction -= 6; break;
                    case 4: reduction -= 8; break;
                }
                int next = entry.StolenHeat - reduction;
                entry.StolenHeat = next <= 0 ? 0 : next;
                changed = true;
            }
            if (changed) WritePayload(item, payload);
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
            if (!ModEntry.Enabled || contraband == null || __result != "CONTRABAND_LEVEL_NONE") return;
            foreach (GameItem item in contraband)
            {
                if (GetMaxStolenHeat(item) > 0)
                {
                    __result = "STOLEN_TAG";
                    return;
                }
            }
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
                    if (entry.Quantity <= 0 || (entry.ContrabandLevel <= 0 && entry.StolenHeat <= 0)) continue;
                    entryFineSum += Math.Max(0L, entry.UnitValue) * entry.Quantity;
                    int perItemRep = 1 + Math.Max(0, entry.ContrabandLevel);
                    if (entry.StolenHeat > 0)
                    {
                        long baseVal = Math.Max(0L, entry.UnitValue + entry.ComplexValue + entry.ContainerPrice);
                        if (baseVal > 17)
                            perItemRep += baseVal >= 140 ? 4 : baseVal >= 85 ? 3 : baseVal >= 50 ? 2 : 1;
                    }
                    entryRepSum += perItemRep * entry.Quantity;
                }

                if (entryFineSum > 0L)
                {
                    long delta = entryFineSum - Math.Max(0L, item.unitValue);
                    if (delta > 0L) __result += (int)delta;
                }

                if (inFormalInspection && entryRepSum > 0)
                {
                    int shellRep = 1 + ContrabandHelper.GetContrabandLevel(item);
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
                    if (entry.Quantity > 0 && entry.ContrabandLevel > 0)
                        entrySum += Math.Max(0L, entry.UnitValue) * entry.Quantity;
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
            if (!ModEntry.Enabled || item == null || !TryGetPayload(item, out var payload)) return;
            bool changed = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || !entry.IsChillable()) continue;
                entry.ColdFlags = (entry.ColdFlags & ~4) | 1;
                entry.RemoveFeatureById("iceCold");
                if (entry.FindFeatureById("chilled") == null)
                {
                    if (entry.Features == null) entry.Features = new List<SealedFeature>();
                    entry.Features.Add(CaptureFeature(MachineFridge.CreateChilledFeature()));
                }
                changed = true;
            }
            if (changed) WritePayload(item, payload);
        }

        private static void FreezeSealedPack(GameItem item)
        {
            if (!ModEntry.Enabled || item == null || !TryGetPayload(item, out var payload)) return;
            bool changed = false;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0 || !entry.IsFreezable()) continue;
                entry.ColdFlags |= 2;
                if (entry.FindFeatureById("frozen") == null)
                {
                    if (entry.Features == null) entry.Features = new List<SealedFeature>();
                    entry.Features.Add(CaptureFeature(MachineFridge.CreateFrozenFeature()));
                }
                changed = true;
            }
            if (changed) WritePayload(item, payload);
        }

        private static void ClearSealedColdMarkers()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem())
            {
                if (!TryGetPayload(item, out var payload)) continue;
                bool changed = false;
                foreach (var entry in payload.Entries)
                {
                    if (entry.ColdFlags != 0)
                    {
                        entry.ColdFlags = 0;
                        changed = true;
                    }
                }
                if (changed) WritePayload(item, payload);
            }
        }

        private static void ExpireSealedColdFeatures()
        {
            if (!ModEntry.Enabled || !PlayerStore.HasInstance) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem())
            {
                if (!TryGetPayload(item, out var payload)) continue;
                bool changed = false;
                foreach (var entry in payload.Entries)
                {
                    if ((entry.ColdFlags & 1) != 0)
                    {
                        entry.ColdFlags &= ~1;
                        changed = true;
                    }
                    else if (entry.FindFeatureById("chilled") != null)
                    {
                        entry.RemoveFeatureById("chilled");
                        changed = true;
                    }

                    if ((entry.ColdFlags & 2) != 0)
                    {
                        entry.ColdFlags &= ~2;
                        changed = true;
                    }
                    else if (entry.FindFeatureById("frozen") != null)
                    {
                        entry.RemoveFeatureById("frozen");
                        changed = true;
                    }

                    if ((entry.ColdFlags & 4) != 0)
                    {
                        entry.ColdFlags &= ~4;
                        changed = true;
                    }
                    else if (entry.FindFeatureById("iceCold") != null)
                    {
                        entry.RemoveFeatureById("iceCold");
                        changed = true;
                    }
                }
                if (changed) WritePayload(item, payload);
            }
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
            if (!ModEntry.Enabled || __0 <= 0 || string.IsNullOrEmpty(__1) || EmporiumEntry.Instance == null)
                return;

            string restrictedTag = RestrictedTagForLevel(__0);
            if (restrictedTag == null) return;

            foreach (GameItem item in EmporiumEntry.Instance.GetAllOwnedItems())
            {
                if (!TryGetPayload(item, out var payload)) continue;
                bool changed = false;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0 || entry.ContrabandLevel != __0) continue;
                    if (!IsEntryCoveredByPermit(entry, __1)) continue;

                    entry.ContrabandLevel = 0;
                    if (entry.ItemTypes == null) entry.ItemTypes = new List<string>();
                    entry.ItemTypes.Remove("CONTRABAND");
                    if (!entry.ItemTypes.Contains(restrictedTag)) entry.ItemTypes.Add(restrictedTag);
                    changed = true;
                }
                if (changed) WritePayload(item, payload);
            }
        }

        private static void RevokeSealedPermitsByType(int __0, string __1)
        {
            if (!ModEntry.Enabled || __0 <= 0 || string.IsNullOrEmpty(__1) || EmporiumEntry.Instance == null)
                return;

            string restrictedTag = RestrictedTagForLevel(__0);
            if (restrictedTag == null) return;

            foreach (GameItem item in EmporiumEntry.Instance.GetAllOwnedItems())
            {
                if (!TryGetPayload(item, out var payload)) continue;
                bool changed = false;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0 || entry.ItemTypes == null || !entry.ItemTypes.Contains(restrictedTag)) continue;
                    if (!IsEntryCoveredByPermit(entry, __1)) continue;

                    entry.ItemTypes.Remove(restrictedTag);
                    entry.ContrabandLevel = __0;
                    if (!entry.ItemTypes.Contains("CONTRABAND")) entry.ItemTypes.Add("CONTRABAND");
                    changed = true;
                }
                if (changed) WritePayload(item, payload);
            }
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
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                var inj = entry.FindFeatureByCategory("CATEGORY_GENUINE_INJECTOR");
                if (inj != null && inj.UseCondition && inj.RealConditionId != "genuineInjector" && !inj.IsMatchEffective())
                {
                    __result = true;
                    return;
                }
                if (entry.HasTag("CHEMICAL_PRODUCT_TAG"))
                {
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
        }

        // --- Tooltip Summary ---

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || item == null) return;
            if (!TryGetPayload(item, out var payload) || payload.Entries.Count == 0)
            {
                if (!IsRegisteredSealedId(item.identifier)) return;
                builder.AddLine(Loc.Get("tooltip_sealed_missing", "这个密封包没有可恢复的内货。",
                    "This sealed pack has no recoverable contents."),
                    color: RenderHandler.ColorPalette.LightCyan);
                return;
            }

            int total = payload.TotalItemCount();
            bool cjk = Loc.IsCjk;
            var entries = payload.GetTooltipEntries();
            var parts = new List<string>(entries.Count);
            foreach (var entry in entries)
            {
                if (entry.Quantity <= 0) continue;
                string name = !string.IsNullOrEmpty(entry.DisplayName) ? entry.DisplayName : entry.Identifier;
                string grade = DescribeEntryCondition(entry);
                if (cjk)
                {
                    parts.Add(string.IsNullOrEmpty(grade)
                        ? $"{name} ×{entry.Quantity}"
                        : $"{name}（{grade}）×{entry.Quantity}");
                }
                else
                {
                    parts.Add(string.IsNullOrEmpty(grade)
                        ? $"{name} x{entry.Quantity}"
                        : $"{name} ({grade}) x{entry.Quantity}");
                }
            }
            string summary = string.Join(cjk ? "，" : ", ", parts);

            builder.AddLine(Loc.Format("tooltip_sealed_contents", "密封内货（共 {0} 件）：{1}",
                "Sealed contents ({0}): {1}", total, summary),
                color: RenderHandler.ColorPalette.LightCyan);
        }

        private static string DescribeEntryCondition(SealedEntry entry)
        {
            if (entry.Features == null) return null;
            var labels = new List<string>();
            var purity = entry.FindFeatureByCategory("CATEGORY_CHEMICAL_PURITY");
            if (purity != null)
            {
                string display = purity.Exposed ? purity.RealConditionDisplay : purity.FakeConditionDisplay;
                if (!string.IsNullOrEmpty(display)) labels.Add(display);
            }
            if (entry.FindFeatureById("frozen") != null)
                labels.Add(LocHelper.GetLocalizedMechanic("item_feature_frozen"));
            else if (entry.FindFeatureById("chilled") != null)
                labels.Add(LocHelper.GetLocalizedMechanic("item_feature_chilled"));
            return labels.Count == 0 ? null : string.Join("/", labels);
        }
    }
}
