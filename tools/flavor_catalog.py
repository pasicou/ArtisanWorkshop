"""Developer-only inventory and workflow for Artisan Workshop flavor text (#50)."""
import argparse
from collections import Counter
from dataclasses import dataclass
import json
import re
import sys

from build_translations import (BOOKS_DIR, LOCALES, MOD_ROOT, PACK_NAMES, SRC_DIR, STRINGS,
                                TSV_PATH, check_lang_files, collect_active_pack_ids, validate)

CATALOG = MOD_ROOT / "物品风味文本清单.md"
PREFIX = "artisan_workshop_"
TODO, DRAFT, READY, LIVE, SKIP = "⚪ 待创作", "🟡 候选", "🔵 已定稿", "🟢 已实装", "⚫ 暂不编写"
STATES = (TODO, DRAFT, READY, LIVE, SKIP)
HEADER = "| 物品 | 状态 | 中文风味文本 | 来源 | 稳定 ID |"
SPECIAL = "原版产物、借用原版物品和纸品"
LEGACY = "旧档兼容包装"
INTRO = """# 物品风味文本清单

[投稿与讨论 #50](https://github.com/pasicou/ArtisanWorkshop/issues/50) · [维护和九语接入](项目入口.md#风味文本)

按 ID 查找，同一包装的普通版和密封版共用一行。只编辑状态、中文风味文本和来源，保留 ID。每行一条，竖线写成 &#124;。备选稿和讨论留在 Issue，来源可链接到具体评论。

⚪ 待创作 · 🟡 候选 · 🔵 已定稿（待翻译或接入） · 🟢 已实装（已接入九语和代码） · ⚫ 暂不编写

原版产物、纸品和旧档包装单列备查。带冒号的是清单专用标识，不能用作原版物品 ID。暂缓配方未注册，不占创作名额。
"""


@dataclass(frozen=True)
class Item:
    group: str
    name: str


@dataclass(frozen=True)
class Row:
    name: str
    state: str
    text: str
    source: str


def code(file):
    return (SRC_DIR / (file + ".cs")).read_text(encoding="utf-8-sig")


def fixed_ids():
    """Read direct visit calls, rejecting new expressions we cannot resolve."""
    calls = re.findall(r"\bvisit\s*\(\s*([^,]+),", code("ModEntry"))
    if not {"recipe.OutputId", "recipe.SealedOutputId"} <= set(calls):
        raise ValueError("包装注册入口有变化，请核对清单扫描规则")
    for expr in calls:
        if expr in ("recipe.OutputId", "recipe.SealedOutputId"):
            continue
        cls, field = expr.strip().split(".")
        match = re.search(rf'const string {field}\s*=\s*(ModEntry\.Id\s*\+\s*)?"(\w+)";', code(cls))
        if not match:
            raise ValueError(f"无法识别物品注册 {expr}，请核对清单扫描规则")
        yield ("artisan_workshop" if match[1] else "") + match[2]


def inventory():
    items = {}
    active = iter(collect_active_pack_ids())
    for line in TSV_PATH.read_text(encoding="utf-8-sig").splitlines()[1:]:
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if cols[4] == "active":
            uid = next(active)
            group = cols[0] if uid.startswith(PREFIX) else SPECIAL
            name = PACK_NAMES[uid]["zh-cn"]
        elif cols[4] == "retired":
            uid = cols[9] or PREFIX + cols[1] + "_pack"
            group, name = LEGACY, cols[11] or "成组" + cols[2]
        else:
            continue
        if uid in items:
            raise ValueError(f"重复配方产物 {uid}")
        items[uid] = Item(group, name)

    names = {"slag_recovery_chip": "slag_chip", "common_chemical_pack": "common_chem_pack",
             "restricted_chemical_pack": "restricted_chem_pack"}
    for uid in fixed_ids():
        short = uid.removeprefix(PREFIX)
        key = "item_" + names.get(short, short) + "_name"
        name = STRINGS[key][1]["zh-cn"]
        if uid in items and items[uid].name != name:
            raise ValueError(f"物品与配方名称不一致 {uid}: {items[uid].name} / {name}")
        items.setdefault(uid, Item("独立物品与设备", name))

    # Registered as a family, with the grade localized by the game.
    water = code("WaterRations")
    names = re.search(r'Names = \{ ([^}]+) \}', water)
    if not names or "WaterRations.Register(visit)" not in code("ModEntry"):
        raise ValueError("请核对水配给注册入口")
    grades = dict(pure="纯水", high="优质水", base="基础水", ghost="幽灵水", rust="铁锈水", gutter="沟渠水")
    keys = re.findall(r'"(\w+)"', names[1])
    if keys != list(grades):
        raise ValueError("请核对水配给档次")
    for key, grade in grades.items():
        name = STRINGS["item_sealed_water_name"][1]["zh-cn"].format(grade)
        items[PREFIX + "water_ration_" + key] = Item("独立物品与设备", name)

    # These use native factories or paper registration, not VisitItemFactories.
    guide = json.loads((BOOKS_DIR / "zh-cn/workshop_guide.json").read_text(encoding="utf-8-sig"))
    guide_id = re.search(r'const string Id = "(\w+)";', code("WorkshopGuide"))
    if not guide_id or 'Loc.Get("item_large_alcohol_bottle_name"' not in code("ChemicalSupplies"):
        raise ValueError("手册或酒精瓶入口有变化，请核对清单映射")
    items[guide_id[1]] = Item(SPECIAL, guide["item"]["name"])
    items["variant:large_alcohol_bottle"] = Item(SPECIAL, STRINGS["item_large_alcohol_bottle_name"][1]["zh-cn"])
    notes = {"note_zyanide_body": "山奈德片", "note_birth_control_body": "避孕药"}
    if set(re.findall(r'"(note_\w+_body)"', code("RecipeNotes"))) != notes.keys():
        raise ValueError("配方纸条有变化，请更新清单映射")
    for key, title in notes.items():
        items["note:" + key] = Item(SPECIAL, STRINGS["item_formula_note_name"][1]["zh-cn"].format(title))
    return items


def read_rows(content):
    rows = {}
    for line in content.splitlines():
        if not line.startswith("|") or line in (HEADER, "|---|---|---|---|---|"):
            continue
        fields = [s.strip() for s in line.split("|")]
        if len(fields) != 7 or fields[0] or fields[-1] or not re.fullmatch(r"`[\w:.-]+`", fields[5]):
            raise ValueError(f"清单行格式错误: {line}")
        uid = fields[5][1:-1]
        row = Row(*fields[1:5])
        if uid in rows or row.state not in STATES:
            raise ValueError(f"重复 ID 或未知状态: {uid} {row.state}")
        if bool(row.text) != (row.state in (DRAFT, READY, LIVE)):
            raise ValueError(f"状态和中文正文不符: {uid}")
        rows[uid] = row
    return rows


def render(items, rows):
    groups = sorted(set(i.group for i in items.values()), key=lambda g: (g in (LEGACY, SPECIAL), g))
    lines = [INTRO]
    for group in groups:
        lines.extend([f"## {group}", "", HEADER, "|---|---|---|---|---|"])
        for uid, item in items.items():
            if item.group != group:
                continue
            state = SKIP if group in (LEGACY, SPECIAL) else TODO
            row = rows.get(uid, Row(item.name, state, "", ""))
            lines.append(f"| {item.name} | {row.state} | {row.text} | {row.source} | `{uid}` |")
        lines.append("")
    return "\n".join(lines)


def flavor_key(uid):
    return "item_" + uid.removeprefix(PREFIX) + "_flavor"


def check_rows(items, rows, content):
    missing = items.keys() - rows.keys()
    extra = rows.keys() - items.keys()
    renamed = {uid: (rows[uid].name, items[uid].name) for uid in rows.keys() & items.keys()
               if rows[uid].name != items[uid].name}
    if missing or extra or renamed:
        raise ValueError(f"清单缺项 {sorted(missing)}，多余 {sorted(extra)}，改名 {renamed}")
    if content != render(items, rows):
        raise ValueError("分组、顺序或表格结构已变化，请核对差异后运行 --sync")


def check_live(rows):
    live = {flavor_key(uid): row for uid, row in rows.items() if row.state == LIVE}
    keys = {key for key in STRINGS if key.endswith("_flavor")}
    bindings = set()
    for path in SRC_DIR.glob("*.cs"):
        source = path.read_text(encoding="utf-8-sig")
        bindings.update(re.findall(r'^\s*\w+\.flavorText\s*=\s*Loc\.Get\(\s*"(item_\w+_flavor)"', source, re.M))
    if keys != live.keys() or bindings != live.keys():
        raise ValueError(f"已实装与词条差异 {sorted(keys ^ live.keys())}，与代码绑定差异 {sorted(bindings ^ live.keys())}")
    for key, row in live.items():
        group, texts = STRINGS[key]
        if group != "items" or texts["zh-cn"] != row.text.replace("&#124;", "|"):
            raise ValueError(f"清单中文或词条分组不一致: {key}")
        missing = [loc for loc in LOCALES if not texts.get(loc, "").strip()]
        if missing:
            raise ValueError(f"{key} 缺少译文 {missing}")


def check_catalog():
    content = CATALOG.read_text(encoding="utf-8-sig")
    rows = read_rows(content)
    check_rows(inventory(), rows, content)
    check_live(rows)
    counts = Counter(row.state for row in rows.values())
    print(f"Flavor catalog: {len(rows)} entries, {counts[LIVE]} live, {counts[READY]} ready, "
          f"{counts[DRAFT]} draft, {counts[TODO]} pending, {counts[SKIP]} skipped")
    for uid, row in rows.items():
        if row.state == READY:
            print(f"Ready for localization: {uid}")
    return rows


def sync():
    content = CATALOG.read_text(encoding="utf-8-sig")
    rows = read_rows(content)
    items = inventory()
    removed = rows.keys() - items.keys()
    if removed:
        raise ValueError(f"已移除或更换 ID，请先人工迁移文案和来源: {sorted(removed)}")
    # Do not overwrite unrecognized prose or malformed rows when refreshing names.
    if not content.startswith(INTRO) or any(
            line and not line.startswith(("|", "## ")) for line in content[len(INTRO):].splitlines()):
        raise ValueError("清单有额外文字，请先核对后再同步")
    updated = render(items, rows)
    if content != updated:
        CATALOG.write_text(updated, encoding="utf-8", newline="\n")
    print(f"Catalog synced: {len(items)} entries")


def export_ready(rows):
    return {flavor_key(uid): {loc: row.text.replace("&#124;", "|") if loc == "zh-cn" else ""
                              for loc in LOCALES}
            for uid, row in rows.items() if row.state == READY}


def quote(text):
    return json.dumps(text, ensure_ascii=False)


def snippets(rows, translated):
    ready = export_ready(rows)
    if not isinstance(translated, dict) or not translated:
        raise ValueError("没有待接入的定稿")
    core, ptbr, bindings = [], [], []
    for key, locs in translated.items():
        if key not in ready or not isinstance(locs, dict) or locs.get("zh-cn") != ready[key]["zh-cn"]:
            raise ValueError(f"不在定稿清单或中文已变更: {key}")
        if locs.keys() != set(LOCALES):
            raise ValueError(f"{key} 语言不匹配: {sorted(locs.keys() ^ set(LOCALES))}")
        for loc, text in locs.items():
            if (not isinstance(text, str) or not text.strip() or "\r" in text or "\n" in text
                    or r"\n" in text or re.search(r"\{\d+\}", text)):
                raise ValueError(f"{key} [{loc}] 请填写有效的单行风味文本")
        core.append(f'    "{key}": ("items", {{')
        core.extend(f'        "{loc}": {quote(locs[loc])},' for loc in LOCALES if loc != "ptbr")
        core.append("    }),")
        ptbr.append(f'  "{key}": {quote(locs["ptbr"])},')
        bindings.append(f'item.flavorText = Loc.Get("{key}", {quote(locs["zh-cn"])}, {quote(locs["en-us"])});')
    return "\n".join(["# tools/build_translations.py — STRINGS", *core,
                      "\n# tools/ptbr.json", *ptbr, "\n# C# — adapt item and factory scope", *bindings])


def main():
    if not sys.stdout.isatty():
        sys.stdout.reconfigure(encoding="utf-8")
    if not sys.stderr.isatty():
        sys.stderr.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group()
    action.add_argument("--sync", action="store_true", help="Refresh catalog names and add new rows")
    action.add_argument("--export", metavar="FILE", help="Export ready rows to a new JSON translation worksheet")
    action.add_argument("--snippets", metavar="FILE", help="Print reviewable source fragments from completed JSON")
    args = parser.parse_args()
    try:
        if args.sync:
            sync()
            return
        if args.snippets:
            content = CATALOG.read_text(encoding="utf-8-sig")
            rows = read_rows(content)
            check_rows(inventory(), rows, content)
            with open(args.snippets, encoding="utf-8-sig") as source:
                print(snippets(rows, json.load(source)))
            return
        rows = check_catalog()
        if args.export:
            ready = export_ready(rows)
            with open(args.export, "x", encoding="utf-8") as target:
                json.dump(ready, target, ensure_ascii=False, indent=2)
            print(f"Exported {len(ready)} ready texts")
            return
        validate()
        check_lang_files(collect_active_pack_ids())
    except (ValueError, KeyError, OSError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
