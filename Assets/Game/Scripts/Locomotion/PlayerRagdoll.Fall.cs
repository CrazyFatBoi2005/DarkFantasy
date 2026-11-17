using System;
using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.Net;
using DarkFantasy.Rendering;
using DarkFantasy.Skeleton;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    public partial class PlayerRagdoll
    {
        [Header("Dangerous falls")]
        [SerializeField, Min(0f)] private float fallWarningSpeed = 7f;
        [SerializeField, Min(0f)] private float fallRagdollSpeed = 12f;
        [SerializeField, Min(0f)] private float fallFieldOfViewGain = 5f;
        [SerializeField, Min(0f)] private float fallShakeDegrees = .35f;
        [SerializeField, Min(.01f)] private float fallCameraBlendSeconds = .25f;
        private readonly List<(Rigidbody bone, float damping, float spinDamping, float maxSpeed, bool gravity)> fallBones = new();
        private readonly RaycastHit[] fallGroundHits = new RaycastHit[12];
        private IDisposable fallInputLock, visibleFallingHead;
        private Coroutine fallRecovery;
        private float fallStarted, settledSince, requestedFallAt = float.NegativeInfinity;
        private float warningAmount, appliedFieldOfView, fallGravity, windTravel;
        private Vector3 fallViewOffset, fallViewHeading;
        private bool fallLanded;
        private Quaternion fallViewRotation;
        private Texture2D windStreak;

        public bool FallEnabled { get; set; }
        public bool FallActive { get; private set; }
        internal bool FallObserverShowsHead { get; private set; }
        public Vector3 FallVelocity => FallActive && physicsBones.Count > 0 && physicsBones[0]
            ? physicsBones[0].linearVelocity : Vector3.zero;
        private Vector3 FallRenderPelvis => physicsBones.Count > 0 && physicsBones[0]
            ? physicsBones[0].transform.position : transform.position;

        public static float FallWarningIntensity(float verticalSpeed, float warningSpeed, float ragdollSpeed)
            => Mathf.InverseLerp(warningSpeed, ragdollSpeed, -verticalSpeed);

        public static bool ShouldEnterFall(float verticalSpeed, float ragdollSpeed, bool grounded)
            => !grounded && float.IsFinite(verticalSpeed) && verticalSpeed <= -ragdollSpeed;

        internal bool CanBeginFall(Vector3 velocity) => FallEnabled && CanRagdoll && !Dead &&
            float.IsFinite(velocity.sqrMagnitude) && ShouldEnterFall(velocity.y, fallRagdollSpeed, false) &&
            (!TryGetComponent<SkeletonBody>(out var skeleton) || !skeleton.AshDead && skeleton.HasHead);

        internal void ObserveFall(Vector3 velocity)
        {
            if (!CanBeginFall(velocity)) return;
            if (TryGetComponent<NetPlayer>(out var net) && net.IsSpawned)
            {
                if (!net.IsOwner || Time.unscaledTime - requestedFallAt < .18f) return;
                requestedFallAt = Time.unscaledTime;
                net.ReportDangerousFall(velocity);
            }
            else BeginFall(velocity);
        }

        internal void BeginFall(Vector3 velocity)
        {
            if (!CanRagdoll || Dead || (TryGetComponent<SkeletonBody>(out var skeleton) && skeleton.AshDead)) return;
            var view = eyeCamera ? eyeCamera.transform : transform;
            var viewPosition = view.position;
            fallViewRotation = view.rotation;
            fallViewHeading = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            if (fallViewHeading.sqrMagnitude < .01f) fallViewHeading = transform.forward;
            fallGravity = mover is PlayerBodyMover walker ? walker.GravityMagnitude : -Physics.gravity.y;

            EnterRagdoll(velocity);
            FallActive = true;
            KnockedDown = true;
            fallStarted = Time.unscaledTime;
            fallLanded = false;
            settledSince = float.PositiveInfinity;
            fallViewOffset = viewPosition - FallRenderPelvis;
            var locks = GetComponent<PlayerActionLocks>() ?? gameObject.AddComponent<PlayerActionLocks>();
            fallInputLock = locks.Acquire();

            foreach (var bone in physicsBones)
            {
                if (!bone) continue;
                fallBones.Add((bone, bone.linearDamping, bone.angularDamping, bone.maxLinearVelocity, bone.useGravity));
                bone.linearDamping = 0f;
                bone.maxLinearVelocity = float.MaxValue;
                bone.useGravity = false;
                bone.linearVelocity = velocity;
            }

            if (ownsCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void FixedUpdate()
        {
            if (!FallActive || rising || fallLanded) return;
            if (FallVelocity.y > -2f && HasFallSupport())
            {
                // Do not keep waking the jointed body after contact. Restore gravity and damp its
                // landing motion so it can settle without losing any speed on the way down.
                fallLanded = true;
                foreach (var entry in fallBones)
                    if (entry.bone)
                    {
                        entry.bone.useGravity = true;
                        entry.bone.linearDamping = Mathf.Max(entry.damping, 1.8f);
                        entry.bone.angularDamping = Mathf.Max(entry.spinDamping, 3.5f);
                    }
                return;
            }
            foreach (var entry in fallBones)
                if (entry.bone && !entry.bone.isKinematic)
                    entry.bone.AddForce(Vector3.down * fallGravity, ForceMode.Acceleration);
        }

        private bool HasFallSupport()
        {
            int count = Physics.RaycastNonAlloc(PelvisPosition + Vector3.up * .12f, Vector3.down,
                fallGroundHits, .85f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (fallGroundHits[i].normal.y > .45f && !fallGroundHits[i].transform.IsChildOf(transform))
                    return true;
            return false;
        }

        private void TickFallRecovery()
        {
            if (rising) return;
            TryGetComponent<NetPlayer>(out var net);
            if (net && net.IsSpawned && !net.IsServer) return;
            if (!IsSettled(.65f, 1.25f)) { settledSince = float.PositiveInfinity; return; }
            if (float.IsPositiveInfinity(settledSince)) settledSince = Time.time;
            if (Time.time - settledSince < .2f || !recovery.TryFindPlacement(PelvisPosition, capsule, out var floor)) return;
            if (net && net.IsSpawned) net.ConfirmFallRecovery(floor);
            else BeginFallRecovery(floor);
        }

        internal void BeginFallRecovery(Vector3 placement)
        {
            if (!FallActive || rising) return;
            ShowFallingHead(false);
            fallRecovery = StartCoroutine(RiseRoutine(placement));
        }

        internal void CancelFallForDeath()
        {
            if (!FallActive) return;
            if (fallRecovery != null)
            {
                StopCoroutine(fallRecovery);
                recovery.CancelPlayback();
            }
            foreach (var bone in physicsBones)
            {
                if (!bone) continue;
                bone.isKinematic = true;
                foreach (var shape in bone.GetComponents<Collider>()) shape.enabled = false;
            }
            physicsRoot.SetActive(false);
            RestoreControl();
        }

        private void FinishFallPresentation()
        {
            if (!FallActive) return;
            foreach (var entry in fallBones)
                if (entry.bone)
                {
                    entry.bone.linearDamping = entry.damping;
                    entry.bone.angularDamping = entry.spinDamping;
                    entry.bone.maxLinearVelocity = entry.maxSpeed;
                    entry.bone.useGravity = entry.gravity;
                }
            fallBones.Clear();
            fallInputLock?.Dispose();
            fallInputLock = null;
            ShowFallingHead(false);
            fallRecovery = null;
            FallActive = false;
        }

        private void ShowFallingHead(bool visible)
        {
            if (FallObserverShowsHead == visible) return;
            FallObserverShowsHead = visible;
            if (visible) visibleFallingHead = GetComponent<HeadSelfHide>()?.ShowWholeBody();
            else
            {
                visibleFallingHead?.Dispose();
                visibleFallingHead = null;
            }
        }

        private void UpdateFallObserverCamera()
        {
            if (!ownsCursor || !eyeCamera || !eyeCamera.isActiveAndEnabled) return;
            // Follow the same interpolated pose that LateUpdate copies into the visible bones.
            var pelvis = FallRenderPelvis;
            var target = pelvis + Vector3.up * .35f;
            float t = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - fallStarted) / fallCameraBlendSeconds);
            var startPlanar = Vector3.ProjectOnPlane(fallViewOffset, Vector3.up);
            // Go around a shoulder; a direct retreat from the eye crosses the chest.
            float startYaw = startPlanar.sqrMagnitude > .0001f
                ? Vector3.SignedAngle(fallViewHeading, startPlanar, Vector3.up) : 0f;
            float yaw = Mathf.Lerp(startYaw, startYaw < 0f ? -180f : 180f, t);
            float radius = Mathf.Lerp(startPlanar.magnitude, 2.2f, 1f - (1f - t) * (1f - t));
            float height = Mathf.Lerp(fallViewOffset.y, .9f, t) + .65f * Mathf.Sin(t * Mathf.PI);
            var desired = pelvis + Quaternion.AngleAxis(yaw, Vector3.up) * fallViewHeading * radius + Vector3.up * height;
            var position = cameraClamp.ResolveFromSkull(transform, target, desired,
                CameraWallClamp.NearPlaneRadius(eyeCamera), Physics.DefaultRaycastLayers);
            var look = target - position;
            var rotation = look.sqrMagnitude > .0001f && Vector3.ProjectOnPlane(look, Vector3.up).sqrMagnitude > .001f
                ? Quaternion.LookRotation(look, Vector3.up) : Quaternion.LookRotation(fallViewHeading, Vector3.up);
            eyeCamera.transform.SetPositionAndRotation(position,
                Quaternion.Slerp(fallViewRotation, rotation, t) * FallCameraShake(.3f));
            ShowFallingHead(head && t > .35f && (position - head.position).sqrMagnitude > .55f * .55f);
        }

        internal Quaternion FallCameraShake(float scale = 1f)
        {
            if (warningAmount <= 0f || fallShakeDegrees <= 0f) return Quaternion.identity;
            var time = Time.unscaledTime;
            float strength = fallShakeDegrees * warningAmount * scale;
            return Quaternion.Euler(Mathf.Sin(time * 43f) * strength,
                Mathf.Sin(time * 57f + 1.2f) * strength, 0f);
        }

        private void TickFallWarning()
        {
            if (!eyeCamera || !GameplayView.IsGameplayView(eyeCamera)) { ResetFallWarning(); return; }
            var walker = mover as PlayerBodyMover;
            float vertical = 0f;
            if (FallActive && !rising && !fallLanded) vertical = FallVelocity.y;
            else if (FallEnabled && !Dead && walker && walker.isActiveAndEnabled && !walker.IsGrounded) vertical = walker.VerticalSpeed;
            float want = FallWarningIntensity(vertical, fallWarningSpeed, fallRagdollSpeed);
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
            FinishFallPresentation();
            ResetFallWarning();
            if (windStreak) Destroy(windStreak);
        }
    }
}
