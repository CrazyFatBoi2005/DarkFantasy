using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace DarkFantasy.Hints
{
    /// <summary>
    /// Chooses the font of a world text and checks that it can draw every character of the phrase.
    ///
    /// Order of candidates: the authored necromancer handwriting (slot on the text, or <see cref="AuthoredFont"/> for the whole project),
    /// the bundled world lettering for the phrase's alphabet, then the project and dialogue fallback fonts.
    /// The dynamic ones add Cyrillic or any missing glyph on demand. The first candidate that covers the whole text wins; if none does,
    /// the one with the fewest missing characters is used and the missing characters are reported.
    /// </summary>
    public static class HintFontProvider
    {
        /// <summary>Project-wide slot for the authored handwriting (art assigns it once). A text can still override it.</summary>
        public static TMP_FontAsset AuthoredFont;

        private const string LatinResource = "Hints/GrenzeGotisch-SemiBold";
        private const string CyrillicResource = "Hints/BonaNovaSC-Bold";
        private static TMP_FontAsset latin, cyrillic, dynamicFromDefault, dynamicFromDialogue;
        private static bool triedDefault, triedDialogue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { AuthoredFont = null; dynamicFromDefault = dynamicFromDialogue = null; triedDefault = triedDialogue = false; }

        /// <summary>True when the font can draw every visible character of the text. Missing characters are returned as one string.</summary>
        public static bool Covers(TMP_FontAsset font, string text, out string missing)
        {
            missing = string.Empty;
            if (font == null) { missing = text ?? string.Empty; return string.IsNullOrEmpty(text); }
            if (string.IsNullOrEmpty(text)) return true;
            // Whitespace needs no glyph check beyond the font having a space; line breaks are layout, not glyphs.
            var visible = new StringBuilder(text.Length);
            foreach (char c in text) if (c != '\n' && c != '\r' && c != '\t') visible.Append(c);
            if (font.HasCharacters(visible.ToString(), out uint[] gaps, true, true)) return true;
            var sb = new StringBuilder(); var seen = new HashSet<uint>();
            if (gaps != null) foreach (uint u in gaps) if (seen.Add(u)) sb.Append(char.ConvertFromUtf32((int)u));
            missing = sb.ToString();
            return false;
        }

        /// <summary>Picks the best font for the phrase. <paramref name="missing"/> is empty when everything is covered.</summary>
        public static TMP_FontAsset Resolve(TMP_FontAsset slot, string text, out string missing)
        {
            TMP_FontAsset best = null; string bestMissing = null;
            foreach (var candidate in Candidates(slot, text))
            {
                if (candidate == null) continue;
                if (Covers(candidate, text, out var gaps)) { missing = string.Empty; return candidate; }
                if (best == null || gaps.Length < bestMissing.Length) { best = candidate; bestMissing = gaps; }
            }
            missing = bestMissing ?? string.Empty;
            return best;
        }

        private static IEnumerable<TMP_FontAsset> Candidates(TMP_FontAsset slot, string text)
        {
            yield return slot;
            yield return AuthoredFont;
            bool prefersCyrillic = ContainsCyrillic(text);
            if (prefersCyrillic)
            {
                if (cyrillic == null) cyrillic = LoadLettering(CyrillicResource);
                yield return cyrillic;
            }
            if (latin == null) latin = LoadLettering(LatinResource);
            yield return latin;
            // The second world face covers control symbols such as the up and down arrows.
            if (!prefersCyrillic)
            {
                if (cyrillic == null) cyrillic = LoadLettering(CyrillicResource);
                yield return cyrillic;
            }
            var projectDefault = TMP_Settings.instance != null ? TMP_Settings.defaultFontAsset : null;
            yield return projectDefault;
            if (!triedDefault && projectDefault != null && projectDefault.sourceFontFile != null)
            {
                triedDefault = true;
                dynamicFromDefault = TMP_FontAsset.CreateFontAsset(projectDefault.sourceFontFile);
                if (dynamicFromDefault != null) dynamicFromDefault.name = "Hint dynamic (project default source)";
            }
            yield return dynamicFromDefault;
            if (!triedDialogue)
            {
                triedDialogue = true;
                var dialogueFont = HintSpeechPresenter.Font;
                if (dialogueFont != null)
                {
                    dynamicFromDialogue = TMP_FontAsset.CreateFontAsset(dialogueFont);
                    if (dynamicFromDialogue != null) dynamicFromDialogue.name = "Hint dynamic (dialogue font)";
                }
            }
            yield return dynamicFromDialogue;
        }

        private static bool ContainsCyrillic(string text)
        {
            foreach (char character in text ?? string.Empty)
                if (character >= '\u0400' && character <= '\u052f') return true;
            return false;
        }

        private static TMP_FontAsset LoadLettering(string resource)
        {
            var font = Resources.Load<Font>(resource);
            return font == null ? null : TMP_FontAsset.CreateFontAsset(font, 85, 13, GlyphRenderMode.SDFAA, 1024, 1024);
        }
    }
}
