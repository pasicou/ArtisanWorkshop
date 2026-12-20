using System;

namespace ArtisanWorkshop
{
    // A pack made at a capacity multiplier (a setting) holds that many of its recipe's boxes, its
    // "pages". Its window shows the pages in columns and rows. The window cannot scroll, so a recipe whose
    // pages would not fit on the screen gets the largest multiplier that does.
    internal static class PackPages
    {
        // On what was made at a multiplier, a sealed pack or a product that used up that many times its
        // items: the setting's name and the number, which the item's own text does not say.
        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || builder == null || item == null) return;
            int pages = SealedPacks.Pages(item);
            if (pages > 1)
                builder.AddLine(Options.PackCapacityName + " ×" + pages, ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
        }

        // The multipliers the setting offers. Squares, so that most recipes' pages form a square block.
        internal static readonly int[] Presets = { 1, 2, 4, 9, 16 };

        // The cells a pack window may span. The game draws windows on a canvas about 960 × 540 units at 16:9
        // and a cell is 16 units; this leaves room for the frame and the title. Not yet checked in the game.
        internal const int MaxWindowColumns = 54;
        internal const int MaxWindowRows = 28;

        // Columns and rows of pages: of the arrangements of this many pages, the one with the most room
        // left on the screen's tighter side. Fits says whether it is on the screen at all.
        internal static (int Columns, int Rows) Arrange(PackagingRecipe recipe, int pages, out bool fits)
        {
            (int Columns, int Rows) best = (1, pages);
            double bestScale = double.MaxValue;
            for (int columns = 1; columns <= pages; columns++)
            {
                if (pages % columns != 0) continue;
                int rows = pages / columns;
                double scale = Math.Max((double)recipe.Width * columns / MaxWindowColumns,
                    (double)recipe.Height * rows / MaxWindowRows);
                if (scale < bestScale)
                {
                    bestScale = scale;
                    best = (columns, rows);
                }
            }
            fits = bestScale <= 1;
            return best;
        }

        // Pages for a new pack: the wanted multiplier, or the largest smaller one whose window fits.
        internal static int Fitting(PackagingRecipe recipe, int wanted)
        {
            int pages = 1;
            foreach (int preset in Presets)
            {
                Arrange(recipe, preset, out bool fits);
                if (preset <= wanted && fits) pages = preset;
            }
            return pages;
        }
    }
}
