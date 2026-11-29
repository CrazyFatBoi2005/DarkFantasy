using DarkFantasy.Rendering;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    public partial class PlayerRagdoll
    {
        [Header("Fall feedback")]
        [SerializeField, Min(0f)] private float fallWarningSpeed = 7f;
        [SerializeField, Min(0f)] private float fullFallFeedbackSpeed = 12f;
        [SerializeField, Min(0f)] private float fallFieldOfViewGain = 5f;
        [SerializeField, Min(0f)] private float fallShakeDegrees = .35f;
        private float warningAmount, appliedFieldOfView, windTravel;
        private Texture2D windStreak;

        public static float FallWarningIntensity(float verticalSpeed, float warningSpeed, float fullEffectSpeed)
            => Mathf.InverseLerp(warningSpeed, fullEffectSpeed, -verticalSpeed);

        internal float EvaluateFallFeedback(float verticalSpeed)
            => FallWarningIntensity(verticalSpeed, fallWarningSpeed, fullFallFeedbackSpeed);

        internal Quaternion FallCameraShake()
        {
            if (warningAmount <= 0f || fallShakeDegrees <= 0f) return Quaternion.identity;
            var time = Time.unscaledTime;
            float strength = fallShakeDegrees * warningAmount;
            return Quaternion.Euler(Mathf.Sin(time * 43f) * strength,
                Mathf.Sin(time * 57f + 1.2f) * strength, 0f);
        }

        private void TickFallWarning()
        {
            if (!eyeCamera || !GameplayView.IsGameplayView(eyeCamera)) { ResetFallWarning(); return; }
            var walker = mover as PlayerBodyMover;
            float vertical = 0f;
            if (!Dead && walker && walker.isActiveAndEnabled && !walker.IsGrounded) vertical = walker.VerticalSpeed;
            float want = EvaluateFallFeedback(vertical);
            warningAmount = Mathf.MoveTowards(warningAmount, want, Time.unscaledDeltaTime / (want > warningAmount ? .12f : .2f));
            windTravel = Mathf.Repeat(windTravel + Time.unscaledDeltaTime * (.75f + .65f * warningAmount), 4f);
            eyeCamera.fieldOfView -= appliedFieldOfView;
            appliedFieldOfView = warningAmount * fallFieldOfViewGain;
            eyeCamera.fieldOfView += appliedFieldOfView;
        }

        private void ResetFallWarning()
        {
            if (eyeCamera && appliedFieldOfView != 0f) eyeCamera.fieldOfView -= appliedFieldOfView;
            appliedFieldOfView = warningAmount = 0f;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || warningAmount < .01f ||
                !GameplayView.IsGameplayView(eyeCamera)) return;
            if (!windStreak)
            {
                windStreak = new Texture2D(9, 48, TextureFormat.RGBA32, false)
                    { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < windStreak.height; y++)
                    for (int x = 0; x < windStreak.width; x++)
                    {
                        float along = (float)y / (windStreak.height - 1);
                        float tip = Mathf.Sin(Mathf.PI * along) * Mathf.Lerp(1.3f, .55f, along);
                        float distance = Mathf.Abs(2f * x / (windStreak.width - 1) - 1f);
                        float feather = Mathf.Clamp01(1f - distance / Mathf.Max(.01f, tip));
                        windStreak.SetPixel(x, y, new Color(1, 1, 1, tip * feather * feather));
                    }
                windStreak.Apply(false, true);
            }
            var oldColor = GUI.color;
            var oldMatrix = GUI.matrix;
            // The scene camera renders into a small pixel-art target. The overlay uses the presented viewport.
            var viewport = eyeCamera.rect;
            var size = new Vector2(viewport.width * Screen.width, viewport.height * Screen.height);
            var centre = size * .5f;
            GUI.BeginGroup(new Rect(viewport.xMin * Screen.width, (1f - viewport.yMax) * Screen.height, size.x, size.y));
            const int streaksPerEdge = 6;
            for (int i = 0; i < 4 * streaksPerEdge; i++)
            {
                int side = i / streaksPerEdge;
                int lane = i % streaksPerEdge;
                float seed = Mathf.Repeat(.17f + i * .619f, 1f);
                float along = Mathf.Lerp(-1f, 1f, (lane + .22f + .56f * seed) / streaksPerEdge);
                bool verticalEdge = side < 2;
                float sign = side % 2 == 0 ? -1f : 1f;
                var edge = Vector2.Scale(verticalEdge ? new Vector2(sign, along) : new Vector2(along, sign), centre);
                float distance = edge.magnitude;
                // Space the lifetimes on each edge so a whole side never fades out at once.
                float phase = Mathf.Repeat(windTravel + (float)lane / streaksPerEdge + side * .071f, 1f);
                // The rays point away from the centre, but their visible segments belong at the margins.
                float head = Mathf.Lerp(.86f, 1.14f, phase * phase);
                float tail = Mathf.Max(.80f, head - Mathf.Lerp(.10f, .25f, warningAmount) * (.70f + .60f * seed));
                float visibleHead = Mathf.Min(head, 1f);
                if (visibleHead <= tail) continue;
                float fade = Mathf.SmoothStep(0f, 1f, phase / .17f) * Mathf.SmoothStep(0f, 1f, (1f - phase) / .20f);
                float lineWidth = Mathf.Max(3f, size.y * (.009f + .014f * seed) * Mathf.Lerp(.65f, 1f, phase));
                float opacity = (verticalEdge ? .50f : .34f) + .18f * seed;
                GUI.color = new Color(.77f, .74f, .68f, opacity * warningAmount * fade);
                // Keep the unrotated quad at its visible position so IMGUI doesn't cull side rays before rotation.
                var midpoint = centre + edge * ((tail + visibleHead) * .5f);
                float length = (visibleHead - tail) * distance;
                GUIUtility.RotateAroundPivot(Mathf.Atan2(-edge.x, edge.y) * Mathf.Rad2Deg, midpoint);
                GUI.DrawTexture(new Rect(midpoint.x - lineWidth * .5f, midpoint.y - length * .5f,
                    lineWidth, length), windStreak);
                GUI.matrix = oldMatrix;
            }
            GUI.EndGroup();
            GUI.color = oldColor;
        }

        private void OnDisable()
        {
            EndCaptureDrag();
            ResetFallWarning();
            if (windStreak) Destroy(windStreak);
        }
    }
}
