using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    // A pack of professional chemical supplies is four of the game's packs. Opening it opens those four
    // the way the game does, with whatever the game's version and other mods make of that, and collects
    // what comes out. The small bottles that fill one of the workshop's large bottles exactly are given
    // as that bottle, everything else as it is. Nothing here lists what a pack of the game holds.
    internal static class ChemicalSupplies
    {
        private const string PatchId = ModEntry.Id + ".chemical_supplies";
        // The game rolls each small bottle's impurity. A large bottle takes the composition of one of
        // its packs' bottles: these are the chances of the purest, second, third and last of the four.
        private static readonly int[] PurityWeights = { 40, 30, 20, 10 };

        // The game's small bottle and the liquid it is sold for, and the large bottle that holds four packs' worth.
        private static readonly Dictionary<string, (string Liquid, string LargeId)> LargeBottles =
            new Dictionary<string, (string, string)>(StringComparer.Ordinal)
            {
                ["mini_bottle"] = ("alcohol", "large_bottled_water"),
                ["med_bottle_red"] = ("acid", CommonChemicalPack.AcidId),
                ["med_bottle_blue"] = ("base", CommonChemicalPack.BaseId),
                ["med_bottle_small_pink"] = ("lipobond_agent", CommonChemicalPack.LipobondId),
                ["med_bottle_sulfur"] = ("sulfur", CommonChemicalPack.SulfurId),
                ["med_bottle_catalytic_culture"] = ("catalytic_culture", CommonChemicalPack.CultureId),
                ["med_bottle_violet"] = ("methylol", RestrictedChemicalPack.PrecursorId),
                ["med_bottle_orange"] = ("reducing_agent", RestrictedChemicalPack.ReducingAgentId),
                ["med_bottle_saltpeter"] = ("saltpeter", RestrictedChemicalPack.SaltpeterId)
            };

        private static Harmony harmony;
        // Not null while the game's packs are being opened: what they give.
        private static List<GameItem> collected;

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
            collected = null;
        }

        // Installed when the first pack is opened.
        private static bool Install()
        {
            if (harmony != null) return true;
            var warn = AccessTools.Method(typeof(MaterialDirectory), "UnpackOrWarn", new[] { typeof(Action) });
            var add = AccessTools.Method(typeof(GraphUtils), nameof(GraphUtils.EmporiumTryAdd),
                new[] { typeof(GraphNodeStorage), typeof(GameItem) });
            if (warn == null || add == null) return false;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(warn, prefix: new HarmonyMethod(typeof(ChemicalSupplies), nameof(SkipWarning)));
                patches.Patch(add, prefix: new HarmonyMethod(typeof(ChemicalSupplies), nameof(Collect)));
                harmony = patches;
                return true;
            }
            catch (Exception error)
            {
                patches.UnpatchAll(PatchId);
                WorkshopDiagnostics.Record("chemical supplies patches failed: " + error.Message);
                return false;
            }
        }

        // The player has already been asked, for the whole pack.
        private static bool SkipWarning(Action __0)
        {
            if (collected == null) return true;
            __0();
            return false;
        }

        private static bool Collect(GameItem __1)
        {
            if (collected == null) return true;
            if (__1 != null) collected.Add(__1);
            return false;
        }

        // count: the game's packs this pack is made of. perBottle: how many of them fill one large bottle.
        internal static void Unpack(GameItem pack, string nativeId, int count, int perBottle)
        {
            if (!RestrictedChemicalPack.CanUnpack(pack)) return;
            List<GameItem> outputs = OpenNative(nativeId, count, pack.parentInventory);
            // The game's packs could not be opened here: the player gets them back to open by hand.
            if (outputs == null) outputs = NativePacks(nativeId, count);
            else MergeIntoLargeBottles(outputs, perBottle);

            // An output that a stack takes in, or a drawer of its kind, joins it once all the others have
            // their place: a join cannot be taken back.
            var joining = new List<(GraphNodeStorage Place, GameItem Output)>();
            bool placed = false;
            try
            {
                CopyStolenHeat(pack, outputs);
                List<GraphNodeStorage> places = Places(pack);
                foreach (GameItem output in outputs)
                    if (!TryPlace(places, output, joining)) return;
                pack.Destroy();
                placed = true;
            }
            finally
            {
                // What was made here can safely be removed, even after it has been placed.
                if (!placed)
                    foreach (GameItem output in outputs) Discard(output);
            }
            // As the game adds its own packs' bottles: what the stack has no room for after all gets a cell.
            foreach (var join in joining) GraphUtils.EmporiumTryAdd(join.Place, join.Output);
        }

        // What the game gives for this many of its packs, or null when it cannot be asked or gives nothing.
        private static List<GameItem> OpenNative(string nativeId, int count, GameInventory at)
        {
            if (collected != null || !Install()) return null;
            var outputs = collected = new List<GameItem>();
            try
            {
                for (int i = 0; i < count; i++)
                {
                    GameItem native = DirectoryMaster.Item(nativeId);
                    try
                    {
                        if (native.onActivateSlotItemFunc == null)
                            throw new InvalidOperationException("no activation on " + nativeId);
                        native.onActivateSlotItemFunc(native, at, null);
                    }
                    finally
                    {
                        Discard(native);
                    }
                }
                if (outputs.Count > 0) return outputs;
                WorkshopDiagnostics.Record("chemical supplies: " + nativeId + " gave nothing");
                return null;
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record("chemical supplies: " + nativeId + " could not be opened: " + error.Message);
                foreach (GameItem output in outputs) Discard(output);
                return null;
            }
            finally
            {
                collected = null;
            }
        }

        private static List<GameItem> NativePacks(string nativeId, int count)
        {
            var packs = new List<GameItem>(count);
            for (int i = 0; i < count; i++) packs.Add(DirectoryMaster.Item(nativeId));
            return packs;
        }

        // Replaces the small bottles of one kind by the workshop's large bottles, when they fill a whole
        // number of them exactly, each from as many of the game's packs as it stands for. Other outputs
        // stay: another mod's items, a bottle the workshop has no large one for, and bottles whose number
        // a mod has changed.
        private static void MergeIntoLargeBottles(List<GameItem> outputs, int packsPerBottle)
        {
            foreach (var kind in LargeBottles)
            {
                List<GameItem> small = outputs.FindAll(item => item.identifier == kind.Key && Holds(item, kind.Value.Liquid));
                if (small.Count == 0 || !DirectoryMaster.Has<GameItem>(kind.Value.LargeId)) continue;
                long capacity = 0;
                foreach (GameItem bottle in small) capacity += WaterHelper.GetTotalCapacity(bottle);
                var large = new List<GameItem>();
                bool filled = false;
                try
                {
                    GameItem first = DirectoryMaster.Item(kind.Value.LargeId);
                    if (first == null) continue;
                    large.Add(first);
                    int largeCapacity = WaterHelper.GetTotalCapacity(first);
                    if (largeCapacity <= 0 || capacity % largeCapacity != 0) continue;
                    int bottles = (int)(capacity / largeCapacity);
                    // The small bottles one large bottle stands for, in the order the packs were opened.
                    int each = small.Count / bottles;
                    if (small.Count % bottles != 0 || each % packsPerBottle != 0) continue;
                    for (int index = 0; index < bottles; index++)
                    {
                        if (index > 0) large.Add(DirectoryMaster.Item(kind.Value.LargeId));
                        // One bottle of each pack stands for the pack.
                        var candidates = new List<GameItem>(packsPerBottle);
                        for (int pack = 0; pack < packsPerBottle; pack++)
                            candidates.Add(small[index * each + pack * (each / packsPerBottle)]);
                        Fill(large[index], PickByPurity(candidates));
                        if (kind.Key == "mini_bottle")
                            large[index].name = Loc.Get("item_large_alcohol_bottle_name", "一大瓶酒精", "Large Alcohol Bottle");
                    }
                    filled = true;
                }
                finally
                {
                    if (!filled)
                        foreach (GameItem bottle in large) Discard(bottle);
                }
                outputs.InsertRange(outputs.IndexOf(small[0]), large);
                foreach (GameItem bottle in small)
                {
                    outputs.Remove(bottle);
                    Discard(bottle);
                }
            }
        }

        private static bool Holds(GameItem bottle, string liquidId)
        {
            if (!bottle.IsTag("LIQUID_CONTAINER_TAG")) return false;
            foreach (Liquid liquid in Liquid.Liquids)
                if (liquid.identifier == liquidId) return WorkshopChemistry.Amount(bottle, liquid.currentPart) > 0;
            return false;
        }

        // Purest first, then one of them by PurityWeights. Players sort the game's small bottles by purity
        // and use the best: an average would take that away, so the large bottle is one of the rolls.
        private static GameItem PickByPurity(List<GameItem> candidates)
        {
            candidates.Sort((first, second) => ImpurityShare(first).CompareTo(ImpurityShare(second)));
            if (candidates.Count != PurityWeights.Length) return candidates[0];
            int total = 0;
            foreach (int weight in PurityWeights) total += weight;
            int roll = RNG.GetRandomIntExculsive(0, total);
            for (int rank = 0; rank < PurityWeights.Length; rank++)
            {
                roll -= PurityWeights[rank];
                if (roll < 0) return candidates[rank];
            }
            return candidates[candidates.Count - 1];
        }

        private static double ImpurityShare(GameItem bottle)
        {
            long impurity = 0, total = 0;
            foreach (Liquid liquid in Liquid.Liquids)
            {
                int amount = WorkshopChemistry.Amount(bottle, liquid.currentPart);
                total += amount;
                if (Array.IndexOf(PreBuildChemHelper.impurityTypes, liquid.identifier) >= 0) impurity += amount;
            }
            return total <= 0 ? 0 : (double)impurity / total;
        }

        // The small bottle's composition at the large bottle's size, with any room another mod left in it.
        private static void Fill(GameItem large, GameItem small)
        {
            int smallCapacity = WaterHelper.GetTotalCapacity(small);
            int largeCapacity = WaterHelper.GetTotalCapacity(large);
            int[] parts = WaterHelper.GetLiquidParts(small);
            for (int i = 0; i < parts.Length; i++)
                WorkshopChemistry.SetAmount(large, Liquid.Liquids[i].currentPart,
                    (int)((long)parts[i] * largeCapacity / smallCapacity));
            WorkshopChemistry.Refresh(large);
        }

        private static void CopyStolenHeat(GameItem pack, List<GameItem> outputs)
        {
            if (!StolenHelper.IsStolenItem(pack)) return;
            int heat = StolenHelper.GetFoundChance(pack);
            foreach (GameItem output in outputs) StolenHelper.SetHeat(output, heat);
        }

        // Where the pack lies, then the store's inventories in the game's own order.
        private static List<GraphNodeStorage> Places(GameItem pack)
        {
            var places = new List<GraphNodeStorage> { pack.parentInventory };
            var store = EmporiumEntry.Instance;
            if (store == null) return places;
            if (MapUIManager.Instance != null && MapUIManager.Instance.isOutside) places.Add(store.afterhourWindow);
            places.Add(store.backInvinvElement);
            places.Add(store.invElement);
            places.Add(store.showcaseElement);
            places.Add(store.frontInvinvElement);
            return places;
        }

        // The first place the game finds a slot in takes the output: moved there now, or listed to join
        // the item the slot points at.
        private static bool TryPlace(List<GraphNodeStorage> places, GameItem output,
            List<(GraphNodeStorage Place, GameItem Output)> joining)
        {
            foreach (GraphNodeStorage place in places)
            {
                SlotMarker slot = place?.TryFindOneValidInventorySlot(output);
                if (slot?.targetItem != null && slot.numTransfer > 0)
                {
                    joining.Add((place, output));
                    return true;
                }
                if (PackagingMachine.TryMoveWholeItem(slot, output)) return true;
            }
            return false;
        }

        private static void Discard(GameItem item)
        {
            if (item != null && !(item is GameItemElement element && element.IsDestroyed())) item.Destroy();
        }
    }
}
