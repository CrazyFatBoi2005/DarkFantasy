using System.Text;
using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Authored ASCII miniature: clear shapes rather than noisy camera dithering.</summary>
    public sealed class ZombiePortrait : MonoBehaviour
    {
        [Header("Miniature")]
        [SerializeField, Range(4f, 20f), Tooltip("ASCII animation frames per second.")]
        private float capturesPerSecond = 12f;
        Text grid;
        Text caption;
        string language = "en";
        Transform source;
        float nextCapture;
        float revealedAt;
        bool preview;
        public Transform Source => source;
        public string Diagnostics => "authored ASCII miniature; glyphs=" + LastGlyphCount;
        public int LastGlyphCount { get; private set; }
        public bool HasVisualResources => grid != null && grid.text.Length > 0;
        public float RevealAge => Time.unscaledTime - revealedAt;

        // Contours and sparse hatching are authored deliberately to preserve facial features.
        static readonly string[] Drawing =
        {
            "            \\   |    /",
            "         \\   \\  |  _/   ,",
            "          .--'--'------._",
            "       .-'   __     __   `-.",
            "      /   .-'  `---'  `-. :\\",
            "     /  _/   ___    ___  \\:;\\",
            "    |  /  .-'   `..'   `-. :|",
            "    | |  (  @  )(  o  )  |:;|",
            "    |  \\  `.__.'  `.__.' /:;|",
            "    | : `--.    ..   .--':;/",
            "    | :;   |   (  )  |  :/",
            "    |  :   .--------.  :/",
            "    |    _/[_]  [_]  \\ /",
            "    \\   /  .   .  .  |/",
            "     \\  |  |___|  |  /",
            "      \\  \\__[___]_/ /",
            "       `-._______.-'._",
            "          /::/|  /:::`-.",
            "         /::/ | /::/::: `-.",
            "        /::/  |/::/:::::;:;\\",
            "       /::/  /\\/::/:: .--. :|",
            "      /::/  /==/::/:::| XX|:|",
            "     /::/  /==/::/::::`--'::|",
            "    /::/  /==/::/:::::|::|::|",
            "   /::/  /==/::/:: o :|::|::|",
            "  /__/  /__/::/:::::: |::|::|",
            "  |::| /  /::/:: /\\:::|__|__|",
            "  |__|/__/::/___/  \\_/  |::|",
            "  /  | /\\::/    /|      |__|",
            " / / |/  \\/    / |     /   \\",
            " | | /|  :|   /  |    / /| |",
            " | |/ | ::|  |   |    | || |",
            "  ` ' | ::|  | : |    ` ' `",
            "      |: /\\  |:: |",
            "      |:/  \\ |:: /",
            "      |/    \\|: /",
            "       | :|  | /",
            "       |::|  |/",
            "       |__|  /\\",
            "       |  |  ||",
            "    .--'  |  ||___",
            "  .' .---.| /:::::`-.",
            " /__/:::::|/:: ___:::\\",
            " |:::_____|___/   `-._\\",
            " `--'========'========'",
        };

        public void Build()
        {
            var rect = GetComponent<RectTransform>();
            MenuUi.Panel(rect, "Portrait rule", new Vector2(490f, 1f), new Vector2(0f, -40f), new Color(0.17f, 0.145f, 0.105f));
            caption = MenuUi.Label(rect, "Portrait caption", "", 22, new Vector2(490f, 36f), Vector2.zero, MenuUi.Gold);
            var holder = MenuUi.Rect("ASCII body", rect, new Vector2(450f, 550f), new Vector2(30f, -65f));
            grid = holder.gameObject.AddComponent<Text>();
            grid.font = MenuUi.Font;
            grid.fontSize = 14;
            grid.lineSpacing = 0.66f;
            grid.color = MenuUi.Ivory;
            grid.supportRichText = true;
            grid.raycastTarget = false;
            grid.horizontalOverflow = HorizontalWrapMode.Overflow;
            grid.verticalOverflow = VerticalWrapMode.Overflow;
            SetLanguage(language);
            Capture(1f, 0f);
        }

        public void SetLanguage(string code)
        {
            language = code;
            if (caption != null) caption.text = language == "ru" ? "> ТЕЛО / СЕАНС" : "> BODY / SESSION";
        }

        void LateUpdate()
        {
            if (preview || grid == null) return;
            var local = NetPlayer.Local;
            var desired = local != null && local.IsSpawned ? local.transform : null;
            if (desired != source) Bind(desired);
            if (Time.unscaledTime < nextCapture) return;
            nextCapture = Time.unscaledTime + 1f / capturesPerSecond;
            Capture(Mathf.Clamp01(RevealAge / 2.5f), Time.unscaledTime);
        }

        public void Bind(Transform body)
        {
            source = body;
            revealedAt = Time.unscaledTime;
            nextCapture = 0f;
        }

        public void RenderPreview(Transform body)
        {
            preview = true;
            Bind(body);
            Capture(1f, 0f);
        }

#if UNITY_EDITOR
        public void CaptureReviewFrame(float time) => Capture(1f, time);
#endif
        void Capture(float reveal, float time)
        {
            if (grid == null) return;
            grid.text = Frame(time, reveal);
            LastGlyphCount = 0;
            foreach (string line in Drawing)
                foreach (char glyph in line) if (glyph != ' ') LastGlyphCount++;
        }

        public static string Frame(float time, float reveal = 1f)
        {
            var result = new StringBuilder(2000);
            int headShift = Mathf.RoundToInt(Mathf.Sin(time * 1.7f));
            bool blink = Mathf.Repeat(time, 3.6f) > 3.35f;
            for (int row = 0; row < Drawing.Length; row++)
            {
                string line = Drawing[row];
                if (row == 7 && blink) line = line.Replace('o', '-').Replace('O', '-').Replace('@', '-');
                int shift = row < 17 ? headShift : (row < 33 ? Mathf.RoundToInt(Mathf.Sin(time * 1.7f - 0.6f)) : 0);
                string color = row < 17 ? "B7C49A" : row < 33 ? "B8A17B" : "8A9B9C";
                result.Append("<color=#").Append(color).Append('>');
                result.Append(' ', 3 + shift);
                for (int col = 0; col < line.Length; col++)
                    result.Append((row + col / (float)line.Length) / Drawing.Length <= reveal ? line[col] : ' ');
                result.Append("</color>");
                if (row < Drawing.Length - 1) result.Append('\n');
            }
            return result.ToString();
        }

        void OnEnable() { revealedAt = Time.unscaledTime; nextCapture = 0f; }
        void OnDisable() { source = null; if (grid != null) grid.text = ""; }
    }
}
