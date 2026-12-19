"""Offline workflow tests. Only temporary files are written."""
import ast
from dataclasses import replace
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import flavor_catalog as catalog


class CatalogTests(unittest.TestCase):
    def setUp(self):
        self.uid = "artisan_workshop_coffee"
        self.key = catalog.flavor_key(self.uid)
        self.items = {self.uid: catalog.Item("设备", "咖啡")}
        self.row = catalog.Row("咖啡", catalog.READY, '一杯“咖啡”&#124;测试', "[投稿](#50)")
        self.rows = {self.uid: self.row}
        self.content = catalog.render(self.items, self.rows)

    def test_sync_preserves_manual_fields_and_blocks_removal(self):
        with TemporaryDirectory() as folder:
            file = Path(folder) / "test.md"
            file.write_text(self.content, encoding="utf-8")
            with patch.object(catalog, "CATALOG", file), patch.object(catalog, "inventory", return_value=self.items):
                self.items[self.uid] = catalog.Item("饮品", "浓咖啡")
                self.items["new"] = catalog.Item("饮品", "新物品")
                with self.assertRaises(ValueError):
                    catalog.check_rows(self.items, self.rows, self.content)
                catalog.sync()
                saved = file.read_text(encoding="utf-8")
                rows = catalog.read_rows(saved)
                self.assertEqual(rows[self.uid], replace(self.row, name="浓咖啡"))
                self.assertEqual(rows["new"].state, catalog.TODO)
                catalog.sync()
                del self.items[self.uid]
                with self.assertRaises(ValueError):
                    catalog.sync()
                self.assertEqual(file.read_text(encoding="utf-8"), saved)

    def test_duplicates_and_empty_text(self):
        for content in (self.content * 2, self.content.replace(self.row.text, "")):
            with self.assertRaises(ValueError):
                catalog.read_rows(content)

    def test_export_and_snippets(self):
        rows = dict(self.rows, other=replace(self.row, state=catalog.DRAFT))
        work = catalog.export_ready(rows)
        self.assertEqual(list(work), [self.key])
        texts = work[self.key]
        self.assertEqual(set(texts), set(catalog.LOCALES))
        self.assertEqual(texts["zh-cn"], '一杯“咖啡”|测试')
        with self.assertRaises(ValueError):
            catalog.snippets(rows, work)
        for loc in catalog.LOCALES:
            if loc != "zh-cn":
                texts[loc] = loc + ' "test"'
        core, portuguese, binding = catalog.snippets(rows, work).split("\n\n")
        group, output = ast.literal_eval("{\n" + core + "\n}")[self.key]
        output["ptbr"] = json.loads("{" + portuguese.splitlines()[1].rstrip(",") + "}")[self.key]
        self.assertEqual((group, output), ("items", texts))
        self.assertIn('Loc.Get("' + self.key + '"', binding)
        texts["zh-cn"] += "变更"
        with self.assertRaises(ValueError):
            catalog.snippets(rows, work)

    def test_live_must_match_source_and_all_locales(self):
        uid = "artisan_workshop_yellow_crystal_slag"
        key = catalog.flavor_key(uid)
        texts = catalog.STRINGS[key][1]
        rows = catalog.read_rows(catalog.CATALOG.read_text(encoding="utf-8-sig"))
        with self.subTest("existing translations"):
            catalog.check_live(rows)
            with self.assertRaises(ValueError):
                catalog.check_live({**rows, uid: replace(rows[uid], text="不同的中文")})
            with patch.dict(texts, {"ptbr": ""}), self.assertRaises(ValueError):
                catalog.check_live(rows)


if __name__ == "__main__":
    unittest.main()
