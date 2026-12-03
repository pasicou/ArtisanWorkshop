# Artisan Workshop Translations

Community translations can be added without modifying the mod DLL.

## Supported built-in locales
`zh-cn`, `en-us`, `fr`, `de`, `ja`, `pl`, `ru`, `es`

## How to add or override a language
1. Copy `ui.json`, `items.json`, `packs.json`, and `settings.json` from `lang/template/` into your game's mod data folder:
   `ModData/artisan_workshop/lang/<locale_code>/`
   (for example `ko`, `pt-br`, `it`, or any built-in code to override strings).
2. Translate the `"text"` fields only; keep `"key"` and `{0}`, `{1}`, `{2}` placeholders intact.
3. Optional: copy `lang/en-us/workshop_guide.json` to `ModData/artisan_workshop/lang/<locale_code>/workshop_guide.json` to translate the in-game manual as well.

Artisan Workshop reads these keys from its own JSON files and uses the game's selected locale.
Use the exact selected locale code for a new locale. Japanese (`ja`) is bundled.
The game's `Localization/*.csv` loader does not read these JSON keys.
