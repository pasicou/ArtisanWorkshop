# -*- coding: utf-8 -*-
"""8-language Paper Book (workshop_guide.json) translations aligned with official 100-Rev13 terms."""

GUIDE_TRANSLATIONS = {
    "zh-cn": {
        "book_title": "匠作工坊指南",
        "item_desc": "记录打包机用法、工坊设置与全部配方图鉴。",
        "header": "匠作工坊手册",
        "tab_hint": "在这里切换",
        "tab_quickstart": "快速上手",
        "tab_settings": "设置",
        "tab_catalog": "配方图鉴",
        "page_titles": [
            "快速上手",
            "快速上手",
            "打包形式",
            "打包形式",
            "打包机硬核模式",
            "其他工坊功能",
            "目录",
            "1. 原创物品",
            "2. 原版物品配方",
            "2. 原版物品配方 · 流程",
            "3. 食品 (1/4)",
            "3. 食品 (2/4)",
            "3. 食品 (3/4)",
            "3. 食品 (4/4)",
            "4. 饮品 (1/3)",
            "4. 饮品 (2/3)",
            "4. 饮品 (3/3)",
            "5. 农产品 (1/2)",
            "5. 农产品 (2/2)",
            "6. 种植与发酵原料 (1/3)",
            "6. 种植与发酵原料 (2/3)",
            "6. 种植与发酵原料 (3/3)",
            "7. 日用品 (1/4)",
            "7. 日用品 (2/4)",
            "7. 日用品 (3/4)",
            "7. 日用品 (4/4)",
            "8. 净水用品 (1/2)",
            "8. 净水用品 (2/2)",
            "9. 药品与医疗用品 (1/5)",
            "9. 药品与医疗用品 (2/5)",
            "9. 药品与医疗用品 (3/5)",
            "9. 药品与医疗用品 (4/5)",
            "9. 药品与医疗用品 (5/5)",
            "10. 工业材料 (1/4)",
            "10. 工业材料 (2/4)",
            "10. 工业材料 (3/4)",
            "10. 工业材料 (4/4)",
            "11. 武器与弹药 (1/8)",
            "11. 武器与弹药 (2/8)",
            "11. 武器与弹药 (3/8)",
            "11. 武器与弹药 (4/8)",
            "11. 武器与弹药 (5/8)",
            "11. 武器与弹药 (6/8)",
            "11. 武器与弹药 (7/8)",
            "11. 武器与弹药 (8/8)",
        ],
        "elements": {
            "qs_h1": "获取与操作",
            "qs_b1": (
                "杰克逊博士首次上门时会带来一台打包机。错过后，可在打烊后到他店里购买。\n"
                "\n"
                "把散货放进左侧「投料」，点「打包」，从右侧「成品」取货。关闭「满包出货」时，可补货的包装只放一件也能出包。\n"
                "\n"
                "整包可出售或打开取货。材料包可拖到适用目标上逐件使用。搅拌机、熔炉、3D打印机等可接收材料包装。点右侧页签切章，点下方箭头翻页。"
            ),
            "qs_h2": "固定件数与混装",
            "qs_b2": (
                "同种鱼卵每盒 9 件，受精与未受精可混装。荧光莓每桶 9 个，鱼类边角料每堆 6 件。\n"
                "\n"
                "鲜肉、鱼片等包装按实际占格计算容量；开启「满包出货」后，须填满至少 90%。\n"
                "\n"
                "螺丝、线缆和打印耗材每包 24 件；电子元件、枪械零件、废金属、金属矿石、垃圾和金属锭每包 12 件。"
            ),
            "qs_h3": "扩容、投料与合成",
            "qs_b3": (
                "普通机也能扩容。把一份 3D 打印耗材和一块金属锭（极高纯度或以上）分两次拖到机身，两侧各加一行，最多加五行。只想打包时，请直接放进「投料」。\n"
                "\n"
                "净水药片和检测试纸可连瓶或试剂盒投入，空容器会自动清理。包装分三类：可打开还原（如厕纸、药品）、不可拆分（如大型滤水器、韧棉织物包）、可拆分但不还原（专业化学用品，拆开得大瓶试剂）。"
            ),
            "st_intro": "Esc → 选项 → 匠作工坊。点「应用」生效；部分选项需重启游戏。",
            "st_op_h": "操作方式",
            "st_1": "· 双击包装（默认打开包装）",
            "st_1b": (
                "默认双击打开包装，可逐件取放；右键「激活」取出一件，「卸载」取出全部物品。\n"
                "选择「拆开包装」后，双击即可全部取出。库存放不下的物品会留在包内，腾出空位后可继续取出。"
            ),
            "st_2": "· 取空后销毁包装（默认开启）",
            "st_2b": "关闭后，取出或用完最后一件物品时会保留空包装，可以补货再用。",
            "st_opt_h": "显示与优化",
            "st_3": "· 包装数量角标（默认开启）",
            "st_3b": "在包装右下角显示剩余件数：按格混装达到 90% 时变橙，满包时变绿。未装满的包装可放回打包机「成品」，也可把同类物品拖到包上直接添加。",
            "st_4": "· 容器悬停估价（默认关闭 · 优化项）",
            "st_4b": "缓存容器悬停时的估价结果，减少鼠标扫过包装、冰箱等容器时的卡顿。",
            "st_5": "· 容器按需估价（默认关闭 · 优化项）",
            "st_5b": "更强效的优化。悬停容器时按住左 Alt 才显示估价，议价报价不受影响。\n与上一项同时开启时，以本项为准。",
            "hc_1": (
                "默认关闭。在主菜单修改后进档生效；进档后修改需重启游戏。\n"
                "\n"
                "普通模式下打包机售价 150，「投料」与「成品」各为 18×10。开启硬核模式后售价提高至 550，两侧均从 6×6 起步。\n"
                "\n"
                "· 供电：在「打包」按钮左侧装入电源（电池、电流转换器等均可），每成功出一包消耗 2 点电。\n"
                "· 扩容：将任意纯度的金属锭拖到机身上，每次消耗 1 锭，两侧同步扩容，共 8 次升至 18×10。第 4 次与第 8 次各增加 2 行，其余各增加 2 列。"
            ),
            "hc_warn": "切换提醒：开启或关闭硬核模式前，请先清空所有打包机的「投料」、「成品」与电池槽（若有说明书一并取出），再保存存档。",
            "ot_h1": "即时生效（点「应用」立即生效）",
            "ot_b1": (
                "· 化学制剂成型机整包配方（默认开启）\n"
                "在原版「输出」旁提供独立的「工坊制作」按钮，可整包压制药片瓶、药粉瓶与联装注射器。\n"
                "关闭时暂停整包并保留选择，重新开启后恢复。"
            ),
            "ot_h2": "进档前生效（均默认关闭，进档后修改需重启）",
            "ot_b2": (
                "· 「至纯级」纯度分级：100% 纯度的药品和咖啡可评为「至纯级」，估价 +250% 并归为奢侈品。\n"
                "\n"
                "· 山奈德片与避孕药制作：开启两套制药流程与配方便签。关闭前请先清理存档中相关物品与液体。\n"
                "\n"
                "· 大容量滤水容器：为水桶增加 2 个滤水器槽，为储水罐增加 3 个。关闭前请先取出已装滤水器。\n"
                "\n"
                "· RAS 水箱扩容：可用废金属或金属锭将 RAS 水箱扩至最高 50 L。关闭后已扩出的容量仍会保留。"
            ),
            "mix_raw_meat": "任意生肉",
            "mix_large_fish_fillet": "任意鱼肉片",
            "mix_eel_fillet": "任意鳗鱼肉片",
            "mix_nutrifruit": "任意营养果",
            "mix_fillerweed": "任意填料草",
            "mix_kotton_fiber": "任意韧棉纤维",
            "mix_meal_cap": "可食用帽菇",
            "mix_dream_cap": "不可食用梦帽菇",
            "mix_feces_medium": "任意动物粪便",
            "mix_blank_keycard": "任意钥匙卡",
            "mix_mag_10mm": "任意弹匣",
            "mix_rds": "导轨与下挂配件",
            "mix_stock": "枪托与枪管配件",
            "mix_internal_springs": "特殊配件",
            "toc_intro": (
                "点击分类直达该类首页，底部箭头可翻阅全部图鉴。\n"
                "蓝色数字表示件数，红色九宫格表示总格数。括号内的物品可单独装，也可混装。"
            ),
            "toc_lbl_sec_original": "1. 原创物品",
            "toc_lbl_sec_vanilla": "2. 原版物品配方",
            "toc_lbl_sec_food": "3. 食品（17）",
            "toc_lbl_sec_drinks": "4. 饮品（15）",
            "toc_lbl_sec_produce": "5. 农产品（8）",
            "toc_lbl_sec_farming": "6. 种植与发酵原料（12）",
            "toc_lbl_sec_household": "7. 日用品（16）",
            "toc_lbl_sec_water": "8. 净水用品（6）",
            "toc_lbl_sec_medical": "9. 药品与医疗用品（24）",
            "toc_lbl_sec_industrial": "10. 工业材料（19）",
            "toc_lbl_sec_weapons": "11. 武器与弹药（38）",
            "orig_txt": (
                "· 打包机：杰克逊博士出售，见「快速上手」。\n"
                "· 咖啡：化学制剂成型机放入含水和咖啡因的容器，在「工坊配方」中选择。无杂质时每杯用水 125 mL、咖啡因 75 mL，其他液体会降低纯度。\n"
                "· 不可拆分合成品：继承原料的液体、味道、热度、违禁及全食物热量；耐久按原料合计折算（滤水器/自净设备/韧棉 1.5 倍、芦苇滤芯 8/7 倍、海德拉净水器 +15%）。\n"
                "· 专业化学用品：拆开得大瓶试剂，不还原原件（承接整包热度）。\n"
                "· 炉渣回收芯片（需开启「山奈德片与避孕药制作」）：打烊后在杰克逊博士店里购买；装入熔炉，炼金属矿石时产出黄晶炉渣。"
            ),
            "van_note": "以下流程需开启「山奈德片与避孕药制作」；开门营业后顾客柜台也会发放对应配方便签（流程图见下一页）。",
            "van_h1": "山奈德片",
            "van_b1": (
                "1. 熔炉装入炉渣回收芯片，冶炼金属矿石得黄晶炉渣。\n"
                "2. 搅拌炉渣，按黄晶粉体积等量加酸，85–95°C 萃取。\n"
                "3. 降至 45–55°C 加碱，中和残酸后须有与萃取液等量的碱。\n"
                "4. 韧棉织物过滤并蒸发至干，化学制剂成型机成型（0.6 mL/片，整瓶 4.8 mL）。"
            ),
            "van_h2": "避孕药",
            "van_b2": (
                "1. 搅拌酵母（2 mL）或超级酵母（4 mL），另备含植物质加工液（如食用帽菇）。\n"
                "2. 植物质与酵母成分按约 8∶1 混合，28–40°C 发酵得甾体中间体。\n"
                "3. 同容器升温至 45–55°C 转制为避孕药成分。\n"
                "4. 普通滤水器过滤并蒸发至干，化学制剂成型机成型（0.1 mL/片，整瓶 0.8 mL）。"
            ),
        },
    },
    "en-us": {
        "book_title": "Artisan Workshop Guide",
        "item_desc": "Covers the Packaging Machine, workshop settings, and an illustrated recipe catalog.",
        "header": "Artisan Workshop Manual",
        "tab_hint": "Switch here",
        "tab_quickstart": "Quick Start",
        "tab_settings": "Settings",
        "tab_catalog": "Catalog",
        "page_titles": [
            "Quick Start",
            "Quick Start",
            "Packing Modes",
            "Packing Modes",
            "Hardcore Packaging",
            "Other Features",
            "Index",
            "1. Original Items",
            "2. Vanilla Item Recipes",
            "2. Vanilla Recipes · Flow",
            "3. Food (1/4)",
            "3. Food (2/4)",
            "3. Food (3/4)",
            "3. Food (4/4)",
            "4. Drinks (1/3)",
            "4. Drinks (2/3)",
            "4. Drinks (3/3)",
            "5. Produce (1/2)",
            "5. Produce (2/2)",
            "6. Farming & Brewing (1/3)",
            "6. Farming & Brewing (2/3)",
            "6. Farming & Brewing (3/3)",
            "7. Household (1/4)",
            "7. Household (2/4)",
            "7. Household (3/4)",
            "7. Household (4/4)",
            "8. Water Supplies (1/2)",
            "8. Water Supplies (2/2)",
            "9. Medical (1/5)",
            "9. Medical (2/5)",
            "9. Medical (3/5)",
            "9. Medical (4/5)",
            "9. Medical (5/5)",
            "10. Industrial Materials (1/4)",
            "10. Industrial Materials (2/4)",
            "10. Industrial Materials (3/4)",
            "10. Industrial Materials (4/4)",
            "11. Weapons & Ammunition (1/8)",
            "11. Weapons & Ammunition (2/8)",
            "11. Weapons & Ammunition (3/8)",
            "11. Weapons & Ammunition (4/8)",
            "11. Weapons & Ammunition (5/8)",
            "11. Weapons & Ammunition (6/8)",
            "11. Weapons & Ammunition (7/8)",
            "11. Weapons & Ammunition (8/8)",
        ],
        "elements": {
            "qs_h1": "Getting & Using the Machine",
            "qs_b1": (
                "Dr. Jackson brings a Packaging Machine on his first visit. If you miss it, buy one at his shop after closing.\n"
                "\n"
                "Load Input on the left, press Pack and collect from Output on the right. With Full Pack Output off, refillable packs can ship with just one item.\n"
                "\n"
                "Sell packs whole, open them or drag material packs onto compatible targets. The Blender, Furnace, 3D Printer and others accept material packs. Use the tabs for chapters and arrows for pages."
            ),
            "qs_h2": "Fixed & Mixed Packing",
            "qs_b2": (
                "Box 9 roe of one species, fertilized or not. Pack 9 BloomBerries per bucket or 6 fish scraps per pile.\n"
                "\n"
                "Packs of fresh meat, fillets and similar items use occupied cells to measure capacity. Full Pack Output requires at least 90% fill.\n"
                "\n"
                "A pack holds 24 screws, wires or printer plastic, or 12 electronics, gun parts, scrap metal, metal ore, junk or metal ingots."
            ),
            "qs_h3": "Expansion, Input & Crafting",
            "qs_b3": (
                "Standard mode: drag one unit of 3D printer filament and one Metal Ingot (Very High purity or better) onto the machine separately. Each pair adds a row to both grids, up to 5. To pack them, use Input instead.\n"
                "\n"
                "Load water tablets or test strips in their containers; empties are cleared. Packs come in three types: openable and restorable (e.g. toilet paper, pills), non-unpackable (e.g. Large Water Filter, Kotton Fabric Bundle), and unpackable without restoring originals (Pro Chemical Supplies, opening into large bottles)."
            ),
            "st_intro": "Esc → Options → Artisan Workshop. Select Apply; some options need a restart.",
            "st_op_h": "Controls",
            "st_1": "· Double-Click a Pack (Default: Open Pack)",
            "st_1b": (
                "By default, double-click a pack to take out or add items. Activate takes out one item; Unload takes out all.\n"
                "Select Unpack to take out all items on double-click. Items that do not fit in your inventory stay inside; free up space to take out the rest."
            ),
            "st_2": "· Discard Empty Packs (On)",
            "st_2b": "Turn off to keep empty packs after taking or using the last item. Refill them later.",
            "st_opt_h": "Display & Performance",
            "st_3": "· Pack Count Badge (On)",
            "st_3b": "Shows the remaining count at the bottom right: grid packs turn orange at 90%, full packs green. Put partial packs back in the Packaging Machine's Output, or drop matching items onto a pack to add them.",
            "st_4": "· Container Tooltip Values (Off · Performance)",
            "st_4b": "Caches container value tooltips to reduce lag when hovering over packs, fridges, and containers.",
            "st_5": "· Container Estimates on Demand (Off · Performance)",
            "st_5b": "Stronger optimization. Hold Left Alt while hovering to show estimated value; barter quotes still display normally.\nOverrides the option above when both are enabled.",
            "hc_1": (
                "Off by default. Main menu changes apply on load; in-game changes require restarting.\n\n"
                "Standard mode costs 150 with 18×10 grids. Hardcore mode costs 550 and starts at 6×6 on both sides.\n\n"
                "· Power: Insert a battery or power source (including Current Converter) left of Pack; each pack uses 2 power.\n"
                "· Upgrades: Drag any Metal Ingot onto the machine (1 per upgrade, 8 times to 18×10). Steps 4 and 8 add 2 rows; the rest add 2 columns."
            ),
            "hc_warn": "Before Switching: Empty Input, Output, and Battery slots (and remove the guide if slotted) on every Packaging Machine, then save.",
            "ot_h1": "Immediate (on Apply)",
            "ot_b1": (
                "· Chem Finisher Pack Recipes (On)\n"
                "Adds a separate Workshop Craft button beside vanilla Output for pill bottles, powder bottles, and injector packs.\n"
                "Turning this off pauses packs and keeps your selection."
            ),
            "ot_h2": "Before Loading Save (All Off; Restart In-Game)",
            "ot_b2": (
                "· Absolute Pure Grade: 100% pure medicine and coffee can earn Absolute Pure (+250% value, Luxury tag).\n"
                "\n"
                "· Zyanide & Birth Control Crafting: Enables both crafting chains and recipe notes. Clear related items and liquids before disabling.\n"
                "\n"
                "· Multi-Filter Water Containers: Adds 2 filter slots to the Jug of Water and 3 to the Water Tank. Remove filters before disabling.\n"
                "\n"
                "· RAS Water Tank Expansion: Expand the RAS Water Tank up to 50 L with Scrap Metal or Metal Ingots. Existing capacity stays if disabled."
            ),
            "mix_raw_meat": "Any raw meat",
            "mix_large_fish_fillet": "Any fish fillet",
            "mix_eel_fillet": "Any eel fillet",
            "mix_nutrifruit": "Any nutrifruit",
            "mix_fillerweed": "Any fillerweed",
            "mix_kotton_fiber": "Any kotton fiber",
            "mix_meal_cap": "Edible caps",
            "mix_dream_cap": "Inedible dream caps",
            "mix_feces_medium": "Any animal dung",
            "mix_blank_keycard": "Any keycard",
            "mix_mag_10mm": "Any magazine",
            "mix_rds": "Rail & underbarrel",
            "mix_stock": "Stocks & barrels",
            "mix_internal_springs": "Special parts",
            "toc_intro": (
                "Select a category to jump to its first page, or use the bottom arrows to browse.\n"
                "Blue shows item count. The red grid shows total slots. Items in a brace can be packed separately or mixed."
            ),
            "toc_lbl_sec_original": "1. Original Items",
            "toc_lbl_sec_vanilla": "2. Vanilla Item Recipes",
            "toc_lbl_sec_food": "3. Food (17)",
            "toc_lbl_sec_drinks": "4. Drinks (15)",
            "toc_lbl_sec_produce": "5. Produce (8)",
            "toc_lbl_sec_farming": "6. Farming & Brewing (12)",
            "toc_lbl_sec_household": "7. Household (16)",
            "toc_lbl_sec_water": "8. Water Supplies (6)",
            "toc_lbl_sec_medical": "9. Medical (24)",
            "toc_lbl_sec_industrial": "10. Industrial Materials (19)",
            "toc_lbl_sec_weapons": "11. Weapons & Ammunition (38)",
            "orig_txt": (
                "· Packaging Machine: sold by Dr. Jackson; see Quick Start.\n"
                "· Coffee: put a container of water and caffeine in the Chem Finisher and choose Coffee under Workshop Recipe. Without impurities, each cup uses 125 mL of water and 75 mL of caffeine. Other liquids lower purity.\n"
                "· Combined non-unpackables: carry liquids, taste, heat, contraband, and calories if all inputs are food; total durability scales by recipe (1.5× for filters/fabric, 8/7× for hydroreed, +15% for HydraTech).\n"
                "· Pro Chemical Supplies: unpack into large bottles instead of the originals (bottles carry pack heat).\n"
                "· Slag Recovery Chip (Zyanide & Birth Control Crafting): sold by Jackson after closing; in a furnace, Metal Ore also yields slag."
            ),
            "van_note": "Requires Zyanide & Birth Control Crafting. Opening the shop also delivers formula notes on the counter (flowchart on next page).",
            "van_h1": "Zyanide Pills",
            "van_b1": (
                "1. Fit a Slag Recovery Chip in a furnace and smelt Metal Ore for Yellow Crystal Slag.\n"
                "2. Blend slag, match powder volume with acid, and extract at 85–95°C.\n"
                "3. Cool to 45–55°C and add base to match extract volume after neutralizing acid.\n"
                "4. Filter with kotton fabric, dry in evaporator, press in Chem Finisher (0.6 mL/pill)."
            ),
            "van_h2": "Birth Control Pills",
            "van_b2": (
                "1. Blend Yeast (2 mL) or Super Yeast (4 mL); prepare plant matter liquid (e.g. meal caps).\n"
                "2. Mix plant matter and yeast component at ~8:1; ferment at 28–40°C.\n"
                "3. Heat the same container to 45–55°C to convert into contraceptive.\n"
                "4. Filter with a standard water filter, dry in evaporator, press (0.1 mL/pill)."
            ),
        },
    },
    "fr": {
        "book_title": "Guide de l'Atelier Artisanal",
        "item_desc": "Présente la machine d'emballage, les options et le catalogue complet des recettes.",
        "header": "Manuel de l'Atelier",
        "tab_hint": "Changer ici",
        "tab_quickstart": "Démarrer",
        "tab_settings": "Options",
        "tab_catalog": "Recettes",
        "page_titles": [
            "Démarrage rapide",
            "Démarrage rapide",
            "Modes d'emballage",
            "Modes d'emballage",
            "Mode hardcore",
            "Autres fonctions",
            "Sommaire",
            "1. Objets originaux",
            "2. Recettes du jeu",
            "2. Recettes · Schéma",
            "3. Aliments (1/4)",
            "3. Aliments (2/4)",
            "3. Aliments (3/4)",
            "3. Aliments (4/4)",
            "4. Boissons (1/3)",
            "4. Boissons (2/3)",
            "4. Boissons (3/3)",
            "5. Récoltes (1/2)",
            "5. Récoltes (2/2)",
            "6. Culture & brassage (1/3)",
            "6. Culture & brassage (2/3)",
            "6. Culture & brassage (3/3)",
            "7. Quotidien (1/4)",
            "7. Quotidien (2/4)",
            "7. Quotidien (3/4)",
            "7. Quotidien (4/4)",
            "8. Traitement de l'eau (1/2)",
            "8. Traitement de l'eau (2/2)",
            "9. Médical (1/5)",
            "9. Médical (2/5)",
            "9. Médical (3/5)",
            "9. Médical (4/5)",
            "9. Médical (5/5)",
            "10. Industrie (1/4)",
            "10. Industrie (2/4)",
            "10. Industrie (3/4)",
            "10. Industrie (4/4)",
            "11. Armes et munitions (1/8)",
            "11. Armes et munitions (2/8)",
            "11. Armes et munitions (3/8)",
            "11. Armes et munitions (4/8)",
            "11. Armes et munitions (5/8)",
            "11. Armes et munitions (6/8)",
            "11. Armes et munitions (7/8)",
            "11. Armes et munitions (8/8)",
        ],
        "elements": {
            "qs_h1": "Obtenir et utiliser la machine",
            "qs_b1": (
                "Le Pr Jackson apporte une machine d'emballage à sa première visite. Sinon, achetez-la dans sa boutique après la fermeture.\n"
                "\n"
                "Placez les articles dans Entrée, cliquez sur Emballer et récupérez-les en Sortie. Sans « Sortie des colis pleins », un seul article suffit pour les colis que vous pouvez compléter.\n"
                "\n"
                "Vendez, ouvrez ou utilisez les colis sur une cible compatible. Le Mixeur, le Four, l'Imprimante 3D, etc. acceptent les colis de matériaux. Onglets pour les chapitres, flèches pour les pages."
            ),
            "qs_h2": "Quantité fixe et assortiments",
            "qs_b2": (
                "Par boîte : 9 œufs de la même espèce, fécondés ou non. Par seau : 9 floraisins. Par tas : 6 déchets de poisson.\n"
                "\n"
                "Les colis de viande, de filets et similaires comptent les cases occupées. Avec « Sortie des colis pleins », ils exigent 90 % de remplissage.\n"
                "\n"
                "Un colis contient 24 vis, câbles ou consommables d’impression, ou 12 composants électroniques, pièces d’arme, ferrailles, minerais de métal, déchets ou lingots."
            ),
            "qs_h3": "Extension, dépôt et assemblage",
            "qs_b3": (
                "En mode normal, glissez sur la machine un filament 3D et un lingot de pureté très élevée ou plus, séparément. Chaque paire ajoute une ligne aux deux grilles, jusqu’à 5. Pour emballer, utilisez Entrée.\n"
                "\n"
                "Chargez pastilles et bandelettes avec leur boîte, retirée une fois vide. Trois types de colis : ouvrables et restituables (ex. papier toilette, pilules), indémontables (ex. Grand filtre à eau, Botte de koton tissé) et ouvrables sans restitution (Matériel chimique pro, qui donne de grandes bouteilles)."
            ),
            "st_intro": "Échap → Paramètres → Atelier Artisanal. Certaines options exigent un redémarrage.",
            "st_op_h": "Commandes",
            "st_1": "· Double-clic sur un colis (par défaut : L’ouvrir)",
            "st_1b": (
                "Par défaut, le double-clic ouvre un colis pour y retirer ou ajouter des articles. Activer en retire un, Décharger tous.\n"
                "Avec « Le déballer », le double-clic retire tout. Ce qui ne tient pas reste dans le colis ; libérez de l’espace."
            ),
            "st_2": "· Détruire les colis vides (Activé)",
            "st_2b": "Désactivez cette option pour garder les colis vides après retrait ou utilisation du dernier article.",
            "st_opt_h": "Affichage et performances",
            "st_3": "· Badge de quantité des colis (Activé)",
            "st_3b": "Affiche le nombre restant en bas à droite : orange dès 90 % pour les colis en grille, vert une fois plein. Remettez un colis entamé dans la Sortie de la machine d'emballage, ou déposez-y des articles de sa recette.",
            "st_4": "· Cache d'estimation (Désactivé · Perf.)",
            "st_4b": "Met en cache la valeur au survol des colis, réfrigérateurs et contenants pour limiter les saccades.",
            "st_5": "· Estimation à la demande (Désactivé · Perf.)",
            "st_5b": "Optimisation renforcée. Maintenez Alt gauche au survol pour afficher la valeur ; les offres de troc restent intactes.\nPrioritaire sur l'option ci-dessus.",
            "hc_1": (
                "Désactivé par défaut. Menu principal : au chargement ; en partie : redémarrage requis.\n\n"
                "Standard : 150, grilles 18×10. Hardcore : 550, grilles 6×6 au départ.\n\n"
                "· Énergie : insérez une pile ou source (y compris Convertisseur de courant) à gauche d'Emballer ; 2 énergie/colis.\n"
                "· Extension : glissez un Lingot de métal sur la machine (8 fois jusqu'à 18×10 ; +2 lignes aux étapes 4 et 8, +2 colonnes sinon)."
            ),
            "hc_warn": "Avant de basculer : videz Entrée, Sortie, pile et manuel de chaque machine d'emballage, puis sauvegardez.",
            "ot_h1": "Effet immédiat (sur Appliquer)",
            "ot_b1": (
                "· Recettes de lots du poste de finition (Activé)\n"
                "Ajoute un bouton Atelier près de Résultat pour produire flacons et lots de seringues.\n"
                "Désactiver met la sélection en pause sans la perdre."
            ),
            "ot_h2": "Avant chargement (Désactivés ; redémarrer)",
            "ot_b2": (
                "· Grade « Pureté absolue » : Les médicaments et le café purs à 100 % gagnent Pureté absolue (+250 % valeur, Luxe).\n"
                "\n"
                "· Fabrication : Zyanide & contraceptifs : Active les deux chaînes et notes. Retirez objets et liquides avant de désactiver.\n"
                "\n"
                "· Contenants d'eau multi-filtres : +2 filtres sur le Bidon d'eau, +3 sur le Réservoir d'eau. Retirez les filtres avant de désactiver.\n"
                "\n"
                "· Extension du réservoir SRC : Agrandissez le réservoir du SRC jusqu'à 50 L avec ferraille ou lingots. Capacité conservée après désactivation."
            ),
            "mix_raw_meat": "Toute viande crue",
            "mix_large_fish_fillet": "Filets de poisson",
            "mix_eel_fillet": "Filets d’anguille",
            "mix_nutrifruit": "Tous nutrifruits",
            "mix_fillerweed": "Toute pâlaitue",
            "mix_kotton_fiber": "Fibres de koton",
            "mix_meal_cap": "Amanites comestibles",
            "mix_dream_cap": "Amanites oniriques non comestibles",
            "mix_feces_medium": "Déjections animales",
            "mix_blank_keycard": "Toute carte d’accès",
            "mix_mag_10mm": "Tout chargeur",
            "mix_rds": "Rail et sous-canon",
            "mix_stock": "Crosses et canons",
            "mix_internal_springs": "Pièces spéciales",
            "toc_intro": (
                "Cliquez sur une catégorie pour y aller directement, ou feuilletez avec les flèches.\n"
                "Bleu : nombre d’objets. Grille rouge : cases disponibles. Les objets entre accolades peuvent être emballés seuls ou mélangés."
            ),
            "toc_lbl_sec_original": "1. Objets originaux",
            "toc_lbl_sec_vanilla": "2. Recettes du jeu",
            "toc_lbl_sec_food": "3. Aliments (17)",
            "toc_lbl_sec_drinks": "4. Boissons (15)",
            "toc_lbl_sec_produce": "5. Récoltes (8)",
            "toc_lbl_sec_farming": "6. Culture & brassage (12)",
            "toc_lbl_sec_household": "7. Quotidien (16)",
            "toc_lbl_sec_water": "8. Traitement de l'eau (6)",
            "toc_lbl_sec_medical": "9. Médical (24)",
            "toc_lbl_sec_industrial": "10. Industrie (19)",
            "toc_lbl_sec_weapons": "11. Armes et munitions (38)",
            "orig_txt": (
                "· Machine d'emballage : vendue par le Pr Jackson, voir Démarrer.\n"
                "· Café : récipient d'eau et de caféine au poste de finition, Café dans la Recette d'atelier. Sans impuretés, une tasse demande 125 mL d'eau et 75 mL de caféine. Les autres liquides réduisent la pureté.\n"
                "· Objets combinés indémontables : conservent liquides, goût, suspicion, contrebande et calories si tout est comestible ; durabilité totale ajustée (×1,5 filtres/koton, ×8/7 hydroseau, +15 % HydraTech).\n"
                "· Matériel chimique pro : s'ouvre en grandes bouteilles sans rendre l'origine (garde la suspicion).\n"
                "· Puce de récupération de scories (option Zyanide & contraceptifs) : chez Jackson le soir ; au four, le minerai de métal donne des scories."
            ),
            "van_note": "Requiert « Fabrication : Zyanide & contraceptifs ». Des notes de formule apparaissent aussi au comptoir (schéma page suivante).",
            "van_h1": "Pilules de Zyanide",
            "van_b1": (
                "1. Installez la puce dans un four et fondez du minerai de métal pour obtenir des scories à cristaux jaunes.\n"
                "2. Mixez, ajoutez autant d'acide que de poudre en volume, puis extrayez à 85–95 °C.\n"
                "3. À 45–55 °C, dosez la base pour qu'il en reste autant que d'extrait après neutralisation.\n"
                "4. Filtrez au koton tissé, séchez à l'évaporateur, pressez au poste de finition (0,6 mL/pilule)."
            ),
            "van_h2": "Pilules contraceptives",
            "van_b2": (
                "1. Mixez levure (2 mL) ou super levure (4 mL) ; préparez un liquide de matière végétale (amanite comestible).\n"
                "2. Mélangez matière végétale et extrait de levure à ~8:1 ; fermentez à 28–40 °C.\n"
                "3. Chauffez le même récipient à 45–55 °C pour convertir en contraceptif.\n"
                "4. Filtrez avec un filtre à eau, séchez à l'évaporateur, pressez (0,1 mL/pilule)."
            ),
        },
    },
    "de": {
        "book_title": "Handwerkswerkstatt-Handbuch",
        "item_desc": "Erklärt Verpackungsmaschine, Optionen und den illustrierten Rezeptkatalog.",
        "header": "Werkstatt-Handbuch",
        "tab_hint": "Hier wechseln",
        "tab_quickstart": "Schnellstart",
        "tab_settings": "Optionen",
        "tab_catalog": "Katalog",
        "page_titles": [
            "Schnellstart",
            "Schnellstart",
            "Verpackungsmodi",
            "Verpackungsmodi",
            "Hardcore-Modus",
            "Weitere Funktionen",
            "Inhalt",
            "1. Neue Gegenstände",
            "2. Basisspiel-Rezepte",
            "2. Rezepte · Ablauf",
            "3. Lebensmittel (1/4)",
            "3. Lebensmittel (2/4)",
            "3. Lebensmittel (3/4)",
            "3. Lebensmittel (4/4)",
            "4. Getränke (1/3)",
            "4. Getränke (2/3)",
            "4. Getränke (3/3)",
            "5. Ernte (1/2)",
            "5. Ernte (2/2)",
            "6. Anbau & Brauen (1/3)",
            "6. Anbau & Brauen (2/3)",
            "6. Anbau & Brauen (3/3)",
            "7. Haushalt (1/4)",
            "7. Haushalt (2/4)",
            "7. Haushalt (3/4)",
            "7. Haushalt (4/4)",
            "8. Wasserbedarf (1/2)",
            "8. Wasserbedarf (2/2)",
            "9. Medizin (1/5)",
            "9. Medizin (2/5)",
            "9. Medizin (3/5)",
            "9. Medizin (4/5)",
            "9. Medizin (5/5)",
            "10. Industrie (1/4)",
            "10. Industrie (2/4)",
            "10. Industrie (3/4)",
            "10. Industrie (4/4)",
            "11. Waffen und Munition (1/8)",
            "11. Waffen und Munition (2/8)",
            "11. Waffen und Munition (3/8)",
            "11. Waffen und Munition (4/8)",
            "11. Waffen und Munition (5/8)",
            "11. Waffen und Munition (6/8)",
            "11. Waffen und Munition (7/8)",
            "11. Waffen und Munition (8/8)",
        ],
        "elements": {
            "qs_h1": "Beschaffung & Bedienung",
            "qs_b1": (
                "Dr. Jackson bringt beim ersten Besuch eine Verpackungsmaschine mit. Sonst gibt es sie nach Ladenschluss in seinem Laden.\n"
                "\n"
                "Ware links in die Eingabe legen, Verpacken drücken und rechts aus der Ausgabe nehmen. Ist „Volle Pakete ausgeben“ aus, reicht bei nachfüllbaren Paketen ein Stück.\n"
                "\n"
                "Pakete verkaufen, öffnen oder auf passende Ziele ziehen. Mixer, Schmelzofen, 3D-Drucker u. a. nehmen Materialpakete an. Reiter wechseln Kapitel, Pfeile die Seite."
            ),
            "qs_h2": "Feste Menge & Mischpakete",
            "qs_b2": (
                "Je Schachtel 9 Rogen einer Art, befruchtet und unbefruchtet gemischt. Je Eimer 9 Blühbeeren, je Haufen 6 Fischreste.\n"
                "\n"
                "Pakete mit Fleisch, Filets und Ähnlichem zählen belegte Felder. Mit „Volle Pakete ausgeben“ brauchen sie 90 % Füllgrad.\n"
                "\n"
                "Ein Paket fasst 24 Schrauben, Kabel oder Druckmaterial bzw. 12 Elektronikteile, Waffenteile, Metallschrott, Metallerz, Müll oder Metallbarren."
            ),
            "qs_h3": "Ausbau, Eingabe & Herstellung",
            "qs_b3": (
                "Im Normalmodus je ein 3D-Druckfilament und einen Metallbarren (Reinheit sehr hoch oder besser) einzeln auf die Maschine ziehen. Pro Paar wachsen beide Raster um eine Reihe, maximal 5. Zum Verpacken die Eingabe nutzen.\n"
                "\n"
                "Tabletten und Teststreifen samt Behälter einlegen; leere verschwinden. Drei Paketarten: wiederherstellbar (z. B. Toilettenpapier, Pillen), nicht zerlegbar (z. B. Großer Wasserfilter, Bündel Kaumwollstoff) sowie zerlegbar ohne Rückgabe (Profi-Chemiezubehör ergibt große Flaschen)."
            ),
            "st_intro": "Esc → Optionen → Handwerkswerkstatt. Mit Übernehmen wirksam, manche erst nach Neustart.",
            "st_op_h": "Steuerung",
            "st_1": "· Doppelklick auf ein Paket (Standard: Öffnen)",
            "st_1b": (
                "Standardmäßig öffnet ein Doppelklick ein Paket zum Entnehmen und Einlegen. Aktivieren entnimmt ein Stück, Entladen alles.\n"
                "Mit „Auspacken“ entnimmt der Doppelklick alles. Was nicht passt, bleibt im Paket; schaffe zuerst Platz."
            ),
            "st_2": "· Leere Pakete entfernen (An)",
            "st_2b": "Ausschalten, um Pakete nach Entnahme oder Verbrauch des letzten Stücks leer zu behalten.",
            "st_opt_h": "Anzeige und Leistung",
            "st_3": "· Paket-Mengenabzeichen (An)",
            "st_3b": "Zeigt die Restmenge unten rechts: Rasterpakete ab 90 % orange, volle Pakete grün. Teilpakete zurück in die Ausgabe der Verpackungsmaschine legen oder passende Ware direkt darauf ziehen.",
            "st_4": "· Behälter-Wertcache (Aus · Leistung)",
            "st_4b": "Speichert geschätzte Werte beim Überfahren von Paketen, Kühlschränken und Behältern gegen Ruckler.",
            "st_5": "· Schätzung auf Abruf (Aus · Leistung)",
            "st_5b": "Stärkere Optimierung. Schätzwert erscheint nur bei gedrücktem Alt links; Handelsangebote bleiben normal.\nÜberschreibt die Option darüber.",
            "hc_1": (
                "Standardmäßig aus. Im Hauptmenü beim Laden wirksam; im Spiel Neustart nötig.\n\n"
                "Standard: 150, 18×10-Raster. Hardcore: 550, Start mit 6×6 auf beiden Seiten.\n\n"
                "· Strom: Batterie oder Stromquelle (auch Stromwandler) links von Verpacken einsetzen; 2 Energie/Paket.\n"
                "· Ausbau: Metallbarren auf die Maschine ziehen (8× bis 18×10; Schritt 4 & 8 +2 Zeilen, sonst +2 Spalten)."
            ),
            "hc_warn": "Vor dem Umschalten: Eingabe, Ausgabe, Strom- und Handbuchfach jeder Verpackungsmaschine leeren und speichern.",
            "ot_h1": "Sofort wirksam (nach Übernehmen)",
            "ot_b1": (
                "· Paketrezepte des Chemikalien-Konfektionsmoduls (An)\n"
                "Fügt neben Ausgabe den Werkstatt-Button für Pillen-, Pulver- und Injektorpakete hinzu.\n"
                "Ausschalten pausiert Pakete, merkt sich aber die Auswahl."
            ),
            "ot_h2": "Vor Spielstand (Aus; im Spiel Neustart)",
            "ot_b2": (
                "· Reinheitsgrad „Absolut rein“: Medikamente und Kaffee mit 100 % Reinheit erhalten Absolut rein (+250 % Wert, Luxus).\n"
                "\n"
                "· Zyanid- & Antibabypillen-Herstellung: Aktiviert beide Rezeptketten und Notizen. Vor Deaktivierung Artikel/Flüssigkeiten entfernen.\n"
                "\n"
                "· Mehrfachfilter-Wasserbehälter: +2 Filterplätze für Krug Wasser, +3 für Wassertank. Filter vor Deaktivierung herausnehmen.\n"
                "\n"
                "· Aquakultursystem-Tankerweiterung: Erweitere den Tank bis 50 L mit Metallschrott oder Metallbarren. Kapazität bleibt erhalten."
            ),
            "mix_raw_meat": "Rohes Fleisch",
            "mix_large_fish_fillet": "Fischfilets",
            "mix_eel_fillet": "Aalfilets",
            "mix_nutrifruit": "Nutrifrüchte",
            "mix_fillerweed": "Füllkraut",
            "mix_kotton_fiber": "Kaumwollfasern",
            "mix_meal_cap": "Essbare Kappen",
            "mix_dream_cap": "Ungenießbare Traumkappen",
            "mix_feces_medium": "Tierkot",
            "mix_blank_keycard": "Alle Schlüsselkarten",
            "mix_mag_10mm": "Alle Magazine",
            "mix_rds": "Schiene & Unterlauf",
            "mix_stock": "Schäfte & Läufe",
            "mix_internal_springs": "Spezialteile",
            "toc_intro": (
                "Wähle unten eine Kategorie zum Springen oder blättere mit den Pfeilen.\n"
                "Blau zeigt die Stückzahl, das rote Raster die Felder. Artikel an einer Klammer lassen sich einzeln oder gemischt verpacken."
            ),
            "toc_lbl_sec_original": "1. Neue Gegenstände",
            "toc_lbl_sec_vanilla": "2. Basisspiel-Rezepte",
            "toc_lbl_sec_food": "3. Lebensmittel (17)",
            "toc_lbl_sec_drinks": "4. Getränke (15)",
            "toc_lbl_sec_produce": "5. Ernte (8)",
            "toc_lbl_sec_farming": "6. Anbau & Brauen (12)",
            "toc_lbl_sec_household": "7. Haushalt (16)",
            "toc_lbl_sec_water": "8. Wasserbedarf (6)",
            "toc_lbl_sec_medical": "9. Medizin (24)",
            "toc_lbl_sec_industrial": "10. Industrie (19)",
            "toc_lbl_sec_weapons": "11. Waffen und Munition (38)",
            "orig_txt": (
                "· Verpackungsmaschine: verkauft Dr. Jackson, siehe Schnellstart.\n"
                "· Kaffee: Behälter mit Wasser und Koffein ins Chemikalien-Konfektionsmodul, Kaffee im Werkstatt-Rezept wählen. Ohne Verunreinigungen pro Tasse 125 mL Wasser und 75 mL Koffein. Andere Flüssigkeiten senken die Reinheit.\n"
                "· Nicht zerlegbare Verbundobjekte: übernehmen Flüssigkeiten, Geschmack, Verdacht, Schmuggelware und Kalorien bei reiner Nahrung; Gesamthaltbarkeit skaliert (1,5× Filter/Stoff, 8/7× Hydroschilf, +15 % HydraTech).\n"
                "· Profi-Chemiezubehör: ergibt große Flaschen statt der Originale (übernimmt Verdacht).\n"
                "· Schlacken-Rückgewinnungschip (Zyanid- & Antibabypillen-Herstellung): nach Ladenschluss bei Jackson; im Schmelzofen gibt Metallerz Schlacke."
            ),
            "van_note": "Erfordert „Zyanid- & Antibabypillen-Herstellung“. Bei Ladenöffnung liegen auch Rezeptnotizen auf dem Tresen (Ablauf nächste Seite).",
            "van_h1": "Zyanid-Pillen",
            "van_b1": (
                "1. Schlacken-Rückgewinnungschip im Schmelzofen einsetzen, Metallerz zu Gelbkristallschlacke schmelzen.\n"
                "2. Schlacke mixen, gleich viel Säure wie Pulver zugeben und bei 85–95 °C extrahieren.\n"
                "3. Auf 45–55 °C abkühlen. Nach der Neutralisation muss das Basenvolumen dem Extrakt entsprechen.\n"
                "4. Mit Kaumwollstoff filtern, verdampfen, im Chemikalien-Konfektionsmodul pressen (0,6 mL/Pille)."
            ),
            "van_h2": "Antibabypillen",
            "van_b2": (
                "1. Hefe (2 mL) oder Superhefe (4 mL) mixen; Pflanzenmaterial-Mix vorbereiten (z. B. Mahlkappe).\n"
                "2. Pflanzenmaterial & Hefekomponente ca. 8:1 mischen; bei 28–40 °C vergären.\n"
                "3. Denselben Behälter auf 45–55 °C erhitzen (Umwandlung in Wirkstoff).\n"
                "4. Mit Wasserfilter filtern, im Verdampfer trocknen, pressen (0,1 mL/Pille)."
            ),
        },
    },
    "ja": {
        "book_title": "匠作工房ガイド",
        "item_desc": "梱包機の使い方、工房設定、全レシピ図鑑をまとめたガイド。",
        "header": "匠作工房マニュアル",
        "tab_hint": "ここで切替",
        "tab_quickstart": "基本ガイド",
        "tab_settings": "設定",
        "tab_catalog": "レシピ図鑑",
        "page_titles": [
            "基本ガイド",
            "基本ガイド",
            "梱包モード",
            "梱包モード",
            "ハードコアモード",
            "その他の機能",
            "目次",
            "1. オリジナルアイテム",
            "2. バニラアイテムレシピ",
            "2. バニラレシピ・手順図",
            "3. 食料 (1/4)",
            "3. 食料 (2/4)",
            "3. 食料 (3/4)",
            "3. 食料 (4/4)",
            "4. 飲料 (1/3)",
            "4. 飲料 (2/3)",
            "4. 飲料 (3/3)",
            "5. 農産物 (1/2)",
            "5. 農産物 (2/2)",
            "6. 栽培・醸造素材 (1/3)",
            "6. 栽培・醸造素材 (2/3)",
            "6. 栽培・醸造素材 (3/3)",
            "7. 日用品 (1/4)",
            "7. 日用品 (2/4)",
            "7. 日用品 (3/4)",
            "7. 日用品 (4/4)",
            "8. 浄水用品 (1/2)",
            "8. 浄水用品 (2/2)",
            "9. 医薬品・医療品 (1/5)",
            "9. 医薬品・医療品 (2/5)",
            "9. 医薬品・医療品 (3/5)",
            "9. 医薬品・医療品 (4/5)",
            "9. 医薬品・医療品 (5/5)",
            "10. 工業素材 (1/4)",
            "10. 工業素材 (2/4)",
            "10. 工業素材 (3/4)",
            "10. 工業素材 (4/4)",
            "11. 武器・弾薬 (1/8)",
            "11. 武器・弾薬 (2/8)",
            "11. 武器・弾薬 (3/8)",
            "11. 武器・弾薬 (4/8)",
            "11. 武器・弾薬 (5/8)",
            "11. 武器・弾薬 (6/8)",
            "11. 武器・弾薬 (7/8)",
            "11. 武器・弾薬 (8/8)",
        ],
        "elements": {
            "qs_h1": "入手と基本操作",
            "qs_b1": (
                "ジャックソン博士は初訪問時に梱包機を持参します。逃した場合は、閉店後に博士の店で購入できます。\n"
                "\n"
                "左の「投入」に品物を入れ、「梱包」を押して右の「出力」から受け取ります。「満杯で出荷」がオフなら補充できるパックは1個から作れます。\n"
                "\n"
                "パックは丸ごと売るか、開いて中身を取り出せます。素材パックは対応する対象へドラッグして使えます。ブレンダー・溶鉱炉・3Dプリンター等は素材パックを受け付けます。右のタブで章を、下の矢印でページを切り替えます。"
            ),
            "qs_h2": "固定個数と混載梱包",
            "qs_b2": (
                "同じ魚種の受精卵と未受精卵は合わせて9個で1箱。ブルームベリーは9個で1バケツ、魚の内臓は6個で1山。\n"
                "\n"
                "生肉や切り身などのパックは使用マス数で容量を計算します。「満杯で出荷」を有効にすると90%以上で梱包します。\n"
                "\n"
                "ネジ・ケーブル・印刷材は24個、電子部品・銃部品・金属くず・鉱石・ガラクタ・インゴットは12個です。"
            ),
            "qs_h3": "拡張・投入・合成",
            "qs_b3": (
                "通常モードでも、3Dプリンター用フィラメント1個と純度が「非常に高い」以上の金属インゴット1個を別々に本体へドラッグすると、両側に1行ずつ、最大5行追加できます。梱包だけなら「投入」に入れてください。\n"
                "\n"
                "浄水錠と水質試験紙は容器ごと投入でき、空容器は消えます。パックは3種類：開けて元に戻せる品（トイレットペーパー、薬など）、分解不可の合成品（大型ろ過器、コットン生地の束など）、元に戻らず開封する品（業務用化学用品、大瓶になる）。"
            ),
            "st_intro": "Esc → 設定 → 匠作工房。「適用」で反映、一部は再起動が必要です。",
            "st_op_h": "操作設定",
            "st_1": "・パックをダブルクリック（初期設定：開く）",
            "st_1b": (
                "初期設定では、ダブルクリックでパックを開き、1個ずつ出し入れできます。「起動する」は1個、「中身を抜く」はすべて取り出します。\n"
                "「一括展開」にするとダブルクリックで全展開します。入りきらない品はパックに残ります。"
            ),
            "st_2": "・空になったパックを自動破棄（初期オン）",
            "st_2b": "オフにすると、最後の1個を取り出したり使い切ったりしても空のパックが残り、補充して再利用できます。",
            "st_opt_h": "表示と最適化",
            "st_3": "・パック残数バッジ（初期オン）",
            "st_3b": "パック右下に残り個数を表示します。マス詰めは90%以上でオレンジ、満杯で緑。未満杯のパックは梱包機の「出力」に戻せるほか、合う品を重ねて直接追加できます。",
            "st_4": "・容器ホバー評価の最適化（初期オフ・最適化）",
            "st_4b": "パックや冷蔵庫などのホバー時評価をキャッシュし、カーソル通過時のカクつきを減らします。",
            "st_5": "・容器のオンデマンド評価（初期オフ・最適化）",
            "st_5b": "より強力な最適化。左Altを押している間のみ評価額を表示します（交渉価格は常時表示）。\n上の項目と併用時は本項目が優先されます。",
            "hc_1": (
                "初期オフ。メインメニュー変更はロード時反映、ゲーム内変更は再起動が必要です。\n\n"
                "通常は価格150・18×10。ハードコアは価格550で両方6×6から開始します。\n\n"
                "・電源：「梱包」左に電源（電池・電流コンバーター等）を装着。1梱包ごとに2エネルギー消費。\n"
                "・拡張：インゴットを本体へドラッグ（1個で同時拡張、計8回で18×10。4・8回目は+2行、他は+2列）。"
            ),
            "hc_warn": "切替前の注意：オン／オフ前に全梱包機の投入・出力・電源・説明書スロットを空にしてセーブしてください。",
            "ot_h1": "即時反映（「適用」で反映）",
            "ot_b1": (
                "・化学フィニッシャーのパックレシピ（初期オン）\n"
                "バニラ「出力」の横に「工房製作」ボタンを追加し、錠剤瓶・粉末瓶・注射器パックを直接製作できます。\n"
                "オフの間は選択を保持したまま一時停止します。"
            ),
            "ot_h2": "ロード前反映（初期オフ・ゲーム内変更は再起動）",
            "ot_b2": (
                "・「至純級」グレード：純度100%の薬品とコーヒーが「至純級」（価値+250%、贅沢品）になります。\n"
                "\n"
                "・ジアン化物錠剤＆避妊薬の製作：2系統の化学反応とレシピメモを追加。オフ前に既存セーブの関連品と液体を処分してください。\n"
                "\n"
                "・大容量ろ過水容器：水差しに2枠、貯水タンクに3枠のろ過器スロットを追加。オフ前に装着済みろ過器を外してください。\n"
                "\n"
                "・循環式養殖システム水タンク拡張：金属くずやインゴットで最大50 Lまで拡張可。オフ後も拡張済み容量は維持されます。"
            ),
            "mix_raw_meat": "各種生肉",
            "mix_large_fish_fillet": "各種魚の切り身",
            "mix_eel_fillet": "各種ウナギの切り身",
            "mix_nutrifruit": "ニュートリフルーツ",
            "mix_fillerweed": "フィラーウィード",
            "mix_kotton_fiber": "各種ワタの繊維",
            "mix_meal_cap": "食用キノコ",
            "mix_dream_cap": "食用不可のドリームキノコ",
            "mix_feces_medium": "各種動物のフン",
            "mix_blank_keycard": "各種キーカード",
            "mix_mag_10mm": "各種マガジン",
            "mix_rds": "レール・アンダーバレル",
            "mix_stock": "ストック・バレル",
            "mix_internal_springs": "特殊パーツ",
            "toc_intro": (
                "カテゴリを選ぶか、下の矢印でページをめくれます。\n"
                "青は個数、赤は総マス数。括弧内の品は単独でも混載でも梱包できます。"
            ),
            "toc_lbl_sec_original": "1. オリジナルアイテム",
            "toc_lbl_sec_vanilla": "2. バニラアイテムレシピ",
            "toc_lbl_sec_food": "3. 食料（17）",
            "toc_lbl_sec_drinks": "4. 飲料（15）",
            "toc_lbl_sec_produce": "5. 農産物（8）",
            "toc_lbl_sec_farming": "6. 栽培・醸造素材（12）",
            "toc_lbl_sec_household": "7. 日用品（16）",
            "toc_lbl_sec_water": "8. 浄水用品（6）",
            "toc_lbl_sec_medical": "9. 医薬品・医療品（24）",
            "toc_lbl_sec_industrial": "10. 工業素材（19）",
            "toc_lbl_sec_weapons": "11. 武器・弾薬（38）",
            "orig_txt": (
                "・梱包機：ジャックソン博士が販売（「基本ガイド」参照）。\n"
                "・コーヒー：水とカフェインを含む容器を化学フィニッシャーに入れ、「工房レシピ」で選択。不純物がなければ1杯に水125 mL、カフェイン75 mLを使用。他の液体は純度を下げます。\n"
                "・分解不可の合成品：液体・風味・盗品熱・禁制品・全食品時のカロリーを引き継ぎ、合計耐久度を換算（ろ過器/自浄/生地は1.5倍、ハイドロリードは8/7倍、HydraTechは+15%）。\n"
                "・業務用化学用品：開封すると元に戻らず大瓶になります（盗品熱を引き継ぎ）。\n"
                "・スラグ回収チップ（ジアン化物錠剤＆避妊薬の製作）：閉店後に博士の店で購入。溶鉱炉で黄晶スラグを回収。"
            ),
            "van_note": "「ジアン化物錠剤＆避妊薬の製作」オンが必要です。開店時にカウンターへレシピメモも届きます（次頁に手順図）。",
            "van_h1": "ジアン化物錠剤",
            "van_b1": (
                "1. 溶鉱炉にスラグ回収チップを装着し、鉱石を製錬して黄晶スラグを得る。\n"
                "2. スラグを粉砕し、黄晶パウダーと同じ体積の酸を加え、85〜95°Cで抽出。\n"
                "3. 45〜55°Cに冷やして塩基を加え、中和後の塩基を抽出液と同量にする。\n"
                "4. コットン生地でろ過→エバポレーターで乾燥→化学フィニッシャーで成形（0.6 mL/錠）。"
            ),
            "van_h2": "避妊薬",
            "van_b2": (
                "1. 酵母(2 mL)または超酵母(4 mL)を処理し、植物性物質液（ミールキノコ等）を用意。\n"
                "2. 植物性物質と酵母成分を約8:1で混ぜ、28〜40°Cで発酵（ステロイド中間体）。\n"
                "3. 同じ容器を45〜55°Cへ加熱し避妊薬成分へ転化。\n"
                "4. 通常のろ過器でろ過→エバポレーターで乾燥→成形（0.1 mL/錠）。"
            ),
        },
    },
    "pl": {
        "book_title": "Poradnik Warsztatu Rzemieślniczego",
        "item_desc": "Opisuje maszynę pakującą, ustawienia warsztatu oraz ilustrowany katalog receptur.",
        "header": "Podręcznik Warsztatu",
        "tab_hint": "Przełącz tutaj",
        "tab_quickstart": "Start",
        "tab_settings": "Opcje",
        "tab_catalog": "Katalog",
        "page_titles": [
            "Szybki start",
            "Szybki start",
            "Tryby pakowania",
            "Tryby pakowania",
            "Tryb hardcore",
            "Inne funkcje",
            "Spis treści",
            "1. Nowe przedmioty",
            "2. Receptury z gry",
            "2. Receptury · Schemat",
            "3. Żywność (1/4)",
            "3. Żywność (2/4)",
            "3. Żywność (3/4)",
            "3. Żywność (4/4)",
            "4. Napoje (1/3)",
            "4. Napoje (2/3)",
            "4. Napoje (3/3)",
            "5. Plony (1/2)",
            "5. Plony (2/2)",
            "6. Uprawa i warzenie (1/3)",
            "6. Uprawa i warzenie (2/3)",
            "6. Uprawa i warzenie (3/3)",
            "7. Domowe (1/4)",
            "7. Domowe (2/4)",
            "7. Domowe (3/4)",
            "7. Domowe (4/4)",
            "8. Uzdatnianie wody (1/2)",
            "8. Uzdatnianie wody (2/2)",
            "9. Medyczne (1/5)",
            "9. Medyczne (2/5)",
            "9. Medyczne (3/5)",
            "9. Medyczne (4/5)",
            "9. Medyczne (5/5)",
            "10. Przemysłowe (1/4)",
            "10. Przemysłowe (2/4)",
            "10. Przemysłowe (3/4)",
            "10. Przemysłowe (4/4)",
            "11. Broń i amunicja (1/8)",
            "11. Broń i amunicja (2/8)",
            "11. Broń i amunicja (3/8)",
            "11. Broń i amunicja (4/8)",
            "11. Broń i amunicja (5/8)",
            "11. Broń i amunicja (6/8)",
            "11. Broń i amunicja (7/8)",
            "11. Broń i amunicja (8/8)",
        ],
        "elements": {
            "qs_h1": "Zdobywanie i obsługa",
            "qs_b1": (
                "Dr Jackson przynosi maszynę pakującą przy pierwszej wizycie. Jeśli ją przegapisz, kup ją w jego sklepie po zamknięciu.\n"
                "\n"
                "Włóż towar na Wejście, kliknij Pakuj i odbierz go z Wyjścia. Bez „Wydawaj pełne paczki” jedna sztuka wystarczy do paczek, które można uzupełniać.\n"
                "\n"
                "Paczki można sprzedać, otworzyć lub przeciągnąć na pasujący cel. Blender, Piec, Drukarka 3D i inne przyjmują paczki materiałów. Zakładki zmieniają rozdział, strzałki stronę."
            ),
            "qs_h2": "Stała liczba i mieszane paczki",
            "qs_b2": (
                "Do pudełka wchodzi 9 sztuk ikry jednego gatunku, zapłodnionej lub nie. Wiadro mieści 9 KwiatoGód, a sterta to 6 odpadków rybnych.\n"
                "\n"
                "Paczki z mięsem, filetami itp. liczą zajęte pola. Przy „Wydawaj pełne paczki” wymagają 90% zapełnienia.\n"
                "\n"
                "Paczka mieści 24 śruby, przewody lub filament, albo 12 części elektronicznych, części broni, złomu, rudy metalu, szrotu lub sztabek."
            ),
            "qs_h3": "Rozbudowa, wkład i łączenie",
            "qs_b3": (
                "W trybie zwykłym przeciągnij osobno na maszynę filament 3D i sztabkę o co najmniej bardzo wysokiej czystości. Każda para dodaje rząd po obu stronach, maks. 5. Do pakowania użyj pola Wejście.\n"
                "\n"
                "Włóż tabletki i paski w pojemnikach; puste znikną. Są trzy rodzaje paczek: otwierane z odzyskiem (np. papier, tabletki), nierozkładalne (np. Duży filtr do wody, Pęk tkaniny z baxełny) oraz otwierane bez odzysku (Profesjonalne środki chemiczne dają duże butelki)."
            ),
            "st_intro": "Esc → Opcje → Warsztat Rzemieślniczy. Działa po Zastosuj, niektóre opcje po restarcie.",
            "st_op_h": "Obsługa",
            "st_1": "· Dwuklik paczki (domyślnie: Otwórz)",
            "st_1b": (
                "Domyślnie dwuklik otwiera paczkę, by wyjmować i dokładać. Aktywuj wyjmuje sztukę, Rozładuj wszystko.\n"
                "Przy „Rozpakuj” dwuklik wyjmuje wszystko. Co się nie zmieści, zostaje w paczce."
            ),
            "st_2": "· Usuwaj puste paczki (Wł.)",
            "st_2b": "Wyłącz, by zachować puste paczki po wyjęciu lub zużyciu ostatniej sztuki.",
            "st_opt_h": "Wyświetlanie i wydajność",
            "st_3": "· Znacznik liczby w paczce (Wł.)",
            "st_3b": "Pokazuje liczbę sztuk w prawym dolnym rogu: paczki siatkowe od 90% na pomarańczowo, pełne na zielono. Niepełne paczki odłóż do Wyjścia maszyny pakującej albo upuść na nie pasujące przedmioty.",
            "st_4": "· Bufor wyceny pojemników (Wył. · Wyd.)",
            "st_4b": "Zapamiętuje wycenę po najechaniu na paczki, lodówki i pojemniki, zmniejszając przycięcia.",
            "st_5": "· Wycena na żądanie (Wył. · Wyd.)",
            "st_5b": "Mocniejsza optymalizacja. Przytrzymaj lewy Alt nad pojemnikiem, aby zobaczyć cenę; handel działa normalnie.\nMa pierwszeństwo nad opcją wyżej.",
            "hc_1": (
                "Domyślnie wył. W menu głównym działa po wczytaniu; w grze wymaga restartu.\n\n"
                "Standard: 150, siatki 18×10. Hardcore: 550, start od 6×6 po obu stronach.\n\n"
                "· Zasilanie: włóż baterię lub źródło prądu (w tym Konwerter prądu) na lewo od Pakuj; 2 energii/paczkę.\n"
                "· Rozbudowa: przeciągnij Sztabkę metalu na maszynę (8× do 18×10; kroki 4 i 8 +2 wiersze, reszta +2 kolumny)."
            ),
            "hc_warn": "Przed przełączeniem: opróżnij Wejście, Wyjście, slot zasilania i poradnika każdej maszyny pakującej, potem zapisz.",
            "ot_h1": "Natychmiastowe (po Zastosuj)",
            "ot_b1": (
                "· Receptury paczek wykańczacza chemicznego (Wł.)\n"
                "Dodaje przycisk Warsztat obok Wyjścia do produkcji paczek tabletek, proszku i strzykawek.\n"
                "Wyłączenie pauzuje paczki bez utraty wyboru."
            ),
            "ot_h2": "Przed wczytaniem (Wył.; w grze restart)",
            "ot_b2": (
                "· Klasa «Absolutna czystość»: Leki i kawa o czystości 100% otrzymują Absolutną czystość (+250% wartości, Luksus).\n"
                "\n"
                "· Wytwarzanie zyjanku i antykoncepcji: Włącza oba łańcuchy i notatki. Usuń przedmioty i płyny przed wyłączeniem.\n"
                "\n"
                "· Wielofiltrowe pojemniki na wodę: +2 sloty filtrów w Dzbanku wody, +3 w Zbiorniku na wodę. Wyjmij filtry przed wyłączeniem.\n"
                "\n"
                "· Rozbudowa zbiornika RAS: Powiększ zbiornik RAS do 50 L złomem lub sztabkami metalu. Pojemność pozostaje po wyłączeniu."
            ),
            "mix_raw_meat": "Surowe mięso",
            "mix_large_fish_fillet": "Filety rybne",
            "mix_eel_fillet": "Filety z węgorza",
            "mix_nutrifruit": "Pożywnowoce",
            "mix_fillerweed": "Zapchwast",
            "mix_kotton_fiber": "Włókna baxełny",
            "mix_meal_cap": "Jadalne kapelusze",
            "mix_dream_cap": "Niejadalne snówki",
            "mix_feces_medium": "Odchody zwierząt",
            "mix_blank_keycard": "Karty dostępu",
            "mix_mag_10mm": "Dowolny magazynek",
            "mix_rds": "Szyna i pod lufę",
            "mix_stock": "Kolby i lufy",
            "mix_internal_springs": "Części specjalne",
            "toc_intro": (
                "Wybierz kategorię poniżej, aby przejść na jej pierwszą stronę, lub przeglądaj strzałkami.\n"
                "Niebieski oznacza liczbę sztuk, a czerwona siatka liczbę pól. Rzeczy w klamrze można pakować osobno lub razem."
            ),
            "toc_lbl_sec_original": "1. Nowe przedmioty",
            "toc_lbl_sec_vanilla": "2. Receptury z gry",
            "toc_lbl_sec_food": "3. Żywność (17)",
            "toc_lbl_sec_drinks": "4. Napoje (15)",
            "toc_lbl_sec_produce": "5. Plony (8)",
            "toc_lbl_sec_farming": "6. Uprawa i warzenie (12)",
            "toc_lbl_sec_household": "7. Domowe (16)",
            "toc_lbl_sec_water": "8. Uzdatnianie wody (6)",
            "toc_lbl_sec_medical": "9. Medyczne (24)",
            "toc_lbl_sec_industrial": "10. Przemysłowe (19)",
            "toc_lbl_sec_weapons": "11. Broń i amunicja (38)",
            "orig_txt": (
                "· Maszyna pakująca: sprzedaje ją dr Jackson, patrz Szybki start.\n"
                "· Kawa: włóż do wykańczacza chemicznego pojemnik z wodą i kofeiną i wybierz Kawę w Recepturze warsztatu. Bez domieszek na filiżankę potrzeba 125 mL wody i 75 mL kofeiny. Inne płyny obniżają czystość.\n"
                "· Przedmioty nierozkładalne: przejmują płyny, smak, podejrzenie, kontrabandę i kalorie, gdy wszystko to żywność; łączna trwałość skaluje się (1,5× filtry/tkanina, 8/7× hydrotrzcina, +15% HydraTech).\n"
                "· Profesjonalne środki chemiczne: dają duże butelki zamiast oryginałów (przejmują podejrzenie).\n"
                "· Moduł odzysku żużla (wytwarzanie zyjanku i antykoncepcji): u Jacksona po zamknięciu; w piecu ruda metalu daje też żużel."
            ),
            "van_note": "Wymaga opcji «Wytwarzanie zyjanku i antykoncepcji». Po otwarciu sklepu notatki pojawią się też na ladzie (schemat obok).",
            "van_h1": "Tabletki zyjanku",
            "van_b1": (
                "1. Zamontuj moduł odzysku żużla w piecu i przetop rudę metalu na żółtokrystaliczny żużel.\n"
                "2. Zblenduj żużel, dodaj tyle kwasu, ile jest proszku, i ekstrahuj w 85–95°C.\n"
                "3. Ostudź do 45–55°C. Po neutralizacji ma pozostać tyle zasady, ile jest ekstraktu.\n"
                "4. Przefiltruj przez tkaninę z baxełny, wysusz w parowniku, uformuj w wykańczaczu (0,6 mL/szt.)."
            ),
            "van_h2": "Tabletki antykoncepcyjne",
            "van_b2": (
                "1. Zblenduj drożdże (2 mL) lub superdrożdże (4 mL); przygotuj płyn z materią roślinną (np. jedzeniówka).\n"
                "2. Zmieszaj materię roślinną i składnik drożdżowy ~8:1; fermentuj w 28–40°C.\n"
                "3. Podgrzej ten sam pojemnik do 45–55°C, aby uzyskać środek antykoncepcyjny.\n"
                "4. Przefiltruj zwykłym filtrem do wody, wysusz w parowniku, uformuj (0,1 mL/szt.)."
            ),
        },
    },
    "ru": {
        "book_title": "Руководство ремесленной мастерской",
        "item_desc": "Описывает упаковочную машину, настройки мастерской и иллюстрированный каталог рецептов.",
        "header": "Справочник мастерской",
        "tab_hint": "Переключить",
        "tab_quickstart": "Основы",
        "tab_settings": "Настройки",
        "tab_catalog": "Каталог",
        "page_titles": [
            "Быстрый старт",
            "Быстрый старт",
            "Режимы упаковки",
            "Режимы упаковки",
            "Хардкорный режим",
            "Прочие функции",
            "Содержание",
            "1. Новые предметы",
            "2. Рецепты базовой игры",
            "2. Рецепты · Схема",
            "3. Еда (1/4)",
            "3. Еда (2/4)",
            "3. Еда (3/4)",
            "3. Еда (4/4)",
            "4. Напитки (1/3)",
            "4. Напитки (2/3)",
            "4. Напитки (3/3)",
            "5. Урожай (1/2)",
            "5. Урожай (2/2)",
            "6. Выращивание и брожение (1/3)",
            "6. Выращивание и брожение (2/3)",
            "6. Выращивание и брожение (3/3)",
            "7. Хозтовары (1/4)",
            "7. Хозтовары (2/4)",
            "7. Хозтовары (3/4)",
            "7. Хозтовары (4/4)",
            "8. Очистка воды (1/2)",
            "8. Очистка воды (2/2)",
            "9. Медицина (1/5)",
            "9. Медицина (2/5)",
            "9. Медицина (3/5)",
            "9. Медицина (4/5)",
            "9. Медицина (5/5)",
            "10. Промматериалы (1/4)",
            "10. Промматериалы (2/4)",
            "10. Промматериалы (3/4)",
            "10. Промматериалы (4/4)",
            "11. Оружие и боеприпасы (1/8)",
            "11. Оружие и боеприпасы (2/8)",
            "11. Оружие и боеприпасы (3/8)",
            "11. Оружие и боеприпасы (4/8)",
            "11. Оружие и боеприпасы (5/8)",
            "11. Оружие и боеприпасы (6/8)",
            "11. Оружие и боеприпасы (7/8)",
            "11. Оружие и боеприпасы (8/8)",
        ],
        "elements": {
            "qs_h1": "Получение и работа",
            "qs_b1": (
                "Доктор Джексон принесёт упаковочную машину при первом визите. Если пропустите, купите её в его лавке после закрытия.\n"
                "\n"
                "Положите товар в «Загрузку», нажмите «Упаковать» и заберите его из «Выхода». Без «Выдачи полных упаковок» для пополняемых упаковок хватит одной штуки.\n"
                "\n"
                "Упаковки можно продать, открыть или перетащить на подходящую цель. Блендер, горн, 3D-принтер и др. принимают упаковки материалов. Вкладки меняют главу, стрелки — страницу."
            ),
            "qs_h2": "Фиксированный счёт и сборка",
            "qs_b2": (
                "В коробке 9 порций икры одного вида, оплодотворённой или нет. В ведре 9 цветоягод, в кучке 6 рыбных отходов.\n"
                "\n"
                "Упаковки с мясом, филе и подобным считают занятые клетки. При «Выдаче полных упаковок» нужно 90% заполнения.\n"
                "\n"
                "Упаковка вмещает 24 винта, провода или печатных материала либо 12 электронных деталей, деталей оружия, металлолома, металлической руды, хлама или слитков."
            ),
            "qs_h3": "Расширение, загрузка и сборка",
            "qs_b3": (
                "В обычном режиме перетащите на машину по отдельности нить для 3D-печати и слиток очень высокой чистоты или выше. Каждая пара добавляет ряд с обеих сторон, до 5 рядов. Для упаковки используйте «Загрузку».\n"
                "\n"
                "Таблетки и тест-полоски можно класть в таре; пустая исчезнет. Три вида упаковок: возвращающие исходники (напр., бумага, таблетки), неразборные (напр., Большой фильтр, Свёрток коттоновой ткани) и распаковываемые без возврата (Проф. химические припасы дают большие бутылки)."
            ),
            "st_intro": "Esc → Настройки → Ремесленная мастерская. Некоторые настройки требуют перезапуска.",
            "st_op_h": "Управление",
            "st_1": "· Двойной щелчок по упаковке (по умолчанию: Открыть)",
            "st_1b": (
                "По умолчанию двойной щелчок открывает упаковку, чтобы доставать и добавлять предметы. «Активировать» достаёт один, «Разгрузить» — все.\n"
                "При «Распаковать» двойной щелчок достаёт всё. Что не поместилось, остаётся внутри."
            ),
            "st_2": "· Удалять пустые упаковки (Вкл.)",
            "st_2b": "Отключите, чтобы пустые упаковки оставались после изъятия или расхода последнего предмета.",
            "st_opt_h": "Отображение и оптимизация",
            "st_3": "· Значок количества на упаковке (Вкл.)",
            "st_3b": "Показывает количество справа внизу: упаковки с сеткой от 90% — оранжевые, полные — зелёные. Неполные верните в «Выход» упаковочной машины или перетащите на них подходящие предметы.",
            "st_4": "· Кэш оценки контейнеров (Выкл. · Опт.)",
            "st_4b": "Кэширует стоимость при наведении на упаковки, холодильники и контейнеры, убирая подвисания.",
            "st_5": "· Оценка по запросу (Выкл. · Опт.)",
            "st_5b": "Более сильная оптимизация. Удерживайте левый Alt при наведении для показа цены; торг работает как обычно.\nПриоритетнее опции выше.",
            "hc_1": (
                "Выкл. по умолчанию. В главном меню действует при загрузке; в игре нужен перезапуск.\n\n"
                "Обычно: цена 150, сетки 18×10. Хардкор: цена 550, старт с 6×6 с обеих сторон.\n\n"
                "· Питание: вставьте батарею или источник тока (вкл. Преобразователь тока) слева от «Упаковать»; 2 ед./упак.\n"
                "· Расширение: перетащите Слиток металла на машину (8 раз до 18×10; на 4 и 8 шаге +2 строки, иначе +2 столбца)."
            ),
            "hc_warn": "Перед переключением: опустошите загрузку, выход, слот питания и справочника всех упаковочных машин и сохранитесь.",
            "ot_h1": "Сразу после «Применить»",
            "ot_b1": (
                "· Рецепты упаковок упаковщика химической продукции (Вкл.)\n"
                "Добавляет кнопку «Мастерская» рядом с «Запуск» для фасовки таблеток, порошков и шприцов.\n"
                "Отключение ставит выбранный рецепт на паузу."
            ),
            "ot_h2": "До загрузки (выкл.; в игре перезапуск)",
            "ot_b2": (
                "· Класс «Абсолютная чистота»: Препараты и кофе чистотой 100% получают Абсолютную чистоту (+250% цены, Роскошь).\n"
                "\n"
                "· Производство зианида и контрацептивов: Включает обе цепочки и рецепты. Уберите связанные предметы и жидкости до отключения.\n"
                "\n"
                "· Ёмкости с несколькими фильтрами: +2 слота фильтров для Канистры воды, +3 для Резервуара. Выньте фильтры до отключения.\n"
                "\n"
                "· Расширение бака СЗЦ (RAS): Расширьте бак до 50 л металлоломом или слитками. Объём сохраняется после отключения."
            ),
            "mix_raw_meat": "Любое сырое мясо",
            "mix_large_fish_fillet": "Рыбное филе",
            "mix_eel_fillet": "Филе угря",
            "mix_nutrifruit": "Нутрифрукты",
            "mix_fillerweed": "Набей-трава",
            "mix_kotton_fiber": "Волокна коттона",
            "mix_meal_cap": "Съедобные грибы",
            "mix_dream_cap": "Несъедобные сонники",
            "mix_feces_medium": "Навоз животных",
            "mix_blank_keycard": "Любые ключ-карты",
            "mix_mag_10mm": "Любой магазин",
            "mix_rds": "Планка и подствольные",
            "mix_stock": "Приклады и стволы",
            "mix_internal_springs": "Особые детали",
            "toc_intro": (
                "Нажмите категорию ниже для быстрого перехода или листайте стрелками.\n"
                "Синим указано число предметов, красным — число ячеек. Предметы у скобки можно упаковать вместе или по отдельности."
            ),
            "toc_lbl_sec_original": "1. Новые предметы",
            "toc_lbl_sec_vanilla": "2. Рецепты базовой игры",
            "toc_lbl_sec_food": "3. Еда (17)",
            "toc_lbl_sec_drinks": "4. Напитки (15)",
            "toc_lbl_sec_produce": "5. Урожай (8)",
            "toc_lbl_sec_farming": "6. Выращивание и брожение (12)",
            "toc_lbl_sec_household": "7. Хозтовары (16)",
            "toc_lbl_sec_water": "8. Очистка воды (6)",
            "toc_lbl_sec_medical": "9. Медицина (24)",
            "toc_lbl_sec_industrial": "10. Промматериалы (19)",
            "toc_lbl_sec_weapons": "11. Оружие и боеприпасы (38)",
            "orig_txt": (
                "· Упаковочная машина: у доктора Джексона, см. «Быстрый старт».\n"
                "· Кофе: ёмкость с водой и кофеином — в упаковщик химической продукции, кофе — в «Рецепте мастерской». Без примесей на чашку нужно 125 мл воды и 75 мл кофеина. Другие жидкости снижают чистоту.\n"
                "· Неразборные составные предметы: наследуют жидкости, вкус, подозрение, контрабанду и калории, если всё сырьё — еда; общая прочность пересчитывается (×1,5 фильтры/ткань, ×8/7 гидротростник, +15% HydraTech).\n"
                "· Проф. химические припасы: раскрываются в большие бутылки без возврата исходников (наследуют подозрение).\n"
                "· Чип извлечения шлака (производство зианида и контрацептивов): у Джексона после закрытия; в горне металлическая руда даёт и шлак."
            ),
            "van_note": "Требует «Производство зианида и контрацептивов». При открытии лавки записки появятся на прилавке (схема далее).",
            "van_h1": "Таблетки зианида",
            "van_b1": (
                "1. Установите чип извлечения шлака в горн и переплавьте металлическую руду в жёлтокристаллический шлак.\n"
                "2. Измельчите шлак, добавьте кислоту в объёме порошка и экстрагируйте при 85–95°C.\n"
                "3. Остудите до 45–55°C. После нейтрализации объём щёлочи должен равняться объёму экстракта.\n"
                "4. Отфильтруйте коттоновой тканью, высушите в испарителе, спрессуйте в упаковщике (0,6 мл/шт.)."
            ),
            "van_h2": "Противозачаточные таблетки",
            "van_b2": (
                "1. Измельчите дрожжи (2 мл) или супер-дрожжи (4 мл); подготовьте растительную массу (съедобник).\n"
                "2. Смешайте растительную массу и дрожжевой компонент ~8:1; брожение при 28–40°C.\n"
                "3. Нагрейте ту же ёмкость до 45–55°C для превращения в контрацептив.\n"
                "4. Отфильтруйте обычным фильтром для воды, высушите в испарителе, спрессуйте (0,1 мл/шт.)."
            ),
        },
    },
    "es": {
        "book_title": "Guía del Taller Artesanal",
        "item_desc": "Explica la empaquetadora, las opciones del taller y el catálogo ilustrado de recetas.",
        "header": "Manual del Taller",
        "tab_hint": "Cambiar aquí",
        "tab_quickstart": "Inicio",
        "tab_settings": "Opciones",
        "tab_catalog": "Catálogo",
        "page_titles": [
            "Inicio rápido",
            "Inicio rápido",
            "Modos de empaquetado",
            "Modos de empaquetado",
            "Modo hardcore",
            "Otras funciones",
            "Índice",
            "1. Objetos originales",
            "2. Recetas base",
            "2. Recetas · Esquema",
            "3. Comida (1/4)",
            "3. Comida (2/4)",
            "3. Comida (3/4)",
            "3. Comida (4/4)",
            "4. Bebidas (1/3)",
            "4. Bebidas (2/3)",
            "4. Bebidas (3/3)",
            "5. Cosechas (1/2)",
            "5. Cosechas (2/2)",
            "6. Cultivo y fermentación (1/3)",
            "6. Cultivo y fermentación (2/3)",
            "6. Cultivo y fermentación (3/3)",
            "7. Hogar (1/4)",
            "7. Hogar (2/4)",
            "7. Hogar (3/4)",
            "7. Hogar (4/4)",
            "8. Agua (1/2)",
            "8. Agua (2/2)",
            "9. Medicina (1/5)",
            "9. Medicina (2/5)",
            "9. Medicina (3/5)",
            "9. Medicina (4/5)",
            "9. Medicina (5/5)",
            "10. Industria (1/4)",
            "10. Industria (2/4)",
            "10. Industria (3/4)",
            "10. Industria (4/4)",
            "11. Armas y munición (1/8)",
            "11. Armas y munición (2/8)",
            "11. Armas y munición (3/8)",
            "11. Armas y munición (4/8)",
            "11. Armas y munición (5/8)",
            "11. Armas y munición (6/8)",
            "11. Armas y munición (7/8)",
            "11. Armas y munición (8/8)",
        ],
        "elements": {
            "qs_h1": "Cómo conseguirla y usarla",
            "qs_b1": (
                "El Dr. Jackson trae la empaquetadora en su primera visita. Si no, cómprala en su tienda después de cerrar.\n"
                "\n"
                "Pon artículos en Entrada, pulsa Empaquetar y recógelos en Salida. Sin «Salida de paquetes llenos», basta un artículo si el paquete admite reposición.\n"
                "\n"
                "Vende los paquetes, ábrelos o arrástralos a un destino compatible. La Mezcladora, la Fragua, la Impresora 3D y otras aceptan paquetes de materiales. Usa las pestañas para cambiar de capítulo y las flechas para pasar página."
            ),
            "qs_h2": "Cantidad fija y mezcla",
            "qs_b2": (
                "Cada caja lleva 9 huevas de una especie, fecundadas o no. Un cubo lleva 9 bayaúvas y un montón, 6 restos de pescado.\n"
                "\n"
                "Los paquetes de carne, filetes y similares cuentan celdas ocupadas. Con «Salida de paquetes llenos» requieren el 90 %.\n"
                "\n"
                "Un paquete admite 24 tornillos, cables o consumibles de impresión, o 12 componentes electrónicos, piezas de armas, ferralla, mineral, chatarra o lingotes."
            ),
            "qs_h3": "Ampliación, entrada y combinación",
            "qs_b3": (
                "En modo normal, arrastra a la máquina por separado un filamento 3D y un lingote de pureza muy alta o superior. Cada par añade una fila a ambos lados, hasta 5. Para empaquetar, usa Entrada.\n"
                "\n"
                "Carga pastillas y tiras de prueba con su envase; los vacíos desaparecen. Tres tipos de paquetes: restaurables (p. ej., papel, píldoras), no desmontables (p. ej., Filtro grande, Fardo de tela de alkotón) y desempaquetables sin restaurar (Suministros químicos pro dan botellas grandes)."
            ),
            "st_intro": "Esc → Opciones → Taller Artesanal. Pulsa Aplicar; algunas requieren reiniciar.",
            "st_op_h": "Controles",
            "st_1": "· Doble clic en un paquete (por defecto: Abrirlo)",
            "st_1b": (
                "Por defecto, el doble clic abre un paquete para sacar o añadir artículos. Activar saca uno, Descargar todos.\n"
                "Con «Desempaquetarlo», el doble clic lo saca todo. Lo que no cabe se queda dentro; haz hueco para sacar el resto."
            ),
            "st_2": "· Descartar paquetes vacíos (Sí)",
            "st_2b": "Desactiva esta opción para conservar los paquetes vacíos al retirar o usar el último artículo.",
            "st_opt_h": "Visualización y rendimiento",
            "st_3": "· Insignia de cantidad en paquetes (Sí)",
            "st_3b": "Muestra la cantidad abajo a la derecha: naranja al 90 % en paquetes de cuadrícula y verde al llenarse. Devuelve los parciales a la Salida de la empaquetadora o suelta sobre ellos artículos de su receta.",
            "st_4": "· Caché de valor en contenedores (No · Rend.)",
            "st_4b": "Guarda en caché el valor al pasar el cursor sobre paquetes, neveras y contenedores para reducir tirones.",
            "st_5": "· Valoración bajo demanda (No · Rend.)",
            "st_5b": "Optimización mayor. Mantén Alt izq. al señalar para ver el valor estimado; el regateo no cambia.\nPrevalece sobre la opción anterior.",
            "hc_1": (
                "Desactivado por defecto. Menú principal: al cargar; en partida: requiere reiniciar.\n\n"
                "Estándar: 150, cuadrículas 18×10. Hardcore: 550, empieza en 6×6 por lado.\n\n"
                "· Energía: inserta una batería o fuente (incluido Convertidor de corriente) a la izq. de Empaquetar; 2 energía/paq.\n"
                "· Mejoras: arrastra Lingotes de metal a la máquina (8 veces hasta 18×10; pasos 4 y 8 +2 filas, resto +2 columnas)."
            ),
            "hc_warn": "Antes de cambiar: vacía Entrada, Salida, energía y manual de cada empaquetadora y guarda la partida.",
            "ot_h1": "Inmediato (al pulsar Aplicar)",
            "ot_b1": (
                "· Recetas de paquetes de estación de acabado (Sí)\n"
                "Añade el botón Taller junto a Producir para fabricar lotes de píldoras, polvo e inyectores.\n"
                "Desactivarlo pausa el lote sin perder tu selección."
            ),
            "ot_h2": "Antes de cargar (No; reiniciar en partida)",
            "ot_b2": (
                "· Grado «Pureza absoluta»: Medicamentos y café al 100 % obtienen Pureza absoluta (+250 % valor, Lujo).\n"
                "\n"
                "· Fabricación de zianirina y anticonceptivos: Activa ambas cadenas y notas. Limpia objetos y líquidos antes de desactivar.\n"
                "\n"
                "· Recipientes de agua multifiltro: +2 ranuras a la Jarra de agua y +3 al Depósito de agua. Retira filtros antes de desactivar.\n"
                "\n"
                "· Ampliación del depósito SAR: Amplía el depósito SAR hasta 50 L con ferralla o lingotes. La capacidad se conserva."
            ),
            "mix_raw_meat": "Carne cruda",
            "mix_large_fish_fillet": "Filetes de pescado",
            "mix_eel_fillet": "Filetes de anguila",
            "mix_nutrifruit": "Cualquier nutrifruta",
            "mix_fillerweed": "Cualquier borrajilla",
            "mix_kotton_fiber": "Fibra de alkotón",
            "mix_meal_cap": "Amanitas comestibles",
            "mix_dream_cap": "Amanitas oníricas no comestibles",
            "mix_feces_medium": "Estiércol animal",
            "mix_blank_keycard": "Cualquier tarjeta de acceso",
            "mix_mag_10mm": "Cualquier cargador",
            "mix_rds": "Riel y bajo cañón",
            "mix_stock": "Culatas y cañones",
            "mix_internal_springs": "Piezas especiales",
            "toc_intro": (
                "Elige una categoría abajo para saltar a su primera página, o usa las flechas para explorar.\n"
                "El azul indica unidades y la cuadrícula roja, casillas totales. Los objetos agrupados con una llave se pueden envasar juntos o por separado."
            ),
            "toc_lbl_sec_original": "1. Objetos originales",
            "toc_lbl_sec_vanilla": "2. Recetas base",
            "toc_lbl_sec_food": "3. Comida (17)",
            "toc_lbl_sec_drinks": "4. Bebidas (15)",
            "toc_lbl_sec_produce": "5. Cosechas (8)",
            "toc_lbl_sec_farming": "6. Cultivo y fermentación (12)",
            "toc_lbl_sec_household": "7. Hogar (16)",
            "toc_lbl_sec_water": "8. Agua (6)",
            "toc_lbl_sec_medical": "9. Medicina (24)",
            "toc_lbl_sec_industrial": "10. Industria (19)",
            "toc_lbl_sec_weapons": "11. Armas y munición (38)",
            "orig_txt": (
                "· Empaquetadora: la vende el Dr. Jackson; ver Inicio rápido.\n"
                "· Café: recipiente con agua y cafeína en la estación de acabado y Café en la Receta del taller. Sin impurezas, cada taza usa 125 mL de agua y 75 mL de cafeína. Otros líquidos reducen la pureza.\n"
                "· Objetos combinados no desmontables: heredan líquidos, sabor, sospecha, contrabando y calorías si todo es comida; la durabilidad total escala (×1,5 filtros/tela, ×8/7 hidrojuncos, +15 % HydraTech).\n"
                "· Suministros químicos pro: dan botellas grandes sin devolver los originales (heredan sospecha).\n"
                "· Chip de recuperación de escoria (zianirina y anticonceptivos): lo vende Jackson tras cerrar; en la fragua, el mineral da escoria."
            ),
            "van_note": "Requiere «Fabricación de zianirina y anticonceptivos». Al abrir la tienda aparecen notas en el mostrador (esquema siguiente).",
            "van_h1": "Píldoras de zianirina",
            "van_b1": (
                "1. Instala el chip de escoria en la fragua y funde mineral para obtener escoria de cristal amarillo.\n"
                "2. Tritura la escoria, añade el mismo volumen de ácido que de polvo y extrae a 85–95 °C.\n"
                "3. Enfría a 45–55 °C y añade base hasta que, tras neutralizar, quede tanto como extracto.\n"
                "4. Filtra con tela de alkotón, seca en el vaporizador y prensa (0,6 mL/píld.)."
            ),
            "van_h2": "Píldoras anticonceptivas",
            "van_b2": (
                "1. Mezcla levadura (2 mL) o superlevadura (4 mL); prepara líquido con materia vegetal (amanita comestible).\n"
                "2. Mezcla materia vegetal y componente de levadura ~8:1; fermenta a 28–40 °C.\n"
                "3. Calienta el mismo recipiente a 45–55 °C para convertir en anticonceptivo.\n"
                "4. Filtra con filtro de agua estándar, seca en el vaporizador y prensa (0,1 mL/píld.)."
            ),
        },
    },
}
