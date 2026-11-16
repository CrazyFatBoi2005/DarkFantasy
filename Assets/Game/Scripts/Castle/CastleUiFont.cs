using System.Collections.Generic;
using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Picks the UI font for Russian text. The project's own pixel font (<see cref="MenuUi.Font"/>) is used when it really has every
    /// glyph of the castle strings; otherwise a Cyrillic-capable system font or the built-in font is used and a warning names the
    /// first missing character.
    /// </summary>
    public static class CastleUiFont
    {
        private static Font resolved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { resolved = null; prewarmedScale = -1f; }

        public static bool Covers(Font font, IEnumerable<string> samples, out char missing)
        {
            missing = '\0';
            if (font == null) return false;
            foreach (string sample in samples)
            {
                if (string.IsNullOrEmpty(sample)) continue;
                font.RequestCharactersInTexture(sample, 24, FontStyle.Normal);
                foreach (char c in sample)
                {
                    if (char.IsWhiteSpace(c) || c == '\n') continue;
                    if (!font.HasCharacter(c)) { missing = c; return false; }
                }
            }
            return true;
        }

        public static Font Resolve(IEnumerable<string> extraSamples = null)
        {
            if (resolved != null) return resolved;
            var samples = new List<string>(CastleText.AllFixedStrings());
            if (extraSamples != null) samples.AddRange(extraSamples);
            samples.Add("АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя0123456789+−·—:;.,!?()[]/");
            try
            {
                var project = MenuUi.Font;
                if (Covers(project, samples, out char missing)) return resolved = project;
                Debug.LogWarning($"[Castle] UI font '{project.name}' has no glyph for '{missing}' (U+{(int)missing:X4}); using a fallback font.");
            }
            catch (System.Exception e) { Debug.LogWarning("[Castle] Project UI font unavailable: " + e.Message); }
            var system = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Helvetica Neue", "Helvetica", "Menlo", "DejaVu Sans" }, 24);
            if (Covers(system, samples, out char systemMissing)) return resolved = system;
            Debug.LogWarning($"[Castle] System fallback font lacks '{systemMissing}'; using the built-in font.");
            return resolved = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private const string PrewarmSet = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюяABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 .,:;!?+−-—–·/()[]<>«»\"'_=*%#…→↑↓";
        private static readonly int[] PrewarmSizes = { 16, 18, 20, 22, 24, 26, 28, 30, 32, 38 };
        private static float prewarmedScale = -1f;

        /// <summary>
        /// Requests every glyph the castle UI can show at every font size it uses, for the current canvas scale, once, so the dynamic atlas is
        /// already built when the first text appears. Call it before creating texts (it is cheap to call again).
        /// </summary>
        public static void Prewarm(float canvasScale)
        {
            var font = Resolve();
            if (font == null || Mathf.Approximately(prewarmedScale, canvasScale)) return;
            prewarmedScale = canvasScale;
            foreach (int size in PrewarmSizes)
            {
                int scaled = Mathf.Max(1, Mathf.RoundToInt(size * canvasScale));
                font.RequestCharactersInTexture(PrewarmSet, scaled, FontStyle.Normal);
                font.RequestCharactersInTexture(PrewarmSet, size, FontStyle.Normal);
            }
        }

        /// <summary>Canvas scale of the project's menu canvas (reference 1600x900, Expand).</summary>
        public static float CurrentCanvasScale() => Mathf.Max(.1f, Mathf.Min(Screen.width / 1600f, Screen.height / 900f));

        /// <summary>Applies the resolved font to every Text under a root (the project's label helper always assigns its own font).</summary>
        public static void Apply(GameObject root, IEnumerable<string> extraSamples = null)
        {
            var font = Resolve(extraSamples);
            Prewarm(CurrentCanvasScale());
            foreach (var text in root.GetComponentsInChildren<UnityEngine.UI.Text>(true)) if (text.font != font && text.font != DarkFantasy.UI.AshenUi.BodyFont) text.font = font;   // the smooth body font is chosen on purpose
        }
    }
}
