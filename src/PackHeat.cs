using System;

namespace ArtisanWorkshop
{
    internal static class PackHeat
    {
        private const string NativePackTag = ModEntry.Id + "_produced_native_pack";

        internal static void MarkNativePack(GameItem pack) => pack.EnableTag(NativePackTag);

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            bool isNativePackFromWorkshop = item.identifier == PackagingRecipe.NativeSeedPacketId &&
                (item.IsTag(NativePackTag) || DoubleClickUnpack.IsMarked(item));
            if (!isNativePackFromWorkshop && !PackItemUse.TryGetContents(item, out _))
                return;

            int highest = -1;
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(item, StolenHelper.IsStolenItem))
                highest = Math.Max(highest, StolenHelper.GetFoundChance(child));
            if (highest < 0) return;

            builder.AddLine(ModEntry.Text($"内含赃物，最高热度 {highest}%",
                $"Contains stolen goods. Highest heat {highest}%"),
                color: RenderHandler.ColorPalette.LightRed);
        }
    }
}
