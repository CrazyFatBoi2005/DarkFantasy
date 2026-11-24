using System;
using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.Map
{
    internal sealed class MapScreenArt : IDisposable
    {
        private Material planMaterial;
        private RenderTexture plan;
        private Texture source;
        private readonly Texture2D[] buttonArt = new Texture2D[3];
        private readonly GUIStyle title, caption, button, selectedButton, keycap;
        private static readonly Color Surface = new Color32(5, 6, 9, 255);
        internal GUIStyle Marker { get; }
        internal MapScreenArt()
        {
            var font = Resources.Load<Font>("Fonts/DepartureMono-Regular");
            var ink = new Color32(241, 230, 204, 255);
            var ash = new Color32(189, 186, 169, 255);
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, alignment = TextAnchor.MiddleLeft };
            title.normal.textColor = AshenUi.Bone;
            caption = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = ash;
            Marker = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13 }; Marker.normal.textColor = ink;
            buttonArt[0] = FlatButton(AshenUi.Panel, AshenUi.Rule);
            buttonArt[1] = FlatButton(AshenUi.Selection, AshenUi.Rule);
            buttonArt[2] = FlatButton(AshenUi.Selection, AshenUi.Ember);
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 13,
                clipping = TextClipping.Clip,
                padding = new RectOffset(7, 7, 4, 4), border = new RectOffset(1, 1, 1, 1) };
            button.normal.background = buttonArt[0]; button.normal.textColor = AshenUi.Bone;
            button.hover.background = buttonArt[1]; button.hover.textColor = ink;
            button.active.background = buttonArt[2]; button.active.textColor = ink;
            selectedButton = new GUIStyle(button);
            selectedButton.normal.background = buttonArt[2]; selectedButton.normal.textColor = AshenUi.Ember;
            keycap = new GUIStyle(caption) { alignment = TextAnchor.MiddleCenter };
            keycap.normal.background = buttonArt[0];
            keycap.border = new RectOffset(1, 1, 1, 1);
        }
        private static Texture2D FlatButton(Color32 fill, Color32 rule)
        {
            var texture = new Texture2D(3, 3, TextureFormat.RGBA32, false)
                { name = "Atlas button", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[9];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i == 4 ? fill : rule;
            texture.SetPixels32(pixels); texture.Apply(false);
            return texture;
        }
        internal Rect DrawShell(MapDefinition map, ref int floor, string[] pingStyles, ref int pingStyle, string toggleKey,
            out bool close)
        {
            const float margin = 20f, gap = 6f, buttonHeight = 27f;
            float width = Mathf.Max(1, Screen.width - margin * 2);
            float right = margin + width;
            Fill(new Rect(0, 0, Screen.width, Screen.height), Surface);
            var panel = AshenUi.Panel;
            panel.a = 1f;
            Fill(new Rect(0, 0, Screen.width, 102), panel);
            GUI.Label(new Rect(margin, 10, Mathf.Max(1, width - 100), 35), "Night Atlas", title);
            if (width >= 400)
                GUI.Label(new Rect(right - 180, 17, 80, 22), "North ↑", caption);
            close = GUI.Button(new Rect(right - 88, 14, 88, buttonHeight), "Close", button);
            GUI.Label(new Rect(margin, 45, 80, 20), "Floor", caption);
            float styleWidth = Mathf.Clamp(width * .15f, 55f, 96f);
            float stylesWidth = (styleWidth + gap) * pingStyles.Length - gap;
            float stylesLeft = right - stylesWidth;
            GUI.Label(new Rect(stylesLeft, 45, stylesWidth, 20), "Ping style", caption);
            float floorWidth = Mathf.Clamp((stylesLeft - margin - gap * map.Floors.Length) / map.Floors.Length, 1f, 140f);
            for (int i = 0; i < map.Floors.Length; i++)
            {
                var rect = new Rect(margin + i * (floorWidth + gap), 66, floorWidth, buttonHeight);
                if (GUI.Button(rect, map.Floors[i].Label, floor == i ? selectedButton : button)) floor = i;
            }
            for (int i = 0; i < pingStyles.Length; i++)
            {
                var rect = new Rect(stylesLeft + i * (styleWidth + gap), 66, styleWidth, buttonHeight);
                if (GUI.Button(rect, pingStyles[i], pingStyle == i ? selectedButton : button)) pingStyle = i;
            }
            bool compact = width < 540;
            float footer = Screen.height - (compact ? 64 : 40);
            var viewport = new Rect(margin, 104, width, Mathf.Max(1, footer - 112));
            Fill(new Rect(viewport.x - 1, viewport.y - 1, viewport.width + 2, viewport.height + 2), AshenUi.Rule);
            Fill(viewport, Surface);
            Fill(new Rect(0, footer, Screen.width, Screen.height - footer), panel);
            float x = margin;
            x = Hint(x, footer + 8, toggleKey);
            x = Hint(x + 4, footer + 8, "Esc", "Close") + 22;
            x = Hint(x, footer + 8, "Wheel", "Zoom") + 22;
            if (compact) { footer += 25; x = margin; }
            x = Hint(x, footer + 8, "RMB", "Pan") + 22;
            Hint(x, footer + 8, "LMB", "Ping");
            return viewport;
        }
        private float Hint(float x, float y, string key, string action = "")
        {
            float width = Mathf.Ceil(keycap.CalcSize(new GUIContent(key)).x) + 12f;
            GUI.Label(new Rect(x, y, width, 22), key, keycap);
            if (action.Length == 0) return x + width;
            float labelWidth = Mathf.Ceil(caption.CalcSize(new GUIContent(action)).x) + 6f;
            GUI.Label(new Rect(x + width + 5, y, labelWidth, 22), action, caption);
            return x + width + 5 + labelWidth;
        }
        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous;
        }
        internal Texture NightPlan(Texture texture)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return texture;
            if (source == texture && plan) return plan;
            if (!planMaterial)
            {
                var shader = Resources.Load<Shader>("Map/NightPlan");
                if (!shader) return texture;
                planMaterial = new Material(shader) { name = "Night atlas B" };
            }
            if (plan) { plan.Release(); UnityEngine.Object.Destroy(plan); }
            source = texture;
            plan = new RenderTexture(texture.width, texture.height, 0, RenderTextureFormat.ARGB32)
            { name = "Night atlas plan", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var previousTarget = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try { Graphics.Blit(texture, plan, planMaterial); }
            finally { RenderTexture.active = previousTarget; GL.sRGBWrite = previousSrgb; }
            return plan;
        }
        public void Dispose()
        {
            if (plan) { plan.Release(); UnityEngine.Object.Destroy(plan); }
            if (planMaterial) UnityEngine.Object.Destroy(planMaterial);
            foreach (var texture in buttonArt) if (texture) UnityEngine.Object.Destroy(texture);
            plan = null; planMaterial = null; source = null;
        }
    }
}
