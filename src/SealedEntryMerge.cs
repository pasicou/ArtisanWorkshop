using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        private const decimal MergeTolerance = 0.0001m;
        private static readonly double[] TemperatureThresholds =
            { 26, 28, 40, 45, 50, 55, 60, 70, 80, 85, 95, 100, 110, 120, 130 };
        private static readonly double[] PurityThresholds = { 30, 45, 60, 80, 90, 99 };

        internal sealed class SealedEntryMerge
        {
            private readonly SealedPayload payload;
            private readonly bool compareDescendantValues;
            private readonly bool recordMachineOrder;
            private int nextPosition;
            private readonly Dictionary<string, List<Group>> groups =
                new Dictionary<string, List<Group>>(StringComparer.Ordinal);

            internal SealedEntryMerge(SealedPayload payload, bool compareDescendantValues = true,
                bool recordMachineOrder = false)
            {
                this.payload = payload;
                this.compareDescendantValues = compareDescendantValues;
                this.recordMachineOrder = recordMachineOrder;
            }

            internal void Add(SealedEntry entry)
            {
                if (entry == null || entry.Quantity <= 0) return;
                int quantity = entry.Quantity;
                var group = AddToGroup(entry);
                if (!recordMachineOrder) return;
                group.MachineOrder ??= new List<int>();
                for (int piece = 0; piece < quantity; piece++) group.MachineOrder.Add(nextPosition++);
            }

            private SealedEntry AddToGroup(SealedEntry entry)
            {
                var values = new List<MergeValue>();
                var normalized = entry.NormalizeForMerge(values);
                normalized.MachineOrder = null;
                if (compareDescendantValues && entry.Descendants != null)
                {
                    var children = new List<SealedChild>();
                    foreach (SealedChild child in ReadDescendants(entry))
                        children.Add(new SealedChild
                        {
                            Parent = child.Parent,
                            Slot = child.Slot,
                            InventoryType = child.InventoryType,
                            BehindLock = child.BehindLock,
                            Entry = child.Entry.NormalizeForMerge(values)
                        });
                    normalized.Descendants = JsonConvert.SerializeObject(children, JsonSettings);
                }
                string key = EncodeEntryKey(normalized);
                if (!groups.TryGetValue(key, out var choices))
                    groups.Add(key, choices = new List<Group>());

                foreach (Group group in choices)
                {
                    if (!group.CanMerge(values)) continue;
                    group.Include(values);
                    payload.SetQuantity(group.Entry, group.Entry.Quantity + entry.Quantity);
                    return group.Entry;
                }
                choices.Add(new Group(entry, values));
                payload.AddEntry(entry);
                return entry;
            }

            private sealed class Group
            {
                internal readonly SealedEntry Entry;
                private readonly List<MergeValue> minimum;
                private readonly List<MergeValue> maximum;

                internal Group(SealedEntry entry, List<MergeValue> values)
                {
                    Entry = entry;
                    minimum = values;
                    maximum = new List<MergeValue>(values);
                }

                internal bool CanMerge(List<MergeValue> values)
                {
                    if (minimum.Count != values.Count) return false;
                    for (int i = 0; i < values.Count; i++)
                        if (!values[i].Matches(minimum[i]) || !values[i].Matches(maximum[i])) return false;
                    return true;
                }

                internal void Include(List<MergeValue> values)
                {
                    for (int i = 0; i < values.Count; i++)
                    {
                        if (values[i].Value < minimum[i].Value) minimum[i] = values[i];
                        if (values[i].Value > maximum[i].Value) maximum[i] = values[i];
                    }
                }
            }
        }

        internal readonly struct MergeValue
        {
            internal readonly string Tag;
            internal readonly double Value;

            internal MergeValue(string tag, double value)
            {
                Tag = tag;
                Value = value;
            }

            internal bool Matches(MergeValue other)
            {
                if (Tag != other.Tag) return false;
                if (Value.Equals(other.Value)) return true;
                // These fields have small native ranges. Decimal comparison keeps the written cutoff strict.
                if (!(Math.Abs(Value - other.Value) < 2 * (double)MergeTolerance) ||
                    Math.Abs(Value) > 10000 || Math.Abs(other.Value) > 10000 ||
                    Math.Abs(AsDecimal(Value) - AsDecimal(other.Value)) >= MergeTolerance ||
                    Math.Truncate(Value) != Math.Truncate(other.Value)) return false;
                bool temperature = Tag == ChemicalHelper.CONTAINER_TEMP_TAG;
                foreach (double boundary in temperature ? TemperatureThresholds : PurityThresholds)
                    if (Value.CompareTo(boundary) != other.Value.CompareTo(boundary)) return false;
                if (temperature && Liquid.Liquids != null)
                    foreach (Liquid liquid in Liquid.Liquids)
                        if (liquid.isEvaporative && (Value > liquid.boilingPoint) != (other.Value > liquid.boilingPoint))
                            return false;
                return true;
            }

            private static decimal AsDecimal(double value) => decimal.Parse(
                value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        internal sealed partial class SealedEntry
        {
            internal SealedEntry NormalizeForMerge(List<MergeValue> values)
            {
                var copy = (SealedEntry)MemberwiseClone();
                copy.Quantity = 1;
                if (Tags == null) return copy;
                for (int i = 0; i < Tags.Count; i++)
                {
                    SealedTag tag = Tags[i];
                    if (tag.Removed || !tag.Enabled ||
                        (tag.Key != ChemicalHelper.CONTAINER_TEMP_TAG &&
                         tag.Key != ChemicalProductHelper.CHEMICAL_PRODUCT_PURITY_TAG)) continue;
                    if (ReferenceEquals(copy.Tags, Tags)) copy.Tags = new List<SealedTag>(Tags);
                    copy.Tags[i] = tag.WithoutDoubleValue();
                    values.Add(new MergeValue(tag.Key, tag.DoubleValue));
                }
                // All other fields, including liquid-part integers and actual/visible conditions, stay in the key.
                return copy;
            }
        }

        internal sealed partial class SealedTag
        {
            internal SealedTag WithoutDoubleValue()
            {
                var copy = (SealedTag)MemberwiseClone();
                copy.DoubleValue = 0;
                return copy;
            }
        }
    }
}
