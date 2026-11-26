using System;
using DarkFantasy.UI;
using UnityEngine;

namespace DarkFantasy.Map
{
    internal sealed class MapScreenArt : IDisposable
    {
        private RenderTexture ditheredPaper, ditheredTerrain;
        private Texture terrainSource;
        private Material planMaterial;
        private RenderTexture plan;
        private Texture source;
        private Texture revealMask;
        private int revealRevision = -1;
        private int revealFloor = -1;
        private bool sourceIllustrated;
        private readonly Texture2D panelCopy, keycapCopy;
        private readonly Texture2D paper, dryBrush;
        private readonly Texture2D pageEdges;
        private readonly GUIStyle caption, button, selectedButton, keycap, section;
        internal const float MarkerLabelHeight = 24f;
        internal GUIStyle Marker { get; }
        internal MapScreenArt()
        {
            var assets = Resources.Load<AtlasUiAssets>("Map/AtlasUiAssets");
            dryBrush = assets.DryBrush;
            var body = assets.Hud.LabelFont;
            var ink = QualitySettings.activeColorSpace == ColorSpace.Linear ? GameplayHudView.Bone.linear : GameplayHudView.Bone;
            section = new GUIStyle();
            panelCopy = ApplySprite(section, assets.Frame);
            caption = new GUIStyle(GUI.skin.label) { font = body, fontSize = GameplayHudView.ActionFontSize, alignment = TextAnchor.MiddleLeft };
            caption.normal.textColor = ink;
            Marker = new GUIStyle(GUI.skin.label)
            {
                font = body, fontSize = GameplayHudView.ActionFontSize, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip,
                padding = new RectOffset(8, 8, 0, 0)
            };
            Marker.normal.textColor = ink;

            paper = BuildPaper();
            pageEdges = BuildPageEdges();
            button = new GUIStyle { font = body, fontSize = GameplayHudView.ActionFontSize, alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Clip,
                padding = new RectOffset(7, 7, 4, 4), border = new RectOffset(1, 1, 1, 1) };
            button.normal.background = null; button.normal.textColor = ink;
            button.hover.background = null; button.hover.textColor = ink;
            button.active.textColor = ink;
            selectedButton = new GUIStyle(button);
            selectedButton.normal.background = null; selectedButton.normal.textColor = Color.white;
            keycap = new GUIStyle(caption) { fontSize = GameplayHudView.KeyFontSize, alignment = TextAnchor.MiddleCenter };
            keycapCopy = ApplySprite(keycap, assets.Hud.KeycapSprite);
        }

        private static Texture2D ApplySprite(GUIStyle style, Sprite sprite)
        {
            var source = sprite.texture;
            style.normal.background = source;
            var b = sprite.border;
            style.border = new RectOffset((int)b.x, (int)b.z, (int)b.w, (int)b.y);
            if (QualitySettings.activeColorSpace != ColorSpace.Linear ||
                SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;

            // IMGUI styles display sRGB sprite bytes as linear colors. Convert the two small
            // nine-slices once so their frame and fill match the overlay Canvas in the HUD.
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            try
            {
                GL.sRGBWrite = false;
                Graphics.Blit(source, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false)
                    { name = source.name + " (Atlas GUI)", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                copy.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0, false);
                copy.Apply(false, true);
                style.normal.background = copy;
                return copy;
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = srgb;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private void DrawSection(Rect rect)
        {
            GUI.Label(rect, GUIContent.none, section);
        }

        internal static float HudScale => GameplayHudView.ResolveScale(Screen.safeArea);
        internal static Rect Viewport => new Rect(0f, 0f, Screen.width / HudScale, Screen.height / HudScale);

        private static readonly Color AtlasShadow = new Color(.015f, .02f, .025f, 1f);

        internal static void DrawBackdrop() => Fill(Viewport, AtlasShadow);

        internal void DrawPage(Rect viewport, bool illustrated)
        {
            if (illustrated)
            {
                Color paperColor = new Color32(23, 28, 34, 255);
                Fill(viewport, QualitySettings.activeColorSpace == ColorSpace.Linear ? paperColor.linear : paperColor);
            }
            else
            {
                if (!ditheredPaper) ditheredPaper = BakeDither(paper);
                GUI.DrawTexture(viewport, ditheredPaper ? (Texture)ditheredPaper : paper, ScaleMode.StretchToFill, false);
            }
        }

        internal void DrawPageEdges(Rect viewport)
            => GUI.DrawTexture(viewport, pageEdges, ScaleMode.StretchToFill, true);

        internal void DrawMarkerLabel(Rect rect, GUIContent label)
        {
            DrawSection(rect);
            GUI.Label(rect, label, Marker);
        }

        private static Texture2D BuildPageEdges()
        {
            const int size = 192;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = "Atlas vignette", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(2f * x / (size - 1) - 1f);
                float dy = Mathf.Abs(2f * y / (size - 1) - 1f);
                float edge = Mathf.Max(dx, dy) + .16f * Mathf.Min(dx, dy) * Mathf.Min(dx, dy);
                float shade = Mathf.SmoothStep(0f, .78f, Mathf.InverseLerp(.62f, 1.12f, edge));
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(255f * shade));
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
            DrawSection(floorRow);
            for (int i = 0; i < map.Floors.Length; i++)
            {
                var rect = new Rect(left + i * floorWidth, header, floorWidth, floorRow.height);
                if (Tab(rect, map.Floors[i].Label, floor == i)) floor = i;
            }
            var style = new Rect(right - 108f, header, 108f, 24f);
            DrawSection(style);
            if (GUI.Button(style, pingStyles[pingStyle] + " ›", button))
                pingStyle = (pingStyle + 1) % pingStyles.Length;

            float y = bounds.yMax - (controlWidth < 550f ? 61f : 33f);
            var zoom = HintRect(left, y, "Wheel", "Zoom");
            var pan = HintRect(zoom.xMax, y, panKey, "Pan");
            var ping = HintRect(pan.xMax, y, pingKey, "Ping");
            DrawSection(Rect.MinMaxRect(left, y, ping.xMax, ping.yMax));
            DrawHint(zoom, "Wheel", "Zoom");
            DrawHint(pan, panKey, "Pan");
            DrawHint(ping, pingKey, "Ping");
            float closeX = ping.xMax + 12;
            if (controlWidth < 550f) { y += 28f; closeX = left; }
            var closeRect = HintRect(closeX, y, toggleKey, "Close", backKey);
            DrawSection(closeRect);
            DrawHint(closeRect, toggleKey, "Close", backKey);
            close = GUI.Button(closeRect, GUIContent.none, GUIStyle.none);
        }


        internal static bool OverControls(Rect rect)
        {
            var viewport = Viewport;
            bool narrow = viewport.width - 20f < 550f;
            return rect.Overlaps(new Rect(8, 7, 144, 28))
                || rect.Overlaps(new Rect(viewport.width - 120, 7, 112, 28))
                || rect.Overlaps(new Rect(8, viewport.height - (narrow ? 63 : 35), narrow ? 350 : 550, narrow ? 60 : 30));
        }

        private bool Tab(Rect rect, string label, bool selected)
        {
            bool pressed = GUI.Button(rect, label, selected ? selectedButton : button);
            if (selected && rect.width > 20f) Fill(new Rect(rect.x + 10, rect.yMax - 1, rect.width - 20, 1), Color.white);
            return pressed;
        }
        private float CapWidth(string key) => Mathf.Max(28, Mathf.Ceil(keycap.CalcSize(new GUIContent(key)).x) + 12);

        private Rect HintRect(float x, float y, string key, string action, string alternate = null)
        {
            float keys = CapWidth(key) + (alternate == null ? 0 : 3 + CapWidth(alternate));
            float text = Mathf.Ceil(caption.CalcSize(new GUIContent(action)).x);
            return new Rect(x, y, keys + text + 21, 26);
        }

        private void DrawHint(Rect rect, string key, string action, string alternate = null)
        {
            float x = rect.x + 7;
            float width = CapWidth(key);
            GUI.Label(new Rect(x, rect.y + 3, width, 20), key, keycap);
            x += width;
            if (alternate != null)
            {
                width = CapWidth(alternate);
                GUI.Label(new Rect(x + 3, rect.y + 3, width, 20), alternate, keycap);
                x += 3 + width;
            }
            GUI.Label(Rect.MinMaxRect(x + 7, rect.y, rect.xMax - 7, rect.yMax), action, caption);
        }
        private static void Fill(Rect rect, Color color)
        {
            var previous = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = previous;
        }
        internal Texture NightPlan(Texture texture, Texture fog, int revision, int floor, bool terrain, bool illustrated = false)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return illustrated ? null : texture;
            if (source == texture && revealMask == fog && revealRevision == revision && revealFloor == floor && sourceIllustrated == illustrated && plan) return plan;
            if (!EnsureMaterial()) return illustrated ? null : texture;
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
                Graphics.Blit(texture, plan, planMaterial, 0);
            }
            finally { RenderTexture.active = previousTarget; GL.sRGBWrite = previousSrgb; }
            return plan;
        }
        internal Texture Terrain(Texture texture)
        {
            if (terrainSource == texture) return ditheredTerrain ? (Texture)ditheredTerrain : texture;
            if (ditheredTerrain) UnityEngine.Object.Destroy(ditheredTerrain);
            terrainSource = texture;
            ditheredTerrain = BakeDither(texture);
            return ditheredTerrain ? (Texture)ditheredTerrain : texture;
        }

        private bool EnsureMaterial()
        {
            if (planMaterial) return true;
            var shader = Resources.Load<Shader>("Map/NightPlan");
            if (!shader || !shader.isSupported) return false;
            planMaterial = new Material(shader) { name = "Night atlas ink" };
            planMaterial.SetTexture("_DryBrush", dryBrush);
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

            if (panelCopy) UnityEngine.Object.Destroy(panelCopy);
            if (keycapCopy) UnityEngine.Object.Destroy(keycapCopy);
            if (ditheredPaper) UnityEngine.Object.Destroy(ditheredPaper);
            if (ditheredTerrain) UnityEngine.Object.Destroy(ditheredTerrain);
            if (paper) UnityEngine.Object.Destroy(paper);
            if (pageEdges) UnityEngine.Object.Destroy(pageEdges);
            plan = null; planMaterial = null; source = null;
        }
    }
}
