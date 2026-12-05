using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using Newtonsoft.Json;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Stored in the item payload tag. Keep field names and serializer defaults compatible with saved packs.
        private const int CurrentVersion = 1;

        private static readonly JsonSerializerSettings JsonSettings = new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            DefaultValueHandling = DefaultValueHandling.Ignore
        };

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

            internal void SetQuantity(SealedEntry entry, int quantity)
            {
                totalItemCount += Math.Max(0, quantity) - Math.Max(0, entry.Quantity);
                entry.Quantity = quantity;
            }

            internal void RemoveDepletedEntries() => entries.RemoveAll(entry => entry.Quantity <= 0);
        }

        internal sealed partial class SealedEntry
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
        }
    }
}
