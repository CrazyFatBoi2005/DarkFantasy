using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>The English source copy for the castle tutorial, including templates with numbered arguments.</summary>
    public static class CastleLocale
    {
        private const string ResourceRoot = "Castle/Locales/";
        private const string Locale = "en";
        private static Dictionary<string, string> strings;
        private static TextAsset hallDialogue;

        [Serializable]
        private sealed class Catalog
        {
            public Entry[] entries;
        }

        [Serializable]
        private sealed class Entry
        {
            public string key;
            public string text;
        }

        public static string Text(string key)
        {
            if (strings == null)
            {
                var asset = Resources.Load<TextAsset>(ResourceRoot + Locale);
                var catalog = JsonUtility.FromJson<Catalog>(asset.text);
                strings = new Dictionary<string, string>(catalog.entries.Length, StringComparer.Ordinal);
                foreach (var entry in catalog.entries)
                    strings.Add(entry.key, entry.text);
            }

            return strings[key];
        }

        public static string Format(string key, params object[] arguments)
            => string.Format(CultureInfo.GetCultureInfo(Locale), Text(key), arguments);

        public static string HallDialogue
        {
            get
            {
                if (hallDialogue == null)
                    hallDialogue = Resources.Load<TextAsset>(ResourceRoot + Locale + "-hall");
                return hallDialogue.text;
            }
        }
    }
}
