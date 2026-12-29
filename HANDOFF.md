# 匠作工坊 · 交接

2026-12-19 · #48 兼容性改动已合入。#47 将密封包读取失败和空包提示分开，补充手册中首件出包与咖啡用量的适用条件。取放、存档、出货和配方规则不变。九语生成与离线检查不能代替[实机回归](回归用例.md)。

2026-12-19 · [#50 清单](物品风味文本清单.md)与[九语维护流程](项目入口.md#风味文本)已接入开发检查。沿用已有翻译源表，未变更游戏代码。合并后在 #50 顶部补主线清单链接。

2026-12-18 · **0.2.14 已准备，未上传 Steam**。第十二批、海明威扩容、四规格鲜肉和九语图鉴见[更新日志](更新日志.txt)及[回归用例](回归用例.md)。正式 Build 27316719 离线检查通过，实机和 F8 待验。

2026-12-16 · **0.2.13 已准备，未上传 Steam**。[候选包](../publish/ArtisanWorkshop/prepared/0.2.13/)对应工作区 3c2154e、原版 Build 27316719、候选尾号 36D5AF92A73249AF。发布输入干净，218 个运行文件、ZIP、离线权限、原版锚点均通过。先备份存档，用同一候选完成[实机记录](../publish/ArtisanWorkshop/prepared/0.2.13/acceptance.md)及 F8 扫描，上传前按[发布流程](../tools/workshop/README.md)复核。

2026-12-16 · 同步 ArtisanWorkshop main 从 1f5b120 到 99c98b1 的 8 个源码文件。按 packaging.tsv 的 wine_bottle 行从贴图目录导入 8 张 64×80 图，普通包与密封包沿用 ModEntry.SetInventorySprite 计算 4×5 外形，仍为 12 瓶，内部 6×8。化学制剂机联装奥克莫吸优先竖放，见[维护清单](机器投料维护清单.md#化学制剂机出料)。[本地测试构建](dist/wine-chem/ArtisanWorkshop/)通过发布输入、原版锚点、图片一致性和离线矩形排布检查，未实机，未更新发布候选。

2026-12-15 · **0.2.12 已准备，未上传**。[候选目录](../publish/ArtisanWorkshop/prepared/0.2.12/)对应源码 73daefc，原版 Build 27316719，候选尾号 8236AFCF6684CD53。发布输入无未提交改动，218 个运行文件、ZIP、离线权限、原版锚点和程序集引用已通过。巴葡已接入九语发布包，369 键从 ZIP 读回一致，手册沿用英文版式。旧外翻稿仅作来源，后续改 [ptbr.json](tools/ptbr.json)。先备份存档，按[候选验收单](../publish/ArtisanWorkshop/prepared/0.2.12/acceptance.md)实测并记录 F8，重点看旧包转换、窗口与部分卸载、第十一批、自净设备、共装估价和语言切换。下方记录按时间保留。

2026-12-15 · 「自酿酒盒／渍酿酒盒」的七种外语仿品名改用近音、押韵或双关，正品名与中文不变。维护 [包名表](tools/build_translations.py) 的 `wine_2_pack` 和 `wine_counterfeit_pack` 时成对核对，英语回退同步到 [配方表](resources/packaging.tsv)。巴葡建议 caseiro／quaseiro，已写入外翻说明。待实机核对普通包、密封包和旧档切换语言后的名称，外语笑点待母语玩家反馈。

2026-12-15 · [混装图鉴](项目入口.md#图鉴特殊位置维护清单)采用手绘括号、箭头上方系列提示、左蓝件数与右红总格数。八语 40 页，纸书 105 键。仅更新展示和生成工具。[实机复核](回归用例.md#混装图鉴)待做。巴葡未随包，外翻材料在工作区 `out/artisan-guide-ptbr/`，包含 354 条待译和 15 条图鉴巴葡初稿。

2026-12-15 · [第十一批](项目入口.md#第十一批包装与独立物品)已接入，含 26 张图、16 个新增启用配方和三种大瓶。独立构建及原版入口离线检查通过。大型滤水器新件 2×3，旧件保留存档形状。一体化自净过滤设备独立 3×4。未发布，[实机待办](回归用例.md#第十一批)。

2026-12-15 · 已同步 ArtisanWorkshop [main 的 bde1a08](https://github.com/pasicou/ArtisanWorkshop/commit/bde1a08)，含 #7 至 #11。保留本地文档、指南脚本和贴图工作。独立目录构建通过，未更新发布候选。[#10 内容物价值显示为 0](项目入口.md#密封包内容物价值显示为-0) 已归档，待共装实测。

2026-12-13 · [协作与后续方向](../docs/工作记录/2026-12-13-匠作工坊协作与废料客更新.md)。本次最后核对时 GitHub #4、#5 已合入 main，#7 转正式，目标仍为窗口分支。接续先复查远端。以统一窗口为优先验证方向，常规容量和指定数量取用先验，再议超大包压力测试。滑条、缓存上限、分版 DLL 均未定案。原版六种压缩品每件上限 20，工坊配方另计。下一步见[待办](当前待办.md)。

2026-12-13 · 本地开发版已合入 ArtisanWorkshop 的 feat/sealed-pack-window（e1c210d → 6b10b58），保留第十批配方及满度角标。新版窗口取代旧规格选择面板，支持密封的配方默认密封。构建通过，见[回归清单](回归用例.md#第十批包装与角标)。下方 0.2.11 发布候选为同步前版本，未重新打包。

2026-12-13 · 0.2.11 优先处理密封包柜台卡顿，沿用本地 950ee5f 的收购路径。暂不调整第三方分组、临时物品复用和定价。已接入第十批 14 种包装、「倍增期」新图与 B 组满度角标。见[交易风险](回归用例.md#密封包收购)、[第十批](回归用例.md#第十批包装与角标)、[特殊位置记录](项目入口.md#图鉴特殊位置维护清单)、[待办](当前待办.md)。[正式准备目录](../publish/ArtisanWorkshop/prepared/0.2.11)的 candidate.json 标识本次构建，实机和 F8 记录在同目录 acceptance.md。尚未上传。下方旧版及试验记录仅作对照。

2026-12-12 独立试验，未替换发布候选。[密封包交易预览 ZIP](../out/artisan-record-preview-20261212/ArtisanWorkshop-0.2.10-preview-27316719.zip) 沿用工作树 0.2.10（含既有第九批改动），Build 27316719 构建、输入、原版锚点、引用、离线权限 1791 个方法体、ZIP 177 文件逐项核验通过。DLL SHA-256 前缀 CA44569309640C93。两版实机及 F8 待验，见[维护清单](回归用例.md#交易面板预览试验维护清单2026-12-12)。

更新于 2026-12-13。工作目录：`.`。导航：[项目入口](项目入口.md)（打包机/暗灯窃贼/商品表/构建） · [当前待办](当前待办.md)。

## 历史发布与开发

- 0.2.10 上传候选 `ArtisanWorkshop-0.2.10-26525552-6B1B41E360B49B8F` 接入第九批的 8 种新包装，另 5 张图对应既有配方。正式 Build `26525552` 构建通过离线权限、程序集引用、177 个运行文件及 ZIP 核验。上传校验等待两版实机及 F8 结果，open-beta 新工厂和占格待复核。[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.10/ArtisanWorkshop-v0.2.10.zip) · [上传 VDF](../publish/ArtisanWorkshop/prepared/0.2.10/upload-update.vdf) · [同包验收](../publish/ArtisanWorkshop/prepared/0.2.10/acceptance.md) · [检查记录](../publish/ArtisanWorkshop/prepared/0.2.10/release-checks.txt)
- 0.2.9 候选包含密封包交易白名单补齐与两层条件缓存、打包机三项性能优化、打包机 × 原版料斗过夜/实时接力联动、韧棉织物包基因耐久与热量累加，以及杰克逊博士投放打包机诊断。发布使用 [0.2.9 候选目录](../publish/ArtisanWorkshop/prepared/0.2.9)，双版实机、旧档及 F8 结果登记在同目录的验收表。游戏内完整日志保留 0.2.8、0.2.7、0.2.6 与 0.2.5。候选 `ArtisanWorkshop-0.2.9-26525552-3DAB03D288D87769` 由 `f8b5bf6` 加本次发布输入构建，167 个运行文件和 ZIP 已复核，离线权限扫描通过 1721 个方法体。本机订阅版 DLL 已核对与该候选一致，实机与 F8 结果待登记。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.9/ArtisanWorkshop-v0.2.9.zip)、[同包验收](../publish/ArtisanWorkshop/prepared/0.2.9/acceptance.md)、[上传 VDF](../publish/ArtisanWorkshop/prepared/0.2.9/upload-update.vdf)和[检查记录](../publish/ArtisanWorkshop/prepared/0.2.9/release-checks.txt)。
- 0.2.8 候选完成普通包与密封包结算对齐（双版密封包许可证加价、0.46D 受限加价及清理垫片、普通包 1.0.1 留证单次取整与外层容器继承、嵌套工坊包 5% 柜台溢价与留证同步、买进赃物加权交易声望、售后化学追踪按价值分摊）。发布使用 [0.2.8 候选目录](../publish/ArtisanWorkshop/prepared/0.2.8)，双版实机、旧档及 F8 结果登记在同目录的验收表。游戏内完整日志保留 0.2.7、0.2.6 与 0.2.5。
- 0.2.7 候选计划包括密封包默认启用、双版估价及搜查相关修正、核心补丁失败回退、打包机五项悬停换行和公告外框适配。发布使用 [0.2.7 候选目录](../publish/ArtisanWorkshop/prepared/0.2.7)，双版实机、旧档及 F8 结果登记在同目录的验收表。游戏内完整日志保留 0.2.6 与 0.2.5。
- Steam 工坊 0.2.6 由 `d9033d5` 构建，同一个 DLL 支持正式版与 open-beta。本机订阅目录的 167 个运行文件已逐一核对 SHA-256，与发布 ZIP 一致。该包使用正式 Build `26525552` 构建，离线权限检查通过。正式版、open-beta Build `27211094` 的同包实机、旧档与 F8 结果仍待登记。[发布 ZIP](../publish/ArtisanWorkshop/prepared-changelog/0.2.6/ArtisanWorkshop-v0.2.6.zip) · [验收表](../publish/ArtisanWorkshop/prepared-changelog/0.2.6/acceptance.md)
- 双版本源码已合入主工作区的 `main`，从该分支续作。包装兼容 API 保留基础查询并加入满度查询，启用和停用各走一次诊断封装。早期[独立 API 测试包](dist/packaging-api-test/ArtisanWorkshop)曾在正式 Build `26525552` 通过离线检查。当前集成版本的[共装验收](当前待办.md#包装兼容-api)待完成。

## 2026-12-10 打包机性能与料斗联动优化

- **韧棉织物包基因耐久与热量累加**：修复 [LargeWaterFilter.cs](src/LargeWaterFilter.cs) 中两处合成损耗：① `ApplyCombinedDurability` 改为按原料实际总耐久做同倍率放大（`totalMax × 9 / 6`，普通 6 件仍为 9000，带「质地紧实」加成的自产织物完整保留上限与 1.5× 奖励，`def = max` 对齐原版定价）；② `ApplyFabricFoodTraits` 改为累加 6 件原料中所有带 `CALORIE_VALUE_TAG` / `FOOD` 织物的总热量（保留「营养丰富」加成，混装普通织物不丢热量，存读档经 `LoadEdibleProduce` 原样保留），「美味」加价特性仍要求 6 件全美味取最低百分比。另已在 [JacksonSale.cs](src/JacksonSale.cs) 补齐上门推销与夜间店打包机投放诊断。待双版实机验收。
- **打包机 × 原版料斗联动**：针对玩家反馈“棉花种植出料口放打包机投料区，因延迟打包导致投料区塞满后余料滞留爆仓”，在 `PackagingMachine.cs` 补齐两段联动：① 过夜在 `onCycleEndLateSlotItemFunc`（窗口 2 后、窗口 3 前）同步打包/补包并按原版 `Order` 升序接力续拉窗口 1–2 进料口（`OnGoingSleepLate` 兜底窗口 3），让窗口 2 灌入的大批原料当晚消化完毕，窗口 3 可立即运走成品包（无模板求解器设 50 ms 上限，超时交次日协程）；② 白天 `PackBatches` 在本轮确实有进度且开启自动打包、有电时，续拉投料区出料口对应的 `OnAdd` 进料口并分帧继续打包。所有转运直接调用原版 `HopperHelper.RunAndRecord`，沿用过滤、保留件数与归属规则；非 `OnAdd` 白天不误吸，单次最多接力 32 轮防死循环。
- **打包机三项性能优化**：① 合并首次打包同种原料的冷启动双采样，`PackagingRecipe.EnsureSampleMetadata` 与 `SealedPacks.GetBaseline` 复用同一次 `DirectoryMaster.Create` 样本（保留收获期遗传护栏）；② `PackSealedBatch` 与 `PackBatch` 保留并复用已检出的成品区 `SlotMarker`（单格 `TryInventorySlot` 核验，失效回退 `TryAcceptAll`），避免在 18×10 成品区搜两遍；③ 批量销毁散件时仅对当前 `machine` 暂缓 `ValidateShapeState`/`ValidateSelect`，循环结束统一刷 1 次（取代 N×2 次整机重扫），并在 `pack complete` 诊断拆出 `createMs`、`destroyMs` 与 `hopperPulls`/`nightWindow`。待 0.46D 与 open-beta 1.0.1 实机验收及 F8 `mod-scan artisan_workshop`。

## 2026-12-10 密封包交易白名单补齐与同帧去重优化

- 排查 0.2.8 实机诊断单帧 `64.562 ms`（`probes=27`）卡顿：定位根因是 `PackagingMachine.ConfigureFilamentUse` 给 `MaterialDirectory.PrinterPlastic` 挂了工坊自身 Postfix 但未在 `SealedBuyerChecks` 放行，导致 `printer_plastic` 被误判为外部补丁踢回完整实例化探针，且旧版 `buyerPreview` 拒绝缓存探针包使其同帧被重复重建 9 遍。现已在 `SealedBuyerChecks.cs` 显式放行 `ConfigureFilamentUse`，并同步补齐 0.2.3/0.2.5 新增的 16 个可密封物品工厂至 `AuditedBuyerFactories`（3 种罗非鱼卵、`fish_scrap`、`wine_berry` 并加入 `UsesBuyerFactoryGenetics`、`common_medical`、6 种弹药、3 种近战武器、`artisan_workshop_yellow_crystal_slag`），恢复顾客收购、卖后留证、识破、毒性误标直判与标签差分压缩。
- 改进 `SealedBuyerChecks.HasExternalPatches` 与 `SealedBuyerPreview` 两层缓存：第一层对 `HasExternalPatches` 按 `Time.frameCount` 缓存，消除单帧内对带补丁方法重复调用 `Harmony.GetPatchInfo` 的 `~21 ms` / `~2 ms` 序列化开销；第二层将 `buyerPreview` 从仅限单次 `RefreshNow()` 升级为按当前到访顾客维护的条件失效缓存（包载荷 `raw`、顾客/到访实例、多样性与许可状态任一变化即失效重算，换客/读档/停用时清表，成交前 `CanSellThisItem` 强制绕过并实时复核）。
- 在 `tools/test_release_inputs.py` 新增 `AuditedBuyerFactories` 覆盖率检查与工坊自补丁放行交叉检查，在 `tools/Test-NativeAnchors.ps1` 新增白名单原版工厂签名校验，并将「新增打包物品标准流程」记入[项目入口](项目入口.md#新增打包物品标准流程)。实机已验证 3D 打印耗材 `probes=0`，现待复测两层缓存下的 `directMs`、`previewHits`、识破 `elapsedMs` 与 F8 `mod-scan artisan_workshop`。

## 2026-12-09 密封包装 Issue 第 1、3 项

- 密封包估价沿用两版各自的外包装议价规则。Beta 对齐液体容器售价、磨损、商店活动和许可证加价，成交留证使用同一套逐件估价。正式搜查声望使用原版基础价值档位，等级按内货与外壳的最高优先级判定。过夜热度按原版标签规则下降，取出和留证读取同一热度。
- 新键 `produce_sealed_packs` 默认开启，玩家的新选择会保存。核心补丁失败时，新产出回退普通包，现有密封包可手动取货。独立保护接入柜台、易货、自动售货及没收。正式 Build `26525552` 离线检查通过。本机用 Build `27211094` 的反编译快照核对 beta。两版实机、旧档、故障注入与 F8 待登记。[预检包](dist/issue-1-3-preflight/ArtisanWorkshop) · [回归](回归用例.md#密封包装-issue-第-13-项)

## 2026-12-09 普通包与密封包结算对齐

- 双版统一启用密封包许可证加价（`restritedMarkUp`），1.0.1 补挂 `RemoveRestrictedFeatureFromChildren` 清账；0.46D 按 `GameItem.RemoveRestrictedFeature` 缺失作严格版本门控，启用 1.0.1 规则垫片（上柜台向普通包内货下发 `restritedMarkUp`，离柜/入库/换客/吊销/读档统一清理，并在换客时顺补 `RemoveContrabandFeature`），消除 0.46D 密封包比普通包便宜及旧档残留差异，升级 1.0.1+ 后自动让位。
- 普通包卖后犯罪/危害留证在 1.0.1 对齐单次取整，并支持外层原版容器内嵌普通包继承外层折扣与议价；整包柜台溢价（+5%）搭 `GetCurrentChildValue` 单趟循环便车识别外层容器内嵌工坊包（零额外遍历）并同步至卖后留证；买进赃物声望改为按内货价值 × 热度倍率加权（同热度 O(1) 快路径）；售后化学追踪改为按内货价值权重分摊 `soldPrice`（单组 O(1) 快路径）。0.46D 议价二次取整、可疑商人/奥丁看外壳违禁等级、自动售货机整包判定与多样性顾客记录按确认保留。原版差异已记入 [G02](../docs/共用机制资料/原版代码不对齐与隐性坑清单.md)。双版实机与 F8 待验。

## 2026-12-09 密封包全部取出

- 密封取货窗在「取出」右侧加「全部取出」。开启「双击拆包」后，双击新旧密封包直接取尽，右键激活仍进取货窗。两路共用原子落位，原版优先找到可叠散件时继续找同一库存的空格。待双版实机。[回归](回归用例.md#密封包装改版)
- 打包机公告已更新八种语言，正文和红字沿用原版更新日志正文组件的字号。每档只自动显示一次，旧 0.2.6 已读状态可迁移，指南格下的「更新日志」可再次打开。中英文详细日志先显示 0.2.6，下接 0.2.5 发布原文。新版上传候选准备到 `publish/ArtisanWorkshop/prepared-changelog/0.2.6`，以目录内验收表登记同包实测。[更新日志](更新日志.txt)
- 公告外框按正文所需高度和 Canvas 可用空间重排。高度不足时只滚动正文，关闭后恢复原版确认框尺寸。正式 Build `26525552` 构建、游戏引用和离线权限检查通过。八语显示、关闭恢复及两版实机待验收。[测试包](dist/packaging-notice-layout/ArtisanWorkshop) · [实机用例](回归用例.md#密封包装改版)

## 2026-12-09 禁止包装投料

- 打包机新增每台独立保存的「禁止包装投料」，沿用原版库存准入阻止包装回投。默认关闭，保留成品区补货。旧档、原版漏斗及共装自动搬运待实机。[回归](回归用例.md#密封包装改版)

## 2026-12-09 包装满度与满包出货

- 共用开发分支接入包装兼容 API，包装装填率统一为 0 到 1，固定件数与按格明细各有独立入口。内货与满度查询均不还原物品。打包机新增单台持久化的「满包出货」。验证旧档开关、固定件数、混装九成和同规格满格。见[包装兼容 API](包装兼容%20API.md)及[回归](回归用例.md#包装兼容-api)。

## 2026-12-09 共用密封交易

- 正式版与 open-beta 共用密封包收购、顾客识破、成交、许可证查询和危险误标优化。删掉正式版程序集指纹和顾客回调的固定编号。特殊顾客使用当前原版回调。垃圾与废金属共用原版平面物品工厂的优化，新密封记录保存内货实际轮廓。耗材卷扩行按原版入口启用。[双版本回归](回归用例.md#正式版与-open-beta-共用一个-dll) · [收购回归](回归用例.md#密封包收购)

## 2026-12-08 正式版与 open-beta 共用 DLL

双版本开发历史从共同基线 `8925191` 开始，第一版耗材卷适配为 `83e1db6`。

- 原版水箱升级检查归属与目标条件。工坊沿用机身使用和原版节材，另按升级阶段、材料类别、纯度、剩余进度判定。机身直接接受原版耗材卷分出的一份散件，整卷只参与目标判定，逐份扣料、节材及末份销毁由原版处理。
- 本轮测试包位于 `./dist/open-beta-shared-dll-test/ArtisanWorkshop`。该测试包对照 beta Build `27211094`，游戏版本 `1.0.1.2`。共用 DLL 按原版方法签名切换悬停入口，打包表包含两版共 280 条固定布局。
- beta 基础专业化学用品拆出四个原有大瓶及硫磺、催化培养物各四个原版小瓶。管制用品拆出两个原有大瓶及四个原版硝石小瓶。三种小瓶的合并大瓶方案等新贴图。按[双版本回归用例](回归用例.md#正式版与-open-beta-共用一个-dll)登记测试和 F8 扫描结果。正式 Build `26525552` 的构建及发布记录见本页顶部。
- 0.2.6 候选 `ArtisanWorkshop-0.2.6-27211094-C3BC16C63C31DEBB` 由 `af11d02` 构建，165 个运行文件和 ZIP 已复核，离线权限扫描通过 1430 个方法体。DLL 与共用 DLL 测试包装内的 DLL 相同。两版实机与 F8 待登记，当时的工坊版本为 0.2.5。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.6/ArtisanWorkshop-v0.2.6.zip)、[同包验收](../publish/ArtisanWorkshop/prepared/0.2.6/acceptance.md)和[检查记录](../publish/ArtisanWorkshop/prepared/0.2.6/release-checks.txt)。
- 包装改版浮窗测试包位于 `./dist/sealed-pack-withdrawal-visual-test/ArtisanWorkshop`。打包机新增「同规格填充」，按格密封包开启时优先补同款同规格的半包，余下散件按规格分别成包，首件即可出货。硬核仅成功出新包时扣 2 电。打印机沿用实际投料列表倒序和芯片的品质规则，设备拖用仅扣实际使用的内件。回收机夜间适配和原版压缩品计数按接口探测。见[当前容量](当前待办.md#普通包与密封包容量定稿)和[包装改版回归](回归用例.md#密封包装改版)。
- 正式版 100-Rev13 的扫描器 v4 在上一包装测试包发现七处指向本版缺失类型的 Harmony 字符串查找，报 `reflection-external` 并拒绝启用。现用游戏的 `ModReflect` 解析 beta 专属入口，离线预检新增当前目标版本的类型检查。正式 Build `26525552` 已重新编译、解析引用、核对原版锚点并通过离线权限检查。需用新包复测两版 F8、原版压缩品和回收机；旧 0.2.6 发布候选仍有耗材卷同类问题，重新准备发布时需重建并验收。
- 正式版实机反馈拖电子元件包时掉帧。密封包拖动只读记录并复用原版设备目标判定。工坊机身按记录直接扣一单位，复用扩容进度及原版巧手规则。原版设备在确认放手后才还原候选并调用原版动作。打印机只在芯片需要纯度时为所选记录提供样品，按份扣记录。beta 回收机按原版循环逐个读取候选，准入按载荷缓存原版配方判断。正式版离线检查通过，拖动帧时、原版设备结果和 beta 回收入口仍待同包实测。
- 密封包取货改用独立两行浮窗。它跟随包装贴图左下角，显示实际规格并让整数滑条、数字框和按钮共享同一份余量。点击窗外、实际起拖、键盘切走界面或来源失效时关闭。正式版普通 `CustomUIBuilder` 滑条预制件缺失，饲料机的原版 `MachinerySlider` 是另一条入口。浮窗沿用原版叠层、焦点和 Esc，滑条及贴图由工坊生成。见[浮窗与换皮](当前待办.md#密封包取货浮窗)、[实机用例](回归用例.md#密封包装改版)。

## 0.2.6 工业容量发布候选

- 打包机公告按当前存档和清单版本记录已读，旧版一次性记录不用于新公告。使用原版双按钮确认框，红字说明 beta 压缩品的背景，左下打开带主要变化和完整条目的滚动日志。[安装 ZIP](../publish/ArtisanWorkshop/prepared-tooltip/0.2.6/ArtisanWorkshop-v0.2.6.zip) · [同包验收](../publish/ArtisanWorkshop/prepared-tooltip/0.2.6/acceptance.md)。中文版散件的可打包悬停行简化为「【可打包】：24 件/包」等。之前的候选留存为对照。

- 普通与密封共用配方件数。金属螺丝、线缆、打印耗材每包 24 件，普通电子元件、枪械零件、废金属、普通矿石、垃圾和金属锭每包 12 件。普通包继续移动实际原件到实体库存，内格保留 6 格宽并分别扩为 6×16 和 6×12。旧包 ID、原版读档还原入口与保存格位的处理沿用。密封包首件成包，旧包可按新上限补装。
- 正式 Build `26525552` 的原版图集已用来生成和校验 290 条固定布局。八语运行手册、工业图鉴和中英工坊介绍已同步当前容量与用法。用独立[安装 ZIP](../publish/ArtisanWorkshop/prepared-capacity/0.2.6/ArtisanWorkshop-v0.2.6.zip)和[同包验收](../publish/ArtisanWorkshop/prepared-capacity/0.2.6/acceptance.md)接续。旧 0.2.6 候选在原目录保留。本机正式版和 open_beta 的同包实机与 F8 待登记。

## 早期版本与测试记录

- 2026-12-08 的一次性包装改版预告见[早期打包机测试包](dist/packaging-change-notice-test/ArtisanWorkshop)。后续按存档及版本显示公告。见[待实机项目](当前待办.md#打包机包装改版提示)。

- **本机订阅已同步到 0.2.5**（2026-12-08，条目 `3844812991`），165 个运行文件与正式候选一致。三种罗非鱼卵分品种每盒 9 件，同种受精与未受精可混装。荧光莓每桶 9 件，鱼类边角料每堆 6 件。五种贴图、八语名称及 32 页图鉴已随包，日语版已从 ZIP 核对。候选 `ArtisanWorkshop-0.2.5-26525552-3104DB5A706E3246` 由 `2c1c377` 构建，ZIP 已校验，离线权限扫描通过 1400 个方法体。实机与 F8 结果待登记。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.5/ArtisanWorkshop-v0.2.5.zip)和[同包验收](../publish/ArtisanWorkshop/prepared/0.2.5/acceptance.md)。

- **空包商品分类候选**（2026-12-08）。普通和密封目录空壳均无商品分类，实际生产恢复分类及原版许可证。普通包保留时可重新装填，旧档确认空壳后清除遗留分类。构建及离线检查通过，实机共装待验。见[独立测试目录](dist/empty-pack-catalog-test/ArtisanWorkshop)和[验收项](当前待办.md#当前测试包实机验收)。

- **0.2.4 工坊更新包已准备**（2026-12-08，条目 `3844812991`）。本机订阅的 0.2.3 与四段反应修订包的 159 个运行文件逐一一致。新版包含化学整包均摊余数、「同规格满包」、两种材料独立累计扩至 18×15，以及硬核前八级的材料进度。候选 `ArtisanWorkshop-0.2.4-26525552-ADE56A88AE8CA6B4` 由 `f20cb11` 构建，159 个运行文件、ZIP 和 VDF 校验通过，离线权限扫描通过 1395 个方法体。游戏内验收、F8 扫描及上传待做。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.4/ArtisanWorkshop-v0.2.4.zip)、[同包验收](../publish/ArtisanWorkshop/prepared/0.2.4/acceptance.md)、[上传 VDF](../publish/ArtisanWorkshop/prepared/0.2.4/upload-update.vdf)与[检查记录](../publish/ArtisanWorkshop/prepared/0.2.4/release-checks.txt)。

- **0.2.3 四段反应修订包已准备**（2026-12-07，条目 `3844812991`）。黄晶和避孕药四段按可反应余量的 40% 计速，转换按整份结算以避免逐秒舍入损耗。候选 `ArtisanWorkshop-0.2.3-26525552-EB72F0FE6F95CA35` 核对了 159 个运行文件和 ZIP，离线权限检查通过 1356 个方法体。游戏内验收与 F8 扫描待做。[安装 ZIP](../publish/ArtisanWorkshop/prepared-reaction-rates/0.2.3/ArtisanWorkshop-v0.2.3.zip) · [同包验收](../publish/ArtisanWorkshop/prepared-reaction-rates/0.2.3/acceptance.md) · [上传 VDF](../publish/ArtisanWorkshop/prepared-reaction-rates/0.2.3/upload-update.vdf) · [检查记录](../publish/ArtisanWorkshop/prepared-reaction-rates/0.2.3/release-checks.txt)

- **0.2.2 权限修正版候选**（2026-12-06，条目 `3844812991`）。初版候选用动态类型查找读取指定弹药口径，原版扫描会报 `reflection-external`。修正版复用原版口径回调和已有快照，离线预检用旧候选复现命中。实机以[修正版 ZIP](../publish/ArtisanWorkshop/prepared/0.2.2/ArtisanWorkshop-v0.2.2.zip)完成[同包验收](../publish/ArtisanWorkshop/prepared/0.2.2/acceptance.md)和 F8 扫描。[检查记录](../publish/ArtisanWorkshop/prepared/0.2.2/release-checks.txt) · [上传前校验](../tools/workshop/README.md#匠作工坊候选验收)

- **密封包危险误标与专用顾客候选**（2026-12-06）。已核对的化学品直接用密封成分判断危险误标，四个原版武器与弹药偏好读取密封标签和分类。同一次收购共用已算过的水质及空瓶判断。Build 26525552 构建、原版回调和离线扫描通过，实机待验。见[独立测试目录](dist/sealed-special-trade-test/ArtisanWorkshop)、[收购样本](回归用例.md#密封包收购)及[误标样本](回归用例.md#密封包危险误标)。

- **密封包成交与许可证候选**（2026-12-06）。已核对的平面内货按密封记录执行卖后结算，买家和成交共用当前许可证状态，授予及撤销同步 v2 原始标签。原版 Build 26525552 构建和离线扫描通过，游戏内对照待验。见[独立测试目录](dist/sealed-sale-permit-test/ArtisanWorkshop)及[回归样本](回归用例.md#密封包成交与许可证)。

- **密封化学品与水质柜台候选**（2026-12-06）。已核对的原版顾客从密封数据判断收购和识破，v2 的无动作特征可直接更新。沿用同一密封记录整组揭示的行为，差异及样本见[密封包识破](回归用例.md#密封包识破)。[独立测试目录](dist/sealed-purity-trade-test/ArtisanWorkshop)已编译并通过离线扫描，实机和 F8 待验。

- **密封包收购刷新候选**（2026-12-06）。见[独立测试目录](dist/sealed-buyer-refresh-test/ArtisanWorkshop)及[收购和缓存用例](回归用例.md#密封包收购)。对已核对的原版规则直接读密封内货，交易面板每次同步刷新按包去重，成交前重新判断。性能及交易对照待实机。

- **0.2.1 工坊更新候选**（2026-12-06，条目 `3844812991`）。用[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.1/ArtisanWorkshop-v0.2.1.zip)复测密封包柜台性能和旧包读取、v2 存档往返、子库存及合并边界，在[同包验收](../publish/ArtisanWorkshop/prepared/0.2.1/acceptance.md)记录实机和 F8 扫描结果。[检查记录](../publish/ArtisanWorkshop/prepared/0.2.1/release-checks.txt) · [上传前校验](../tools/workshop/README.md#匠作工坊候选验收)

- **密封载荷 v2 候选**（2026-12-06）。新增标签删除、完整鉴定条件、子库存恢复、独立件数及浮点合并规则，保留旧载荷读取。候选使用 0.2.0 清单，见[测试目录](dist/sealed-state-v2-test/ArtisanWorkshop)及[存档回归](回归用例.md#密封存档协议)。该候选的原版游戏内验证待做。后续第三方专属兼容按[独立补丁发布约定](项目入口.md#联动与问题反馈)处理。

- **密封包收购候选**（2026-12-06）。扩展到内置配方可密封的 76 种内货，复用原版顾客判断，跳过临时实物的渲染和销毁。原版 Build 26525552 的工厂映射与离线权限已核对，成交对照和耗时待实机。见[独立候选](dist/sealed-buyer-all-materials-test/ArtisanWorkshop)及[对照用例](回归用例.md#密封包收购)。

- **0.2.0 工坊更新候选**（条目 `3844812991`）。从[正式安装 ZIP](../publish/ArtisanWorkshop/prepared/0.2.0/ArtisanWorkshop-v0.2.0.zip)实测，在[同包验收记录](../publish/ArtisanWorkshop/prepared/0.2.0/acceptance.md)填写结果。游戏内 `mod-scan`、存档及联装实测待做。已知 Malo 料斗优化仍可能阻止熔炉整包投料。见[检查记录](../publish/ArtisanWorkshop/prepared/0.2.0/release-checks.txt)和[上传前校验](../tools/workshop/README.md#匠作工坊候选验收)。

- **存档、补丁和性能回归。** 出包时检查 0.1.15 旧箱格位、九个原版补丁目标和扩容库存恢复顺序。密封载荷编码移入独立源码文件，保留现行字段与版本。使用[本轮验收候选](../out/artisan-workshop-regression-candidate/0.1.31/acceptance.md)登记[固定旧档和轻重性能样本](回归用例.md)，游戏内验收待做。

- **发布验收流程试跑，0.1.31。** [当前验收试跑包](../out/artisan-workshop-release-candidate/0.1.31/ArtisanWorkshop-v0.1.31.zip)对应游戏 Build `26525552`。[本包验收记录](../out/artisan-workshop-release-candidate/0.1.31/acceptance.md)标明源码提交和包哈希。实机及 F8 扫描待验，正式出包时沿用[候选验收流程](../tools/workshop/README.md#匠作工坊候选验收)。

- **包装兼容隔离与按需过夜诊断候选**（2026-12-05）。包装兼容补丁按功能独立安装和回滚，搅拌玩法与诊断各用独立归属。报告单列顾客收购适配状态，玩家可预约记录下一夜库存。见[独立候选](dist/patch-diagnostics-isolation-test/ArtisanWorkshop)、[机制说明](项目入口.md#联动与问题反馈)和[实机验收](当前待办.md#patch-diagnostics-isolation)。

- **工坊生命周期故障隔离候选**（2026-12-05）。各自记录启用补丁、设置与物品工厂、数据表、新档、读档及停用清理中的异常。构建、补丁归属和离线权限检查通过，实机与游戏内 `mod-scan` 待验。已知 Malo 熔炉冲突可用于复测独立功能是否继续。见[候选](dist/lifecycle-isolation-test/ArtisanWorkshop)、[原版边界](项目入口.md#联动与问题反馈)和[实机验收](当前待办.md#lifecycle-isolation)。

- **读档统计。** 本候选已移除自动生成 `LoadSummary` 的全库存遍历和专用计时。原版继续按存档解码物品，工坊仍按各功能需要读取包装内容。

- **卡特尔收货与改装走私柜候选**（2026-12-05）。每周收货按柜台梦尘包的实际瓶数和纯度走原版结算。过夜清理沿用改装走私柜保护，并穿过工坊包装。已核对原版补丁目标，构建及离线权限检查通过。见[独立候选](dist/cartel-trash-protection-test/ArtisanWorkshop)、[项目说明](项目入口.md#卡特尔每周收货)和[实机验收](当前待办.md#cartel-and-smuggler-regression)。

- **杰克逊博士首台打包机候选**（2026-12-05）。每次生成常规或特殊库存时，首次购买前优先摆一台，成交后按存档恢复 25% 补货。构建及离线权限检查通过，游戏内 `mod-scan` 和共装待验。《更好的商人》2.0.6 的水商空包已定位到普通包目录分类和按 ID 进货机制。见[测试包](dist/jackson-first-purchase-test/ArtisanWorkshop)、[验收项](当前待办.md#当前测试包实机验收)和[水商读码记录](项目入口.md#联动与问题反馈)。

- **0.1.31 工坊更新已准备**（2026-12-05，条目 `3844812991`）。包含新取得的普通和超级酵母补标、联装免疫宁共用的密封特征还原修复，以及工坊库存的过夜差异诊断。ZIP 与 143 个运行文件核对一致，发布 DLL 与作者实测的过夜诊断候选 SHA-256 相同。作者实测四批酵母零损耗合计增加 60 mL，过夜未复现失效。离线权限扫描通过 1081 个方法体，游戏内 `mod-scan` 与旧免疫宁联装复验暂无结果。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.31/ArtisanWorkshop-v0.1.31.zip)、[上传 VDF](../publish/ArtisanWorkshop/prepared/0.1.31/upload-update.vdf)和[检查记录](../publish/ArtisanWorkshop/prepared/0.1.31/release-checks.txt)。

- **12-05 工坊过夜库存诊断候选**（`f3e363f`）。扩展到全部工坊产品、带工坊标记的原版物品与相关机器库存。记录最近一夜各阶段差异并单列报告打开时的状态变化，保留酵母两套标签。候选为 `out/workshop-night-inventory-diagnostics/ArtisanWorkshop`，包含前两项修复，构建和离线权限扫描通过，待[实机对照](当前待办.md#2026-12-05-steam-补报)。

- **12-05 酵母过夜诊断候选**（`6847815`）。在原版过夜开始、夜间服务前后、过夜结束四个钩子采样。用物品 ID、会话对象编号、基础标签及实际生效标签区分被替换、被改写和搅拌入口跳过。报告保留最近一次过夜。候选为 `out/workshop-yeast-overnight-review/ArtisanWorkshop`，包含酵母补标和密封还原修复，离线权限扫描通过，待[玩家按原操作对照](当前待办.md#2026-12-05-steam-补报)。

- **12-05 酵母与密封还原修复候选**（`9987c5a`）。两种酵母工厂补标时使用已知工厂身份，适配原版随后赋 ID 的顺序。密封快照还原沿用原版读档的无动作挂载，真实鉴定时执行条件动作并回写内货。离线构建、程序集路径核对和权限扫描通过。候选为 `out/workshop-yeast-sealed-fix/ArtisanWorkshop`，保留 0.1.30 清单，待[实机对照](当前待办.md#2026-12-05-steam-补报)。

- **0.1.30 已上传工坊**（作者 2026-12-05 确认，条目 `3844812991`）。包含韧绵织物大滤材的原版耐久估价与可食用继承、普通包与密封包共用内货查询、密封包商人检查耗时记录。共享出包脚本生成 143 个运行文件，ZIP 与运行目录逐文件 SHA-256 一致，离线权限扫描通过 1050 个方法体，`<Capabilities />` 为空。游戏内 `mod-scan` 与实机结果尚未记录。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.30/ArtisanWorkshop-v0.1.30.zip)和[完整检查](../publish/ArtisanWorkshop/prepared/0.1.30/release-checks.txt)。

- **2026-12-05 Steam 新反馈已归档**。优先复现含已鉴定过期针剂的免疫宁联装无法拆包，以及酵母过夜后的搅拌失败。酵母附件来自 0.1.29，记录了四次未进入混合调用的手动启动。同批另有顾客需求高亮共装时大包装卡顿、至纯与工坊制作同时异常及剩余数不显示等报告。见本地《反馈汇总》和[复现待办](当前待办.md#2026-12-05-steam-补报)。

- **12-05 静态排查**。已用本机原版 DLL 核对密封特征的提前揭示故障，涉及拆包和共用的交易探测。酵母定位到可搅拌标签缺失，高亮 1.3.16 的收购判定路径已查。实机复现需先核对本地 0.1.25 与订阅 0.1.30 的加载优先级。详细证据已补进本地《反馈汇总》。

- **0.1.29 工坊更新已准备**（2026-12-04，条目 `3844812991`）。汇入前五个反馈候选及至纯咖啡修复。打包脚本核对了 143 个运行文件和 ZIP，离线权限扫描通过 1035 个方法体。实机、游戏内 `mod-scan` 和上传待执行。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.29/ArtisanWorkshop-v0.1.29.zip)、[上传 VDF](../publish/ArtisanWorkshop/prepared/0.1.29/upload-update.vdf)、[完整检查](../publish/ArtisanWorkshop/prepared/0.1.29/release-checks.txt)和[反馈归档](archive/2026-12-04-反馈接续.md)。

- **固定件数预排与嵌套密封估价候选**（2026-12-04）。固定件数从首箱查离线模板，含试纸、净水药片和原版营养果种子包。原版统计外层容器内货时补齐嵌套密封估价，丢包诊断单列机器投料格。见[项目入口](项目入口.md#固定件数预排与嵌套密封估价)及[独立候选](dist/packing-templates-valuation-test/ArtisanWorkshop)。

- **包装分类、柜台报价与大瓶配方候选**（2026-12-04）。包装悬停可区分共有分类和「部分：」，柜台 5% 溢价默认关闭，大瓶灌装复用原版小瓶工厂。打包机硬核模式继续用一个开关。离线构建和权限扫描通过，见[机制依据](项目入口.md#包装分类柜台报价与大瓶配方)及[独立候选](dist/pack-tooltip-pricing-test/ArtisanWorkshop)。

- **整包热度、顾客准入与打包落位候选**（2026-12-03）。扒手新摆出的包装可统一按原版整包基础价划分赃物热度。普通包与密封包共用原版拒收结果，固定件数包装装满后才出货。已离线构建，玩家复现及兼容性线索见[当前待办](当前待办.md#整包热度顾客准入与打包落位)。

- **整包易货、化学尾料和酵母诊断候选**（2026-12-03）。已从本机原版 DLL 核对结算和搅拌入口，离线构建通过。易货补查实际交付包的内货，三段单输入反应处理微量尾料，酵母报告覆盖自动搅拌。见[实现依据](项目入口.md#整包易货化学尾料与搅拌诊断)和[玩家反馈待验收](当前待办.md#易货尾料与酵母诊断)。

- **包装外壳基价与水培种子格候选**（2026-12-03）。工坊自建普通包和密封包外壳基价为 0，读档时将这两类旧壳的 1 点基价归零。水培机种子格静默拒收工坊密封包。已核对本机原版反编译结果并独立构建，见[实现依据](项目入口.md#联动与问题反馈)和[玩家反馈待验收](当前待办.md#包装外壳基价与水培种子格)。

- **后续工坊更新**用[共享出包命令](../tools/workshop/README.md)。脚本统一构建、核对关键运行文件及 ZIP、检查常见权限触发点，再输出上传命令和检查报告。0.1.28 试跑的 143 个运行文件与已准备包逐一匹配。原版 `mod-scan` 和 Steam 上传由游戏及 SteamCMD 中的用户操作完成。

- **0.1.28 工坊更新已准备**（2026-12-03，条目 `3844812991`）。使用原版模组本地化接口，带齐 0.1.27 的配方、贴图、熔炉投料与酵母诊断。构建、143 个运行文件的逐项 SHA-256、1,400 条 CSV 译文和八本图鉴均已核对，权限清单为空。韩语共装仍待实机验收。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.28/ArtisanWorkshop-v0.1.28.zip)、[更新 VDF](../publish/ArtisanWorkshop/prepared/0.1.28/upload-update.vdf)和[更新日志](../publish/ArtisanWorkshop/prepared/0.1.28/更新日志.txt)。

- **原版多语言接口候选**（2026-12-03）。独立构建 `out/artisan-native-localization/ArtisanWorkshop`。八种语言共 1,400 条词经原版 CSV 解析规则逐条比对原译文，八本指南与构建前一致。离线模拟通过韩语样例、地区码回退及个人覆盖。实机共装见[当前待办](当前待办.md#原版多语言接口)。

- **0.1.27 工坊更新已准备**（2026-12-03，条目 `3844812991`）。本机订阅副本核对为 0.1.26。本版加入第七批七条配方、四处替换贴图、熔炉整包投料与酵母搅拌诊断，八种语言指南更新到 28 页。构建和 ZIP 逐文件 SHA-256 校验通过，167 个运行文件，权限清单为空。Steam 上传由作者执行。见[实机待办](当前待办.md#第七批与酵母反馈)、[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.27/ArtisanWorkshop-v0.1.27.zip)和[更新 VDF](../publish/ArtisanWorkshop/prepared/0.1.27/upload-update.vdf)。

- **熔炉整包投料候选**（2026-12-02）。独立测试构建见 `out/artisan-pack-input/ArtisanWorkshop`。原料格可收普通或密封废金属包与矿石箱，按原版隔夜消耗结算；与饲料分配机共用包装读料与密封余量更新。原版流程静态核对、替身测试及离线构建通过。见[实机待办](当前待办.md#机器整包投料)。

- **0.1.26 工坊更新已准备**（2026-12-02，条目 `3844812991`）。包含空密封包兼容修复、问题反馈入口、打包机配方查找和密封件数读取优化，以及原版顾客收购与拒收适配。构建与 ZIP 逐文件 SHA-256 校验通过，共 158 个运行文件，权限清单为空。与本机订阅的 0.1.25 相比，仅 DLL 和清单有变。Steam 上传由作者执行。The Long Night 回店丢包仍待定位，其他实机验收和 F8 扫描见[当前待办](当前待办.md#空密封包与问题反馈)。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.26/ArtisanWorkshop-v0.1.26.zip)、[更新 VDF](../publish/ArtisanWorkshop/prepared/0.1.26/upload-update.vdf)和[更新日志](../publish/ArtisanWorkshop/prepared/0.1.26/更新日志.txt)。

- **0.1.21 工坊更新已准备**（2026-12-01，条目 `3844812991`，115 个运行文件，`<Capabilities />` 为空，Steam 上传由作者执行）。汇总自 0.1.20 起的全部更新：第六批 14 款配方与 5 只 1×2 大号试剂瓶（启用配方 70 款、指南 25 页）、化学压制机「输出 / 工坊制作」双按钮、工坊整包一次分料/一次扣料及杂质均分与末片集中、通用化来客整包售卖与内货「顺手牵羊」折扣（外箱仅汇总展示、批发折扣仅结算一次、买后保留热度）、独立「新包装改为密封包」选项（默认关闭，覆盖打包机/压制机/来客 66 款工坊容器包）以及顾客按内货补充收购扩至全部工坊整包。离线构建、ZIP 与运行目录逐文件 SHA-256 校验通过，实机与 F8 `mod-scan artisan_workshop` 待验。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.21/ArtisanWorkshop-v0.1.21.zip)、[更新 VDF](../publish/ArtisanWorkshop/prepared/0.1.21/upload-update.vdf)与[本版更新日志](更新日志.txt)。
- **0.1.20 已在本机 Steam 订阅目录核对**（2026-11-30，条目 `3844812991`）。新增箱内赃物热度悬停提示、合规整箱售货和暂停销售原因。新暗灯外箱及消耗式成品停止复制热度。沿用 [0.1.19 的咖啡配方](当前待办.md#咖啡制作)。订阅目录的 93 个运行文件与发布准备目录逐一一致，权限清单为空。第六批开发构建也标为 0.1.20，包含 115 个文件和 70 条配方。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.20/ArtisanWorkshop-v0.1.20.zip)、[更新 VDF](../publish/ArtisanWorkshop/prepared/0.1.20/upload-update.vdf)、[0.1.20 更新日志](../publish/ArtisanWorkshop/prepared/0.1.20/更新日志.txt)及[实机和权限扫描待办](当前待办.md#包装热度与自动售货机)。

- **0.1.19 已在本机 Steam 订阅目录核对**（条目 `3844812991`）。新外箱继承原料的商品类型、厂商和违禁等级，沿用原版许可证判定。标记包采用原版化学用品激活，转移中途拒收时也会把正在搬的物品纳入原位回退。订阅目录的 93 个运行文件与发布准备包一致。见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.19/ArtisanWorkshop-v0.1.19.zip)和[0.1.19 更新日志](../publish/ArtisanWorkshop/prepared/0.1.19/更新日志.txt)。
- **0.1.18 已在本机 Steam 订阅目录核对**（2026-11-29，条目 `3844812991`），93 个运行文件与该版发布目录逐一一致。在 0.1.17 基础上汇总包含：
  1. 原生 Paper Books 双语指南《匠作工坊指南 / Artisan Workshop Guide》（物品 ID `artisan_workshop_guide`，书 ID `workshop_guide`，右侧三页签「快速上手 / 设置 / 配方图鉴」，配方图鉴含原创物品、原版物品配方与 8 类共 56 条按每页 5 条自动排版的纯图标+角标打包配方页，共 22 页，见 [WorkshopGuide.cs](src/WorkshopGuide.cs)、[指南原稿](指南/匠作工坊指南.md) 与 [生成脚本](tools/build_workshop_guide.ps1)）；
  2. 打包机普通/硬核双模式统一挂载说明书槽（`MachineHelper.NotePanel`，仅收 `artisan_workshop_guide`，两模式存储节点顺序固定为 `0=投料, 1=成品, 2=电池, 3=说明书`，普通模式隐藏电池面板并在遗留电池时临时显示；杰克逊首卖与打烊店补货交付的新机器预装一本指南，旧档已有打包机全档一次性补塞 1 本到第一台空说明书槽打包机，见 `workshop_guide_legacy_granted`）；
  3. **ESC → 选项 → 匠作工坊** 新增默认关闭的即时开关「新包装双击拆包」（`double_click_unpack_new_packs`），仅给开启后新产出的容器包装打实例标签。发布准备目录中的 DLL 要求双击或右键激活，沿用初版回退。
  4. 打包机硬核模式（`enable_hardcore_packing`，默认关闭）、水培食用帽菇投料修复与大号化学瓶初始化修复。
  见[原版发布 ZIP](../publish/ArtisanWorkshop/prepared/0.1.18/ArtisanWorkshop-v0.1.18.zip)和[本版更新日志](../publish/ArtisanWorkshop/prepared/0.1.18/更新日志.txt)。
- **0.1.18 开发测试包**（2026-11-29）。包含硬核模式、大号化学瓶初始化修复，以及食用帽菇投料修复。食用帽菇配方接收物品目录的 `meal_cap` 和水培收获的 `dream_cap` 食用变体。候选在[独立测试目录](dist/meal-cap-input-test/ArtisanWorkshop)，实机验收见[当前待办](当前待办.md)。
- **打包机硬核模式测试包**（2026-11-29）。普通模式两侧各为 18×10。硬核默认关闭，基础售价 550，从 6×6 起步，电池每包扣 2 点，八次扩容同样达 18×10。切换前清空机器并保存。独立[测试目录](dist/hardcore-packing-test/ArtisanWorkshop)，实机、存读档和游戏内权限扫描见[当前待办](当前待办.md#打包机硬核模式)。
- **0.1.17 工坊更新已准备**（2026-11-28，条目 `3844812991`）。新增四种农产品混装和芦苇滤芯 18 件装，替换奥克莫吸与免疫宁联装贴图。模板复现和构建通过。ZIP 与上传目录的 63 个运行文件逐一一致，与第五批测试包只差清单版本号，权限清单为空。游戏内权限扫描和玩法回归待验，Steam 上传由作者执行。见[独立安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.17/ArtisanWorkshop-v0.1.17.zip)、[上传 VDF](../publish/ArtisanWorkshop/prepared/0.1.17/upload-update.vdf)和[本版更新日志](更新日志.txt)。
- **0.1.16 已在本机 Steam 订阅目录核对**（2026-11-28，条目 `3844812991`），58 个运行文件与发布准备目录逐一一致。包含离线混装模板、逐箱分帧、三种固定配方六件满包及文件袋准入修复。游戏内权限扫描和玩法回归待验。见[独立安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.16/ArtisanWorkshop-v0.1.16.zip)和[0.1.16 更新日志](../publish/ArtisanWorkshop/prepared/0.1.16/更新日志.txt)。
- **0.1.15 已在本机 Steam 订阅目录核对**（条目 `3844812991`）。清单版本为 0.1.15，DLL SHA-256 与发布准备目录一致。空包装清理改用游戏按模组追踪和取消的协程，继续延后一帧复查包内状态。离线构建通过，反编译确认 0.1.14 的原版组件协程调用已替换，57 个运行文件中只有 DLL 和清单变化。游戏内权限扫描和空包行为待验。见[独立安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.15/ArtisanWorkshop-v0.1.15.zip)和[0.1.15 更新日志](../publish/ArtisanWorkshop/prepared/0.1.15/更新日志.txt)。
- **0.1.14 已在本机 Steam 订阅目录核对**。更新储藏区、医疗包收购和冰淇淋冷冻兼容，新增化学压制机整包配方开关。柜台拖动消失和 Pen 共装待实机。该版空包装清理触发新版扫描器的 `threads` 预告。见[保留的 ZIP](../publish/ArtisanWorkshop/prepared/0.1.14/ArtisanWorkshop-v0.1.14.zip)。
- **0.1.13 已在本机 Steam 订阅目录核对**。新增空包装自动销毁和两项容器悬停估价开关，修正化学压制机就绪状态缺译文。见[保留的 ZIP](../publish/ArtisanWorkshop/release/ArtisanWorkshop-v0.1.13.zip)。
- **0.1.12 已在本机 Steam 订阅目录核对**。第四批新增九款包装，混合规格肉包按满包热量的 90%–100% 选料，奥克莫吸 8 支装可用化学压制机制作。见[保留的 ZIP](../publish/ArtisanWorkshop/release/ArtisanWorkshop-v0.1.12.zip)和[独立构建目录](dist/fourth-batch/ArtisanWorkshop)。
- **0.1.11 已上传工坊（2026-11-26，作者确认，条目 `3844812991`）**。补齐 `packaging.tsv` 中 `soda_red`（箱装汽水）、`energy_drink`（箱装能量饮料）与 `galaxy_blend`（罐装繁星果糊）缺失的原版 `FOOD` 商品类型。旧档已有旧箱拆包重打即可生效。版本 ZIP 保留于 `publish\ArtisanWorkshop\release\ArtisanWorkshop-v0.1.11.zip`（85,561 B），待实机复核食品收购。
- **0.1.10 已上传工坊（2026-11-26，条目 `3844812991`）**：接入第三批 12 张贴图（3 张换图：卫生棉条加量装保留原名、箱装“泥炭”合成肉同步改名、金属锭堆垛；9 款新配方：大瓶净水药片 54 片、大瓶水质检测试纸 60 张、大型滤水器 6 个消耗式打包、大瓶四合一洗涤剂 6 瓶、牙膏套组 9 支、盒装猫咪巧克力棒 6 根、盒装轻食能量棒 6 根、箱装汽水 9 罐、箱装能量饮料 9 罐），启用商品表增至 **42 款**。新增原版容器参与打包机制（`water_tablet_container` / `water_test_container` 混合计数并销毁已清空原容器，已使用试纸同样准入）与独立不可拆分「大型滤水器」（3×3，基础价 150，耐久上限 3600 即原版 9 倍，含已用滤水器按比例折算剩余耐久，见 [LargeWaterFilter.cs](src/LargeWaterFilter.cs)）；箱装汽水与能量饮料沿用原版 `BREVAGE` 通用冰箱冰镇；总览图已同步至 `out\art-drafts\匠作工坊预览图\0.png`（2240×1260，16:9，4× NEAREST）。
- **0.1.9 已上传工坊（条目 `3844812991` 订阅目录核对为 `0.1.9`）**：新增 **ESC → 选项** 独立分组「匠作工坊 / Artisan Workshop」及 4 个**默认关闭的硬隔离**布尔开关（药品「至纯级」纯度分级、山奈德片与避孕药制作、大容量滤水容器、RAS 水箱扩容；打包机/压制机整包、精萃咖啡、暗灯窃贼整包、包装批量拖放保持常开），化学扫描仪支持直接扫描普通/超级酵母成分，压制机整包菜单限定原版配方，暂缓「化学用品（管制）」整包配方，详见 [Options.cs](src/Options.cs)。
- **0.1.8 已上传工坊（条目 `3844812991` 订阅目录核对为 `0.1.8`）**：新增大包纸巾（6 卷装），沿用首批正式贴图。
- **0.1.7 已上传工坊（2026-11-24 05:49）**：SteamCMD 提交条目 `3844812991` 成功（manifest `6682731605067350191`），38 个运行文件核对一致。修复已有存档未收到山奈德片/避孕药配方便签（开门营业在顾客柜台投递，柜台满下次补投，不重发，见[RecipeNotes.cs](src/RecipeNotes.cs)）。0.1.7 与 0.1.8 DLL SHA-256 均为 `E31DFDBA94D49451219F1963D4F6C4B1E1168CA7A8EA72FF80DACD10606C635D`，工坊模式扫描 249 方法零权限检出。
- **0.1.4–0.1.6 权限重构历史**：0.1.4 首发因 `reflection-external` 未声明在 Rev13 拒载；0.1.5 补齐清单后，0.1.6 改用 `MachineryButton.SetCallback` 与扩展 `CheckLabPure` 彻底移除反射需求，清单归零为 `<Capabilities />`（250 方法扫描零检出）。

## 当前开发态与待实机

- **12-08 化学整包、同规格满包与扩容候选**。化学整包用同一游标均摊各杂质的微升余数，直接生成相邻同配方批次。打包机新增默认关闭的「同规格满包」。硬核模式的前八级悬停显示已完成的金属锭扩容进度。18×10 以后的扩容，两种材料都拖到机身，每次投入按原版规则结算一件并独立累计，双方各有一份才扩一行，余额随机器保存。游戏内材料进度、消耗、存读档与打包待验。近战武器普通包闪退经玩家实测未复现，暂时搁置。见[最新测试包](dist/packing-hardcore-progress-test/ArtisanWorkshop)、[项目入口](项目入口.md#打包机与加工线)和[实机待办](当前待办.md#打包机硬核模式)。
  若曾用带扩容槽的[前一版候选](dist/packing-refinements-test/ArtisanWorkshop)把耗材留在槽内并保存，先用该版取出耗材再存档，然后换新版。原版读档会跳过找不到库存节点的物品。

- **12-05 打包机密封开关与悬停修正候选**。密封开关移至「自动打包」旁，沿用全局配置。新旧密封包的悬停合并仅进价不同的内货，拆包仍还原原版进价。候选沿用 0.1.31 清单，离线构建和权限扫描通过（1109 个方法体、143 个运行文件），游戏内布局、存读档及 `mod-scan` 待验。滤渣倾倒已读公开源码并记录兼容方案。见[构建目录](dist/packaging-controls-test/ArtisanWorkshop)、[密封验收](当前待办.md#单物品密封包设计)和[滤渣方案](当前待办.md#原版化学扩展滤渣倾倒)。

- **12-05 反馈与配方隔离候选**。已增加初始化结果、至纯级实际注册状态和独立日志路径复制。压制机经「工坊配方 → 选择配方」独立选配，沿用原版机器和存档中的工坊选择。候选保留 0.1.31 清单。构建与离线权限检查通过（1096 个方法体、143 个运行文件），游戏内 `mod-scan` 和共装待验。见[构建目录](dist/feedback-recipe-picker-test/ArtisanWorkshop)和[实机验收](当前待办.md#化学压制机整包配方)。

- **2026-12-02 密封包优化测试包**沿用 0.1.25 清单，独立构建到 `out/artisan-compat-20261202/native-buying-build/ArtisanWorkshop`。密封总件数由载荷维护，密封内货收购改由原版顾客判断。验证见[当前待办](当前待办.md#空密封包与问题反馈)。

- **2026-12-02 兼容性测试包**沿用 0.1.25 清单，单独构建到 `out/artisan-compat-20261202/build/ArtisanWorkshop`。设置页「问题反馈」可预览并复制当前配置、启用模组、近期操作和外出返回快照。空密封工厂保留原版解档所需 ID，出厂默认零价值、无商品分类，打包机、压制机与暗灯访客产出时补回商品属性并沿用原版许可证判定。打包机借鉴物品抽屉的候选索引思路，按物品 ID 缩小投料配方范围，最终仍按现有条件验料。依据、版本边界见[项目入口](项目入口.md#联动与问题反馈)，验证项见[待办](当前待办.md#空密封包与问题反馈)。

- **v0.1.25 犯罪值继承、警察搜查、化学反馈与 8 语言本地化更新（2026-12-02 重打，离线构建与发布准备通过，待实机）**：
  - [PackCompatibility.cs](src/PackCompatibility.cs) / [SealedPacks.cs](src/SealedPacks.cs) / [PackHeat.cs](src/PackHeat.cs)：`PlayerStore.PerformOnSoldCheck` 记录非空外包装上下文，使容器包内件与密封包探针在 `SecData.CheckSoldContraband` / `CheckSoldEndangermentItem` 中完整继承外包装的客人市场词条、零售/违禁加价与议价 `finalFactor`（修复大瓶梦尘卖给可疑商人犯罪值偏高）；警察正式搜查补齐密封包赃物检出（`ContrabandHelper.InspectItem`）、按实际内件汇总罚款与治安声望（`GetFineAmount` + `ModSecReputation`）、飞船走私查验（`FindAllContrabandItem` / `GetAllContrabandItemValue`）及容器包去重防双算；`SoldItem.TrackItem` 后置将含 `CHEMICAL_INTENT_TAG` 的容器包与密封包按件拆入原版售后追踪并均摊成交价；`StoreReputation.OnItemTraded` 收购赃物整包按内货最高热度补齐 1.5x–3x 声望倍率。
  - [PackFeedDispenser.cs](src/PackFeedDispenser.cs)：饲料分配机放行含 `CALORIE_VALUE_TAG` 的工坊容器包与密封包，兼容手动与自动搅碎、40,000 kcal 上限与余件留包。
  - [PackagingMachine.Hardcore.cs](src/PackagingMachine.Hardcore.cs)：移除 `UsesStoredEnergy` 限制，与原版熔炉对齐放行电流转换器（按包即时扣电费、不挂 `machinery_drawn_power` 防夜间重复计费）与超科技电池。
  - [Loc.cs](src/Loc.cs) / [WorkshopGuide.cs](src/WorkshopGuide.cs) / [build_translations.py](tools/build_translations.py) / [guide_translations.py](tools/guide_translations.py)：新增完整多语言框架，补齐实装 `100-Rev13` 全部 8 种官方语言（`zh-cn` / `en-us` / `fr` / `de` / `ja` / `pl` / `ru` / `es`）并对齐官方译名表；20 个源码文件 91 处硬编码全部迁至 `Loc.Get`/`Loc.Format`/`Loc.PackName`，覆盖 92 条核心词条、70 款包装名与 26 页《匠作工坊指南》，附 `lang/template/` 社区模板、`ModData` 外置覆盖及 `Loc.RegisterLocale` API；全走 `ModHelper.ReadModFileText` / `ReadModDataFileText`，零 `System.IO.File`。
  - [manifest.xml](manifest.xml) 升级为 `0.1.25`，标题与简介改为中英双语（`匠作工坊 / Artisan Workshop`），`<Capabilities />` 为空；已按实装 `ModScanner` 与《深空当铺模组开发经验库》逐项核查（98 处反射均在安全范围、所有 `UnpatchAll` 限定自身 ID、158 个运行文件无敏感扩展名或高熵载荷）。**2026-12-02 已按当前源码重打发布包**：见[安装 ZIP](../publish/ArtisanWorkshop/prepared/0.1.25/ArtisanWorkshop-v0.1.25.zip)、[更新 VDF](../publish/ArtisanWorkshop/prepared/0.1.25/upload-update.vdf)与[本版更新日志](../publish/ArtisanWorkshop/prepared/0.1.25/更新日志.txt)（158 个运行文件，ZIP 条目与运行目录逐文件 SHA-256 一致；DLL SHA-256 `B5F9887F2199BE0A8DC856A41504654242BADE57435B9D7624F743323A7F9DF9`）。重打补入了 [Loc.cs](src/Loc.cs) 等待 Unity Localization 初始化（`InitializationOperation` / `SelectedLocaleAsync`）后再订阅与加载的启动修复，并在更新日志各补一条中英说明；旧包（DLL `7ADE1BAD…`）保留在 `publish/ArtisanWorkshop/prepared/_stale/0.1.25-20261201-2351`。Steam 上传由作者执行，实机与 F8 `mod-scan artisan_workshop` 待验。
- **2026-12-01 v0.1.24 打包自动化、包装生态、许可与山奈德致命配方更新（离线构建通过、待实机）**：
  - [PackCompatibility.cs](src/PackCompatibility.cs) 新增 `SecData.CheckSoldContraband` 前缀跳过非空工坊容器包与密封包（彻底修复违禁包装卖货犯罪值双算 / 跨档 3 倍证据）；`PermitHelper.IsCoveredType` 低优先级后置代理工坊包装与管制化学包并补齐 `OnPermitRevoked` 撤销（通用兼容《Arms & Pharma Permits》等许可证模组）；`ContainerHelper.IsNestingAllowed` 后置放行 `STORABLE_PACKAGE_TAG` 进背包（仍禁包套包）。
  - [SealedPacks.cs](src/SealedPacks.cs) 补齐 `OnPermitGranted` / `OnPermitRevoked` / `GrantedFromPermit` 基于 `PermitHelper.IsCoveredType` 的密封包内货许可同步，并在 `WritePayload` 同步 `BLENDABLE_TAG`、`SyncModifiedState()` 与刷新角标。
  - [PackagingMachine.cs](src/PackagingMachine.cs) / [PackagingMachine.Hardcore.cs](src/PackagingMachine.Hardcore.cs) 在「打包」按钮下方新增 `MachineryRadioButton`「自动打包」（存 `artisan_workshop_auto_pack`，纯事件驱动：投料、成品移出、电池接入、勾选触发，零每帧轮询），投料区放行原版出料口、成品区放行原版进料口。
  - [PackBlender.cs](src/PackBlender.cs) 放行含可搅拌物的工坊包进搅拌机，并在 `ChemicalHelper.BlendInto` 前缀做单次汇总结算与容量截断（兼顾 `ContraceptiveRecipe` 酵母、原版手动搅拌与 `Auto Blend`，剩余件留包、空包按设置处理）。
  - [PackCountBadge.cs](src/PackCountBadge.cs) / [Options.cs](src/Options.cs) 新增散件【可打包】【打包件数】与包装剩余件数悬停提示；复用 `ModuleEffectIcons` 的 `HandleInnateModSprite` + `ItemSpriteModifier` 旋转翻转补偿机制，新增默认开启、即时生效的「包装数量角标」（`show_pack_count_badge`），在右下角以指南书风像素小牌始终显示剩余件数。
  - [PackedChemFinisher.cs](src/PackedChemFinisher.cs) 工坊制作新增「山奈德片（致命）」单颗（1.10 mL）与整瓶 8 颗（8.80 mL），名称末尾加「（致命）」/「 (Lethal)」，基础价按 `33 × 1.1 / 0.6` 设为 `61`，街头级（≥60%）及以上稳定致命。
- **2026-12-01 v0.1.23 酵母搅拌兼容更新（离线构建通过、待实机）**：
  - [ContraceptiveRecipe.cs](src/ContraceptiveRecipe.cs) 移除 `MachineBlender` 按钮 Transpiler，改为：`WineDirectory.WineYeast` / `WineSuperYeast` 后置及读档后仅启用 `BLENDABLE_TAG`（不写 `CHEM_ITEM_TAG` 也不写持久液体，确保 `ChemX` 不让出），并在 `ChemicalHelper.BlendInto` 上以 `Priority.First` Prefix + `Priority.Last` Finalizer 瞬时注入并清理 `artisan_workshop_yeast`，同时兼容原版手动搅拌、`Auto Blend` 与 `ChemX`（含堆叠搅拌）；关闭制药开关时自动剥离不含 `CHEM_ITEM_TAG` 的 `BLENDABLE_TAG`。
- **2026-12-01 v0.1.22 热修（离线构建通过、待实机）**：
  - [ModEntry.cs](src/ModEntry.cs) 订阅 `ModHook.OnModItemDirectoryInit` 并改为只向官方 `ModItemDirectory` 注册/注销全部工坊物品，彻底修复污染原版 `FoodItemDirectory`/`MedsItemDirectory`/`MaterialDirectory` 导致《深空当铺：领地与革命》（Claims & Uprisings）打烊商店刷出工坊空包装的问题。
  - [RestrictedChemicalPack.cs](src/RestrictedChemicalPack.cs) 为 5 只大号试剂瓶工厂补齐 `ItemMouseDragHandler.current == null` 兜底（避开经验库坑 #22，防止外部工具在非店铺场景探测工厂时 `InitWaterFeature` 空引用）。
  - [PackagingMachine.Hardcore.cs](src/PackagingMachine.Hardcore.cs) 硬核金属锭扩容改为复用原版 `StartingPerkContent.ConsumeUpgradeMaterial`（叠放锭亦按原版「巧手」20% 概率不消耗）。
  - [PackedChemFinisher.cs](src/PackedChemFinisher.cs) 面板刷新协程已改走 `ModHelper.StartCoroutine` / `StopCoroutine`，消除 `threads` 后台代码提示。
- **2026-12-01 连续三项开发候选已构建（均离线通过、待实机）**：
  1. **工坊整包压制一次分料与扣料**（独立候选 `dist/chem-finisher-batch-test/ArtisanWorkshop`）：所有工坊整包配方共用 `TryPlanPackBatch` / `DistributeBatch` 一次按 `单件剂量 × 件数` 分料并在落位后一次扣料，各杂质均分、余数优先集中到末片并放不下再往前分，每件剂量一致、处理前守恒，普通开窗包、双击容器包和密封包共用，保留原版输出、Pen 与咖啡入口。见 [PackedChemFinisher.cs](src/PackedChemFinisher.cs)。
  2. **通用化来客整包售卖与内货「顺手牵羊」**（独立候选 `dist/visitor-pack-offers-test/ArtisanWorkshop`）：共用摆货、报价、成交和送客清理，以 `VisitorProfile` 配置货源、暗灯来访条件、货品状态（食物窃贼固定 25% 热度 + 配给站扣库、扒手按单件基础价 ≤17 无标记）与结束钩子；折扣仅对带赃物热度的内货生效，外箱以 0% 修饰的汇总词条显示最高档位与最高热度，原版批发折扣只结算一次，买下后清除临时买入折扣并保留内货热度。见 [ThiefPackOffers.cs](src/ThiefPackOffers.cs)、[PackHeat.cs](src/PackHeat.cs)。
  3. **独立密封包选项与工坊整包全品类收购**（最终候选 `dist/sealed-packs-test/ArtisanWorkshop` 与默认 `dist/ArtisanWorkshop`，均 115 文件，`<Capabilities />` 为空）：ESC → 选项新增默认关闭、即时生效的「新包装改为密封包」（`sealed_new_packs`），与「新包装双击拆包」独立，覆盖打包机、压制机与来客新产出的 66 款工坊容器包（独立工厂 ID `*_sealed`，无内容窗与子库存，同状态合并存储、末片差异单列，激活全部落位才消耗外包、满格完整回滚，旧容器包按原方式读档）；零分配估价、冷藏保鲜/回温、过夜赃物降温、搜查与售货机均已接入，并补充 `ChemPack` / `LoadSummary` / `Unpack` 计时日志；顾客按内货补充收购由医疗包扩至全部工坊整包，逐件核对收购条件并保留外箱拒收、预算与检查。见 [SealedPacks.cs](src/SealedPacks.cs)、[PackCompatibility.cs](src/PackCompatibility.cs)、[PackVending.cs](src/PackVending.cs) 与 [当前待办](当前待办.md#单物品密封包设计)。
- **压制机双按钮候选。** 原版「输出」和「工坊制作」并排，共用配置菜单、投料槽和成品区，各自保存所选配方。原版输出回调及每秒状态刷新继续由原版和 Pen 处理。所有工坊菜单项统一走工坊配方注册入口，旧档咖啡与整包选择自动迁移。已构建，布局、存档迁移和 Pen 合装仍待实机。见[测试包](dist/chem-finisher-dual-output-test/ArtisanWorkshop)和[实机待办](当前待办.md#化学压制机整包配方)。

- **第五批测试包**接入两张注射器换图和五款 6×6 农产品包装。芦苇滤芯固定 18 件装满，另外四款至少摆入 33 格出箱，同格数优先多用大件。食用帽菇用原版 `FOOD` 类型与共用 ID 的梦帽菇区分。模板复现、离线选料与构建通过，游戏内权限扫描和玩法回归待验。见[独立测试包](dist/fifth-batch/ArtisanWorkshop)和[第五批贴图清单](当前待办.md#第五批贴图清单)。
- **六件满包测试包**将繁星果糊、合成肉、卫生棉条的固定件数从 5 改为 6，沿用原成品 ID 和内格。离线用原版轮廓模拟找位，确认六件均正好填满。与离线模板候选逐文件比较，58 个运行文件中只有配方表变化，DLL 和权限清单一致。见[测试包](dist/six-item-pack-test/ArtisanWorkshop)和[实机验收](当前待办.md#混装与打包计时)。
- **离线模板测试包**已独立构建。鲜肉、鱼片共用 6×6 表，鳗鱼用 4×4 表。原版布局首次即可查表，未知轮廓走分帧求解。接续先读[混合规格打包设计准则](项目入口.md#混合规格打包设计准则)。可用同一输入比较[离线模板包](dist/grid-packing-template-test/ArtisanWorkshop)、[游戏内求解包](dist/grid-packing-test/ArtisanWorkshop)和[同步计时基线](dist/grid-packing-baseline/ArtisanWorkshop)。读档、性能和权限扫描见[实机验收](当前待办.md#混装与打包计时)。
- **文件袋兼容候选**已独立构建。已定位与「文件袋和卡包」1.3.0 共装时的散件准入冲突，合并原过滤结果和整包例外后待实机验收。水质检测试纸卡顿待复现，源盒打包后清空销毁属于既定行为。容量草案、其他反馈和兼容公告素材见[工坊反馈](当前待办.md#2026-11-28-工坊反馈)。测试目录见[文件袋兼容测试包](dist/card-pouches-compatibility-test/ArtisanWorkshop)。
- **整包兼容候选**已独立构建。专业储存区按原版过滤器逐件检查工坊包内物品，医疗包可按顾客接受的散件 ID 收购并保留原版拒收限制，冷冻机识别冰淇淋家庭装（外占 3×3，原版冷冻格需升一级）。新增默认开启的「化学压制机整包配方」即时开关供共装 Pen 时关闭。柜台移动消失仍待复现。见[测试包](dist/pack-compatibility-test/ArtisanWorkshop)、[兼容实现](src/PackCompatibility.cs)和[实机待办](当前待办.md#打包整包出售与冰镇)。
- **化学成型机就绪状态缺译文**已修正。整包与咖啡用原版成型机相同的「就绪」翻译键。见[测试包](dist/chem-finisher-translation-test/ArtisanWorkshop)和[实机待办](当前待办.md#化学压制机整包配方)。
- **容器悬停估价**现有两项默认关闭的即时开关，分别为「容器悬停估价」和「容器按需估价」。覆盖走原版提示且带物品库存的容器。按需估价复用原版左 Alt，持续按住可查看当前容器的估价。独立构建和当前游戏指令核对通过，性能与共装待实机。见[测试包](dist/container-tooltip-test/ArtisanWorkshop)和[实机待办](当前待办.md#打包整包出售与冰镇)。
- **取空后销毁包装**已加入开发版，默认开启，可在 **ESC → 选项 → 匠作工坊** 即时切换。独立构建通过，实机待验。见[选项与范围](项目入口.md#esc-选项开关)及[实机待办](当前待办.md#打包整包出售与冰镇)。
- **第六批贴图与配方已接入开发版**（2026-11-30）。接入 19 张有效正式图（14 个配方 + 5 只 1×2 大号试剂瓶）：管制化学用品转正并更新 2 只大瓶为 1×2 正式图（[RestrictedChemicalPack.cs](src/RestrictedChemicalPack.cs)）；新增「专业化学用品（基础）」4 份消耗式拆瓶（原版 2 L 透明大瓶「一大瓶酒精」+ 3 只 1×2 大号酸/碱/脂合剂瓶，见 [CommonChemicalPack.cs](src/CommonChemicalPack.cs)）；新增梦尘/梦魇尘各 8 瓶（自动同步压制机整包 16/32 mL）、一盒“零嚼”8 板、四款绷带/植皮片各 9 件、血袋/蓝血各 5 袋、精装鱼子酱 6 罐、罐装梦帽菇（`nonfood_grid` 沿用 6×6 离线模板，≥33 格出箱）与罐装梦魇菇 18 株。同步更新《匠作工坊指南》（8 类共 70 条配方；0.1.21 起设置章扩为 4 页、全书 26 页，含「打包形式」操作方式与标红优化项分类）与 `build.ps1` 资源清单。离线构建（115 个文件）与静态核对通过，实机待验，见[第六批贴图清单](当前待办.md#第六批贴图清单)。
- 当前启用商品表共 **70 款**（67 款容器整包 + 1 款不可拆分「大型滤水器」+ 2 款消耗式专业化学用品；避孕套、稀有矿石停产；营养果种子 9 粒装复用原版 `nutrifruit_seed_packet`），详见[packaging.tsv](resources/packaging.tsv)与[贴图任务](当前待办.md#贴图与配方)。
- 内部测试版的存档与配置迁移已清理，当前验收须使用从未安装过测试版的原版存档。
- **待实机清单**：统一维护在[当前测试包实机验收](当前待办.md#当前测试包实机验收)（含大包纸巾、配方便签补投、代糖果汁箱与冰箱冰镇、山奈德片/避孕药全流程、暗灯窃贼回归、卸载兼容）。[至纯级提纯耗材](当前待办.md#至纯级提纯耗材草案)暂缓。

## 资料入口

- 玩家反馈已合并成两份文件。具体事项见本地《反馈汇总》，采集批次与各渠道覆盖边界见本地《渠道统计时间点-2026-12-03》。原五个分渠道页已并入汇总，历史见提交 `677581d`。
- 2026-12-01 玩家反馈优先查奥丁拒收，物品生成器、当铺 Plus、许可及紫针整理待补共装信息。双按钮验收、设置回退、芬太尼一次多瓶和鼠肉包 0 价移出本轮排查。咖啡因片瓶批量卡顿并入单物品密封包设计。见本地《反馈汇总》、[当前顺序](当前待办.md#玩家反馈复现)和[密封包设计](当前待办.md#单物品密封包设计)。
- 设计与表结构、构建命令：[项目入口](项目入口.md)
- 容器化学机制：[共用索引 M15](../docs/共用机制索引.md#m15-原版物质变化与容器化学) · [玩家查阅版](../docs/玩家资料/原版物质变化说明（玩家查阅版）.md) · [机制总表](../docs/共用机制资料/原版物质变化总表.md) · [离线验收记录](../docs/工作记录/物质核查/验收.json)（原版 VERSION 100-Rev6 基线）。

游戏安装、实机观察与 Steam 上传由用户完成；本交接不构成新功能开工授权。

第十四批普通配方与第五批差分已接入。154 个启用配方，原版锚点、模板、构建和程序集引用离线通过，实机见第十四批回归。水配给与过夜充电分支独立。
