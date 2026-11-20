using UnityEngine;

namespace DarkFantasy.UI
{
    internal static class ControlHintArt
    {
        private static GUIStyle caption;

        // Temporary line icons; replace the drawing here when the final HUD art is approved.
        internal static void Draw(Rect rect, string key, string label, bool microphone = false, bool muted = false)
        {
            if (caption == null) caption = new GUIStyle(GUI.skin.label)
            { fontSize = 13, alignment = TextAnchor.MiddleLeft, normal = { textColor = AshenUi.Bone } };
            Color color = GUI.color;
            GUI.color = AshenUi.Panel;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.BeginGroup(new Rect(rect.x + 7, rect.y + (rect.height - 26) / 2, 26, 26));
            GUI.color = AshenUi.Bone;
            if (microphone)
            {
                GUI.DrawTexture(new Rect(10, 3, 6, 12), Texture2D.whiteTexture);
                Line(new Vector2(6, 11), new Vector2(6, 18));
                Line(new Vector2(20, 11), new Vector2(20, 18));
                Line(new Vector2(6, 18), new Vector2(20, 18));
                Line(new Vector2(13, 18), new Vector2(13, 23));
                Line(new Vector2(8, 23), new Vector2(18, 23));
                if (muted) Line(new Vector2(3, 24), new Vector2(23, 2));
            }
            else
            {
                Line(new Vector2(3, 5), new Vector2(10, 2));
                Line(new Vector2(10, 2), new Vector2(17, 5));
                Line(new Vector2(17, 5), new Vector2(24, 2));
                Line(new Vector2(3, 23), new Vector2(10, 20));
                Line(new Vector2(10, 20), new Vector2(17, 23));
                Line(new Vector2(17, 23), new Vector2(24, 20));
                Line(new Vector2(3, 5), new Vector2(3, 23));
                Line(new Vector2(10, 2), new Vector2(10, 20));
                Line(new Vector2(17, 5), new Vector2(17, 23));
                Line(new Vector2(24, 2), new Vector2(24, 20));
            }
            GUI.EndGroup();
            GUI.color = color;
            GUI.Label(new Rect(rect.x + 40, rect.y, rect.width - 44, rect.height), key + "  " + label, caption);
        }

        private static void Line(Vector2 from, Vector2 to)
        {
            Matrix4x4 matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg, from);
            GUI.DrawTexture(new Rect(from.x, from.y, Vector2.Distance(from, to), 1.5f), Texture2D.whiteTexture);
            GUI.matrix = matrix;
        }
    }
}
