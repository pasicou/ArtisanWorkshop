# 匠作工坊 / Artisan Workshop

[![代码许可 MIT](https://img.shields.io/badge/Code-MIT-green)](LICENSE)
[![原创美术许可 CC BY-NC 4.0](https://img.shields.io/badge/Artwork-CC_BY--NC_4.0-blue)](ASSETS.md)

> *Probably Stolen* 的 Harmony 模组（ID：`artisan_workshop`，Steam 创意工坊条目：`3844812991`）。
>
> 程序代码与美术素材分别授权。复用游戏图标或指南插图前，请先阅读[美术素材许可](ASSETS.md)。

[玩家反馈清单](玩家反馈清单.md) 汇总待复现的问题、验证进度和功能建议。

## 许可证 / License

- **程序代码**：本项目的原创源码、构建脚本、辅助工具及配套技术文档采用 [MIT License](LICENSE)。Catoverflow 已同意将此前贡献的代码一并按 MIT 许可发布。欢迎复用或修改，分发时请保留版权和许可声明。
- **美术素材**：Pasicou 有权授权的原创美术采用 [CC BY-NC 4.0](LICENSE-CC-BY-NC-4.0)。欢迎非商业使用与改编，详见[适用范围和署名示例](ASSETS.md)。
- **游戏及第三方内容**：上述许可不覆盖 *Probably Stolen* 原有素材及其他第三方权利。未明确授权的内容请先向权利人确认。

## 简介

- 新增「打包机」整理散货，当前内置 147 款包装配方（支持开窗取放、双击拆包、满度差分贴图、容量倍率与硬核模式）。
- 扩充化学制剂成型机工坊整包制作、咖啡、药品制作、大型滤水器、炉渣回收、自动打包与饲料分配机/搅拌机/自动售货机等原版系统兼容。
- 内置九语词条（`zh-cn` / `en-us` / `fr` / `de` / `ja` / `pl` / `ru` / `es` / `ptbr`）与原生书本《匠作工坊指南》。
- 模组运行权限保持 `<Capabilities />` 为空（零权限声明）。

## 目录结构

| 路径 | 说明 |
|---|---|
| `src/` | 全部 C# 源码（100% 自包含） |
| `resources/` | 物品贴图（`Textures/`）、指南书页图（`Paper/`）、配方表（`packaging.tsv`）、混装模板（`grid-packing-templates.tsv`）与九语词条（`lang/`） |
| [物品风味文本清单](物品风味文本清单.md) | [#50](https://github.com/pasicou/ArtisanWorkshop/issues/50) 投稿与进度，见[维护和九语接入](项目入口.md#风味文本) |
| `build.ps1` | 独立编译与运行包构建脚本 |
| `manifest.xml` | 模组清单（版本号、ID、权限声明） |
| `tools/` | 翻译生成（`build_translations.py`、`guide_translations.py`）、混装模板生成（`generate_grid_packing_templates.py`）与指南出图脚本 |
| `项目入口.md` / `HANDOFF.md` / `当前待办.md` | 设计说明、版本交接与待办清单 |

## 环境要求与构建

本模组基于游戏原生 Unity 2021.3.45 / Mono + HarmonyLib（无 BepInEx），构建依赖：

1. 已安装 *Probably Stolen* 游戏本体（读取 `Probably Stolen_Data\Managed` 中的游戏与 Unity/Harmony DLL）。
2. 已安装 **PowerShell 7 (`pwsh`)**（`build.ps1` 直接调用 Roslyn `Microsoft.CodeAnalysis.CSharp` 编译，无需安装 Visual Studio）。

在仓库根目录执行：

```powershell
pwsh -NoProfile -File .\build.ps1 -GamePath "D:\Program Files\Steam\steamapps\common\Probably Stolen"
```

- 请将 `-GamePath` 替换为本机实际的游戏安装目录。
- 默认构建产物输出到 `dist\ArtisanWorkshop\`（也可通过 `-OutputPath` 指定自定义输出目录）。
- `dist/` 与 `*.dll` 已在 `.gitignore` 中忽略，请勿提交编译产物。

## 安装与验证

1. 将构建生成的 `dist\ArtisanWorkshop` 整个目录复制到游戏的本地 Mods 目录中，启动游戏并在 Mod 列表中启用。
2. 修改代码后，建议在游戏内打开 `F8` 控制台执行 `mod-scan artisan_workshop`，确认权限扫描仍为空（无新增 `<Capabilities />` 需求）。
3. 遵循游戏 Mod 安全规范：读写模组文件优先走 `ModHelper.ReadModFileText` / `ReadModDataFileText`，协程走 `ModHelper.StartCoroutine`，`Harmony.UnpatchAll` 限定自身 ID。

## 协作说明与辅助脚本边界

- **日常代码与翻译开发（完全独立）**：
  - `src/*.cs`、`resources/*`、`build.ps1`、`tools/build_translations.py`、`tools/guide_translations.py` 均无外部目录依赖。
  - `tools/generate_grid_packing_templates.py` 可通过 `--assets "<游戏路径>\Probably Stolen_Data\resources.assets"` 独立运行。
- **仅在主作者总工作区使用的文件**（独立克隆仓库中路径不可用，日常写代码不需要运行）：
  - `tools/build_workshop_guide.ps1`：用于重绘指南拼合插图，依赖父工作区的原版解包素材目录。
  - `WorkshopRelease.psd1`：用于主作者本地生成 Steam 创意工坊发布包。
  - `HANDOFF.md` / `项目入口.md` / `当前待办.md` 中部分指向 `../docs/` 或其他模组的相对链接在独立仓库中无法跳转，不影响阅读正文。
- **分支协作建议**：建议从 `main` 创建功能分支开发，完成后提交 Pull Request 合并，避免直接覆盖 `main`。
