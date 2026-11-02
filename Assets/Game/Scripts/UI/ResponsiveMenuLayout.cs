using UnityEngine;

namespace DarkFantasy.UI
{
    /// <summary>Uniformly fits the same composition within the current safe area.</summary>
    [DisallowMultipleComponent]
    public sealed class ResponsiveMenuLayout : MonoBehaviour
    {
        public RectTransform safeRoot;
        public RectTransform frame;
        public static readonly Vector2 DesignSize = new Vector2(1460f, 820f);
        Vector2 lastSize;
        Rect lastSafe;

        public static Rect NormalizedSafeArea(Rect safe, Vector2 screen)
        {
            if (screen.x <= 0f || screen.y <= 0f) return new Rect(0f, 0f, 1f, 1f);
            float x0 = Mathf.Clamp01(safe.xMin / screen.x);
            float y0 = Mathf.Clamp01(safe.yMin / screen.y);
            float x1 = Mathf.Clamp(safe.xMax / screen.x, x0, 1f);
            float y1 = Mathf.Clamp(safe.yMax / screen.y, y0, 1f);
            return Rect.MinMaxRect(x0, y0, x1, y1);
        }

        public static float FitScale(Vector2 available)
        {
            return Mathf.Max(0f, Mathf.Min(1f,
                Mathf.Min((available.x - 40f) / DesignSize.x, (available.y - 40f) / DesignSize.y)));
        }

        void LateUpdate()
        {
            Apply(new Vector2(Screen.width, Screen.height), Screen.safeArea);
        }

        public void Apply(Vector2 screen, Rect safe)
        {
            if (safeRoot == null || frame == null) return;
            var normalized = NormalizedSafeArea(safe, screen);
            if (screen != lastSize || safe != lastSafe)
            {
                safeRoot.anchorMin = normalized.min;
                safeRoot.anchorMax = normalized.max;
                safeRoot.offsetMin = safeRoot.offsetMax = Vector2.zero;
                lastSize = screen;
                lastSafe = safe;
            }
            frame.localScale = Vector3.one * FitScale(safeRoot.rect.size);
        }
    }
}
