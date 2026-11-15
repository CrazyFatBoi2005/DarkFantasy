using System;
using UnityEngine;

namespace DarkFantasy.Map
{
    internal sealed class MapScreenArt : IDisposable
    {
        private Material planMaterial;
        private RenderTexture plan;
        private Texture source;
        private readonly Texture2D[] buttonArt = new Texture2D[3];
        internal GUIStyle Title { get; }
        internal GUIStyle Caption { get; }
        internal GUIStyle Marker { get; }
        internal GUIStyle Button { get; }
        internal GUIStyle SelectedButton { get; }
        internal MapScreenArt()
        {
            var font = Resources.Load<Font>("Fonts/DepartureMono-Regular");
            var ink = new Color32(241, 230, 204, 255);
            var ash = new Color32(189, 186, 169, 255);
            Title = new GUIStyle(GUI.skin.label) { font = font, fontSize = 24, fontStyle = FontStyle.Normal };
            Title.normal.textColor = ink;
            Caption = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13 }; Caption.normal.textColor = ash;
            Marker = new GUIStyle(GUI.skin.label) { font = font, fontSize = 13 }; Marker.normal.textColor = ink;
            buttonArt[0] = FlatButton(new Color32(18, 21, 29, 255));
            buttonArt[1] = FlatButton(new Color32(35, 38, 47, 255));
            buttonArt[2] = FlatButton(new Color32(66, 67, 72, 255));
            Button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 13,
                padding = new RectOffset(7, 7, 4, 4), border = new RectOffset(1, 1, 1, 1) };
            Button.normal.background = buttonArt[0]; Button.normal.textColor = ash;
            Button.hover.background = buttonArt[1]; Button.hover.textColor = ink;
            Button.active.background = buttonArt[2]; Button.active.textColor = ink;
            Button.onNormal.background = buttonArt[1]; Button.onNormal.textColor = ink;
            Button.onHover.background = buttonArt[2]; Button.onHover.textColor = ink;
            Button.onActive.background = buttonArt[2]; Button.onActive.textColor = ink;
            SelectedButton = new GUIStyle(Button);
            SelectedButton.normal.background = buttonArt[1]; SelectedButton.normal.textColor = ink;
        }
        private static Texture2D FlatButton(Color32 fill)
        {
            var texture = new Texture2D(3, 3, TextureFormat.RGBA32, false)
                { name = "Atlas button", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[9];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = i == 4 ? fill : new Color32(66, 67, 72, 255);
            texture.SetPixels32(pixels); texture.Apply(false);
            return texture;
        }
        internal void DrawBackground()
        {
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color32(18, 21, 29, 255));
            Fill(new Rect(29, 128, Screen.width - 58, Screen.height - 187), new Color32(66, 67, 72, 255));
            Fill(new Rect(30, 129, Screen.width - 60, Screen.height - 189), new Color32(5, 6, 9, 255));
            Fill(new Rect(30, Screen.height - 55, Screen.width - 60, 1), new Color32(66, 67, 72, 255));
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
