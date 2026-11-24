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
        private readonly Sprite cloth = Resources.Load<Sprite>("UI/Cloth/Backing");
        internal GUIStyle Marker { get; }
        internal MapScreenArt()
        {
            var font = Resources.Load<Font>("Fonts/PTSerif-Regular");
            var markerFont = Resources.Load<Font>("Fonts/DepartureMono-Regular");
            var ink = new Color32(241, 230, 204, 255);
            var ash = new Color32(189, 186, 169, 255);
            title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 26, alignment = TextAnchor.MiddleLeft };
            title.normal.textColor = AshenUi.Bone;
            caption = new GUIStyle(GUI.skin.label) { font = font, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = ash;
            Marker = new GUIStyle(GUI.skin.label) { font = markerFont, fontSize = 13 }; Marker.normal.textColor = ink;
            keycapArt = FlatButton(AshenUi.Panel, AshenUi.Rule);
            button = new GUIStyle { font = font, fontSize = 17, alignment = TextAnchor.MiddleCenter,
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

        internal static void DrawBackdrop() => Fill(Viewport, new Color(.015f, .02f, .025f, .84f));

        internal bool OnOverlay(Vector2 point, int floorCount, int styleCount)
            => FloorControls(floorCount).Contains(point) || StyleControls(styleCount).Contains(point)
                || CloseControl.Contains(point);

        private static float Left => Mathf.Max(24, (Screen.width - 900) * .5f);
        private static float Right => Screen.width - Left;
        private static Rect CloseControl => new Rect(Right - 76, 63, 76, 28);

        private static Rect FloorControls(int count)
            => new Rect(Left, 69f, Mathf.Min(count * 104f, Right - Left - 80), 28f);

        private static Rect StyleControls(int count)
            => new Rect(Right - count * 66f, Screen.height - 52f, count * 66f, 28f);

        internal void DrawOverlay(MapDefinition map, ref int floor, string[] pingStyles, ref int pingStyle,
            string toggleKey, string backKey, string panKey, string pingKey, out bool close)
        {
            if (Event.current.type == EventType.Repaint && cloth)
            {
                var uv = cloth.rect;
                uv.x /= cloth.texture.width; uv.width /= cloth.texture.width;
                uv.y /= cloth.texture.height; uv.height /= cloth.texture.height;
                GUI.DrawTextureWithTexCoords(new Rect(Left - 6, 19, 172, 48), cloth.texture, uv);
            }
            GUI.Label(new Rect(Left + 7, 22, 155, 42), "Night Atlas", title);
            GUI.Label(new Rect(Right - 50, 28, 50, 28), "N ↑", caption);
            close = GUI.Button(CloseControl, "Close", button);
            var floors = FloorControls(map.Floors.Length);
            float floorWidth = floors.width / map.Floors.Length;
            for (int i = 0; i < map.Floors.Length; i++)
            {
                var rect = new Rect(floors.x + i * floorWidth, floors.y, floorWidth, floors.height);
                if (Tab(rect, map.Floors[i].Label, floor == i)) floor = i;
            }
            var styles = StyleControls(pingStyles.Length);
            GUI.Label(new Rect(styles.x + 5, styles.y - 21, styles.width, 20), "Ping style", caption);
            float styleWidth = styles.width / pingStyles.Length;
            for (int i = 0; i < pingStyles.Length; i++)
            {
                var rect = new Rect(styles.x + i * styleWidth, styles.y, styleWidth, styles.height);
                if (Tab(rect, pingStyles[i], pingStyle == i)) pingStyle = i;
            }
            float y = Screen.height - 50;
            float x = Hint(Left, y, toggleKey);
            x = Hint(x + 4, y, backKey, "Close") + 14;
            x = Hint(x, y, "Wheel", "Zoom") + 14;
            if (Screen.width < 640) { y -= 27; x = Left; }
            x = Hint(x, y, panKey, "Pan") + 14;
            Hint(x, y, pingKey, "Ping");
        }

        private bool Tab(Rect rect, string label, bool selected)
        {
            bool pressed = GUI.Button(rect, label, selected ? selectedButton : button);
            if (selected) Fill(new Rect(rect.x + 10, rect.yMax - 1, rect.width - 20, 1), AshenUi.Ember);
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
