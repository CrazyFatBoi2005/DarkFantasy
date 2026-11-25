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
        private readonly Texture2D keycapArt;
        private readonly GUIStyle title, caption, button, selectedButton, keycap;
        internal GUIStyle Marker { get; }
        internal MapScreenArt()
        {
            var font = MenuUi.Font;
            var ink = new Color32(241, 230, 204, 255);
            var ash = new Color32(189, 186, 169, 255);
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 22, alignment = TextAnchor.MiddleLeft };
            title.normal.textColor = AshenUi.Bone;
            caption = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = ash;
            Marker = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13 }; Marker.normal.textColor = ink;
            keycapArt = FlatButton(AshenUi.Panel, AshenUi.Rule);
            button = new GUIStyle { font = font, fontSize = 14, alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(7, 7, 4, 4), border = new RectOffset(1, 1, 1, 1) };
            button.normal.background = null; button.normal.textColor = AshenUi.Bone;
            button.hover.background = null; button.hover.textColor = ink;
            button.active.textColor = ink;
            selectedButton = new GUIStyle(button);
            selectedButton.normal.background = null; selectedButton.normal.textColor = AshenUi.Ember;
            keycap = new GUIStyle(caption) { alignment = TextAnchor.MiddleCenter };
            keycap.normal.background = keycapArt;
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
        internal static Rect Viewport => new Rect(0, 0, Screen.width, Screen.height);

        private static readonly Color AtlasShadow = new Color(.015f, .02f, .025f, 1f);

        internal static void DrawBackdrop() => Fill(Viewport, AtlasShadow);

        internal static void DrawFog(Rect rect, Texture fog)
        {
            var previous = GUI.color;
            GUI.color = AtlasShadow;
            GUI.DrawTexture(rect, fog, ScaleMode.StretchToFill);
            GUI.color = previous;
        }

        internal static Rect OverlayBounds(Rect viewport, Vector2 initialPlanSize)
        {
            float width = Mathf.Min(viewport.width - 32f, Mathf.Max(initialPlanSize.x, 520f));
            return new Rect((viewport.width - width) * .5f, (viewport.height - initialPlanSize.y) * .5f,
                width, initialPlanSize.y);
        }

        internal static bool OnOverlay(Vector2 point, Rect bounds)
            => new Rect(bounds.x, bounds.y - 58f, bounds.width, 51f).Contains(point)
                || new Rect(bounds.x, bounds.yMax + 10f, bounds.width, 52f).Contains(point);

        internal void DrawOverlay(Rect bounds, MapDefinition map, ref int floor, string[] pingStyles, ref int pingStyle,
            string toggleKey, string backKey, string panKey, string pingKey, out bool close)
        {
            float left = bounds.x, right = bounds.xMax;
            float header = bounds.y - 58f;
            GUI.Label(new Rect(left, header, 200f, 28f), "Night Atlas", title);
            GUI.Label(new Rect(right - 35f, header, 35f, 28f), "N ↑", caption);
            var floorRow = new Rect(left, header + 28f, Mathf.Max(1f, bounds.width - 150f), 22f);
            float floorWidth = Mathf.Min(80f, floorRow.width / map.Floors.Length);
            for (int i = 0; i < map.Floors.Length; i++)
            {
                var rect = new Rect(floorRow.x + i * floorWidth, floorRow.y, floorWidth, floorRow.height);
                if (Tab(rect, map.Floors[i].Label, floor == i)) floor = i;
            }
            var style = new Rect(right - 144f, floorRow.y, 144f, 22f);
            if (GUI.Button(style, "Ping: " + pingStyles[pingStyle] + " ›", selectedButton))
                pingStyle = (pingStyle + 1) % pingStyles.Length;

            float y = bounds.yMax + 14f;
            float x = Hint(left, y, "Wheel", "Zoom") + 14f;
            x = Hint(x, y, panKey, "Pan") + 14;
            x = Hint(x, y, pingKey, "Ping") + 24f;
            if (bounds.width < 480f) { y += 25f; x = left; }
            x = Hint(x, y, toggleKey);
            x = Hint(x + 4f, y, backKey);
            close = GUI.Button(new Rect(x + 2f, y, 57f, 22f), "Close", button);
        }

        private bool Tab(Rect rect, string label, bool selected)
        {
            bool pressed = GUI.Button(rect, label, selected ? selectedButton : button);
            if (selected && rect.width > 20f) Fill(new Rect(rect.x + 10, rect.yMax - 1, rect.width - 20, 1), AshenUi.Ember);
            return pressed;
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
            if (keycapArt) UnityEngine.Object.Destroy(keycapArt);
            plan = null; planMaterial = null; source = null;
        }
    }
}
