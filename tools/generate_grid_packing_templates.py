"""Build the mixed-size packing table from Probably Stolen's original atlas mip data."""

import argparse
import base64
from dataclasses import dataclass
from pathlib import Path
import sys
from time import perf_counter


PROJECT = Path(__file__).resolve().parents[1]
RESOURCES = PROJECT / "resources"
TEMPLATE_FILE = RESOURCES / "grid-packing-templates.tsv"
VERSION = "# grid-packing-templates v1"
GRID_SIZE = 16
SPRITES = {
    "raw_meat": ("items_food", ("raw_meat",)),
    "small_raw_meat": ("items_food", ("small_raw_meat",)),
    "large_fish_fillet": ("items_aquaculture", ("meat_fish_large4",)),
    "fish_fillet": ("items_aquaculture", ("meat_fish4",)),
    "small_fish_fillet": ("items_aquaculture", ("meat_fish_small4",)),
    "tiny_fish_fillet": ("items_aquaculture", ("meat_fish_tiny4",)),
    "eel_fillet": ("items_aquaculture", ("meat_eel_small",)),
    "small_eel_fillet": ("items_aquaculture", ("meat_eel_tiny",)),
    "nutrifruit": ("items_hydroponic_plant", ("nutrifruit_s", "nutrifruit", "nutrifruit_l", "nutrifruit_xl")),
    "fillerweed": ("items_hydroponic_plant", ("fillerweed_s", "fillerweed")),
    "kotton_fiber": ("items_hydroponic_plant", ("kotton_plant_s", "kotton_plant", "kotton_plant_l")),
    "dream_cap": ("items_hydroponic_plant", ("dream_cap_s", "dream_cap", "dream_cap_l")),
    "meal_cap": ("items_hydroponic_plant", ("meal_cap_s", "meal_cap", "meal_cap_l")),
}


@dataclass(frozen=True)
class Shape:
    width: int
    cells: str

    @property
    def height(self):
        return len(self.cells) // self.width

    @property
    def area(self):
        return self.cells.count("1")

    @property
    def descriptor(self):
        return f"{self.width}:{self.cells}"


def read_shapes(assets):
    sys.path.insert(0, str(PROJECT.parent / "tools" / "pyenv"))
    import UnityPy

    wanted = {(atlas, name) for atlas, variants in SPRITES.values() for name in variants}
    names = {name for _, name in wanted}
    env = UnityPy.load(str(assets))
    atlas_data = {}
    shapes = {}
    for obj in env.objects:
        if obj.type.name != "Sprite":
            continue
        sprite = obj.read()
        if sprite.m_Name not in names:
            continue
        texture = sprite.m_RD.texture.read()
        key = (texture.m_Name, sprite.m_Name)
        if key not in wanted:
            continue
        if key in shapes:
            raise ValueError(f"Duplicate sprite {key}")
        rect = sprite.m_Rect
        dimensions = (rect.x, rect.y, rect.width, rect.height)
        if any(value % GRID_SIZE for value in dimensions) or sprite.m_RD.textureRect != rect:
            raise ValueError(f"Unexpected sprite rectangle for {key}: {rect}")
        if texture.m_Name not in atlas_data:
            # RGBA32 standard mip chain, with rows stored bottom-up in the asset.
            if texture.m_TextureFormat != 4 or texture.m_MipCount <= 4:
                raise ValueError(f"Expected RGBA32 with mip 4 for {key}")
            offset = 4 * sum((texture.m_Width >> mip) * (texture.m_Height >> mip) for mip in range(4))
            width, height = texture.m_Width >> 4, texture.m_Height >> 4
            pixels = texture.get_image_data()[offset:offset + 4 * width * height]
            if len(pixels) != 4 * width * height:
                raise ValueError(f"Incomplete mip 4 for {key}")
            atlas_data[texture.m_Name] = (width, height, pixels[3::4])
        atlas_width, atlas_height, alpha = atlas_data[texture.m_Name]
        x, y, width, height = (int(value) // GRID_SIZE for value in dimensions)
        if x < 0 or y < 0 or width < 1 or height < 1 or x + width > atlas_width or y + height > atlas_height:
            raise ValueError(f"Out-of-bounds mip 4 rectangle for {key}")
        cells = "".join(
            "1" if alpha[(y + height - 1 - row) * atlas_width + x + column] else "0"
            for row in range(height) for column in range(width)
        )
        shape = Shape(width, cells)
        if not shape.area:
            raise ValueError(f"Empty sprite {key}")
        shapes[key] = shape
    return {item: {shapes[atlas, name] for name in variants} for item, (atlas, variants) in SPRITES.items()}


def read_recipes(shapes):
    recipes = {}
    for line in (RESOURCES / "packaging.tsv").read_text(encoding="utf-8-sig").splitlines():
        fields = line.split("\t")
        if len(fields) < 14 or fields[4] != "active" or not any(fields[13:]):
            continue
        items = [fields[1], *fields[12].split(",")] if fields[12] else [fields[1]]
        kinds = set().union(*(shapes[item] for item in items))
        recipes[fields[1]] = (int(fields[6]), int(fields[7]), tuple(sorted(
            kinds, key=lambda shape: (-shape.area, shape.descriptor)
        )))
    return recipes


def combinations(areas, capacity):
    def counts(remaining, kind):
        if kind == len(areas):
            if remaining == 0:
                yield ()
            return
        area = areas[kind]
        for count in range(remaining // area, -1, -1):
            for tail in counts(remaining - count * area, kind + 1):
                yield (count, *tail)

    for fill in range(capacity, (capacity * 9 + 9) // 10 - 1, -1):
        yield from counts(fill, 0)


def placement_options(width, height, shapes):
    by_cell = [[] for _ in range(width * height)]
    for kind, shape in enumerate(shapes):
        seen = set()
        for transform in range(8):
            w, h = shape.width, shape.height
            rotation = transform & 3
            points = []
            for cell, occupied in enumerate(shape.cells):
                if occupied == "0":
                    continue
                x, y = cell % w, cell // w
                if transform & 4:
                    x = w - 1 - x
                # GridShape.ForwardTransform, with the origin applied below.
                x, y = ((x, y), (y, w - 1 - x), (w - 1 - x, h - 1 - y), (h - 1 - y, x))[rotation]
                points.append((x, y))
            if rotation & 1:
                w, h = h, w
            for y in range(height - h + 1):
                for x in range(width - w + 1):
                    bits = [(y + dy) * width + x + dx for dx, dy in points]
                    mask = sum(1 << bit for bit in bits)
                    if mask in seen:
                        continue
                    seen.add(mask)
                    for bit in bits:
                        by_cell[bit].append((kind, y * width + x, transform, mask))
    return by_cell


def solve(by_cell, counts, holes):
    failed = set()
    remaining = list(counts)
    layout = []

    def search(covered, left, holes):
        if left == 0:
            return True
        state = (covered, tuple(remaining))
        if state in failed:
            return False
        first = ~covered & (covered + 1)
        for kind, position, transform, mask in by_cell[first.bit_length() - 1]:
            if remaining[kind] == 0 or covered & mask:
                continue
            remaining[kind] -= 1
            layout.append((kind, position, transform))
            if search(covered | mask, left - 1, holes):
                return True
            layout.pop()
            remaining[kind] += 1
        if holes and search(covered | first, left, holes - 1):
            return True
        failed.add(state)
        return False

    return layout if search(0, sum(counts), holes) else None


def encode_table(width, height, shapes):
    capacity = width * height
    areas = tuple(shape.area for shape in shapes)
    by_cell = placement_options(width, height, shapes)
    records = bytearray()
    for counts in combinations(areas, capacity):
        fill = sum(count * area for count, area in zip(counts, areas))
        layout = solve(by_cell, counts, capacity - fill)
        records.extend((*counts, int(layout is not None)))
        if layout is not None:
            for _, position, transform in sorted(layout, key=lambda entry: entry[0]):
                records.extend((position, transform))
    return records


def validate_layout(width, height, shapes, placements):
    occupied = set()
    for kind, position, transform in placements:
        shape = shapes[kind]
        x, y = position % width, position // width
        w, h = shape.width, shape.height
        rotation = transform & 3
        gw, gh = (h, w) if rotation & 1 else (w, h)
        if x + gw > width or y + gh > height or not 0 <= transform <= 7:
            raise ValueError("Placement leaves the box")
        for dy in range(gh):
            for dx in range(gw):
                # Independently check the resulting cells using GridShape.InverseTransform.
                sx, sy = ((dx, dy), (w - 1 - dy, dx), (w - 1 - dx, h - 1 - dy), (dy, h - 1 - dx))[rotation]
                if transform & 4:
                    sx = w - 1 - sx
                if shape.cells[sy * w + sx] == "0":
                    continue
                cell = (x + dx, y + dy)
                if cell in occupied:
                    raise ValueError("Overlapping placements")
                occupied.add(cell)


def validate_table(width, height, shapes, records):
    offset = 0
    feasible = 0
    areas = tuple(shape.area for shape in shapes)
    for counts in combinations(areas, width * height):
        end = offset + len(shapes)
        if tuple(records[offset:end]) != counts:
            raise ValueError(f"Missing or out-of-order counts: {counts}")
        status = records[end]
        offset = end + 1
        if status == 0:
            continue
        if status != 1:
            raise ValueError("Unknown layout status")
        placements = []
        for kind, count in enumerate(counts):
            for _ in range(count):
                position, transform = records[offset:offset + 2]
                placements.append((kind, position, transform))
                offset += 2
        validate_layout(width, height, shapes, placements)
        feasible += 1
    if offset != len(records):
        raise ValueError("Unexpected trailing records")
    return feasible


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--assets", type=Path, default=Path(
        r"D:\Program Files\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\resources.assets"
    ))
    parser.add_argument("--check", action="store_true", help="Verify that the committed table is reproducible")
    args = parser.parse_args()
    started = perf_counter()
    shapes = read_shapes(args.assets)
    recipes = read_recipes(shapes)
    lines = [VERSION]
    tables = tuple(dict.fromkeys(recipes.values()))
    for width, height, kinds in tables:
        if any((width, height) == (w, h) and set(kinds) < set(other) for w, h, other in tables):
            continue
        records = encode_table(width, height, kinds)
        payload = base64.b64encode(records)
        feasible = validate_table(width, height, kinds, base64.b64decode(payload, validate=True))
        print(f"{width}x{height} {','.join(shape.descriptor for shape in kinds)}: {feasible} feasible, {len(records)} decoded bytes")
        lines.append(f"{width}\t{height}\t{','.join(shape.descriptor for shape in kinds)}\t{payload.decode('ascii')}")
    for item, (width, height, kinds) in recipes.items():
        qualified = sum(1 for _ in combinations(tuple(shape.area for shape in kinds), width * height))
        print(f"{item}: {qualified} area-qualified combinations")
    data = ("\n".join(lines) + "\n").encode("ascii")
    if args.check:
        if TEMPLATE_FILE.read_bytes() != data:
            raise SystemExit("Template file differs. Regenerate it with this script.")
    else:
        TEMPLATE_FILE.write_bytes(data)
    print(f"{TEMPLATE_FILE.name}: {len(data)} bytes, {perf_counter() - started:.2f} s")


if __name__ == "__main__":
    main()
