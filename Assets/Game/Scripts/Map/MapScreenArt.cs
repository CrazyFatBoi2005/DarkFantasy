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
        private readonly Sprite cloth = EquipmentWindowView.ClothBacking;
        private readonly Texture2D paper;
        private readonly Texture2D pageEdges;
        private readonly GUIStyle caption, button, selectedButton, keycap;
        internal const float MarkerLabelHeight = 22f;
        internal GUIStyle Marker { get; }
        internal MapScreenArt()
        {
            var body = MenuUi.Font;
            var ink = new Color32(241, 230, 204, 255);
            caption = new GUIStyle(GUI.skin.label) { font = body, fontSize = 11, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = ink;
            Marker = new GUIStyle(GUI.skin.label)
            {
                font = body, fontSize = 11, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip,
                padding = new RectOffset(8, 8, 0, 0)
            };
            Marker.normal.textColor = ink;

            paper = BuildPaper();
            pageEdges = BuildPageEdges();
            button = new GUIStyle { font = body, fontSize = 11, alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(7, 7, 4, 4), border = new RectOffset(1, 1, 1, 1) };
            button.normal.background = null; button.normal.textColor = ink;
            button.hover.background = null; button.hover.textColor = ink;
            button.active.textColor = ink;
            selectedButton = new GUIStyle(button);
            selectedButton.normal.background = null; selectedButton.normal.textColor = Color.white;
            keycap = new GUIStyle(caption) { alignment = TextAnchor.MiddleCenter };
            var cap = Resources.Load<Sprite>("UI/HudKeycap");
            keycap.normal.background = cap.texture;
            var border = cap.border;
            keycap.border = new RectOffset((int)border.x, (int)border.z, (int)border.w, (int)border.y);
        }
        // IMGUI equivalent of the equipment window's sliced cloth Image.
        private void Section(Rect rect)
        {
            if (Event.current.type != EventType.Repaint || !cloth) return;
            var tex = cloth.texture;
            var border = cloth.border;
            var scale = EquipmentWindowView.ClothBorderScale(cloth);
            var src = cloth.rect;
            Vector4 u = new Vector4(src.xMin, src.xMin + border.x, src.xMax - border.z, src.xMax) / tex.width;
            Vector4 v = new Vector4(src.yMax, src.yMax - border.w, src.yMin + border.y, src.yMin) / tex.height;
            float sx = Mathf.Min(1f / scale, rect.width / (border.x + border.z));
            float sy = Mathf.Min(1f / scale, rect.height / (border.w + border.y));
            Vector4 x = new Vector4(rect.xMin, rect.xMin + border.x * sx, rect.xMax - border.z * sx, rect.xMax);
            Vector4 y = new Vector4(rect.yMin, rect.yMin + border.w * sy, rect.yMax - border.y * sy, rect.yMax);
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++)
                    GUI.DrawTextureWithTexCoords(Rect.MinMaxRect(x[col], y[row], x[col + 1], y[row + 1]), tex,
                        Rect.MinMaxRect(u[col], v[row + 1], u[col + 1], v[row]));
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
            Section(rect);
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
            Section(floorRow);
            for (int i = 0; i < map.Floors.Length; i++)
            {
                var rect = new Rect(left + i * floorWidth, header, floorWidth, floorRow.height);
                if (Tab(rect, map.Floors[i].Label, floor == i)) floor = i;
            }
            var style = new Rect(right - 108f, header, 108f, 24f);
            Section(style);
            if (GUI.Button(style, pingStyles[pingStyle] + " ›", button))
                pingStyle = (pingStyle + 1) % pingStyles.Length;

            float y = bounds.yMax - (controlWidth < 550f ? 56f : 31f);
            float x = Hint(left, y, "Wheel", "Zoom") + 14f;
            x = Hint(x, y, panKey, "Pan") + 14;
            x = Hint(x, y, pingKey, "Ping") + 24f;
            if (controlWidth < 550f) { y += 25f; x = left; }
            var closeRect = HintRect(x, y, toggleKey, "Close", backKey);
            close = GUI.Button(closeRect, GUIContent.none, GUIStyle.none);
        }


        internal static bool OverControls(Rect rect)
        {
            bool narrow = Screen.width - 20f < 550f;
            return rect.Overlaps(new Rect(8, 7, 144, 28))
                || rect.Overlaps(new Rect(Screen.width - 120, 7, 112, 28))
                || rect.Overlaps(new Rect(8, Screen.height - (narrow ? 58 : 33), narrow ? 350 : 550, narrow ? 52 : 26));
        }

        private bool Tab(Rect rect, string label, bool selected)
        {
            bool pressed = GUI.Button(rect, label, selected ? selectedButton : button);
            if (selected && rect.width > 20f) Fill(new Rect(rect.x + 10, rect.yMax - 1, rect.width - 20, 1), Color.white);
            return pressed;
        }
        private float Hint(float x, float y, string key, string action) => HintRect(x, y, key, action).xMax;

        private Rect HintRect(float x, float y, string key, string action, string alternate = null)
        {
            float width = Mathf.Ceil(keycap.CalcSize(new GUIContent(key)).x) + 12f;
            var label = new GUIContent(action);
            float labelWidth = Mathf.Ceil(caption.CalcSize(label).x) + 6f;
            float alternateWidth = alternate == null ? 0 : Mathf.Ceil(keycap.CalcSize(new GUIContent(alternate)).x) + 12f;
            var section = new Rect(x, y, width + alternateWidth + labelWidth + 14, 24);
            Section(section);
            GUI.Label(new Rect(x + 5, y + 2, width, 20), key, keycap);
            if (alternate != null)
                GUI.Label(new Rect(x + width + 6, y + 2, alternateWidth, 20), alternate, keycap);
            GUI.Label(new Rect(x + width + alternateWidth + 8, y, labelWidth, 24), label, caption);
            return section;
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

            if (paper) UnityEngine.Object.Destroy(paper);
            if (pageEdges) UnityEngine.Object.Destroy(pageEdges);
            plan = null; planMaterial = null; source = null;
        }
    }
}
