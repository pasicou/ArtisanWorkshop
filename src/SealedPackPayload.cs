using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using Newtonsoft.Json;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Stored in the item payload tag. Keep field names and serializer defaults compatible with saved packs.
        private const int CurrentVersion = 2;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            DefaultValueHandling = DefaultValueHandling.Ignore
        };

        internal static int EntryCapacity(PackagingRecipe recipe, SealedEntry entry, bool allowFactory = true) =>
            recipe.UsesGridPacking ? GetOccupiedCells(entry, allowFactory) : 1;

        internal static bool TryGetCapacityUsed(PackagingRecipe recipe, SealedPayload payload, out int used, bool allowFactory = true)
        {
            used = 0;
            foreach (var entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                int cost = EntryCapacity(recipe, entry, allowFactory);
                long total = (long)used + (long)cost * entry.Quantity;
                if (cost <= 0 || total > int.MaxValue) return false;
                used = (int)total;
            }
            return true;
        }

        private static SealedPayload DecodePayload(string raw) =>
            JsonConvert.DeserializeObject<SealedPayload>(raw, JsonSettings);

        private static string EncodePayload(SealedPayload payload) =>
            JsonConvert.SerializeObject(payload, JsonSettings);

        private static string EncodeEntryKey(SealedEntry entry) =>
            JsonConvert.SerializeObject(entry, JsonSettings);

        internal sealed partial class SealedPayload
        {
            [JsonProperty("v")] public int Version = CurrentVersion;
            [JsonProperty("e")] private readonly List<SealedEntry> entries = new List<SealedEntry>();
            private int totalItemCount;

            internal IReadOnlyList<SealedEntry> Entries => entries;

            internal int TotalItemCount() => totalItemCount;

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

            internal void InsertBefore(SealedEntry next, SealedEntry entry)
            {
                entries.Insert(entries.IndexOf(next), entry);
                totalItemCount += Math.Max(0, entry.Quantity);
            }

            internal bool HasMachineOrder => entries.All(entry =>
                entry.Quantity <= 0 || entry.MachineOrder?.Count == entry.Quantity);

            internal IEnumerable<(SealedEntry entry, int position)> GetMachineOrder()
            {
                if (HasMachineOrder)
                {
                    var pieces = new List<(SealedEntry entry, int position)>();
                    foreach (var entry in entries)
                        if (entry.Quantity > 0)
                            foreach (int position in entry.MachineOrder) pieces.Add((entry, position));
                    pieces.Sort((left, right) => left.position.CompareTo(right.position));
                    return pieces;
                }

                // Legacy saves retain group order only.
                return GetGroupOrder();
            }

            private IEnumerable<(SealedEntry entry, int position)> GetGroupOrder()
            {
                int position = 0;
                foreach (var entry in entries)
                    for (int i = 0; i < entry.Quantity; i++)
                        yield return (entry, position++);
            }

            internal void AppendSelection(SealedPayload source, Func<SealedEntry, int, bool> keep)
            {
                int position = GetMachineOrder().Select(part => part.position).DefaultIfEmpty(-1).Max() + 1;
                var copies = new Dictionary<SealedEntry, SealedEntry>();
                var occurrences = new Dictionary<SealedEntry, int>();
                foreach (var part in source.GetMachineOrder())
                {
                    occurrences.TryGetValue(part.entry, out int occurrence);
                    occurrences[part.entry] = occurrence + 1;
                    if (!keep(part.entry, occurrence)) continue;
                    if (!copies.TryGetValue(part.entry, out var copy))
                    {
                        copy = part.entry.Copy(0);
                        copy.MachineOrder = new List<int>();
                        copies.Add(part.entry, copy);
                    }
                    copy.Quantity++;
                    copy.MachineOrder.Add(position++);
                }
                foreach (var entry in source.entries)
                    if (copies.TryGetValue(entry, out var copy)) AddEntry(copy);
            }

            internal void SetQuantity(SealedEntry entry, int quantity)
            {
                totalItemCount += Math.Max(0, quantity) - Math.Max(0, entry.Quantity);
                entry.Quantity = quantity;
            }

            internal void RemoveDepletedEntries() => entries.RemoveAll(entry => entry.Quantity <= 0);
        }

        internal sealed partial class SealedEntry
        {
            [JsonProperty("a")] public int OccupiedCells;

            internal SealedEntry Copy(int quantity)
            {
                var copy = (SealedEntry)MemberwiseClone();
                copy.Quantity = quantity;
                return copy;
            }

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
            [JsonProperty("mt")] public List<SealedTag> MachineTags;
            [JsonProperty("mc")] public MachineFields MachineTagCoverage;
            [JsonProperty("mo")] public List<int> MachineOrder;
            [JsonProperty("f")] public List<SealedFeature> Features;
            [JsonProperty("h")] public int StolenHeat;
            [JsonProperty("cl")] public int ContrabandLevel;
            [JsonProperty("ch")] public int ColdFlags;
            [JsonProperty("dn")] public string DisplayName;
            [JsonProperty("x")] public bool ExactState;
            [JsonProperty("all")] public bool FullTags;
            [JsonProperty("ic")] public string ItemClass;
            [JsonProperty("lf")] public int LabelOverrides;
            [JsonProperty("ms")] public SealedShape ModifiedShape;
            [JsonProperty("ox")] public int ModifiedXOrigin;
            [JsonProperty("oy")] public int ModifiedYOrigin;
            [JsonProperty("kids")] public string Descendants;
        }

        [Flags]
        internal enum MachineFields
        {
            Common = 1,
            Food = 2,
            LiquidParts = 4,
            Recycler = 8
        }

        internal sealed class SealedShape
        {
            [JsonProperty("w")] public int Width;
            [JsonProperty("h")] public int Height;
            [JsonProperty("d")] public string Data { get; set; }
            [JsonProperty("b")] public byte[] Cells;
            [JsonProperty("x")] public int X;
            [JsonProperty("y")] public int Y;
            [JsonProperty("o")] public int Orientation;
            [JsonProperty("f")] public bool Flipped;
            [JsonProperty("out")] public byte Outside;
        }

        internal sealed partial class SealedTag
        {
            [JsonProperty("k")] public string Key;
            [JsonProperty("en")] public bool Enabled;
            [JsonProperty("s")] public string StringValue;
            [JsonProperty("iv")] public int IntValue;
            [JsonProperty("fv")] public float FloatValue;
            [JsonProperty("lv")] public long LongValue;
            [JsonProperty("dv")] public double DoubleValue;
            [JsonProperty("bv")] public bool BoolValue;
            [JsonProperty("del")] public bool Removed;
            [JsonProperty("id")] public string Identifier;
            [JsonProperty("label")] public string Display;

            internal bool ValueEquals(SealedTag other)
            {
                if (other == null) return false;
                return Enabled == other.Enabled && Removed == other.Removed &&
                    Identifier == other.Identifier && Display == other.Display &&
                    StringValue == other.StringValue &&
                    IntValue == other.IntValue &&
                    FloatValue.Equals(other.FloatValue) &&
                    LongValue == other.LongValue &&
                    DoubleValue.Equals(other.DoubleValue) &&
                    BoolValue == other.BoolValue;
            }
        }

        internal sealed partial class SealedFeature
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
            [JsonProperty("rc")] private string LegacyRealId { get; set; }
            [JsonProperty("fc")] private string LegacyFakeId { get; set; }
            [JsonProperty("rm")] private int LegacyRealMod { get; set; }
            [JsonProperty("fm")] private int LegacyFakeMod { get; set; }
            [JsonProperty("rd")] private string LegacyRealDisplay { get; set; }
            [JsonProperty("fd")] private string LegacyFakeDisplay { get; set; }
            [JsonProperty("rcmp")] private int LegacyRealCompare { get; set; }
            [JsonProperty("fcmp")] private int LegacyFakeCompare { get; set; }
            [JsonProperty("ex")] public bool Exposed;
            [JsonProperty("di")] public bool Discovered;
            [JsonProperty("fmch")] public bool FeatureMatch;
            [JsonProperty("exp")] public bool Exposable;
            [JsonProperty("ph")] public bool PublicHidden;
            [JsonProperty("c1")] public int CustomInt1;
            [JsonProperty("dis")] public bool Disabled;
            [JsonProperty("xr")] public bool ExactState;
            [JsonProperty("ih")] public bool InitiallyHidden;
            [JsonProperty("ie")] public bool IsExposing;
            [JsonProperty("r")] public SealedCondition Real;
            [JsonProperty("f")] public SealedCondition Fake;

            internal string RealConditionId => ExactState ? Real?.Identifier : LegacyRealId;
            internal string FakeConditionId => ExactState ? Fake?.Identifier : LegacyFakeId;
            internal int RealConditionMod => ExactState ? Real?.ModValue ?? 0 : LegacyRealMod;
            internal int FakeConditionMod => ExactState ? Fake?.ModValue ?? 0 : LegacyFakeMod;
            internal string RealConditionDisplay => ExactState ? Real?.Display : LegacyRealDisplay;
            internal string FakeConditionDisplay => ExactState ? Fake?.Display : LegacyFakeDisplay;
            internal int RealConditionCompare => ExactState ? Real?.CompareValue ?? 0 : LegacyRealCompare;
            internal int FakeConditionCompare => ExactState ? Fake?.CompareValue ?? 0 : LegacyFakeCompare;
        }

        internal sealed class SealedCondition
        {
            [JsonProperty("d")] public string Display;
            [JsonProperty("i")] public string Identifier;
            [JsonProperty("v")] public int ModValue;
            [JsonProperty("vd")] public int ModValueDisplay;
            [JsonProperty("t")] public bool Transformative;
            [JsonProperty("ct")] public string Category;
            [JsonProperty("h")] public bool HiddenAsPublic;
            [JsonProperty("c")] public int CustomValue;
            [JsonProperty("a")] public string ActionId;
            [JsonProperty("cp")] public int CompareValue;
        }

        internal sealed class SealedChild
        {
            // Parent zero means the root; other parents are one-based indices earlier in this list.
            [JsonProperty("p")] public int Parent;
            [JsonProperty("s")] public int Slot;
            [JsonProperty("t")] public string InventoryType;
            [JsonProperty("l")] public bool BehindLock;
            [JsonProperty("e")] public SealedEntry Entry;
        }
    }
}
