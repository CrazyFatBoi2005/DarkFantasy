using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Conditional interaction dot drawn over the rendered view, independently of world postprocessing.</summary>
    internal sealed class ItemHandCursor : System.IDisposable
    {
        private readonly Texture2D texture;

        public ItemHandCursor()
        {
            const int size = 128;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Interaction dot",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            Color ivory = new Color(0.94f, 0.91f, 0.81f);
            Color edge = new Color(0.08f, 0.065f, 0.05f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float distance = (p-new Vector2(.5f,.5f)).magnitude-.36f;
                Color color = Color.Lerp(edge, ivory, Mathf.Clamp01((-distance - 0.012f) * size));
                color.a = Mathf.Clamp01(0.5f - distance * size);
                pixels[y * size + x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
        }

        public void Draw(Rect viewport)
        {
            float size = Mathf.Clamp(7f * viewport.height / 1080f, 5f, 10f);
            var rect = new Rect(viewport.center.x - size * .5f,
                Screen.height - viewport.center.y - size * .5f, size, size);
            Color previous = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);
            GUI.color = previous;
        }

        public void Dispose()
        {
            if (Application.isPlaying) Object.Destroy(texture);
            else Object.DestroyImmediate(texture);
        }
    }
}
