using System.Collections.Generic;

namespace ArtisanWorkshop
{
    // The line under the Pack button: which items in Input are too few for their pack, and how many it takes.
    // Shown when a run has packed what it could and when the window opens, gone once Input changes.
    internal sealed partial class PackagingMachine
    {
        private readonly MachineryText shortfall = new MachineryText("", uppercase: false).SetMinHeight(16);
        private bool shortfallShown;

        private void ShowShortfall()
        {
            string text = Shortfall();
            if (text == null)
            {
                ClearShortfall();
                return;
            }
            shortfall.SetText(text);
            shortfallShown = true;
        }

        private void ClearShortfall()
        {
            if (!shortfallShown) return;
            shortfall.SetText("");
            shortfallShown = false;
        }

        // The recipe that is closest to its count, or null when no item waits for more of its kind.
        private string Shortfall()
        {
            List<GameItem> candidates = input.childItems;
            if (!ModEntry.Enabled || candidates.Count == 0) return null;
            bool fullPack = IsFullPackEnabled();
            GameItem nearest = null;
            int have = 0, need = 1;
            foreach (PackagingRecipe recipe in PackagingRecipe.All)
            {
                bool useSealed = recipe.ProducesSealedPack;
                // A pack that can be opened ships with any number of items unless Full Pack Output is on.
                // Mixed grid packs are judged by cells, which no count of items says.
                if (useSealed ? !fullPack || recipe.UsesGridPacking : recipe.SupportsSealed || recipe.UsesGridPacking) continue;
                int needed = recipe.Count * NewPackPages(recipe, useSealed);
                int count = 0;
                GameItem first = null;
                if (useSealed)
                {
                    var batch = CollectNewSealedBatch(recipe, candidates, needed / recipe.Count, fullPack: false, sameSpec: false);
                    if (batch == null) continue;
                    count = batch.Count;
                    first = batch[0].Item;
                }
                else
                {
                    foreach (GameItem item in candidates)
                    {
                        if (!IsPackableItem(recipe, item)) continue;
                        first ??= item;
                        count++;
                    }
                }
                if (count == 0 || count >= needed || (long)count * need <= (long)have * needed) continue;
                nearest = first;
                have = count;
                need = needed;
            }
            // A fixed 750 mL dose even when partial packages are enabled.
            var volumes = new long[WaterRations.Count];
            foreach (GameItem item in candidates)
            {
                int grade = WaterInputGrade(item);
                if (grade >= 0)
                    volumes[grade] += WaterHelper.GetTotalVolume(item);
            }
            int closest = -1;
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i] <= 0 || volumes[i] >= WaterRations.Volume ||
                    volumes[i] * need <= (long)have * WaterRations.Volume) continue;
                if (closest < 0 || volumes[i] > volumes[closest]) closest = i;
            }
            if (closest >= 0) return Loc.Format("machine_shortfall", "数量不足\n{0} {1}/{2}", "Not enough\n{0} {1}/{2}",
                WaterRations.Display(closest), volumes[closest] / 1000, "750 mL");
            return nearest == null ? null : Loc.Format("machine_shortfall", "数量不足\n{0} {1}/{2}", "Not enough\n{0} {1}/{2}",
                nearest.GetDisplayName(), have, need);
        }
    }
}
