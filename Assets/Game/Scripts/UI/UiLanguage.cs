using UnityEngine;

namespace DarkFantasy.UI
{
    public static class UiLanguage
    {
        internal static bool UsesEnglishCastleCopy => DarkFantasy.Castle.CastleTutorialController.Instance != null;

        public static string Text(string ru, string en)
            => !UsesEnglishCastleCopy && PlayerPrefs.GetString(AdaptiveMainMenu.LanguagePreference, "en") == "ru" ? ru : en;
    }
}
