using System;
using System.Collections.Generic;
using HarmonyLib;

namespace ArtisanWorkshop
{
    internal static class Options
    {
        internal const string PureGradeKey = "enable_pure_grade";
        internal const string DrugRecipesKey = "enable_drug_recipes";
        internal const string FilterContainersKey = "enable_filter_containers";
        internal const string RasTankUpgradeKey = "enable_ras_tank_upgrade";
        internal const string DoubleClickKey = "double_click_pack";
        internal const string WholePackHeatKey = "whole_pack_thief_heat";
        internal const string PackingPremiumKey = "packing_premium_mode";
        internal const string DiscardEmptyPacksKey = "discard_empty_packs";
        internal const string ShowPackCountBadgeKey = "show_pack_count_badge";
        internal const string PackedChemRecipesKey = "enable_packed_chem_recipes";
        internal const string OptimizeStorageTooltipKey = "optimize_storage_tooltip";
        internal const string OnDemandContainerEstimateKey = "on_demand_container_estimate";
        internal const string HardcorePackingKey = "enable_hardcore_packing";
        internal const string PackCapacityKey = "pack_capacity_multiplier";

        // The groups of the settings, by the names they are stored under. Shown translated.
        private const string ContentSection = "Content";
        private const string PackagingSection = "Packaging";
        private const string PricingSection = "Pricing";
        private const string PerformanceSection = "Performance";
        private static readonly string[] Sections = { ContentSection, PackagingSection, PricingSection, PerformanceSection };
        // What a double click on a pack does, as stored. Shown translated.
        private const string DoubleClickOpens = "Open";
        private const string DoubleClickUnpacks = "Unpack";
        // When the counter premium applies, as stored. Shown translated.
        private const string PackingPremiumOff = "Off";
        private const string PackingPremiumFull = "Full";
        private const string PackingPremiumAny = "Any";
        // Bare numbers: shown as they are stored, in every language.
        private static readonly string[] CapacityChoices = Array.ConvertAll(PackPages.Presets, preset => preset.ToString());

        private static ConfigEntry<bool> pureGrade;
        private static ConfigEntry<bool> drugRecipes;
        private static ConfigEntry<bool> filterContainers;
        private static ConfigEntry<bool> rasTankUpgrade;
        private static ConfigEntry<string> doubleClick;
        private static ConfigEntry<bool> wholePackHeat;
        private static ConfigEntry<string> packingPremium;
        private static ConfigEntry<bool> discardEmptyPacks;
        private static ConfigEntry<bool> showPackCountBadge;
        private static ConfigEntry<bool> packedChemRecipes;
        private static ConfigEntry<bool> optimizeStorageTooltip;
        private static ConfigEntry<bool> onDemandContainerEstimate;
        private static ConfigEntry<bool> hardcorePacking;
        private static ConfigEntry<string> packCapacity;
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
        internal static bool DoubleClickUnpack => doubleClick?.Value == DoubleClickUnpacks;
        internal static bool WholePackHeat => wholePackHeat?.Value ?? true;
        internal static string PackingPremiumMode => packingPremium?.Value ?? PackingPremiumOff;
        internal static bool PackingPremium =>
            packingPremium != null && (packingPremium.Value == PackingPremiumFull || packingPremium.Value == PackingPremiumAny);
        internal static bool PackingPremiumRequiresFull => packingPremium?.Value == PackingPremiumFull;
        internal static bool DiscardEmptyPacks => discardEmptyPacks?.Value ?? true;
        internal static bool ShowPackCountBadge => showPackCountBadge?.Value ?? true;
        internal static bool PackedChemRecipes => packedChemRecipes?.Value ?? true;
        internal static bool OptimizeStorageTooltip => optimizeStorageTooltip?.Value ?? false;
        internal static bool OnDemandContainerEstimate => onDemandContainerEstimate?.Value ?? false;
        internal static int PackCapacityMultiplier =>
            packCapacity != null && int.TryParse(packCapacity.Value, out int multiplier) && multiplier > 1 ? multiplier : 1;

        internal static void Register()
        {
            if (registered) return;
            ResetSession();

            var config = ModConfig.For(ModEntry.Id);
            registered = true;
            bool showInSettings = WorkshopDiagnostics.Initialize("create settings sections", () =>
            {
                GameOptionRegistry.RemoveBySource(ModEntry.Id);
                foreach (string section in Sections)
                {
                    string name = section;
                    GameOptionRegistry.GetOrAddSection(SectionId(name),
                        () => SectionLabel() + " · " + SectionName(name), ModEntry.Id);
                }
            }, startup: true);

            pureGrade = RegisterToggle(config, showInSettings, ContentSection, PureGradeKey, PureGradeLabel, PureGradeTooltip);
            drugRecipes = RegisterToggle(config, showInSettings, ContentSection, DrugRecipesKey, DrugRecipesLabel, DrugRecipesTooltip);
            filterContainers = RegisterToggle(config, showInSettings, ContentSection, FilterContainersKey, FilterContainersLabel, FilterContainersTooltip);
            rasTankUpgrade = RegisterToggle(config, showInSettings, ContentSection, RasTankUpgradeKey, RasTankUpgradeLabel, RasTankUpgradeTooltip);

            hardcorePacking = RegisterToggle(config, showInSettings, PackagingSection, HardcorePackingKey, HardcorePackingLabel, HardcorePackingTooltip);
            doubleClick = RegisterChoice(config, showInSettings, PackagingSection, DoubleClickKey, DoubleClickLabel,
                new[] { DoubleClickOpens, DoubleClickUnpacks }, DoubleClickTooltip);
            discardEmptyPacks = RegisterToggle(config, showInSettings, PackagingSection, DiscardEmptyPacksKey, DiscardEmptyPacksLabel,
                DiscardEmptyPacksTooltip, defaultValue: true, requiresRestart: false);
            showPackCountBadge = RegisterToggle(config, showInSettings, PackagingSection, ShowPackCountBadgeKey, ShowPackCountBadgeLabel,
                ShowPackCountBadgeTooltip, defaultValue: true, requiresRestart: false, onChanged: PackCountBadge.OnToggleChanged);
            packedChemRecipes = RegisterToggle(config, showInSettings, PackagingSection, PackedChemRecipesKey, PackedChemRecipesLabel,
                PackedChemRecipesTooltip, defaultValue: true, requiresRestart: false, onChanged: PackedChemFinisher.UpdatePackOptions);
            packCapacity = RegisterChoice(config, showInSettings, PackagingSection, PackCapacityKey, PackCapacityLabel,
                CapacityChoices, PackCapacityTooltip);

            wholePackHeat = RegisterToggle(config, showInSettings, PricingSection, WholePackHeatKey, WholePackHeatLabel,
                WholePackHeatTooltip, defaultValue: true, requiresRestart: false);
            packingPremium = RegisterChoice(config, showInSettings, PricingSection, PackingPremiumKey, PackingPremiumLabel,
                new[] { PackingPremiumOff, PackingPremiumFull, PackingPremiumAny }, PackingPremiumTooltip,
                onChanged: UpdatePackingPremium);

            optimizeStorageTooltip = RegisterToggle(config, showInSettings, PerformanceSection, OptimizeStorageTooltipKey, OptimizeStorageTooltipLabel,
                OptimizeStorageTooltipDescription, requiresRestart: false, onChanged: UpdateContainerEstimate);
            onDemandContainerEstimate = RegisterToggle(config, showInSettings, PerformanceSection, OnDemandContainerEstimateKey, OnDemandContainerEstimateLabel,
                OnDemandContainerEstimateDescription, requiresRestart: false, onChanged: UpdateContainerEstimate);
            WorkshopDiagnostics.Initialize("apply container estimate settings", () => UpdateContainerEstimate(false), startup: true);
            WorkshopDiagnostics.Initialize("place settings section", PlaceSectionAfterGameplay,
                blockedBy: showInSettings ? null : "create settings sections", startup: true);
        }

        internal static void Unregister()
        {
            if (!registered) return;
            registered = false;
            ResetSession();
            if (packedChemRecipes != null) packedChemRecipes.OnChanged -= PackedChemFinisher.UpdatePackOptions;
            if (showPackCountBadge != null) showPackCountBadge.OnChanged -= PackCountBadge.OnToggleChanged;
            if (optimizeStorageTooltip != null) optimizeStorageTooltip.OnChanged -= UpdateContainerEstimate;
            if (onDemandContainerEstimate != null) onDemandContainerEstimate.OnChanged -= UpdateContainerEstimate;
            if (packingPremium != null) packingPremium.OnChanged -= UpdatePackingPremium;
            pureGrade = drugRecipes = filterContainers = rasTankUpgrade = hardcorePacking = null;
            WorkshopDiagnostics.Cleanup("container estimate", () => ContainerTooltipValue.SetEnabled(false));

            WorkshopDiagnostics.Cleanup("settings section", () => GameOptionRegistry.RemoveBySource(ModEntry.Id));
            RemoveTooltipLink(PureGradeKey);
            RemoveTooltipLink(DrugRecipesKey);
            RemoveTooltipLink(FilterContainersKey);
            RemoveTooltipLink(RasTankUpgradeKey);
            RemoveTooltipLink(HardcorePackingKey);
            RemoveTooltipLink(DoubleClickKey);
            RemoveTooltipLink(WholePackHeatKey);
            RemoveTooltipLink(PackingPremiumKey);
            RemoveTooltipLink(DiscardEmptyPacksKey);
            RemoveTooltipLink(ShowPackCountBadgeKey);
            RemoveTooltipLink(PackedChemRecipesKey);
            RemoveTooltipLink(OptimizeStorageTooltipKey);
            RemoveTooltipLink(OnDemandContainerEstimateKey);
            RemoveTooltipLink(PackCapacityKey);
        }

        // Before the first save is loaded, PackCompatibility.Install reads the setting itself.
        private static void UpdatePackingPremium(string _)
        {
            if (ModEntry.Enabled && PlayerStore.HasInstance) PackCompatibility.UpdatePackingPremium(Options.PackingPremium);
        }

        private static void UpdateContainerEstimate(bool _) =>
            ContainerTooltipValue.SetEnabled(OptimizeStorageTooltip || OnDemandContainerEstimate);

        internal static void LockSession()
        {
            if (sessionLocked) return;
            PureGradeActive = PureGradeConfigured;
            DrugRecipesActive = DrugRecipesConfigured;
            FilterContainersActive = FilterContainersConfigured;
            RasTankUpgradeActive = RasTankUpgradeConfigured;
            HardcorePackingActive = hardcorePacking?.Value ?? false;
            sessionLocked = true;
        }

        internal static string MissingSessionSetting(string key)
        {
            var entry = key switch
            {
                PureGradeKey => pureGrade,
                DrugRecipesKey => drugRecipes,
                FilterContainersKey => filterContainers,
                RasTankUpgradeKey => rasTankUpgrade,
                _ => throw new ArgumentOutOfRangeException(nameof(key))
            };
            return entry == null ? "configure " + key : null;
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
            var sections = GameOptionRegistry.Sections;
            var gameplay = GameOptionRegistry.FindSection(GameOptionRegistry.SECTION_GAMEPLAY);
            if (gameplay == null) return;
            int place = sections.IndexOf(gameplay) + 1;
            foreach (string name in Sections)
            {
                var section = GameOptionRegistry.FindSection(SectionId(name));
                if (section == null) continue;
                sections.Remove(section);
                place = Math.Min(place, sections.Count);
                sections.Insert(place++, section);
            }
        }

        private static string SectionId(string section) => ModEntry.Id + "." + section;

        // A group's name in the player's language.
        internal static string SectionName(string section)
        {
            switch (section)
            {
                case ContentSection: return Loc.Get("settings_section_content", "工坊新增", "Workshop Additions");
                case PackagingSection: return Loc.Get("settings_section_packaging", "物品包装", "Item Packaging");
                case PricingSection: return Loc.Get("settings_section_pricing", "价格计算", "Price Calculation");
                case PerformanceSection: return Loc.Get("settings_section_performance", "游戏优化", "Game Optimization");
                default: return section;
            }
        }

        // A dropdown choice in the player's language.
        internal static string ChoiceName(string choice)
        {
            switch (choice)
            {
                case DoubleClickOpens: return Loc.Get("settings_double_click_open", "打开包装", "Open Pack");
                case DoubleClickUnpacks: return Loc.Get("settings_double_click_unpack", "拆开包装", "Unpack");
                case PackingPremiumOff: return Loc.Get("settings_packing_premium_off", "关闭", "Off");
                case PackingPremiumFull: return Loc.Get("settings_packing_premium_full", "仅满包", "Full Packs Only");
                case PackingPremiumAny: return Loc.Get("settings_packing_premium_any", "任意非空", "Any Non-Empty");
                default: return choice;
            }
        }

        internal static string OptionId(string key) => ModEntry.Id + "." + key;

        private static ConfigEntry<bool> RegisterToggle(ModConfig config, bool showInSettings, string section, string key,
            Func<string> label, Func<string> tooltip, bool defaultValue = false, bool requiresRestart = true,
            Action<bool> onChanged = null)
        {
            ConfigEntry<bool> entry = null;
            bool configured = WorkshopDiagnostics.Initialize("configure " + key, () =>
            {
                entry = config.Get(key) as ConfigEntry<bool> ??
                    config.Define(key, defaultValue, section, label, tooltip, requiresRestart: requiresRestart);
                if (onChanged != null) entry.OnChanged += onChanged;
            }, startup: true, reportSuccess: false);
            if (!configured) return null;
            if (showInSettings)
                WorkshopDiagnostics.Initialize("show setting " + key, () => AddToggle(section, key, label, tooltip, entry),
                    startup: true, reportSuccess: false);
            return entry;
        }

        private static void AddToggle(string section, string key, Func<string> label, Func<string> tooltip, ConfigEntry<bool> configEntry)
        {
            var entry = GameOptionRegistry.Toggle(
                OptionId(key),
                label,
                () => configEntry.Value,
                value => configEntry.Set(value),
                tooltip);
            entry.source = ModEntry.Id;
            GameOptionRegistry.Add(SectionId(section), entry);
        }

        // A dropdown in both settings windows. The stored words stay as written; ChoiceName shows them translated.
        private static ConfigEntry<string> RegisterChoice(ModConfig config, bool showInSettings, string section, string key,
            Func<string> label, string[] choices, Func<string> tooltip, Action<string> onChanged = null)
        {
            ConfigEntry<string> entry = null;
            bool configured = WorkshopDiagnostics.Initialize("configure " + key, () =>
            {
                entry = config.Get(key) as ConfigEntry<string> ??
                    config.Define(key, choices[0], section, label, choices, tooltip, requiresRestart: false);
                if (onChanged != null) entry.OnChanged += onChanged;
            }, startup: true, reportSuccess: false);
            if (!configured) return null;
            if (showInSettings)
                WorkshopDiagnostics.Initialize("show setting " + key, () =>
                {
                    var option = GameOptionRegistry.Dropdown(OptionId(key), label,
                        () => Array.ConvertAll(choices, ChoiceName),
                        () => Math.Max(0, Array.IndexOf(choices, entry.Value)),
                        index => entry.Set(choices[Math.Max(0, Math.Min(choices.Length - 1, index))]),
                        tooltip);
                    option.source = ModEntry.Id;
                    GameOptionRegistry.Add(SectionId(section), option);
                }, startup: true, reportSuccess: false);
            return entry;
        }

        private static void RemoveTooltipLink(string key)
        {
            TMPIconHover.CustomLinks.Remove("gameopt:" + OptionId(key));
        }

        private static string SectionLabel() => Loc.Get("mod_name", "匠作工坊", "Artisan Workshop");

        private static string PureGradeLabel() =>
            Loc.Get("settings_pure_grade_label", "「至纯级」纯度分级", "Absolute Pure Grade");

        private const string WarnColor = "#EF6B65";

        private static string Warn(string text) => "<color=" + WarnColor + ">" + text + "</color>";

        private static string PureGradeTooltip() => Loc.Format("settings_pure_grade_tip",
            "纯度为 100% 的药品与咖啡可评定为「至纯级」（+250% 估价并标记为奢侈品）。在主菜单修改后进档生效；进档后修改需{0}生效。",
            "Medicine and coffee at 100% purity can earn the Absolute Pure grade (+250% value, tagged as Luxury). Main menu changes apply on load; in-game changes require {0}.",
            Warn(Loc.Get("settings_warn_restart", "重启游戏", "restarting the game")));

        private static string DrugRecipesLabel() =>
            Loc.Get("settings_drug_recipes_label", "山奈德片与避孕药制作", "Zyanide & Birth Control Crafting");

        private static string DrugRecipesTooltip() => Loc.Format("settings_drug_recipes_tip",
            "启用炉渣回收芯片、黄晶炉渣、酵母搅拌与扫描、两套化学反应及配方便签。{0}在主菜单修改后进档生效；进档后修改需{1}生效。",
            "Enables Slag Recovery Chip, Yellow Crystal Slag, yeast blending/scanning, chemical reactions, and recipe notes. {0} Main menu changes apply on load; in-game changes require {1}.",
            Warn(Loc.Get("settings_warn_clear_drugs", "（关闭已有存档前请先清理相关物品与液体）", "(Clear related items and liquids before disabling on an existing save.)")),
            Warn(Loc.Get("settings_warn_restart", "重启游戏", "restarting the game")));

        private static string FilterContainersLabel() =>
            Loc.Get("settings_filter_containers_label", "大容量滤水容器", "Multi-Filter Water Containers");

        private static string FilterContainersTooltip() => Loc.Format("settings_filter_containers_tip",
            "为水桶（2 槽）和储水罐（3 槽）增加滤水器槽位，接水或倒水时依次过滤。{0}在主菜单修改后进档生效；进档后修改需{1}生效。",
            "Adds filter slots to the Jug of Water (2) and Water Tank (3) for chained filtration when filling or pouring. {0} Main menu changes apply on load; in-game changes require {1}.",
            Warn(Loc.Get("settings_warn_remove_filters", "（关闭已有存档前请先取出桶与罐内滤芯）", "(Remove installed filters before disabling on an existing save.)")),
            Warn(Loc.Get("settings_warn_restart", "重启游戏", "restarting the game")));

        private static string RasTankUpgradeLabel() =>
            Loc.Get("settings_ras_tank_label", "RAS 水箱扩容", "RAS Water Tank Expansion");

        private static string RasTankUpgradeTooltip() => Loc.Format("settings_ras_tank_tip",
            "允许使用废金属或金属锭为循环水养殖系统水箱扩容（最高 50 L），已扩容的水箱容量保持不变。在主菜单修改后进档生效；进档后修改需{0}生效。",
            "Allows expanding the RAS Water Tank up to 50 L using Scrap Metal or Metal Ingots. Already expanded tanks keep their capacity. Main menu changes apply on load; in-game changes require {0}.",
            Warn(Loc.Get("settings_warn_restart", "重启游戏", "restarting the game")));

        private static string DoubleClickLabel() =>
            Loc.Get("settings_double_click_choice_label", "双击包装", "Double-Click a Pack");

        private static string DoubleClickTooltip() => Loc.Get("settings_double_click_tip",
            "双击包装时打开，还是取出全部物品。",
            "Whether double-clicking a pack opens it or takes out all its items.");

        private static string WholePackHeatLabel() =>
            Loc.Get("settings_whole_pack_heat_label", "扒手整包按总价判定热度", "Use Pack Value for Petty Thief Heat");

        private static string WholePackHeatTooltip() =>
            Loc.Get("settings_whole_pack_heat_tip",
                "新摆出的扒手整包按折扣前的整包基础价判定一次，内货共用原版热度档位。关闭后按单件基础价判定。",
                "Each new Petty Thief pack uses its total base value before discounts to assign one vanilla heat tier to its contents. Disable to use individual item values.");

        private static string PackingPremiumLabel() =>
            Loc.Get("settings_packing_premium_label", "整包柜台溢价", "Packed Goods Counter Premium");

        private static string PackingPremiumTooltip() => Loc.Get("settings_packing_premium_tip",
            "将工坊包装卖给柜台顾客时，在原报价基础上加价 5%。「仅满包」要求固定包装装满、按格混装达 90%；「任意非空」对所有装有物品的包装生效。开启时，合成滤水器、韧棉织物包和一捆芦苇滤芯仍按耐久折算的件数报价（6 件按 9 件，7 个滤芯按 8 个）。应用后立即生效。",
            "Adds 5% to the quoted price when selling Workshop packs to counter customers. 'Full Packs Only' requires fixed packs to be full and grid packs to be at least 90% full; 'Any Non-Empty' applies to any pack containing items. While enabled, combined filters, fabric bundles and reed filter bundles are quoted for the number of items their durability equals (9 for 6, 8 for 7 reed filters). Changes apply immediately.");

        private static string DiscardEmptyPacksLabel() =>
            Loc.Get("settings_discard_empty_label", "取空后销毁包装", "Discard Empty Packs");

        private static string HardcorePackingLabel() =>
            Loc.Get("settings_hardcore_packing_label", "打包机硬核模式", "Hardcore Packaging");

        private static string HardcorePackingTooltip() => Loc.Format("settings_hardcore_packing_tip",
            "打包机售价 550，每包耗电 2 点，「投料」和「成品」从 6×6 起步，可用金属锭扩容。{0}在主菜单修改后进档生效；进档后修改需{1}生效。",
            "The machine costs 550, uses 2 power per pack, and starts with 6×6 input and output grids. Upgrade both with metal ingots. {0} Main menu changes apply on load; in-game changes require {1}.",
            Warn(Loc.Get("settings_warn_empty_machines", "开启或关闭前，请清空所有打包机的「投料」、「成品」、电池槽与说明书槽并保存。", "Before enabling or disabling, empty the Input, Output, battery and manual slots of every Packaging Machine and save.")),
            Warn(Loc.Get("settings_warn_restart", "重启游戏", "restarting the game")));

        private static string DiscardEmptyPacksTooltip() => Loc.Get("settings_discard_empty_tip",
            "取出或用完最后一件物品后，自动销毁匠作工坊的包装。关闭后保留空包装。应用后立即生效。",
            "Automatically discards Artisan Workshop packs after the last item is removed or used. Turn off to keep empty packs. Changes apply immediately.");

        private static string ShowPackCountBadgeLabel() =>
            Loc.Get("settings_pack_badge_label", "包装数量角标", "Pack Count Badge");

        private static string ShowPackCountBadgeTooltip() => Loc.Get("settings_pack_badge_tip",
            "在包装右下角显示剩余件数。按格混装达到 90% 时底色变橙，满包时变绿。立即生效。",
            "Show the remaining count at the bottom right. Grid packs turn orange at 90%. All full packs turn green. Applies immediately.");

        private static string PackedChemRecipesLabel() =>
            Loc.Get("settings_packed_chem_label", "化学制剂成型机整包配方", "Chem Finisher Pack Recipes");

        private static string PackedChemRecipesTooltip() => Loc.Get("settings_packed_chem_tip",
            "在「工坊配方」中加入整瓶药片、药粉和联装注射器。关闭期间暂停已选整包，重新开启后恢复该选择。应用后立即生效。",
            "Adds pill bottles, powder bottles and injector packs to Workshop Recipe. Turning it off pauses selected packs until re-enabled. Changes apply immediately.");

        private static string OptimizeStorageTooltipLabel() =>
            Loc.Get("settings_tooltip_cache_label", "容器悬停估价", "Container Tooltip Values");

        private static string OptimizeStorageTooltipDescription() => Loc.Get("settings_tooltip_cache_tip",
            "减少悬停时的重复估价，适用于带物品库存的容器。应用后立即生效。",
            "Avoids repeated value calculations when hovering over containers with item inventories. Changes apply immediately.");

        private static string OnDemandContainerEstimateLabel() =>
            Loc.Get("settings_tooltip_ondemand_label", "容器按需估价", "Container Estimates on Demand");

        private static string OnDemandContainerEstimateDescription() => Loc.Get("settings_tooltip_ondemand_tip",
            "悬停在容器上时，按住左 Alt（原版高级提示键）才计算并显示估价。松开或移开鼠标后，下次查看会重新估价。议价报价照常显示。应用后立即生效。",
            "Hold Left Alt (the game's advanced tooltip key) while hovering over a container to calculate and show its estimated value. Release the key or move off the item to refresh it next time. Barter quotes still show normally. Changes apply immediately.");

        private static string PackCapacityLabel() =>
            Loc.Get("settings_pack_capacity_label", "包装容量倍率", "Pack Capacity Multiplier");

        private static string PackCapacityTooltip() => Loc.Get("settings_pack_capacity_tip",
            "打包机新做的包装能装配方容量的几倍。已有包装不变。窗口放不下的包装按能放下的最大倍率。立即生效。",
            "New packs from the Packaging Machine hold this many times their recipe's capacity. Existing packs keep theirs. A pack whose window would not fit the screen gets the largest multiplier that fits. Applies immediately.");
    }

    // Vanilla sections may be registered after this mod's OnEnable.
    // The mod's own settings window shows a group's name and a choice as they are stored.
    // While it builds this mod's window, both are swapped for the player's language. The
    // game reads a choice back by its place in the list, so only the words change.
    internal static class OptionsTextPatch
    {
        private static bool ours;

        internal static void Install(Harmony patches)
        {
            patches.Patch(AccessTools.Method(typeof(ModConfigWindow), nameof(ModConfigWindow.Open), new[] { typeof(LoadedMod) }),
                prefix: new HarmonyMethod(typeof(OptionsTextPatch), nameof(Begin)),
                finalizer: new HarmonyMethod(typeof(OptionsTextPatch), nameof(End)));
            patches.Patch(AccessTools.Method(typeof(CustomUIBuilder), nameof(CustomUIBuilder.AddHeader),
                    new[] { typeof(string), typeof(string) }),
                prefix: new HarmonyMethod(typeof(OptionsTextPatch), nameof(Header)));
            patches.Patch(AccessTools.Method(typeof(CustomUIBuilder), nameof(CustomUIBuilder.AddDropdown),
                    new[] { typeof(IList<string>), typeof(int), typeof(Action<int>), typeof(string) }),
                prefix: new HarmonyMethod(typeof(OptionsTextPatch), nameof(Choices)));
        }

        private static void Begin(LoadedMod __0) => ours = __0?.Manifest?.ID == ModEntry.Id;

        private static void End() => ours = false;

        private static void Header(ref string __0, string __1)
        {
            if (ours && __0 != null && __1 == "section_" + __0) __0 = Options.SectionName(__0);
        }

        private static void Choices(ref IList<string> __0, string __3)
        {
            if (!ours || __0 == null || (__3 != Options.DoubleClickKey && __3 != Options.PackingPremiumKey)) return;
            var shown = new List<string>(__0.Count);
            foreach (string choice in __0) shown.Add(Options.ChoiceName(choice));
            __0 = shown;
        }
    }

    internal static class OptionsOrderPatch
    {
        internal static void Install(Harmony patches) =>
            patches.Patch(AccessTools.Method(typeof(GameOptionRegistry), nameof(GameOptionRegistry.EnsureVanilla)),
                postfix: new HarmonyMethod(typeof(OptionsOrderPatch), nameof(Postfix)));

        private static void Postfix()
        {
            if (ModEntry.Enabled) Options.PlaceSectionAfterGameplay();
        }
    }
}
