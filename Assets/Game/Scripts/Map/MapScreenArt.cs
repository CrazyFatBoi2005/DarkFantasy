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
        private Texture revealMask;
        private int revealRevision = -1;
        private int revealFloor = -1;
        private bool sourceIllustrated;
        private readonly Texture2D keycapArt;
        private readonly Texture2D paper;
        private readonly Texture2D pageEdges;
        private readonly GUIStyle caption, button, selectedButton, keycap;
        internal const float MarkerLabelHeight = 22f;
        internal GUIStyle Marker { get; }
        internal MapScreenArt()
        {
            var body = MenuUi.Font;
            var ink = new Color32(241, 230, 204, 255);
            caption = new GUIStyle(GUI.skin.label) { font = body, fontSize = 13, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = ink;
            Marker = new GUIStyle(GUI.skin.label)
            {
                font = body, fontSize = 14, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip,
                padding = new RectOffset(3, 3, 0, 0)
            };
            Marker.normal.textColor = ink;
            keycapArt = FlatButton(AshenUi.Panel, AshenUi.Rule);
            paper = BuildPaper();
            pageEdges = BuildPageEdges();
            button = new GUIStyle { font = body, fontSize = 14, alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(7, 7, 4, 4), border = new RectOffset(1, 1, 1, 1) };
            button.normal.background = null; button.normal.textColor = ink;
            button.hover.background = null; button.hover.textColor = ink;
            button.active.textColor = ink;
            selectedButton = new GUIStyle(button);
            selectedButton.normal.background = null; selectedButton.normal.textColor = Color.white;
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
        internal static Rect Viewport => new Rect(0f, 0f, Screen.width, Screen.height);

        private static readonly Color AtlasShadow = new Color(.015f, .02f, .025f, 1f);

        internal static void DrawBackdrop() => Fill(new Rect(0, 0, Screen.width, Screen.height), AtlasShadow);

        internal void DrawPage(Rect viewport, bool illustrated)
        {
            if (illustrated)
            {
                Color paperColor = new Color32(23, 28, 34, 255);
                Fill(viewport, QualitySettings.activeColorSpace == ColorSpace.Linear ? paperColor.linear : paperColor);
            }
            else GUI.DrawTexture(viewport, paper, ScaleMode.StretchToFill, false);
        }

        internal void DrawPageEdges(Rect viewport)
            => GUI.DrawTexture(viewport, pageEdges, ScaleMode.StretchToFill, true);

        internal void DrawMarkerLabel(Rect rect, GUIContent label)
        {
            Color ink = Marker.normal.textColor;
            Marker.normal.textColor = new Color32(6, 9, 13, 255);
            for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                    if (x != 0 || y != 0)
                        GUI.Label(new Rect(rect.x + x, rect.y + y, rect.width, rect.height), label, Marker);
            Marker.normal.textColor = ink;
            GUI.Label(rect, label, Marker);
        }

        private static Texture2D BuildPageEdges()
        {
            const int height = 128;
            var texture = new Texture2D(1, height, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[height];
            Color32 shade = AtlasShadow;
            for (int y = 0; y < height; y++)
            {
                float edge = Mathf.Min(y, height - 1 - y) / 6f;
                shade.a = (byte)Mathf.RoundToInt(255f * (1f - Mathf.SmoothStep(0f, 1f, edge)));
                pixels[y] = shade;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D BuildPaper()
        {
            const int width = 512, height = 256;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false)
                { name = "Atlas paper", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[width * height];
            var baseColor = new Color32(106, 93, 71, 255);
            var lightColor = new Color32(156, 140, 109, 255);
            var random = new System.Random(1351);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float clouds = Mathf.PerlinNoise(x * .016f, y * .025f);
                float grain = (float)random.NextDouble() * .15f;
                float stain = Mathf.PerlinNoise(x * .007f + 1, y * .009f + 1);
                pixels[y * width + x] = Color32.Lerp(baseColor, lightColor, clouds * .47f + stain * .36f + grain);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        internal void DrawOverlay(Rect bounds, MapDefinition map, ref int floor, string[] pingStyles, ref int pingStyle,
            string toggleKey, string backKey, string panKey, string pingKey, out bool close)
        {
            float left = 10f, right = bounds.xMax - 10f;
            float controlWidth = right - left;
            const float header = 9f;
            float floorWidth = Mathf.Min(70f, (controlWidth - 118f) / map.Floors.Length);
            var floorRow = new Rect(left, header, floorWidth * map.Floors.Length, 24f);
            Fill(floorRow, ControlFill);
            for (int i = 0; i < map.Floors.Length; i++)
            {
                var rect = new Rect(left + i * floorWidth, header, floorWidth, floorRow.height);
                if (Tab(rect, map.Floors[i].Label, floor == i)) floor = i;
            }
            var style = new Rect(right - 108f, header, 108f, 24f);
            Fill(style, ControlFill);
            if (GUI.Button(style, pingStyles[pingStyle] + " ›", button))
                pingStyle = (pingStyle + 1) % pingStyles.Length;

            float y = bounds.yMax - (controlWidth < 480f ? 56f : 31f);
            float x = Hint(left, y, "Wheel", "Zoom") + 14f;
            x = Hint(x, y, panKey, "Pan") + 14;
            x = Hint(x, y, pingKey, "Ping") + 24f;
            if (controlWidth < 480f) { y += 25f; x = left; }
            x = Hint(x, y, toggleKey);
            x = Hint(x + 4f, y, backKey);
            var closeRect = new Rect(x + 2f, y, 57f, 22f);
            Fill(closeRect, ControlFill);
            close = GUI.Button(closeRect, "Close", button);
        }

        private static readonly Color ControlFill = new Color32(12, 15, 21, 220);
        internal static bool OverControls(Rect rect)
        {
            bool narrow = Screen.width - 20f < 480f;
            return rect.Overlaps(new Rect(8, 7, 144, 28))
                || rect.Overlaps(new Rect(Screen.width - 120, 7, 112, 28))
                || rect.Overlaps(new Rect(8, Screen.height - (narrow ? 58 : 33), narrow ? 300 : 520, narrow ? 52 : 26));
        }

        private bool Tab(Rect rect, string label, bool selected)
        {
            bool pressed = GUI.Button(rect, label, selected ? selectedButton : button);
            if (selected && rect.width > 20f) Fill(new Rect(rect.x + 10, rect.yMax - 1, rect.width - 20, 1), Color.white);
            return pressed;
        }
        private float Hint(float x, float y, string key, string action = "")
        {
            float width = Mathf.Ceil(keycap.CalcSize(new GUIContent(key)).x) + 12f;
            GUI.Label(new Rect(x, y, width, 22), key, keycap);
            if (action.Length == 0) return x + width;
            float labelWidth = Mathf.Ceil(caption.CalcSize(new GUIContent(action)).x) + 6f;
            Fill(new Rect(x + width, y, labelWidth + 5, 22), ControlFill);
            GUI.Label(new Rect(x + width + 5, y, labelWidth, 22), action, caption);
            return x + width + 5 + labelWidth;
        }
        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous;
        }
        internal Texture NightPlan(Texture texture, Texture fog, int revision, int floor, bool terrain, bool illustrated = false)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return illustrated ? null : texture;
            if (source == texture && revealMask == fog && revealRevision == revision && revealFloor == floor && sourceIllustrated == illustrated && plan) return plan;
            if (!planMaterial)
            {
                var shader = Resources.Load<Shader>("Map/NightPlan");
                if (!shader || !shader.isSupported) return illustrated ? null : texture;
                planMaterial = new Material(shader) { name = "Night atlas ink" };
            }
            if (plan && (plan.width != texture.width || plan.height != texture.height || sourceIllustrated != illustrated))
            { plan.Release(); UnityEngine.Object.Destroy(plan); plan = null; }
            source = texture;
            revealMask = fog;
            revealRevision = revision;
            revealFloor = floor;
            sourceIllustrated = illustrated;
            var format = illustrated && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
                ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            plan ??= new RenderTexture(texture.width, texture.height, 0, format,
                illustrated ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.Default)
            { name = "Night atlas plan", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            planMaterial.SetTexture("_Fog", fog);
            planMaterial.SetFloat("_LandBackdrop", terrain ? 1f : 0f);
            planMaterial.SetFloat("_Illustrated", illustrated ? 1f : 0f);
            var previousTarget = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try
            {
                // The GUI converts this finished artwork to display color when drawing it.
                if (illustrated) GL.sRGBWrite = false;
                Graphics.Blit(texture, plan, planMaterial);
            }
            finally { RenderTexture.active = previousTarget; GL.sRGBWrite = previousSrgb; }
            return plan;
        }
        public void Dispose()
        {
            if (plan) { plan.Release(); UnityEngine.Object.Destroy(plan); }
            if (planMaterial) UnityEngine.Object.Destroy(planMaterial);
            if (keycapArt) UnityEngine.Object.Destroy(keycapArt);
            if (paper) UnityEngine.Object.Destroy(paper);
            if (pageEdges) UnityEngine.Object.Destroy(pageEdges);
            plan = null; planMaterial = null; source = null;
        }
    }
}
