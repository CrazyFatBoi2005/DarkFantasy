using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Small open palm drawn over the rendered view, including the ASCII effect.</summary>
    internal sealed class ItemHandCursor : System.IDisposable
    {
        private readonly Texture2D texture;

        public ItemHandCursor()
        {
            const int size = 128;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Item hand cursor",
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
                float distance = Silhouette(p);
                Color color = Color.Lerp(edge, ivory, Mathf.Clamp01((-distance - 0.012f) * size));
                color.a = Mathf.Clamp01(0.5f - distance * size);
                pixels[y * size + x] = color;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
        }

        private static float Silhouette(Vector2 p)
        {
            // Four distinct fingers, palm, a splayed thumb, and a short wrist.
            float d = Capsule(p, new Vector2(.35f, .47f), new Vector2(.35f, .77f), .047f);
            d = Mathf.Min(d, Capsule(p, new Vector2(.47f, .50f), new Vector2(.47f, .87f), .048f));
            d = Mathf.Min(d, Capsule(p, new Vector2(.59f, .49f), new Vector2(.59f, .82f), .047f));
            d = Mathf.Min(d, Capsule(p, new Vector2(.70f, .46f), new Vector2(.70f, .71f), .043f));
            d = Mathf.Min(d, Capsule(p, new Vector2(.39f, .37f), new Vector2(.26f, .52f), .070f));
            Vector2 q = new Vector2(Mathf.Abs(p.x - .52f), Mathf.Abs(p.y - .40f)) - new Vector2(.14f, .10f);
            float palm = new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude
                + Mathf.Min(Mathf.Max(q.x, q.y), 0) - .075f;
            d = Mathf.Min(d, palm);
            return Mathf.Min(d, Capsule(p, new Vector2(.52f, .16f), new Vector2(.52f, .29f), .105f));
        }

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float radius)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - a - ab * t).magnitude - radius;
        }

        public void Draw(Rect viewport)
        {
            float size = Mathf.Clamp(36f * viewport.height / 1080f, 24f, 64f);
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
