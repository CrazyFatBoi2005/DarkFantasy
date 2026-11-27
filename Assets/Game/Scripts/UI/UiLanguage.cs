using UnityEngine;

namespace DarkFantasy.UI
{
    public static class UiLanguage
    {
        public static string Text(string ru, string en)
            => PlayerPrefs.GetString(AdaptiveMainMenu.LanguagePreference, "en") == "ru" ? ru : en;
    }
}
