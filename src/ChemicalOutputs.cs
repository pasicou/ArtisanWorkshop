using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ArtisanWorkshop
{
    // Observe the final straight-line native recipe without running its destroy,
    // warning or placement code. Harmony rebuilds the plan when patches change.
    internal static class ChemicalOutputs
    {
        private static readonly Dictionary<MethodBase, string> Packs = new Dictionary<MethodBase, string>();
        private static readonly Dictionary<string, List<Func<GameItem>>> Extras =
            new Dictionary<string, List<Func<GameItem>>>();

        internal static void Reset()
        {
            Packs.Clear();
            Extras.Clear();
        }

        internal static void Install(Harmony harmony)
        {
            Reset();
            try
            {
                Observe(harmony, "CommonChemicalSupplies", CommonChemicalPack.Id);
                Observe(harmony, "RestrictedChemicalSupplies", RestrictedChemicalPack.Id);
            }
            catch
            {
                Reset();
                throw;
            }
        }

        private static void Observe(Harmony harmony, string factory, string id)
        {
            var activation = WorkshopChemistry.FindCallbackWithCall(
                AccessTools.Method(typeof(MaterialDirectory), factory),
                AccessTools.Method(typeof(MaterialDirectory), "UnpackOrWarn"));
            var add = AccessTools.Method(typeof(GraphUtils), "EmporiumTryAdd",
                new[] { typeof(GraphNodeStorage), typeof(GameItem) });
            var unpack = WorkshopChemistry.FindCallbackWithCall(activation, add);
            Packs[unpack] = id;
            harmony.Patch(unpack, transpiler: new HarmonyMethod(typeof(ChemicalOutputs), nameof(ReadOutputs))
                { priority = Priority.Last });
        }

        private static IEnumerable<CodeInstruction> ReadOutputs(IEnumerable<CodeInstruction> instructions,
            MethodBase original)
        {
            var code = instructions.ToList();
            if (!Packs.TryGetValue(original, out string id)) return code;
            Extras.Remove(id);
            try
            {
                var plan = Analyze(code, id == CommonChemicalPack.Id);
                if (plan != null) Extras[id] = plan;
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record("chemical output discovery skipped: " + error.Message);
            }
            return code;
        }

        private static List<Func<GameItem>> Analyze(List<CodeInstruction> code, bool common)
        {
            var expected = common
                ? new List<string> { "CreateMiniAlcoholBottle", "CreateMiniAlcoholBottle",
                    "CreateLipobondAgentBottle", "CreateAcidBottle", "CreateBaseBottle" }
                : new List<string> { "CreateFantaPrecusorBottle", "CreateFantaPrecusorBottle",
                    "CreateReducingAgentBottle" };
            if (common && RestrictedChemicalPack.ResolveNativeBottle("CreateSulfurBottle") != null &&
                RestrictedChemicalPack.ResolveNativeBottle("CreateCatalyticCultureBottle") != null)
                expected.AddRange(new[] { "CreateSulfurBottle", "CreateCatalyticCultureBottle" });
            if (!common && RestrictedChemicalPack.ResolveNativeBottle("CreateSaltpeterBottle") != null)
                expected.Add("CreateSaltpeterBottle");

            var result = new List<Func<GameItem>>();
            var itemMethod = AccessTools.Method(typeof(DirectoryMaster), "Item", new[] { typeof(string), typeof(bool) });
            for (int i = 0; i < code.Count; i++)
            {
                var op = code[i].opcode;
                if (op.FlowControl == FlowControl.Branch || op.FlowControl == FlowControl.Cond_Branch ||
                    (op == OpCodes.Ret && i != code.Count - 1) || code[i].blocks.Count != 0) return null;
                if (op != OpCodes.Call || !(code[i].operand is MethodInfo add) ||
                    add.DeclaringType != typeof(GraphUtils) || add.Name != "EmporiumTryAdd") continue;
                if (i < 1 || code[i - 1].opcode != OpCodes.Call ||
                    !(code[i - 1].operand is MethodInfo factory)) return null;
                if (factory == itemMethod && i >= 3 && code[i - 2].opcode == OpCodes.Ldc_I4_1 &&
                    code[i - 3].opcode == OpCodes.Ldstr && code[i - 3].operand is string itemId)
                {
                    result.Add(() => DirectoryMaster.Item(itemId));
                    continue;
                }
                if (!factory.IsStatic || factory.ReturnType != typeof(GameItem) ||
                    factory.GetParameters().Length != 0) return null;
                if (factory.DeclaringType == typeof(PreBuildChemHelper) && expected.Remove(factory.Name)) continue;
                result.Add((Func<GameItem>)factory.CreateDelegate(typeof(Func<GameItem>)));
            }
            return expected.Count == 0 ? result : null;
        }

        internal static bool Append(string id, List<GameItem> outputs)
        {
            if (!Extras.TryGetValue(id, out var factories)) return true;
            int count = id == CommonChemicalPack.Id ? CommonChemicalPack.InputCount : RestrictedChemicalPack.InputCount;
            try
            {
                foreach (var create in factories)
                    for (int i = 0; i < count; i++)
                    {
                        var item = create();
                        if (item == null || item.parentInventory != null || outputs.Contains(item)) return false;
                        outputs.Add(item);
                    }
                return true;
            }
            catch (Exception error)
            {
                WorkshopDiagnostics.Record("chemical output creation failed: " + error.Message);
                return false;
            }
        }
    }
}
