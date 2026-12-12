using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        // Records that a customer cannot tell apart share one buyer check. Every record is still
        // stored and restored on its own. A customer reads a chemical product by the grade of its
        // purity feature, not by the purity number or the amounts behind it, so records that
        // differ only in those within one grade are one group. Everything else must be equal.
        private sealed class BuyerGroups
        {
            internal string Raw;
            internal int[] Leaders;
        }

        private static readonly ConditionalWeakTable<SealedPayload, BuyerGroups> BuyerGroupCache =
            new ConditionalWeakTable<SealedPayload, BuyerGroups>();
        private static readonly HashSet<string> ExactBuyerCheckMods = new HashSet<string>(StringComparer.Ordinal);

        // For a mod whose customers read exact purity or amounts: every record is asked on its own.
        internal static void SetExactBuyerChecks(string modId, bool exact)
        {
            if (string.IsNullOrEmpty(modId)) return;
            if (exact) ExactBuyerCheckMods.Add(modId);
            else ExactBuyerCheckMods.Remove(modId);
        }

        // For each record the index of the first record of its group, or null when no two share.
        private static int[] GetBuyerGroups(SealedPayload payload, string raw)
        {
            int count = payload.Entries.Count;
            if (count < 2 || ExactBuyerCheckMods.Count > 0) return null;
            if (BuyerGroupCache.TryGetValue(payload, out var cached) && cached.Leaders.Length == count &&
                (ReferenceEquals(cached.Raw, raw) || string.Equals(cached.Raw, raw, StringComparison.Ordinal)))
                return cached.Leaders;

            var leaders = new int[count];
            var first = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int index = 0; index < count; index++)
            {
                leaders[index] = index;
                SealedEntry entry = payload.Entries[index];
                if (entry.Quantity <= 0) continue;
                string key = BuyerGroupKey(entry);
                if (key == null) continue;
                if (first.TryGetValue(key, out int leader)) leaders[index] = leader;
                else first.Add(key, index);
            }
            BuyerGroupCache.Remove(payload);
            BuyerGroupCache.Add(payload, new BuyerGroups { Raw = raw, Leaders = leaders });
            return leaders;
        }

        private static string BuyerGroupKey(SealedEntry entry)
        {
            // Nested contents are asked through the restored container.
            if (entry.Descendants != null) return null;
            var values = new List<MergeValue>();
            SealedEntry copy = entry.NormalizeForMerge(values);
            bool graded = entry.HasTag("CHEMICAL_PRODUCT_TAG") && !entry.HasTag("LIQUID_CONTAINER_TAG");
            if (graded && copy.Tags != null)
            {
                // Which liquids a graded product holds stays in the key. How much of each does not.
                var tags = new List<SealedTag>(copy.Tags.Count);
                foreach (SealedTag tag in copy.Tags)
                    tags.Add(!tag.Removed && IsLiquidPartTag(tag.Key) ? tag.WithoutAmounts() : tag);
                copy.Tags = tags;
            }

            var key = new StringBuilder(EncodeEntryKey(copy));
            foreach (MergeValue value in values)
            {
                bool temperature = value.Tag == ChemicalHelper.CONTAINER_TEMP_TAG;
                key.Append('|').Append(value.Tag).Append(':');
                foreach (double boundary in temperature ? TemperatureThresholds : PurityThresholds)
                    key.Append(value.Value.CompareTo(boundary) + 1);
                if (temperature) AppendBoilingSides(key, value.Value);
            }
            return key.ToString();
        }

        // Apart, so the list of liquids is only touched for records that carry a temperature.
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void AppendBoilingSides(StringBuilder key, double temperature)
        {
            if (Liquid.Liquids == null) return;
            foreach (Liquid liquid in Liquid.Liquids)
                if (liquid.isEvaporative) key.Append(temperature > liquid.boilingPoint ? 'b' : 'l');
        }
    }
}
