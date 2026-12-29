using System;
using System.Collections.Generic;

namespace ArtisanWorkshop
{
    internal sealed partial class PackagingRecipe
    {
        internal bool HoldsGuns => InputId == "printed_gun" || InputId == "glock_receiver" ||
            InputId == "smg" || InputId == "revolver" || InputId == "handmade_pistol";

        internal bool HoldsUnfinishedWine => OutputId == EmptyWinePack;

        // A mod can make the empty beer bottle one to brew in.
        internal bool HoldsBottles => InputId == "wine_bottle" || InputId == "empty_beer_bottle";

        private static bool CanBeInput(GameItem item) => item != null && !item.IsTag(NotForResale);

        internal static bool TryFindForItem(GameItem item, out PackagingRecipe recipe)
        {
            recipe = null;
            if (!CanBeInput(item)) return false;
            // The input index already verifies the ID. A failed state check never enables tag matching.
            var candidates = InputRecipes(item.identifier);
            if (candidates.Count == 0)
            {
                var attachment = DynamicAttachmentCase(item);
                if (attachment == null || !attachment.MatchesRequirements(item)) return false;
                recipe = attachment;
                return true;
            }
            for (int i = 0; i < candidates.Count; i++)
            {
                PackagingRecipe candidate = candidates[i];
                if (candidate.MatchesRequirements(item))
                {
                    recipe = candidate;
                    return true;
                }
            }
            return false;
        }

        internal bool Matches(GameItem item) =>
            CanBeInput(item) && MatchesInput(item) && MatchesRequirements(item);

        // ID-only checks also run on stored gun records, where there is no live item.
        internal bool AcceptsIdentifier(string id) => id == InputId || Array.IndexOf(alternateInputs, id) >= 0;

        private bool MatchesInput(GameItem item)
        {
            if (AcceptsIdentifier(item.identifier)) return true;
            return itemTypes.Length == 1 && itemTypes[0] == "GUN_MOD" &&
                InputRecipes(item.identifier).Count == 0 && ReferenceEquals(this, DynamicAttachmentCase(item));
        }

        // Keep explicit recipes authoritative. Classify unknown IDs from the live
        // item only, since another mod can change tags between instances.
        private static PackagingRecipe DynamicAttachmentCase(GameItem item)
        {
            if (string.IsNullOrEmpty(item.identifier) ||
                !item.IsGameItemType("GUN_MOD") || FindByOutputId(item.identifier) != null ||
                !DirectoryMaster.Has<GameItem>(item.identifier)) return null;
            bool magazine = item.IsTag("MOD_MAGAZINE_TAG");
            bool rail = item.IsTag("MOD_RAIL_TAG") || item.IsTag("MOD_UNDER_RAIL_TAG");
            bool stock = item.IsTag("MOD_STOCK_TAG") || item.IsTag("MOD_BARREL_TAG");
            bool special = item.IsTag("MOD_SPECIAL_TAG");
            if ((magazine ? 1 : 0) + (rail ? 1 : 0) + (stock ? 1 : 0) + (special ? 1 : 0) != 1)
                return null;
            return FindByOutputId(magazine ? MagazineCase : rail ? RailCase : stock ? StockBarrelCase : SpecialCase);
        }

        private const string MagazineCase = ModEntry.Id + "_gun_magazine_case";
        private const string RailCase = ModEntry.Id + "_gun_rail_case";
        private const string SpecialCase = ModEntry.Id + "_gun_special_case";

        // The recipes that also take items by their tags (DynamicAttachmentCase): where an item without
        // a recipe of its own may lie. Which of them it is cannot be told from the item's ID.
        internal static IEnumerable<PackagingRecipe> TagMatchedRecipes()
        {
            foreach (string id in new[] { MagazineCase, RailCase, StockBarrelCase, SpecialCase })
            {
                PackagingRecipe recipe = FindByOutputId(id);
                if (recipe != null) yield return recipe;
            }
        }

        private bool MatchesRequirements(GameItem item)
        {
            // OnAnyScratch clears NEW before a whole symbol has been revealed.
            if (InputId == "scratcher")
                return item.IsTag(ScratcherHelper.SCRATCHER_NEW_TAG) && !ScratcherHelper.IsAnySymbolScratched(item);
            if (InputId == "wine_bottle") return MatchesWine(item);
            if (packingMode == "food_grid") return item.IsGameItemType("FOOD");
            if (packingMode == "nonfood_grid") return !item.IsGameItemType("FOOD");
            return packingMode != "fresh_grid" || MatchesFreshFood(item);
        }

        private bool MatchesWine(GameItem item)
        {
            if (!item.IsTag(WineHelper.WINE_CONTAINER_TAG)) return false;
            if (WineHelper.IsFinishedWine(item))
            {
                if (item.IsTag(WineHelper.WINE_COUNTERFEIT_TAG)) return OutputId == CounterfeitWinePack;
                int tier = WineHelper.GetWineQualityTier(item);
                return tier >= 0 && tier < WineTiers.Length && OutputId == WineTiers[tier];
            }
            // Empty, prepared or fermenting: a bottle leaves the crate once its wine is done (LetWineAge).
            // Fermenting without yeast power, it is brought on by another mod, which only looks for real bottles.
            return HoldsUnfinishedWine && (item.GetTagReadonly(WineHelper.WINE_CONTAINER_STATE).GetInt() != 1 ||
                item.GetTagReadonly(WineHelper.WINE_YEAST_POWER_INT).GetInt() > 0);
        }

        private static bool MatchesFreshFood(GameItem item) =>
            item.IsGameItemType("FOOD") && !GutterflowPelletHelper.IsTainted(item) &&
            item.IsTag(FoodItemHelper.CALORIE_VALUE_TAG) &&
            item.GetTagReadonly(FoodItemHelper.CALORIE_VALUE_TAG).GetInt() > 0;

        internal bool MatchesSourceContainer(GameItem item) =>
            SourceContainerId != null && item != null && item.identifier == SourceContainerId &&
            !item.IsTag(NotForResale);
    }
}
