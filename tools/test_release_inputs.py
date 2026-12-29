"""Check the Artisan Workshop data used by the release build."""

import argparse
from pathlib import Path
import re
import subprocess
import sys

from build_translations import MOD_ROOT, TSV_PATH, check_lang_files, collect_active_pack_ids, validate
from flavor_catalog import check_catalog


# Static counterparts to the special recipe contracts in src/PackagingRecipe.cs.
PREFIX = "artisan_workshop_"
MACHINE_ID = PREFIX + "packaging_machine"
NATIVE_OUTPUTS = {
    "nutrifruit_seed_packet": ("nutrifruit_seed", 9, 3, 3),
    "beerCase": ("red_beer", 8, 8, 4),
    "scratcher_stack": ("scratcher", 5, 2, 2),
}
CONSUMING_RECIPES = {
    PREFIX + "restricted_chemical_pack": ("restricted_chemical", 4),
    PREFIX + "common_chemical_pack": ("common_chemical", 4),
    PREFIX + "large_water_filter": ("water_filter", 6),
    PREFIX + "self_cleaning_filter": ("water_filter_adv", 6),
    PREFIX + "hydra_purifier": ("portable_water_purifier", 6),
    PREFIX + "kotton_fabric_pack": ("kotton_fabric", 6),
    PREFIX + "hydroreed_filter_pack": ("hydroreed_filter", 7),
}
# The published 0.1.15 boxes use these saved IDs and inventory dimensions.
OLD_BOXES = {
    PREFIX + "raw_meat_pack": (10, 8),
    PREFIX + "large_fish_fillet_pack": (12, 8),
    PREFIX + "eel_fillet_pack": (8, 4),
}


def positive_int(text: str, field: str) -> int:
    if re.fullmatch(r"\s*\+?[0-9]+\s*", text):
        number = int(text)
        if 0 < number <= 2_147_483_647:
            return number
    raise ValueError(f"invalid {field}: {text!r}")


def check_packaging(table: Path) -> None:
    inputs = set()
    outputs = {MACHINE_ID}
    old_boxes = {}
    active_native = set()
    active = 0
    for number, line in enumerate(table.read_text(encoding="utf-8-sig").split("\n"), start=1):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        try:
            fields = line.split("\t")
            if not 11 <= len(fields) <= 14 or not all(fields[1:4]):
                raise ValueError("expected 11 to 14 columns and an input ID, Chinese name and English name")
            _, item, _, _, status, count, width, height, _, output, _, _, alternates, mode = (
                fields + [""] * (14 - len(fields))
            )
            if status not in ("active", "candidate", "deferred", "retired"):
                raise ValueError(f"invalid status: {status!r}")
            key = item
            if item == "wine_bottle":
                if (status != "active" or count != "12" or not re.fullmatch(
                        r"artisan_workshop_wine_(?:[0-5]|empty|counterfeit)_pack", output)):
                    raise ValueError(f"invalid wine output: {output}")
                key = output
            # A retired pack's items have a recipe of their own now.
            if status != "retired":
                if key in inputs:
                    raise ValueError(f"duplicate input ID: {item}")
                inputs.add(key)
            if mode not in ("", "grid", "food_grid", "nonfood_grid", "fresh_grid"):
                raise ValueError(f"invalid packing mode: {mode!r}")
            quantity = positive_int(count, "count") if count or (status == "active" and not mode) else 0
            area = (positive_int(width, "width") if width else 10) * (positive_int(height, "height") if height else 10)
            default_id = f"{PREFIX}{item}_pack"
            if status == "retired":
                old_boxes[output or default_id] = (int(width), int(height))
            elif alternates and not mode and item != "blank_keycard":
                if quantity != 4 or (item, alternates) not in {
                    ("smg", "shotgun"), ("handmade_pistol", "heavy_handmade_pistol")
                }:
                    raise ValueError("invalid fixed-count mixed recipe")
            if item == "blank_keycard" and (quantity != 6 or not alternates):
                raise ValueError("invalid six-card wallet")
            output = output or default_id
            if mode and (area > 36 or item in ("water_tablet", "water_test_strip")
                                      or output in NATIVE_OUTPUTS or output in CONSUMING_RECIPES):
                raise ValueError("invalid grid recipe")
            if output in NATIVE_OUTPUTS and (
                (item, quantity, int(width), int(height)) != NATIVE_OUTPUTS[output] or fields[8] or alternates
            ):
                raise ValueError(f"invalid native container: {output}")
            if output in CONSUMING_RECIPES:
                expected_item, expected_count = CONSUMING_RECIPES[output]
                if item != expected_item or (status == "active" and quantity != expected_count):
                    raise ValueError(f"{output} requires {expected_count} × {expected_item}")
            registered_ids = [output]
            if status in ("active", "retired") and output not in NATIVE_OUTPUTS and output not in CONSUMING_RECIPES and item != "lottery_ticket":
                registered_ids.append(output + "_sealed")
            for identifier in registered_ids:
                if identifier in outputs:
                    raise ValueError(f"duplicate output ID: {identifier}")
                outputs.add(identifier)
            if status == "active" and output in NATIVE_OUTPUTS:
                active_native.add(output)
            active += status == "active"
        except ValueError as error:
            raise ValueError(f"{table.name}:{number}: {error}") from None
    if active_native != NATIVE_OUTPUTS.keys():
        raise ValueError(f"Missing native recipes: {sorted(NATIVE_OUTPUTS.keys() - active_native)}")
    expected_wine = {f"{PREFIX}wine_{kind}_pack" for kind in (*range(6), "empty", "counterfeit")}
    if not expected_wine <= outputs:
        raise ValueError(f"Missing wine variants: {sorted(expected_wine - outputs)}")
    for identifier, expected in OLD_BOXES.items():
        if old_boxes.get(identifier) != expected:
            width, height = expected
            raise ValueError(f"{table.name}: keep the retired row of the saved box {identifier} with its {width}x{height} grid")
    print(f"Packaging recipes: {len(inputs)} rows, {active} active", flush=True)


# Active sealable inputs intentionally left on the full restore fallback must state why here.
UNAUDITED_SEALABLE_INPUTS = {
    "hacked_blank_keycard": "MiscItemDirectory delegates to HackedKeycardHelper.Create. Restore the saved charges on the native card.",
    "glass_shard": "MiscItemDirectory.GlassShard reapplies JUNK on load. Restore the native item for buyer checks.",
    "wine_bottle": "WineHelper attaches an inventory and restores finished bottles through onLoaded.",
}


def check_audited_buyer_factories(table: Path, checks_file: Path) -> None:
    source = checks_file.read_text(encoding="utf-8-sig")
    match = re.search(r"AuditedBuyerFactories\s*=\s*new\s+Dictionary<string,\s*MethodInfo>[^{]*\{(.*?)\};",
                      source, re.DOTALL)
    if not match:
        raise ValueError(f"{checks_file.name}: could not find AuditedBuyerFactories")
    audited = set(re.findall(r'\["([^"]+)"\]\s*=', match.group(1)))
    overlap = sorted(audited & set(UNAUDITED_SEALABLE_INPUTS))
    if overlap:
        raise ValueError(f"{checks_file.name}: unaudited exemptions also appear in AuditedBuyerFactories: {', '.join(overlap)}")

    sealable_inputs = set()
    for line in table.read_text(encoding="utf-8-sig").split("\n"):
        if not line.strip() or line.lstrip().startswith("#"):
            continue
        fields = line.split("\t")
        if len(fields) < 11:
            continue
        _, item, _, _, status, _, _, _, _, output, _, _, alternates, _ = fields + [""] * (14 - len(fields))
        # A retired pack is still read from old saves, where records can be differences from the factory.
        if status not in ("active", "retired"):
            continue
        output = output or f"{PREFIX}{item}_pack"
        if output in NATIVE_OUTPUTS or output in CONSUMING_RECIPES or item == "lottery_ticket":
            continue
        sealable_inputs.add(item)
        if alternates:
            sealable_inputs.update(part for part in alternates.split(",") if part)

    missing = sorted(sealable_inputs - audited - set(UNAUDITED_SEALABLE_INPUTS))
    if missing:
        raise ValueError(
            f"{checks_file.name}: active sealable inputs missing from AuditedBuyerFactories: {', '.join(missing)}"
        )
    print(f"Audited buyer factories: {len(audited)} registered, {len(sealable_inputs)} active sealable inputs covered",
          flush=True)


def check_self_patch_exemptions(src_dir: Path) -> None:
    checks_source = (src_dir / "SealedBuyerChecks.cs").read_text(encoding="utf-8-sig")
    exempt_types = set(re.findall(r"DeclaringType\s*!=\s*typeof\((\w+)\)", checks_source))
    allowed_postfixes = {
        (owner, m1 or m2)
        for owner, m1, m2 in re.findall(
            r"FactoryPostfix\s*=\s*AccessTools\.DeclaredMethod\(\s*typeof\((\w+)\),\s*(?:nameof\(\w+\.(\w+)\)|\"(\w+)\")",
            checks_source,
        )
    }
    allowed_prefixes = {
        (owner, m1 or m2)
        for owner, m1, m2 in re.findall(
            r"RulePrefix\s*=\s*AccessTools\.DeclaredMethod\(\s*typeof\((\w+)\),\s*(?:nameof\(\w+\.(\w+)\)|\"(\w+)\")",
            checks_source,
        )
    }

    monitored_files = (
        "SealedBuyerChecks.cs",
        "SealedBuyerPreview.cs",
        "SealedPurityChecks.cs",
        "SealedPurityExposure.cs",
        "SealedSaleEffects.cs",
        "SealedTradePermits.cs",
    )
    monitored_targets = set()
    target_pattern = re.compile(
        r"AccessTools\.(?:Declared)?Method\(\s*typeof\((\w+)\),\s*(?:nameof\((?:\w+\.)*(\w+)\)|\"(\w+)\")"
    )
    for filename in monitored_files:
        text = (src_dir / filename).read_text(encoding="utf-8-sig")
        for owner, m1, m2 in target_pattern.findall(text):
            monitored_targets.add((owner, m1 or m2))

    # Map each Harmony patch statement in non-exempt files back to its declaring class and callback name.
    patch_stmt_pattern = re.compile(
        r"\.Patch\(\s*AccessTools\.(?:Declared)?Method\(\s*typeof\((\w+)\),\s*(?:nameof\((?:\w+\.)*(\w+)\)|\"(\w+)\")(.*?)\);",
        re.DOTALL,
    )
    missing = []
    verified = 0
    for cs_file in sorted(src_dir.glob("*.cs")):
        text = cs_file.read_text(encoding="utf-8-sig")
        class_match = re.search(r"class\s+(\w+)", text)
        declaring_class = class_match.group(1) if class_match else cs_file.stem
        if declaring_class in exempt_types:
            continue
        for target_type, m1, m2, tail in patch_stmt_pattern.findall(text):
            target = (target_type, m1 or m2)
            if target not in monitored_targets:
                continue
            verified += 1
            hook_pattern = r"(?:new\s+HarmonyMethod\(\s*typeof\(\w+\)\s*,\s*|[\w.]+\(\s*)(?:nameof\((?:\w+\.)*(\w+)\)|\"(\w+)\")"
            postfix_match = re.search(r"postfix:\s*" + hook_pattern, tail)
            prefix_match = re.search(r"prefix:\s*" + hook_pattern, tail)
            has_transpiler_or_finalizer = bool(re.search(r"\b(transpiler|finalizer)\s*:", tail))
            postfix_cb = (postfix_match.group(1) or postfix_match.group(2)) if postfix_match else None
            prefix_cb = (prefix_match.group(1) or prefix_match.group(2)) if prefix_match else None
            ok = not has_transpiler_or_finalizer and (postfix_cb is not None or prefix_cb is not None)
            if postfix_cb is not None and (declaring_class, postfix_cb) not in allowed_postfixes:
                ok = False
            if prefix_cb is not None and (declaring_class, prefix_cb) not in allowed_prefixes:
                ok = False
            if not ok:
                callback = postfix_cb or prefix_cb or "?"
                missing.append(
                    f"{cs_file.name}: patches {target_type}.{target[1]} via {declaring_class}.{callback} "
                    f"without an exemption in SealedBuyerChecks.cs"
                )
    if missing:
        raise ValueError("Unexempted self-patch on monitored sealed-trade target:\n" + "\n".join(missing))
    print(f"Self-patch exemptions: {verified} Workshop factory/rule patches verified", flush=True)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, required=True, help="Game resources.assets used for inventory layouts")
    args = parser.parse_args()
    try:
        check_packaging(TSV_PATH)
        check_audited_buyer_factories(TSV_PATH, MOD_ROOT / "src" / "SealedBuyerChecks.cs")
        check_self_patch_exemptions(MOD_ROOT / "src")
        validate()
        check_lang_files(collect_active_pack_ids())
        check_catalog()
    except (OSError, ValueError, KeyError) as error:
        parser.exit(1, f"{error}\n")
    sys.stdout.flush()
    result = subprocess.run([sys.executable, "-B", str(MOD_ROOT / "tools" / "generate_grid_packing_templates.py"),
                             "--check", "--assets", str(args.assets)], check=False)
    raise SystemExit(result.returncode)


if __name__ == "__main__":
    main()
