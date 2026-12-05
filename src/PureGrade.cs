using System;
using System.Collections.Generic;
using System.Linq;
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
                patches.Patch(AccessTools.Method(typeof(AchievementTracker), nameof(AchievementTracker.CheckLabPure)),
                    transpiler: new HarmonyMethod(typeof(PureGrade), nameof(ExtendLabPureCheck)));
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

        private static IEnumerable<CodeInstruction> ExtendLabPureCheck(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var conditionId = AccessTools.Method(typeof(ChemicalProductHelper),
                nameof(ChemicalProductHelper.GetCurrentChemicalConditionId));
            var equal = AccessTools.Method(typeof(string), "op_Equality", new[] { typeof(string), typeof(string) });
            var matches = new List<CodeInstruction>();
            for (int i = 2; i < code.Count; i++)
            {
                if (code[i - 2].Calls(conditionId) && code[i - 1].LoadsConstant("lab_pure") && code[i].Calls(equal))
                    matches.Add(code[i]);
            }
            if (matches.Count == 1)
                matches[0].operand = AccessTools.Method(typeof(PureGrade), nameof(IsLabPureGrade));
            else
                UnityEngine.Debug.LogWarning("[ArtisanWorkshop] Laboratory purity achievement check changed.");
            return code;
        }

        private static bool IsLabPureGrade(string actual, string expected) =>
            actual == expected || actual == GradeId;
    }
}
