# 匠作工坊包装兼容 API v1

给需要识别工坊包装、查询打包机配方候选或统计包内物品的 Probably Stolen 模组使用。接口通过游戏原生 `ModHelper.Lookup<T>` 获取，提供方 ID 为 `artisan_workshop`。调用方可以只引用游戏程序集，并将工坊作为可选依赖。[官方模组指南](https://github.com/dragonpan2/probably-stolen-modding/blob/main/ModdingGuide.zh-CN.md#依赖另一个模组)

在游戏主线程按需查询，例如处理已载入的物品时。游戏可能先加载调用方，启动时查不到服务可以在实际需要时重查。工坊完成素材或物品目录初始化后才有配方数据。游戏与工坊版本是否提供服务，以 `Lookup` 的返回值为准。

| 服务键 | 委托类型 | 返回值 |
| --- | --- | --- |
| `packaging.primary-input.v1` | `Func<string, string>` | 传入成品 ID，返回活动配方的主料 ID。普通、密封和旧成品 ID 都沿用配方索引。未知 ID、配方未就绪或工坊停用时返回 `null`。 |
| `packaging.outputs.v1` | `Func<string, string[]>` | 传入原料 ID 或源容器 ID，返回去重并按 ID 排序的当前普通和密封成品候选。结果包括主料、替代料和源容器匹配，具体物品是否可投料仍取决于其分类、标签、容器内容和机器设置。配方未就绪或工坊停用时返回 `null`，已就绪但无匹配时返回空数组。 |
| `packaging.contents.v1` | `Func<GameItem, IReadOnlyDictionary<string, long>>` | 传入包的物品实例，返回其直接内货按物品 ID 汇总的单位数。可读取的空包返回空字典。传入 `null`、普通原版容器、消耗式成品、无法解析的载荷，或处于读档解码中、工坊已停用时返回 `null`。 |
| `packaging.fill.ratio.v1` | `Func<GameItem, double?>` | 通用于可读取的工坊包。返回 `0.0` 到 `1.0` 的装填比例，空包为 `0.0`，超出配方容量时显示为 `1.0`。按百分比显示时乘以 100。 |
| `packaging.fill.items.v1` | `Func<GameItem, (int Used, int Capacity)?>` | 固定件数配方。当前直接物品堆数与配方满包件数，一个物品堆占一件。 |
| `packaging.fill.cells.v1` | `Func<GameItem, (int Used, int Capacity)?>` | 按格配方。当前占格与包装总格数。 |
| `packaging.buyer-check.exact.v1` | `Action<string, bool>` | 传入调用方模组 ID 和开关。密封包里只在同一纯度等级内有差异（纯度数值、各成分含量）的化学成品记录，默认共用一次顾客检查。顾客规则会读取精确纯度或含量的模组传入 `true` 后，每条记录各自检查，传入 `false` 撤销。只影响顾客收购检查，记录的保存和拆包不变。 |

例如普通与密封桶装荧光果的成品 ID `artisan_workshop_wine_berry_pack`、`artisan_workshop_wine_berry_pack_sealed` 都对应主料 `wine_berry`。查询某一桶当前装了几颗，应传该桶实例读取内货。相同 ID 的堆按单位数合计，内货若也是容器，只计入它自身。返回值是调用时的快照，可以在物品变化后重新读取。

实例查询覆盖工坊普通包、带 v1 或 v2 载荷的工坊密封包、活动配方的空密封外壳，以及带工坊生产标记且只有一个内货网格的原版营养果种子包和红魔鬼啤酒箱。原版来源的 `nutrifruit_seed_packet` 和 `beerCase` 也共享配方 ID，因此成品 ID 查询只能确认关联配方，实例查询可以区分来源。

固定配方的 `3 / 8 件` 和混装的 `33 / 36 格` 都可用比例接口显示，分别约为 37.5% 和 91.7%。按格普通包读取原版库存，旧普通箱返回自身的可用格数。按格密封包读取存档记录的实际占格，并使用现行配方容量。较早的密封记录若没保存格数或形状，格数与比例均返回 `null`，内货查询仍可用。固定件数普通包手动加入额外内货时，件数明细仍返回实际值。类型不适用、无法读取、读档中或工坊停用时返回 `null`。比例表示容量占用，混装 `33 / 36 格` 已经达到九成的出货门槛。

内货与满度查询只读取已有库存或载荷。密封载荷解码为记录，查询过程中不会创建和销毁物品、写存档或调用拆包逻辑。

## 调用示例

```csharp
using System;
using System.Collections.Generic;

static class WorkshopApiExample
{
    private const string Workshop = "artisan_workshop";

    internal static string GetPrimaryInput(string productId)
    {
        var query = ModHelper.Lookup<Func<string, string>>(Workshop, "packaging.primary-input.v1");
        return query?.Invoke(productId);
    }

    internal static string[] GetProductCandidates(string inputId)
    {
        var query = ModHelper.Lookup<Func<string, string[]>>(Workshop, "packaging.outputs.v1");
        return query?.Invoke(inputId);
    }

    internal static bool TryGetContents(GameItem item, out IReadOnlyDictionary<string, long> contents)
    {
        var query = ModHelper.Lookup<Func<GameItem, IReadOnlyDictionary<string, long>>>(
            Workshop, "packaging.contents.v1");
        contents = query?.Invoke(item);
        return contents != null;
    }

    internal static double? GetFillRatio(GameItem item)
    {
        var query = ModHelper.Lookup<Func<GameItem, double?>>(Workshop, "packaging.fill.ratio.v1");
        return query?.Invoke(item);
    }

    internal static (int Used, int Capacity)? GetFillItems(GameItem item)
    {
        var query = ModHelper.Lookup<Func<GameItem, (int Used, int Capacity)?>>(Workshop, "packaging.fill.items.v1");
        return query?.Invoke(item);
    }

    internal static (int Used, int Capacity)? GetFillCells(GameItem item)
    {
        var query = ModHelper.Lookup<Func<GameItem, (int Used, int Capacity)?>>(Workshop, "packaging.fill.cells.v1");
        return query?.Invoke(item);
    }
}
```

`Lookup` 返回 `null` 或查询无结果时，调用方可继续自己的常规物品处理。内容查询返回空字典时，该物品是可读的空包。调用方可以独立选择所需服务键。

## 原版依据与验证

- 游戏正式版 Steam Build `26525552` 的 `ModHelper.Expose` 按模组 ID 与键登记服务，`Lookup<T>` 按签名取出服务并核对提供方能力，`ModLoader.StopRunningMod` 在停用时清除该模组的服务。工坊在启用时登记并在停用时撤销，原先取到的委托在工坊停用后也返回 `null`。清单使用空能力列表。open-beta Build `27211094` 的原版反编译快照有相同的服务签名。
- 工坊沿用现行配方表和原版库存读取路径。普通包读取已登记的子库存，密封包读取既有载荷，工坊产出的营养果种子包和红魔鬼啤酒箱沿用打包机识别的单一原版网格。查询只返回 ID 与计数快照。[服务实现](src/PackagingApi.cs) · [配方索引](src/PackagingRecipe.cs) · [内容读取](src/PackContentsView.cs)
- 正式版已通过编译、游戏程序集引用检查、离线权限检查和原版锚点检查。待在游戏中与调用方共装验收。[用例](回归用例.md#包装兼容-api)
