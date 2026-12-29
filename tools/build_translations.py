# -*- coding: utf-8 -*-
"""Generate nine-language translation files and Paper Books for Artisan Workshop."""

import argparse
import copy
import json
import re
from pathlib import Path

from guide_translations import GUIDE_TRANSLATIONS

MOD_ROOT = Path(__file__).resolve().parent.parent
SRC_DIR = MOD_ROOT / "src"
TSV_PATH = MOD_ROOT / "resources" / "packaging.tsv"
BOOKS_DIR = MOD_ROOT / "resources" / "Books"
LANG_OUT = MOD_ROOT / "resources" / "lang"

LOCALES = ("zh-cn", "en-us", "fr", "de", "ja", "pl", "ru", "es", "ptbr")

# Map key -> (group, {locale: text})
# All official game terms aligned with live Steam Probably Stolen VERSION 100-Rev13 tables:
# - Dr. Jackson: 杰克逊博士 / Dr. Jackson / Pr Jackson / Dr. Jackson / ジャックソン博士 / Dr Jackson / Доктор Джексон / Dr. Jackson
# - Chem Finisher: 化学制剂成型机 / Chem Finisher / Poste de finition / Chemikalien-Konfektionsmodul / 化学フィニッシャー / Wykańczacz chemiczny / Упаковщик химической продукции / Estación de acabado
# - Furnace: 熔炉 / Furnace / Four / Schmelzofen / 溶鉱炉 / Piec / Горн / Fragua
# - Blender: 搅拌机 / Blender / Mixeur / Mixer / ブレンダー / Blender / Блендер / Mezcladora
# - Evaporator: 蒸发器 / Evaporator / Évaporateur / Verdampfer / エバポレーター / Parownik / Испаритель / Vaporizador
# - Jug of Water: 桶装水 / Jug of Water / Bidon d'eau / Krug Wasser / 水差し / Dzbanek wody / Канистра воды / Jarra de agua
# - Water Tank: 储水罐 / Water Tank / Réservoir d'eau / Wassertank / 貯水タンク / Zbiornik na wodę / Резервуар для воды / Depósito de agua
# - RAS: 循环水养殖系统 / RAS / SRC / Aquakultursystem (RAS) / 循環式養殖システム(RAS) / RAS / СЗЦ (RAS) / SAR
# - Kotton Fabric: 韧棉织物 / Kotton Fabric / Koton tissé / Kaumwollstoff / コットン生地 / Tkanina z baxełny / Коттоновая ткань / Tela de alkotón
# - Zyanide: 山奈德 / Zyanide / Cyanure / Zyanid / ジアン化物 / Zyjanek / Зианид / Zianirina
# - Lab Pure: 实验室纯级 / Lab Pure / Cristal / Laborreinheit / 実験用純度 / Jakość laboratoryjna / Лабораторная чистота / Purísima
# - Plant Matter: 植物质 / Plant Matter / Matière végétale / Pflanzenmaterial / 植物性物質 / Materia roślinna / Растительная масса / Materia vegetal
STRINGS = {
    "item_sealed_water_desc": ("items", {
        "zh-cn": "750 毫升。同档水可合装。密封时纯度统一至该档下限，特殊成分替换为标准杂质。",
        "en-us": "750 mL. Combines water of one grade. Sealing sets purity to the grade minimum and replaces additives with standard impurities.",
        "fr": "750 ml. Eaux de même qualité uniquement. Pureté ramenée au minimum du palier et impuretés standardisées.",
        "de": "750 ml. Nur Wasser derselben Stufe. Reinheit wird auf den Stufenmindestwert gesetzt, Beimischungen werden vereinheitlicht.",
        "ja": "750 mL。同じ等級の水をまとめて密封。純度は等級の下限になり、添加物は標準の不純物に置き換わる。",
        "pl": "750 ml. Łączy wodę jednej klasy. Czystość spada do progu klasy, a domieszki zastępują standardowe zanieczyszczenia.",
        "ru": "750 мл. Только вода одного сорта. Чистота снижается до порога сорта, примеси заменяются стандартными.",
        "es": "750 ml. Solo agua de la misma calidad. La pureza se ajusta al mínimo del grado y se normalizan las impurezas."
    }),
    "item_sealed_water_name": ("items", {
        "zh-cn": "密封水配给（{0}）",
        "en-us": "Sealed Water Ration ({0})",
        "fr": "Ration d’eau scellée ({0})",
        "de": "Versiegelte Wasserration ({0})",
        "ja": "密封水配給パック（{0}）",
        "pl": "Szczelna racja wody ({0})",
        "ru": "Запечатанный паёк воды ({0})",
        "es": "Ración de agua sellada ({0})"
    }),
    "diagnostics_copy_log_path": ("ui", {
        "zh-cn": "复制 Player.log 路径",
        "en-us": "Copy Player.log path",
        "fr": "Copier le chemin de Player.log",
        "de": "Player.log-Pfad kopieren",
        "ja": "Player.log のパスをコピー",
        "pl": "Kopiuj ścieżkę Player.log",
        "ru": "Копировать путь к Player.log",
        "es": "Copiar ruta de Player.log",
    }),
    "diagnostics_log_path_copied": ("ui", {
        "zh-cn": "已复制日志路径，可粘贴到上传窗口的文件名栏。",
        "en-us": "Log path copied. Paste it into the upload dialog's file name field.",
        "fr": "Chemin copié. Collez-le dans le champ du nom de fichier à téléverser.",
        "de": "Pfad kopiert. Füge ihn beim Hochladen in das Feld „Dateiname“ ein.",
        "ja": "ログのパスをコピーしました。アップロード画面のファイル名欄に貼り付けてください。",
        "pl": "Ścieżka skopiowana. Wklej ją w polu nazwy pliku podczas przesyłania.",
        "ru": "Путь скопирован. Вставьте его в поле имени файла при загрузке.",
        "es": "Ruta copiada. Pégala en el campo de nombre de archivo al subirla.",
    }),
    "diagnostics_log_path_unavailable": ("ui", {
        "zh-cn": "Unity 未提供当前日志路径。",
        "en-us": "Unity did not provide a log path.",
        "fr": "Unity n’a fourni aucun chemin de journal.",
        "de": "Unity hat keinen Protokollpfad bereitgestellt.",
        "ja": "Unity からログのパスを取得できませんでした。",
        "pl": "Unity nie udostępniło ścieżki do dziennika.",
        "ru": "Unity не предоставил путь к журналу.",
        "es": "Unity no proporcionó la ruta del registro.",
    }),
    "tooltip_partial_types": ("ui", {
        "zh-cn": "部分：",
        "en-us": "Some contents:",
        "fr": "Une partie du contenu :",
        "de": "Einige Inhalte:",
        "ja": "一部：",
        "pl": "Część zawartości:",
        "ru": "Часть содержимого:",
        "es": "Parte del contenido:",
    }),
    "ui_choose_workshop_recipe": ("ui", {
        "zh-cn": "选择配方",
        "en-us": "Choose Recipe",
        "fr": "Choisir une recette",
        "de": "Rezept wählen",
        "ja": "レシピを選択",
        "pl": "Wybierz recepturę",
        "ru": "Выбрать рецепт",
        "es": "Elegir receta",
    }),
    "ui_workshop_no_recipes": ("ui", {
        "zh-cn": "当前没有可用的工坊配方。",
        "en-us": "No Workshop recipes are available.",
        "fr": "Aucune recette de l’Atelier disponible.",
        "de": "Keine Werkstattrezepte verfügbar.",
        "ja": "利用できる工房レシピがありません。",
        "pl": "Brak dostępnych receptur warsztatu.",
        "ru": "Нет доступных рецептов мастерской.",
        "es": "No hay recetas del Taller disponibles.",
    }),
    "settings_packing_premium_label": ("settings", {
        "zh-cn": "整包柜台溢价",
        "en-us": "Packed Goods Counter Premium",
        "fr": "Supplément au comptoir pour les colis",
        "de": "Preisaufschlag für Pakete an der Theke",
        "ja": "梱包品の店頭割増",
        "pl": "Dopłata za paczki przy ladzie",
        "ru": "Наценка на упаковки при продаже за прилавком",
        "es": "Recargo por paquetes en el mostrador",
    }),
    "settings_packing_premium_off": ("settings", {
        "zh-cn": "关闭",
        "en-us": "Off",
        "fr": "Désactivé",
        "de": "Aus",
        "ja": "オフ",
        "pl": "Wyłączona",
        "ru": "Выкл.",
        "es": "Desactivado",
    }),
    "settings_packing_premium_full": ("settings", {
        "zh-cn": "仅满包",
        "en-us": "Full Packs Only",
        "fr": "Colis pleins uniquement",
        "de": "Nur volle Pakete",
        "ja": "満杯のみ",
        "pl": "Tylko pełne paczki",
        "ru": "Только полные",
        "es": "Solo paquetes llenos",
    }),
    "settings_packing_premium_any": ("settings", {
        "zh-cn": "任意物品",
        "en-us": "Any Non-Empty",
        "fr": "Tout colis non vide",
        "de": "Alle nicht leeren",
        "ja": "中身ありすべて",
        "pl": "Każda niepusta",
        "ru": "Любые непустые",
        "es": "Cualquier no vacío",
    }),
    "settings_packing_premium_tip": ("settings", {
        "zh-cn": "将工坊包装卖给柜台顾客时，在原报价基础上加价 5%。「仅满包」要求固定包装装满、按格混装达 90%；「任意物品」对所有装有物品的包装生效。开启时，合成滤水器、韧棉织物包和一捆芦苇滤芯仍按耐久折算的件数报价（6 件按 9 件，7 个滤芯按 8 个）。应用后立即生效。",
        "en-us": "Adds 5% to the quoted price when selling Workshop packs to counter customers. 'Full Packs Only' requires fixed packs to be full and grid packs to be at least 90% full; 'Any Non-Empty' applies to any pack containing items. While enabled, combined filters, fabric bundles and reed filter bundles are quoted for the number of items their durability equals (9 for 6, 8 for 7 reed filters). Changes apply immediately.",
        "fr": "Majore de 5 % le prix de vente au comptoir des colis de l’atelier. « Colis pleins uniquement » exige que les colis fixes soient pleins et les colis à grille remplis à au moins 90 % ; « Tout colis non vide » s’applique dès qu’il y a un objet. Quand l’option est active, les filtres combinés, ballots de tissu et bottes de filtres en roseau sont estimés selon le nombre d’objets que vaut leur durabilité (9 pour 6, 8 pour 7 filtres en roseau). S’applique immédiatement.",
        "de": "Erhöht beim Verkauf von Werkstattpaketen an der Theke den Preis um 5 %. „Nur volle Pakete“ verlangt volle Stückzahlpakete bzw. mindestens 90 % bei Rasterpaketen; „Alle nicht leeren“ gilt für jedes Paket mit Inhalt. Solange aktiv, werden kombinierte Filter, Stoffbündel und Schilffilterbündel nach der Stückzahl bewertet, der ihre Haltbarkeit entspricht (9 für 6, 8 für 7 Schilffilter). Wirkt sofort.",
        "ja": "工房のパックを店頭で売ると、提示額が5％上がります。「満杯のみ」では定数パックは満杯、グリッド混載パックは90％以上が必要で、「中身ありすべて」では中身がある全パックに適用されます。有効時は合成フィルター、布の束、アシフィルターの束も耐久に相当する個数分の価格になります（6個で9個分、アシフィルター7個で8個分）。適用後すぐに反映されます。",
        "pl": "Podnosi o 5% cenę paczek warsztatu sprzedawanych przy ladzie. „Tylko pełne paczki” wymaga pełnych paczek stałych i co najmniej 90% wypełnienia paczek siatkowych; „Każda niepusta” obejmuje każdą paczkę z zawartością. Gdy opcja jest włączona, łączone filtry, bele tkaniny i wiązki filtrów trzcinowych są wyceniane według liczby sztuk, której odpowiada ich trwałość (9 za 6, 8 za 7 filtrów trzcinowych). Działa od razu.",
        "ru": "Повышает на 5 % цену упаковок мастерской при продаже за прилавком. «Только полные» требует полного заполнения для фиксированных упаковок и не менее 90 % для сеточных; «Любые непустые» действует для любой упаковки с предметами. При включении составные фильтры, тюки ткани и связки тростниковых фильтров оцениваются по числу предметов, которому равна их прочность (9 за 6, 8 за 7 тростниковых фильтров). Действует сразу.",
        "es": "Añade un 5 % al precio de los paquetes del taller al venderlos en el mostrador. «Solo paquetes llenos» exige llenar los paquetes fijos y alcanzar al menos el 90 % en los de cuadrícula; «Cualquier no vacío» se aplica a todo paquete con contenido. Mientras esté activo, los filtros combinados, fardos de tela y haces de filtros de caña se tasan por el número de objetos que equivale a su durabilidad (9 por 6, 8 por 7 filtros de caña). Se aplica de inmediato.",
    }),
    "settings_whole_pack_heat_label": ("settings", {
        "zh-cn": "扒手整包按总价判定热度",
        "en-us": "Use Pack Value for Petty Thief Heat",
        "fr": "Calculer le risque du Petit Voleur par lot",
        "de": "Fahndungsrisiko für Taschendieb-Pakete nach Gesamtwert",
        "ja": "スリのセット品は合計価格で盗品リスクを判定",
        "pl": "Ryzyko dla paczek kieszonkowca według wartości zestawu",
        "ru": "Риск для партии карманника по общей стоимости",
        "es": "Riesgo de los lotes del carterista según su valor total",
    }),
    "settings_whole_pack_heat_tip": ("settings", {
        "zh-cn": "新摆出的扒手整包按折扣前的整包基础价判定一次，内货共用原版热度档位。关闭后按单件基础价判定。",
        "en-us": "Each new Petty Thief pack uses its total base value before discounts to assign one vanilla heat tier to its contents. Disable to use individual item values.",
        "fr": "Chaque nouveau lot du Petit Voleur utilise sa valeur de base totale avant remise pour appliquer le même niveau de risque à son contenu. Désactivez pour utiliser la valeur de chaque objet.",
        "de": "Für jedes neue Taschendieb-Paket bestimmt der gesamte Basiswert vor Rabatten die Fahndungsstufe aller Inhalte. Deaktivieren, um nach Einzelwert zu berechnen.",
        "ja": "新たに並ぶスリのセット品は割引前の基礎価格の合計で判定し、中身に共通の盗品リスクを適用します。無効にすると品物ごとに判定します。",
        "pl": "Dla każdej nowej paczki kieszonkowca łączna wartość bazowa przed rabatami wyznacza jeden poziom ryzyka dla całej zawartości. Wyłącz, aby liczyć wartość każdego przedmiotu osobno.",
        "ru": "Для каждой новой партии карманника общая базовая стоимость до скидок определяет единый уровень риска для содержимого. Отключите, чтобы учитывать стоимость каждого предмета отдельно.",
        "es": "Para cada lote nuevo del carterista, el valor base total antes de los descuentos determina un único nivel de riesgo para su contenido. Desactívalo para usar el valor de cada artículo por separado.",
    }),
    "diagnostics_title": ("ui", {
        "zh-cn": "问题反馈", "en-us": "Issue report", "fr": "Signaler un problème",
        "de": "Problem melden", "ja": "問題を報告", "pl": "Zgłoś problem",
        "ru": "Сообщить о проблеме", "es": "Informar de un problema",
    }),
    "diagnostics_preview": ("ui", {
        "zh-cn": "请预览以下内容，复制后可粘贴到反馈帖。",
        "en-us": "Review the report below before copying it into your feedback post.",
        "fr": "Vérifiez le rapport ci-dessous avant de le copier dans votre message.",
        "de": "Prüfe den Bericht unten, bevor du ihn in deinen Beitrag kopierst.",
        "ja": "以下の内容を確認してからコピーし、報告の投稿に貼り付けてください。",
        "pl": "Sprawdź poniższy raport, zanim skopiujesz go do zgłoszenia.",
        "ru": "Проверьте отчёт ниже, прежде чем скопировать его в сообщение.",
        "es": "Revisa el informe antes de copiarlo en tu publicación.",
    }),
    "diagnostics_record_night": ("ui", {
        "zh-cn": "记录下一夜库存", "en-us": "Record next night's inventory",
        "fr": "Relever le stock la nuit prochaine", "de": "Bestand der nächsten Nacht erfassen",
        "ja": "次の夜の在庫を記録", "pl": "Zapisz stan zapasów następnej nocy",
        "ru": "Записать состояние запасов следующей ночью", "es": "Registrar el inventario de la próxima noche",
    }),
    "diagnostics_night_queued": ("ui", {
        "zh-cn": "已预约记录下一夜，过夜后重新打开报告。",
        "en-us": "Next night queued. Reopen this report after sleeping.",
        "fr": "Relevé prévu la nuit prochaine. Rouvrez ce rapport après avoir dormi.",
        "de": "Aufzeichnung für die nächste Nacht geplant. Öffne den Bericht nach dem Schlafen erneut.",
        "ja": "次の夜の記録を予約しました。睡眠後にこのレポートを開き直してください。",
        "pl": "Zapis zaplanowano na następną noc. Otwórz ponownie raport po przespaniu nocy.",
        "ru": "Запись запланирована на следующую ночь. Откройте отчёт снова после сна.",
        "es": "Registro programado para la próxima noche. Vuelve a abrir el informe después de dormir.",
    }),
    "diagnostics_copy": ("ui", {
        "zh-cn": "复制诊断报告", "en-us": "Copy diagnostic report", "fr": "Copier le rapport de diagnostic",
        "de": "Diagnosebericht kopieren", "ja": "診断レポートをコピー", "pl": "Kopiuj raport diagnostyczny",
        "ru": "Копировать диагностический отчёт", "es": "Copiar informe de diagnóstico",
    }),
    "diagnostics_copied": ("ui", {
        "zh-cn": "已复制，可粘贴到反馈帖。", "en-us": "Copied. Paste it into your feedback post.",
        "fr": "Rapport copié. Collez-le dans votre message.", "de": "Kopiert. Füge den Bericht in deinen Beitrag ein.",
        "ja": "コピーしました。報告の投稿に貼り付けてください。", "pl": "Skopiowano. Wklej raport do zgłoszenia.",
        "ru": "Скопировано. Вставьте отчёт в своё сообщение.", "es": "Copiado. Pega el informe en tu publicación.",
    }),
    "tooltip_sealed_missing": ("ui", {
        "zh-cn": "包装是空的。", "en-us": "This pack is empty.",
        "fr": "Ce colis est vide.", "de": "Dieses Paket ist leer.",
        "ja": "このパックは空です。", "pl": "Ta paczka jest pusta.",
        "ru": "Эта упаковка пуста.", "es": "Este paquete está vacío.",
    }),
    "tooltip_sealed_unreadable": ("ui", {
        "zh-cn": "无法读取包装内的物品。", "en-us": "Cannot read the contents of this pack.",
        "fr": "Impossible de lire le contenu de ce colis.", "de": "Der Inhalt dieses Pakets kann nicht gelesen werden.",
        "ja": "パックの中身を読み込めません。", "pl": "Nie można odczytać zawartości tej paczki.",
        "ru": "Не удалось прочитать содержимое упаковки.", "es": "No se puede leer el contenido de este paquete.",
    }),
    "tooltip_sealed_kept": ("ui", {
        "zh-cn": "无法取出：{0}",
        "en-us": "Cannot be taken out: {0}",
        "fr": "Impossible à sortir : {0}",
        "de": "Nicht entnehmbar: {0}",
        "ja": "取り出せません：{0}",
        "pl": "Nie można wyjąć: {0}",
        "ru": "Нельзя достать: {0}",
        "es": "No se puede sacar: {0}",
    }),
    "tooltip_packed_wine": ("ui", {
        "zh-cn": "请取出后再使用",
        "en-us": "Take it out to use it",
        "fr": "Sortez-la du paquet pour l'utiliser",
        "de": "Zum Benutzen herausnehmen",
        "ja": "取り出してから使用してください",
        "pl": "Wyjmij, aby użyć",
        "ru": "Достаньте, чтобы использовать",
        "es": "Sácala para usarla",
    }),
    "tooltip_packing_premium_gain": ("ui", {
        "zh-cn": "因整包溢价，售价会增加 {0}",
        "en-us": "The counter premium adds {0} to the sell price",
        "fr": "La prime au comptoir ajoute {0} au prix de vente",
        "de": "Der Thekenaufschlag erhöht den Verkaufspreis um {0}",
        "ja": "店頭プレミアムにより売値が {0} 上がります",
        "pl": "Premia przy ladzie podnosi cenę sprzedaży o {0}",
        "ru": "Надбавка за прилавком повышает цену продажи на {0}",
        "es": "La prima de mostrador suma {0} al precio de venta",
    }),
    "tooltip_sealed_kept_missing": ("ui", {
        "zh-cn": "模组未加载",
        "en-us": "mod not loaded",
        "fr": "mod non chargé",
        "de": "Mod nicht geladen",
        "ja": "MOD未読み込み",
        "pl": "mod nie jest wczytany",
        "ru": "мод не загружен",
        "es": "mod no cargado",
    }),
    "tooltip_sealed_kept_failed": ("ui", {
        "zh-cn": "还原出错",
        "en-us": "restore failed",
        "fr": "échec de la restauration",
        "de": "Wiederherstellung fehlgeschlagen",
        "ja": "復元に失敗",
        "pl": "nie udało się odtworzyć",
        "ru": "не удалось восстановить",
        "es": "no se pudo restaurar",
    }),
    "item_kotton_fabric_pack_desc": ("items", {
        "zh-cn": "由 6 件韧棉织物合成，耐久上限为普通韧棉织物的 9 倍，不可拆分。",
        "en-us": "Combined from 6 pieces of Kotton Fabric with 9x max durability. Cannot be unpacked.",
        "fr": "Fabriqué avec 6 pièces de koton tissé. Durabilité maximale multipliée par 9. Indémontable.",
        "de": "Aus 6 Stücken Kaumwollstoff mit 9-facher maximaler Haltbarkeit. Nicht zerlegbar.",
        "ja": "コットン生地6枚を合成。最大耐久度は9倍。分解不可。",
        "pl": "Połączono 6 sztuk tkaniny z baxełny. Maksymalna trwałość jest 9 razy większa. Nie można rozłożyć.",
        "ru": "Собрано из 6 кусков коттоновой ткани. Максимальная прочность в 9 раз выше. Разобрать нельзя.",
        "es": "Combina 6 piezas de tela de alkotón. Tiene 9 veces la durabilidad máxima. No se puede desmontar.",
    }),
    "item_hydra_purifier_desc": ("items", {
        "zh-cn": "由 6 件海德拉科技微型净水器合成，耐久增加 15%。不可拆分。",
        "en-us": "Combines 6 HydraTech Micro Water Purifiers for 15% more durability. Cannot be unpacked.",
        "fr": "Combine 6 micro-purificateurs HydraTech. Durabilité +15 %. Indissociable.",
        "de": "Aus 6 HydraTech-Mikrowasserreinigern. 15 % mehr Haltbarkeit. Nicht zerlegbar.",
        "ja": "HydraTech 小型浄水器6個を合成。耐久度が15%増加。分解不可。",
        "pl": "Łączy 6 mikrooczyszczaczy HydraTech. Trwałość większa o 15%. Nie można rozłożyć.",
        "ru": "Из 6 микроочистителей HydraTech. Прочность выше на 15 %. Не разбирается.",
        "es": "Combina 6 micropurificadores HydraTech. Durabilidad +15 %. No se puede desmontar.",
    }),
    "item_hydroreed_filter_pack_desc": ("items", {
        "zh-cn": "由水培芦苇滤芯合成，每 7 个相当于 8 个的耐久，不可拆分。",
        "en-us": "Combined from Hydroreed Filters. Every 7 last as long as 8. Cannot be unpacked.",
        "fr": "Assemblé à partir de filtres en hydroseau. 7 filtres durent autant que 8. Indémontable.",
        "de": "Aus Hydroschilffiltern zusammengesetzt. Je 7 halten so lange wie 8. Nicht zerlegbar.",
        "ja": "ろ過ハイドロリードを合成。7個につき8個分の耐久度。分解不可。",
        "pl": "Połączono filtry hydrotrzcinowe. Każde 7 ma trwałość 8. Nie można rozłożyć.",
        "ru": "Собрано из фильтров из гидротростника. Каждые 7 служат как 8. Разобрать нельзя.",
        "es": "Combina filtros de hidrojuncos. Cada 7 duran como 8. No se puede desmontar.",
    }),
    # --- Shared / Mod ---
    "mod_name": ("ui", {
        "zh-cn": "匠作工坊",
        "en-us": "Artisan Workshop",
        "fr": "Atelier Artisanal",
        "de": "Handwerkswerkstatt",
        "ja": "匠作工房",
        "pl": "Warsztat Rzemieślniczy",
        "ru": "Ремесленная мастерская",
        "es": "Taller Artesanal",
    }),

    # --- Packaging Machine & Chem Finisher UI ---
    "machine_btn_pack": ("ui", {
        "zh-cn": "打包",
        "en-us": "Pack",
        "fr": "Emballer",
        "de": "Verpacken",
        "ja": "梱包",
        "pl": "Pakuj",
        "ru": "Упаковать",
        "es": "Empaquetar",
    }),
    "machine_shortfall": ("ui", {
        "zh-cn": "数量不足\n{0} {1}/{2}",
        "en-us": "Not enough\n{0} {1}/{2}",
        "fr": "Quantité insuffisante\n{0} {1}/{2}",
        "de": "Nicht genug\n{0} {1}/{2}",
        "ja": "数が足りない\n{0} {1}/{2}",
        "pl": "Za mało\n{0} {1}/{2}",
        "ru": "Недостаточно\n{0} {1}/{2}",
        "es": "No hay suficientes\n{0} {1}/{2}",
    }),
    "machine_auto_pack": ("ui", {
        "zh-cn": "自动打包",
        "en-us": "Auto Pack",
        "fr": "Emballage auto",
        "de": "Auto-Verpacken",
        "ja": "自動梱包",
        "pl": "Auto-pakowanie",
        "ru": "Автоупаковка",
        "es": "Autoempaquetado",
    }),
    "machine_auto_pack_desc": ("ui", {
        "zh-cn": "勾选后，「投料」放入物品、「成品」腾出空位\n或电池就绪时自动触发打包。",
        "en-us": "When checked, automatically packs when items enter Input,\nOutput frees space, or power is restored.",
        "fr": "Si coché, emballe automatiquement\ndès que des articles entrent, que la sortie se libère\nou que le courant revient.",
        "de": "Wenn aktiviert, wird automatisch verpackt,\nsobald Ware eingeht, der Ausgang frei wird\noder Strom verfügbar ist.",
        "ja": "オンにすると、投入・出力の空き・電源復帰時に\n自動で梱包を実行します。",
        "pl": "Po zaznaczeniu automatycznie pakuje po dodaniu towaru,\nzwolnieniu wyjścia lub przywróceniu zasilania.",
        "ru": "Если включено, автоматически упаковывает\nпри загрузке сырья, освобождении выхода или подаче питания.",
        "es": "Si está marcado, empaqueta automáticamente\nal cargar entrada, liberar salida o restaurar energía.",
    }),
    "machine_full_pack": ("ui", {
        "zh-cn": "满包出货",
        "en-us": "Full Pack Output",
        "fr": "Sortie des colis pleins",
        "de": "Volle Pakete ausgeben",
        "ja": "満杯で出荷",
        "pl": "Wydawaj pełne paczki",
        "ru": "Выдача полных упаковок",
        "es": "Salida de paquetes llenos",
    }),
    "machine_full_pack_desc": ("ui", {
        "zh-cn": "新包达到配方件数才出货。\n按格混装须排满至少九成，\n同规格包装须排满全部格子。",
        "en-us": "New packs require the recipe count.\nMixed grid packs must fit at least 90% of cells;\nsame-size packs must fill every cell.",
        "fr": "Les nouveaux colis exigent la quantité de la recette.\nEn grille, les colis mixtes doivent remplir\nau moins 90 % des cases,\net ceux de même format toutes les cases.",
        "de": "Neue Pakete brauchen die Rezeptmenge.\nGemischte Rasterpakete müssen\nmindestens 90 % der Felder füllen,\nPakete gleicher Größe alle Felder.",
        "ja": "新しいパックはレシピの個数が揃うと出荷します。\nマスで詰める場合、混載は90%以上、\n同規格のパックは全マスを埋める必要があります。",
        "pl": "Nowe paczki wymagają liczby sztuk z receptury.\nMieszane paczki siatkowe muszą zająć co najmniej 90% pól,\na paczki jednego rozmiaru wszystkie pola.",
        "ru": "Для новых упаковок нужно количество по рецепту.\nСмешанные упаковки должны заполнить не менее 90% клеток,\nа упаковки одного размера — все клетки.",
        "es": "Los paquetes nuevos requieren la cantidad de la receta.\nEn cuadrícula, los mixtos deben ocupar\nal menos el 90 % de las casillas\ny los del mismo tamaño, todas.",
    }),
    "machine_block_packaged_input": ("ui", {
        "zh-cn": "禁止包装投料",
        "en-us": "Block Packaged Input",
        "fr": "Refuser les colis en entrée",
        "de": "Keine Pakete im Eingang",
        "ja": "パックの投入を禁止",
        "pl": "Blokuj paczki na wejściu",
        "ru": "Запретить загрузку упаковок",
        "es": "Bloquear paquetes en la entrada",
    }),
    "machine_block_packaged_input_desc": ("ui", {
        "zh-cn": "勾选后，「投料」不接收包装。\n如需将包装重新投入以合并内容物，请取消勾选。",
        "en-us": "When checked, Input does not accept packs.\nUncheck to put packs back in and combine their contents.",
        "fr": "L’entrée refuse les colis.\nDécochez pour réintroduire des colis à regrouper.",
        "de": "Der Eingang lehnt Pakete ab.\nZum Zusammenführen von Paketen wieder deaktivieren.",
        "ja": "有効にすると、パックを投入できません。\nパックをまとめるときはオフにしてください。",
        "pl": "Wejście odrzuca paczki.\nOdznacz, aby włożyć paczki do scalenia.",
        "ru": "Вход не принимает упаковки.\nСнимите флажок, чтобы загрузить упаковки для объединения.",
        "es": "La entrada rechaza paquetes.\nDesmarca para volver a introducir paquetes y combinarlos.",
    }),
    "machine_same_spec_pack": ("ui", {
        "zh-cn": "同规格填充",
        "en-us": "Fill with Same Size",
        "fr": "Compléter à taille identique",
        "de": "Mit gleicher Größe auffüllen",
        "ja": "同じ規格で補充",
        "pl": "Uzupełniaj tym samym rozmiarem",
        "ru": "Дополнять тем же размером",
        "es": "Rellenar con el mismo tamaño",
    }),
    "machine_same_spec_pack_desc": ("ui", {
        "zh-cn": "按格包装只补入同款同规格的内货。\n没有合适的半包时，按规格分别出新包。",
        "en-us": "Fill a grid-based pack only\nwith matching items of the same size.\nIf none fits, make separate packs by size.",
        "fr": "Complète les colis sur grille seulement\navec des articles du même type et de la même taille.\nEn l’absence de colis adapté,\ncrée des colis séparés par taille.",
        "de": "Rasterpakete nur mit Artikeln\ngleicher Art und Größe auffüllen.\nIst kein passendes Paket vorhanden,\nnach Größe getrennt verpacken.",
        "ja": "マスを使うパックは、\n同じ品目・規格の品物だけで補充します。\n合うパックがなければ、規格ごとに新しく梱包します。",
        "pl": "Uzupełnia paczki siatkowe\ntylko przedmiotami tego samego rodzaju i rozmiaru.\nGdy nie ma pasującej paczki, pakuje osobno według rozmiaru.",
        "ru": "Дополняет упаковки с сеткой\nпредметами того же вида и размера.\nЕсли подходящей упаковки нет,\nсоздаёт отдельные упаковки по размерам.",
        "es": "Rellena los paquetes de cuadrícula\nsolo con artículos del mismo tipo y tamaño.\nSi no hay un paquete adecuado,\ncrea paquetes separados por tamaño.",
    }),
    "machine_packaging_change_notice": ("ui", {
        "zh-cn": "包装用法\n\n双击或右键「打开」包装，可逐件取放；也可把同类物品拖到包上直接添加。\n\n右键「激活」取出一件，「卸载」取出全部物品，放不下的留在包内。双击的作用可在设置的「双击包装」中更改。",
        "en-us": "Using packs\n\nDouble-click a pack or right-click and select Open to take out or add items. You can also refill a pack by dropping matching items onto it.\n\nActivate takes out one item. Unload takes out all that fit in your inventory; the rest stays inside. Change what a double-click does under Double-Click a Pack in the settings.",
        "fr": "Utiliser les colis\n\nDouble-cliquez sur un colis ou choisissez « Ouvrir » dans le menu contextuel pour retirer ou ajouter des articles. Vous pouvez aussi le compléter en y déposant des articles de sa recette.\n\n« Activer » retire un article. « Décharger » retire tout ce qui tient dans l’inventaire ; le surplus reste dans le colis. L’effet du double-clic se règle dans « Double-clic sur un colis ».",
        "de": "Pakete benutzen\n\nPer Doppelklick oder „Öffnen“ im Kontextmenü entnimmst du Waren oder legst sie ein. Du kannst ein Paket auch auffüllen, indem du passende Waren darauf ziehst.\n\n„Aktivieren“ entnimmt ein Stück. „Entladen“ entnimmt alles, was ins Inventar passt, der Rest bleibt im Paket. Was der Doppelklick tut, legst du in den Einstellungen unter „Doppelklick auf ein Paket“ fest.",
        "ja": "パックの使い方\n\nダブルクリックか右クリックの「開く」でパックを開き、1個ずつ出し入れできます。合う品をパックに重ねて補充することもできます。\n\n「起動する」は1個取り出します。「中身を抜く」は持ち物に入る分をすべて取り出し、残りはパックに残ります。ダブルクリックの動作は設定の「パックをダブルクリック」で変更できます。",
        "pl": "Korzystanie z paczek\n\nDwuklik paczki albo „Otwórz” w menu kontekstowym pozwala wyjmować i dokładać przedmioty. Paczkę można też uzupełnić, upuszczając na nią pasujące przedmioty.\n\n„Aktywuj” wyjmuje jedną sztukę. „Rozładuj” wyjmuje wszystko, co mieści się w ekwipunku, a reszta zostaje w paczce. Działanie dwukliku zmienisz w ustawieniu „Dwuklik paczki”.",
        "ru": "Как пользоваться упаковками\n\nДвойной щелчок или пункт «Открыть» в контекстном меню позволяет доставать и добавлять предметы. Упаковку можно пополнить, перетащив на неё подходящие предметы.\n\n«Активировать» достаёт один предмет. «Разгрузить» достаёт всё, что помещается в инвентарь, остальное остаётся внутри. Действие двойного щелчка меняется в настройке «Двойной щелчок по упаковке».",
        "es": "Uso de los paquetes\n\nHaz doble clic en un paquete o elige «Abrir» en el menú contextual para sacar o añadir artículos. También puedes rellenarlo soltando sobre él artículos de su receta.\n\n«Activar» saca un artículo. «Descargar» saca todos los que caben en el inventario y deja el resto dentro. Elige qué hace el doble clic en el ajuste «Doble clic en un paquete».",
    }),
    "machine_packaging_change_log": ("ui", {
        "zh-cn": "更新日志",
        "en-us": "Changelog",
        "fr": "Notes de version",
        "de": "Änderungslog",
        "ja": "更新履歴",
        "pl": "Lista zmian",
        "ru": "Список изменений",
        "es": "Registro de cambios",
    }),
    "machine_packaging_change_acknowledge": ("ui", {
        "zh-cn": "知道了",
        "en-us": "Got it",
        "fr": "Compris",
        "de": "Verstanden",
        "ja": "確認しました",
        "pl": "Rozumiem",
        "ru": "Понятно",
        "es": "Entendido",
    }),
    "machine_panel_input": ("ui", {
        "zh-cn": "投料",
        "en-us": "Input",
        "fr": "Entrée",
        "de": "Eingabe",
        "ja": "投入",
        "pl": "Wejście",
        "ru": "Загрузка",
        "es": "Entrada",
    }),
    "machine_panel_output": ("ui", {
        "zh-cn": "成品",
        "en-us": "Output",
        "fr": "Sortie",
        "de": "Ausgabe",
        "ja": "出力",
        "pl": "Wyjście",
        "ru": "Выход",
        "es": "Salida",
    }),
    "machine_upgrade_pure_ingot": ("ui", {
        "zh-cn": "金属锭（极高纯度或以上）",
        "en-us": "Metal Ingot (Very High purity or better)",
        "fr": "Lingot de métal (pureté très élevée ou supérieure)",
        "de": "Metallbarren (sehr hohe Reinheit oder besser)",
        "ja": "金属インゴット（純度：非常に高い以上）",
        "pl": "Sztabka metalu (bardzo wysoka czystość lub wyższa)",
        "ru": "Металлический слиток (очень высокой чистоты или выше)",
        "es": "Lingote de metal (pureza muy alta o superior)",
    }),
    "machine_upgrade_material_tip": ("ui", {
        "zh-cn": "同样拖到机身",
        "en-us": "Drag onto the machine too",
        "fr": "À glisser aussi sur la machine",
        "de": "Ebenfalls auf die Maschine ziehen",
        "ja": "これも機械本体にドラッグ",
        "pl": "Przeciągnij również na maszynę",
        "ru": "Также перетащите на машину",
        "es": "Arrástralo también a la máquina",
    }),
    "machine_hardcore_power_desc": ("ui", {
        "zh-cn": "打包需要可供电的电源，每包耗电 2 点。",
        "en-us": "Insert a power source with at least 2 energy per pack.",
        "fr": "Insérez une source d'alimentation fournissant au moins 2 d'énergie par colis.",
        "de": "Lege eine Stromquelle mit mindestens 2 Energie pro Paket ein.",
        "ja": "1梱包につき2エネルギー以上供給できる電源を入れてください。",
        "pl": "Włóż źródło zasilania zapewniające co najmniej 2 energii na paczkę.",
        "ru": "Вставьте источник питания с запасом не менее 2 ед. энергии на упаковку.",
        "es": "Inserta una fuente de energía con al menos 2 de energía por paquete.",
    }),
    "ui_sealed_cells": ("ui", {
        "zh-cn": "占格",
        "en-us": "Cells",
        "fr": "Cases",
        "de": "Felder",
        "ja": "マス",
        "pl": "Pola",
        "ru": "Клетки",
        "es": "Casillas",
    }),
    "ui_workshop_craft": ("ui", {
        "zh-cn": "工坊制作",
        "en-us": "Workshop Craft",
        "fr": "Atelier",
        "de": "Werkstatt",
        "ja": "工房製作",
        "pl": "Warsztat",
        "ru": "Мастерская",
        "es": "Taller",
    }),
    "ui_workshop_recipe": ("ui", {
        "zh-cn": "工坊配方",
        "en-us": "Workshop Recipe",
        "fr": "Recette d'atelier",
        "de": "Werkstatt-Rezept",
        "ja": "工房レシピ",
        "pl": "Receptura warsztatu",
        "ru": "Рецепт мастерской",
        "es": "Receta del taller",
    }),
    "ui_chem_pack_recipe_name": ("ui", {
        "zh-cn": "{0}（整包 ×{1}）",
        "en-us": "{0} (Pack of {1})",
        "fr": "{0} (Lot de {1})",
        "de": "{0} ({1}er-Pack)",
        "ja": "{0}（{1}個パック）",
        "pl": "{0} (Paczka x{1})",
        "ru": "{0} (упаковка x{1})",
        "es": "{0} (Paquete x{1})",
    }),
    "ui_coffee_amounts": ("ui", {
        "zh-cn": "所需体积：{0}125毫升+{1}75毫升",
        "en-us": "Required Volume: {0} 125 ml + {1} 75 ml",
        "fr": "Volume requis : {0} 125 ml + {1} 75 ml",
        "de": "Benötigtes Volumen: {0} 125 ml + {1} 75 ml",
        "ja": "必要な量：{0}125ml+{1}75ml",
        "pl": "Wymagana objętość: {0} 125 ml + {1} 75 ml",
        "ru": "Требуемый объём: {0} 125 мл + {1} 75 мл",
        "es": "Volumen necesario: {0} 125 ml + {1} 75 ml",
    }),
    "ui_coffee_missing": ("ui", {
        "zh-cn": "{0}（{1}）",
        "en-us": "{0} ({1})",
        "fr": "{0} ({1})",
        "de": "{0} ({1})",
        "ja": "{0}（{1}）",
        "pl": "{0} ({1})",
        "ru": "{0} ({1})",
        "es": "{0} ({1})",
    }),
    "ui_lethal_suffix": ("ui", {
        "zh-cn": "（致命）",
        "en-us": " (Lethal)",
        "fr": " (Létal)",
        "de": " (Tödlich)",
        "ja": "（致死）",
        "pl": " (Śmiertelna)",
        "ru": " (Смертельная)",
        "es": " (Letal)",
    }),
    "ui_grade_absolute_pure": ("ui", {
        "zh-cn": "至纯级",
        "en-us": "Absolute Pure",
        "fr": "Pureté absolue",
        "de": "Absolut rein",
        "ja": "至純級",
        "pl": "Absolutna czystość",
        "ru": "Абсолютная чистота",
        "es": "Pureza absoluta",
    }),

    # --- Tooltips ---
    "tooltip_pack_count_of": ("ui", {
        "zh-cn": "【打包件数】剩余 {0} / {1} 件",
        "en-us": "[Pack Count] {0} / {1} left",
        "fr": "[Contenu] {0} / {1} restant(s)",
        "de": "[Packung] {0} / {1} übrig",
        "ja": "【梱包数】残り {0} / {1} 個",
        "pl": "[Zawartość] Pozostało {0} / {1}",
        "ru": "[В упаковке] Осталось {0} / {1} шт.",
        "es": "[Cantidad] Quedan {0} / {1}",
    }),
    "tooltip_pack_count": ("ui", {
        "zh-cn": "【打包件数】剩余 {0} 件",
        "en-us": "[Pack Count] {0} left",
        "fr": "[Contenu] {0} restant(s)",
        "de": "[Packung] {0} übrig",
        "ja": "【梱包数】残り {0} 個",
        "pl": "[Zawartość] Pozostało {0}",
        "ru": "[В упаковке] Осталось {0} шт.",
        "es": "[Cantidad] Quedan {0}",
    }),
    "tooltip_packable_count": ("ui", {
        "zh-cn": "【可打包】：{0} 件/包",
        "en-us": "[Packable] Batch size: {0} / pack",
        "fr": "[Emballable] Lot de {0} / colis",
        "de": "[Verpackbar] {0} Stk. / Paket",
        "ja": "【梱包可】{0} 個 / パック",
        "pl": "[Do spakowania] {0} szt. / paczkę",
        "ru": "[Упаковывается] По {0} шт. в упаковку",
        "es": "[Empaquetable] Lote de {0} / paquete",
    }),
    "tooltip_packable_irreversible": ("ui", {
        "zh-cn": "【不可逆打包】：{0} 件/包",
        "en-us": "[Irreversible Pack] Batch size: {0} / pack",
        "fr": "[Emballage irréversible] Lot de {0} / colis",
        "de": "[Irreversibel verpackbar] {0} Stk. / Paket",
        "ja": "【不可逆梱包】{0} 個 / パック",
        "pl": "[Nieodwracalne pakowanie] {0} szt. / paczkę",
        "ru": "[Необратимая упаковка] По {0} шт. в упаковку",
        "es": "[Empaque irreversible] Lote de {0} / paquete",
    }),
    "tooltip_packable_grid": ("ui", {
        "zh-cn": "【可打包】网格打包（{0}×{1}）",
        "en-us": "[Packable] Grid pack ({0}x{1})",
        "fr": "[Emballable] Grille ({0}x{1})",
        "de": "[Verpackbar] Rasterpaket ({0}x{1})",
        "ja": "【梱包可】グリッド梱包（{0}×{1}）",
        "pl": "[Do spakowania] Siatka ({0}x{1})",
        "ru": "[Упаковывается] По сетке ({0}x{1})",
        "es": "[Empaquetable] Cuadrícula ({0}x{1})",
    }),
    "tooltip_pack_stolen_heat": ("ui", {
        "zh-cn": "内含赃物，最高热度 {0}%",
        "en-us": "Contains stolen goods. Highest heat {0}%",
        "fr": "Contient des objets volés (danger max : {0} %)",
        "de": "Enthält Diebesgut (höchstes Risiko: {0} %)",
        "ja": "盗品を含む（最高ヒート値：{0}%）",
        "pl": "Zawiera kradzione towary (maks. uwaga: {0}%)",
        "ru": "Содержит краденое (макс. палево: {0}%)",
        "es": "Contiene artículos robados (riesgo máx.: {0} %)",
    }),
    "ui_thief_pack_partial_stolen": ("ui", {
        "zh-cn": "（{0}/{1} 件赃物，最高热度 {2}%）",
        "en-us": " ({0}/{1} stolen, max heat {2}%)",
        "fr": " ({0}/{1} volé(s), danger max {2} %)",
        "de": " ({0}/{1} gestohlen, max. Risiko {2} %)",
        "ja": "（盗品 {0}/{1}、最高ヒート値 {2}%）",
        "pl": " ({0}/{1} kradzione, maks. uwaga {2}%)",
        "ru": " ({0}/{1} краденое, макс. палево {2}%)",
        "es": " ({0}/{1} robados, riesgo máx. {2} %)",
    }),
    "ui_thief_pack_max_heat": ("ui", {
        "zh-cn": "（最高热度 {0}%）",
        "en-us": " (Max heat {0}%)",
        "fr": " (Danger max {0} %)",
        "de": " (Max. Risiko {0} %)",
        "ja": "（最高ヒート値 {0}%）",
        "pl": " (Maks. uwaga {0}%)",
        "ru": " (Макс. палево {0}%)",
        "es": " (Riesgo máx. {0} %)",
    }),

    # --- Vending Refusal Tooltips ---
    "vending_refuse_blacklisted": ("ui", {
        "zh-cn": "该物品被售卖机禁售",
        "en-us": "item is blacklisted",
        "fr": "article interdit en distributeur",
        "de": "Artikel ist gesperrt",
        "ja": "自動販売機では販売禁止です",
        "pl": "przedmiot jest na czarnej liście",
        "ru": "товар запрещён в автомате",
        "es": "artículo prohibido en la máquina",
    }),
    "vending_refuse_unowned": ("ui", {
        "zh-cn": "该物品不属于你",
        "en-us": "item is not owned",
        "fr": "cet article ne vous appartient pas",
        "de": "Artikel gehört dir nicht",
        "ja": "所有していないアイテムです",
        "pl": "przedmiot nie należy do ciebie",
        "ru": "товар вам не принадлежит",
        "es": "el artículo no es tuyo",
    }),
    "vending_refuse_contraband": ("ui", {
        "zh-cn": "该物品属于违禁品",
        "en-us": "item is contraband",
        "fr": "article de contrebande",
        "de": "Artikel ist Schmuggelware",
        "ja": "禁制品です",
        "pl": "przedmiot to kontrabanda",
        "ru": "товар является контрабандой",
        "es": "artículo de contrabando",
    }),
    "vending_refuse_machine": ("ui", {
        "zh-cn": "售卖机不接收机器",
        "en-us": "machines are refused",
        "fr": "les machines sont refusées",
        "de": "Maschinen werden nicht akzeptiert",
        "ja": "機械類は販売できません",
        "pl": "automat nie przyjmuje maszyn",
        "ru": "автомат не принимает оборудование",
        "es": "no se admiten máquinas",
    }),
    "vending_refuse_container": ("ui", {
        "zh-cn": "售卖机不接收包装内的容器",
        "en-us": "containers inside packs are refused",
        "fr": "les contenants dans un colis sont refusés",
        "de": "Behälter in Paketen werden abgelehnt",
        "ja": "パック内の容器は販売できません",
        "pl": "pojemniki wewnątrz paczek są odrzucane",
        "ru": "контейнеры внутри упаковок не принимаются",
        "es": "no se admiten contenedores dentro de paquetes",
    }),
    "vending_refuse_liquid": ("ui", {
        "zh-cn": "售卖机不接收非酒类液体容器",
        "en-us": "non-wine liquid containers are refused",
        "fr": "les contenants liquides (hors vin) sont refusés",
        "de": "Flüssigkeitsbehälter (außer Wein) werden abgelehnt",
        "ja": "酒類以外の液体容器は販売できません",
        "pl": "pojemniki na płyny (inne niż wino) są odrzucane",
        "ru": "ёмкости с жидкостью (кроме вина) не принимаются",
        "es": "no se admiten recipientes de líquido (salvo vino)",
    }),
    "vending_refuse_empty": ("ui", {
        "zh-cn": "包装是空的",
        "en-us": "pack is empty",
        "fr": "le colis est vide",
        "de": "Paket ist leer",
        "ja": "パックが空です",
        "pl": "paczka jest pusta",
        "ru": "упаковка пуста",
        "es": "el paquete está vacío",
    }),
    "vending_refuse_other": ("ui", {
        "zh-cn": "售卖机拒收该物品",
        "en-us": "item is refused by the vending machine",
        "fr": "article refusé par le distributeur",
        "de": "Artikel wird vom Automaten abgelehnt",
        "ja": "自動販売機で取り扱えないアイテムです",
        "pl": "automat odrzuca ten przedmiot",
        "ru": "автомат не принимает этот товар",
        "es": "la máquina expendedora rechaza este artículo",
    }),
    "vending_refuse_child": ("ui", {
        "zh-cn": "包装内的{0}：{1}",
        "en-us": "{0} inside: {1}",
        "fr": "{0} à l'intérieur : {1}",
        "de": "{0} im Paket: {1}",
        "ja": "内容物「{0}」：{1}",
        "pl": "{0} w środku: {1}",
        "ru": "{0} внутри: {1}",
        "es": "{0} en el interior: {1}",
    }),
    "vending_sale_paused": ("ui", {
        "zh-cn": "暂停销售：{0}",
        "en-us": "Sale paused: {0}",
        "fr": "Vente suspendue : {0}",
        "de": "Verkauf pausiert: {0}",
        "ja": "販売停止中：{0}",
        "pl": "Sprzedaż wstrzymana: {0}",
        "ru": "Продажа приостановлена: {0}",
        "es": "Venta en pausa: {0}",
    }),

    # --- Dialogue (Dr. Jackson) ---
    "dialogue_jackson_1": ("ui", {
        "zh-cn": "我做了台小机器，能把散货装成一袋。今天带了一台来，你可以看看。",
        "en-us": "I built a little machine for bagging loose goods. I brought one along if you'd like a look.",
        "fr": "J'ai bricolé une petite machine pour emballer les marchandises en vrac. J'en ai apporté une si vous voulez y jeter un œil.",
        "de": "Ich habe eine kleine Maschine gebaut, die lose Ware verpackt. Ich habe eine mitgebracht, falls du sie dir ansehen willst.",
        "ja": "バラの品物をまとめて梱包できる小さな機械を作ったんだ。1台持ってきたから、よかったら見てくれ。",
        "pl": "Zbudowałem małą maszynę do pakowania towarów luzem. Przyniosłem jedną, jeśli chcesz rzucić okiem.",
        "ru": "Я собрал небольшую машинку для фасовки товаров россыпью. Принёс одну с собой — можешь взглянуть.",
        "es": "He fabricado una maquinita para empaquetar mercancía suelta. Traje una por si quieres echarle un vistazo.",
    }),
    "dialogue_jackson_2": ("ui", {
        "zh-cn": "把要打包的东西放进投料格，够一批了就按中间的按钮。成品会从右边出来。",
        "en-us": "Load the input, then press the center button when you have enough for a batch. The pack comes out on the right.",
        "fr": "Chargez l'entrée, puis appuyez sur le bouton central dès que vous avez un lot complet. Le colis sort à droite.",
        "de": "Leg die Ware in die Eingabe und drück den mittleren Knopf, sobald eine Charge voll ist. Das Paket kommt rechts heraus.",
        "ja": "左の投入欄に品物を入れて、1回分たまったら中央のボタンを押すだけだ。完成品は右から出てくる。",
        "pl": "Wrzuć towar na wejście, a gdy zbierzesz pełną partię, naciśnij środkowy przycisk. Paczka wyjdzie po prawej.",
        "ru": "Загрузи товар слева, и когда наберётся партия, нажми кнопку посередине. Готовая упаковка выйдет справа.",
        "es": "Carga la entrada y pulsa el botón central cuando tengas suficiente para un lote. El paquete saldrá por la derecha.",
    }),
    "dialogue_jackson_3": ("ui", {
        "zh-cn": "这台我给你摆在柜台上。以后打烊来我店里，也可以看看有没有到货。",
        "en-us": "I'll put this one on the counter. You can also check my shop after closing to see if I have another.",
        "fr": "Je pose celle-ci sur le comptoir. Vous pourrez aussi passer à ma boutique après la fermeture voir si j'en ai d'autres.",
        "de": "Ich stelle diese hier auf den Tresen. Nach Ladenschluss kannst du auch in meinem Laden nachsehen, ob ich weitere habe.",
        "ja": "こいつはカウンターに置いておくよ。欲しくなったら、閉店後に俺の店を覗いてみてくれ。",
        "pl": "Postawię ją na ladzie. Po zamknięciu możesz też zajrzeć do mojego sklepu, czy mam kolejne.",
        "ru": "Эту я поставлю на прилавок. А если понадобится ещё — заглядывай в мою лавку после закрытия.",
        "es": "Te dejo esta en el mostrador. Después de cerrar, también puedes pasarte por mi tienda a ver si tengo más.",
    }),

    # --- Original Items, Liquids & Descriptions ---
    "item_packaging_machine_name": ("items", {
        "zh-cn": "打包机",
        "en-us": "Packaging Machine",
        "fr": "Machine d'emballage",
        "de": "Verpackungsmaschine",
        "ja": "梱包機",
        "pl": "Maszyna pakująca",
        "ru": "Упаковочная машина",
        "es": "Empaquetadora",
    }),
    "item_packaging_machine_desc": ("items", {
        "zh-cn": "放入可打包的商品，再点击打包。",
        "en-us": "Load compatible goods, then press Pack.",
        "fr": "Chargez des articles compatibles, puis appuyez sur Emballer.",
        "de": "Kompatible Waren einlegen und auf Verpacken drücken.",
        "ja": "梱包可能な品物を入れて、「梱包」を押します。",
        "pl": "Włóż kompatybilny towar, a następnie naciśnij Pakuj.",
        "ru": "Загрузите подходящие товары и нажмите «Упаковать».",
        "es": "Carga artículos compatibles y pulsa Empaquetar.",
    }),
    "item_packaging_machine_hardcore_desc": ("items", {
        "zh-cn": "每包耗电 2 点。对机身使用金属锭可同时扩大「投料」和「成品」。",
        "en-us": "Uses 2 power per pack. Use a Metal Ingot on the machine to expand both grids.",
        "fr": "Consomme 2 d'énergie par colis. Utilisez un Lingot de métal sur la machine pour agrandir les deux grilles.",
        "de": "Verbraucht 2 Energie pro Paket. Benutze einen Metallbarren an der Maschine, um beide Raster zu vergrößern.",
        "ja": "1梱包につき2エネルギー消費。インゴットを本体に使うと投入・出力の両方を拡張できます。",
        "pl": "Zużywa 2 energii na paczkę. Użyj Sztabki metalu na maszynie, aby powiększyć obie siatki.",
        "ru": "Расходует 2 энергии на упаковку. Примените Слиток металла к машине, чтобы расширить обе сетки.",
        "es": "Usa 2 de energía por paquete. Usa un Lingote de metal en la máquina para ampliar ambas cuadrículas.",
    }),
    "item_pack_desc": ("items", {
        "zh-cn": "可打开取出里面的物品。",
        "en-us": "Open to remove the contents.",
        "fr": "Ouvrez pour retirer le contenu.",
        "de": "Öffnen, um den Inhalt herauszunehmen.",
        "ja": "開いて中身を取り出せます。",
        "pl": "Otwórz, aby wyjąć zawartość.",
        "ru": "Откройте, чтобы достать содержимое.",
        "es": "Ábrelo para sacar el contenido.",
    }),
    "item_sealed_pack_desc": ("items", {
        "zh-cn": "打开后可取出或放入物品。",
        "en-us": "Open to take out or add items.",
        "fr": "Ouvrez-le pour retirer ou ajouter des objets.",
        "de": "Öffnen, um Gegenstände zu entnehmen oder hinzuzufügen.",
        "ja": "開いてアイテムを出し入れできます。",
        "pl": "Otwórz, aby wyjmować i dokładać przedmioty.",
        "ru": "Откройте, чтобы доставать и добавлять предметы.",
        "es": "Ábrelo para sacar o añadir objetos.",
    }),
    "item_double_click_pack_desc": ("items", {
        "zh-cn": "激活拆开后直接取出里面的全部物品。",
        "en-us": "Activate to unpack all contents.",
        "fr": "Activez pour déballer tout le contenu.",
        "de": "Aktivieren, um den gesamten Inhalt auszupacken.",
        "ja": "起動して開封すると中身をすべて取り出します。",
        "pl": "Aktywuj, aby rozpakować całą zawartość.",
        "ru": "Активируйте, чтобы распаковать всё содержимое.",
        "es": "Actívalo para desempaquetar todo el contenido.",
    }),
    "item_coffee_name": ("items", {
        "zh-cn": "咖啡",
        "en-us": "Coffee",
        "fr": "Café",
        "de": "Kaffee",
        "ja": "コーヒー",
        "pl": "Kawa",
        "ru": "Кофе",
        "es": "Café",
    }),
    "item_coffee_desc": ("items", {
        "zh-cn": "由水和咖啡因按 5∶3 制成，按纯度分级。",
        "en-us": "Made from water and caffeine at 5:3. Graded by purity.",
        "fr": "Préparé avec de l'eau et de la caféine (5:3). Classé selon la pureté.",
        "de": "Aus Wasser und Koffein im Verhältnis 5:3. Nach Reinheit eingestuft.",
        "ja": "水とカフェインを5:3で調合。純度で等級が決まります。",
        "pl": "Z wody i kofeiny w proporcji 5:3. Klasa zależy od czystości.",
        "ru": "Из воды и кофеина в пропорции 5:3. Класс зависит от чистоты.",
        "es": "Hecho con agua y cafeína en proporción 5:3. Se clasifica por pureza.",
    }),
    "item_self_cleaning_filter_desc": ("items", {
        "zh-cn": "由 6 个高级滤水器合成。耐久上限和装槽后的每周期自净恢复量均为单件的 9 倍，不可拆分。",
        "en-us": "Combines 6 advanced filters. 9× durability and recovery per cycle while installed. Cannot be unpacked.",
        "fr": "6 filtres avancés. Durabilité et régénération par cycle en place ×9. Indémontable.",
        "de": "Aus 6 erweiterten Filtern. Haltbarkeit und Regeneration pro Zyklus im Einsatz ×9. Nicht zerlegbar.",
        "ja": "高性能フィルター6個を合成。耐久上限と装着時の毎周期の回復量は9倍。分解不可。",
        "pl": "Z 6 zaawansowanych filtrów. Trwałość i regeneracja na cykl po zamontowaniu ×9. Nie można rozłożyć.",
        "ru": "Из 6 улучшенных фильтров. Прочность и восстановление за цикл в слоте ×9. Разобрать нельзя.",
        "es": "Combina 6 filtros avanzados. Durabilidad y recuperación por ciclo instalado ×9. No se puede desmontar.",
    }),
    "item_large_water_filter_name": ("items", {
        "zh-cn": "大型滤水器",
        "en-us": "Large Water Filter",
        "fr": "Grand filtre à eau",
        "de": "Großer Wasserfilter",
        "ja": "大型ろ過器",
        "pl": "Duży filtr do wody",
        "ru": "Большой фильтр для воды",
        "es": "Filtro de agua grande",
    }),
    "item_large_water_filter_desc": ("items", {
        "zh-cn": "由 6 个滤水器打包而成，耐久上限为普通滤水器的 9 倍，不可拆分。",
        "en-us": "Packed from 6 water filters with 9x max durability. Cannot be unpacked.",
        "fr": "Assemblé à partir de 6 filtres à eau, avec 9x la durabilité maximale. Indémontable.",
        "de": "Aus 6 Wasserfiltern kombiniert, mit 9-facher Maximalhaltbarkeit. Nicht zerlegbar.",
        "ja": "6個のろ過器から合成。最大耐久度は通常の9倍。分解不可。",
        "pl": "Złożony z 6 filtrów do wody, ma 9x większą wytrzymałość maksymalną. Nie można rozłożyć.",
        "ru": "Собран из 6 фильтров для воды, имеет в 9 раз больший запас прочности. Разобрать нельзя.",
        "es": "Combinado de 6 filtros de agua con 9 veces la durabilidad máxima. No se puede desmontar.",
    }),
    "item_common_chem_pack_name": ("items", {
        "zh-cn": "专业化学用品（基础）",
        "en-us": "Pro Basic Chemical Supplies",
        "fr": "Matériel chimique pro (commun)",
        "de": "Profi-Chemiezubehör (gewöhnlich)",
        "ja": "業務用化学用品（一般）",
        "pl": "Profesjonalne środki chemiczne (zwykłe)",
        "ru": "Проф. химические припасы (обычные)",
        "es": "Suministros químicos pro (común)",
    }),
    "item_common_chem_pack_desc": ("items", {
        "zh-cn": "激活拆开后取出原版基础化学用品大瓶装，其他模组新增的产物会按 4 份原样一并拆出。请先留出摆放空间。",
        "en-us": "Activate to unpack large bottles of vanilla basic chemical supplies; extra items added by other mods unpack as 4 standard units. Leave room first.",
        "fr": "Activez pour déballer les grandes bouteilles du matériel chimique de base ; les objets ajoutés par d'autres mods sortent tels quels en 4 exemplaires. Prévoyez de la place.",
        "de": "Aktivieren, um große Flaschen des Basis-Chemiezubehörs auszupacken; von anderen Mods ergänzte Artikel erscheinen unverändert zu je 4 Stück. Vorher Platz schaffen.",
        "ja": "起動して開封すると、バニラ通常化学用品の大瓶を取り出します。他MODで追加された品はそのまま4個分まとめて取り出されます。空きを確保してください。",
        "pl": "Aktywuj, aby wypakować duże butelki zwykłych środków chemicznych z gry; przedmioty dodane przez inne mody wypadają bez zmian po 4 sztuki. Zostaw wcześniej miejsce.",
        "ru": "Активируйте, чтобы получить большие бутылки обычных базовых химикатов; предметы, добавленные другими модами, распаковываются без изменений по 4 шт. Освободите место.",
        "es": "Actívalo para sacar botellas grandes de los suministros químicos básicos del juego base; los artículos añadidos por otros mods salen tal cual en 4 unidades. Deja espacio.",
    }),
    "item_common_chem_pack_beta_desc": ("items", {
        "zh-cn": "激活拆开后取出原版基础化学用品大瓶装，其他模组新增的产物会按 4 份原样一并拆出。请先留出摆放空间。",
        "en-us": "Activate to unpack large bottles of vanilla basic chemical supplies; extra items added by other mods unpack as 4 standard units. Leave room first.",
        "fr": "Activez pour déballer les grandes bouteilles du matériel chimique de base ; les objets ajoutés par d'autres mods sortent tels quels en 4 exemplaires. Prévoyez de la place.",
        "de": "Aktivieren, um große Flaschen des Basis-Chemiezubehörs auszupacken; von anderen Mods ergänzte Artikel erscheinen unverändert zu je 4 Stück. Vorher Platz schaffen.",
        "ja": "起動して開封すると、バニラ通常化学用品の大瓶を取り出します。他MODで追加された品はそのまま4個分まとめて取り出されます。空きを確保してください。",
        "pl": "Aktywuj, aby wypakować duże butelki zwykłych środków chemicznych z gry; przedmioty dodane przez inne mody wypadają bez zmian po 4 sztuki. Zostaw wcześniej miejsce.",
        "ru": "Активируйте, чтобы получить большие бутылки обычных базовых химикатов; предметы, добавленные другими модами, распаковываются без изменений по 4 шт. Освободите место.",
        "es": "Actívalo para sacar botellas grandes de los suministros químicos básicos del juego base; los artículos añadidos por otros mods salen tal cual en 4 unidades. Deja espacio.",
    }),
    "item_large_sulfur_bottle_name": ("items", {
        "zh-cn": "大号硫磺瓶",
        "en-us": "Large Sulfur Bottle",
        "fr": "Grand flacon de soufre",
        "de": "Große Schwefelflasche",
        "ja": "大型硫黄ボトル",
        "pl": "Duża butelka siarki",
        "ru": "Большая бутылка серы",
        "es": "Botella grande de azufre",
    }),
    "item_large_catalytic_culture_bottle_name": ("items", {
        "zh-cn": "大号催化菌种瓶",
        "en-us": "Large Catalytic Culture Bottle",
        "fr": "Grand flacon de culture catalytique",
        "de": "Große Flasche katalytischer Kultur",
        "ja": "大型触媒培養ボトル",
        "pl": "Duża butelka kultury katalitycznej",
        "ru": "Большая бутылка каталитической культуры",
        "es": "Botella grande de cultivo catalítico",
    }),
    "item_large_saltpeter_bottle_name": ("items", {
        "zh-cn": "大号硝石瓶",
        "en-us": "Large Saltpeter Bottle",
        "fr": "Grand flacon de salpêtre",
        "de": "Große Salpeterflasche",
        "ja": "大型硝石ボトル",
        "pl": "Duża butelka saletry",
        "ru": "Большая бутылка селитры",
        "es": "Botella grande de salitre",
    }),
    "item_large_alcohol_bottle_name": ("items", {
        "zh-cn": "一大瓶酒精",
        "en-us": "Large Alcohol Bottle",
        "fr": "Grande bouteille d'alcool",
        "de": "Große Alkoholflasche",
        "ja": "大型アルコール瓶",
        "pl": "Duża butelka alkoholu",
        "ru": "Большая бутылка алкоголя",
        "es": "Bote grande de alcohol",
    }),
    "item_large_acid_bottle_name": ("items", {
        "zh-cn": "大号酸性溶液瓶",
        "en-us": "Large Acid Bottle",
        "fr": "Grande bouteille de solution acide",
        "de": "Große Flasche mit Säurelösung",
        "ja": "大型酸性溶液瓶",
        "pl": "Duża butelka roztworu kwasowego",
        "ru": "Большая бутылка кислотного раствора",
        "es": "Bote grande de solución ácida",
    }),
    "item_large_base_bottle_name": ("items", {
        "zh-cn": "大号碱性溶液瓶",
        "en-us": "Large Base Bottle",
        "fr": "Grande bouteille de solution basique",
        "de": "Große Flasche mit Basenlösung",
        "ja": "大型塩基性溶液瓶",
        "pl": "Duża butelka roztworu zasadowego",
        "ru": "Большая бутылка щелочного раствора",
        "es": "Bote grande de solución base",
    }),
    "item_large_lipobond_bottle_name": ("items", {
        "zh-cn": "大号脂合剂瓶",
        "en-us": "Large Lipobond Agent Bottle",
        "fr": "Grande bouteille d'agent lipo-agglomérant",
        "de": "Große Flasche mit Fettbinder",
        "ja": "大型リポボンド剤瓶",
        "pl": "Duża butelka czynnika wiążącego lipidy",
        "ru": "Большая бутылка жиросвязывающего агента",
        "es": "Bote grande de coagulante de grasas",
    }),
    "item_restricted_chem_pack_name": ("items", {
        "zh-cn": "专业化学用品（管制）",
        "en-us": "Pro Restricted Chemical Supplies",
        "fr": "Matériel chimique pro (interdit)",
        "de": "Profi-Chemiezubehör (reglementiert)",
        "ja": "業務用化学用品（制限）",
        "pl": "Profesjonalne środki chemiczne (objęte ograniczeniami)",
        "ru": "Проф. химические припасы (ограниченного доступа)",
        "es": "Suministros químicos pro (acceso restringido)",
    }),
    "item_restricted_chem_pack_desc": ("items", {
        "zh-cn": "激活拆开后取出原版管制化学用品大瓶装，其他模组新增的产物会按 4 份原样一并拆出。请先留出摆放空间。",
        "en-us": "Activate to unpack large bottles of vanilla restricted chemical supplies; extra items added by other mods unpack as 4 standard units. Leave room first.",
        "fr": "Activez pour déballer les grandes bouteilles du matériel chimique interdit du jeu ; les objets ajoutés par d'autres mods sortent tels quels en 4 exemplaires. Prévoyez de la place.",
        "de": "Aktivieren, um große Flaschen des reglementierten Basis-Chemiezubehörs auszupacken; von anderen Mods ergänzte Artikel erscheinen unverändert zu je 4 Stück. Vorher Platz schaffen.",
        "ja": "起動して開封すると、バニラ制限化学用品の大瓶を取り出します。他MODで追加された品はそのまま4個分まとめて取り出されます。空きを確保してください。",
        "pl": "Aktywuj, aby wypakować duże butelki objętych ograniczeniami środków chemicznych z gry; przedmioty dodane przez inne mody wypadają bez zmian po 4 sztuki. Zostaw wcześniej miejsce.",
        "ru": "Активируйте, чтобы получить большие бутылки базовых химикатов ограниченного доступа; предметы, добавленные другими модами, распаковываются без изменений по 4 шт. Освободите место.",
        "es": "Actívalo para sacar botellas grandes de los suministros químicos restringidos del juego base; los artículos añadidos por otros mods salen tal cual en 4 unidades. Deja espacio.",
    }),
    "item_restricted_chem_pack_beta_desc": ("items", {
        "zh-cn": "激活拆开后取出原版管制化学用品大瓶装，其他模组新增的产物会按 4 份原样一并拆出。请先留出摆放空间。",
        "en-us": "Activate to unpack large bottles of vanilla restricted chemical supplies; extra items added by other mods unpack as 4 standard units. Leave room first.",
        "fr": "Activez pour déballer les grandes bouteilles du matériel chimique interdit du jeu ; les objets ajoutés par d'autres mods sortent tels quels en 4 exemplaires. Prévoyez de la place.",
        "de": "Aktivieren, um große Flaschen des reglementierten Basis-Chemiezubehörs auszupacken; von anderen Mods ergänzte Artikel erscheinen unverändert zu je 4 Stück. Vorher Platz schaffen.",
        "ja": "起動して開封すると、バニラ制限化学用品の大瓶を取り出します。他MODで追加された品はそのまま4個分まとめて取り出されます。空きを確保してください。",
        "pl": "Aktywuj, aby wypakować duże butelki objętych ograniczeniami środków chemicznych z gry; przedmioty dodane przez inne mody wypadają bez zmian po 4 sztuki. Zostaw wcześniej miejsce.",
        "ru": "Активируйте, чтобы получить большие бутылки базовых химикатов ограниченного доступа; предметы, добавленные другими модами, распаковываются без изменений по 4 шт. Освободите место.",
        "es": "Actívalo para sacar botellas grandes de los suministros químicos restringidos del juego base; los artículos añadidos por otros mods salen tal cual en 4 unidades. Deja espacio.",
    }),
    "item_large_precursor_bottle_name": ("items", {
        "zh-cn": "大号N-羟甲基碱溶液瓶",
        "en-us": "Large N-Methylol Base Bottle",
        "fr": "Grande bouteille de N-Methylol basique",
        "de": "Große Flasche mit N-Methylol-Base",
        "ja": "大型N-メチロール塩基瓶",
        "pl": "Duża butelka bazy N-metylolowej",
        "ru": "Большая бутылка N-метилолового основания",
        "es": "Bote grande de solución de n-metilol",
    }),
    "item_large_reducing_agent_bottle_name": ("items", {
        "zh-cn": "大号还原剂瓶",
        "en-us": "Large Reducing Agent Bottle",
        "fr": "Grande bouteille d'agent réducteur",
        "de": "Große Flasche mit Reduktionsmittel",
        "ja": "大型還元剤瓶",
        "pl": "Duża butelka reduktora",
        "ru": "Большая бутылка восстановителя",
        "es": "Bote grande de agente reductor",
    }),
    "item_slag_chip_name": ("items", {
        "zh-cn": "炉渣回收芯片",
        "en-us": "Slag Recovery Chip",
        "fr": "Puce de récupération de scories",
        "de": "Schlacken-Rückgewinnungschip",
        "ja": "スラグ回収チップ",
        "pl": "Moduł odzysku żużla",
        "ru": "Чип извлечения шлака",
        "es": "Chip de recuperación de escoria",
    }),
    "item_slag_chip_desc": ("items", {
        "zh-cn": "装入熔炉后，从金属矿石回收黄晶炉渣。",
        "en-us": "Install in a furnace to recover yellow crystal slag from Metal Ore.",
        "fr": "Installez dans un four pour récupérer des scories à cristaux jaunes à partir de minerai de métal.",
        "de": "Im Schmelzofen installieren, um Gelbkristallschlacke aus Metallerz zu gewinnen.",
        "ja": "溶鉱炉に取り付けると、鉱石の製錬時に黄晶スラグを回収できます。",
        "pl": "Zainstaluj w piecu, aby odzyskiwać żółtokrystaliczny żużel z rudy metalu.",
        "ru": "Установите в горн, чтобы получать жёлтокристаллический шлак при плавке металлической руды.",
        "es": "Instálalo en una fragua para recuperar escoria de cristal amarillo del mineral.",
    }),
    "item_yellow_crystal_slag_name": ("items", {
        "zh-cn": "黄晶炉渣",
        "en-us": "Yellow Crystal Slag",
        "fr": "Scories à cristaux jaunes",
        "de": "Gelbkristallschlacke",
        "ja": "黄晶スラグ",
        "pl": "Żółtokrystaliczny żużel",
        "ru": "Жёлтокристаллический шлак",
        "es": "Escoria de cristal amarillo",
    }),
    "item_yellow_crystal_slag_desc": ("items", {
        "zh-cn": "可用搅拌机处理。",
        "en-us": "Process in a blender.",
        "fr": "À traiter dans un mixeur.",
        "de": "Im Mixer verarbeiten.",
        "ja": "ブレンダーで処理できます。",
        "pl": "Przetwórz w blenderze.",
        "ru": "Обрабатывается в блендере.",
        "es": "Procesar en una mezcladora.",
    }),
    "item_yellow_crystal_slag_flavor": ("items", {
        "zh-cn": "以前有工人会从炉渣桶里挑出带黄晶的碎块，给孩子当宝石玩。",
        "en-us": "Workers used to pick yellow crystals out of the slag bin for their kids to play with as pretend gems.",
        "fr": "Autrefois, les ouvriers récupéraient les éclats jaunes dans les bennes à scories pour en faire de fausses pierres précieuses à leurs enfants.",
        "de": "Früher suchten Arbeiter gelbe Kristalle aus dem Schlackebehälter, damit ihre Kinder damit wie mit Edelsteinen spielen konnten.",
        "ja": "昔、作業員たちがスラグ桶から黄色い結晶片を拾っては、子どもに宝石ごっこ用として渡していたという。",
        "pl": "Dawniej robotnicy wygrzebywali żółte kryształki z pojemników na żużel, żeby dzieci bawiły się nimi jak klejnotami.",
        "ru": "Раньше рабочие выковыривали жёлтые кристаллы из баков со шлаком и отдавали детям играть вместо самоцветов.",
        "es": "Antes los obreros sacaban cristales amarillos del cubo de escoria para que sus hijos jugaran a que eran gemas.",
    }),
    "liquid_yellow_crystal_powder": ("items", {
        "zh-cn": "黄晶粉",
        "en-us": "Yellow Crystal Powder",
        "fr": "Poudre de cristal jaune",
        "de": "Gelbkristallpulver",
        "ja": "黄晶パウダー",
        "pl": "Proszek żółtokrystaliczny",
        "ru": "Жёлтокристаллический порошок",
        "es": "Polvo de cristal amarillo",
    }),
    "liquid_yellow_crystal_extract": ("items", {
        "zh-cn": "黄晶萃取液",
        "en-us": "Yellow Crystal Extract",
        "fr": "Extrait de cristal jaune",
        "de": "Gelbkristallextrakt",
        "ja": "黄晶抽出液",
        "pl": "Ekstrakt żółtokrystaliczny",
        "ru": "Экстракт жёлтых кристаллов",
        "es": "Extracto de cristal amarillo",
    }),
    "liquid_yeast_component": ("items", {
        "zh-cn": "酵母成分",
        "en-us": "Yeast Component",
        "fr": "Extrait de levure",
        "de": "Hefekomponente",
        "ja": "酵母成分",
        "pl": "Składnik drożdżowy",
        "ru": "Дрожжевой компонент",
        "es": "Componente de levadura",
    }),
    "liquid_steroid_intermediate": ("items", {
        "zh-cn": "甾体中间体",
        "en-us": "Steroid Intermediate",
        "fr": "Intermédiaire stéroïdien",
        "de": "Steroid-Zwischenprodukt",
        "ja": "ステロイド中間体",
        "pl": "Półprodukt steroidowy",
        "ru": "Стероидный полупродукт",
        "es": "Intermedio esteroideo",
    }),
    "item_formula_note_name": ("items", {
        "zh-cn": "{0}配方",
        "en-us": "{0} Formula",
        "fr": "Formule : {0}",
        "de": "Formel: {0}",
        "ja": "{0}レシピ",
        "pl": "Receptura: {0}",
        "ru": "Рецепт: {0}",
        "es": "Fórmula: {0}",
    }),
    "note_zyanide_body": ("items", {
        "zh-cn": (
            "第1步：回收炉渣\n"
            "- 在熔炉装上炉渣回收芯片，用金属矿石炼锭，取出黄晶炉渣\n"
            "第2步：酸萃取\n"
            "- 用搅拌机处理炉渣，按黄晶粉体积等量加酸\n"
            "- 加热至85–95°C，制成黄晶萃取液\n"
            "第3步：转制\n"
            "- 降至45–55°C，再加碱。中和残酸后，碱的体积须与萃取液等量才能全部转制\n"
            "第4步：过滤和蒸发\n"
            "- 用韧棉织物滤去不溶性碎屑，再用蒸发器干燥\n"
            "第5步：成型\n"
            "- 在化学制剂成型机中选择“山奈德片”，每片用0.6 mL干料"
        ),
        "en-us": (
            "Step 1: Recover slag\n"
            "- Fit a Slag Recovery Chip to the furnace. Smelt Metal Ore and collect the yellow crystal slag.\n"
            "Step 2: Acid extraction\n"
            "- Blend the slag, add acid to match the powder volume, and heat to 85–95°C to make Yellow Crystal Extract.\n"
            "Step 3: Conversion\n"
            "- Cool to 45–55°C and add base. For full conversion, match the extract volume with the base left after neutralization.\n"
            "Step 4: Filter and evaporate\n"
            "- Filter out insoluble debris with kotton fabric. Dry the mixture in the evaporator.\n"
            "Step 5: Press\n"
            "- Select Zyanide Pill on the Chem Finisher. Each pill takes 0.6 mL of dry material."
        ),
        "fr": (
            "Étape 1 : Récupérer les scories\n"
            "- Installez une puce de récupération de scories dans le four et fondez du minerai de métal.\n"
            "Étape 2 : Extraction acide\n"
            "- Mixez les scories, ajoutez autant d'acide que de poudre en volume et chauffez à 85–95 °C pour obtenir l'extrait.\n"
            "Étape 3 : Conversion\n"
            "- À 45–55 °C, ajoutez de la base. Pour tout convertir, il doit en rester autant que d'extrait après neutralisation.\n"
            "Étape 4 : Filtration et évaporation\n"
            "- Filtrez les débris avec du koton tissé, puis séchez à l'évaporateur.\n"
            "Étape 5 : Finition\n"
            "- Sélectionnez Zyanide au poste de finition (0,6 mL de matière sèche par pilule)."
        ),
        "de": (
            "Schritt 1: Schlacke gewinnen\n"
            "- Schlacken-Rückgewinnungschip in den Schmelzofen einsetzen und Metallerz einschmelzen.\n"
            "Schritt 2: Säureextraktion\n"
            "- Schlacke im Mixer zerkleinern, gleich viel Säure wie Pulver zugeben und bei 85–95 °C extrahieren.\n"
            "Schritt 3: Umwandlung\n"
            "- Auf 45–55 °C abkühlen und Base zugeben. Für die vollständige Umwandlung muss das Basenvolumen nach der Neutralisation dem Extrakt entsprechen.\n"
            "Schritt 4: Filtern und verdampfen\n"
            "- Rückstände mit Kaumwollstoff filtern und im Verdampfer trocknen.\n"
            "Schritt 5: Pressen\n"
            "- Im Chemikalien-Konfektionsmodul Zyanid-Pille wählen (0,6 mL Trockenmasse pro Pille)."
        ),
        "ja": (
            "手順1：スラグ回収\n"
            "- 溶鉱炉にスラグ回収チップを装着し、鉱石を製錬して黄晶スラグを得る。\n"
            "手順2：酸抽出\n"
            "- スラグをブレンダーで処理し、黄晶パウダーと同じ体積の酸を加え、85〜95°Cで抽出する。\n"
            "手順3：転化\n"
            "- 45〜55°Cに冷やして塩基を加える。全量を転化するには、中和後の塩基を抽出液と同じ体積にする。\n"
            "手順4：ろ過と蒸発\n"
            "- コットン生地で不溶性の破片をろ過し、エバポレーターで乾燥させる。\n"
            "手順5：成形\n"
            "- 化学フィニッシャーで「ジアン化物錠剤」を選択（1錠あたり乾燥原料0.6 mL）。"
        ),
        "pl": (
            "Krok 1: Odzysk żużla\n"
            "- Zamontuj moduł odzysku żużla w piecu i przetop rudę metalu na żółtokrystaliczny żużel.\n"
            "Krok 2: Ekstrakcja kwasem\n"
            "- Zblenduj żużel, dodaj tyle kwasu, ile jest proszku, i podgrzej do 85–95°C, aby uzyskać ekstrakt.\n"
            "Krok 3: Konwersja\n"
            "- Ostudź do 45–55°C i dodaj zasady. Do pełnej konwersji po neutralizacji ma jej zostać objętościowo tyle, ile jest ekstraktu.\n"
            "Krok 4: Filtracja i odparowanie\n"
            "- Odfiltruj osad przez tkaninę z baxełny i wysusz mieszankę w parowniku.\n"
            "Krok 5: Formowanie\n"
            "- Wybierz Tabletkę zyjanku w wykańczaczu chemicznym (0,6 mL suchej masy na sztukę)."
        ),
        "ru": (
            "Шаг 1: Сбор шлака\n"
            "- Установите чип извлечения шлака в горн и переплавьте металлическую руду в жёлтокристаллический шлак.\n"
            "Шаг 2: Кислотная экстракция\n"
            "- Измельчите шлак в блендере, добавьте кислоту в объёме порошка и получите экстракт при 85–95°C.\n"
            "Шаг 3: Преобразование\n"
            "- Остудите до 45–55°C и добавьте щёлочь. Для полного преобразования её объём после нейтрализации должен равняться объёму экстракта.\n"
            "Шаг 4: Фильтрация и сушка\n"
            "- Отфильтруйте осадок через коттоновую ткань и высушите смесь в испарителе.\n"
            "Шаг 5: Прессование\n"
            "- Выберите «Таблетка зианида» в упаковщике химической продукции (0,6 мл сухого сырья на шт.)."
        ),
        "es": (
            "Paso 1: Recuperar escoria\n"
            "- Instala un chip de recuperación de escoria en la fragua y funde mineral para obtener escoria de cristal amarillo.\n"
            "Paso 2: Extracción ácida\n"
            "- Tritura la escoria, añade el mismo volumen de ácido que de polvo y calienta a 85–95 °C para obtener el extracto.\n"
            "Paso 3: Conversión\n"
            "- Enfría a 45–55 °C y añade base. Para convertir todo el extracto, tras neutralizar debe quedar el mismo volumen de base que de extracto.\n"
            "Paso 4: Filtrado y evaporación\n"
            "- Filtra los restos con tela de alkotón y seca la mezcla en el vaporizador.\n"
            "Paso 5: Acabado\n"
            "- Selecciona Píldora de zianirina en la estación de acabado (0,6 mL de material seco por píldora)."
        ),
    }),
    "note_birth_control_body": ("items", {
        "zh-cn": (
            "第1步：原料准备\n"
            "- 用搅拌机处理酵母或超级酵母。另取含植物质的加工液，例如搅拌后的食用帽菇\n"
            "第2步：发酵\n"
            "- 混合植物质与酵母成分，按体积约8∶1投料\n"
            "- 保持28–40°C，直到生成甾体中间体\n"
            "第3步：转制\n"
            "- 将同一容器升至45–55°C，让甾体中间体转成避孕药成分\n"
            "第4步：过滤和蒸发\n"
            "- 用普通滤水器滤去碎屑和剩余酵母成分，再用蒸发器干燥\n"
            "第5步：成型\n"
            "- 在化学制剂成型机中选择“避孕药”，每片用0.1 mL干料"
        ),
        "en-us": (
            "Step 1: Prepare ingredients\n"
            "- Blend Yeast or Super Yeast. Prepare a mixture containing plant matter, such as blended meal caps.\n"
            "Step 2: Ferment\n"
            "- Mix plant matter and yeast component at about 8:1 by volume. Hold at 28–40°C to make the steroid intermediate.\n"
            "Step 3: Convert\n"
            "- Heat the same container to 45–55°C to turn the intermediate into contraceptive.\n"
            "Step 4: Filter and evaporate\n"
            "- Remove debris and leftover yeast component with a standard water filter. Dry the mixture in the evaporator.\n"
            "Step 5: Press\n"
            "- Select Birth Control Pill on the Chem Finisher. Each pill takes 0.1 mL of dry material."
        ),
        "fr": (
            "Étape 1 : Préparer les ingrédients\n"
            "- Mixez de la levure ou de la super levure. Préparez un mélange contenant de la matière végétale (ex. amanite comestible mixée).\n"
            "Étape 2 : Fermentation\n"
            "- Mélangez matière végétale et extrait de levure à environ 8:1, puis maintenez à 28–40 °C pour obtenir l'intermédiaire stéroïdien.\n"
            "Étape 3 : Conversion\n"
            "- Chauffez le même récipient à 45–55 °C pour le convertir en contraceptif.\n"
            "Étape 4 : Filtration et évaporation\n"
            "- Filtrez les résidus avec un filtre à eau standard, puis séchez à l'évaporateur.\n"
            "Étape 5 : Finition\n"
            "- Sélectionnez Pilules contraceptives au poste de finition (0,1 mL de matière sèche par pilule)."
        ),
        "de": (
            "Schritt 1: Zutaten vorbereiten\n"
            "- Hefe oder Superhefe mixen. Eine Mischung mit Pflanzenmaterial ansetzen (z. B. gemixte Mahlkappe).\n"
            "Schritt 2: Gärung\n"
            "- Pflanzenmaterial und Hefekomponente etwa 8:1 mischen und bei 28–40 °C zu Steroid-Zwischenprodukt vergären.\n"
            "Schritt 3: Umwandlung\n"
            "- Denselben Behälter auf 45–55 °C erhitzen, um das Zwischenprodukt umzuwandeln.\n"
            "Schritt 4: Filtern und verdampfen\n"
            "- Rückstände mit einem normalen Wasserfilter entfernen und im Verdampfer trocknen.\n"
            "Schritt 5: Pressen\n"
            "- Im Chemikalien-Konfektionsmodul Antibabypille wählen (0,1 mL Trockenmasse pro Pille)."
        ),
        "ja": (
            "手順1：原料の準備\n"
            "- 酵母または超酵母をブレンダーで処理し、植物性物質を含む液（ミールキノコなど）も用意する。\n"
            "手順2：発酵\n"
            "- 植物性物質と酵母成分を約8:1で混ぜ、28〜40°Cを保ってステロイド中間体を作る。\n"
            "手順3：転化\n"
            "- 同じ容器を45〜55°Cに加熱し、避妊薬成分へ転化させる。\n"
            "手順4：ろ過と蒸発\n"
            "- 通常のろ過器で破片と残余の酵母成分を取り除き、エバポレーターで乾燥させる。\n"
            "手順5：成形\n"
            "- 化学フィニッシャーで「避妊薬」を選択（1錠あたり乾燥原料0.1 mL）。"
        ),
        "pl": (
            "Krok 1: Przygotuj składniki\n"
            "- Zblenduj drożdże lub superdrożdże. Przygotuj płyn z materią roślinną (np. zblendowaną jedzeniówkę).\n"
            "Krok 2: Fermentacja\n"
            "- Zmieszaj materię roślinną ze składnikiem drożdżowym w proporcji ok. 8:1 i utrzymuj 28–40°C.\n"
            "Krok 3: Konwersja\n"
            "- Podgrzej ten sam pojemnik do 45–55°C, aby przekształcić półprodukt w środek antykoncepcyjny.\n"
            "Krok 4: Filtracja i odparowanie\n"
            "- Przefiltruj zwykłym filtrem do wody i wysusz w parowniku.\n"
            "Krok 5: Formowanie\n"
            "- Wybierz Tabletkę antykoncepcyjną w wykańczaczu chemicznym (0,1 mL suchej masy na sztukę)."
        ),
        "ru": (
            "Шаг 1: Подготовка сырья\n"
            "- Измельчите дрожжи или супер-дрожжи в блендере. Подготовьте раствор с растительной массой (например, из съедобника).\n"
            "Шаг 2: Брожение\n"
            "- Смешайте растительную массу и дрожжевой компонент в пропорции ~8:1 и держите 28–40°C до получения стероидного полупродукта.\n"
            "Шаг 3: Преобразование\n"
            "- Нагрейте ту же ёмкость до 45–55°C для превращения полупродукта в контрацептив.\n"
            "Шаг 4: Фильтрация и сушка\n"
            "- Отфильтруйте примеси обычным фильтром для воды и высушите в испарителе.\n"
            "Шаг 5: Прессование\n"
            "- Выберите «Противозачаточные таблетки» в упаковщике химической продукции (0,1 мл сухого сырья на шт.)."
        ),
        "es": (
            "Paso 1: Preparar ingredientes\n"
            "- Mezcla levadura o superlevadura. Prepara una mezcla con materia vegetal (p. ej., amanita comestible triturada).\n"
            "Paso 2: Fermentación\n"
            "- Mezcla materia vegetal y componente de levadura en proporción ~8:1 y mantén a 28–40 °C para crear el intermedio esteroideo.\n"
            "Paso 3: Conversión\n"
            "- Calienta el mismo recipiente a 45–55 °C para convertirlo en anticonceptivo.\n"
            "Paso 4: Filtrado y evaporación\n"
            "- Filtra los restos con un filtro de agua estándar y seca la mezcla en el vaporizador.\n"
            "Paso 5: Acabado\n"
            "- Selecciona Píldora anticonceptiva en la estación de acabado (0,1 mL de material seco por píldora)."
        ),
    }),

    # --- Settings (ESC -> Options -> Artisan Workshop) ---
    "settings_warn_restart": ("settings", {
        "zh-cn": "重启游戏",
        "en-us": "restarting the game",
        "fr": "de redémarrer le jeu",
        "de": "einen Neustart des Spiels",
        "ja": "ゲームの再起動",
        "pl": "ponownego uruchomienia gry",
        "ru": "перезапуска игры",
        "es": "reiniciar el juego",
    }),
    "settings_warn_clear_drugs": ("settings", {
        "zh-cn": "（关闭已有存档前请先清理相关物品与液体）",
        "en-us": "(Clear related items and liquids before disabling on an existing save.)",
        "fr": "(Retirez les objets et liquides associés avant de désactiver sur une sauvegarde existante.)",
        "de": "(Entferne zugehörige Gegenstände und Flüssigkeiten vor dem Deaktivieren in einem bestehenden Spielstand.)",
        "ja": "（既存セーブでオフにする前に、関連アイテムと液体を処分してください）",
        "pl": "(Przed wyłączeniem w istniejącym zapisie usuń powiązane przedmioty i płyny.)",
        "ru": "(Перед отключением в существующем сохранении уберите связанные предметы и жидкости.)",
        "es": "(Limpia los objetos y líquidos relacionados antes de desactivar en una partida guardada.)",
    }),
    "settings_warn_remove_filters": ("settings", {
        "zh-cn": "（关闭已有存档前请先取出桶与罐内滤芯）",
        "en-us": "(Remove installed filters before disabling on an existing save.)",
        "fr": "(Retirez les filtres installés avant de désactiver sur une sauvegarde existante.)",
        "de": "(Entferne eingesetzte Filter vor dem Deaktivieren in einem bestehenden Spielstand.)",
        "ja": "（既存セーブでオフにする前に、装着済みのろ過器を取り出してください）",
        "pl": "(Przed wyłączeniem w istniejącym zapisie wyjmij zamontowane filtry.)",
        "ru": "(Перед отключением в существующем сохранении выньте установленные фильтры.)",
        "es": "(Retira los filtros instalados antes de desactivar en una partida guardada.)",
    }),
    "settings_warn_empty_machines": ("settings", {
        "zh-cn": "开启或关闭前，请清空所有打包机的「投料」、「成品」、电池槽与说明书槽并保存。",
        "en-us": "Before enabling or disabling, empty the Input, Output, battery and manual slots of every Packaging Machine and save.",
        "fr": "Avant d'activer ou de désactiver, videz l'entrée, la sortie, la pile et le manuel de chaque machine d'emballage, puis sauvegardez.",
        "de": "Leere vor dem Ein- oder Ausschalten Eingabe, Ausgabe, Batterie- und Handbuchfach jeder Verpackungsmaschine und speichere.",
        "ja": "オン／オフ切り替え前に、すべての梱包機の投入・出力・電源・説明書スロットを空にしてセーブしてください。",
        "pl": "Przed włączeniem lub wyłączeniem opróżnij wejście, wyjście, slot zasilania i instrukcji każdej maszyny pakującej, a potem zapisz.",
        "ru": "Перед включением или отключением опустошите загрузку, выход, слот питания и инструкции всех упаковочных машин и сохранитесь.",
        "es": "Antes de activar o desactivar, vacía entrada, salida, energía y manual de cada empaquetadora y guarda la partida.",
    }),
    "settings_pure_grade_label": ("settings", {
        "zh-cn": "「至纯级」纯度分级",
        "en-us": "Absolute Pure Grade",
        "fr": "Grade « Pureté absolue »",
        "de": "Reinheitsgrad „Absolut rein“",
        "ja": "「至純級」グレード",
        "pl": "Klasa czystości «Absolutna czystość»",
        "ru": "Класс «Абсолютная чистота»",
        "es": "Grado «Pureza absoluta»",
    }),
    "settings_pure_grade_tip": ("settings", {
        "zh-cn": "纯度为 100% 的药品与咖啡可评定为「至纯级」（+250% 估价并标记为奢侈品）。在主菜单修改后进档生效；进档后修改需{0}生效。",
        "en-us": "Medicine and coffee at 100% purity can earn the Absolute Pure grade (+250% value, tagged as Luxury). Main menu changes apply on load; in-game changes require {0}.",
        "fr": "Les médicaments et le café purs à 100 % peuvent obtenir le grade « Pureté absolue » (+250 % de valeur, article de luxe). Depuis le menu principal : au chargement ; en partie, nécessite {0}.",
        "de": "Medikamente und Kaffee mit 100 % Reinheit können den Grad „Absolut rein“ erhalten (+250 % Wert, Luxus-Tag). Im Hauptmenü beim Laden wirksam; im Spiel erfordert dies {0}.",
        "ja": "純度100%の薬品とコーヒーが「至純級」（価値+250%、贅沢品タグ）になります。メインメニュー変更はロード時反映、ゲーム内変更は{0}が必要です。",
        "pl": "Leki i kawa o czystości 100% mogą otrzymać klasę «Absolutna czystość» (+250% wartości, towar luksusowy). Zmiana w menu głównym działa po wczytaniu; w grze wymaga {0}.",
        "ru": "Препараты и кофе чистотой 100% получают класс «Абсолютная чистота» (+250% стоимости, предмет роскоши). Изменение в главном меню действует при загрузке; в игре требует {0}.",
        "es": "Los medicamentos y el café con una pureza del 100 % pueden obtener el grado «Pureza absoluta» (+250 % valor, artículo de lujo). En el menú principal aplica al cargar; en partida requiere {0}.",
    }),
    "settings_drug_recipes_label": ("settings", {
        "zh-cn": "山奈德片与避孕药制作",
        "en-us": "Zyanide & Birth Control Crafting",
        "fr": "Fabrication : Zyanide & contraceptifs",
        "de": "Zyanid- & Antibabypillen-Herstellung",
        "ja": "ジアン化物錠剤＆避妊薬の製作",
        "pl": "Wytwarzanie zyjanku i antykoncepcji",
        "ru": "Производство зианида и контрацептивов",
        "es": "Fabricación de zianirina y anticonceptivos",
    }),
    "settings_drug_recipes_tip": ("settings", {
        "zh-cn": "启用炉渣回收芯片、黄晶炉渣、酵母搅拌与扫描、两套化学反应及配方便签。{0}在主菜单修改后进档生效；进档后修改需{1}生效。",
        "en-us": "Enables Slag Recovery Chip, Yellow Crystal Slag, yeast blending/scanning, chemical reactions, and recipe notes. {0} Main menu changes apply on load; in-game changes require {1}.",
        "fr": "Active la puce de récupération de scories, les scories à cristaux jaunes, le mixage/scan des levures, les réactions et les notes de formule. {0} Menu principal : au chargement ; en partie, nécessite {1}.",
        "de": "Aktiviert Schlacken-Rückgewinnungschip, Gelbkristallschlacke, Hefe-Mixen/-Scannen, chemische Reaktionen und Rezeptnotizen. {0} Hauptmenü: beim Laden; im Spiel erfordert dies {1}.",
        "ja": "スラグ回収チップ、黄晶スラグ、酵母のブレンダー処理＆スキャン、2系統の化学反応、レシピメモを有効化します。{0}メインメニュー変更はロード時反映、ゲーム内変更は{1}が必要です。",
        "pl": "Włącza moduł odzysku żużla, żółtokrystaliczny żużel, blendowanie/skanowanie drożdży, reakcje chemiczne i notatki z recepturami. {0} Menu główne: po wczytaniu; w grze wymaga {1}.",
        "ru": "Включает чип извлечения шлака, жёлтокристаллический шлак, обработку и сканирование дрожжей, химреакции и записки с рецептами. {0} В главном меню: при загрузке; в игре требует {1}.",
        "es": "Activa el chip de escoria, escoria de cristal amarillo, mezclado/escaneo de levadura, reacciones químicas y notas de fórmula. {0} En el menú principal aplica al cargar; en partida requiere {1}.",
    }),
    "settings_filter_containers_label": ("settings", {
        "zh-cn": "大容量滤水容器",
        "en-us": "Multi-Filter Water Containers",
        "fr": "Contenants d'eau multi-filtres",
        "de": "Mehrfachfilter-Wasserbehälter",
        "ja": "大容量ろ過水容器",
        "pl": "Wielofiltrowe pojemniki na wodę",
        "ru": "Ёмкости для воды с несколькими фильтрами",
        "es": "Recipientes de agua multifiltro",
    }),
    "settings_filter_containers_tip": ("settings", {
        "zh-cn": "为水桶（2 槽）和储水罐（3 槽）增加滤水器槽位，接水或倒水时依次过滤。{0}在主菜单修改后进档生效；进档后修改需{1}生效。",
        "en-us": "Adds filter slots to the Jug of Water (2) and Water Tank (3) for chained filtration when filling or pouring. {0} Main menu changes apply on load; in-game changes require {1}.",
        "fr": "Ajoute des emplacements de filtre au Bidon d'eau (2) et au Réservoir d'eau (3) pour une filtration en série. {0} Menu principal : au chargement ; en partie, nécessite {1}.",
        "de": "Fügt dem Krug Wasser (2) und dem Wassertank (3) Filterplätze für gestaffelte Filterung hinzu. {0} Hauptmenü: beim Laden; im Spiel erfordert dies {1}.",
        "ja": "水差し（2枠）と貯水タンク（3枠）にろ過器スロットを追加し、注水・移し替え時に順次ろ過します。{0}メインメニュー変更はロード時反映、ゲーム内変更は{1}が必要です。",
        "pl": "Dodaje sloty na filtry do Dzbanka wody (2) i Zbiornika na wodę (3) do filtracji kaskadowej. {0} Menu główne: po wczytaniu; w grze wymaga {1}.",
        "ru": "Добавляет слоты фильтров для Канистры воды (2) и Резервуара для воды (3) для последовательной фильтрации. {0} В главном меню: при загрузке; в игре требует {1}.",
        "es": "Añade ranuras de filtro a la Jarra de agua (2) y al Depósito de agua (3) para filtrado en serie. {0} En el menú principal aplica al cargar; en partida requiere {1}.",
    }),
    "settings_ras_tank_label": ("settings", {
        "zh-cn": "RAS 水箱扩容",
        "en-us": "RAS Water Tank Expansion",
        "fr": "Extension du réservoir SRC",
        "de": "Aquakultursystem-Tankerweiterung",
        "ja": "循環式養殖システム水タンク拡張",
        "pl": "Rozbudowa zbiornika RAS",
        "ru": "Расширение бака СЗЦ (RAS)",
        "es": "Ampliación del depósito SAR",
    }),
    "settings_ras_tank_tip": ("settings", {
        "zh-cn": "允许使用废金属或金属锭为循环水养殖系统水箱扩容（最高 50 L），已扩容的水箱容量保持不变。在主菜单修改后进档生效；进档后修改需{0}生效。",
        "en-us": "Allows expanding the RAS Water Tank up to 50 L using Scrap Metal or Metal Ingots. Already expanded tanks keep their capacity. Main menu changes apply on load; in-game changes require {0}.",
        "fr": "Permet d'agrandir le réservoir du SRC jusqu'à 50 L avec de la ferraille ou des lingots de métal. Les réservoirs déjà agrandis gardent leur capacité. Menu principal : au chargement ; en partie, nécessite {0}.",
        "de": "Erlaubt die Erweiterung des Aquakultursystem-Tanks auf bis zu 50 L mit Metallschrott oder Metallbarren. Bereits erweiterte Tanks behalten ihr Volumen. Hauptmenü: beim Laden; im Spiel erfordert dies {0}.",
        "ja": "金属くずやインゴットで循環式養殖システムの水タンクを最大50 Lまで拡張できます（拡張済み容量は維持）。メインメニュー変更はロード時反映、ゲーム内変更は{0}が必要です。",
        "pl": "Pozwala rozbudować zbiornik RAS do 50 L złomem lub sztabkami metalu. Już rozbudowane zbiorniki zachowują pojemność. Menu główne: po wczytaniu; w grze wymaga {0}.",
        "ru": "Позволяет расширить бак СЗЦ (RAS) до 50 л с помощью металлолома или слитков металла. Уже расширенные баки сохраняют объём. В главном меню: при загрузке; в игре требует {0}.",
        "es": "Permite ampliar el depósito del SAR hasta 50 L con ferralla o lingotes de metal. Los depósitos ya ampliados conservan su capacidad. En el menú principal aplica al cargar; en partida requiere {0}.",
    }),
    "settings_double_click_choice_label": ("settings", {
        "zh-cn": "双击包装",
        "en-us": "Double-Click a Pack",
        "fr": "Double-clic sur un colis",
        "de": "Doppelklick auf ein Paket",
        "ja": "パックをダブルクリック",
        "pl": "Dwuklik paczki",
        "ru": "Двойной щелчок по упаковке",
        "es": "Doble clic en un paquete",
    }),
    "settings_double_click_open": ("settings", {
        "zh-cn": "打开包装",
        "en-us": "Open Pack",
        "fr": "L’ouvrir",
        "de": "Öffnen",
        "ja": "開く",
        "pl": "Otwórz",
        "ru": "Открыть",
        "es": "Abrirlo",
    }),
    "settings_double_click_unpack": ("settings", {
        "zh-cn": "拆开包装",
        "en-us": "Unpack",
        "fr": "Le déballer",
        "de": "Auspacken",
        "ja": "一括展開",
        "pl": "Rozpakuj",
        "ru": "Распаковать",
        "es": "Desempaquetarlo",
    }),
    "settings_section_content": ("settings", {
        "zh-cn": "工坊新增",
        "en-us": "Workshop Additions",
        "fr": "Ajouts de l’atelier",
        "de": "Werkstatt-Neuheiten",
        "ja": "工房の追加要素",
        "pl": "Dodatki warsztatu",
        "ru": "Новое в мастерской",
        "es": "Novedades del taller",
    }),
    "settings_section_packaging": ("settings", {
        "zh-cn": "物品包装",
        "en-us": "Item Packaging",
        "fr": "Emballage",
        "de": "Verpackung",
        "ja": "梱包",
        "pl": "Pakowanie",
        "ru": "Упаковка",
        "es": "Embalaje",
    }),
    "settings_section_pricing": ("settings", {
        "zh-cn": "价格计算",
        "en-us": "Price Calculation",
        "fr": "Calcul des prix",
        "de": "Preisberechnung",
        "ja": "価格計算",
        "pl": "Obliczanie cen",
        "ru": "Расчёт цен",
        "es": "Cálculo de precios",
    }),
    "settings_section_performance": ("settings", {
        "zh-cn": "游戏优化",
        "en-us": "Game Optimization",
        "fr": "Optimisation",
        "de": "Optimierung",
        "ja": "最適化",
        "pl": "Optymalizacja",
        "ru": "Оптимизация",
        "es": "Optimización",
    }),
    "settings_double_click_tip": ("settings", {
        "zh-cn": "双击包装时打开，还是取出全部物品。",
        "en-us": "Whether double-clicking a pack opens it or takes out all its items.",
        "fr": "Le double-clic sur un colis l’ouvre ou en retire tout.",
        "de": "Ob ein Doppelklick ein Paket öffnet oder alles entnimmt.",
        "ja": "パックをダブルクリックしたときに開くか、すべて取り出すかを選びます。",
        "pl": "Czy dwuklik paczki ją otwiera, czy wyjmuje wszystko.",
        "ru": "Открывает ли двойной щелчок упаковку или достаёт всё содержимое.",
        "es": "Si el doble clic en un paquete lo abre o lo saca todo.",
    }),
    "settings_discard_empty_label": ("settings", {
        "zh-cn": "取空后销毁包装",
        "en-us": "Discard Empty Packs",
        "fr": "Détruire les colis vides",
        "de": "Leere Pakete entfernen",
        "ja": "空になったパックを自動破棄",
        "pl": "Usuwaj puste paczki",
        "ru": "Удалять пустые упаковки",
        "es": "Descartar paquetes vacíos",
    }),
    "settings_discard_empty_tip": ("settings", {
        "zh-cn": "取出或用完最后一件物品后，自动销毁匠作工坊的包装。关闭后保留空包装。应用后立即生效。",
        "en-us": "Automatically discards Artisan Workshop packs after the last item is removed or used. Turn off to keep empty packs. Changes apply immediately.",
        "fr": "Supprime automatiquement les colis de l'Atelier une fois le dernier article retiré ou utilisé. Désactivez pour garder les colis vides. Effet immédiat.",
        "de": "Entfernt Werkstatt-Pakete automatisch, sobald der letzte Gegenstand entnommen oder verbraucht wurde. Ausschalten, um leere Pakete zu behalten. Sofort wirksam.",
        "ja": "最後の1個を取り出すか使い切ると、空のパックを自動で破棄します。オフで空パックを残せます。即時反映。",
        "pl": "Automatycznie usuwa paczki warsztatu po wyjęciu lub zużyciu ostatniego przedmiotu. Wyłącz, aby zachować puste paczki. Działa natychmiast.",
        "ru": "Автоматически удаляет пустые упаковки мастерской после извлечения или расхода последнего предмета. Выключите, чтобы сохранять их. Действует сразу.",
        "es": "Descarta automáticamente los paquetes del taller al sacar o usar el último artículo. Desactívalo para conservar paquetes vacíos. Aplica de inmediato.",
    }),
    "settings_pack_badge_label": ("settings", {
        "zh-cn": "包装数量角标",
        "en-us": "Pack Count Badge",
        "fr": "Badge de quantité des colis",
        "de": "Paket-Mengenabzeichen",
        "ja": "パック残数バッジ",
        "pl": "Znacznik liczby w paczce",
        "ru": "Значок количества на упаковке",
        "es": "Insignia de cantidad en paquetes",
    }),
    "settings_pack_badge_tip": ("settings", {
        "zh-cn": "在包装右下角显示剩余件数。按格混装达到 90% 时底色变橙，满包时变绿。立即生效。",
        "en-us": "Show the remaining count at the bottom right. Grid packs turn orange at 90%. All full packs turn green. Applies immediately.",
        "fr": "Affiche le nombre restant en bas à droite. Fond orange dès 90 % pour les lots en grille, vert pour tout paquet plein. Effet immédiat.",
        "de": "Zeigt die Restmenge unten rechts. Rasterpakete werden ab 90 % orange, volle Pakete grün. Gilt sofort.",
        "ja": "右下に残り個数を表示。マス詰めは90%以上でオレンジ、満杯のパックは緑になります。即時反映。",
        "pl": "Pokazuje liczbę sztuk w prawym dolnym rogu. Od 90% zajętych pól tło jest pomarańczowe, a pełne paczki mają zielone tło. Działa od razu.",
        "ru": "Показывает количество справа внизу. От 90% занятых ячеек фон оранжевый, у полных упаковок — зелёный. Действует сразу.",
        "es": "Muestra la cantidad abajo a la derecha. Fondo naranja al ocupar el 90 % de las casillas y verde al llenar cualquier paquete. Efecto inmediato.",
    }),
    "settings_hardcore_packing_label": ("settings", {
        "zh-cn": "打包机硬核模式",
        "en-us": "Hardcore Packaging",
        "fr": "Mode hardcore (emballage)",
        "de": "Hardcore-Verpackungsmodus",
        "ja": "梱包機ハードコアモード",
        "pl": "Tryb hardcore pakowania",
        "ru": "Хардкорный режим упаковки",
        "es": "Empaquetado hardcore",
    }),
    "settings_hardcore_packing_tip": ("settings", {
        "zh-cn": "打包机售价 550，每包耗电 2 点，「投料」和「成品」从 6×6 起步，可用金属锭扩容。{0}在主菜单修改后进档生效；进档后修改需{1}生效。",
        "en-us": "The machine costs 550, uses 2 power per pack, and starts with 6×6 input and output grids. Upgrade both with metal ingots. {0} Main menu changes apply on load; in-game changes require {1}.",
        "fr": "La machine coûte 550, consomme 2 d'énergie par colis et démarre en grilles 6×6 (extensibles avec des lingots de métal). {0} Menu principal : au chargement ; en partie, nécessite {1}.",
        "de": "Die Maschine kostet 550, verbraucht 2 Energie pro Paket und startet mit 6×6-Rastern (mit Metallbarren erweiterbar). {0} Hauptmenü: beim Laden; im Spiel erfordert dies {1}.",
        "ja": "梱包機の価格が550になり、1梱包につき2電力消費、投入・出力ともに6×6から開始（インゴットで拡張可）。{0}メインメニュー変更はロード時反映、ゲーム内変更は{1}が必要です。",
        "pl": "Maszyna kosztuje 550, zużywa 2 energii na paczkę i zaczyna z siatkami 6×6 (rozbudowa sztabkami metalu). {0} Menu główne: po wczytaniu; w grze wymaga {1}.",
        "ru": "Машина стоит 550, тратит 2 энергии на упаковку и начинает с сетками 6×6 (расширяются слитками металла). {0} В главном меню: при загрузке; в игре требует {1}.",
        "es": "La máquina cuesta 550, usa 2 de energía por paquete y empieza con cuadrículas de 6×6 (ampliables con lingotes de metal). {0} En el menú principal aplica al cargar; en partida requiere {1}.",
    }),
    "settings_packed_chem_label": ("settings", {
        "zh-cn": "化学制剂成型机整包配方",
        "en-us": "Chem Finisher Pack Recipes",
        "fr": "Recettes de lots (poste de finition)",
        "de": "Paketrezepte (Chemikalien-Konfektionsmodul)",
        "ja": "化学フィニッシャーのパックレシピ",
        "pl": "Receptury paczek (wykańczacz chemiczny)",
        "ru": "Рецепты упаковок (упаковщик химической продукции)",
        "es": "Recetas de paquetes (estación de acabado)",
    }),
    "settings_packed_chem_tip": ("settings", {
        "zh-cn": "在「工坊配方」中加入整瓶药片、药粉和联装注射器。关闭期间暂停已选整包，重新开启后恢复该选择。应用后立即生效。",
        "en-us": "Adds pill bottles, powder bottles and injector packs to Workshop Recipe. Turning it off pauses selected packs until re-enabled. Changes apply immediately.",
        "fr": "Ajoute flacons de pilules, de poudre et lots de seringues à la Recette d'atelier. Désactiver met en pause le lot sélectionné jusqu'à réactivation. Effet immédiat.",
        "de": "Fügt dem Werkstatt-Rezept Pillen-, Pulver- und Injektorpakete hinzu. Beim Ausschalten pausieren gewählte Pakete bis zur Reaktivierung. Sofort wirksam.",
        "ja": "「工房レシピ」に錠剤瓶・粉末瓶・注射器パックを追加します。オフの間は選択中のパックを一時停止し、再オンで復元します。即時反映。",
        "pl": "Dodaje do Receptury warsztatu paczki tabletek, proszku i strzykawek. Wyłączenie wstrzymuje wybraną paczkę do czasu ponownego włączenia. Działa natychmiast.",
        "ru": "Добавляет в «Рецепт мастерской» фасовку таблеток, порошков и шприцов. При отключении выбранная упаковка ставится на паузу. Действует сразу.",
        "es": "Añade a la Receta del taller paquetes de píldoras, polvo e inyectores. Al desactivarlo pausa el paquete seleccionado hasta volver a activarlo. Aplica de inmediato.",
    }),
    "settings_tooltip_cache_label": ("settings", {
        "zh-cn": "容器悬停估价",
        "en-us": "Container Tooltip Values",
        "fr": "Cache d'estimation des contenants",
        "de": "Behälter-Tooltip-Wertcache",
        "ja": "容器ホバー評価の最適化",
        "pl": "Bufor wyceny pojemników",
        "ru": "Кэш оценки контейнеров",
        "es": "Caché de valor en contenedores",
    }),
    "settings_tooltip_cache_tip": ("settings", {
        "zh-cn": "减少悬停时的重复估价，适用于带物品库存的容器。应用后立即生效。",
        "en-us": "Avoids repeated value calculations when hovering over containers with item inventories. Changes apply immediately.",
        "fr": "Évite les recalculs répétés de valeur au survol des contenants à inventaire. Effet immédiat.",
        "de": "Vermeidet wiederholte Wertberechnungen beim Überfahren von Behältern mit Inventar. Sofort wirksam.",
        "ja": "インベントリ付き容器にカーソルを合わせた際の重複評価計算を軽減します。即時反映。",
        "pl": "Ogranicza powtarzające się wyceny po najechaniu na pojemniki z ekwipunkiem. Działa natychmiast.",
        "ru": "Убирает повторные пересчёты стоимости при наведении на контейнеры с инвентарём. Действует сразу.",
        "es": "Evita cálculos repetidos de valor al pasar el cursor sobre contenedores con inventario. Aplica de inmediato.",
    }),
    "settings_tooltip_ondemand_label": ("settings", {
        "zh-cn": "容器按需估价",
        "en-us": "Container Estimates on Demand",
        "fr": "Estimation des contenants à la demande",
        "de": "Behälter-Schätzung auf Abruf",
        "ja": "容器のオンデマンド評価",
        "pl": "Wycena pojemników na żądanie",
        "ru": "Оценка контейнеров по запросу",
        "es": "Valoración de contenedores bajo demanda",
    }),
    "settings_tooltip_ondemand_tip": ("settings", {
        "zh-cn": "悬停在容器上时，按住左 Alt（原版高级提示键）才计算并显示估价。松开或移开鼠标后，下次查看会重新估价。议价报价照常显示。应用后立即生效。",
        "en-us": "Hold Left Alt (the game's advanced tooltip key) while hovering over a container to calculate and show its estimated value. Release the key or move off the item to refresh it next time. Barter quotes still show normally. Changes apply immediately.",
        "fr": "Maintenez Alt gauche au survol d'un contenant pour calculer et afficher sa valeur estimée. Relâchez ou quittez l'objet pour actualiser ensuite. Les devis d'échange restent normaux. Effet immédiat.",
        "de": "Halte beim Überfahren eines Behälters Links-Alt gedrückt, um den geschätzten Wert zu berechnen und anzuzeigen. Handelsangebote werden weiterhin normal angezeigt. Sofort wirksam.",
        "ja": "容器にカーソルを合わせた際、左Altキー（詳細ツールチップキー）を押している間だけ評価額を計算・表示します。交渉価格は通常通り表示。即時反映。",
        "pl": "Przytrzymaj lewy Alt nad pojemnikiem, aby obliczyć i wyświetlić jego wartość. Wyceny podczas handlu działają normalnie. Działa natychmiast.",
        "ru": "Удерживайте левый Alt при наведении на контейнер, чтобы рассчитать и показать оценку. Торговые цены отображаются как обычно. Действует сразу.",
        "es": "Mantén pulsado Alt izquierdo al pasar sobre un contenedor para calcular y mostrar su valor estimado. Los precios de negociación se muestran con normalidad. Aplica de inmediato.",
    }),
    "settings_pack_capacity_label": ("settings", {
        "zh-cn": "包装容量倍率",
        "en-us": "Pack Capacity Multiplier",
        "fr": "Multiplicateur de capacité des colis",
        "de": "Paket-Kapazitätsfaktor",
        "ja": "パック容量倍率",
        "pl": "Mnożnik pojemności paczek",
        "ru": "Множитель вместимости упаковок",
        "es": "Multiplicador de capacidad de paquetes",
    }),
    "settings_pack_capacity_tip": ("settings", {
        "zh-cn": "打包机新做的包装能装配方容量的几倍。已有包装不变。窗口放不下的包装按能放下的最大倍率。立即生效。",
        "en-us": "New packs from the Packaging Machine hold this many times their recipe's capacity. Existing packs keep theirs. A pack whose window would not fit the screen gets the largest multiplier that fits. Applies immediately.",
        "fr": "Les nouveaux colis de la machine d'emballage contiennent ce multiple de la capacité de leur recette. Les colis existants gardent la leur. Un colis dont la fenêtre ne tiendrait pas à l'écran reçoit le plus grand multiplicateur qui tient. Effet immédiat.",
        "de": "Neue Pakete aus der Verpackungsmaschine fassen dieses Vielfache ihrer Rezeptkapazität. Vorhandene Pakete behalten ihre. Passt das Fenster eines Pakets nicht auf den Bildschirm, gilt der größte Faktor, der passt. Gilt sofort.",
        "ja": "梱包機で新しく作るパックの容量をレシピの何倍にするか。既存のパックは変わりません。ウィンドウが画面に収まらない場合は、収まる最大の倍率になります。即時反映。",
        "pl": "Nowe paczki z maszyny pakującej mieszczą tyle razy więcej, niż przewiduje receptura. Istniejące paczki zachowują swoją pojemność. Jeśli okno paczki nie zmieści się na ekranie, użyty zostanie największy mnożnik, który się mieści. Działa od razu.",
        "ru": "Новые упаковки из упаковочной машины вмещают во столько раз больше, чем по рецепту. Существующие упаковки не меняются. Если окно упаковки не помещается на экране, берётся наибольший множитель, который помещается. Действует сразу.",
        "es": "Los paquetes nuevos de la empaquetadora admiten esta cantidad de veces la capacidad de su receta. Los paquetes existentes conservan la suya. Si la ventana de un paquete no cabe en la pantalla, se usa el mayor multiplicador que quepa. Efecto inmediato.",
    }),
}

# Official-aligned pack names for all 70 active recipes in packaging.tsv
# Keyed by output_id (resolved from TSV: col[9] or f"artisan_workshop_{input}_pack")
PACK_NAMES = {
    "artisan_workshop_hypertech_electronic_pack": {
        "zh-cn": "电子元件手提箱（超科技）",
        "en-us": "Electronics Case (Hypertech)",
        "fr": "Mallette de composants (hypertech)",
        "de": "Elektronikkoffer (Hypertech)",
        "ja": "電子部品ケース（超技術）",
        "pl": "Walizka elektroniki (hipertechnologia)",
        "ru": "Кейс электроники (гипертех)",
        "es": "Maletín de componentes (hipertecnología)"
    },
    "artisan_workshop_rare_electronic_pack": {
        "zh-cn": "电子元件手提箱（稀有）",
        "en-us": "Electronics Case (Rare)",
        "fr": "Mallette de composants (rares)",
        "de": "Elektronikkoffer (selten)",
        "ja": "電子部品ケース（レア）",
        "pl": "Walizka elektroniki (rzadka)",
        "ru": "Кейс электроники (редкая)",
        "es": "Maletín de componentes (raros)"
    },
    "artisan_workshop_turbo_booster_adv_pack": {
        "zh-cn": "高级涡轮机箱",
        "en-us": "Advanced Turbo Booster Case",
        "fr": "Caisse de turbos avancés",
        "de": "Kiste mit verbesserten Turbos",
        "ja": "高性能ターボブースターの箱",
        "pl": "Skrzynka zaawansowanych turbosprężarek",
        "ru": "Ящик улучшенных турбоускорителей",
        "es": "Caja de turbos avanzados"
    },
    "artisan_workshop_turbo_booster_pack": {
        "zh-cn": "一次性涡轮机箱",
        "en-us": "Disposable Turbo Booster Case",
        "fr": "Caisse de turbos jetables",
        "de": "Kiste mit Einweg-Turbos",
        "ja": "使い捨てターボブースターの箱",
        "pl": "Skrzynka jednorazowych turbosprężarek",
        "ru": "Ящик одноразовых турбоускорителей",
        "es": "Caja de turbos desechables"
    },
    "artisan_workshop_stun_gun_pack": {
        "zh-cn": "警用防卫箱",
        "en-us": "Police Defense Case",
        "fr": "Mallette de défense policière",
        "de": "Polizei-Schutzkoffer",
        "ja": "警察用防衛ケース",
        "pl": "Policyjna walizka obronna",
        "ru": "Полицейский защитный кейс",
        "es": "Maletín de defensa policial"
    },
    "artisan_workshop_tazer_pack": {
        "zh-cn": "电击枪收纳盒",
        "en-us": "Taser Case",
        "fr": "Étui pour pistolets à impulsion",
        "de": "Taser-Koffer",
        "ja": "テーザー銃ケース",
        "pl": "Futerał na paralizatory",
        "ru": "Футляр для электрошокеров",
        "es": "Estuche para táseres"
    },
    "artisan_workshop_nutrient_tablet_pack": {
        "zh-cn": "大瓶水培营养片",
        "en-us": "Large Bottle of Hydroponic Nutrient Tablets",
        "fr": "Grand flacon de comprimés hydroponiques",
        "de": "Großpackung Hydrokultur-Nährtabletten",
        "ja": "水耕栽培用栄養錠の大瓶",
        "pl": "Duża butelka tabletek do hydroponiki",
        "ru": "Большой флакон таблеток для гидропоники",
        "es": "Frasco grande de pastillas hidropónicas"
    },
    "artisan_workshop_hatchet_pack": {
        "zh-cn": "箱装短柄斧",
        "en-us": "Hatchet Crate",
        "fr": "Caisse de hachettes",
        "de": "Beilkiste",
        "ja": "手斧の木箱",
        "pl": "Skrzynia toporków",
        "ru": "Ящик топориков",
        "es": "Caja de hachas de mano",
    },
    "artisan_workshop_surgery_tool_pack": {
        "zh-cn": "外科手术工具箱",
        "en-us": "Surgical Tool Case",
        "fr": "Mallette d’instruments chirurgicaux",
        "de": "Chirurgiekoffer",
        "ja": "外科手術器具ケース",
        "pl": "Walizka narzędzi chirurgicznych",
        "ru": "Кейс хирургических инструментов",
        "es": "Maletín de instrumental quirúrgico",
    },
    "artisan_workshop_hydra_purifier": {
        "zh-cn": "海德拉科技便携净水器",
        "en-us": "HydraTech Portable Water Purifier",
        "fr": "Purificateur d’eau portable HydraTech",
        "de": "Tragbarer Wasserreiniger von HydraTech",
        "ja": "HydraTech 携帯浄水器",
        "pl": "Przenośny oczyszczacz wody HydraTech",
        "ru": "Портативный очиститель воды HydraTech",
        "es": "Purificador de agua portátil HydraTech",
    },
    "artisan_workshop_skincare_cream_pack": {
        "zh-cn": "“永恒”焕活精华沙龙装",
        "en-us": "ETERNAL Rejuvenation Serum Salon Set",
        "fr": "Coffret salon de sérum rajeunissant ETERNAL",
        "de": "ETERNAL Verjüngungsserum – Salonset",
        "ja": "「ETERNAL」若返り美容液 サロンセット",
        "pl": "Zestaw salonowy serum odmładzającego ETERNAL",
        "ru": "Салонный набор омолаживающей сыворотки ETERNAL",
        "es": "Set de salón de sérum rejuvenecedor ETERNAL",
    },
    "artisan_workshop_pheromone_perfume_pack": {
        "zh-cn": "“本源”费洛蒙香水沙龙装",
        "en-us": "L'ESSENCE Pheromone Perfume Salon Set",
        "fr": "Coffret salon de parfum aux phéromones L’ESSENCE",
        "de": "L’ESSENCE Pheromonparfüm – Salonset",
        "ja": "「L’ESSENCE」フェロモン香水 サロンセット",
        "pl": "Zestaw salonowy perfum feromonowych L’ESSENCE",
        "ru": "Салонный набор духов с феромонами L’ESSENCE",
        "es": "Set de salón de perfume de feromonas L’ESSENCE",
    },
    "artisan_workshop_neuroactive_perfume_pack": {
        "zh-cn": "“同步”神经活性香水沙龙装",
        "en-us": "SYNC Neuroactive Perfume Salon Set",
        "fr": "Coffret salon de parfum neuroactif SYNC",
        "de": "SYNC Neuroaktives Parfüm – Salonset",
        "ja": "「SYNC」神経活性香水 サロンセット",
        "pl": "Zestaw salonowy perfum neuroaktywnych SYNC",
        "ru": "Салонный набор нейроактивных духов SYNC",
        "es": "Set de salón de perfume neuroactivo SYNC",
    },
    "artisan_workshop_nudka_pack": {
        "zh-cn": "箱装努特加",
        "en-us": "Nudka Crate",
        "fr": "Caisse de Nudka",
        "de": "Nudka-Kiste",
        "ja": "ヌトカの箱",
        "pl": "Skrzynka Nudki",
        "ru": "Ящик нудки",
        "es": "Caja de Nudka",
    },
    "artisan_workshop_flashbang_grenade_pack": {"zh-cn": "闪光弹帆布袋", "en-us": "Flashbang Bag", "fr": "Sac de grenades flash", "de": "Blendgranatentasche", "ja": "閃光弾用帆布袋", "pl": "Torba na granaty błyskowe", "ru": "Сумка для светошумовых гранат", "es": "Bolsa de granadas cegadoras"},
    "artisan_workshop_smoke_grenade_pack": {"zh-cn": "烟雾弹帆布袋", "en-us": "Smoke Grenade Bag", "fr": "Sac de grenades fumigènes", "de": "Rauchgranatentasche", "ja": "煙幕弾用帆布袋", "pl": "Torba na granaty dymne", "ru": "Сумка для дымовых гранат", "es": "Bolsa de granadas de humo"},
    "artisan_workshop_printed_gun_pack": {"zh-cn": "“解放者”卡头袋", "en-us": "Liberator Pouch", "fr": "Étui Liberator", "de": "Liberator-Hülle", "ja": "リベレーター用袋", "pl": "Pokrowiec na Liberatora", "ru": "Пакет для «Освободителя»", "es": "Funda del Liberator"},
    "artisan_workshop_glock_receiver_pack": {"zh-cn": "子午线防震手枪箱", "en-us": "Meridian Pistol Case", "fr": "Mallette pour pistolet Meridian", "de": "Meridian-Pistolenkoffer", "ja": "メリディアン製耐衝撃ピストルケース", "pl": "Walizka na pistolet Meridian", "ru": "Кейс для пистолета Meridian", "es": "Maletín para pistola Meridian"},
    "artisan_workshop_smg_pack": {"zh-cn": "子午线防震大型枪械箱", "en-us": "Large Meridian Gun Case", "fr": "Grande mallette Meridian", "de": "Großer Meridian-Waffenkoffer", "ja": "メリディアン製大型耐衝撃ガンケース", "pl": "Duża walizka na broń Meridian", "ru": "Большой оружейный кейс Meridian", "es": "Maletín grande para armas Meridian"},
    "artisan_workshop_revolver_pack": {"zh-cn": "复古皮革手枪箱", "en-us": "Vintage Leather Revolver Case", "fr": "Étui en cuir rétro", "de": "Vintage-Lederkoffer für Revolver", "ja": "レトロな革製リボルバーケース", "pl": "Skórzany futerał na rewolwer retro", "ru": "Винтажный кожаный футляр для револьвера", "es": "Estuche de cuero clásico para revólver"},
    "artisan_workshop_handmade_pistol_pack": {"zh-cn": "自制帆布手枪袋", "en-us": "Handmade Canvas Pistol Bag", "fr": "Sac à pistolet en toile fait main", "de": "Handgenähte Segeltuchtasche für Pistolen", "ja": "手製の帆布ピストル袋", "pl": "Domowa płócienna torba na pistolety", "ru": "Самодельная холщовая сумка для пистолетов", "es": "Bolsa artesanal de lona para pistolas"},
    "artisan_workshop_pack_condom_pack": {
        "zh-cn": "盒装瑞克斯避孕套", "en-us": "Box of Rex Condoms",
        "fr": "Boîte de préservatifs Rex", "de": "Schachtel Rex-Kondome",
        "ja": "レックスコンドーム箱", "pl": "Pudełko prezerwatyw Rex",
        "ru": "Коробка презервативов Rex", "es": "Caja de preservativos Rex",
    },
    "artisan_workshop_glass_shard_pack": {
        "zh-cn": "碎玻璃袋", "en-us": "Broken Glass Bag",
        "fr": "Sac de verre brisé", "de": "Glasscherbenbeutel",
        "ja": "割れガラス袋", "pl": "Worek potłuczonego szkła",
        "ru": "Мешок битого стекла", "es": "Bolsa de vidrio roto",
    },
    "artisan_workshop_shotgun_ammo_pack": {
        "zh-cn": "12号霰弹箱", "en-us": "12 Gauge Shell Box",
        "fr": "Boîte de cartouches cal. 12", "de": "Schachtel Kaliber 12",
        "ja": "12ゲージ弾箱", "pl": "Pudełko nabojów kal. 12",
        "ru": "Коробка патронов 12 калибра", "es": "Caja de cartuchos del 12",
    },
    "artisan_workshop_shotgun_ammo_p_pack": {
        "zh-cn": "12号霰弹箱（穿甲）", "en-us": "12 Gauge Shell Box (AP)",
        "fr": "Boîte cal. 12 (perforantes)", "de": "Schachtel Kaliber 12 (AP)",
        "ja": "12ゲージ弾箱（徹甲）", "pl": "Pudełko nabojów kal. 12 (ppanc.)",
        "ru": "Коробка патронов 12 калибра (бронебойные)", "es": "Caja del 12 (perforantes)",
    },
    "artisan_workshop_shotgun_ammo_nl_pack": {
        "zh-cn": "12号霰弹箱（非致命）", "en-us": "12 Gauge Shell Box (Non-Lethal)",
        "fr": "Boîte cal. 12 (non létales)", "de": "Schachtel Kaliber 12 (nicht tödlich)",
        "ja": "12ゲージ弾箱（非致死）", "pl": "Pudełko nabojów kal. 12 (nieśmiercionośne)",
        "ru": "Коробка патронов 12 калибра (нелетальные)", "es": "Caja del 12 (no letales)",
    },
    "artisan_workshop_casing_box_25_pack": {
        "zh-cn": "25毫米弹壳箱", "en-us": "25 mm Casing Box",
        "fr": "Caisse de douilles de 25 mm", "de": "25-mm-Hülsenkiste",
        "ja": "25mm薬莢箱", "pl": "Skrzynka łusek 25 mm",
        "ru": "Ящик гильз 25 мм", "es": "Caja de vainas de 25 mm",
    },
    "artisan_workshop_projectile_25_pack": {
        "zh-cn": "25毫米弹头箱（高爆）", "en-us": "25 mm Projectile Box (HE)",
        "fr": "Caisse de projectiles de 25 mm (HE)", "de": "25-mm-Geschosskiste (HE)",
        "ja": "25mm弾頭箱（榴弾）", "pl": "Skrzynka pocisków 25 mm (HE)",
        "ru": "Ящик снарядов 25 мм (фугасные)", "es": "Caja de proyectiles de 25 mm (HE)",
    },
    "artisan_workshop_projectile_25_ap_pack": {
        "zh-cn": "25毫米弹头箱（穿甲）", "en-us": "25 mm Projectile Box (AP)",
        "fr": "Caisse de projectiles de 25 mm (AP)", "de": "25-mm-Geschosskiste (AP)",
        "ja": "25mm弾頭箱（徹甲）", "pl": "Skrzynka pocisków 25 mm (ppanc.)",
        "ru": "Ящик снарядов 25 мм (бронебойные)", "es": "Caja de proyectiles de 25 mm (AP)",
    },
    "artisan_workshop_projectile_25_nl_pack": {
        "zh-cn": "25毫米弹头箱（低致命）", "en-us": "25 mm Projectile Box (Less-Lethal)",
        "fr": "Caisse de projectiles de 25 mm (létalité réduite)", "de": "25-mm-Geschosskiste (weniger tödlich)",
        "ja": "25mm弾頭箱（低致死）", "pl": "Skrzynka pocisków 25 mm (obezwładniające)",
        "ru": "Ящик снарядов 25 мм (травматические)", "es": "Caja de proyectiles de 25 mm (letalidad reducida)",
    },
    "artisan_workshop_projectile_25_ab_pack": {
        "zh-cn": "25毫米弹头箱（高爆空炸）", "en-us": "25 mm Projectile Box (Airburst)",
        "fr": "Caisse de projectiles de 25 mm (explosion aérienne)", "de": "25-mm-Geschosskiste (Luftdetonation)",
        "ja": "25mm弾頭箱（空中炸裂）", "pl": "Skrzynka pocisków 25 mm (rozpryskowe)",
        "ru": "Ящик снарядов 25 мм (воздушный подрыв)", "es": "Caja de proyectiles de 25 mm (explosión aérea)",
    },
    "artisan_workshop_grenade_ammo_pack": {
        "zh-cn": "25毫米榴弹箱", "en-us": "25 mm Grenade Crate",
        "fr": "Caisse de grenades de 25 mm", "de": "25-mm-Granatenkiste",
        "ja": "25mm榴弾箱", "pl": "Skrzynka granatów 25 mm",
        "ru": "Ящик гранат 25 мм", "es": "Caja de granadas de 25 mm",
    },
    "artisan_workshop_grenade_ammo_p_pack": {
        "zh-cn": "25毫米榴弹箱（穿甲）", "en-us": "25 mm Grenade Crate (AP)",
        "fr": "Caisse de grenades de 25 mm (AP)", "de": "25-mm-Granatenkiste (AP)",
        "ja": "25mm榴弾箱（徹甲）", "pl": "Skrzynka granatów 25 mm (ppanc.)",
        "ru": "Ящик гранат 25 мм (бронебойные)", "es": "Caja de granadas de 25 mm (AP)",
    },
    "artisan_workshop_grenade_ammo_nl_pack": {
        "zh-cn": "25毫米榴弹箱（低致命）", "en-us": "25 mm Grenade Crate (Less-Lethal)",
        "fr": "Caisse de grenades de 25 mm (létalité réduite)", "de": "25-mm-Granatenkiste (weniger tödlich)",
        "ja": "25mm榴弾箱（低致死）", "pl": "Skrzynka granatów 25 mm (obezwładniające)",
        "ru": "Ящик гранат 25 мм (травматические)", "es": "Caja de granadas de 25 mm (letalidad reducida)",
    },
    "artisan_workshop_grenade_ammo_s_pack": {
        "zh-cn": "25毫米榴弹箱（高爆空炸）", "en-us": "25 mm Grenade Crate (Airburst)",
        "fr": "Caisse de grenades de 25 mm (explosion aérienne)", "de": "25-mm-Granatenkiste (Luftdetonation)",
        "ja": "25mm榴弾箱（空中炸裂）", "pl": "Skrzynka granatów 25 mm (rozpryskowe)",
        "ru": "Ящик гранат 25 мм (воздушный подрыв)", "es": "Caja de granadas de 25 mm (explosión aérea)",
    },
    "artisan_workshop_blank_keycard_pack": {
        "zh-cn": "卡包", "en-us": "Keycard Wallet",
        "fr": "Étui à cartes d’accès", "de": "Schlüsselkartenetui",
        "ja": "キーカードケース", "pl": "Etui na karty dostępu",
        "ru": "Футляр для ключ-карт", "es": "Cartera de tarjetas de acceso",
    },
    "artisan_workshop_self_cleaning_filter": {
        "zh-cn": "一体化自净过滤设备", "en-us": "Integrated Self-Cleaning Filter",
        "fr": "Filtre autonettoyant intégré", "de": "Integrierter selbstreinigender Filter",
        "ja": "一体型自浄フィルター", "pl": "Zintegrowany filtr samoczyszczący",
        "ru": "Встроенный самоочищающийся фильтр", "es": "Filtro autolimpiante integrado",
    },
    "artisan_workshop_kitchen_knife_rack": {
        "zh-cn": "厨房刀架", "en-us": "Kitchen Knife Rack", "fr": "Bloc à couteaux de cuisine",
        "de": "Küchenmesserblock", "ja": "包丁スタンド", "pl": "Blok na noże kuchenne",
        "ru": "Подставка для кухонных ножей", "es": "Bloque para cuchillos de cocina",
    },
    "artisan_workshop_gun_magazine_case": {
        "zh-cn": "配件匣（弹匣）", "en-us": "Attachment Case (Magazines)", "fr": "Mallette d’accessoires (chargeurs)",
        "de": "Zubehörkoffer (Magazine)", "ja": "アタッチメントケース（マガジン）", "pl": "Walizka na akcesoria (magazynki)",
        "ru": "Кейс для обвесов (магазины)", "es": "Maletín de accesorios (cargadores)",
    },
    "artisan_workshop_gun_rail_case": {
        "zh-cn": "配件匣（导轨与下挂）", "en-us": "Attachment Case (Rail & Underbarrel)", "fr": "Mallette d’accessoires (rail et sous-canon)",
        "de": "Zubehörkoffer (Schiene und Unterlauf)", "ja": "アタッチメントケース（レール・アンダーバレル）", "pl": "Walizka na akcesoria (szyna i pod lufę)",
        "ru": "Кейс для обвесов (планка и подствольные)", "es": "Maletín de accesorios (riel y bajo cañón)",
    },
    "artisan_workshop_gun_stock_barrel_case": {
        "zh-cn": "配件匣（枪托与枪管）", "en-us": "Attachment Case (Stocks & Barrels)", "fr": "Mallette d’accessoires (crosses et canons)",
        "de": "Zubehörkoffer (Schäfte und Läufe)", "ja": "アタッチメントケース（ストック・バレル）", "pl": "Walizka na akcesoria (kolby i lufy)",
        "ru": "Кейс для обвесов (приклады и стволы)", "es": "Maletín de accesorios (culatas y cañones)",
    },
    "artisan_workshop_gun_special_case": {
        "zh-cn": "配件匣（特殊）", "en-us": "Attachment Case (Special)", "fr": "Mallette d’accessoires (spéciaux)",
        "de": "Zubehörkoffer (Spezialteile)", "ja": "アタッチメントケース（特殊）", "pl": "Walizka na akcesoria (specjalne)",
        "ru": "Кейс для обвесов (особые детали)", "es": "Maletín de accesorios (especiales)",
    },
    "artisan_workshop_box_cutter_pack": {
        "zh-cn": "文具盒", "en-us": "Stationery Box", "fr": "Boîte de fournitures de bureau",
        "de": "Schreibwarenbox", "ja": "文具ケース", "pl": "Pudełko na przybory biurowe",
        "ru": "Канцелярский футляр", "es": "Estuche de papelería",
    },
    "artisan_workshop_stun_security_case": {
        "zh-cn": "眩晕警备箱", "en-us": "Stun Security Case", "fr": "Mallette de sécurité pour armes électriques",
        "de": "Sicherheitskoffer für Elektroschockwaffen", "ja": "保安装備ケース（スタン武器）", "pl": "Walizka na sprzęt obezwładniający",
        "ru": "Кейс для электрошокового оружия", "es": "Maletín de seguridad para armas eléctricas",
    },
    "artisan_workshop_crowbar_pack": {
        "zh-cn": "“倍增期”", "en-us": "“Double-Life”", "fr": "« Double-Life »",
        "de": "„Double-Life“", "ja": "「ダブルライフ」", "pl": "„Double-Life”",
        "ru": "«Дабл-Лайф»", "es": "«Double-Life»",
    },
    "artisan_workshop_heavy_pistol_ammo_pack": {
        "zh-cn": "10毫米弹药箱", "en-us": "10mm Ammo Box", "fr": "Boîte de munitions de 10 mm",
        "de": "10-mm-Munitionsschachtel", "ja": "10mm弾薬箱", "pl": "Pudełko amunicji 10 mm",
        "ru": "Коробка патронов 10 мм", "es": "Caja de munición de 10 mm",
    },
    "artisan_workshop_heavy_pistol_ammo_p_pack": {
        "zh-cn": "10毫米弹药箱（穿甲）", "en-us": "10mm Ammo Box (AP)", "fr": "Boîte de munitions perforantes de 10 mm",
        "de": "10-mm-Munitionsschachtel (panzerbrechend)", "ja": "10mm弾薬箱（徹甲）", "pl": "Pudełko amunicji przeciwpancernej 10 mm",
        "ru": "Коробка бронебойных патронов 10 мм", "es": "Caja de munición perforante de 10 mm",
    },
    "artisan_workshop_heavy_pistol_ammo_nl_pack": {
        "zh-cn": "10毫米弹药箱（非致命）", "en-us": "10mm Ammo Box (Non-Lethal)", "fr": "Boîte de munitions non létales de 10 mm",
        "de": "10-mm-Munitionsschachtel (nicht tödlich)", "ja": "10mm弾薬箱（非致死）", "pl": "Pudełko amunicji nieśmiercionośnej 10 mm",
        "ru": "Коробка нелетальных патронов 10 мм", "es": "Caja de munición no letal de 10 mm",
    },
    "artisan_workshop_small_pistol_ammo_pack": {
        "zh-cn": "22 SR弹药盒", "en-us": "22 SR Ammo Box", "fr": "Boîte de munitions 22 SR",
        "de": "22-SR-Munitionsschachtel", "ja": "22 SR弾薬箱", "pl": "Pudełko amunicji 22 SR",
        "ru": "Коробка патронов 22 SR", "es": "Caja de munición 22 SR",
    },
    "artisan_workshop_small_pistol_ammo_p_pack": {
        "zh-cn": "22 SR弹药盒（穿甲）", "en-us": "22 SR Ammo Box (AP)", "fr": "Boîte de munitions perforantes 22 SR",
        "de": "22-SR-Munitionsschachtel (panzerbrechend)", "ja": "22 SR弾薬箱（徹甲）", "pl": "Pudełko amunicji przeciwpancernej 22 SR",
        "ru": "Коробка бронебойных патронов 22 SR", "es": "Caja de munición perforante 22 SR",
    },
    "artisan_workshop_small_pistol_ammo_nl_pack": {
        "zh-cn": "22 SR弹药盒（非致命）", "en-us": "22 SR Ammo Box (Non-Lethal)", "fr": "Boîte de munitions non létales 22 SR",
        "de": "22-SR-Munitionsschachtel (nicht tödlich)", "ja": "22 SR弾薬箱（非致死）", "pl": "Pudełko amunicji nieśmiercionośnej 22 SR",
        "ru": "Коробка нелетальных патронов 22 SR", "es": "Caja de munición no letal 22 SR",
    },
    "artisan_workshop_yellow_crystal_slag_pack": {
        "zh-cn": "袋装黄晶炉渣", "en-us": "Bag of Yellow Crystal Slag", "fr": "Sac de scories à cristaux jaunes",
        "de": "Beutel mit Gelbkristallschlacke", "ja": "黄晶スラグの袋詰め", "pl": "Worek żółtokrystalicznego żużla",
        "ru": "Мешок жёлтокристаллического шлака", "es": "Saco de escoria de cristal amarillo",
    },
    "artisan_workshop_junk_pack": {
        "zh-cn": "垃圾堆", "en-us": "Pile of Junk", "fr": "Tas de rebuts",
        "de": "Schrotthaufen", "ja": "ガラクタの山", "pl": "Stos rupieci",
        "ru": "Куча хлама", "es": "Montón de chatarra",
    },
    "artisan_workshop_pipe_weapon_pack": {
        "zh-cn": "一捆水管", "en-us": "Bundle of Water Pipes", "fr": "Fagot de tuyaux",
        "de": "Bündel Wasserrohre", "ja": "水道管の束", "pl": "Wiązka rur wodnych",
        "ru": "Связка водопроводных труб", "es": "Atado de tuberías de agua",
    },
    "artisan_workshop_combat_knife_pack": {
        "zh-cn": "战斗匕首连鞘", "en-us": "Sheathed Combat Knives", "fr": "Couteaux de combat avec étuis",
        "de": "Kampfmesser in Scheiden", "ja": "鞘付きコンバットナイフ", "pl": "Noże bojowe w pochwach",
        "ru": "Боевые ножи в ножнах", "es": "Cuchillos de combate con funda",
    },
    "artisan_workshop_combat_machete_pack": {
        "zh-cn": "战斗砍刀连鞘", "en-us": "Sheathed Combat Machetes", "fr": "Machettes de combat avec étuis",
        "de": "Kampfmacheten in Scheiden", "ja": "鞘付きコンバットマチェテ", "pl": "Maczety bojowe w pochwach",
        "ru": "Боевые мачете в ножнах", "es": "Machetes de combate con funda",
    },
    "artisan_workshop_common_medical_pack": {
        "zh-cn": "专业医疗用品（普通）", "en-us": "Pro Medical Supplies (Common)", "fr": "Matériel médical pro (courant)",
        "de": "Profi-Medizinbedarf (regulär)", "ja": "業務用医療用品（一般）", "pl": "Profesjonalne środki medyczne (zwykłe)",
        "ru": "Профессиональные медматериалы (обычные)", "es": "Suministros médicos profesionales (comunes)",
    },
    "artisan_workshop_fat_meat_pack": {
        "zh-cn": "五花肉", "en-us": "Pack of Animal Fat", "fr": "Paquet de graisse animale",
        "de": "Packung Tierfett", "ja": "動物性脂肪パック", "pl": "Paczka tłuszczu zwierzęcego",
        "ru": "Упаковка животного жира", "es": "Paquete de grasa animal",
    },
    "artisan_workshop_cup_noodle_pack": {
        "zh-cn": "箱装速食拉面", "en-us": "Case of Cup Noodles", "fr": "Caisse de nouilles instantanées",
        "de": "Kiste Instantnudeln", "ja": "カップ麺の箱詰め", "pl": "Karton zupek błyskawicznych",
        "ru": "Ящик лапши быстрого приготовления", "es": "Caja de fideos instantáneos",
    },
    "artisan_workshop_packet_red_cigarette_pack": {
        "zh-cn": "条装海明威香烟", "en-us": "Carton of Hemingway Cigarettes", "fr": "Cartouche de cigarettes Hemingway",
        "de": "Stange Hemingway-Zigaretten", "ja": "ヘミングウェイのカートン", "pl": "Karton papierosów Hemingway",
        "ru": "Блок сигарет «Хемингуэй»", "es": "Cartón de cigarrillos Hemingway",
    },
    "artisan_workshop_lottery_ticket_pack": {
        "zh-cn": "十连注彩票", "en-us": "Ten-Pack of Lottery Tickets", "fr": "Lot de dix billets de loterie",
        "de": "Zehnerpack Lotterielose", "ja": "宝くじ10枚セット", "pl": "Pakiet dziesięciu losów",
        "ru": "Набор из десяти лотерейных билетов", "es": "Paquete de diez billetes de lotería",
    },
    "artisan_workshop_smelling_salt_pack": {
        "zh-cn": "嗅盐瓶", "en-us": "Bottle of Smelling Salts", "fr": "Flacon de sels à respirer",
        "de": "Riechsalzflasche", "ja": "気付け薬の瓶", "pl": "Butelka soli trzeźwiących",
        "ru": "Флакон нюхательной соли", "es": "Frasco de sales aromáticas",
    },
    "artisan_workshop_kotton_fabric_pack": {
        "zh-cn": "韧棉织物包", "en-us": "Kotton Fabric Bundle", "fr": "Botte de koton tissé",
        "de": "Bündel Kaumwollstoff", "ja": "コットン生地の束", "pl": "Pęk tkaniny z baxełny",
        "ru": "Свёрток коттоновой ткани", "es": "Fardo de tela de alkotón",
    },
    "artisan_workshop_large_alcohol_bottle": {
        "zh-cn": "大号医用酒精", "en-us": "Large Medical Alcohol Bottle", "fr": "Grande bouteille d’alcool médical",
        "de": "Große Flasche medizinischer Alkohol", "ja": "大容量医療用アルコール", "pl": "Duża butelka alkoholu medycznego",
        "ru": "Большая бутылка медицинского спирта", "es": "Botella grande de alcohol medicinal",
    },
    "artisan_workshop_galaxy_blend_pack": {
        "zh-cn": "罐装繁星果糊", "en-us": "Jar of Galaxy Blend", "fr": "Bocal de GalactiSun",
        "de": "Glas Galaxy Blend", "ja": "ギャラクシーブレンドの大瓶", "pl": "Słoik Galaktycznego Miksu",
        "ru": "Банка пасты «Галактика»", "es": "Tarro de Magigalaxia",
    },
    "artisan_workshop_processed_cheese_pack": {
        "zh-cn": "奶酪轮", "en-us": "Wheel of Processed Cheese", "fr": "Meule de fromage industriel",
        "de": "Laib verarbeiteter Käse", "ja": "加工チーズホイール", "pl": "Krąg przetworzonego sera",
        "ru": "Головка переработанного сыра", "es": "Rueda de queso ultraprocesado",
    },
    "artisan_workshop_processed_meat_pack": {
        "zh-cn": "箱装“泥炭”合成肉", "en-us": "Case of Peat", "fr": "Caisse de Presque-viande",
        "de": "Kiste Peat", "ja": "PEATの箱詰め", "pl": "Skrzynka Pięsa",
        "ru": "Ящик PEAT", "es": "Caja de PARNE",
    },
    "artisan_workshop_cat_bar_pack": {
        "zh-cn": "盒装猫咪巧克力棒", "en-us": "Box of Cat Chocolate Bars", "fr": "Boîte de barres Mic-Mac",
        "de": "Schachtel Cat-Schokoriegel", "ja": "CATチョコレートバーの箱", "pl": "Pudełko batoników Kocich",
        "ru": "Коробка батончиков CAT", "es": "Caja de CatKit",
    },
    "artisan_workshop_li_eat_snackbar_pack": {
        "zh-cn": "盒装轻食能量棒", "en-us": "Box of Li-Eat Snack Bars", "fr": "Boîte de barres Li-Eat",
        "de": "Schachtel Li-Eat-Snackriegel", "ja": "LI-EATスナックバーの箱", "pl": "Pudełko batonów Li-Eat",
        "ru": "Коробка батончиков Li-Eat", "es": "Caja de barritas Li-Eat",
    },
    "artisan_workshop_beis_icecream_pack": {
        "zh-cn": "贝氏优质香草冰激凌家庭装", "en-us": "Family Pack of Bei's Vanilla Icecream", "fr": "Pack familial de glace vanille de Bei",
        "de": "Familienpackung Beis Vanilleeis", "ja": "ベイのバニラアイス・ファミリーパック", "pl": "Zestaw rodzinny lodów Bei",
        "ru": "Семейная упаковка мороженого Bei's", "es": "Pack familiar de helado Bei",
    },
    "artisan_workshop_raw_meat_grid_pack": {
        "zh-cn": "真空塑封鲜肉", "en-us": "Vacuum-Sealed Raw Meat", "fr": "Viande crue sous vide",
        "de": "Vakuumverpacktes rohes Fleisch", "ja": "真空パック生肉", "pl": "Próżniowo pakowane surowe mięso",
        "ru": "Сырое мясо в вакууме", "es": "Carne cruda al vacío",
    },
    "artisan_workshop_large_fish_fillet_grid_pack": {
        "zh-cn": "真空塑封鱼肉", "en-us": "Vacuum-Sealed Fish Fillets", "fr": "Filets de poisson sous vide",
        "de": "Vakuumverpacktes Fischfilet", "ja": "真空パック魚の切り身", "pl": "Próżniowo pakowane filety rybne",
        "ru": "Рыбное филе в вакууме", "es": "Filetes de pescado al vacío",
    },
    "artisan_workshop_eel_fillet_grid_pack": {
        "zh-cn": "鳗鱼塔", "en-us": "Eel Fillet Stack", "fr": "Lot de filets d'anguille",
        "de": "Aalfilet-Stapel", "ja": "ウナギの切り身タワー", "pl": "Zestaw filetów z węgorza",
        "ru": "Набор филе угря", "es": "Torre de filetes de anguila",
    },
    "artisan_workshop_tilapia_roe_pack": {
        "zh-cn": "小盒罗非鱼卵", "en-us": "Small Box of Tilapia Roe",
        "fr": "Petite boîte d’œufs de tilapia", "de": "Kleine Schachtel Tilapialaich",
        "ja": "ティラピアの卵の小箱", "pl": "Małe pudełko ikry tilapii",
        "ru": "Коробочка икры тиляпии", "es": "Cajita de huevas de tilapia",
    },
    "artisan_workshop_gutter_tilapia_roe_pack": {
        "zh-cn": "小盒阴沟罗非鱼卵", "en-us": "Small Box of Gutter Tilapia Roe",
        "fr": "Petite boîte d’œufs de tilapia d’égout", "de": "Kleine Schachtel Abwassertilapialaich",
        "ja": "ガターティラピアの卵の小箱", "pl": "Małe pudełko ikry tilapii ściekowej",
        "ru": "Коробочка икры канализационной тиляпии", "es": "Cajita de huevas de alcantilapia",
    },
    "artisan_workshop_graft_tilapia_roe_pack": {
        "zh-cn": "小盒植皮罗非鱼卵", "en-us": "Small Box of Graft Tilapia Roe",
        "fr": "Petite boîte d’œufs de tilapia-greffon", "de": "Kleine Schachtel Transgen-Tilapia-Laich",
        "ja": "グラフトティラピアの卵の小箱", "pl": "Małe pudełko ikry tilapii przeszczepowej",
        "ru": "Коробочка икры модифицированной тиляпии", "es": "Cajita de huevas de tilapia injerto",
    },
    "artisan_workshop_fish_scrap_pack": {
        "zh-cn": "鱼杂堆", "en-us": "Pile of Fish Scrap",
        "fr": "Tas de déchets de poisson", "de": "Haufen Fischreste",
        "ja": "魚の内臓の山", "pl": "Sterta odpadków rybnych",
        "ru": "Кучка рыбных отходов", "es": "Montón de restos de pescado",
    },
    "artisan_workshop_energy_credit_dis_pack": {
        "zh-cn": "一次性电池飞机盒", "en-us": "Disposable Battery Box",
        "fr": "Boîte de piles jetables", "de": "Schachtel Einwegbatterien",
        "ja": "使い捨て電池の箱", "pl": "Pudełko baterii jednorazowych",
        "ru": "Коробка одноразовых батареек", "es": "Caja de pilas desechables",
    },
    "artisan_workshop_energy_credit_breeder_pack": {
        "zh-cn": "自充电电池飞机盒", "en-us": "Self-Charging Cell Box",
        "fr": "Boîte de piles à recharge autonome", "de": "Schachtel selbstladender Energiezellen",
        "ja": "自動充電池の箱", "pl": "Pudełko samoczynnie ładujących się ogniw",
        "ru": "Коробка самозарядных батарей", "es": "Caja de pilas autorrecargables",
    },
    "artisan_workshop_energy_credit_pack": {
        "zh-cn": "能量电池吸塑包", "en-us": "Energy Cell Blister Pack",
        "fr": "Blister de cellules d’énergie", "de": "Blisterpackung Energiezellen",
        "ja": "エネルギーセルのパック", "pl": "Blister ogniw energetycznych",
        "ru": "Блистер энергоячеек", "es": "Blíster de celdas de energía",
    },
    "artisan_workshop_energy_credit_ext_pack": {
        "zh-cn": "能量电池（2型）吸塑包", "en-us": "Mk. II Energy Cell Blister Pack",
        "fr": "Blister de cellules d’énergie Mk. II", "de": "Blisterpackung Energiezellen Mk. II",
        "ja": "エネルギーセル（Mk. II）のパック", "pl": "Blister ogniw energetycznych Mk II",
        "ru": "Блистер энергоячеек Mk. II", "es": "Blíster de celdas de energía Mk. II",
    },
    "artisan_workshop_wine_1_pack": {
        "zh-cn": "粗酿酒筐", "en-us": "Crate of Bucket Brew",
        "fr": "Caisse de vin rustique", "de": "Korb mit einfachem Wein",
        "ja": "粗造酒のかご", "pl": "Skrzynka podłego wina",
        "ru": "Ящик дешёвого вина", "es": "Cesta de vino peleón",
    },
    "artisan_workshop_wine_2_pack": {
        "zh-cn": "自酿酒盒", "en-us": "Homebrew Wine Box",
        "fr": "Coffret de vin maison", "de": "Karton Hauswein",
        "ja": "自家製ワインの箱", "pl": "Pudełko domowego wina",
        "ru": "Коробка домашнего вина", "es": "Caja de vino casero",
    },
    "artisan_workshop_wine_counterfeit_pack": {
        "zh-cn": "渍酿酒盒", "en-us": "Hoaxbrew Wine Box",
        "fr": "Coffret de vin « mais non »", "de": "Karton Scheinwein",
        "ja": "自仮製ワインの箱", "pl": "Pudełko domniemanego wina",
        "ru": "Коробка домешанного вина", "es": "Caja de vino casi casero",
    },
    "artisan_workshop_wine_3_pack": {
        "zh-cn": "佐餐酒盒", "en-us": "Table Wine Box",
        "fr": "Coffret de vin de table", "de": "Karton Tafelwein",
        "ja": "テーブルワインの箱", "pl": "Pudełko wina stołowego",
        "ru": "Коробка столового вина", "es": "Caja de vino de mesa",
    },
    "artisan_workshop_wine_4_pack": {
        "zh-cn": "酒庄原木酒盒", "en-us": "Wooden Reserve Wine Case",
        "fr": "Caisse en bois de vin de réserve", "de": "Holzkiste Reservewein",
        "ja": "熟成ワインの木箱", "pl": "Drewniana skrzynka wina rezerwowego",
        "ru": "Деревянный ящик выдержанного вина", "es": "Caja de madera de vino reserva",
    },
    "artisan_workshop_wine_5_pack": {
        "zh-cn": "珍藏软包酒盒", "en-us": "Padded Vintage Wine Case",
        "fr": "Coffret matelassé de grand cru", "de": "Gepolsterte Jahrgangsweinkiste",
        "ja": "最高級ワインの緩衝材入りケース", "pl": "Wyściełana skrzynka wybornego wina",
        "ru": "Мягкий футляр для коллекционного вина", "es": "Estuche acolchado de vino de añada",
    },
    "artisan_workshop_wine_empty_pack": {
        "zh-cn": "空酒瓶筐", "en-us": "Empty Wine Bottle Crate",
        "fr": "Caisse de bouteilles de vin vides", "de": "Korb leerer Weinflaschen",
        "ja": "空ワイン瓶のかご", "pl": "Skrzynka pustych butelek po winie",
        "ru": "Ящик пустых винных бутылок", "es": "Cesta de botellas de vino vacías",
    },
    "artisan_workshop_empty_beer_bottle_pack": {
        "zh-cn": "空啤酒瓶筐", "en-us": "Empty Beer Bottle Crate",
        "fr": "Caisse de bouteilles de bière vides", "de": "Korb leerer Bierflaschen",
        "ja": "空ビール瓶のかご", "pl": "Skrzynka pustych butelek po piwie",
        "ru": "Ящик пустых пивных бутылок", "es": "Cesta de botellas de cerveza vacías",
    },
    "artisan_workshop_wine_0_pack": {
        "zh-cn": "废弃酒瓶箱", "en-us": "Case of Undrinkable Wine",
        "fr": "Caisse de vin imbuvable", "de": "Kiste ungenießbarer Wein",
        "ja": "飲めないワインの箱", "pl": "Skrzynka niepijalnego wina",
        "ru": "Ящик непригодного вина", "es": "Caja de vino imbebible",
    },
    "artisan_workshop_feces_medium_pack": {
        "zh-cn": "沤肥桶", "en-us": "Compost Bin",
        "fr": "Bac à compost", "de": "Komposttonne",
        "ja": "堆肥容器", "pl": "Kompostownik",
        "ru": "Бак для компоста", "es": "Compostador",
    },
    "artisan_workshop_wine_berry_pack": {
        "zh-cn": "桶装荧光果", "en-us": "Bucket of BloomBerries",
        "fr": "Seau de floraisins", "de": "Eimer Blühbeeren",
        "ja": "ブルームベリーのバケツ", "pl": "Wiadro KwiatoGód",
        "ru": "Ведро цветоягод", "es": "Cubo de bayaúvas",
    },
    "artisan_workshop_caviar_pack": {
        "zh-cn": "精装鱼子酱", "en-us": "Case of Caviar", "fr": "Coffret de caviar",
        "de": "Kaviarkiste", "ja": "キャビアの化粧箱", "pl": "Zestaw kawioru",
        "ru": "Набор икры", "es": "Estuche de caviar",
    },
    "artisan_workshop_zerochew_pack": {
        "zh-cn": "一盒“零嚼”", "en-us": "Box of ZeroChew", "fr": "Boîte de Satié-T",
        "de": "Schachtel ZeroChew", "ja": "ZeroChewの箱", "pl": "Pudełko ZeroŁaku",
        "ru": "Коробка Античавки", "es": "Caja de ZeroChew",
    },
    "artisan_workshop_processed_milk_pack": {
        "zh-cn": "箱装碳酸代乳", "en-us": "Case of Pilk", "fr": "Caisse de Presque-lait",
        "de": "Kiste Pilk", "ja": "PILKのケース", "pl": "Skrzynka Pleka",
        "ru": "Ящик PILK", "es": "Caja de PECHE",
    },
    "artisan_workshop_processed_juice_pack": {
        "zh-cn": "箱装代糖果汁", "en-us": "Case of Puice", "fr": "Caisse de Presque-jus",
        "de": "Kiste Puice", "ja": "PUICEのケース", "pl": "Skrzynka Psoku",
        "ru": "Ящик PUICE", "es": "Caja de PUMO",
    },
    "artisan_workshop_soda_red_pack": {
        "zh-cn": "箱装汽水", "en-us": "Case of Soda", "fr": "Pack de soda",
        "de": "Kasten Limo", "ja": "ソーダのケース", "pl": "Zgrzewka napojów gazowanych",
        "ru": "Упаковка содовой", "es": "Caja de refrescos",
    },
    "artisan_workshop_energy_drink_pack": {
        "zh-cn": "箱装能量饮料", "en-us": "Case of Energy Drinks", "fr": "Pack de boissons énergisantes",
        "de": "Kasten Energydrinks", "ja": "エナジードリンクのケース", "pl": "Zgrzewka energetyków",
        "ru": "Упаковка энергетиков", "es": "Caja de bebidas energéticas",
    },
    "artisan_workshop_toilet_paper_pack_v2": {
        "zh-cn": "大包厕纸", "en-us": "Pack of Toilet Paper", "fr": "Pack de papier toilette",
        "de": "Großpackung Toilettenpapier", "ja": "トイレットペーパーの大袋", "pl": "Paczka papieru toaletowego",
        "ru": "Большая пачка туалетной бумаги", "es": "Paquete de papel higiénico",
    },
    "artisan_workshop_paper_towel_pack": {
        "zh-cn": "大包纸巾", "en-us": "Pack of Paper Towels", "fr": "Pack d'essuie-tout",
        "de": "Großpackung Küchenkrepp", "ja": "ペーパータオルの大袋", "pl": "Paczka ręczników papierowych",
        "ru": "Большая пачка бумажных полотенец", "es": "Paquete de papel de cocina",
    },
    "artisan_workshop_box_tampon_pack": {
        "zh-cn": "卫生棉条加量装", "en-us": "Bulk Pack of PAX Tampons", "fr": "Lot de tampons PAX",
        "de": "Vorratspackung PAX-Tampons", "ja": "PAXタンポン増量パック", "pl": "Zestaw tamponów PAX",
        "ru": "Большая упаковка тампонов PAX", "es": "Pack ahorro de tampones PAX",
    },
    "artisan_workshop_shampoo_pack": {
        "zh-cn": "大瓶四合一洗涤剂", "en-us": "Bulk Bottle of 4 In 1 Wash", "fr": "Bidon de nettoyant 4 en 1",
        "de": "Großflasche 4-in-1-Waschgel", "ja": "4in1 ウォッシュ特大ボトル", "pl": "Duża butla żelu 4 w 1",
        "ru": "Большая канистра средства 4 в 1", "es": "Garrafa de higiene 4 en 1",
    },
    "artisan_workshop_toothpaste_pack": {
        "zh-cn": "牙膏套组", "en-us": "Pack of Toothpaste", "fr": "Lot de dentifrice",
        "de": "Zahnpasta-Vorratspack", "ja": "歯磨き粉セット", "pl": "Zestaw past do zębów",
        "ru": "Набор зубной пасты", "es": "Pack de pasta de dientes",
    },
    "artisan_workshop_water_tablet_pack": {
        "zh-cn": "大瓶净水药片", "en-us": "Large Bottle of Water Tablets", "fr": "Grand flacon de tablettes assainissantes",
        "de": "Große Flasche Wasserreinigungstabletten", "ja": "浄水タブレットの大瓶", "pl": "Duża butelka tabletek do wody",
        "ru": "Большая банка таблеток для воды", "es": "Bote grande de pastillas potabilizadoras",
    },
    "artisan_workshop_water_test_strip_pack": {
        "zh-cn": "大瓶水质检测试纸", "en-us": "Large Tube of Water Testing Strips", "fr": "Grand tube de bandelettes hydriques",
        "de": "Große Dose Wasserteststreifen", "ja": "水質試験紙の大瓶", "pl": "Duże opakowanie papierków wskaźnikowych",
        "ru": "Большая туба тест-полосок для воды", "es": "Bote grande de tiras reactivas",
    },
    "artisan_workshop_large_water_filter": {
        "zh-cn": "大型滤水器", "en-us": "Large Water Filter", "fr": "Grand filtre à eau",
        "de": "Großer Wasserfilter", "ja": "大型ろ過器", "pl": "Duży filtr do wody",
        "ru": "Большой фильтр для воды", "es": "Filtro de agua grande",
    },
    "artisan_workshop_caffeine_pack_v2": {
        "zh-cn": "咖啡因片瓶", "en-us": "Bottle of Caffeine Pills", "fr": "Flacon de caféine",
        "de": "Fläschchen Koffeinpillen", "ja": "カフェイン錠剤の瓶", "pl": "Butelka tabletek kofeinowych",
        "ru": "Флакон таблеток кофеина", "es": "Frasco de pastillas de cafeína",
    },
    "artisan_workshop_salve_pack": {
        "zh-cn": "南丁格尔软膏罐", "en-us": "Jar of Nightingale's Salve", "fr": "Pot de baume de Mme Nightingale",
        "de": "Tiegel Nachtigallsalbe", "ja": "Nightingaleの軟膏の大壺", "pl": "Słoik balsamu Nightingale",
        "ru": "Банка сестринской мази", "es": "Tarro de ungüento Nightingale",
    },
    "artisan_workshop_birth_control_pill_pack": {
        "zh-cn": "避孕药瓶", "en-us": "Bottle of Birth Control Pills", "fr": "Flacon de pilules contraceptives",
        "de": "Fläschchen Antibabypillen", "ja": "避妊薬の瓶", "pl": "Butelka tabletek antykoncepcyjnych",
        "ru": "Флакон противозачаточных таблеток", "es": "Frasco de píldoras anticonceptivas",
    },
    "artisan_workshop_zyanide_pill_pack": {
        "zh-cn": "山奈德药瓶", "en-us": "Bottle of Zyanide Pills", "fr": "Flacon de Zyanide",
        "de": "Fläschchen Zyanid-Pillen", "ja": "ジアン化物錠剤の瓶", "pl": "Butelka tabletek zyjanku",
        "ru": "Флакон таблеток зианида", "es": "Frasco de píldoras de zianirina",
    },
    "artisan_workshop_fanta_pill_pack": {
        "zh-cn": "芬太药瓶", "en-us": "Bottle of Phanta Pills", "fr": "Flacon de Fantyl",
        "de": "Fläschchen Phanta-Pillen", "ja": "ファンタ錠剤の瓶", "pl": "Butelka tabletek Fenty",
        "ru": "Флакон таблеток Фенты", "es": "Frasco de píldoras de Phanta",
    },
    "artisan_workshop_phagimycin_pill_pack": {
        "zh-cn": "噬菌霉素药瓶", "en-us": "Bottle of Phagimycin Pills", "fr": "Flacon de Phagymicine",
        "de": "Fläschchen Phagimyzin-Pillen", "ja": "ファジマイシン錠剤の瓶", "pl": "Butelka tabletek fagomicyny",
        "ru": "Флакон таблеток фагимицина", "es": "Frasco de píldoras de Phagimycin",
    },
    "artisan_workshop_unlicensed_phagimycin_pill_pack": {
        "zh-cn": "无证噬菌霉素药瓶", "en-us": "Bottle of Unlicensed Phagimycin", "fr": "Flacon de Phagymicine clandestine",
        "de": "Fläschchen illegale Phagimyzin-Pillen", "ja": "未認可ファジマイシン錠剤の瓶", "pl": "Butelka nielegalnej fagomicyny",
        "ru": "Флакон самодельного фагимицина", "es": "Frasco de Phagimycin no autorizada",
    },
    "artisan_workshop_pink_alt_injector_pack": {
        "zh-cn": "联装奥克莫吸注射器", "en-us": "Pack of Nomore Injectors", "fr": "Lot d'injecteurs de Zéromore",
        "de": "Packung NoMore-Injektoren", "ja": "Nomore注射器パック", "pl": "Zestaw strzykawek Nomore",
        "ru": "Упаковка инъекторов Оксинета", "es": "Pack de inyectores de Noplús",
    },
    "artisan_workshop_pink_injector_pack": {
        "zh-cn": "联装奥克西莫注射器", "en-us": "Pack of Oxymore Injectors", "fr": "Lot d'injecteurs d'Oxymore",
        "de": "Packung OxyMore-Injektoren", "ja": "Oxymore注射器パック", "pl": "Zestaw strzykawek Oxymore",
        "ru": "Упаковка инъекторов Оксимора", "es": "Pack de inyectores de Oxyplús",
    },
    "artisan_workshop_large_purple_injector_pack": {
        "zh-cn": "联装免疫宁注射器", "en-us": "Pack of Immunivax Injectors", "fr": "Lot d'injecteurs d'Immunivax",
        "de": "Packung Immunivax-Injektoren", "ja": "Immunivax注射器パック", "pl": "Zestaw strzykawek Immunivax",
        "ru": "Упаковка инъекторов Иммунивакса", "es": "Pack de inyectores de Inmunivax",
    },
    "artisan_workshop_black_injector_pack": {
        "zh-cn": "联装赛纳普斯注射器", "en-us": "Pack of Synaprest Injectors", "fr": "Lot d'injecteurs de Synaprest",
        "de": "Packung Synaprest-Injektoren", "ja": "Synaprest注射器パック", "pl": "Zestaw strzykawek Synaprest",
        "ru": "Упаковка инъекторов Синапреста", "es": "Pack de inyectores de Neuralax",
    },
    "artisan_workshop_pure_white_injector_pack": {
        "zh-cn": "联装纳洛通注射器", "en-us": "Pack of Naloxgone Injectors", "fr": "Lot d'injecteurs de Naloxgone",
        "de": "Packung Naloxgone-Injektoren", "ja": "Naloxgone注射器パック", "pl": "Zestaw strzykawek Naloxgone",
        "ru": "Упаковка инъекторов Нелоксона", "es": "Pack de inyectores de Disipadina",
    },
    "artisan_workshop_dream_dust_pack": {
        "zh-cn": "一大瓶“梦尘”", "en-us": "Large Vial of \"Dream Dust\"", "fr": "Grand flacon de Poussière onirique",
        "de": "Große Phiole „Traumstaub“", "ja": "「ドリームダスト」の大瓶", "pl": "Duża fiolka „Proszku Snów”",
        "ru": "Большой флакон «пыли сновидений»", "es": "Frasco grande de onírica",
    },
    "artisan_workshop_nightmare_dust_pack": {
        "zh-cn": "一大瓶“梦魇尘”", "en-us": "Large Vial of \"Nightmare Dust\"", "fr": "Grand flacon de Poussière cauchemardesque",
        "de": "Große Phiole „Albtraumstaub“", "ja": "「ナイトメアダスト」の大瓶", "pl": "Duża fiolka „Proszku Koszmarów”",
        "ru": "Большой флакон «пыли кошмаров»", "es": "Frasco grande de onírica sombría",
    },
    "artisan_workshop_bandage_item_pack": {
        "zh-cn": "基础绷带纸包", "en-us": "Pack of Basic Bandages", "fr": "Paquet de bandages basiques",
        "de": "Packung einfache Verbände", "ja": "基本の包帯パック", "pl": "Paczka podstawowych bandaży",
        "ru": "Упаковка обычных бинтов", "es": "Paquete de vendas básicas",
    },
    "artisan_workshop_topical_bandage_item_pack": {
        "zh-cn": "外用药膏片盒", "en-us": "Box of Topical Bandages", "fr": "Boîte de bandages cicatrisants",
        "de": "Schachtel topische Verbände", "ja": "外用包帯の箱", "pl": "Pudełko bandaży regeneracyjnych",
        "ru": "Коробка заживляющих бинтов", "es": "Caja de vendas con gel",
    },
    "artisan_workshop_hemostatic_bandage_item_pack": {
        "zh-cn": "止血绷带战术箱", "en-us": "Case of Hemostatic Bandages", "fr": "Mallette de bandages hémostatiques",
        "de": "Koffer blutstillende Verbände", "ja": "止血包帯タクティカルケース", "pl": "Walizka bandaży hemostatycznych",
        "ru": "Кейс гемостатических бинтов", "es": "Maletín de vendas hemostáticas",
    },
    "artisan_workshop_tilapia_skin_graft_pack": {
        "zh-cn": "盒装罗非鱼植皮片", "en-us": "Box of Tilapia Skin Grafts", "fr": "Boîte de greffons de tilapia",
        "de": "Schachtel Transgen-Tilapia-Haut", "ja": "グラフトティラピアの皮の箱", "pl": "Pudełko przeszczepów z tilapii",
        "ru": "Коробка кожи тиляпии для пересадки", "es": "Caja de injertos de tilapia",
    },
    "artisan_workshop_blood_bag_pack": {
        "zh-cn": "血袋冷冻柜", "en-us": "Cooler of Blood Bags", "fr": "Glacière de poches de sang",
        "de": "Kühlbox Blutkonserven", "ja": "血液バッグ保冷ケース", "pl": "Chłodziarka z torbami na krew",
        "ru": "Термоконтейнер с пакетами крови", "es": "Nevera de bolsas de sangre",
    },
    "artisan_workshop_blue_blood_bag_pack": {
        "zh-cn": "“蓝血”恒温柜", "en-us": "Cooler of \"Blue Blood\"", "fr": "Glacière de sang bleu",
        "de": "Kühlbox „blaues Blut“", "ja": "青の血液バッグ恒温ケース", "pl": "Chłodziarka z „Niebieską krwią”",
        "ru": "Термоконтейнер с «голубой кровью»", "es": "Nevera de «sangre azul»",
    },
    "artisan_workshop_common_electronic_pack": {
        "zh-cn": "电子元件手提箱（普通）",
        "en-us": "Electronics Case (Common)",
        "fr": "Mallette de composants (communs)",
        "de": "Elektronikkoffer (gewöhnlich)",
        "ja": "電子部品ケース（一般）",
        "pl": "Walizka elektroniki (zwykła)",
        "ru": "Кейс электроники (обычная)",
        "es": "Maletín de componentes (comunes)"
    },
    "artisan_workshop_scrap_metal_pack": {
        "zh-cn": "大块废金属", "en-us": "Bundle of Scrap Metal", "fr": "Bloc de ferraille",
        "de": "Bündel Metallschrott", "ja": "金属くずの塊", "pl": "Paczka złomu",
        "ru": "Связка металлолома", "es": "Bloque de ferralla",
    },
    "artisan_workshop_common_chemical_pack": {
        "zh-cn": "专业化学用品（基础）", "en-us": "Pro Basic Chemical Supplies", "fr": "Matériel chimique pro (commun)",
        "de": "Profi-Chemiezubehör (gewöhnlich)", "ja": "業務用化学用品（一般）", "pl": "Profesjonalne środki chemiczne (zwykłe)",
        "ru": "Проф. химические припасы (обычные)", "es": "Suministros químicos pro (común)",
    },
    "artisan_workshop_restricted_chemical_pack": {
        "zh-cn": "专业化学用品（管制）", "en-us": "Pro Restricted Chemical Supplies", "fr": "Matériel chimique pro (interdit)",
        "de": "Profi-Chemiezubehör (reglementiert)", "ja": "業務用化学用品（制限）", "pl": "Profesjonalne środki chemiczne (objęte ograniczeniami)",
        "ru": "Проф. химические припасы (ограниченного доступа)", "es": "Suministros químicos pro (acceso restringido)",
    },
    "artisan_workshop_printer_plastic_pack": {
        "zh-cn": "3D打印耗材轮", "en-us": "Spool of 3D Printing Filament", "fr": "Bobine de filament 3D",
        "de": "Spule 3D-Druck-Filament", "ja": "3Dフィラメント大型リール", "pl": "Szpula filamentu 3D",
        "ru": "Катушка нити для 3D-принтера", "es": "Bobina de filamentos 3D",
    },
    "artisan_workshop_gun_part_pack": {
        "zh-cn": "枪械零件手提箱", "en-us": "Case of Gun Parts", "fr": "Mallette de pièces d'arme",
        "de": "Koffer Waffenteile", "ja": "銃の部品アタッシュケース", "pl": "Walizka elementów broni",
        "ru": "Кейс деталей оружия", "es": "Maletín de componentes de armas",
    },
    "artisan_workshop_common_ore_pack": {
        "zh-cn": "金属矿石箱", "en-us": "Crate of Metal Ore", "fr": "Caisse de minerai de métal",
        "de": "Kiste Metallerz", "ja": "鉱石の木箱", "pl": "Skrzynia rudy metalu",
        "ru": "Ящик металлической руды", "es": "Caja de mineral",
    },
    "artisan_workshop_metal_ingot_pack": {
        "zh-cn": "金属锭堆垛", "en-us": "Stack of Metal Ingots", "fr": "Pile de lingots de métal",
        "de": "Stapel Metallbarren", "ja": "インゴットの山", "pl": "Stos sztabek metalu",
        "ru": "Стопка слитков металла", "es": "Pila de lingotes de metal",
    },
    "artisan_workshop_nuts_metal_pack": {
        "zh-cn": "螺丝盒", "en-us": "Box of Metal Screws", "fr": "Boîte de vis en métal",
        "de": "Schachtel Metallschrauben", "ja": "ネジの箱", "pl": "Pudełko metalowych śrub",
        "ru": "Коробка металлических винтов", "es": "Caja de tornillos",
    },
    "artisan_workshop_wire_pack": {
        "zh-cn": "线缆捆", "en-us": "Bundle of Wire", "fr": "Botte de câbles",
        "de": "Kabelbündel", "ja": "ワイヤーの束", "pl": "Wiązka przewodów",
        "ru": "Бухта проводов", "es": "Rollo de cables",
    },
    "artisan_workshop_coffee_bean_pack": {
        "zh-cn": "咖啡豆罐",
        "en-us": "Jar of Coffee Beans",
        "fr": "Bocal de grains de café",
        "de": "Dose Kaffeebohnen",
        "ja": "コーヒー豆の瓶",
        "pl": "Słoik ziaren kawy",
        "ru": "Банка кофейных зёрен",
        "es": "Tarro de granos de café"
    },
    "beerCase": {
        "zh-cn": "红魔鬼啤酒箱", "en-us": "Red Imp Beer Case", "fr": "Caisse de bière Red Imp",
        "de": "Red Imp-Bierkasten", "ja": "レッドインプビールのケース", "pl": "Skrzynka piwa Red Imp",
        "ru": "Ящик пива Red Imp", "es": "Caja de cerveza Red Imp",
    },
    "nutrifruit_seed_packet": {
        "zh-cn": "营养果种子包", "en-us": "Nutrifruit Seed Packet", "fr": "Sachet de graines de nutrifruit",
        "de": "Päckchen Nutrifrucht-Saatgut", "ja": "ニュートリフルーツの種袋", "pl": "Paczka nasion Pożywnowocu",
        "ru": "Пакет семян нутрифруктов", "es": "Sobre de semillas de nutrifruta",
    },
    "artisan_workshop_dream_cap_seed_pack": {
        "zh-cn": "梦帽菇种子包", "en-us": "Packet of Dream Cap Spores", "fr": "Sachet de spores d'amanite onirique",
        "de": "Päckchen Traumkappensporen", "ja": "ドリームキノコ胞子パック", "pl": "Paczka zarodników snówki",
        "ru": "Пакет спор сонника", "es": "Sobre de esporas de amanita onírica",
    },
    "artisan_workshop_fillerweed_seed_pack": {
        "zh-cn": "填料草种子包", "en-us": "Packet of Fillerweed Seeds", "fr": "Sachet de graines de pâlaitue",
        "de": "Päckchen Füllkrautsamen", "ja": "フィラーウィードの種袋", "pl": "Paczka nasion zapchwasta",
        "ru": "Пакет семян набей-травы", "es": "Sobre de semillas de borrajilla",
    },
    "artisan_workshop_kotton_seed_pack": {
        "zh-cn": "韧绵种子包", "en-us": "Packet of Kotton Seeds", "fr": "Sachet de graines de koton",
        "de": "Päckchen Kaumwollsamen", "ja": "ワタの種袋", "pl": "Paczka nasion baxełny",
        "ru": "Пакет семян коттона", "es": "Sobre de semillas de alkotón",
    },
    "artisan_workshop_hydroreed_seed_pack": {
        "zh-cn": "水培芦苇种子包", "en-us": "Packet of Hydroreed Seeds", "fr": "Sachet de graines d'hydroseau",
        "de": "Päckchen Hydroschilf-Saatgut", "ja": "ハイドロリードの種袋", "pl": "Paczka nasion hydrotrzciny",
        "ru": "Пакет семян гидротростника", "es": "Sobre de semillas de hidrojunco",
    },
    "artisan_workshop_bloomberry_seed_pack": {
        "zh-cn": "荧光莓种子包", "en-us": "Packet of Bloomberry Seeds", "fr": "Sachet de graines de floraisin",
        "de": "Päckchen Blühbeerensamen", "ja": "ブルームベリーの種袋", "pl": "Paczka nasion KwiatoGody",
        "ru": "Пакет семян цветоягоды", "es": "Sobre de semillas de bayaúva",
    },
    "artisan_workshop_wine_yeast_red_pack": {
        "zh-cn": "合成酵母包", "en-us": "Pack of Synthetic Yeast", "fr": "Lot de levure synthétique",
        "de": "Packung synthetische Hefe", "ja": "合成酵母パック", "pl": "Paczka drożdży syntetycznych",
        "ru": "Упаковка синтетических дрожжей", "es": "Paquete de levadura sintética",
    },
    "artisan_workshop_wine_superyeast_pack": {
        "zh-cn": "超级酵母包", "en-us": "Pack of Super Yeast", "fr": "Lot de super levure",
        "de": "Packung Superhefe", "ja": "超酵母パック", "pl": "Paczka superdrożdży",
        "ru": "Упаковка супер-дрожжей", "es": "Paquete de superlevadura",
    },
    "artisan_workshop_wine_yeast_pack": {
        "zh-cn": "酵母包", "en-us": "Pack of Yeast", "fr": "Lot de levure",
        "de": "Packung Hefe", "ja": "酵母パック", "pl": "Paczka drożdży",
        "ru": "Упаковка дрожжей", "es": "Paquete de levadura",
    },
    "artisan_workshop_nutrifruit_grid_pack": {
        "zh-cn": "一兜营养果", "en-us": "Bag of Nutrifruit", "fr": "Sac de nutrifruits",
        "de": "Sack Nutrifrüchte", "ja": "ニュートリフルーツ袋詰め", "pl": "Worek Pożywnowoców",
        "ru": "Сетка нутрифруктов", "es": "Bolsa de nutrifruta",
    },
    "artisan_workshop_fillerweed_grid_pack": {
        "zh-cn": "大型填料草", "en-us": "Bundle of Fillerweed", "fr": "Botte de pâlaitue",
        "de": "Bündel Füllkraut", "ja": "フィラーウィードの束", "pl": "Pęczek zapchwasta",
        "ru": "Пучок набей-травы", "es": "Manojo de borrajilla",
    },
    "artisan_workshop_kotton_fiber_grid_pack": {
        "zh-cn": "一袋韧绵", "en-us": "Bag of Kotton Fiber", "fr": "Sac de fibres de koton",
        "de": "Beutel Kaumwolle", "ja": "ワタの繊維袋", "pl": "Worek włókna z baxełny",
        "ru": "Мешок коттонового волокна", "es": "Bolsa de fibra de alkotón",
    },
    "artisan_workshop_hydroreed_filter_pack": {
        "zh-cn": "一捆芦苇滤芯", "en-us": "Bundle of Hydroreed Filters", "fr": "Botte de filtres en hydroseau",
        "de": "Bündel Hydroschilffilter", "ja": "ろ過ハイドロリードの束", "pl": "Wiązka filtrów hydrotrzcinowych",
        "ru": "Связка фильтров из гидротростника", "es": "Haz de filtros de hidrojuncos",
    },
    "artisan_workshop_dream_cap_grid_pack": {
        "zh-cn": "一篮食用帽菇", "en-us": "Basket of Meal Caps", "fr": "Panier d'amanites comestibles",
        "de": "Korb Mahlkappen", "ja": "ミールキノコのカゴ", "pl": "Koszyk jedzeniówek",
        "ru": "Корзина съедобников", "es": "Cesta de amanitas comestibles",
    },
    "artisan_workshop_dream_cap_chem_grid_pack": {
        "zh-cn": "罐装梦帽菇", "en-us": "Jar of Dream Caps", "fr": "Bocal d'amanites oniriques",
        "de": "Glas Traumkappen", "ja": "ドリームキノコの瓶詰め", "pl": "Słoik snówek",
        "ru": "Банка сонников", "es": "Tarro de amanitas oníricas",
    },
    "artisan_workshop_nightmare_cap_pack": {
        "zh-cn": "罐装梦魇菇", "en-us": "Jar of Nightmare Caps", "fr": "Bocal d'amanites cauchemardesques",
        "de": "Glas Albtraumkappen", "ja": "ナイトメアキノコの瓶詰め", "pl": "Słoik koszmarówek",
        "ru": "Банка кошмарников", "es": "Tarro de amanitas sombrías",
    },
}

# The Brazilian translation is delivered as one key-to-text map, including the manual.
PTBR = json.loads((MOD_ROOT / "tools" / "ptbr.json").read_text(encoding="utf-8-sig"))
for key, (_, translations) in STRINGS.items():
    translations["ptbr"] = PTBR[key]
for pid, translations in PACK_NAMES.items():
    if f"pack.{pid}" in PTBR:
        translations["ptbr"] = PTBR[f"pack.{pid}"]

TEMPLATE_README = """# Artisan Workshop Translations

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
"""


def write_json(path: Path, payload) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(payload, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


def write_lang_file(path: Path, locale: str, mapping: dict) -> None:
    strings = [{"key": k, "text": v} for k, v in mapping.items()]
    write_json(path, {"schema": 1, "locale": locale, "strings": strings})


def collect_source_keys() -> set:
    pat = re.compile(r'Loc\.(?:Get|Format)\(\s*"([^"]+)"')
    keys = set()
    for cs in SRC_DIR.glob("*.cs"):
        for m in pat.finditer(cs.read_text(encoding="utf-8-sig")):
            keys.add(m.group(1))
    return keys


def collect_active_pack_ids() -> list:
    ids = []
    for line in TSV_PATH.read_text(encoding="utf-8-sig").splitlines()[1:]:
        if not line.strip() or line.startswith("#"):
            continue
        cols = line.split("\t")
        if len(cols) >= 5 and cols[4] == "active":
            out_id = cols[9].strip() if len(cols) > 9 and cols[9].strip() else f"artisan_workshop_{cols[1].strip()}_pack"
            ids.append(out_id)
    return ids


def placeholders(text: str) -> set:
    return set(re.findall(r"\{\d+\}", text))


def validate() -> None:
    src_keys = collect_source_keys()
    missing_keys = sorted(src_keys - set(STRINGS.keys()))
    if missing_keys:
        raise ValueError(f"Missing keys in STRINGS: {missing_keys}")

    for key, (group, locs) in STRINGS.items():
        if group not in ("ui", "items", "settings"):
            raise ValueError(f"Invalid group for {key}: {group}")
        en_ph = placeholders(locs["en-us"])
        for loc in LOCALES:
            val = locs.get(loc, "").strip()
            if not val:
                raise ValueError(f"Empty translation: {key} [{loc}]")
            if placeholders(val) != en_ph:
                raise ValueError(f"Placeholder mismatch for {key} [{loc}]: {placeholders(val)} != {en_ph}")

    active_packs = collect_active_pack_ids()
    missing_packs = sorted(set(active_packs) - set(PACK_NAMES.keys()))
    if missing_packs:
        raise ValueError(f"Missing pack names: {missing_packs}")
    for pid in active_packs:
        for loc in LOCALES:
            if not PACK_NAMES[pid].get(loc, "").strip():
                raise ValueError(f"Empty pack name: {pid} [{loc}]")


def locale_groups(locale: str, active_packs: list, guide: dict) -> dict:
    groups = {"ui": {}, "items": {}, "settings": {}, "packs": {}, "guide": guide}
    for key, (group, locs) in STRINGS.items():
        groups[group][key] = locs[locale]
    groups["packs"] = {f"pack.{pid}": PACK_NAMES[pid][locale] for pid in active_packs}
    return groups


def check_lang_files(active_packs: list) -> None:
    guides = build_guides()
    for directory in (*LOCALES, "template"):
        locale = "en-us" if directory == "template" else directory
        book, guide = guides[locale]
        for group, expected in locale_groups(locale, active_packs, guide).items():
            path = LANG_OUT / directory / f"{group}.json"
            payload = json.loads(path.read_text(encoding="utf-8-sig"))
            entries = payload["strings"]
            actual = {entry["key"]: entry["text"] for entry in entries}
            if payload.get("schema") != 1 or payload.get("locale") != locale or len(entries) != len(actual):
                raise ValueError(f"Invalid language metadata or duplicate keys: {path}")
            changed = sorted(key for key in actual.keys() & expected.keys() if actual[key] != expected[key])
            if actual != expected:
                raise ValueError(
                    f"Stale language catalog {path}: missing={sorted(expected.keys() - actual.keys())}, "
                    f"extra={sorted(actual.keys() - expected.keys())}, changed={changed}"
                )
        if directory != "template":
            path = LANG_OUT / directory / "workshop_guide.json"
            if json.loads(path.read_text(encoding="utf-8-sig")) != book:
                raise ValueError(f"Stale guide layout or localization keys: {path}")
    print(f"Translation catalogs: {len(LOCALES)} locales + template, {len(STRINGS)} core strings + "
          f"{len(active_packs)} pack names + {len(guides['en-us'][1])} guide keys each")


def build_guide_for_locale(locale: str, base_zh: dict, base_en: dict) -> dict:
    gt = GUIDE_TRANSLATIONS[locale]
    book = copy.deepcopy(base_zh if locale in ("zh-cn", "ja") else base_en)
    book["title"] = gt["book_title"]
    book["item"]["name"] = gt["book_title"]
    book["item"]["description"] = gt["item_desc"]

    for el in book["chrome"]:
        if el.get("id") == "chapter_tab_hint":
            el["text"] = gt["tab_hint"]

    tab_map = {
        "chapter_quickstart_label": gt["tab_quickstart"],
        "chapter_settings_label": gt["tab_settings"],
        "chapter_catalog_label": gt["tab_catalog"],
    }
    for tmpl in book["templates"]:
        for el in tmpl.get("elements", []):
            eid = el.get("id")
            if eid in tab_map:
                el["text"] = tab_map[eid]

    page_titles = gt["page_titles"]
    if len(page_titles) != len(book["pages"]):
        raise ValueError(f"Guide page count mismatch for {locale}: {len(page_titles)} titles for {len(book['pages'])} pages")
    elem_texts = gt["elements"]
    hints = [el["id"] for page in book["pages"] for el in page["elements"]
             if el.get("id", "").startswith("mix_")]
    expected = {key for key in elem_texts if key.startswith("mix_") and elem_texts[key].strip()}
    if len(set(hints)) != len(hints) or set(hints) != expected:
        raise ValueError(f"Missing, duplicate or stale catalog hints for {locale}: {set(hints) ^ expected}")
    for idx, page in enumerate(book["pages"]):
        for el in page.get("elements", []):
            eid = el.get("id")
            if eid == "header":
                el["text"] = gt["header"]
            elif eid == "title":
                el["text"] = page_titles[idx]
            elif eid in elem_texts:
                el["text"] = elem_texts[eid]
    return book


def key_guide_text(book: dict) -> dict:
    strings = {}

    def key_field(data, field, key, loc_field="loc"):
        text = data[field]
        if not text or strings.setdefault(key, text) != text:
            raise ValueError(f"Missing or conflicting guide text for {key}")
        data[loc_field] = key

    def key_elements(elements, title_key=None):
        for element in elements:
            if not element.get("text"):
                continue
            identifier = element["id"]
            key = title_key if identifier == "title" else f"guide.text.{identifier}"
            key_field(element, "text", key)

    key_field(book, "title", "guide.book.title", "titleLoc")
    key_field(book["item"], "name", "guide.item.name", "nameLoc")
    key_field(book["item"], "description", "guide.item.description", "descriptionLoc")
    key_elements(book["chrome"])
    for template in book["templates"]:
        key_elements(template["elements"])
    for page in book["pages"]:
        # Derive the title key from a stable content ID, so inserting a page does not renumber keys.
        content_id = next(element["id"] for element in page["elements"] if element["id"] not in ("header", "title"))
        key_elements(page["elements"], f"guide.title.{content_id}")
    return strings


def build_guides() -> dict:
    base_zh = json.loads((BOOKS_DIR / "zh-cn" / "workshop_guide.json").read_text(encoding="utf-8-sig"))
    base_en = json.loads((BOOKS_DIR / "en-us" / "workshop_guide.json").read_text(encoding="utf-8-sig"))
    guides = {}
    for locale in LOCALES:
        if locale == "ptbr":
            book = copy.deepcopy(base_en)
            reference = key_guide_text(book)
            expected = set(STRINGS) | {f"pack.{pid}" for pid in collect_active_pack_ids()} | set(reference)
            if expected != PTBR.keys() or not all(value.strip() for value in PTBR.values()):
                raise ValueError(f"Missing, unexpected or empty ptbr strings: {expected ^ PTBR.keys()}")
            book["title"] = PTBR[book["titleLoc"]]
            for field in ("name", "description"):
                book["item"][field] = PTBR[book["item"][field + "Loc"]]
            for block in [book["chrome"], *(x["elements"] for x in book["templates"] + book["pages"])]:
                for element in block:
                    if element.get("loc") in reference:
                        element["text"] = PTBR[element["loc"]]
        else:
            book = build_guide_for_locale(locale, base_zh, base_en)
        guides[locale] = (book, key_guide_text(book))
    reference = guides["en-us"][1]
    for locale, (_, strings) in guides.items():
        if strings.keys() != reference.keys():
            raise ValueError(f"Guide keys differ from English for {locale}")
        for key, text in strings.items():
            if placeholders(text) != placeholders(reference[key]):
                raise ValueError(f"Guide placeholder mismatch for {key} [{locale}]")
    return guides


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check generated language catalogs without writing files")
    args = parser.parse_args()
    validate()
    active_packs = collect_active_pack_ids()
    if args.check:
        check_lang_files(active_packs)
        return

    guides = build_guides()

    for loc in LOCALES:
        loc_dir = LANG_OUT / loc
        guide, strings = guides[loc]
        for group, mapping in locale_groups(loc, active_packs, strings).items():
            write_lang_file(loc_dir / f"{group}.json", loc, mapping)

        write_json(loc_dir / "workshop_guide.json", guide)
        if loc in ("zh-cn", "en-us"):
            write_json(BOOKS_DIR / loc / "workshop_guide.json", guide)

    # Write contributor template folder (English reference)
    tpl_dir = LANG_OUT / "template"
    english, english_strings = guides["en-us"]
    for group, mapping in locale_groups("en-us", active_packs, english_strings).items():
        write_lang_file(tpl_dir / f"{group}.json", "en-us", mapping)
    (tpl_dir / "README.md").write_text(TEMPLATE_README, encoding="utf-8")

    print(f"Generated {len(LOCALES)} locales ({len(STRINGS)} core strings + {len(active_packs)} packs + "
          f"{len(english['pages'])}-page guide, {len(english_strings)} guide keys each) + template OK.")


if __name__ == "__main__":
    main()
