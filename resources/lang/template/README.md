# Artisan Workshop Translations

Community translations can be added without modifying the mod DLL.

## Supported built-in locales
`zh-cn`, `en-us`, `fr`, `de`, `ja`, `pl`, `ru`, `es`, `ptbr`

## Translation packs

The mod's `Localization/en.csv` lists the game text keys, including item names,
pack names, menu labels, settings, and the manual's `guide.*` keys. Keep the keys and format placeholders
such as `{0}` and `{1}` intact when translating. The game loads its mod CSV files
by locale. A translation pack can supply these keys to the `artisan_workshop`
localization table (Steam Workshop ID `3844812991`). For example, Probably Stolen
Korean Translation Pack uses its own `pskb__` catalogs to populate that table.

## Personal translations and overrides
1. Copy the JSON catalogs you want to translate, including `guide.json` for the manual, from `lang/template/` into your game's mod data folder:
   `ModData/artisan_workshop/lang/<locale_code>/`
   (for example `ko`, `ptbr`, `it`, or any built-in code to override strings).
2. Translate the `"text"` fields only; keep `"key"` and `{0}`, `{1}`, `{2}` placeholders intact.
3. Optional: copy `lang/en-us/workshop_guide.json` to `ModData/artisan_workshop/lang/<locale_code>/workshop_guide.json` if you also need to adjust the manual's layout.

Personal JSON takes priority over the mod's game localization table. Use the exact
selected locale code for a new locale.
