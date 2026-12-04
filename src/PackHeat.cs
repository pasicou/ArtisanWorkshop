using System;

namespace ArtisanWorkshop
{
    internal static class PackHeat
    {
        private const string NativePackTag = ModEntry.Id + "_produced_native_pack";

        internal static void MarkNativePack(GameItem pack) => pack.EnableTag(NativePackTag);

        internal static bool IsWorkshopNativePack(GameItem item) =>
            item?.identifier == PackagingRecipe.NativeSeedPacketId &&
            (item.IsTag(NativePackTag) || DoubleClickUnpack.IsMarked(item));

        internal static bool IsWorkshopPack(GameItem item)
        {
            if (item == null) return false;
            if (SealedPacks.IsSealedPack(item)) return true;
            if (IsWorkshopNativePack(item)) return true;
            return PackItemUse.TryGetContents(item, out _);
        }

        internal static int GetMaxStolenHeat(GameItem item)
        {
            if (!IsWorkshopPack(item)) return -1;
            if (SealedPacks.IsSealedPack(item))
                return SealedPacks.GetMaxStolenHeat(item);

            int highest = -1;
            foreach (GameItem child in GraphUtils.FindAllChildrenType<GameItem>(item, StolenHelper.IsStolenItem))
                highest = Math.Max(highest, StolenHelper.GetFoundChance(child));
            return highest;
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            int highest = GetMaxStolenHeat(item);
            if (highest < 0) return;

            builder.AddLine(Loc.Format("tooltip_pack_stolen_heat", "内含赃物，最高热度 {0}%",
                "Contains stolen goods. Highest heat {0}%", highest),
                color: RenderHandler.ColorPalette.LightRed);
        }
    }
}
