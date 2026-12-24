using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace ArtisanWorkshop
{
    // Packs with the same items hold the same record, however the items lay when they were packed: a record says
    // neither how an item is turned nor where it lies, equal entries are one, and their order is fixed. The pack's
    // window lays the items out from the layout table again.
    internal static partial class SealedPacks
    {
        // The layout of a pack the table cannot give back: the machine had to search for it, because an item has a
        // shape the table lacks (another mod's gun part). By footprint, x, y and turn of each place. A tag of its
        // own, so that no other pack differs by it; gone once the number of items changes.
        private const string LayoutTag = ModEntry.Id + "_pack_layout";

        // Called for every record that is written, whoever made it.
        private static void Normalize(SealedPayload payload)
        {
            foreach (SealedEntry entry in payload.Entries)
            {
                SealedShape turned = entry.ModifiedShape;
                if (turned == null) continue;
                // A real change of shape stays (a gun with parts, from an old pack). Its turn does not.
                if (SameCells(turned, entry.Shape))
                {
                    entry.ModifiedShape = null;
                    entry.ModifiedXOrigin = entry.ModifiedYOrigin = 0;
                }
                else if (turned.Orientation != 0 || turned.Flipped || turned.X != 0 || turned.Y != 0)
                    entry.ModifiedShape = new SealedShape
                    {
                        Width = turned.Width, Height = turned.Height, Data = turned.Data, Cells = turned.Cells, Outside = turned.Outside
                    };
            }
            if (payload.Entries.Count < 2) return;

            var keyed = new List<(SealedEntry Entry, string Key)>(payload.Entries.Count);
            foreach (SealedEntry entry in payload.Entries) keyed.Add((entry, RecordKey(entry)));
            keyed.Sort((first, second) =>
            {
                int order = string.CompareOrdinal(first.Entry.Identifier, second.Entry.Identifier);
                // Of the same item, opened stacks come first: machines use entries in this order.
                if (order == 0) order = first.Entry.UnitCount.CompareTo(second.Entry.UnitCount);
                return order != 0 ? order : string.CompareOrdinal(first.Key, second.Key);
            });
            var result = new SealedPayload();
            var merge = new SealedEntryMerge(result);
            foreach (var (entry, _) in keyed)
            {
                try
                {
                    merge.Add(entry);
                }
                catch (Exception error) when (error is InvalidOperationException || error is JsonException)
                {
                    // The record of its contents cannot be read, so it is compared with none.
                    result.AddEntry(entry);
                }
            }
            payload.Replace(result);
        }

        // What the record says about one unit.
        private static string RecordKey(SealedEntry entry)
        {
            var values = new List<MergeValue>();
            string key = EncodeEntryKey(entry.NormalizeForMerge(values));
            foreach (MergeValue value in values) key += "|" + value.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
            return key;
        }

        private static bool SameCells(SealedShape shape, SealedShape other)
        {
            if (other == null || shape.Width != other.Width || shape.Height != other.Height || shape.Outside != other.Outside ||
                shape.Cells == null || other.Cells == null || shape.Cells.Length != other.Cells.Length) return false;
            for (int i = 0; i < shape.Cells.Length; i++)
                if (shape.Cells[i] != other.Cells[i]) return false;
            return true;
        }

        // Records written before go into the same form, so that old and new packs are alike.
        internal static void NormalizeStorePacks()
        {
            if (!IsReady || SaveManager.IsDecoding || !PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            foreach (GameItem pack in PlayerStore.Instance.FindAllItem(isOwn: false))
                if (IsSealedPack(pack) && TryGetPayload(pack, out var payload)) WritePayloadIfChanged(pack, payload);
        }

        internal static void RememberLayout(GameItem pack, PackagingRecipe recipe, List<(GameItem Item, GridShape Place)> plan)
        {
            var places = new SortedDictionary<string, List<int>>(StringComparer.Ordinal);
            var keys = new List<string>();
            foreach (var (item, place) in plan)
            {
                string footprint = Footprint(item.modifiedShape);
                if (!places.TryGetValue(footprint, out var list))
                {
                    places.Add(footprint, list = new List<int>());
                    keys.Add(GridPacking.ShapeKey(item.modifiedShape));
                }
                list.Add(place.minX);
                list.Add(place.minY);
                list.Add(place.orientation | (place.flipped ? 4 : 0));
            }
            if (GridPackingTemplates.Bind(recipe.Width, recipe.Height, keys.ToArray()) != null) return;
            string raw = JsonConvert.SerializeObject(places);
            pack.ModifyTag(LayoutTag, tag => tag.Enable().SetString(raw), skipValidate: true);
            pack.SyncModifiedState();
        }

        private static void FollowLayout(GameItem pack, SealedPayload payload)
        {
            if (pack.IsTag(LayoutTag) && TryGetItemCount(pack, out int count) && count != payload.TotalItemCount())
                pack.state.dict.Remove(LayoutTag);
        }

        // The remembered places by footprint, each to be given to one item.
        private static Dictionary<string, Queue<GridPacking.Placement>> ReadLayout(GameItem pack)
        {
            var places = new Dictionary<string, Queue<GridPacking.Placement>>(StringComparer.Ordinal);
            if (!pack.IsTag(LayoutTag)) return places;
            try
            {
                var saved = JsonConvert.DeserializeObject<Dictionary<string, List<int>>>(pack.GetTagReadonly(LayoutTag).GetString());
                foreach (var pair in saved)
                {
                    var queue = new Queue<GridPacking.Placement>();
                    for (int i = 0; i + 2 < pair.Value.Count; i += 3)
                        queue.Enqueue(new GridPacking.Placement(0, pair.Value[i], pair.Value[i + 1], pair.Value[i + 2] & 3, (pair.Value[i + 2] & 4) != 0));
                    places.Add(pair.Key, queue);
                }
            }
            catch (Exception error) when (error is JsonException || error is NullReferenceException)
            {
                places.Clear();
            }
            return places;
        }

        private static string Footprint(GridShape shape) => GridPacking.ShapeKey(shape).Replace('\0', '0').Replace('\u0001', '1');
    }
}
