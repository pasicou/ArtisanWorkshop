using System;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class Options
    {
        internal const string PureGradeKey = "enable_pure_grade";
        internal const string DrugRecipesKey = "enable_drug_recipes";
        internal const string FilterContainersKey = "enable_filter_containers";
        internal const string RasTankUpgradeKey = "enable_ras_tank_upgrade";
        internal const string DoubleClickUnpackKey = "double_click_unpack_new_packs";
        internal const string DiscardEmptyPacksKey = "discard_empty_packs";
        internal const string PackedChemRecipesKey = "enable_packed_chem_recipes";
        internal const string OptimizeStorageTooltipKey = "optimize_storage_tooltip";
        internal const string OnDemandContainerEstimateKey = "on_demand_container_estimate";
        internal const string HardcorePackingKey = "enable_hardcore_packing";

        private static ConfigEntry<bool> pureGrade;
        private static ConfigEntry<bool> drugRecipes;
        private static ConfigEntry<bool> filterContainers;
        private static ConfigEntry<bool> rasTankUpgrade;
        private static ConfigEntry<bool> doubleClickUnpack;
        private static ConfigEntry<bool> discardEmptyPacks;
        private static ConfigEntry<bool> packedChemRecipes;
        private static ConfigEntry<bool> optimizeStorageTooltip;
        private static ConfigEntry<bool> onDemandContainerEstimate;
        private static ConfigEntry<bool> hardcorePacking;
        private static bool registered;
        private static bool sessionLocked;

        internal static bool PureGradeActive { get; private set; }
        internal static bool DrugRecipesActive { get; private set; }
        internal static bool FilterContainersActive { get; private set; }
        internal static bool RasTankUpgradeActive { get; private set; }
        internal static bool HardcorePackingActive { get; private set; }

        internal static bool PureGradeConfigured => pureGrade != null && pureGrade.Value;
        internal static bool DrugRecipesConfigured => drugRecipes != null && drugRecipes.Value;
        internal static bool FilterContainersConfigured => filterContainers != null && filterContainers.Value;
        internal static bool RasTankUpgradeConfigured => rasTankUpgrade != null && rasTankUpgrade.Value;
        internal static bool DoubleClickUnpack => doubleClickUnpack?.Value ?? false;
        internal static bool DiscardEmptyPacks => discardEmptyPacks?.Value ?? true;
        internal static bool PackedChemRecipes => packedChemRecipes?.Value ?? true;
        internal static bool OptimizeStorageTooltip => optimizeStorageTooltip?.Value ?? false;
        internal static bool OnDemandContainerEstimate => onDemandContainerEstimate?.Value ?? false;

        internal static void Register()
        {
            if (registered) return;
            registered = true;
            ResetSession();

            var config = ModConfig.For(ModEntry.Id);
            pureGrade = DefineToggle(config, PureGradeKey, PureGradeLabel, PureGradeTooltip);
            drugRecipes = DefineToggle(config, DrugRecipesKey, DrugRecipesLabel, DrugRecipesTooltip);
            filterContainers = DefineToggle(config, FilterContainersKey, FilterContainersLabel, FilterContainersTooltip);
            rasTankUpgrade = DefineToggle(config, RasTankUpgradeKey, RasTankUpgradeLabel, RasTankUpgradeTooltip);
            hardcorePacking = DefineToggle(config, HardcorePackingKey, HardcorePackingLabel, HardcorePackingTooltip);
            doubleClickUnpack = DefineToggle(config, DoubleClickUnpackKey, DoubleClickUnpackLabel,
                DoubleClickUnpackTooltip, defaultValue: false, requiresRestart: false);
            discardEmptyPacks = DefineToggle(config, DiscardEmptyPacksKey, DiscardEmptyPacksLabel,
                DiscardEmptyPacksTooltip, defaultValue: true, requiresRestart: false);
            packedChemRecipes = DefineToggle(config, PackedChemRecipesKey, PackedChemRecipesLabel,
                PackedChemRecipesTooltip, defaultValue: true, requiresRestart: false);
            packedChemRecipes.OnChanged += PackedChemFinisher.UpdatePackOptions;
            optimizeStorageTooltip = DefineToggle(config, OptimizeStorageTooltipKey, OptimizeStorageTooltipLabel,
                OptimizeStorageTooltipDescription, requiresRestart: false);
            onDemandContainerEstimate = DefineToggle(config, OnDemandContainerEstimateKey, OnDemandContainerEstimateLabel,
                OnDemandContainerEstimateDescription, requiresRestart: false);
            optimizeStorageTooltip.OnChanged += UpdateContainerEstimate;
            onDemandContainerEstimate.OnChanged += UpdateContainerEstimate;
            UpdateContainerEstimate(false);

            GameOptionRegistry.RemoveBySource(ModEntry.Id);
            GameOptionRegistry.GetOrAddSection(ModEntry.Id, SectionLabel, ModEntry.Id);
            AddToggle(PureGradeKey, PureGradeLabel, PureGradeTooltip, pureGrade);
            AddToggle(DrugRecipesKey, DrugRecipesLabel, DrugRecipesTooltip, drugRecipes);
            AddToggle(FilterContainersKey, FilterContainersLabel, FilterContainersTooltip, filterContainers);
            AddToggle(RasTankUpgradeKey, RasTankUpgradeLabel, RasTankUpgradeTooltip, rasTankUpgrade);
            AddToggle(HardcorePackingKey, HardcorePackingLabel, HardcorePackingTooltip, hardcorePacking);
            AddToggle(DoubleClickUnpackKey, DoubleClickUnpackLabel, DoubleClickUnpackTooltip, doubleClickUnpack);
            AddToggle(DiscardEmptyPacksKey, DiscardEmptyPacksLabel, DiscardEmptyPacksTooltip, discardEmptyPacks);
            AddToggle(PackedChemRecipesKey, PackedChemRecipesLabel, PackedChemRecipesTooltip, packedChemRecipes);
            AddToggle(OptimizeStorageTooltipKey, OptimizeStorageTooltipLabel, OptimizeStorageTooltipDescription,
                optimizeStorageTooltip);
            AddToggle(OnDemandContainerEstimateKey, OnDemandContainerEstimateLabel, OnDemandContainerEstimateDescription,
                onDemandContainerEstimate);
            PlaceSectionAfterGameplay();
        }

        internal static void Unregister()
        {
            if (!registered) return;
            registered = false;
            ResetSession();
            if (packedChemRecipes != null) packedChemRecipes.OnChanged -= PackedChemFinisher.UpdatePackOptions;
            if (optimizeStorageTooltip != null) optimizeStorageTooltip.OnChanged -= UpdateContainerEstimate;
            if (onDemandContainerEstimate != null) onDemandContainerEstimate.OnChanged -= UpdateContainerEstimate;
            ContainerTooltipValue.SetEnabled(false);

            GameOptionRegistry.RemoveBySource(ModEntry.Id);
            RemoveTooltipLink(PureGradeKey);
            RemoveTooltipLink(DrugRecipesKey);
            RemoveTooltipLink(FilterContainersKey);
            RemoveTooltipLink(RasTankUpgradeKey);
            RemoveTooltipLink(HardcorePackingKey);
            RemoveTooltipLink(DoubleClickUnpackKey);
            RemoveTooltipLink(DiscardEmptyPacksKey);
            RemoveTooltipLink(PackedChemRecipesKey);
            RemoveTooltipLink(OptimizeStorageTooltipKey);
            RemoveTooltipLink(OnDemandContainerEstimateKey);
        }

        private static void UpdateContainerEstimate(bool _) =>
            ContainerTooltipValue.SetEnabled(OptimizeStorageTooltip || OnDemandContainerEstimate);

        internal static void LockSession()
        {
            if (sessionLocked) return;
            sessionLocked = true;
            PureGradeActive = PureGradeConfigured;
            DrugRecipesActive = DrugRecipesConfigured;
            FilterContainersActive = FilterContainersConfigured;
            RasTankUpgradeActive = RasTankUpgradeConfigured;
            HardcorePackingActive = hardcorePacking?.Value ?? false;
        }

        internal static void ResetSession()
        {
            sessionLocked = false;
            PureGradeActive = false;
            DrugRecipesActive = false;
            FilterContainersActive = false;
            RasTankUpgradeActive = false;
            HardcorePackingActive = false;
        }

        internal static void PlaceSectionAfterGameplay()
        {
            if (!registered) return;
            var section = GameOptionRegistry.FindSection(ModEntry.Id);
            var gameplay = GameOptionRegistry.FindSection(GameOptionRegistry.SECTION_GAMEPLAY);
            if (section == null || gameplay == null) return;
            var sections = GameOptionRegistry.Sections;
            sections.Remove(section);
            sections.Insert(sections.IndexOf(gameplay) + 1, section);
        }

        internal static string OptionId(string key) => ModEntry.Id + "." + key;

        private static ConfigEntry<bool> DefineToggle(ModConfig config, string key, Func<string> label,
            Func<string> tooltip, bool defaultValue = false, bool requiresRestart = true)
        {
            if (config.Get(key) is ConfigEntry<bool> existing) return existing;
            return config.Define(key, defaultValue, "", label, tooltip, requiresRestart: requiresRestart);
        }

        private static void AddToggle(string key, Func<string> label, Func<string> tooltip, ConfigEntry<bool> configEntry)
        {
            var entry = GameOptionRegistry.Toggle(
                OptionId(key),
                label,
                () => configEntry.Value,
                value => configEntry.Set(value),
                tooltip);
            entry.source = ModEntry.Id;
            GameOptionRegistry.Add(ModEntry.Id, entry);
        }

        private static void RemoveTooltipLink(string key)
        {
            TMPIconHover.CustomLinks.Remove("gameopt:" + OptionId(key));
        }

        private static string SectionLabel() => ModEntry.Text("匠作工坊", "Artisan Workshop");

        private static string PureGradeLabel() =>
            ModEntry.Text("药品「至纯级」纯度分级", "Absolute Pure Medicine Grade");

        private const string WarnColor = "#EF6B65";

        private static string Warn(string text) => "<color=" + WarnColor + ">" + text + "</color>";

        private static string PureGradeTooltip() => ModEntry.Text(
            "100% 纯度药品可评定为「至纯级」（+250% 估价并标记为奢侈品）。在主菜单修改后进档生效；进档后修改需" +
            Warn("重启游戏") + "生效。",
            "100% pure medicine can earn the Absolute Pure grade (+250% value, tagged as Luxury). Main menu changes apply on load; in-game changes require " +
            Warn("restarting the game") + ".");

        private static string DrugRecipesLabel() =>
            ModEntry.Text("山奈德片与避孕药制作", "Zyanide & Birth Control Crafting");

        private static string DrugRecipesTooltip() => ModEntry.Text(
            "启用炉渣回收芯片、黄晶炉渣、酵母搅拌与扫描、两套化学反应及配方便签。" +
            Warn("（关闭已有存档前请先清理相关物品与液体）") +
            "在主菜单修改后进档生效；进档后修改需" + Warn("重启游戏") + "生效。",
            "Enables Slag Recovery Chip, Yellow Crystal Slag, yeast blending/scanning, chemical reactions, and recipe notes. " +
            Warn("(Clear related items and liquids before disabling on an existing save.)") +
            " Main menu changes apply on load; in-game changes require " + Warn("restarting the game") + ".");

        private static string FilterContainersLabel() =>
            ModEntry.Text("大容量滤水容器", "Multi-Filter Water Containers");

        private static string FilterContainersTooltip() => ModEntry.Text(
            "为桶装水（2 槽）和储水罐（3 槽）增加滤水器槽位，接水或倒水时依次过滤。" +
            Warn("（关闭已有存档前请先取出桶与罐内滤芯）") +
            "在主菜单修改后进档生效；进档后修改需" + Warn("重启游戏") + "生效。",
            "Adds filter slots to the Jug of Water (2) and Water Tank (3) for chained filtration when filling or pouring. " +
            Warn("(Remove installed filters before disabling on an existing save.)") +
            " Main menu changes apply on load; in-game changes require " + Warn("restarting the game") + ".");

        private static string RasTankUpgradeLabel() =>
            ModEntry.Text("RAS 水箱扩容", "RAS Water Tank Expansion");

        private static string RasTankUpgradeTooltip() => ModEntry.Text(
            "允许使用废金属或金属锭为循环水养殖系统水箱扩容（最高 50 L），已扩容的水箱容量保持不变。在主菜单修改后进档生效；进档后修改需" +
            Warn("重启游戏") + "生效。",
            "Allows expanding the RAS Water Tank up to 50 L using Scrap Metal or Metal Ingots. Already expanded tanks keep their capacity. Main menu changes apply on load; in-game changes require " +
            Warn("restarting the game") + ".");

        private static string DoubleClickUnpackLabel() =>
            ModEntry.Text("新包装双击拆包", "Double-Click to Unpack New Packs");

        private static string DoubleClickUnpackTooltip() => ModEntry.Text(
            "开启后，此后新产出的包装改为双击直接取出全部物品，不再打开内容窗口；已有旧包装保持各自原来的拆包方式。应用后立即生效。",
            "When enabled, newly produced packs empty all contents on double-click instead of opening a content window; existing packs keep their original behavior. Changes apply immediately.");

        private static string DiscardEmptyPacksLabel() =>
            ModEntry.Text("取空后销毁包装", "Discard Empty Packs");

        private static string HardcorePackingLabel() => ModEntry.Text("打包机硬核模式", "Hardcore Packaging");

        private static string HardcorePackingTooltip() => ModEntry.Text(
            "打包机售价 550，每包耗电 2 点，投料和成品区从 6×6 起步，可用金属锭扩容。" +
            Warn("开启或关闭前，请清空所有打包机的投料区、成品区、电池槽与说明书槽并保存。") +
            "在主菜单修改后进档生效；进档后修改需" + Warn("重启游戏") + "生效。",
            "The machine costs 550, uses 2 power per pack, and starts with 6×6 input and output grids. Upgrade both with metal ingots. " +
            Warn("Before enabling or disabling, empty the input, output, battery and manual slots of every Packaging Machine and save.") +
            " Main menu changes apply on load; in-game changes require " + Warn("restarting the game") + ".");

        private static string DiscardEmptyPacksTooltip() => ModEntry.Text(
            "取出或用完最后一件物品后，自动销毁匠作工坊的包装。关闭后保留空包装。应用后立即生效。",
            "Automatically discards Artisan Workshop packs after the last item is removed or used. Turn off to keep empty packs. Changes apply immediately.");

        private static string PackedChemRecipesLabel() =>
            ModEntry.Text("化学压制机整包配方", "Chemical Finisher Pack Recipes");

        private static string PackedChemRecipesTooltip() => ModEntry.Text(
            "开启后，化学压制机可选整包配方。关闭期间，已选整包的压制机按对应单件配方生产。应用后立即生效。",
            "Adds pack recipes to the Chemical Finisher. While disabled, selected pack recipes produce their single-item equivalents. Changes apply immediately.");

        private static string OptimizeStorageTooltipLabel() =>
            ModEntry.Text("优化容器悬停估价", "Optimize Container Tooltip Values");

        private static string OptimizeStorageTooltipDescription() => ModEntry.Text(
            "减少悬停时的重复估价，适用于带物品库存的容器。应用后立即生效。",
            "Avoids repeated value calculations when hovering over containers with item inventories. Changes apply immediately.");

        private static string OnDemandContainerEstimateLabel() =>
            ModEntry.Text("容器按需估价", "Container Estimates on Demand");

        private static string OnDemandContainerEstimateDescription() => ModEntry.Text(
            "悬停在容器上时，按住左 Alt（原版高级提示键）才计算并显示估价。松开或移开鼠标后，下次查看会重新估价。议价报价照常显示。应用后立即生效。",
            "Hold Left Alt (the game's advanced tooltip key) while hovering over a container to calculate and show its estimated value. Release the key or move off the item to refresh it next time. Barter quotes still show normally. Changes apply immediately.");
    }

    // Vanilla sections may be registered after this mod's OnEnable.
    [HarmonyPatch(typeof(GameOptionRegistry), nameof(GameOptionRegistry.EnsureVanilla))]
    internal static class OptionsOrderPatch
    {
        private static void Postfix()
        {
            if (ModEntry.Enabled) Options.PlaceSectionAfterGameplay();
        }
    }
}
