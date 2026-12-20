using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace ArtisanWorkshop
{
    // Wild's marketplace requests also take the requested item out of sealed packs, after the loose
    // items. The game counts a request against every owned item (EmporiumEntry.GetAllOwnedItems) and
    // on delivery checks and destroys the items one by one, last first. While it does, packed units
    // join the front of that list, only as many as the loose items fall short: bare stand-ins with
    // the item's ID when it counts, items restored from their records when it delivers. A delivered
    // unit then leaves its record.
    // Which packs can hold the item comes from the recipe table, so other packs are passed by
    // without reading their records; only the delivered units are restored.
    internal static class PackMarketRequests
    {
        private const string PatchId = ModEntry.Id + ".pack_market_requests";
        private static Harmony harmony;

        // The request being counted or delivered, and what joins every list of owned items made
        // meanwhile: another mod can make its own before the game does (KeycardStack), and the game
        // uses up the loose items even when its list then falls short. A count works on the first
        // list; a delivery prepares its units before.
        private static StoreRequest current;
        private static bool counting;
        private static List<GameItem> joining;
        // The units restored for a delivery, with the records they came from.
        private static readonly List<(GameItem Item, GameItem Pack, SealedPacks.SealedEntry Entry)> delivery =
            new List<(GameItem, GameItem, SealedPacks.SealedEntry)>();

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(StoreRequest), nameof(StoreRequest.CanFillRequest)),
                    prefix: Hook(nameof(BeginCount)), finalizer: Hook(nameof(End)));
                patches.Patch(AccessTools.Method(typeof(StoreRequest), nameof(StoreRequest.FillRequest)),
                    prefix: Hook(nameof(BeginDelivery)), finalizer: Hook(nameof(EndDelivery)));
                patches.Patch(AccessTools.Method(typeof(EmporiumEntry), nameof(EmporiumEntry.GetAllOwnedItems),
                    new[] { typeof(bool), typeof(bool) }), postfix: Hook(nameof(JoinPackedUnits)));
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
            current = null;
            joining = null;
            delivery.Clear();
        }

        private static HarmonyMethod Hook(string name) =>
            new HarmonyMethod(typeof(PackMarketRequests), name) { priority = Priority.First };

        // Counting: bare stand-ins carry the ID, which is all the game reads before a delivery.
        private static void BeginCount(StoreRequest __instance)
        {
            End();
            if (!ModEntry.Enabled) return;
            current = __instance;
            counting = true;
        }

        private static void End()
        {
            current = null;
            counting = false;
            joining = null;
        }

        // Delivering: the units are restored first. If one cannot be, nothing is delivered, as the
        // game would otherwise take the loose items and leave the request open.
        private static bool BeginDelivery(StoreRequest __instance)
        {
            End();
            delivery.Clear();
            if (!ModEntry.Enabled || EmporiumEntry.Instance == null) return true;
            long started = Stopwatch.GetTimestamp();
            var units = FindUnits(__instance, EmporiumEntry.Instance.GetAllOwnedItems(), out int loose, out int packs);
            if (units == null) return true;
            joining = new List<GameItem>(units.Count);
            foreach (var unit in units)
            {
                GameItem item = SealedPacks.RestoreOrKeep(unit.Entry, isOwned: true);
                if (item != null && !__instance.CanThisItemFillRequest(item))
                {
                    item.Destroy();
                    item = null;
                }
                if (item == null)
                {
                    WorkshopDiagnostics.Record($"request delivery blocked item={__instance.requiredItem} reason=unrestorable");
                    DropDelivery();
                    return false;
                }
                delivery.Add((item, unit.Pack, unit.Entry));
                joining.Add(item);
            }
            current = __instance;
            Log("delivery", __instance, loose, units.Count, packs, started);
            return true;
        }

        // A restored unit the game destroyed was delivered: one unit leaves its record.
        private static void EndDelivery()
        {
            End();
            if (delivery.Count == 0) return;
            var byPack = new Dictionary<GameItem, MachinePackInput>();
            try
            {
                foreach (var unit in delivery)
                {
                    if (!(unit.Item is GameItemElement element) || !element.IsDestroyed())
                    {
                        unit.Item.Destroy();
                        continue;
                    }
                    if (!byPack.TryGetValue(unit.Pack, out var input))
                    {
                        if (!MachinePackInput.TryOpen(unit.Pack, out input))
                        {
                            Debug.LogWarning("[ArtisanWorkshop] Delivered unit left in its pack: " + unit.Entry.Identifier);
                            continue;
                        }
                        byPack.Add(unit.Pack, input);
                    }
                    input.Consume(unit.Entry, 1);
                }
            }
            finally
            {
                foreach (var input in byPack.Values) input.Finish();
                delivery.Clear();
                OverlayHandler.current?.UpdateInventoryStateUI();
            }
        }

        private static void DropDelivery()
        {
            foreach (var unit in delivery) unit.Item.Destroy();
            delivery.Clear();
            joining = null;
        }

        // The game takes the last items first: packed units go in front, so the loose ones go first.
        private static void JoinPackedUnits(ref List<GameItem> __result)
        {
            if (current == null || __result == null) return;
            if (counting)
            {
                counting = false;
                long started = Stopwatch.GetTimestamp();
                var units = FindUnits(current, __result, out int loose, out int packs);
                if (units == null) return;
                joining = new List<GameItem>(units.Count);
                foreach (var unit in units) joining.Add(new PackedUnit(current.requiredItem));
                Log("count", current, loose, units.Count, packs, started);
            }
            if (joining == null) return;
            var joined = new List<GameItem>(joining.Count + __result.Count);
            foreach (GameItem item in joining)
                if (!(item is GameItemElement element) || !element.IsDestroyed()) joined.Add(item);
            joined.AddRange(__result);
            __result = joined;
        }

        // The packed units that make up for the loose items the request lacks, or null when there
        // are enough loose items, or not enough items at all.
        private static List<(GameItem Pack, SealedPacks.SealedEntry Entry)> FindUnits(StoreRequest request,
            List<GameItem> owned, out int loose, out int packs)
        {
            loose = packs = 0;
            string id = request.requiredItem;
            var packIds = PackIdsFor(id);
            // Most requests are for items no pack in the store can hold.
            if (!owned.Exists(item => item?.identifier != null && packIds.Contains(item.identifier))) return null;
            foreach (GameItem item in owned)
                if (request.CanThisItemFillRequest(item)) loose++;
            int missing = request.requiredItemCount - loose;
            if (missing <= 0) return null;

            var units = new List<(GameItem, SealedPacks.SealedEntry)>(missing);
            foreach (GameItem item in owned)
            {
                if (item?.identifier == null || !packIds.Contains(item.identifier) ||
                    !SealedPacks.TryGetPayload(item, out var payload)) continue;
                packs++;
                foreach (var entry in payload.Entries)
                {
                    if (entry.Quantity <= 0 || entry.Identifier != id || !CanDeliver(entry)) continue;
                    for (int unit = 0; unit < entry.Quantity && units.Count < missing; unit++)
                        units.Add((item, entry));
                    if (units.Count == missing) return units;
                }
            }
            return null;
        }

        // What the game asks of a loose item, read from the record: no item behind a lock or a locked
        // container. And the item's mod is loaded, and its record restores.
        private static bool CanDeliver(SealedPacks.SealedEntry entry) =>
            SealedPacks.IsLoaded(entry) && entry.RestoreFailure == null &&
            !entry.HasTag("ITEM_BEHIND_LOCK_TAG") && !entry.HasTag("LOCKED_CONTAINER_TAG");

        // The sealed packs whose recipe takes the item, so the only ones that can hold it. An item no
        // recipe names (another mod's gun part) may lie in any of the packs that take items by their tags.
        private static HashSet<string> PackIdsFor(string id)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            IEnumerable<PackagingRecipe> recipes = PackagingRecipe.InputRecipes(id);
            if (PackagingRecipe.InputRecipes(id).Count == 0) recipes = PackagingRecipe.TagMatchedRecipes();
            foreach (PackagingRecipe recipe in recipes)
                if (recipe.SealedOutputId != null) ids.Add(recipe.SealedOutputId);
            return ids;
        }

        private static void Log(string what, StoreRequest request, int loose, int packed, int packs, long started)
        {
            double ms = (Stopwatch.GetTimestamp() - started) * 1000.0 / Stopwatch.Frequency;
            Debug.Log(FormattableString.Invariant(
                $"[ArtisanWorkshop] Request {what} item={request.requiredItem} need={request.requiredItemCount} loose={loose} packed={packed} packs={packs} ms={ms:F2}"));
        }

        // What the game counts: the ID, and the lock tags it does not have.
        private sealed class PackedUnit : GameItem
        {
            internal PackedUnit(string id) : base(id) { }
            public override void Validate() { }
            public override void Destroy() { }
        }
    }
}
