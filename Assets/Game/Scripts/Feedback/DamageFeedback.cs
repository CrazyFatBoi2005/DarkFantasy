using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Feedback
{
    /// <summary>Local response to a confirmed health loss, displayed above the world and below the gameplay HUD.</summary>
    [DisallowMultipleComponent]
    public sealed class DamageFeedback : MonoBehaviour
    {
        [Header("Damage response")]
        [SerializeField, Min(.05f)] private float flashSeconds = .42f;
        [SerializeField] private Color edgeTint = new Color32(160, 10, 21, 153);
        [SerializeField, Range(0f, 1f)] private float shakeStrength = .47f;

        private Camera view;
        private RawImage overlay;
        private Texture2D mask;
        private float startedAt;

        public static void Play(Camera camera)
        {
            if (!GameplayView.IsGameplayView(camera)) return;
            var feedback = camera.GetComponent<DamageFeedback>();
            if (!feedback) feedback = camera.gameObject.AddComponent<DamageFeedback>();
            feedback.Begin(camera);
        }

        private void Begin(Camera camera)
        {
            view = camera;
            if (!overlay) BuildOverlay();
            startedAt = Time.unscaledTime;
            enabled = true;
            ApplyTint(1f);
            overlay.enabled = true;
            CameraShake.Impulse(view, shakeStrength);
        }

        private void Update()
        {
            float strength = HeadImpactFeedback.Envelope(Time.unscaledTime - startedAt, flashSeconds);
            if (strength <= 0f || !GameplayView.IsGameplayView(view))
            {
                enabled = false;
                return;
            }
            ApplyTint(strength);
        }

        private void ApplyTint(float strength)
        {
            Color color = edgeTint;
            color.a *= strength;
            overlay.color = color;
        }

        private void BuildOverlay()
        {
            var root = new GameObject("Damage vignette canvas", typeof(RectTransform), typeof(Canvas))
            {
                hideFlags = HideFlags.DontSave
            };
            root.transform.SetParent(transform, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.targetDisplay = view.targetDisplay;

            var image = new GameObject("Damage vignette", typeof(RectTransform), typeof(RawImage));
            image.transform.SetParent(root.transform, false);
            overlay = image.GetComponent<RawImage>();
            overlay.raycastTarget = false;
            overlay.rectTransform.anchorMin = Vector2.zero;
            overlay.rectTransform.anchorMax = Vector2.one;
            overlay.rectTransform.offsetMin = overlay.rectTransform.offsetMax = Vector2.zero;
            overlay.texture = mask = CreateMask();
        }

        private static Texture2D CreateMask()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true)
            {
                name = "Damage vignette mask",
                hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var delta = new Vector2(x, y) * (2f / (size - 1)) - Vector2.one;
                    float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1.18f, delta.magnitude));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * Mathf.Lerp(.06f, 1f, edge)));
                }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnDisable()
        {
            if (overlay) overlay.enabled = false;
        }

        private void OnDestroy()
        {
            if (overlay) Destroy(overlay.transform.parent.gameObject);
            if (mask) Destroy(mask);
        }
    }
}
