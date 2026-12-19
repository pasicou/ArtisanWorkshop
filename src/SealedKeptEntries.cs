using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace ArtisanWorkshop
{
    // An item that cannot be made again stays in its pack as its record: its mod is not loaded, or
    // the record no longer restores. Opening, unloading and taking one out pass it by, and the
    // pack's tooltip says why. Machines also pass by an item whose mod is not loaded, and vending
    // does not sell its pack. Nothing of this is saved: once the mod is back, the item comes out
    // as it went in.
    internal static partial class SealedPacks
    {
        internal sealed partial class SealedEntry
        {
            // Why the last try to restore this record failed. Not saved: the next try finds out again.
            [JsonIgnore] internal string RestoreFailure;
        }

        // The record's item, or null when it cannot be made. The record then stays where it is.
        internal static GameItem RestoreOrKeep(SealedEntry entry, bool isOwned)
        {
            try
            {
                GameItem item = InstantiateEntry(entry, isOwned);
                if (item == null && IsLoaded(entry)) entry.RestoreFailure = "no item";
                return item;
            }
            catch (Exception error)
            {
                entry.RestoreFailure = error.Message;
                Debug.LogWarning("[ArtisanWorkshop] Sealed item stays packed: " + entry.Identifier + ": " + error.Message);
                return null;
            }
        }

        // Whether the record's item and the items inside it exist in this game. Decided by the
        // record and the loaded mods alone, so machines and vending answer the same in every session.
        internal static bool IsLoaded(SealedEntry entry)
        {
            if (!DirectoryMaster.Has<GameItem>(entry.Identifier)) return false;
            if (entry.Descendants == null) return true;
            IReadOnlyList<SealedChild> children;
            try
            {
                children = ReadDescendants(entry);
            }
            catch (Exception)
            {
                // A broken record fails when it is restored, and is marked then.
                return true;
            }
            foreach (SealedChild child in children)
                if (!DirectoryMaster.Has<GameItem>(child.Entry.Identifier)) return false;
            return true;
        }

        // Why the record stays in the pack, or null when it comes out.
        private static string WhyKept(SealedEntry entry)
        {
            if (!IsLoaded(entry)) return Loc.Get("tooltip_sealed_kept_missing", "模组未加载", "mod not loaded");
            return entry.RestoreFailure == null ? null : Loc.Get("tooltip_sealed_kept_failed", "还原出错", "restore failed");
        }

        // "Cannot be taken out: name (why) ×count, ..." for the records that stay.
        private static void AddKeptLine(RichTextBuilder builder, SealedPayload payload, bool cjk)
        {
            var labels = new List<string>();
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (SealedEntry entry in payload.Entries)
            {
                if (entry.Quantity <= 0) continue;
                string why = WhyKept(entry);
                if (why == null) continue;
                string name = !string.IsNullOrEmpty(entry.DisplayName) ? entry.DisplayName : entry.Identifier;
                string label = cjk ? $"{name}（{why}）" : $"{name} ({why})";
                if (counts.TryGetValue(label, out int count)) counts[label] = count + entry.Quantity;
                else
                {
                    labels.Add(label);
                    counts.Add(label, entry.Quantity);
                }
            }
            if (labels.Count == 0) return;
            var parts = new List<string>(labels.Count);
            foreach (string label in labels)
                parts.Add(label + (cjk ? "×" : " x") + counts[label]);
            builder.AddLine(Loc.Format("tooltip_sealed_kept", "无法取出：{0}", "Cannot be taken out: {0}",
                string.Join(cjk ? "，" : ", ", parts)), color: RenderHandler.ColorPalette.LightRed);
        }
    }
}
