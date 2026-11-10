using UnityEngine;

namespace DarkFantasy.UI
{
    /// <summary>Unscaled opening motion; resize the sliced frame, never stretch the text.</summary>
    [DisallowMultipleComponent]
    public sealed class PixelPanelReveal : MonoBehaviour
    {
        [SerializeField] private RectTransform background;
        [SerializeField] private CanvasGroup content;
        [SerializeField, Min(.01f), Tooltip("Opening duration in real seconds, independent of game pause.")]
        private float duration = .38f;
        [SerializeField, Min(0), Tooltip("Drop distance in UI grid pixels.")]
        private float drop = 28;
        [SerializeField, Tooltip("Skip motion while retaining the final panel appearance.")]
        private bool reducedMotion;
        private RectTransform root;
        private Vector2 home, size;
        private float started;
        private bool initialized, playing;
        public bool IsPlaying => playing;
        public void Configure(RectTransform frame, CanvasGroup body)
        {
            background = frame;
            content = body;
            initialized = false;
            Play();
        }
        private void OnEnable() { if (background != null && content != null) Play(); }
        private void OnDisable() { if (initialized) Apply(1); playing = false; }
        public void Play()
        {
            if (background == null || content == null) return;
            if (!initialized || !playing)
            {
                root = (RectTransform)transform;
                home = root.anchoredPosition;
                size = root.rect.size;
                initialized = true;
            }
            started = Time.unscaledTime;
            playing = !reducedMotion;
            Apply(reducedMotion ? 1 : 0);
        }
        private void Update()
        {
            if (!playing) return;
            float t = Mathf.Clamp01((Time.unscaledTime - started) / Mathf.Max(.01f, duration));
            Apply(t);
            if (t >= 1) playing = false;
        }
        // x/y = frame proportions, z = remaining drop, w = content alpha.
        public static Vector4 Evaluate(float t)
        {
            t = Mathf.Clamp01(t);
            Vector4 a, b;
            float u;
            if (t < .45f) { a = new Vector4(.94f,.65f,1,0); b = new Vector4(.98f,1.06f,-.08f,0); u = t / .45f; }
            else if (t < .75f) { a = new Vector4(.98f,1.06f,-.08f,0); b = new Vector4(1.015f,.98f,.025f,.8f); u = (t-.45f)/.3f; }
            else { a = new Vector4(1.015f,.98f,.025f,.8f); b = new Vector4(1,1,0,1); u = (t-.75f)/.25f; }
            return Vector4.LerpUnclamped(a,b,Mathf.SmoothStep(0,1,u));
        }
        private void Apply(float t)
        {
            Vector4 p = Evaluate(t);
            root.anchoredPosition = home + new Vector2(0, Mathf.Round(drop*p.z));
            background.sizeDelta = new Vector2(Mathf.Round(size.x*p.x), Mathf.Round(size.y*p.y));
            content.alpha = p.w;
            content.interactable = t >= 1;
            content.blocksRaycasts = t >= 1;
        }
#if UNITY_EDITOR
        public void PreviewAt(float normalizedTime) { if (initialized) Apply(normalizedTime); }
#endif
    }
}
