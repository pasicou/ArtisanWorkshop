using System;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class PureGrade
    {
        private const string PatchId = ModEntry.Id + ".pure_grade";
        internal const string GradeId = ModEntry.Id + "_absolute_pure";
        internal const string AddedLuxury = ModEntry.Id + "_purity_luxury";
        private const string Luxury = "LUXURY_ITEM";
        private static Harmony harmony;
        private static ItemCondition condition;
        private static Action<AchievementTracker, string> unlockAchievement;
        [ThreadStatic] private static GameItem scannerRelabel;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            string stage = nameof(ChemicalProductHelper.GradeProduct);
            try
            {
                patches.Patch(AccessTools.Method(typeof(ChemicalProductHelper), nameof(ChemicalProductHelper.GradeProduct)),
                    postfix: new HarmonyMethod(typeof(PureGrade), nameof(Apply)));
                stage = nameof(ChemScannerUIManager.MatchChemLabel);
                patches.Patch(AccessTools.Method(typeof(ChemScannerUIManager), nameof(ChemScannerUIManager.MatchChemLabel)),
                    prefix: new HarmonyMethod(typeof(PureGrade), nameof(BeginRelabel)),
                    finalizer: new HarmonyMethod(typeof(PureGrade), nameof(EndRelabel)));
                stage = nameof(ChemicalProductHelper.GetGradeNumber);
                patches.Patch(AccessTools.Method(typeof(ChemicalProductHelper), nameof(ChemicalProductHelper.GetGradeNumber)),
                    postfix: new HarmonyMethod(typeof(PureGrade), nameof(SetGradeNumber)));
                stage = nameof(AchievementTracker.CheckLabPure);
                var unlock = AccessTools.Method(typeof(AchievementTracker), "Unlock", new[] { typeof(string) });
                if (unlock == null)
                    UnityEngine.Debug.LogWarning("[ArtisanWorkshop] Laboratory purity achievement check changed.");
                else
                {
                    unlockAchievement = (Action<AchievementTracker, string>)Delegate.CreateDelegate(
                        typeof(Action<AchievementTracker, string>), unlock);
                    patches.Patch(AccessTools.Method(typeof(AchievementTracker), nameof(AchievementTracker.CheckLabPure),
                            new[] { typeof(GameItem) }),
                        postfix: new HarmonyMethod(typeof(PureGrade), nameof(UnlockLabPure)));
                }
                stage = "purity condition registration";
                var grade = ItemConditionList.CreateLabPure();
                grade.identifier = GradeId;
                grade.modValue = 250;
                grade.display = Loc.Get("ui_grade_absolute_pure", "至纯级", "Absolute Pure");
                ItemConditionList.conditionChemicalPurity.Insert(0, grade);
                condition = grade;
                harmony = patches;
            }
            catch (Exception error)
            {
                patches.UnpatchAll(PatchId);
                throw new InvalidOperationException($"Absolute Pure failed at {stage}; Workshop grade patches rolled back.", error);
            }
        }

        internal static void RefreshLocale()
        {
            if (condition != null)
                condition.display = Loc.Get("ui_grade_absolute_pure", "至纯级", "Absolute Pure");
        }

        internal static void Uninstall()
        {
            if (harmony == null) return;
            harmony.UnpatchAll(PatchId);
            ItemConditionList.conditionChemicalPurity.Remove(condition);
            harmony = null;
            condition = null;
        }

        private static void BeginRelabel(GameItem chemContainer, out GameItem __state)
        {
            __state = scannerRelabel;
            if (ChemicalProductHelper.GetChemicalFeature(chemContainer)?.realCondition?.identifier != GradeId)
                scannerRelabel = chemContainer;
        }

        private static void EndRelabel(GameItem __state) => scannerRelabel = __state;

        internal static void Apply(GameItem item)
        {
            if (item.IsTag("CHEMICAL_PRODUCT_TAG")) ApplyToGradedProduct(item);
        }

        internal static void ApplyToGradedProduct(GameItem item)
        {
            if (condition == null || !Options.PureGradeActive ||
                ReferenceEquals(item, scannerRelabel)) return;
            if (ChemicalProductHelper.GetPurity(item) != 100.0)
            {
                if (item.IsTag(AddedLuxury))
                {
                    item.RemoveGameItemType(Luxury);
                    item.DisableTag(AddedLuxury);
                }
                return;
            }

            ChemicalProductHelper.SetPurityFeature(item, condition);

            if (item.IsGameItemType(Luxury)) return;
            item.SetGameItemType(Luxury);
            item.EnableTag(AddedLuxury);
        }

        private static void SetGradeNumber(string conditionId, ref int __result)
        {
            if (conditionId == GradeId) __result = 7;
        }

        // The game unlocks the laboratory purity achievement for lab_pure only; Absolute Pure ranks above it.
        private static void UnlockLabPure(AchievementTracker __instance, GameItem outputItem, bool __runOriginal)
        {
            if (__runOriginal && outputItem != null &&
                ChemicalProductHelper.GetCurrentChemicalConditionId(outputItem) == GradeId)
                unlockAchievement(__instance, "ACH_LAB_PURE");
        }
    }
}
