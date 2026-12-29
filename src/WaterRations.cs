using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class WaterRations
    {
        internal const int Volume = 750000; // native liquid parts, 1000 per mL
        private const string Prefix = ModEntry.Id + "_water_ration_";
        private static readonly string[] Names = { "pure", "high", "base", "ghost", "rust", "gutter" };
        private static readonly int[] Prices = { 60, 45, 30, 20, 8, 3 };
        private static readonly Dictionary<string, int> Grades = new Dictionary<string, int>(StringComparer.Ordinal);

        // ModEntry unregisters only the very same delegate it installed.
        private static readonly Func<GameItem>[] Factories = new Func<GameItem>[Names.Length];

        static WaterRations()
        {
            for (int i = 0; i < Names.Length; i++)
            {
                int grade = i;
                Grades.Add(Id(i), i);
                Factories[i] = () => Create(grade);
            }
        }

        internal static string Id(int grade) => Prefix + Names[grade];
        internal static int Count => Names.Length;
        internal static void Register(Action<string, Func<GameItem>> visit)
        {
            for (int i = 0; i < Count; i++) visit(Id(i), Factories[i]);
        }

        // GetPurityArrayIndex also returns the last grade for unknown liquids. Reject those here.
        internal static int SourceGrade(GameItem source)
        {
            if (source == null || source.unitCount != 1 || !source.IsTag("LIQUID_CONTAINER_TAG") ||
                !source.IsTag("WATER") || source.IsTag("WINE_CONTAINER_TAG") ||
                source.IsTag("CHEMICAL_PRODUCT_TAG") || source.IsTag("NOT_FOR_RESALE")) return -1;
            int purity = WaterHelper.GetWaterPurity(source);
            for (int i = 0; i < Count; i++)
                if (purity >= WaterFeatureHelper.WATER_PURITIES[i]) return i;
            return -1;
        }

        private static int Purity(int grade) => WaterFeatureHelper.WATER_PURITIES[grade];
        internal static string Display(int grade) => WaterFeatureHelper.GetWaterDisplayName(Purity(grade));

        private static bool CanPour(GameItem source, GameItem target) =>
            GeneralHelper.IsItemOwned(source, target) && !target.IsTag("WINE_CONTAINER_TAG") &&
            WaterHelper.CanPourVolume(target, Volume / 1000);

        private static GameItem Create(int grade)
        {
            var item = ItemDirectory.CreateEmptyItem(Id(grade))
                .SetShape(new GridShapeBuilder().SetDataFill(2, 2));
            ModEntry.SetInventorySprite(item, "water_ration_" + Names[grade]);
            item.name = Loc.Format("item_sealed_water_name", "密封水配给（{0}）", "Sealed Water Ration ({0})", Display(grade));
            item.shortDescription = Loc.Get("item_sealed_water_desc",
                "750 毫升。同档水可合装。密封时纯度统一至该档下限，特殊成分替换为标准杂质。",
                "750 mL. Combines water of one grade. Sealing sets purity to the grade minimum and replaces additives with standard impurities.");
            item.SetGameItemType("WATER");
            item.unitValue = Prices[grade];
            item.maySelectSlotItemFunc = (_, __, ___) => true;
            item.canSelectSlotItemFunc = (_, __, ___) => true;
            item.mayThisTargetItemFunc = CanPour;
            item.canThisTargetItemFunc = CanPour;
            item.onItemTargetItemFunc = (source, target) =>
            {
                if (!CanPour(source, target)) return;
                // Same distribution and filter handling as native rations, with a fixed purity.
                WaterHelper.AddWater(target, grade, Volume, true, Purity(grade), Purity(grade));
                source.Destroy();
                AudioHelper.PourWater();
            };
            AudioHelper.InitSoftPlasticItem(item);
            return item;
        }

        internal static void Install(Harmony patches)
        {
            void Patch(Type type, string target, string callback, bool after = false)
            {
                var method = AccessTools.Method(type, target, new[] { typeof(GameItem) });
                var hook = new HarmonyMethod(typeof(WaterRations), callback);
                if (after) patches.Patch(method, postfix: hook);
                else patches.Patch(method, prefix: hook);
            }
            Patch(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.GetCurrentWaterDisplay), nameof(ReadDisplay));
            Patch(typeof(WaterHelper), nameof(WaterHelper.GetWaterPurity), nameof(ReadPurity));
            patches.Patch(AccessTools.Method(typeof(WaterHelper), nameof(WaterHelper.IsEmpty), new[] { typeof(GameItem) }),
                prefix: new HarmonyMethod(typeof(WaterRations), nameof(ReadEmpty)));
            patches.Patch(AccessTools.Method(typeof(WaterFeatureHelper), nameof(WaterFeatureHelper.IsLabelledHazardousWater), new[] { typeof(GameItem) }),
                prefix: new HarmonyMethod(typeof(WaterRations), nameof(ReadHazard)));
            Patch(typeof(MachineFridge), nameof(MachineFridge.IsChillable), nameof(IncludeRation), true);
            Patch(typeof(VendingMachineHelper), "IsVendingConsumable", nameof(IncludeRation), true);
        }

        private static bool TryGrade(GameItem item, out int grade)
        {
            grade = -1;
            return ModEntry.Enabled && item?.identifier != null && Grades.TryGetValue(item.identifier, out grade);
        }

        private static bool ReadDisplay(GameItem __0, ref string __result)
        {
            if (!TryGrade(__0, out int grade)) return true;
            __result = Display(grade);
            return false;
        }

        private static bool ReadPurity(GameItem __0, ref int __result)
        {
            if (!TryGrade(__0, out int grade)) return true;
            __result = Purity(grade);
            return false;
        }

        internal static bool ReadHazard(GameItem __0, ref bool __result)
        {
            if (!TryGrade(__0, out int grade)) return true;
            __result = Purity(grade) < 9800;
            return false;
        }

        internal static bool ReadEmpty(GameItem __0, ref bool __result)
        {
            if (!TryGrade(__0, out _)) return true;
            __result = false;
            return false;
        }

        private static void IncludeRation(GameItem __0, ref bool __result)
        {
            if (!__result && TryGrade(__0, out _)) __result = true;
        }
    }
}
