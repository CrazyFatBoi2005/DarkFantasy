using System.Text;
using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Low-resolution live camera capture converted into actual Departure Mono characters.</summary>
    [DefaultExecutionOrder(300)]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.UI", sourceAssembly: "Assembly-CSharp", sourceClassName: "ZombiePortrait")]
    public sealed class PlayerPortrait : MonoBehaviour
    {
        const int Columns = 72;
        const int Rows = 52;
        const string Ramp = " .,:;irsXA253hMHGS#9B&@";
        [Header("Portrait")]
        [SerializeField, Range(4f, 20f), Tooltip("Pose capture rate while the menu is visible.")]
        private float capturesPerSecond = 12f;
        [SerializeField, Range(0.15f, 1f), Tooltip("Opacity of the ASCII body; menu labels keep their normal brightness.")]
        private float portraitOpacity = 0.45f;
        Text grid;
        Text caption;
        Text empty;
        string language = "en";
        Transform source;
        PortraitBodySnapshot snapshot;
        Camera captureCamera;
        RenderTexture target;
        Texture2D pixels;
        CommandBuffer command;
        float nextCapture;
        float revealedAt;
        bool preview;
        public Transform Source => source;
        public string Diagnostics => snapshot == null ? "no snapshot" : snapshot.Diagnostics + " glyphs=" + LastGlyphCount;
#if UNITY_EDITOR
        public byte[] DebugCapture() => pixels != null ? pixels.EncodeToPNG() : new byte[0];
#endif
        public int LastGlyphCount { get; private set; }
        public bool HasVisualResources => snapshot != null || target != null || captureCamera != null;
        public float RevealAge => Time.unscaledTime - revealedAt;

        public void Build()
        {
            var rect = GetComponent<RectTransform>();
            var border = new Color(0.17f, 0.145f, 0.105f);
            MenuUi.Panel(rect, "Portrait rule", new Vector2(490f, 1f), new Vector2(0f, -40f), border);
            caption = MenuUi.Label(rect, "Portrait caption", "", 22, new Vector2(490f, 36f), Vector2.zero, MenuUi.Gold);
            empty = MenuUi.Label(rect, "Portrait empty", "", 22, new Vector2(490f, 100f), new Vector2(0f, -210f), MenuUi.Muted);
            var holder = MenuUi.Rect("ASCII body", rect, new Vector2(490f, 550f), new Vector2(20f, -55f));
            grid = holder.gameObject.AddComponent<Text>();
            grid.font = MenuUi.Font;
            grid.fontSize = 11;
            grid.lineSpacing = 0.76f;
            var ink = MenuUi.Ivory;
            ink.a *= portraitOpacity;
            grid.color = ink;
            grid.supportRichText = false;
            grid.raycastTarget = false;
            grid.horizontalOverflow = HorizontalWrapMode.Overflow;
            grid.verticalOverflow = VerticalWrapMode.Overflow;
            SetLanguage(language);
        }

        public void SetLanguage(string code)
        {
            language = code;
            if (caption == null) return;
            caption.text = language == "ru" ? "> ТЕЛО" : "> BODY";
            empty.text = source == null
                ? (language == "ru" ? "Тело не обнаружено.\n\nОжидание подключения..." : "Body not detected.\n\nWaiting for connection...") : "";
        }

        void LateUpdate()
        {
            if (preview || grid == null) return;
            var local = NetPlayer.Local;
            var desired = local != null && local.IsSpawned ? local.transform : null;
            if (desired != source) Bind(desired);
            if (source == null || Time.unscaledTime < nextCapture) return;
            nextCapture = Time.unscaledTime + 1f / capturesPerSecond;
            Capture(Mathf.Clamp01(RevealAge / 2.5f));
        }

        public void Bind(Transform body)
        {
            Release();
            source = body;
            revealedAt = Time.unscaledTime;
            nextCapture = 0f;
            SetLanguage(language);
            if (body == null) return;
            var shader = Resources.Load<Shader>("PortraitCapture");
            if (shader == null) { Debug.LogError("Portrait capture shader missing.", this); return; }
            snapshot = new PortraitBodySnapshot(body, shader);
            var cameraObject = new GameObject("Menu portrait camera") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) DontDestroyOnLoad(cameraObject);
            captureCamera = cameraObject.AddComponent<Camera>();
            captureCamera.enabled = false;
            captureCamera.orthographic = true;
            captureCamera.nearClipPlane = 0.01f;
            captureCamera.farClipPlane = 100f;
            target = new RenderTexture(Columns, Rows, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                { name = "Menu portrait capture", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
            target.Create();
            pixels = new Texture2D(Columns, Rows, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave };
            command = new CommandBuffer { name = "Player portrait only" };
        }

        public void RenderPreview(Transform body)
        {
            preview = true;
            if (source != body) Bind(body);
            Capture(1f);
        }

        #if UNITY_EDITOR
        public void CaptureReviewFrame(float time) => Capture(1f, time);
#endif

        void Capture(float reveal, float phase = -1f)
        {
            if (snapshot == null || captureCamera == null) return;
            float motionTime = phase >= 0f ? phase : Time.unscaledTime;
            snapshot.Sync(motionTime);
            if (!snapshot.HasGeometry) { grid.text = ""; LastGlyphCount = 0; return; }
            var bounds = snapshot.Bounds;
            // Fit the animated head's projected bounds, including its depth during turns.
            var subject = snapshot.HeadBounds;
            var center = subject.center;
            captureCamera.aspect = Columns * 0.65f / Rows;
            captureCamera.farClipPlane = Mathf.Max(100f, bounds.size.y * 8f);
            float angle = Mathf.PI + (preview ? 0.15f : 0.15f + Mathf.Sin(motionTime * 0.9f) * 0.32f);
            captureCamera.transform.position = center + new Vector3(Mathf.Sin(angle), 0.05f, Mathf.Cos(angle)) * Mathf.Max(2f, bounds.size.y * 2f);
            captureCamera.transform.LookAt(center);
            float fit = 0.05f;
            for (int corner = 0; corner < 8; corner++)
            {
                var point = subject.center + Vector3.Scale(subject.extents, new Vector3(
                    (corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                var projected = captureCamera.transform.InverseTransformPoint(point);
                fit = Mathf.Max(fit, Mathf.Abs(projected.y), Mathf.Abs(projected.x) / captureCamera.aspect);
            }
            captureCamera.orthographicSize = fit * 1.18f;
            command.Clear();
            command.SetRenderTarget(target);
            command.SetViewport(new Rect(0, 0, Columns, Rows));
            command.ClearRenderTarget(true, true, Color.clear, SystemInfo.usesReversedZBuffer ? 0f : 1f);
            snapshot.Draw(command, GL.GetGPUProjectionMatrix(captureCamera.projectionMatrix, true) * captureCamera.worldToCameraMatrix);
            Graphics.ExecuteCommandBuffer(command);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Columns, Rows), 0, 0);
                var data = pixels.GetRawTextureData<Color32>();
                var result = new StringBuilder((Columns + 1) * Rows);
                LastGlyphCount = 0;
                for (int row = 0; row < Rows; row++)
                {
                    for (int col = 0; col < Columns; col++)
                    {
                        char glyph = Glyph(data[(Rows - row - 1) * Columns + col]);
                        if (glyph != ' ') LastGlyphCount++;
                        result.Append((row * Columns + col) / (float)(Rows * Columns) <= reveal ? glyph : ' ');
                    }
                    if (row < Rows - 1) result.Append('\n');
                }
                grid.text = result.ToString();
            }
            finally { RenderTexture.active = previous; }
        }

        public static char Glyph(Color32 pixel)
        {
            if (pixel.a < 32) return ' ';
            float luma = (pixel.r * 0.299f + pixel.g * 0.587f + pixel.b * 0.114f) / 255f;
            float tone = Mathf.Pow(Mathf.Clamp01(luma * 2.4f), 0.60f);
            return Ramp[Mathf.Clamp(Mathf.RoundToInt(tone * (Ramp.Length - 1)), 1, Ramp.Length - 1)];
        }

        void OnDisable() => Release();
        void OnDestroy() => Release();
        void Release()
        {
            snapshot?.Dispose(); snapshot = null;
            command?.Release(); command = null;
            if (captureCamera != null) PortraitBodySnapshot.Destroy(captureCamera.gameObject);
            captureCamera = null;
            if (target != null) { target.Release(); PortraitBodySnapshot.Destroy(target); }
            target = null;
            PortraitBodySnapshot.Destroy(pixels); pixels = null;
            source = null;
            LastGlyphCount = 0;
            if (grid != null) grid.text = "";
        }
    }
}
