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
                input.Any(child => child.IsTag("CALORIE_VALUE_TAG"), entry => entry.HasTag("CALORIE_VALUE_TAG"));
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
            try
            {
                __result = input.Contents != null
                    ? BlendContainerPack(__0, __1, input.Contents)
                    : BlendSealedPack(__0, input);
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
                if (entry.Quantity <= 0 || entry.Descendants != null || !entry.HasTag("CALORIE_VALUE_TAG")) continue;

                int calories = 0;
                string tagName = null;
                string prionTag = null;
                GameItem probe = null;
                try
                {
                    probe = SealedPacks.InstantiateEntry(entry, isOwned: true);
                    if (probe == null || !probe.IsTag("CALORIE_VALUE_TAG")) continue;
                    calories = probe.GetTagReadonly("CALORIE_VALUE_TAG").GetInt();
                    if (calories <= 0) continue;

                    string meatType = probe.GetTagReadonly("MEAT_TYPE_TAG").GetString();
                    bool knownSpecies = !string.IsNullOrEmpty(meatType) && AnimalSpecies.All.ContainsKey(meatType);
                    tagName = knownSpecies
                        ? MachineFeedDispenser.GetStoredTag(meatType)
                        : (FoodItemHelper.IsMeatFood(probe) ? MachineFeedDispenser.STORED_MEAT_KEY : MachineFeedDispenser.STORED_OTHER_KEY);
                    if (GutterflowPelletHelper.IsPellet(probe))
                        tagName = MachineFeedDispenser.STORED_PELLET_KEY;
                    if (IndustrialFishFeedHelper.IsFeed(probe))
                        tagName = MachineFeedDispenser.STORED_INDUSTRIAL_FEED_KEY;
                    if (probe.IsTag("ANIMAL_PRION_TAG") && knownSpecies)
                        prionTag = MachineFeedDispenser.GetPrionStoredTag(meatType);
                }
                finally
                {
                    probe?.Destroy();
                }

                int currentKcal = machine.GetTagReadonly(MachineFeedDispenser.STORED_KCAL_TAG).GetInt();
                int freeKcal = MachineFeedDispenser.MAX_KCAL - currentKcal;
                if (freeKcal < calories) continue;

                int take = Math.Min(entry.Quantity, freeKcal / calories);
                if (take <= 0) continue;

                int addedKcal = calories * take;
                int bucketCurrent = machine.GetTagReadonly(tagName).GetInt();
                machine.ModifyTag(tagName, state => state.Enable().SetInt(bucketCurrent + addedKcal));
                if (prionTag != null)
                    machine.EnableTag(prionTag);
                machine.ModifyTag(MachineFeedDispenser.STORED_KCAL_TAG, state => state.SetInt(currentKcal + addedKcal));

                input.Consume(entry, take);
                anyBlended = true;
            }

            return anyBlended;
        }
    }
}
