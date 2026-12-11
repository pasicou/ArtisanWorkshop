using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class PackPrinter
    {
        private const string PatchId = ModEntry.Id + ".pack_printer";
        private static readonly Type[] IngredientSignature = { typeof(GameItem), typeof(List<GameItem>) };
        private static readonly Type[] QualitySignature = { typeof(GameItem), typeof(GameItem), typeof(List<GameItem>) };
        private static Harmony harmony;
        private static Action<GameItem, GameItem, List<GameItem>> captureQuality;
        private static Func<GameItem, string, int> nativeUnits;
        private static Func<GameItem, string, int> nativeUses;
        private static Dictionary<string, int> nativePartCounts;
        private static Dictionary<string, int> nativeQualityBonuses;
        private static Func<GameItem, string, int> nativeReloadUnits;
        private static Func<GameItem, int> nativeDefaultReloadUnits;
        private static MethodInfo nativeCapture;
        [ThreadStatic] private static Cycle current;

        private sealed class Cycle
        {
            internal GameItem Chip;
            internal GameItem[] Tray;
            internal List<GameItem> ActiveTray;
            internal List<GameItem> ActiveSelection;
            internal readonly List<Ingredient> Selection = new List<Ingredient>();
        }

        private sealed class Ingredient
        {
            internal GameItem Native;
            internal MachinePackInput Pack;
            internal SealedPacks.SealedEntry Entry;

            internal bool TryGetPurity(out bool enabled, out string purity)
            {
                const string tag = "INGOT_PURITY_TAG";
                if (Native != null)
                {
                    enabled = Native.IsTag(tag);
                    purity = enabled ? IngotPurityHelper.GetPurity(Native) : null;
                    return true;
                }
                bool known = MachinePackInput.TryGetStoredTag(Entry, tag, out var stored);
                enabled = stored?.Enabled == true;
                purity = stored?.StringValue;
                return known;
            }
        }

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                var factory = AccessTools.Method(typeof(MachinePrinter), nameof(MachinePrinter.Printer), Type.EmptyTypes);
                var quality = AccessTools.Method(typeof(MachinePrinter), "CaptureIngotQuality", QualitySignature);
                var get = ProgressMethod(nameof(MachineProgressHelper.GetItemsToConsume));
                var consume = ProgressMethod(nameof(MachineProgressHelper.ConsumeRequiredAdditionalItems));
                if (factory == null || quality == null || get == null || consume == null ||
                    !PatchProcessor.GetOriginalInstructions(quality).Any(instruction => instruction.Calls(get)) ||
                    !PatchProcessor.GetOriginalInstructions(consume).Any(instruction => instruction.Calls(get)))
                    throw new InvalidOperationException("Printer ingredient and purity methods have changed.");

                captureQuality = (Action<GameItem, GameItem, List<GameItem>>)Delegate.CreateDelegate(
                    typeof(Action<GameItem, GameItem, List<GameItem>>), quality);
                nativeCapture = quality;
                var countSignature = new[] { typeof(GameItem), typeof(string) };
                var compactor = ModReflect.FindType("MaterialCompactorHelper");
                nativeUnits = compactor == null
                    ? null
                    : BindCount(ModReflect.Target(compactor, "UnitsOf", countSignature) as MethodInfo);
                nativeUses = BindCount(AccessTools.Method(typeof(MachineProgressHelper), "UsesOf", countSignature));
                nativePartCounts = GetPurityTable("GUN_PART_COUNT_BY_PURITY");
                nativeQualityBonuses = GetPurityTable("INGOT_QUALITY_BONUS");
                var ammoPress = ModReflect.FindType("AmmoPressHelper");
                nativeReloadUnits = ammoPress == null ? null :
                    BindCount(ModReflect.Target(ammoPress, "GetChipUnitsForPurity", countSignature) as MethodInfo);
                var defaultReload = ammoPress == null ? null :
                    ModReflect.Target(ammoPress, "GetChipUnits", new[] { typeof(GameItem) }) as MethodInfo;
                nativeDefaultReloadUnits = defaultReload == null ? null :
                    (Func<GameItem, int>)Delegate.CreateDelegate(typeof(Func<GameItem, int>), defaultReload);
                var cycle = WorkshopChemistry.FindCallbackWithCall(factory, quality);
                patches.Patch(get, prefix: Hook(nameof(SelectIngredients)));
                patches.Patch(cycle, prefix: Hook(nameof(Begin)), transpiler: Hook(nameof(ScopeIngredientCalls)),
                    finalizer: Hook(nameof(End)));
                patches.Patch(factory, postfix: Hook(nameof(AllowSealedInput)));
                harmony = patches;
            }
            catch
            {
                patches.UnpatchAll(PatchId);
                throw;
            }
        }

        internal static void Uninstall()
        {
            harmony?.UnpatchAll(PatchId);
            harmony = null;
        }

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(PackPrinter), name);

        private static Func<GameItem, string, int> BindCount(MethodInfo method)
        {
            if (method == null || !method.IsStatic || method.ReturnType != typeof(int)) return null;
            return (Func<GameItem, string, int>)Delegate.CreateDelegate(typeof(Func<GameItem, string, int>), method);
        }

        private static MethodInfo ProgressMethod(string name) =>
            AccessTools.Method(typeof(MachineProgressHelper), name, IngredientSignature);

        private static Dictionary<string, int> GetPurityTable(string name) =>
            AccessTools.Field(typeof(MachinePrinter), name)?.GetValue(null) as Dictionary<string, int>;

        private static IEnumerable<CodeInstruction> ScopeIngredientCalls(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            MethodInfo[] native =
            {
                ProgressMethod(nameof(MachineProgressHelper.HasRequiredAdditionalItems)),
                AccessTools.Method(typeof(MachinePrinter), "CaptureIngotQuality", QualitySignature),
                ProgressMethod(nameof(MachineProgressHelper.ConsumeRequiredAdditionalItems))
            };
            string[] wrappers = { nameof(Check), nameof(Capture), nameof(Consume) };
            int last = -1;
            for (int i = 0; i < native.Length; i++)
            {
                int index = code.FindIndex(instruction => instruction.Calls(native[i]));
                if (index <= last || code.Count(instruction => instruction.Calls(native[i])) != 1)
                    throw new InvalidOperationException("Printer cycle no longer uses the expected ingredient calls.");
                code[index].opcode = OpCodes.Call;
                code[index].operand = AccessTools.Method(typeof(PackPrinter), wrappers[i]);
                last = index;
            }
            return code;
        }

        private static void Begin(out Cycle __state)
        {
            __state = current;
            current = ModEntry.Enabled && !SaveManager.IsDecoding ? new Cycle() : null;
        }

        private static Exception End(Exception __exception, Cycle __state)
        {
            current = __state;
            return __exception;
        }

        private static void AllowSealedInput(GameItem __result)
        {
            if (!(MachineHelper.GetBodyStorage(__result, 2) is GameInventory input)) return;
            var native = input.mayInventoryAddItemFunc;
            input.mayInventoryAddItemFunc = (item, inventory) =>
                (native != null && native.InvokeAllReduce(item, inventory, InvokeFuncExtensions.BoolReduceOR)) ||
                (ModEntry.Enabled && item != null && GeneralHelper.IsItemOwned(__result, item) &&
                 SealedPacks.IsRegisteredSealedId(item.identifier) &&
                 SealedPacks.TryGetItemCount(item, out int count) && count > 0);
        }

        private static bool Check(GameItem chip, List<GameItem> tray)
        {
            if (current == null || !chip.IsTag("PROGRESS_ITEM_USE_ADDITIONAL_ITEMS") ||
                !tray.Any(item => item != null && SealedPacks.IsRegisteredSealedId(item.identifier)))
                return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
            current.Chip = null;
            current.Tray = null;
            current.Selection.Clear();

            const string typeCountTag = "REQUIRED_ITEM_TYPE_COUNT_TAG";
            int count = chip.IsTag(typeCountTag) ? chip.GetTagReadonly(typeCountTag).GetInt() : 0;
            if (count <= 0) return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
            var selectedNative = new Dictionary<GameItem, int>();
            var selectedEntries = new Dictionary<SealedPacks.SealedEntry, int>();
            var requirementModes = new Dictionary<string, bool>(StringComparer.Ordinal);
            var packs = new Dictionary<GameItem, MachinePackInput>();
            for (int i = 0; i < count; i++)
            {
                string idTag = "REQUIRED_ITEM_ID_" + i;
                string countTag = "REQUIRED_ITEM_COUNT_" + i;
                if (!chip.IsTag(idTag) || !chip.IsTag(countTag))
                    return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
                string id = chip.GetTagReadonly(idTag).GetString();
                int needed = chip.GetTagReadonly(countTag).GetInt();
                if (string.IsNullOrEmpty(id) || needed <= 0) continue;
                bool uses = nativeUses != null && chip.IsTag("REQUIRED_ITEM_IN_USES_" + i);
                if (requirementModes.TryGetValue(id, out bool priorMode) && priorMode != uses)
                    return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
                requirementModes[id] = uses;

                for (int slot = tray.Count - 1; slot >= 0 && needed > 0; slot--)
                {
                    GameItem item = tray[slot];
                    if (item == null) continue;
                    int available = uses ? nativeUses(item, id) : nativeUnits?.Invoke(item, id) ?? (item.IsID(id) ? 1 : 0);
                    selectedNative.TryGetValue(item, out int already);
                    int take = Math.Min(needed, Math.Max(0, available - already));
                    for (int unit = 0; unit < take; unit++)
                        current.Selection.Add(new Ingredient { Native = item });
                    if (take > 0) selectedNative[item] = already + take;
                    needed -= take;
                    if (needed == 0 || uses || item.IsID(id) || !SealedPacks.IsRegisteredSealedId(item.identifier)) continue;
                    if (!packs.TryGetValue(item, out var pack))
                    {
                        MachinePackInput.TryOpen(item, out pack);
                        packs.Add(item, pack);
                    }
                    if (pack == null) continue;
                    foreach (var entry in pack.Entries)
                    {
                        if (entry.Identifier != id || entry.Descendants != null || entry.UnitCount <= 0 || needed == 0)
                            continue;
                        selectedEntries.TryGetValue(entry, out int used);
                        take = Math.Min(needed, Math.Max(0, entry.Quantity - used));
                        for (int unit = 0; unit < take; unit++)
                            current.Selection.Add(new Ingredient { Pack = pack, Entry = entry });
                        if (take > 0) selectedEntries[entry] = used + take;
                        needed -= take;
                    }
                }
                if (needed > 0) return false;
            }
            if (selectedEntries.Count == 0) return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
            if (Harmony.GetPatchInfo(nativeCapture) is Patches owner && owner.Owners.Any(id => id != PatchId))
                return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
            if (current.Selection.Any(ingredient => ingredient.Native != null && packs.ContainsKey(ingredient.Native)))
                return MachineProgressHelper.HasRequiredAdditionalItems(chip, tray);
            if (ReadsPurity(chip) && !current.Selection.All(ingredient => ingredient.TryGetPurity(out _, out _)))
                return false;
            if ((chip.IsTag("PRINTER_GUN_PART_CHIP_TAG") && nativePartCounts == null) ||
                (UsesAveragePurity(chip) && nativeQualityBonuses == null) ||
                (IsScaledReload(chip) && (nativeReloadUnits == null || nativeDefaultReloadUnits == null))) return false;
            current.Chip = chip;
            current.Tray = tray.ToArray();
            return true;
        }

        private static bool HasPlan(GameItem chip, List<GameItem> tray) =>
            current?.Chip == chip && current.Tray != null && tray.SequenceEqual(current.Tray);

        private static bool SelectIngredients(GameItem __0, List<GameItem> __1, ref List<GameItem> __result)
        {
            if (current == null || !ReferenceEquals(current.Chip, __0) ||
                !ReferenceEquals(current.ActiveTray, __1) || current.ActiveSelection == null) return true;
            __result = current.ActiveSelection;
            return false;
        }

        private static void Capture(GameItem printer, GameItem chip, List<GameItem> tray)
        {
            if (!HasPlan(chip, tray))
            {
                captureQuality(printer, chip, tray);
                return;
            }
            if (!IsScaledReload(chip) && !chip.IsTag("PRINTER_GUN_PART_CHIP_TAG") && !UsesAveragePurity(chip))
            {
                WithNativeSelection(tray, () => captureQuality(printer, chip, tray));
                return;
            }

            string firstPurity = null;
            bool hasFirst = false;
            int bonus = 0;
            int count = 0;
            foreach (Ingredient ingredient in current.Selection)
            {
                if (!ingredient.TryGetPurity(out bool enabled, out string purity) || !enabled) continue;
                if (!hasFirst)
                {
                    firstPurity = purity;
                    hasFirst = true;
                }
                if (UsesAveragePurity(chip) && purity != null && nativeQualityBonuses.TryGetValue(purity, out int value))
                {
                    bonus += value;
                    count++;
                }
            }
            if (chip.IsTag("PRINTER_RELOAD_CHIP_TAG") && nativeDefaultReloadUnits != null)
            {
                int units = IsScaledReload(chip) && hasFirst
                    ? nativeReloadUnits(chip, firstPurity) : nativeDefaultReloadUnits(chip);
                printer.ModifyTag("PRINTER_RELOAD_UNITS_INT", state => state.Enable().SetInt(units));
            }
            if (chip.IsTag("PRINTER_GUN_PART_CHIP_TAG"))
            {
                int parts = firstPurity != null && nativePartCounts.TryGetValue(firstPurity, out int value) ? value : 3;
                printer.ModifyTag("PRINTER_GUN_PART_COUNT_INT", state => state.Enable().SetInt(parts));
            }
            printer.ModifyTag("PRINTER_INGOT_QUALITY_BONUS_INT", state => state.Enable().SetInt(count > 0 ? bonus / count : 0));
        }

        private static bool IsScaledReload(GameItem chip) =>
            chip.IsTag("PRINTER_RELOAD_CHIP_TAG") && chip.IsTag("RELOAD_CHIP_INGOT_SCALED_TAG");

        private static bool UsesAveragePurity(GameItem chip) =>
            chip.IsTag("PRINTER_MELEE_CHIP_TAG") || chip.IsTag("PRINTER_FRAME_CHIP_TAG");

        private static bool ReadsPurity(GameItem chip) =>
            chip.IsTag("PRINTER_GUN_PART_CHIP_TAG") || UsesAveragePurity(chip) || IsScaledReload(chip);

        private static void Consume(GameItem chip, List<GameItem> tray)
        {
            if (!HasPlan(chip, tray))
            {
                MachineProgressHelper.ConsumeRequiredAdditionalItems(chip, tray);
                return;
            }
            WithNativeSelection(tray, () => MachineProgressHelper.ConsumeRequiredAdditionalItems(chip, tray));
            var touched = new HashSet<MachinePackInput>();
            foreach (Ingredient ingredient in current.Selection)
            {
                if (ingredient.Pack == null) continue;
                touched.Add(ingredient.Pack);
                ingredient.Pack.Consume(ingredient.Entry, 1);
            }
            foreach (MachinePackInput pack in touched) pack.Finish();
        }

        private static void WithNativeSelection(List<GameItem> tray, Action perform)
        {
            try
            {
                current.ActiveTray = tray;
                current.ActiveSelection = current.Selection.Where(part => part.Native != null).Select(part => part.Native).ToList();
                perform();
            }
            finally
            {
                current.ActiveTray = null;
                current.ActiveSelection = null;
            }
        }
    }
}
