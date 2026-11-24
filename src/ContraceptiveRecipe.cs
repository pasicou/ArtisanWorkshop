using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using static ArtisanWorkshop.WorkshopChemistry;

namespace ArtisanWorkshop
{
    internal static class ContraceptiveRecipe
    {
        private const string PatchId = ModEntry.Id + ".contraceptive";
        private const string YeastId = ModEntry.Id + "_yeast";
        private const string IntermediateId = ModEntry.Id + "_steroid_intermediate";
        private const string PlantMatter = "CURRENT_PART_PLANT_MATTER";
        private const string Debris = "CURRENT_PART_DEBRIS";
        private const string Contraceptive = "CURRENT_PART_CONTRACEPTIVE";
        private const string Water = "CURRENT_PART_WATER";

        private static Harmony harmony;
        private static Liquid yeast;
        private static Liquid intermediate;

        internal static void Install()
        {
            if (harmony != null) return;

            var patches = new Harmony(PatchId);
            try
            {
                yeast = WorkshopChemistry.RegisterLiquid(YeastId,
                    ModEntry.Text("酵母成分", "Yeast Component"), "physical_contaminant");
                intermediate = WorkshopChemistry.RegisterLiquid(IntermediateId,
                    ModEntry.Text("甾体中间体", "Steroid Intermediate"), "caffeine");
                patches.Patch(FindBlenderCallback(), transpiler: new HarmonyMethod(
                    typeof(ContraceptiveRecipe), nameof(AllowYeastInBlender)));
                patches.Patch(AccessTools.Method(typeof(ChemicalHelper), nameof(ChemicalHelper.HandleTemperatureReaction)),
                    postfix: new HarmonyMethod(typeof(ContraceptiveRecipe), nameof(React)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                RemoveLiquids();
                throw;
            }
        }

        internal static void Uninstall()
        {
            if (harmony == null) return;
            harmony.UnpatchAll(PatchId);
            harmony = null;
            RemoveLiquids();
        }

        private static void RemoveLiquids()
        {
            WorkshopChemistry.RemoveLiquid(intermediate);
            WorkshopChemistry.RemoveLiquid(yeast);
            intermediate = null;
            yeast = null;
        }

        private static MethodInfo FindBlenderCallback()
        {
            var blend = AccessTools.Method(typeof(ChemicalHelper), nameof(ChemicalHelper.BlendInto));
            var factory = AccessTools.Method(typeof(MachineBlender), nameof(MachineBlender.Blender));
            return FindCallbackWithCall(factory, blend);
        }

        private static IEnumerable<CodeInstruction> AllowYeastInBlender(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            var isTag = AccessTools.Method(typeof(GameItem), nameof(GameItem.IsTag), new[] { typeof(string) });
            var blend = AccessTools.Method(typeof(ChemicalHelper), nameof(ChemicalHelper.BlendInto));
            var tagCheck = code.Where((instruction, index) => index > 0 && instruction.Calls(isTag) &&
                code[index - 1].opcode == OpCodes.Ldstr && Equals(code[index - 1].operand, ChemicalHelper.BLENDABLE_TAG)).Single();
            var blendCall = code.Single(instruction => instruction.Calls(blend));

            tagCheck.opcode = OpCodes.Call;
            tagCheck.operand = AccessTools.Method(typeof(ContraceptiveRecipe), nameof(CanBlend));
            blendCall.operand = AccessTools.Method(typeof(ContraceptiveRecipe), nameof(Blend));
            return code;
        }

        private static int YeastVolume(GameItem item)
        {
            switch (item.identifier)
            {
                case "wine_yeast": return 2000;
                case "wine_superyeast": return 4000;
                default: return 0;
            }
        }

        private static bool CanBlend(GameItem item, string tag) => YeastVolume(item) > 0 || item.IsTag(tag);

        private static void Blend(GameItem item, GameItem container, int loss)
        {
            int amount = YeastVolume(item);
            if (amount == 0)
            {
                ChemicalHelper.BlendInto(item, container, loss);
                return;
            }

            // The blender reads modifiedState. Keep the ingredient out of the yeast item's saved state.
            string tag = yeast.currentPart;
            var tags = item.modifiedState.dict;
            tags.TryGetValue(tag, out var original);
            tags[tag] = new TagState(tag, yeast.displayName).Enable().SetInt(amount);
            try
            {
                ChemicalHelper.BlendInto(item, container, loss);
            }
            finally
            {
                if (original == null) tags.Remove(tag);
                else tags[tag] = original;
            }
        }

        private static void React(GameItem container)
        {
            if (!container.IsTag("LIQUID_CONTAINER_TAG")) return;

            double temperature = container.GetTagReadonly(ChemicalHelper.CONTAINER_TEMP_TAG).GetDouble();
            if (temperature >= 28 && temperature <= 40)
            {
                int yeastAmount = Amount(container, yeast.currentPart);
                if (yeastAmount <= 0) return;
                int plantAmount = Amount(container, PlantMatter);
                int portions = Math.Min(100, Math.Min(plantAmount / 8, yeastAmount));
                if (portions <= 0) return;

                SetAmount(container, PlantMatter, plantAmount - 8 * portions);
                SetAmount(container, yeast.currentPart, yeastAmount - portions);
                SetAmount(container, intermediate.currentPart, Amount(container, intermediate.currentPart) + portions);
                SetAmount(container, Debris, Amount(container, Debris) + 8 * portions);
            }
            else if (temperature >= 45 && temperature <= 55)
            {
                int intermediateAmount = Amount(container, intermediate.currentPart);
                int portions = Math.Min(50, intermediateAmount / 5);
                if (portions <= 0) return;

                SetAmount(container, intermediate.currentPart, intermediateAmount - 5 * portions);
                SetAmount(container, Contraceptive, Amount(container, Contraceptive) + 2 * portions);
                SetAmount(container, Water, Amount(container, Water) + 3 * portions);
            }
            else
            {
                return;
            }

            WorkshopChemistry.Refresh(container);
        }

    }
}
