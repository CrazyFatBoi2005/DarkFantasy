using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// The look of the approved equipment window ("Ashen Cabinet", 11 November 2026) as reusable pieces, so the tutorial,
    /// the subtitles and the shop speak the same visual language: a near-black panel, bone-coloured text, muted grey for
    /// secondary words, a thin paired frame with corner filigree, and one warm accent for keys and amounts.
    /// Colours follow the Ashen Night palette (docs/game-design/color-palette.md): no saturated fills, no bright plates.
    /// </summary>
    public static class AshenUi
    {
        /// <summary>Panel fill of the equipment window.</summary>
        public static readonly Color Panel = new Color(.035f, .032f, .030f, .9f);
        /// <summary>A lighter panel for a selected row or a pressed button.</summary>
        public static readonly Color Selection = new Color(.11f, .095f, .075f, .96f);
        /// <summary>Main text.</summary>
        public static readonly Color Bone = new Color(.82f, .79f, .70f);
        /// <summary>Secondary text: labels, slots, help lines.</summary>
        public static readonly Color Muted = new Color(.55f, .53f, .48f);
        /// <summary>The frame rule of the equipment window.</summary>
        public static readonly Color Rule = new Color(.46f, .43f, .38f, .9f);
        /// <summary>The one warm accent: key names, amounts, the selected marker. Taken from the torchlight of the palette.</summary>
        public static readonly Color Ember = new Color(.86f, .66f, .38f);
        /// <summary>Confirmations ("bought", "owned"): a desaturated moss, readable but not neon.</summary>
        public static readonly Color Moss = new Color(.62f, .72f, .48f);
        /// <summary>Refusals: a dried-blood red, never a signal red.</summary>
        public static readonly Color Rust = new Color(.80f, .45f, .36f);

        // Neutral sections used by the inspection screen and the Atlas.
        public static readonly Color SectionInk = new Color32(218, 219, 222, 255);
        public static readonly Color SectionSurface = new Color32(18, 21, 29, 224);
        public static readonly Color SectionRule = new Color32(127, 131, 141, 190);

        // Immediate-mode counterpart of FramedPanel with a single, one-pixel rule.
        public static void DrawTextSection(Rect rect)
        {
            if (Event.current.type != EventType.Repaint) return;
            var surface = SectionSurface;
            var rule = SectionRule;
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
            {
                surface = surface.linear;
                rule = rule.linear;
            }
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, surface, 0, 0);
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, rule, 1, 0);
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        /// <summary>
        /// The smooth body font (Inter, the dialogue font). The pixel font draws on an 11-pixel grid and breaks into noise at small or scaled
        /// sizes, so text under about 22 px uses this one; titles and amounts keep the pixel font.
        /// </summary>
        public static Font BodyFont => DarkFantasy.Dialogue.DialogueSpeech.Font;

        /// <summary>Switches a label to the body font and lets it draw past its box vertically, so a tall line is never cut away.</summary>
        public static Text Body(Text text)
        {
            if (text == null) return null;
            text.font = BodyFont;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        /// <summary>A panel with the equipment frame drawn just inside its edge. Returns the panel image.</summary>
        public static Image FramedPanel(Transform parent, string name, Vector2 size, Vector2 position, Color? fill = null, float ornament = 7f)
        {
            var image = MenuUi.Panel(parent, name, size, position, fill ?? Panel);
            AddFrame(image.rectTransform, Rule, ornament);
            return image;
        }

        /// <summary>Draws the paired frame with corner filigree over the whole rect.</summary>
        public static EquipmentFrameGraphic AddFrame(RectTransform rect, Color tint, float ornament = 7f, bool innerRule = true)
        {
            var frameRect = new GameObject("Frame", typeof(RectTransform)).GetComponent<RectTransform>();
            frameRect.SetParent(rect, false);
            MenuUi.Stretch(frameRect);
            var frame = frameRect.gameObject.AddComponent<EquipmentFrameGraphic>();
            frame.Configure(tint, 1f, ornament, innerRule);
            return frame;
        }

        /// <summary>A thin horizontal rule, the separator of the equipment window.</summary>
        public static Image Rule1(Transform parent, string name, float width, Vector2 position, Color? tint = null)
            => MenuUi.Panel(parent, name, new Vector2(width, 1f), position, tint ?? Rule);
    }
}
