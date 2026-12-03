# Nexus · 匠作工坊反馈

渠道：Nexus Mods 模组页的 Posts 标签页（Comments / Bug reports），地址 `https://www.nexusmods.com/probablystolen/mods/1610`。是否需要登录、Posts 是否与论坛贴分开，以实际页面为准。

来源与边界：本页来自 Posts 页的整段粘贴，时间是**页面显示值**（Nexus 按账号时区渲染），未做时区换算；只有作者回复能确认身份，其他账号按显示名记录。所有条目均未实机验证。

## 整理进度

- **已处理到：2026-12-02 22:54（Nexus 页面显示时间）**
- 依据：2026-12-03 18:08 作者提供的 Posts 粘贴，最新一条为 corddeniscorddenis「02 Dec 2026, 10:54PM」。
- 覆盖：2026-11-28 16:21 至 2026-12-02 22:54，14 条（含作者 6 条回复），跨「激活被拒」「版本与打包失效」「标签继承」「本地化」「误报」几组。
- 下一批起点：晚于 2026-12-02 22:54 的帖子；另需确认 Posts 里是否还有 Bug reports 分类没翻到。

| 批次 | 时间范围（页面显示） | 抓取时间 | 状态 |
|---|---|---|---|
| 1 | 2026-11-28 16:21 至 2026-12-02 22:54 | 2026-12-03 18:08 | 14 条已并入 |

## 一、模组激活被拒：能力未声明（2026-11-28 16:21，tienduc12345）

- 玩家给出完整扫描报告：游戏 `VERSION 100-Rev12`，模组 0.1.14（源：本地文件夹），版本哈希 `d8101673…0ae72`，扫描器 v3。拒载理由：**使用了清单未声明的能力 `dynamic-code` 与 `reflection-external`**。
- 清单列出的具体命中：`ContainerTooltipValue.ScopeHover` / `RewriteEstimate` / `MatchesEstimateCall` / `IsEstimateBranch`（`ILGenerator.DeclareLocal`、`OpCode.op_Inequality` 等），`ContraceptiveRecipe.<AllowYeastInBlender>b__0`，`WorkshopChemistry.FindCallbackWithCall`，以及 `PureGrade.ExtendLabPureCheck -> AccessTools.Method on System.String`。
- 玩家随后追问「为什么激活不了」，贴里无后续答复。
- 项目侧的对应历史（读码/记录）：0.1.4 首发即因 `reflection-external` 未声明在 Rev13 被拒载；0.1.5 补齐清单；0.1.6 改用 `MachineryButton.SetCallback` 并扩展 `CheckLabPure` 移除反射需求，清单归零为 `<Capabilities />`（250 方法扫描零检出）。见[HANDOFF](../HANDOFF.md)。
- **2026-12-03 复核（读码）**：当前 `manifest.xml` 为 0.1.28、`<Capabilities />` 仍为空、`<Name>` 为中英双语；而 `src/ContainerTooltipValue.cs:105-106` 仍在调用 `generator.DeclareLocal(...)`。也就是说，Nexus 报告里「dynamic-code 命中 DeclareLocal」这一点，在当前源码上并非历史遗留。**这份清单为空是否仍能通过 Rev12/Rev13 的 mod-scan，未实机验证**，需要跑一次 F8 `mod-scan artisan_workshop`（HANDOFF 里 0.1.21 起一直标「待验」）。
- 结论边界：报告针对 0.1.14；0.1.6 之后清单策略变化、0.1.16 又有玩家用改清单的办法激活成功（见下条），所以「现在会不会被拒」只能靠实测回答，不能引用 0.1.6 的零检出结果。

## 二、自行改清单激活，但点打包无反应（2026-11-28 22:55，Ura1UwU）

- 玩家给出一次成功激活的做法：在 `Manifest.xml` 里补 `<Capability>dynamic-code</Capability>` 与 `<Capability>reflection-external</Capability>`，并把 `<Name>` 改成纯拉丁（非拉丁字符会导致列表里名字空白）；他用的是 `Gemini AI` 帮忙改的。
- 改完后物品与 UI 都能加载，但**点打包机「Pack」没有任何反应**；他判断 `ArtisanWorkshop.dll` 需要按最新游戏补丁更新。
- 与 Steam 讨论区馬庭蘆花qwq 的现象完全一致（0.1.14 可用、更高版本点打包无反应，最后靠升到游戏 rev16 解决），也与 rianazirel 的「v1.14 是最后一个能用的版本」一致。三条独立报告指向同一结论：**宿主版本（rev16 起）才是前提，改清单只解决激活、不解决打包**。
- 说明类：`<Name>` 非拉丁导致空白这条，当前清单是中英双语（含中文），若后续再出现「列表名字空白」的报告，先查游戏版本而不是改清单。

## 三、v1.19 打包失效 + Absolute Pure 做不出来（2026-12-02 20:12，rianazirel）

- 原话要点：`v1.19` 在机器里打不了包，最后能用的版本是 `v1.14`；而且做不出 `Absolute Pure`（100%）——即使开调试模式、直接生成 100% NoMore 的液体，成品也只有 `Lab Pure` 级。
- 「v1.19 / v1.14」按上下文应是模组 0.1.19 / 0.1.14，但 Nexus 上也可能有独立的页面版本号，**待确认**。
- 前半段（打包失效）与第二节、Steam 馬庭蘆花qwq 同源，正文按宿主要求记在[Steam讨论区 第五节](Steam讨论区.md)与[B站 第五节](B站.md)，这里只补指向。
- 后半段（Absolute Pure）是**新证据**：他用「调试生成 100% 纯液体」排除了投料纯度问题，仍然只出 Lab Pure，等于把 B 站「至纯咖啡」那条的怀疑方向从「水被改写」推到「分级判定本身不认这类来源」。作者帖内未回复这条。
- 复现要问：他的游戏版本与模组版本、是否开启「药品至纯级」开关、`Lab Pure` 与 `Absolute Pure` 用的是哪套判定、100% NoMore 液体的内部纯度是不是真的 10000。见[分级实现](../src/PureGrade.cs)与[Steam评论区 三](Steam评论区.md#三首轮反馈与复现证据)。

## 四、更新后进入存档崩溃（2026-12-02 17:58，313854536）

- 原话要点：刚更新完该模组，进存档时游戏崩溃。无日志、无版本、无共装清单。
- 与 Steam 同日「启动崩溃：本地化未就绪」的一批（大包子、Garde、慕钟苹丶、Zoe）时间相近，但那条有异常栈（`LocHelper.GetLocalizedMechanic` → `WaitForCompletion` 无效句柄）。本条只有一句描述，**不能直接并进去**，需先要 `Player.log` 和版本。
- 见[Steam评论区 二](Steam评论区.md#二启动崩溃本地化未就绪)。

## 五、可食用标签没被外层继承（2026-12-02 04:23，gy70）

- 原话要点：把纤维（种子/棉花）改良成「可食用」「美味」多开一条销路，韧性织物也可食用，客人吃布过活；但打包完外包只剩材料标签，希望能带上食品标签。
- 同源条目正文在[Steam评论区 四](Steam评论区.md#四整包与容器行为)（反熊孩斗士，外包类型只从样本工厂继承，运行时贴的食品标签不继承）。本条只补一个观察：**他实测打包后比单卖价格更高**，但他不知道原因。
- 这个「打包比单卖贵」的观察，与 B 站风雪夜「套包比单物品卖得多」、Discord 作者「打包价已汇总所有商品价格、只是不显示」是同一议题的三个数据点。若是真的，需要确认是折扣/议价系数差异还是单纯汇总显示。

## 六、方便面不能压缩（2026-11-30 18:16，jyjyjy11）

- 玩家报方便面没法压缩。作者 2026-12-01 00:45 答：**是的，现在还没加这个配方，画贴图很耗时，计划中**。
- 后续：Discord 上 xXPawnStarrXx 12-02 20:56 再问批量面条，作者 22:10 答「Already prepared」，两条时间相邻，说明面条配方在此期间已排上。第七批七条配方已进 0.1.27，是否含面条**待核**（更新日志未点名）。
- 与 Steam 十一、B 站十一的「速食拉面」需求同条。

## 七、请求俄语（2026-12-02 22:54，corddeniscorddenis）

- 原话要点：如不麻烦，请加俄语。
- 现状（读码/记录）：0.1.25 起内置 `zh-cn / en-us / fr / de / ja / pl / ru / es` 八种语言，`resources/lang/ru/` 存在，0.1.27 又更新了八语言指南。
- 可回复：已支持，建议更新到最新版并在游戏语言里选俄语；如仍显示英文，请确认版本与游戏语言设置。

## 八、要 changelog（2026-11-29 22:54，Tustultuses）

- 玩家希望有更新日志，好知道每次更新加了什么。作者 2026-11-30 23:43 答「会做，一直在加配方太忙」。
- 现状：项目内已有[更新日志](../更新日志.txt)，但 Nexus 页上是否可见**未核实**；若只有 Steam 工坊页有，Nexus 玩家确实看不到。

## 九、更新包被报「含恶意软件」（2026-12-01 09:03，Jonathon471）

- 原话要点：最新更新下载时提示「containing malware」，请人复核是否误报。作者 2026-12-01 14:05 反问「是游戏内警告吗」，贴内无后续。
- 判断（推断）：Nexus 自带病毒扫描，`.dll` 模组被启发式标记并不罕见；但既然有报告，建议保留一份当前 ZIP 的 SHA-256 与 VirusTotal 结果，以便回复。**未核实，也没有本机证据**。
- 与项目侧的权限/清单核查不是一回事：清单为空、零敏感扩展名只说明不触发游戏的 mod-scan，不等于杀软不误报。

## 十、好评与用法（2026-11-30 14:07，Tarokei）

- 感谢咖啡配方，说这是拿到化学设备后最想做的事。无问题项。

## 十一、本机核实（2026-12-03，读码）

- `manifest.xml`：0.1.28，`<Capabilities />` 为空，`<Name>匠作工坊 / Artisan Workshop</Name>`，描述中英双语，`<Assemblies>` 只有 `ArtisanWorkshop.dll`。
- `src/ContainerTooltipValue.cs:69-143`：`ScopeHover` / `RewriteEstimate` 用 `CodeInstruction` 改写，`105-106` 调 `generator.DeclareLocal(...)`——与 Nexus 报告的 dynamic-code 命中点同名同类。
- 未本机验证：Rev12/Rev13 的 mod-scan 对上述现状的判定结果。

## 十二、待补信息

- **rianazirel 的版本口径**：`v1.19`、`v1.14` 是 Nexus 页面版本还是模组版本；他的游戏版本。
- **313854536 的崩溃**：`Player.log`、模组版本、共装清单。
- **Jonathon471 的误报**：哪个扫描器、是否游戏内、当前包的哈希。
- **Posts 结构**：是否还有 Bug reports 分类、是否需要登录才能看全。
