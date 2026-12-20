using System.Collections.Generic;
using Newtonsoft.Json;

namespace ArtisanWorkshop
{
    internal static partial class SealedPacks
    {
        internal sealed partial class SealedEntry
        {
            // Where units of this record lie in the pack's window, x and y in turn: hints for the next
            // opening (SealedPackWindow), which the game's own placement check still has to accept. Only
            // packs counted by cells have them: written by the machine for a batch it laid out, and by the
            // window for items that had a place or were put somewhere by hand. At most one place per unit,
            // and the units of a record are alike, so any unit may take any of them. Not part of what makes
            // two records equal (NormalizeForMerge). Copies share the list, so it is replaced, never changed.
            [JsonProperty("p")] public List<int> Positions;

            internal void SetPosition(GridShape place) => Positions = new List<int> { place.minX, place.minY };

            internal bool TryGetPosition(int unit, out int x, out int y)
            {
                x = y = -1;
                if (Positions == null || unit * 2 + 1 >= Positions.Count) return false;
                x = Positions[unit * 2];
                y = Positions[unit * 2 + 1];
                return true;
            }

            internal void AddPositions(List<int> more)
            {
                if (more == null) return;
                var all = new List<int>(Positions ?? more);
                if (Positions != null) all.AddRange(more);
                Positions = all;
            }

            // Places of units that have left are dropped before the record is written.
            internal void DropSurplusPositions()
            {
                if (Positions == null || Positions.Count <= Quantity * 2) return;
                Positions = Quantity > 0 ? Positions.GetRange(0, Quantity * 2) : null;
            }
        }
    }
}
