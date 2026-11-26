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
        private readonly Texture2D keycapArt;
        private readonly Texture2D paper;
        private readonly Texture2D vignette;
        private RenderTexture ditheredPaper, ditheredTerrain;
        private Texture terrainSource;
        private readonly GUIStyle title, caption, button, selectedButton, keycap;
        private readonly GUIStyle markerShadow;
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
            markerShadow = new GUIStyle(Marker);
            markerShadow.normal.textColor = new Color32(30, 25, 23, 255);
            keycapArt = FlatButton(AshenUi.Panel, AshenUi.Rule);
            paper = BuildPaper();
            vignette = BuildVignette();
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
        internal static Rect Viewport
        {
            get
            {
                float margin = Mathf.Clamp(Screen.width * .02f, 10f, 32f);
                float footer = Screen.width - margin * 2f < 480f ? 65f : 40f;
                return new Rect(margin, 60f, Mathf.Max(1f, Screen.width - margin * 2f), Mathf.Max(1f, Screen.height - 60f - footer));
            }
        }

        private static readonly Color AtlasShadow = new Color(.015f, .02f, .025f, 1f);
        private static Rect ScreenRect => new Rect(0, 0, Screen.width, Screen.height);

        internal void DrawPage()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!ditheredPaper) ditheredPaper = BakeDither(paper);
            GUI.DrawTexture(ScreenRect, ditheredPaper ? (Texture)ditheredPaper : paper, ScaleMode.StretchToFill, false);
        }

        internal void DrawVignette() => GUI.DrawTexture(ScreenRect, vignette, ScaleMode.StretchToFill, true);

        internal Texture Terrain(Texture texture)
        {
            if (terrainSource == texture) return ditheredTerrain ? (Texture)ditheredTerrain : texture;
            if (ditheredTerrain) UnityEngine.Object.Destroy(ditheredTerrain);
            terrainSource = texture;
            ditheredTerrain = BakeDither(texture);
            return ditheredTerrain ? (Texture)ditheredTerrain : texture;
        }

        internal void DrawMarkerLabel(Rect rect, GUIContent label)
        {
            GUI.Label(new Rect(rect.x + 1, rect.y + 1, rect.width, rect.height), label, markerShadow);
            GUI.Label(rect, label, Marker);
        }

        private static Texture2D BuildVignette()
        {
            const int side = 128;
            var texture = new Texture2D(side, side, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[side * side];
            Color32 shade = AtlasShadow;
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float horizontal = Mathf.Abs(x / (side - 1f) * 2f - 1f);
                float vertical = Mathf.Abs(y / (side - 1f) * 2f - 1f);
                float radius = Mathf.Sqrt(horizontal * horizontal + vertical * vertical);
                float radial = Mathf.SmoothStep(0f, .28f, Mathf.InverseLerp(.54f, 1.35f, radius));
                float verticalShade = Mathf.SmoothStep(0f, .87f, Mathf.InverseLerp(.59f, 1f, vertical));
                shade.a = (byte)Mathf.RoundToInt(255f * Mathf.Max(radial, verticalShade));
                pixels[y * side + x] = shade;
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
            float left = bounds.x, right = bounds.xMax;
            float header = Mathf.Max(0f, bounds.y - 52f);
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

            float y = bounds.yMax + 7f;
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
        internal Texture NightPlan(Texture texture, Texture fog, int revision, int floor, bool terrain)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return texture;
            if (source == texture && revealMask == fog && revealRevision == revision && revealFloor == floor && plan) return plan;
            if (!EnsureMaterial()) return texture;
            if (plan && (plan.width != texture.width || plan.height != texture.height))
            { plan.Release(); UnityEngine.Object.Destroy(plan); plan = null; }
            source = texture;
            revealMask = fog;
            revealRevision = revision;
            revealFloor = floor;
            plan ??= new RenderTexture(texture.width, texture.height, 0, RenderTextureFormat.ARGB32)
            { name = "Night atlas plan", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            planMaterial.SetTexture("_Fog", fog);
            planMaterial.SetFloat("_LandBackdrop", terrain ? 1f : 0f);
            BlitArtwork(texture, plan, 0);
            return plan;
        }
        private bool EnsureMaterial()
        {
            if (planMaterial) return true;
            var shader = Resources.Load<Shader>("Map/NightPlan");
            if (!shader || !shader.isSupported) return false;
            planMaterial = new Material(shader) { name = "Night atlas ink" };
            return true;
        }
        private RenderTexture BakeDither(Texture texture)
        {
            if (!texture || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || !EnsureMaterial()) return null;
            var target = new RenderTexture(texture.width, texture.height, 0, RenderTextureFormat.ARGB32)
                { name = "Atlas dithered artwork", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            BlitArtwork(texture, target, 1);
            return target;
        }
        private void BlitArtwork(Texture texture, RenderTexture target, int pass)
        {
            var previousTarget = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite;
            try { Graphics.Blit(texture, target, planMaterial, pass); }
            finally { RenderTexture.active = previousTarget; GL.sRGBWrite = previousSrgb; }
        }
        public void Dispose()
        {
            if (plan) { plan.Release(); UnityEngine.Object.Destroy(plan); }
            if (planMaterial) UnityEngine.Object.Destroy(planMaterial);
            if (keycapArt) UnityEngine.Object.Destroy(keycapArt);
            if (paper) UnityEngine.Object.Destroy(paper);
            if (vignette) UnityEngine.Object.Destroy(vignette);
            if (ditheredPaper) UnityEngine.Object.Destroy(ditheredPaper);
            if (ditheredTerrain) UnityEngine.Object.Destroy(ditheredTerrain);
            plan = null; planMaterial = null; source = null;
        }
    }
}
