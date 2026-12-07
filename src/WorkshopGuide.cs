using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ArtisanWorkshop
{
    internal static class WorkshopGuide
    {
        internal const string Id = "artisan_workshop_guide";
        internal const string BookId = "workshop_guide";
        private const string LegacyGuideGrantedKey = "workshop_guide_legacy_granted";
        private const string PreviousAction = "guide_flip_left";
        private const string NextAction = "guide_flip_right";

        private static bool registered;
        private static string requestedLanguage;
        private static int requestedRevision;
        private static string appliedLanguage;
        private static bool warned;
        private static readonly Dictionary<string, PaperBookData> Editions =
            new Dictionary<string, PaperBookData>(StringComparer.Ordinal);

        internal static GameItem Create()
        {
            if (!DirectoryMaster.Has<GameItem>(Id)) return null;
            return ModHelper.SpawnPaperItem(ModEntry.Id, BookId);
        }

        internal static void Register()
        {
            if (registered) return;
            registered = true;
            ModHelper.OnPaperOpened(ModEntry.Id, BookId, Bind);
        }

        internal static void Unregister()
        {
            if (!registered) return;
            registered = false;
            requestedLanguage = null;
            appliedLanguage = null;
            warned = false;
            Editions.Clear();
            ModHelper.RemovePaperBooks(ModEntry.Id);
        }

        internal static void RefreshLocalization()
        {
            if (!ModEntry.Enabled) return;
            string code = TryGetLocaleCode();
            if (string.IsNullOrEmpty(code) || (requestedLanguage == code && requestedRevision == Loc.Revision)) return;
            try
            {
                Apply(code);
                requestedLanguage = code;
                requestedRevision = Loc.Revision;
            }
            catch (Exception error)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning("[ArtisanWorkshop] guide localization: " +
                    error.GetType().Name + ": " + error.Message);
            }
        }

        internal static void RefreshOwnedAfterLoad()
        {
            RefreshLocalization();
            if (appliedLanguage == null) return;
            try { RefreshOwned(); }
            catch (Exception error)
            {
                if (warned) return;
                warned = true;
                Debug.LogWarning("[ArtisanWorkshop] guide name refresh: " +
                    error.GetType().Name + ": " + error.Message);
            }
        }

        private static string TryGetLocaleCode() =>
            Loc.TryGetReadyLocaleCode(out string code) ? code : null;

        private static string BundledLocale(string code) => Loc.BundledLocale(code);

        private static void Apply(string code)
        {
            string lower = string.IsNullOrEmpty(code) ? "en-us" : code.ToLowerInvariant();
            string[] candidates = { lower, BundledLocale(lower), "en-us", "zh-cn" };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string locale in candidates)
            {
                if (string.IsNullOrEmpty(locale) || !seen.Add(locale)) continue;
                PaperBookData edition = LoadEdition(locale);
                if (edition == null) continue;
                PaperBookData book = edition.Clone();
                Localize(book);

                string previous = appliedLanguage;
                appliedLanguage = locale;
                try
                {
                    PaperBookRegistry.Register(ModEntry.Id, book);
                }
                catch
                {
                    appliedLanguage = previous;
                    throw;
                }
                RefreshOwned();
                return;
            }
        }

        private static PaperBookData LoadEdition(string locale)
        {
            string path = "lang/" + locale + "/" + BookId + ".json";
            if (Editions.TryGetValue(path, out PaperBookData cached)) return cached;
            string json = ModHelper.ReadModDataFileText(ModEntry.Id, path);
            if (string.IsNullOrEmpty(json))
                json = ModHelper.ReadModFileText(ModEntry.Id, path);
            if (string.IsNullOrEmpty(json)) return null;
            PaperBookData data = PaperJson.ParseBook(json, path);
            if (data == null || data.id != BookId) return null;
            Editions[path] = data;
            return data;
        }

        private static void Localize(PaperBookData book)
        {
            if (book.Extra != null && book.Extra.TryGetValue("titleLoc", out JToken titleLoc))
                book.title = Loc.Get((string)titleLoc, book.title, book.title);
            if (book.item != null)
            {
                ResolveGuideField(ref book.item.nameLoc, ref book.item.name);
                ResolveGuideField(ref book.item.descriptionLoc, ref book.item.description);
            }
            foreach (PaperElementData element in book.AllElements())
            {
                if (ResolveGuideField(ref element.loc, ref element.text))
                    element.translations = null;
            }
        }

        private static bool ResolveGuideField(ref string key, ref string text)
        {
            if (key == null || !key.StartsWith("guide.", StringComparison.Ordinal)) return false;
            // Store the resolved text so PaperUI can display personal overrides.
            text = Loc.Get(key, text, text);
            key = null;
            return true;
        }

        internal static void MarkLegacyGuideGranted()
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding) return;
            ModHelper.SetModDataInt(ModEntry.Id, LegacyGuideGrantedKey, 1);
        }

        internal static void GrantLegacyGuideOnce()
        {
            if (!ModEntry.Enabled || SaveManager.IsDecoding || !PlayerStore.HasInstance ||
                EmporiumEntry.Instance == null) return;
            if (ModHelper.GetModDataInt(ModEntry.Id, LegacyGuideGrantedKey, 0) != 0) return;

            List<GameItem> items = CollectPlayerItems();
            foreach (GameItem item in items)
            {
                if (item != null && item.identifier == Id)
                {
                    ModHelper.SetModDataInt(ModEntry.Id, LegacyGuideGrantedKey, 1);
                    return;
                }
            }

            foreach (GameItem item in items)
            {
                if (item == null || item.identifier != PackagingMachine.Id ||
                    !GeneralHelper.IsItemEffectivelyOwned(item) ||
                    !PackagingMachine.TryGetManualSlot(item, out GameSlotInventory slot) ||
                    slot.childItem != null) continue;

                GameItem guide = Create();
                if (guide == null) return;
                if (PackagingMachine.TryMoveWholeItem(slot, guide))
                    ModHelper.SetModDataInt(ModEntry.Id, LegacyGuideGrantedKey, 1);
                else
                    guide.Destroy();
                return;
            }
        }

        private static List<GameItem> CollectPlayerItems()
        {
            List<GameItem> items = EmporiumEntry.Instance.GetAllItems();
            if (EmporiumEntry.Instance.hirelingInv != null)
                items.AddRange(GraphUtils.FindAllChildrenType<GameItem>(EmporiumEntry.Instance.hirelingInv));
            return items;
        }

        private static void RefreshOwned()
        {
            if (EmporiumEntry.Instance == null) return;
            PaperBookRegistry.Entry entry = PaperBookRegistry.Resolve(PaperBookRegistry.FullId(ModEntry.Id, BookId));
            PaperItemData defaults = entry?.data?.item;
            if (defaults == null) return;

            foreach (GameItem item in CollectPlayerItems())
            {
                if (item == null || item.identifier != Id) continue;
                if (!string.IsNullOrEmpty(defaults.name)) item.name = defaults.name;
                if (!string.IsNullOrEmpty(defaults.description)) item.shortDescription = defaults.description;
            }
        }

        private static void Bind(PaperUI ui)
        {
            PaperBookData data = ui.Data;
            if (data == null) return;
            var navigation = new GuideNavigation(data);
            foreach (var target in navigation.Targets)
                ui.OnAction(target.Key, () => ui.FlipTo(target.Value));
            ui.OnAction(PreviousAction, () => FlipWithinChapter(ui, navigation, -1));
            ui.OnAction(NextAction, () => FlipWithinChapter(ui, navigation, 1));
            ui.OnPageShown((book, page) =>
            {
                if (book.Data == data) RefreshPage(book, navigation, page);
            });
            RotateTabHint(ui);
            UseNativePageNumberStyle(ui);
        }

        private static void FlipWithinChapter(PaperUI ui, GuideNavigation navigation, int direction)
        {
            int target = navigation.Adjacent(ui.CurrentPage, direction);
            if (target >= 0) ui.FlipTo(target);
        }

        private static void RotateTabHint(PaperUI ui)
        {
            PaperElementData hint = ui.Data.chrome.Find(element => element.id == "chapter_tab_hint");
            if (hint == null || hint.Extra == null) return;
            var binding = ui.GetBinding(hint);
            if (binding == null || binding.rect == null) return;
            if (hint.Extra.TryGetValue("guideRotation", out JToken angle))
                binding.rect.localRotation = Quaternion.Euler(0f, 0f, (float)angle);
        }

        private static void UseNativePageNumberStyle(PaperUI ui)
        {
            var manager = MultiPageUIManager.Instance;
            if (manager == null || manager.pageNumberText == null) return;
            var original = manager.pageNumberText;
            PaperElementData indicator = ui.Data.chrome.Find(element => element.id == "page_indicator");
            if (indicator == null) return;
            var binding = ui.GetBinding(indicator);
            if (binding == null || binding.text == null) return;

            var localizer = binding.go.GetComponent<TMPLocalizer>();
            if (localizer != null) localizer.enabled = false;
            var text = binding.text;
            text.font = original.font;
            text.fontStyle = original.fontStyle;
            text.fontWeight = original.fontWeight;
            text.alignment = original.alignment;
            text.color = original.color;
            text.fontSize = original.fontSizeMax / 2f;
            text.fontSizeMin = original.fontSizeMin / 2f;
            text.fontSizeMax = original.fontSizeMax / 2f;
            text.enableAutoSizing = original.enableAutoSizing;
        }

        private static void RefreshPage(PaperUI ui, GuideNavigation navigation, int page)
        {
            int number = navigation.NumberAt(page);
            ui.SetText("page_indicator", number == 0 ? "" :
                LocHelper.GetLocalizedUI("ui_page_indicator", number, navigation.CountAt(page)));
            ui.SetVisible("flip_left", navigation.Adjacent(page, -1) >= 0);
            ui.SetVisible("flip_right", navigation.Adjacent(page, 1) >= 0);
        }

        private sealed class GuideNavigation
        {
            internal readonly Dictionary<string, int> Targets = new Dictionary<string, int>();
            private readonly int[] firstPages;
            private readonly int[] lastPages;
            private readonly bool[] unnumbered;

            internal GuideNavigation(PaperBookData book)
            {
                var pages = book.pages;
                firstPages = new int[pages.Count];
                lastPages = new int[pages.Count];
                unnumbered = new bool[pages.Count];

                int first = 0;
                while (first < pages.Count)
                {
                    PaperPageData opening = pages[first];
                    string chapter = Field(opening, "guideChapter") ?? opening.template;
                    int end = first + 1;
                    while (end < pages.Count && chapter == (Field(pages[end], "guideChapter") ?? pages[end].template))
                        end++;

                    if (!string.IsNullOrEmpty(chapter))
                        AddTarget("chapter_" + chapter, first);
                    bool front = Field(opening, "guideRole") == "front" || opening.template == "preface";
                    for (int page = first; page < end; page++)
                    {
                        firstPages[page] = first;
                        lastPages[page] = end - 1;
                        unnumbered[page] = front;
                        if (Field(pages[page], "guideRole") == "subsection")
                            AddTarget("section_" + pages[page].template, page);
                    }
                    first = end;
                }
            }

            private void AddTarget(string action, int page)
            {
                if (!Targets.ContainsKey(action)) Targets.Add(action, page);
            }

            private static string Field(PaperPageData page, string name)
            {
                return page.Extra != null && page.Extra.TryGetValue(name, out JToken value)
                    ? value.ToString() : null;
            }

            internal int NumberAt(int page) => unnumbered[page] ? 0 : page - firstPages[page] + 1;

            internal int CountAt(int page) => lastPages[page] - firstPages[page] + 1;

            internal int Adjacent(int page, int direction)
            {
                int target = page + direction;
                return target >= firstPages[page] && target <= lastPages[page] ? target : -1;
            }
        }
    }
}
