namespace ArtisanWorkshop
{
    internal static class RecipeNotes
    {
        private const string PendingKey = "recipe_notes_pending";
        private const int Zyanide = 1;
        private const int BirthControl = 2;

        internal static void Deliver()
        {
            PlayerStore store = PlayerStore.Instance;
            if (store == null || SaveManager.IsDecoding || EmporiumEntry.Instance?.frontInvinvElement == null)
                return;

            // Missing means this save has never recorded a delivery. Zero means both notes arrived.
            int pending = ModHelper.GetModDataInt(ModEntry.Id, PendingKey, Zyanide | BirthControl);
            if ((pending & Zyanide) != 0 && store.TryAddDirectSellingItemToTable(CreateZyanide(), isOwend: true))
            {
                pending &= ~Zyanide;
                ModHelper.SetModDataInt(ModEntry.Id, PendingKey, pending);
            }
            if ((pending & BirthControl) != 0 && store.TryAddDirectSellingItemToTable(CreateBirthControl(), isOwend: true))
                ModHelper.SetModDataInt(ModEntry.Id, PendingKey, pending & ~BirthControl);
        }

        private static GameItem CreateZyanide() => Create(
            "item_zyanide_pill_name",
            "note_zyanide_body",
            "第1步：回收炉渣\n" +
            "- 在熔炉装上炉渣回收芯片，用普通矿石炼锭，取出黄晶炉渣\n" +
            "第2步：酸萃取\n" +
            "- 用搅拌机处理炉渣，按黄晶粉体积等量加酸\n" +
            "- 加热至85–95°C，制成黄晶萃取液\n" +
            "第3步：转制\n" +
            "- 降至45–55°C，再加碱。中和残酸后，碱的体积须与萃取液等量才能全部转制\n" +
            "第4步：过滤和蒸发\n" +
            "- 用韧棉织物滤去不溶性碎屑，再用蒸发器干燥\n" +
            "第5步：成型\n" +
            "- 在化学制剂成型机中选择“山奈德片”，每片用0.6 mL干料",
            "Step 1: Recover slag\n" +
            "- Fit a Slag Recovery Chip to the furnace. Smelt common ore and collect the yellow crystal slag.\n" +
            "Step 2: Acid extraction\n" +
            "- Blend the slag, add acid to match the powder volume, and heat to 85–95°C to make Yellow Crystal Extract.\n" +
            "Step 3: Conversion\n" +
            "- Cool to 45–55°C and add base. For full conversion, match the extract volume with the base left after neutralization.\n" +
            "Step 4: Filter and evaporate\n" +
            "- Filter out insoluble debris with kotton fabric. Dry the mixture in the evaporator.\n" +
            "Step 5: Press\n" +
            "- Select Zyanide Pill on the chemical finisher. Each pill takes 0.6 mL of dry material.");

        private static GameItem CreateBirthControl() => Create(
            "item_birth_control_pill_name",
            "note_birth_control_body",
            "第1步：原料准备\n" +
            "- 用搅拌机处理酵母或超级酵母。另取含植物质的加工液，例如搅拌后的食用帽菇\n" +
            "第2步：发酵\n" +
            "- 混合植物质与酵母成分，按体积约8∶1投料\n" +
            "- 保持28–40°C，直到生成甾体中间体\n" +
            "第3步：转制\n" +
            "- 将同一容器升至45–55°C，让甾体中间体转成避孕药成分\n" +
            "第4步：过滤和蒸发\n" +
            "- 用普通滤水器滤去碎屑和剩余酵母成分，再用蒸发器干燥\n" +
            "第5步：成型\n" +
            "- 在化学制剂成型机中选择“避孕药”，每片用0.1 mL干料",
            "Step 1: Prepare ingredients\n" +
            "- Blend yeast or superyeast. Prepare a mixture containing plant matter, such as blended meal caps.\n" +
            "Step 2: Ferment\n" +
            "- Mix plant matter and yeast component at about 8:1 by volume. Hold at 28–40°C to make the steroid intermediate.\n" +
            "Step 3: Convert\n" +
            "- Heat the same container to 45–55°C to turn the intermediate into contraceptive.\n" +
            "Step 4: Filter and evaporate\n" +
            "- Remove debris and leftover yeast component with a standard water filter. Dry the mixture in the evaporator.\n" +
            "Step 5: Press\n" +
            "- Select Birth Control Pill on the chemical finisher. Each pill takes 0.1 mL of dry material.");

        private static GameItem Create(string itemNameKey, string bodyKey, string chineseBody, string englishBody)
        {
            string title = LocHelper.GetLocalizedItem(itemNameKey);
            GameItem note = PreBuiltItemHelper.CreateHandnote(
                Loc.Get(bodyKey, chineseBody, englishBody), title,
                Loc.Get("mod_name", "匠作工坊", "Artisan Workshop"), 2);
            note.name = Loc.Format("item_formula_note_name", "{0}配方", "{0} Formula", title);
            return note;
        }
    }
}
