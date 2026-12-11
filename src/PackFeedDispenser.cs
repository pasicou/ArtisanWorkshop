using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PackFeedDispenser
    {
        private const string PatchId = ModEntry.Id + ".pack_feed_dispenser";
        private static Harmony harmony;
        [ThreadStatic] private static bool blendingPack;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(MachineFeedDispenser),
                    nameof(MachineFeedDispenser.CreateFeedDispenser), Type.EmptyTypes),
                    postfix: new HarmonyMethod(typeof(PackFeedDispenser), nameof(AllowFeedablePacksInDispenser)));
                patches.Patch(AccessTools.Method(typeof(MachineFeedDispenser),
                    nameof(MachineFeedDispenser.TryBlendItem), new[] { typeof(GameItem), typeof(GameItem) }),
                    prefix: new HarmonyMethod(typeof(PackFeedDispenser), nameof(BlendFeedPack)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        internal static bool IsFeedablePack(GameItem item)
        {
            return MachinePackInput.TryRead(item, out var input) &&
                input.Any(child => child.IsTag("CALORIE_VALUE_TAG"), entry => TryReadFood(entry, out _, out _, out _));
        }

        private static void AllowFeedablePacksInDispenser(GameItem __result)
        {
            if (__result == null) return;
            GameGridInventory storageGrid = MachineFeedDispenser.GetStorageGrid(__result);
            if (storageGrid == null) return;
            var nativeFilter = storageGrid.mayInventoryAddItemFunc;
            storageGrid.mayInventoryAddItemFunc = (item, inv) =>
            {
                if (nativeFilter != null && nativeFilter.InvokeAllReduce(item, inv, InvokeFuncExtensions.BoolReduceOR))
                    return true;
                if (!ModEntry.Enabled || item == null) return false;
                return GeneralHelper.IsItemOwned(__result, item) && IsFeedablePack(item);
            };
        }

        private static bool BlendFeedPack(GameItem __0, GameItem __1, ref bool __result)
        {
            if (blendingPack || !ModEntry.Enabled || __0 == null || __1 == null) return true;
            if (!MachinePackInput.TryRead(__1, out var input)) return true;
            if (input.Contents != null)
            {
                __result = BlendContainerPack(__0, __1, input.Contents);
                return false;
            }
            if (!MachinePackInput.TryOpen(__1, out input))
            {
                __result = false;
                return false;
            }
            try
            {
                __result = BlendSealedPack(__0, input);
                return false;
            }
            finally
            {
                input.Finish();
            }
        }

        private static bool BlendContainerPack(GameItem machine, GameItem pack, GameInventory contents)
        {
            bool anyBlended = false;
            blendingPack = true;
            try
            {
                foreach (GameItem child in new List<GameItem>(contents.childItems))
                {
                    if (child == null || !child.IsTag("CALORIE_VALUE_TAG")) continue;
                    if (MachineFeedDispenser.TryBlendItem(machine, child))
                        anyBlended = true;
                }
            }
            finally
            {
                blendingPack = false;
            }

            if (!anyBlended) return false;

            if (contents.childItems.Count == 0 && Options.DiscardEmptyPacks)
                pack.Destroy();
            else
                pack.Validate();
            return true;
        }

        private static bool BlendSealedPack(GameItem machine, MachinePackInput input)
        {
            bool anyBlended = false;
            foreach (var entry in input.Entries)
            {
                if (!TryReadFood(entry, out int calories, out string bucket, out string prion)) continue;
                while (entry.Quantity > 0)
                {
                    int currentKcal = machine.GetTagReadonly(MachineFeedDispenser.STORED_KCAL_TAG).GetInt();
                    if (currentKcal + calories > MachineFeedDispenser.MAX_KCAL) break;
                    int bucketCurrent = machine.GetTagReadonly(bucket).GetInt();
                    machine.ModifyTag(bucket, state => state.Enable().SetInt(bucketCurrent + calories));
                    if (prion != null) machine.EnableTag(prion);
                    machine.ModifyTag(MachineFeedDispenser.STORED_KCAL_TAG, state => state.SetInt(currentKcal + calories));
                    input.Consume(entry, 1);
                    anyBlended = true;
                }
            }

            return anyBlended;
        }

        private static bool TryReadFood(SealedPacks.SealedEntry entry, out int calories, out string bucket, out string prion)
        {
            calories = 0;
            bucket = prion = null;
            if (entry.Quantity <= 0 || entry.Descendants != null ||
                !MachinePackInput.TryGetStoredTag(entry, "CALORIE_VALUE_TAG", out var kcal) || kcal?.Enabled != true ||
                !MachinePackInput.TryGetStoredTag(entry, "MEAT_TYPE_TAG", out var species) ||
                !MachinePackInput.TryGetStoredTag(entry, "GUTTERFLOW_PELLET_TAG", out var pellet) ||
                !MachinePackInput.TryGetStoredTag(entry, "INDUSTRIAL_FISH_FEED_TAG", out var industrial)) return false;

            calories = kcal.IntValue;
            string meatType = species?.StringValue;
            bool hasMeatType = !string.IsNullOrEmpty(meatType);
            bool knownSpecies = hasMeatType && AnimalSpecies.All.ContainsKey(meatType);
            if (knownSpecies)
            {
                if (!MachinePackInput.TryGetStoredTag(entry, "ANIMAL_PRION_TAG", out var prionTag)) return false;
                if (prionTag?.Enabled == true) prion = MachineFeedDispenser.GetPrionStoredTag(meatType);
            }

            if (industrial?.Enabled == true) bucket = MachineFeedDispenser.STORED_INDUSTRIAL_FEED_KEY;
            else if (pellet?.Enabled == true) bucket = MachineFeedDispenser.STORED_PELLET_KEY;
            else if (knownSpecies) bucket = MachineFeedDispenser.GetStoredTag(meatType);
            else if (hasMeatType) bucket = MachineFeedDispenser.STORED_MEAT_KEY;
            else
            {
                if (!MachinePackInput.TryGetStoredTag(entry, "MEAT_FOOD_TAG", out var meat)) return false;
                bucket = meat?.Enabled == true ? MachineFeedDispenser.STORED_MEAT_KEY : MachineFeedDispenser.STORED_OTHER_KEY;
            }
            return true;
        }
    }
}
