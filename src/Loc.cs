using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace ArtisanWorkshop
{
    public static class Loc
    {
        [Serializable]
        private sealed class LangPair
        {
            public string key = "";
            public string text = "";
        }

        [Serializable]
        private sealed class LangFile
        {
            public int schema = 1;
            public string locale = "";
            public LangPair[] strings = null;
        }

        private static readonly string[] Groups = { "ui.json", "items.json", "packs.json", "settings.json", "guide.json" };
        private static readonly Dictionary<string, Dictionary<string, string>> Registered =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        private static LoadedMod nativeMod;
        private static Dictionary<string, string> personal;
        private static string loadedLocale;
        private static bool canProbe;
        private static bool subscribed;
        private static Coroutine readyRoutine;

        public static int Revision { get; private set; }

        internal static bool TryGetReadyLocaleCode(out string code)
        {
            code = null;
            if (!canProbe) return false;
            try
            {
                if (!LocalizationSettings.HasSettings) return false;
                var initOp = LocalizationSettings.InitializationOperation;
                if (!initOp.IsValid() || !initOp.IsDone || initOp.Status != AsyncOperationStatus.Succeeded)
                    return false;
                var localeOp = LocalizationSettings.SelectedLocaleAsync;
                if (!localeOp.IsValid() || !localeOp.IsDone || localeOp.Status != AsyncOperationStatus.Succeeded)
                    return false;
                Locale locale = localeOp.Result;
                if (locale == null) return false;
                string raw = locale.Identifier.Code;
                if (string.IsNullOrEmpty(raw)) return false;
                code = raw.ToLowerInvariant();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string LocaleCode =>
            TryGetReadyLocaleCode(out string code) ? code : (loadedLocale ?? "en-us");

        public static bool IsChinese => LocaleCode.StartsWith("zh", StringComparison.Ordinal);

        public static bool IsCjk
        {
            get
            {
                string code = LocaleCode;
                return code.StartsWith("zh", StringComparison.Ordinal) ||
                    code.StartsWith("ja", StringComparison.Ordinal) ||
                    code.StartsWith("ko", StringComparison.Ordinal);
            }
        }

        internal static string BundledLocale(string code)
        {
            if (string.IsNullOrEmpty(code)) return "en-us";
            string lower = code.ToLowerInvariant();
            if (lower == "pt-br" || lower == "pt_br") return "ptbr";
            string language = lower.Split('-')[0];
            switch (language)
            {
                case "zh": return "zh-cn";
                case "en": return "en-us";
                case "fr": return "fr";
                case "de": return "de";
                case "ja": return "ja";
                case "pl": return "pl";
                case "ru": return "ru";
                case "es": return "es";
                default: return lower;
            }
        }

        internal static void Initialize()
        {
            canProbe = false;
            subscribed = false;
            readyRoutine = null;
        }

        internal static void StartReadyWatcher()
        {
            if (!ModEntry.Enabled || subscribed || readyRoutine != null) return;
            readyRoutine = ModHelper.StartCoroutine(ModEntry.Id, WaitUntilReady());
        }

        internal static void EnsureReady()
        {
            if (!ModEntry.Enabled) return;
            canProbe = true;
            TryCompleteSetup();
        }

        private static IEnumerator WaitUntilReady()
        {
            // Yield past ModLoader.Awake so Addressables/LocalizationSettings finish booting normally.
            yield return null;
            canProbe = true;
            while (ModEntry.Enabled)
            {
                if (TryCompleteSetup())
                {
                    readyRoutine = null;
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.1f);
            }
            readyRoutine = null;
        }

        private static bool TryCompleteSetup()
        {
            if (!ModEntry.Enabled || !canProbe) return false;
            if (!TryGetReadyLocaleCode(out string code)) return false;
            if (!subscribed)
            {
                try
                {
                    LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
                    subscribed = true;
                }
                catch (Exception error)
                {
                    Debug.LogWarning("[ArtisanWorkshop] locale subscribe failed: " + error.Message);
                    return false;
                }
            }
            Reload(code);
            WorkshopGuide.RefreshLocalization();
            return true;
        }

        internal static void Shutdown()
        {
            canProbe = false;
            if (readyRoutine != null)
            {
                var routine = readyRoutine;
                readyRoutine = null;
                WorkshopDiagnostics.Cleanup("localization watcher", () => ModHelper.StopCoroutine(ModEntry.Id, routine));
            }
            if (subscribed)
            {
                subscribed = false;
                WorkshopDiagnostics.Cleanup("locale change subscription",
                    () => LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged);
            }
            nativeMod = null;
            personal = null;
            loadedLocale = null;
        }

        private static void OnLocaleChanged(Locale locale)
        {
            if (!ModEntry.Enabled) return;
            WorkshopDiagnostics.Run("Locale table refresh failed", () =>
            {
                string raw = locale == null ? null : locale.Identifier.Code;
                string code = string.IsNullOrEmpty(raw) ? null : raw.ToLowerInvariant();
                Reload(code);
            });
            WorkshopDiagnostics.Run("Pure grade locale refresh failed", PureGrade.RefreshLocale);
            WorkshopDiagnostics.Run("Slag recipe locale refresh failed", SlagRecipe.RefreshLocale);
            WorkshopDiagnostics.Run("Contraceptive recipe locale refresh failed", ContraceptiveRecipe.RefreshLocale);
            WorkshopDiagnostics.Run("Workshop guide locale refresh failed", WorkshopGuide.RefreshLocalization);
        }

        internal static void Reload(string explicitCode = null)
        {
            if (string.IsNullOrEmpty(ModHelper.GetModFolder(ModEntry.Id))) return;
            string code = explicitCode;
            if (string.IsNullOrEmpty(code) && !TryGetReadyLocaleCode(out code)) return;

            string fallback = BundledLocale(code);
            var nextPersonal = new Dictionary<string, string>(StringComparer.Ordinal);

            ReadPersonalLocale(nextPersonal, fallback);
            if (!string.Equals(code, fallback, StringComparison.Ordinal))
            {
                ReadPersonalLocale(nextPersonal, code);
            }

            personal = nextPersonal;
            loadedLocale = code;
            Revision++;
        }

        private static void ReadPersonalLocale(Dictionary<string, string> map, string code)
        {
            ReadPersonalTranslations(map, "lang/" + code + ".json");
            ReadPersonalTranslations(map, "lang/" + code + "/strings.json");
            foreach (string file in Groups)
                ReadPersonalTranslations(map, "lang/" + code + "/" + file);
        }

        private static void ReadPersonalTranslations(Dictionary<string, string> map, string path)
        {
            try
            {
                string raw = ModHelper.ReadModDataFileText(ModEntry.Id, path);
                if (string.IsNullOrEmpty(raw)) return;
                LangFile file = JsonConvert.DeserializeObject<LangFile>(raw);
                if (file?.strings == null) return;
                foreach (LangPair pair in file.strings)
                {
                    if (pair != null && !string.IsNullOrEmpty(pair.key) && !string.IsNullOrEmpty(pair.text))
                        map[pair.key] = pair.text;
                }
            }
            catch (Exception error)
            {
                Debug.LogWarning("[ArtisanWorkshop] lang load failed (" + path + "): " + error.Message);
            }
        }

        public static void RegisterLocale(string code, IDictionary<string, string> strings)
        {
            if (string.IsNullOrEmpty(code) || strings == null) return;
            Registered[code] = new Dictionary<string, string>(strings, StringComparer.Ordinal);
            Revision++;
        }

        private static bool TryNativeEntry(string code, string key, out string text)
        {
            text = null;
            return nativeMod?.Localization != null &&
                nativeMod.Localization.TryGetValue(code, out var table) && table != null &&
                table.TryGetValue(key, out text) && !string.IsNullOrEmpty(text);
        }

        private static bool TryResolveNative(string code, string bundledCode, string key, out string text)
        {
            text = null;
            if (nativeMod == null)
                nativeMod = ModLoader.Mods.Find(mod => mod.Manifest.ID == ModEntry.Id);

            if (TryNativeEntry(code, key, out text))
            {
                text = ModHelper.GetLocalized(ModEntry.Id, key);
                return true;
            }

            // The native API has no explicit locale parameter and otherwise goes straight to English.
            if (bundledCode != code && TryNativeEntry(bundledCode, key, out text))
                return true;

            return TryNativeEntry("en", key, out text);
        }

        private static bool TryResolve(string key, out string text)
        {
            bool ready = TryGetReadyLocaleCode(out string code);
            if (ready && (personal == null || loadedLocale != code))
                Reload(code);
            if (personal != null && personal.TryGetValue(key, out text) && !string.IsNullOrEmpty(text))
                return true;

            code = code ?? loadedLocale ?? "en-us";
            if (Registered.TryGetValue(code, out var reg) && reg.TryGetValue(key, out text) && !string.IsNullOrEmpty(text))
                return true;
            string bundledCode = BundledLocale(code);
            if (!string.Equals(code, bundledCode, StringComparison.Ordinal) &&
                Registered.TryGetValue(bundledCode, out reg) && reg.TryGetValue(key, out text) && !string.IsNullOrEmpty(text))
                return true;

            text = null;
            return ready && TryResolveNative(code, bundledCode, key, out text);
        }

        internal static string Get(string key, string fallbackZh, string fallbackEn)
        {
            if (!string.IsNullOrEmpty(key) && TryResolve(key, out string text))
                return text;
            return IsChinese ? fallbackZh : fallbackEn;
        }

        internal static string Format(string key, string fallbackZh, string fallbackEn, params object[] args)
        {
            string template = Get(key, fallbackZh, fallbackEn);
            if (args == null || args.Length == 0) return template;
            try
            {
                return string.Format(template, args);
            }
            catch
            {
                return string.Format(IsChinese ? fallbackZh : fallbackEn, args);
            }
        }

        internal static string PackName(string outputId, string fallbackZh, string fallbackEn)
        {
            if (!string.IsNullOrEmpty(outputId) && TryResolve("pack." + outputId, out string text))
                return text;
            return IsChinese ? fallbackZh : ("Pack of " + fallbackEn);
        }
    }
}
