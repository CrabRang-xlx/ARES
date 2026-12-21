#nullable disable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace EpochOfWar.Core
{
    public enum GameLanguage
    {
        Zh = 0,
        En = 1
    }

    [Serializable]
    public sealed class LocalizationEntry
    {
        public string key;
        public string zh;
        public string en;
        public string trialZh;
        public string trialEn;
    }

    [Serializable]
    public sealed class LocalizationTable
    {
        public LocalizationEntry[] entries;
    }

    /// <summary>
    /// Lightweight bilingual (Chinese / English) localization service backed by
    /// Assets/Resources/Data/localization.json with PlayerPrefs persistence and live switch notification.
    /// </summary>
    public static class LocalizationService
    {
        private const string PrefKey = "EpochOfWar.Language";
        private const string ResourcePath = "Data/localization";

        private static readonly Dictionary<string, LocalizationEntry> Table =
            new Dictionary<string, LocalizationEntry>(StringComparer.Ordinal);
        private static bool loaded;
        private static bool initializedLang;
        private static GameLanguage currentLanguage = GameLanguage.Zh;

        public static event Action<GameLanguage> OnLanguageChanged;

        public static GameLanguage CurrentLanguage
        {
            get
            {
                EnsureLanguageLoaded();
                return currentLanguage;
            }
        }

        public static bool IsEnglish => CurrentLanguage == GameLanguage.En;
        public static int EntryCount
        {
            get
            {
                EnsureLoaded();
                return Table.Count;
            }
        }

        public static void SetLanguage(GameLanguage language, bool persist = true)
        {
            EnsureLanguageLoaded();
            if (currentLanguage == language && initializedLang)
                return;

            currentLanguage = language;
            if (persist)
            {
                PlayerPrefs.SetInt(PrefKey, (int)language);
                PlayerPrefs.Save();
            }

            OnLanguageChanged?.Invoke(currentLanguage);
        }

        public static GameLanguage ToggleLanguage(bool persist = true)
        {
            GameLanguage next = CurrentLanguage == GameLanguage.Zh ? GameLanguage.En : GameLanguage.Zh;
            SetLanguage(next, persist);
            return next;
        }

        public static string Get(string key, string fallback = "")
        {
            if (string.IsNullOrEmpty(key))
                return fallback ?? string.Empty;

            EnsureLoaded();
            EnsureLanguageLoaded();
            if (GameDataLoader.BalancePreview && key.EndsWith(".choice.pray_forge", StringComparison.Ordinal))
            {
                int gold = key.Contains("chapel") ? 110 : 90;
                return IsEnglish ? $"Free upgrade at +0 to +2, otherwise {gold} gold" :
                    $"武器 +0 至 +2 免费升一级，+3 及以上获得 {gold} 金";
            }
            if (!Table.TryGetValue(key, out LocalizationEntry entry) || entry == null)
                return string.IsNullOrEmpty(fallback) ? key : fallback;

            if (GameDataLoader.BalancePreview)
            {
                string trial = currentLanguage == GameLanguage.En ? entry.trialEn : entry.trialZh;
                if (!string.IsNullOrEmpty(trial)) return trial;
            }
            string text = currentLanguage == GameLanguage.En ? entry.en : entry.zh;
            if (string.IsNullOrEmpty(text))
                text = !string.IsNullOrEmpty(entry.zh) ? entry.zh : entry.en;
            return string.IsNullOrEmpty(text) ? (fallback ?? key) : text;
        }

        public static string Format(string key, params object[] args)
        {
            string pattern = Get(key, key);
            if (args == null || args.Length == 0)
                return pattern;
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static bool HasKey(string key)
        {
            EnsureLoaded();
            return !string.IsNullOrEmpty(key) && Table.ContainsKey(key);
        }

        public static void ReloadForTests()
        {
            loaded = false;
            Table.Clear();
            EnsureLoaded();
        }

        private static void EnsureLanguageLoaded()
        {
            if (initializedLang)
                return;
            initializedLang = true;
            int saved = PlayerPrefs.GetInt(PrefKey, (int)GameLanguage.Zh);
            currentLanguage = saved == (int)GameLanguage.En ? GameLanguage.En : GameLanguage.Zh;
        }

        private static void EnsureLoaded()
        {
            if (loaded)
                return;

            loaded = true;
            Table.Clear();
            TextAsset asset = Resources.Load<TextAsset>(ResourcePath);
            if (!asset || string.IsNullOrWhiteSpace(asset.text))
                return;

            LocalizationTable parsed = JsonUtility.FromJson<LocalizationTable>(asset.text);
            if (parsed?.entries == null)
                return;

            foreach (LocalizationEntry entry in parsed.entries)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.key))
                    Table[entry.key] = entry;
            }
        }
    }
}
