using System;
using System.Collections.Generic;
using System.Linq;

namespace ArtisanWorkshop
{
    internal static class PackTypeTooltip
    {
        private const string FabricTypesTag = ModEntry.Id + "_fabric_tooltip_types";
        private const char TypeSeparator = '\n';
        private const char GroupSeparator = '\t';

        private sealed class TypeCounts
        {
            private readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);
            internal int Total { get; private set; }

            internal void Add(List<string> types, int quantity)
            {
                if (quantity <= 0) return;
                Total += quantity;
                if (types == null) return;
                for (int index = 0; index < types.Count; index++)
                {
                    string type = types[index];
                    if (string.IsNullOrEmpty(type) || types.IndexOf(type) != index) continue;
                    counts.TryGetValue(type, out int previous);
                    counts[type] = previous + quantity;
                }
            }

            internal IEnumerable<string> GetTypes(bool common) =>
                counts.Where(pair => (pair.Value == Total) == common)
                    .Select(pair => pair.Key).OrderBy(type => type, StringComparer.Ordinal);
        }

        internal static void RememberFabricTypes(GameItem pack, IReadOnlyList<GameItem> inputs)
        {
            var counts = new TypeCounts();
            foreach (GameItem item in inputs)
                counts.Add(item.GetGameItemType(), item.unitCount);
            string common = string.Join(TypeSeparator.ToString(), counts.GetTypes(common: true));
            string partial = string.Join(TypeSeparator.ToString(), counts.GetTypes(common: false));
            pack.ModifyTag(FabricTypesTag, state => state.Enable().SetString(common + GroupSeparator + partial),
                skipValidate: true);
        }

        internal static bool ShowItemTypes(RichTextBuilder __0, GameItem __1)
        {
            if (!ModEntry.Enabled || __1 == null) return true;
            if (__1.identifier == LargeWaterFilter.FabricId && __1.IsTag(FabricTypesTag))
            {
                string saved = __1.GetTagReadonly(FabricTypesTag).GetString();
                string[] groups = saved?.Split(GroupSeparator);
                if (groups?.Length == 2)
                {
                    DrawTypes(__0, SplitTypes(groups[0]), SplitTypes(groups[1]));
                    return false;
                }
            }

            bool nativePack = PackHeat.IsWorkshopNativePack(__1);
            if (!PackItemUse.TryGetContents(__1, out var contents) && !nativePack &&
                !SealedPacks.IsSealedPack(__1)) return true;

            var counts = new TypeCounts();
            if (contents != null)
            {
                foreach (GameItem item in contents.childItems)
                    counts.Add(item.GetGameItemType(), item.unitCount);
            }
            else if (nativePack)
            {
                foreach (GameItem item in __1.FindAllChildItems())
                    counts.Add(item.GetGameItemType(), item.unitCount);
            }
            else if (SealedPacks.TryGetPayload(__1, out var payload))
            {
                foreach (var entry in payload.Entries)
                    counts.Add(entry.ItemTypes, entry.Quantity);
            }
            if (counts.Total == 0) return true;

            DrawTypes(__0, counts.GetTypes(common: true), counts.GetTypes(common: false));
            return false;
        }

        private static string[] SplitTypes(string types) =>
            types.Split(new[] { TypeSeparator }, StringSplitOptions.RemoveEmptyEntries);

        private static void DrawTypes(RichTextBuilder builder, IEnumerable<string> common, IEnumerable<string> partial)
        {
            bool hasCommon = false;
            foreach (string type in common)
            {
                AddType(builder, type);
                hasCommon = true;
            }
            if (hasCommon) builder.AddLine("");

            bool hasPartial = false;
            foreach (string type in partial)
            {
                if (!hasPartial)
                    builder.Add(Loc.Get("tooltip_partial_types", "部分：", "Some contents:"), RenderHandler.ColorPalette.LightCyan);
                AddType(builder, type);
                hasPartial = true;
            }
            if (hasPartial || !hasCommon) builder.AddLine("");
        }

        private static void AddType(RichTextBuilder builder, string type) =>
            builder.Add(" [" + TypeHelper.GetTypeDisplayName(type) + "]",
                type == "CONTRABAND" ? RenderHandler.ColorPalette.LightRed : RenderHandler.ColorPalette.LightCyan);
    }
}
