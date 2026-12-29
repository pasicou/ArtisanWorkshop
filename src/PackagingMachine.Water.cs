using System;
using System.Collections.Generic;
using System.Linq;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingMachine
    {
        private sealed class WaterDraw
        {
            internal GameItem Source;
            internal int[] Before;
            internal int[] After;
        }

        private int WaterInputGrade(GameItem source)
        {
            int grade = WaterRations.SourceGrade(source);
            return grade >= 0 && source.parentInventory == input && GeneralHelper.IsItemOwned(machine, source) &&
                source.MayRemove() && source.MaxNumRemove() >= 1 ? grade : -1;
        }

        // Called once per output by both packing loops. Never drain an incomplete grade.
        private bool TryPackWater(Dictionary<string, int> produced, ref TransferTiming timing)
        {
            var groups = new List<(GameItem Item, int Amount)>[WaterRations.Count];
            foreach (GameItem source in input.childItems)
            {
                int grade = WaterInputGrade(source);
                if (grade < 0) continue;
                int amount = WaterHelper.GetTotalVolume(source);
                if (amount > 0) (groups[grade] ??= new List<(GameItem, int)>()).Add((source, amount));
            }

            for (int grade = 0; grade < groups.Length; grade++)
            {
                var group = groups[grade];
                if (group == null || group.Sum(x => (long)x.Amount) < WaterRations.Volume) continue;
                string id = WaterRations.Id(grade);
                if (!DirectoryMaster.Has<GameItem>(id)) continue;
                int needed = WaterRations.Volume;
                var plan = new List<WaterDraw>();
                foreach (var source in group.OrderBy(x => x.Amount))
                {
                    int take = Math.Min(source.Amount, needed);
                    int[] parts = WaterHelper.GetLiquidParts(source.Item);
                    if (parts.Any(x => x < 0)) return false;
                    int[] portion = WaterHelper.SplitProportionally(parts, take);
                    if (portion.Sum() != take) return false;
                    for (int i = 0; i < parts.Length; i++) portion[i] = parts[i] - portion[i];
                    plan.Add(new WaterDraw { Source = source.Item, Before = parts, After = portion });
                    needed -= take;
                    if (needed == 0) break;
                }
                if (needed != 0 || !PublishWater(id, grade, plan, ref timing)) return false;
                produced.TryGetValue(id, out int count);
                produced[id] = count + 1;
                return true;
            }
            return false;
        }

        private bool PublishWater(string id, int grade, List<WaterDraw> plan, ref TransferTiming timing)
        {
            var pack = DirectoryMaster.Item(id);
            if (pack == null) return false;
            bool committed = false;
            int touched = 0;
            pendingOutput = pack;
            try
            {
                var slot = output.TryFindOneValidInventorySlot(pack);
                if (!CanMoveWholeItem(slot, pack) || !HasPower() || !Publish(pack, slot, ref timing)) return false;
                // Publishing can invoke inventory callbacks. Recheck the actual sources before charging.
                foreach (var draw in plan)
                {
                    if (WaterInputGrade(draw.Source) != grade ||
                        !WaterHelper.GetLiquidParts(draw.Source).SequenceEqual(draw.Before)) return false;
                }
                foreach (var draw in plan)
                {
                    touched++;
                    PackedChemFinisher.WriteParts(draw.Source, draw.After);
                }
                if (!PayForPack()) return false;
                committed = true;
                foreach (var draw in plan)
                {
                    WaterFeatureHelper.OnLiquidContainerPourOutOf(draw.Source);
                    WaterHelper.UpdateContainerGoodType(draw.Source);
                }
                return true;
            }
            finally
            {
                pendingOutput = null;
                if (!committed)
                {
                    try
                    {
                        for (int i = touched - 1; i >= 0; i--)
                            PackedChemFinisher.WriteParts(plan[i].Source, plan[i].Before);
                    }
                    finally { pack.Destroy(); }
                }
            }
        }
    }
}
