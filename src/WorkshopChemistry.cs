using System;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class WorkshopChemistry
    {
        internal static Liquid RegisterLiquid(string id, string name, string particleSizeSourceId)
        {
            if (Liquid.LiquidDict.ContainsKey(id) || Liquid.Liquids.Any(liquid => liquid.identifier == id))
                throw new InvalidOperationException("Liquid identifier is already registered: " + id);

            string tag = id.ToUpperInvariant();
            var component = new Liquid
            {
                displayName = name,
                identifier = id,
                part = "PART_" + tag,
                currentPart = "CURRENT_PART_" + tag,
                particleSize = Liquid.GetLiquidFromId(particleSizeSourceId).particleSize,
                canBeRemovedByPurifier = false
            };
            Liquid.LiquidDict.Add(id, component);
            Liquid.Liquids.Add(component);
            return component;
        }

        internal static void RemoveLiquid(Liquid component)
        {
            if (component == null) return;
            Liquid.Liquids.Remove(component);
            if (Liquid.LiquidDict.TryGetValue(component.identifier, out var registered) && registered == component)
                Liquid.LiquidDict.Remove(component.identifier);
        }

        internal static MethodInfo FindCallbackWithCall(MethodInfo factory, MethodInfo target) =>
            PatchProcessor.GetOriginalInstructions(factory)
                .Where(instruction => instruction.opcode == OpCodes.Ldftn)
                .Select(instruction => (MethodInfo)instruction.operand)
                .Distinct()
                .Single(callback => PatchProcessor.GetOriginalInstructions(callback).Any(instruction => instruction.Calls(target)));

        internal static int Amount(GameItem container, string tag) => container.GetTagReadonly(tag).GetInt();

        internal static void SetAmount(GameItem container, string tag, int amount) =>
            container.ModifyTag(tag, state => state.Enable().SetInt(amount), skipValidate: true);

        internal static bool ConvertLiquid(GameItem container, string input, string product, string byproduct,
            int limit, int inputRatio, int productRatio)
        {
            int available = Amount(container, input);
            int consumed = Math.Min(limit, available);
            if (consumed <= 0) return false;

            // Round the active product down and put the remainder in the existing byproduct.
            int produced = (int)((long)consumed * productRatio / inputRatio);
            SetAmount(container, input, available - consumed);
            if (produced > 0)
                SetAmount(container, product, Amount(container, product) + produced);
            SetAmount(container, byproduct, Amount(container, byproduct) + consumed - produced);
            return true;
        }

        internal static void Refresh(GameItem container)
        {
            container.ValidateShapeState();
            var feature = WaterFeatureHelper.GetWaterFeature(container);
            WaterFeatureHelper.OnLiquidChanged(container, feature.IsExposed());
        }
    }
}
