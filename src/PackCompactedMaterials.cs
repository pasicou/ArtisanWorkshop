using System.Collections.Generic;

namespace ArtisanWorkshop
{
    // The game's compacted materials (#32): a block, tray or spool holds up to twenty units of one
    // material, and three tools make them. A pack of the same material gives to and takes from them,
    // under the game's own rules for what may be compacted.
    internal static class PackCompactedMaterials
    {
        // A block dropped on the pack of its material: the pack takes its units while it has room.
        internal static bool CanFillPack(GameItem pack, GameItem block)
        {
            MaterialCompactorHelper.Kind kind = MaterialCompactorHelper.KindOfCompacted(block);
            return kind != null && pack != null && GeneralHelper.IsItemOwned(pack, block) &&
                SealedPacks.HasRoomFor(pack, kind.materialId);
        }

        internal static bool FillPack(GameItem pack, GameItem block)
        {
            if (!CanFillPack(pack, block)) return false;
            MaterialCompactorHelper.Kind kind = MaterialCompactorHelper.KindOfCompacted(block);
            bool filled = false;
            for (int left = MaterialCompactorHelper.GetCount(block); left > 0; left--)
            {
                // One unit at a time, worth its share of the block, as the game takes one out.
                GameItem unit = CreateUnit(block, block.unitValue / MaterialCompactorHelper.GetCount(block));
                if (!SealedPacks.AddToPack(pack, unit))
                {
                    unit.Destroy();
                    break;
                }
                MaterialCompactorHelper.ConsumeUnit(block);
                filled = true;
            }
            if (filled) PlayRatchet();
            return true;
        }

        // The loose item the game takes out of a block, at this worth.
        internal static GameItem CreateUnit(GameItem block, long value)
        {
            GameItem unit = DirectoryMaster.Item(MaterialCompactorHelper.KindOfCompacted(block).materialId);
            unit.unitValue = value;
            return unit;
        }

        // The units a block in the packaging machine gives to this recipe's packs: a block is packed as
        // the material it holds, into the same packs as the loose material.
        internal static int UnitsFor(PackagingRecipe recipe, GameItem block)
        {
            MaterialCompactorHelper.Kind kind = MaterialCompactorHelper.KindOfCompacted(block);
            return kind == null || recipe.UsesGridPacking || !recipe.AcceptsIdentifier(kind.materialId) ||
                !GeneralHelper.IsItemOwned(block) || !DirectoryMaster.Has<GameItem>(kind.materialId)
                ? 0 : MaterialCompactorHelper.GetCount(block);
        }

        internal static bool IsBlockOfRecipeInput(GameItem item)
        {
            MaterialCompactorHelper.Kind kind = MaterialCompactorHelper.KindOfCompacted(item);
            if (kind == null) return false;
            foreach (PackagingRecipe recipe in PackagingRecipe.InputRecipes(kind.materialId))
                if (recipe.ProducesSealedPack && !recipe.UsesGridPacking) return true;
            return false;
        }

        // A compactor tool used on a pack takes the units it would take as loose items. Read from the
        // record alone: this is asked every frame while the tool is held over the pack.
        internal static bool MayCompact(GameItem tool, GameItem pack) =>
            ModEntry.Enabled && MaterialCompactorHelper.KindOfTool(tool) != null && pack != null &&
            GeneralHelper.IsItemOwned(tool, pack) && MachinePackInput.TryOpen(pack, out var input) &&
            input.Any(entry => KindFor(tool, entry) != null);

        internal static bool CanCompact(GameItem tool, GameItem pack) =>
            ModEntry.Enabled && MaterialCompactorHelper.KindOfTool(tool) != null && pack != null &&
            GeneralHelper.IsItemOwned(tool, pack) && MachinePackInput.TryOpen(pack, out var input) &&
            input.Any(entry =>
            {
                MaterialCompactorHelper.Kind kind = KindFor(tool, entry);
                return kind != null && MaterialCompactorHelper.HasRoom(tool, kind);
            });

        // The game does not compact stolen material.
        private static MaterialCompactorHelper.Kind KindFor(GameItem tool, SealedPacks.SealedEntry entry) =>
            entry.StolenHeat > 0 || entry.UnitCount != 1 ? null : MaterialCompactorHelper.KindOfToolFor(tool, entry.Identifier);

        internal static bool Compact(GameItem tool, GameItem pack)
        {
            if (!CanCompact(tool, pack) || !MachinePackInput.TryOpen(pack, out var input)) return false;
            bool compacted = false;
            foreach (SealedPacks.SealedEntry entry in new List<SealedPacks.SealedEntry>(input.Entries))
            {
                MaterialCompactorHelper.Kind kind = KindFor(tool, entry);
                if (kind == null || entry.Quantity <= 0 || entry.Descendants != null) continue;
                // The game's rule for a loose item, asked of one unit as it would come out of the pack.
                GameItem unit = SealedPacks.RestoreOrKeep(entry, isOwned: true);
                if (unit == null) continue;
                int taken = 0;
                try
                {
                    if (MaterialCompactorHelper.IsPackable(kind, unit))
                        while (taken < entry.Quantity && MaterialCompactorHelper.TryPackUnit(tool, kind, unit.unitValue))
                            taken++;
                }
                finally
                {
                    unit.Destroy();
                }
                if (taken == 0) continue;
                input.Consume(entry, taken);
                compacted = true;
            }
            input.Finish();
            if (compacted) PlayRatchet();
            return true;
        }

        private static void PlayRatchet()
        {
            var audio = EmporiumAudioPlayer.Instance;
            if (audio != null && audio.ratchet != null) audio.ratchet.Play();
        }
    }
}
