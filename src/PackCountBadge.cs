using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class PackCountBadge
    {
        private const string PatchId = ModEntry.Id + ".pack_count_badge";
        private const int BadgePriority = 120;
        private const int Pad = 1;
        private const int DigitWidth = 3;
        private const int DigitHeight = 5;
        private const int DigitGap = 1;

        private static readonly Color32 Transparent = new Color32(0, 0, 0, 0);
        private static readonly Color32 BorderColor = new Color32(45, 36, 28, 245);
        private static readonly Color32 PlateColor = new Color32(240, 229, 204, 240);
        private enum FillState { Partial, Ready, Full }
        private static readonly Color32 ReadyColor = new Color32(255, 174, 34, 240);
        private static readonly Color32 FullColor = new Color32(57, 231, 160, 240);
        private static readonly Color32 InkColor = new Color32(34, 26, 20, 255);
        private static readonly Color32 EmptyInkColor = new Color32(133, 55, 55, 255);

        private static readonly byte[][] Glyphs =
        {
            new byte[] { 7, 5, 5, 5, 7 }, // 0
            new byte[] { 2, 6, 2, 2, 7 }, // 1
            new byte[] { 7, 1, 7, 4, 7 }, // 2
            new byte[] { 7, 1, 7, 1, 7 }, // 3
            new byte[] { 5, 5, 7, 1, 1 }, // 4
            new byte[] { 7, 4, 7, 1, 7 }, // 5
            new byte[] { 7, 4, 7, 5, 7 }, // 6
            new byte[] { 7, 1, 1, 2, 2 }, // 7
            new byte[] { 7, 5, 7, 5, 7 }, // 8
            new byte[] { 7, 5, 7, 1, 7 }, // 9
            new byte[] { 0, 2, 7, 2, 0 }  // +
        };

        private sealed class WrappedHook
        {
            internal Func<GameItem, List<ItemSpriteModifier>> Previous;
            internal Func<GameItem, List<ItemSpriteModifier>> Combined;
        }

        private static readonly Dictionary<(int Count, FillState State), Sprite> BadgeCache = new Dictionary<(int Count, FillState State), Sprite>();
        private static readonly ConditionalWeakTable<GameItem, WrappedHook> AttachedHooks =
            new ConditionalWeakTable<GameItem, WrappedHook>();
        private static Harmony harmony;

        [ThreadStatic] private static int currentOrientation;
        [ThreadStatic] private static bool currentFlipped;

        internal static void Install()
        {
            if (harmony != null) return;
            var patches = new Harmony(PatchId);
            try
            {
                patches.Patch(AccessTools.Method(typeof(GameItemElement), nameof(GameItemElement.HandleInnateModSprite)),
                    prefix: new HarmonyMethod(typeof(PackCountBadge), nameof(PrepareBadgeHook)));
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
            // Redrawing the packs without their badges serves no one while the game closes.
            if (!ModEntry.Quitting) RefreshAllStorePacks();
            ClearCache();
        }

        internal static void OnToggleChanged(bool _) => RefreshAllStorePacks();

        internal static void RefreshAllStorePacks()
        {
            if (!PlayerStore.HasInstance || EmporiumEntry.Instance == null) return;
            foreach (GameItem item in PlayerStore.Instance.FindAllItem(isOwn: false))
            {
                if (item != null && TryGetPackCounts(item, out _, out _))
                    item.Validate();
            }
        }

        internal static bool TryGetPackCounts(GameItem item, out int count, out int capacity)
        {
            count = 0;
            capacity = 0;
            if (item == null || item.isDebugMenu) return false;

            if (!PackContentsView.TryCount(item, out count)) return false;
            var recipe = PackagingRecipe.FindByOutputId(item.identifier);
            capacity = recipe != null && !recipe.UsesGridPacking ? recipe.Count : 0;
            return true;
        }

        internal static void AddTooltip(RichTextBuilder builder, GameItem item)
        {
            if (!ModEntry.Enabled || builder == null || item == null) return;
            // A sealed pack's own line names its items with their count and the capacity.
            if (SealedPacks.IsSealedPack(item)) return;

            if (TryGetPackCounts(item, out int count, out int capacity))
            {
                string line = capacity > 0
                    ? Loc.Format("tooltip_pack_count_of", "【打包件数】剩余 {0} / {1} 件",
                        "[Pack Count] {0} / {1} left", count, capacity)
                    : Loc.Format("tooltip_pack_count", "【打包件数】剩余 {0} 件",
                        "[Pack Count] {0} left", count);
                builder.AddLine(line, color: RenderHandler.ColorPalette.LightCyan);
                return;
            }

            if (PackagingRecipe.TryFindForItem(item, out var recipe))
            {
                bool irreversible = recipe.ConsumesInputs && !recipe.UsesGridPacking && recipe.Count > 0;
                string line = irreversible
                    ? Loc.Format("tooltip_packable_irreversible", "【不可逆打包】：{0} 件/包",
                        "[Irreversible Pack] Batch size: {0} / pack", recipe.Count)
                    : !recipe.UsesGridPacking && recipe.Count > 0
                        ? Loc.Format("tooltip_packable_count", "【可打包】：{0} 件/包",
                            "[Packable] Batch size: {0} / pack", recipe.Count)
                        : Loc.Format("tooltip_packable_grid", "【可打包】网格打包（{0}×{1}）",
                            "[Packable] Grid pack ({0}x{1})", recipe.Width, recipe.Height);
                builder.AddLine(line,
                    color: irreversible ? RenderHandler.ColorPalette.LightOrange : RenderHandler.ColorPalette.LightGreen);
            }
        }

        private static void PrepareBadgeHook(GameItemElement __instance)
        {
            if (__instance == null || __instance.rotator == null) return;
            GameItem item = __instance;
            if (!TryGetPackCounts(item, out _, out _)) return;

            RectTransform rotator = __instance.rotator.rectTransform;
            currentOrientation = Mathf.RoundToInt(Mathf.Repeat(rotator.localEulerAngles.z, 360f) / 90f) % 4;
            currentFlipped = rotator.localScale.x < 0f;

            if (!AttachedHooks.TryGetValue(item, out var hook))
            {
                var previous = item.getItemSpriteModifierForItemFunc;
                hook = new WrappedHook { Previous = previous };
                hook.Combined = target => BuildModifiers(target, hook.Previous);
                AttachedHooks.Add(item, hook);
                item.getItemSpriteModifierForItemFunc = hook.Combined;
            }
            else if (item.getItemSpriteModifierForItemFunc != hook.Combined)
            {
                hook.Previous = item.getItemSpriteModifierForItemFunc;
                item.getItemSpriteModifierForItemFunc = hook.Combined;
            }
        }

        private static List<ItemSpriteModifier> BuildModifiers(GameItem item, Func<GameItem, List<ItemSpriteModifier>> previous)
        {
            List<ItemSpriteModifier> result = null;
            if (previous != null)
            {
                var existing = previous(item);
                if (existing != null && existing.Count > 0)
                    result = new List<ItemSpriteModifier>(existing);
            }

            if (!ModEntry.Enabled || !Options.ShowPackCountBadge || !TryGetPackCounts(item, out int count, out _))
                return result ?? new List<ItemSpriteModifier>();

            Sprite badge = GetBadgeSprite(count, GetFillState(item));
            if (badge == null)
                return result ?? new List<ItemSpriteModifier>();

            int grid = UISettings.current != null ? UISettings.current.gridSize : 16;
            int widthPx = Math.Max(grid, item.shape != null ? item.shape.width * grid : grid);
            int heightPx = Math.Max(grid, item.shape != null ? item.shape.height * grid : grid);
            int bw = badge.texture.width;
            int bh = badge.texture.height;

            int deg = currentOrientation;
            bool flipped = currentFlipped;
            int badgeOrientation = flipped ? deg : (4 - deg) % 4;

            int u;
            int v;
            if (!flipped)
            {
                switch (deg)
                {
                    case 0: u = widthPx - bw - Pad; v = heightPx - bh - Pad; break;
                    case 1: u = Pad; v = heightPx - bw - Pad; break;
                    case 2: u = Pad; v = Pad; break;
                    default: u = widthPx - bh - Pad; v = Pad; break;
                }
            }
            else
            {
                switch (deg)
                {
                    case 0: u = Pad; v = heightPx - bh - Pad; break;
                    case 1: u = widthPx - bh - Pad; v = heightPx - bw - Pad; break;
                    case 2: u = widthPx - bw - Pad; v = Pad; break;
                    default: u = Pad; v = Pad; break;
                }
            }

            u = Math.Max(0, u);
            v = Math.Max(0, v);

            if (result == null) result = new List<ItemSpriteModifier>(1);
            result.Add(new ItemSpriteModifier(badge, new Vector2(u, -v), badgeOrientation, flipped,
                BadgePriority, false, Color.white));
            return result;
        }

        private static FillState GetFillState(GameItem item)
        {
            var fill = PackagingApi.GetFill(item);
            if (!fill.HasValue || fill.Value.Capacity <= 0) return FillState.Partial;
            switch (PackagingRecipe.FindByOutputId(item.identifier).FillAt(fill.Value.Used, fill.Value.Capacity))
            {
                case PackFill.Full: return FillState.Full;
                case PackFill.Ready: return FillState.Ready;
                default: return FillState.Partial;
            }
        }

        private static Sprite GetBadgeSprite(int rawCount, FillState state)
        {
            int key = rawCount < 0 ? 0 : rawCount > 99 ? 100 : rawCount;
            if (BadgeCache.TryGetValue((key, state), out Sprite cached) && cached != null)
                return cached;

            int[] glyphIndices = key > 99
                ? new[] { 9, 9, 10 }
                : key >= 10
                    ? new[] { key / 10, key % 10 }
                    : new[] { key };

            int sidePad = glyphIndices.Length == 1 ? 2 : 1;
            int textWidth = glyphIndices.Length * DigitWidth + (glyphIndices.Length - 1) * DigitGap;
            int width = 1 + sidePad + textWidth + sidePad + 1;
            int height = 1 + 1 + DigitHeight + 1 + 1;

            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "aw_pack_badge_" + key + "_" + state
            };

            Color32 plate = state == FillState.Full ? FullColor : state == FillState.Ready ? ReadyColor : PlateColor;
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                int py = height - 1 - y;
                int dy = Math.Min(y, height - 1 - y);
                for (int x = 0; x < width; x++)
                {
                    int dx = Math.Min(x, width - 1 - x);
                    if (dx + dy <= 1)
                    {
                        pixels[py * width + x] = Transparent;
                        continue;
                    }
                    bool border = dx == 0 || dy == 0 || (dx == 1 && dy == 1);
                    pixels[py * width + x] = border ? BorderColor : plate;
                }
            }

            Color32 ink = key == 0 ? EmptyInkColor : InkColor;
            int startX = 1 + sidePad;
            const int startY = 2;
            for (int i = 0; i < glyphIndices.Length; i++)
            {
                byte[] rows = Glyphs[glyphIndices[i]];
                int gx = startX + i * (DigitWidth + DigitGap);
                for (int ry = 0; ry < DigitHeight; ry++)
                {
                    byte mask = rows[ry];
                    int py = height - 1 - (startY + ry);
                    for (int rx = 0; rx < DigitWidth; rx++)
                    {
                        if ((mask & (1 << (DigitWidth - 1 - rx))) != 0)
                            pixels[py * width + (gx + rx)] = ink;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);

            var sprite = Sprite.Create(tex, new Rect(0f, 0f, width, height),
                new Vector2(0f, 1f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = tex.name;
            BadgeCache[(key, state)] = sprite;
            return sprite;
        }

        private static void ClearCache()
        {
            foreach (var pair in BadgeCache)
            {
                Sprite sprite = pair.Value;
                if (sprite == null) continue;
                Texture2D tex = sprite.texture;
                UnityEngine.Object.Destroy(sprite);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
            BadgeCache.Clear();
        }
    }
}
