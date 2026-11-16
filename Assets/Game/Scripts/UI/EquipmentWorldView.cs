using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkFantasy.UI
{
    [DefaultExecutionOrder(400), DisallowMultipleComponent]
    public sealed class EquipmentWorldView : MonoBehaviour
    {
        [Header("World render")]
        [SerializeField, Range(112, 720)] private int worldHeight = 224;
        [SerializeField, Range(20f, 60f)] private float fieldOfView = 35f;
        [SerializeField, Range(40f, 95f)] private float maximumFieldOfView = 75f;
        [Header("Framing")]
        [SerializeField, Range(.2f, .6f), Tooltip("Fraction of the full frame visible between the equipment panels.")]
        private float centerFraction = .34f;
        [SerializeField, Range(1f, 1.5f)] private float framingMargin = 1.06f;
        [SerializeField, Range(.55f, .95f), Tooltip("Vertical screen area reserved for the character between the heading and footer.")]
        private float verticalFraction = .86f;
        [SerializeField, Range(-60f, 60f)] private float frontAngle;
        [SerializeField, Range(-.2f, .4f)] private float elevation = .08f;
        [SerializeField, Min(.01f), Tooltip("Unscaled response time of the inventory focus camera; independent of animation pose sampling.")]
        private float focusResponse = .085f;
        [Header("Walls")]
        [SerializeField, Min(.02f)] private float clearanceRadius = .12f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        private static readonly float[] AngleOffsets = { 0f };
        private readonly CameraWallClamp wallClamp = new CameraWallClamp();
        private Transform subject;
        private Camera source, capture;
        private RenderTexture texture;
        private IDisposable headLease, fogLease;
        private int originalMask;
        private bool ownsMask, opened, reframe;
        private float subjectViewportX = .5f;
        private float subjectViewportWidth;
        private Vector3 localCenter, extent;
        private Renderer[] subjectRenderers;
        private Action<Texture> present;
        private Action invalidated;
        private EquipmentHudCell? focus;
        private Animator model;
        private ItemHands hands;
        private EquipmentPresentationPose presentationPose;
        private Vector3 displayedCenter, displayedExtent;
        private bool poseSeeded;
        private Func<HumanBodyBones, Vector3?> locateBone;
        private Bounds standingBounds;
        private bool boundsReady;
        private int boundsRevision = -1;
        public bool IsOpen => opened;
        public bool HasStandingPresentation => presentationPose != null && presentationPose.IsStanding;
        public EquipmentHudCell? Focus => focus;
        public Camera CaptureCamera => capture;
        public Camera SourceCamera => source;
        public RenderTexture Texture => texture;

        public bool Open(Transform player, Camera eye, Action<Texture> onTexture, Action onInvalidated)
        {
            Close();
            if (!isActiveAndEnabled || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return false;
            if (player == null || eye == null || !eye.isActiveAndEnabled ||
                !eye.transform.IsChildOf(player) || eye.cullingMask == 0) return false;
            var network = player.GetComponent<NetPlayer>();
            if (network != null && (!network.IsSpawned || !network.IsOwner)) return false;
            subject = player; source = eye; present = onTexture; invalidated = onInvalidated;
            originalMask = eye.cullingMask;
            try
            {
                model = player.GetComponentInChildren<Animator>(); hands = player.GetComponent<ItemHands>();
                presentationPose = new EquipmentPresentationPose(player);
                boundsReady = false; boundsRevision = -1;
                locateBone = LocateBone; poseSeeded = false; focus = null;
                var root = new GameObject("Equipment world camera") { hideFlags = HideFlags.DontSave };
                capture = root.AddComponent<Camera>();
                if (player.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(root, player.gameObject.scene);
                capture.enabled = false;
                capture.CopyFrom(eye);
                capture.cameraType = CameraType.Game;
                capture.tag = "Untagged";
                capture.targetDisplay = eye.targetDisplay;
                capture.depth = eye.depth - 10f;
                capture.rect = new Rect(0, 0, 1, 1);
                capture.orthographic = false;
                capture.usePhysicalProperties = false;
                capture.allowDynamicResolution = false;
                capture.allowMSAA = false;
                capture.nearClipPlane = .04f;
                capture.cullingMask = originalMask;
                // The first-person eye may exclude a separate skull layer; the body view needs it.
                foreach (var renderer in player.GetComponentsInChildren<Renderer>(true))
                    capture.cullingMask |= 1 << renderer.gameObject.layer;
                capture.clearFlags = eye.clearFlags == CameraClearFlags.SolidColor
                    ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
                var additional = capture.GetUniversalAdditionalCameraData();
                if (eye.TryGetComponent<UniversalAdditionalCameraData>(out var original))
                {
                    // URP's renderer index is serialized but has no public getter.
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original), additional);
                    additional.volumeTrigger = original.volumeTrigger != null ? original.volumeTrigger : eye.transform;
                }
                additional.renderType = CameraRenderType.Base;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                    additional.cameraStack?.Clear();
                if (eye.TryGetComponent<Skybox>(out var sky) && sky.enabled && sky.material != null)
                    root.AddComponent<Skybox>().material = sky.material;
                var selfHide = player.GetComponent<HeadSelfHide>();
                if (selfHide != null && selfHide.isActiveAndEnabled) headLease = selfHide.ShowWholeBody();
                fogLease = FogController.RegisterCameraView(capture, eye);
                opened = true;
                reframe = true;
                if (!EnsureTarget()) { Close(); return false; }
                UpdatePose();
                // Keep the eye logically alive for ragdoll/ownership, without a second world draw.
                eye.cullingMask = 0;
                ownsMask = true;
                RenderPipelineManager.beginCameraRendering += BeginRender;
                RenderPipelineManager.endCameraRendering += Rendered;
                capture.enabled = true;
                return true;
            }
            catch
            {
                // Failed setup must never leave the player looking through a masked eye.
                Close();
                throw;
            }
        }

        public void Reframe() => reframe = true;
        public void SetSubjectViewport(float x, float width = -1)
        {
            subjectViewportX = Mathf.Clamp(x, .2f, .8f);
            subjectViewportWidth = width > 0 ? Mathf.Clamp(width, .1f, .4f) : centerFraction;
        }
        public void SetFocus(EquipmentHudCell? cell)
            => focus = cell.HasValue && EquipmentHudLayout.IsValid(cell.Value) ? cell : null;

        private Vector3? LocateBone(HumanBodyBones bone)
        {
            var value = CharacterBones.Resolve(model, bone);
            return value ? value.position : (Vector3?)null;
        }

        private bool EnsureTarget()
        {
            int height = Mathf.Clamp(worldHeight, 112, 720);
            float aspect = Mathf.Max(1, Screen.width) / (float)Mathf.Max(1, Screen.height);
            int width = Mathf.Clamp(Mathf.RoundToInt(height * aspect), 128, 4096);
            if (texture != null && texture.width == width && texture.height == height) return true;
            if (texture != null) { present?.Invoke(null); capture.targetTexture = null; texture.Release(); DestroyOwned(texture); }
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Equipment live world", hideFlags = HideFlags.DontSave,
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp,
                antiAliasing = 1, useDynamicScale = false
            };
            if (!texture.Create()) return false;
            capture.targetTexture = texture;
            capture.aspect = width / (float)height;
            reframe = true;
            return true;
        }

        private bool Available()
        {
            if (subject == null || !subject.gameObject.activeInHierarchy || source == null || !source.isActiveAndEnabled ||
                !source.transform.IsChildOf(subject)) return false;
            var network = subject.GetComponent<NetPlayer>();
            if (network != null && (!network.IsSpawned || !network.IsOwner || network.Caught || network.Escaped)) return false;
            var body = subject.GetComponentInChildren<PlayerRagdoll>();
            return body == null || (!body.Dead && !body.KnockedDown && !body.Rising);
        }

        private void LateUpdate()
        {
            if (!opened) return;
            if (!Available() || capture == null || !EnsureTarget())
            {
                Invalidate();
                return;
            }
            UpdatePose();
        }

        private void UpdatePose()
        {
            try { presentationPose?.Apply(); UpdateFramingPose(); }
            finally { presentationPose?.Restore(); }
        }

        private void UpdateFramingPose()
        {
            if (reframe)
            {
                var renderers = new HashSet<Renderer>(subject.GetComponentsInChildren<Renderer>(true));
                var skeleton = subject.GetComponent<SkeletonBody>();
                if (skeleton && skeleton.World)
                    foreach (var part in skeleton.World.Parts)
                        if (part && part.Location == PartLocation.Installed && part.Target == skeleton.BodyId)
                            foreach (var renderer in part.GetComponentsInChildren<Renderer>(true)) renderers.Add(renderer);
                renderers.RemoveWhere(renderer => !BelongsToSubject(renderer, subject, skeleton, ~0));
                bool changed = subjectRenderers == null || subjectRenderers.Length != renderers.Count;
                if (!changed) foreach (var renderer in subjectRenderers) if (!renderers.Contains(renderer)) { changed = true; break; }
                if (changed) boundsReady = false;
                subjectRenderers = new Renderer[renderers.Count]; renderers.CopyTo(subjectRenderers);
                foreach (var renderer in subjectRenderers) if (renderer) capture.cullingMask |= 1 << renderer.gameObject.layer;
                reframe = false;
            }
            if (!boundsReady || boundsRevision != presentationPose.Revision)
            {
                if (TryGetSubjectBounds(subject, subjectRenderers, capture.cullingMask, out var bodyBounds))
                    standingBounds = TransformBounds(bodyBounds, subject.worldToLocalMatrix);
                else
                {
                    var capsule = subject.GetComponent<CharacterController>();
                    standingBounds = capsule ? TransformBounds(capsule.bounds, subject.worldToLocalMatrix)
                        : new Bounds(Vector3.up, new Vector3(1, 2, 1));
                }
                boundsReady = true; boundsRevision = presentationPose.Revision;
            }
            var bounds = TransformBounds(standingBounds, subject.localToWorldMatrix);
            if (focus.HasValue)
            {
                var body = subject.GetComponent<SkeletonBody>();
                bool available = !body || (focus != EquipmentHudCell.Head || body.HasHead)
                    && (!(EquipmentHudLayout.IsHand(focus.Value) || focus == EquipmentHudCell.Bracers) || body.ArmCount > 0);
                if (available && EquipmentFocusFraming.TryBounds(focus.Value, locateBone, bounds.size.y,
                    hands && hands.UsesLeftHand, out var focusedBounds))
                {
                    if (focus == EquipmentHudCell.Head && body && body.World)
                    {
                        var skull = body.World.Installed(body.BodyId, SkeletonSlot.Skull);
                        if (skull)
                            foreach (var renderer in skull.GetComponentsInChildren<Renderer>())
                                if ((renderer is MeshRenderer || renderer is SkinnedMeshRenderer) && renderer.enabled && !renderer.forceRenderingOff)
                                    focusedBounds.Encapsulate(renderer.bounds);
                    }
                    if (EquipmentHudLayout.IsHand(focus.Value) && hands && hands.Held)
                    {
                        var loadout = subject.GetComponent<HandItemLoadout>();
                        if (!loadout || loadout.ActiveIndex == (int)focus.Value)
                            foreach (var renderer in hands.Held.GetComponentsInChildren<MeshRenderer>())
                                if (renderer.enabled && !renderer.forceRenderingOff) focusedBounds.Encapsulate(renderer.bounds);
                    }
                    bounds = focusedBounds;
                }
            }
            float blend = EquipmentFocusFraming.Blend(Time.unscaledDeltaTime, focusResponse);
            displayedCenter = poseSeeded ? Vector3.Lerp(displayedCenter, bounds.center, blend) : bounds.center;
            displayedExtent = poseSeeded ? Vector3.Lerp(displayedExtent, bounds.extents, blend) : bounds.extents;
            poseSeeded = true;
            localCenter = subject.InverseTransformPoint(displayedCenter);
            extent = new Vector3(Mathf.Max(.12f, displayedExtent.x), Mathf.Max(.18f, displayedExtent.y), Mathf.Max(.12f, displayedExtent.z));
            var center = displayedCenter;
            var anchor = CameraWallClamp.BodyAnchor(subject, subject.GetComponent<CharacterController>(), center);
            Vector3 best = center;
            float bestScore = -1f;
            float fittedDistance = 1f;
            float halfWidth = Mathf.Abs(subject.right.x) * extent.x + Mathf.Abs(subject.right.z) * extent.z;
            float halfDepth = Mathf.Abs(subject.forward.x) * extent.x + Mathf.Abs(subject.forward.z) * extent.z;
            float halfHeight = extent.y / Mathf.Clamp(verticalFraction, .55f, .95f);
            float widthFraction = subjectViewportWidth > 0 ? subjectViewportWidth : centerFraction;
            float distance = EquipmentCameraMath.DistanceToFit(halfWidth, halfHeight, halfDepth,
                fieldOfView, capture.aspect, widthFraction, framingMargin);
            foreach (float offset in AngleOffsets)
            {
                var front = Quaternion.AngleAxis(frontAngle + offset, Vector3.up) * subject.forward;
                var desired = center + front * distance + Vector3.up * (extent.y * elevation);
                var clear = wallClamp.Resolve(subject, anchor, desired, clearanceRadius, obstructionMask);
                float score = Vector3.Distance(clear, center);
                if (score <= bestScore) continue;
                best = clear; bestScore = score; fittedDistance = score;
                if (score >= distance * .98f) break;
            }
            var direction = center - best;
            if (direction.sqrMagnitude < .0001f) direction = -subject.forward;
            capture.transform.SetPositionAndRotation(best, Quaternion.LookRotation(direction, Vector3.up));
            capture.fieldOfView = EquipmentCameraMath.FovToFit(halfWidth, halfHeight, halfDepth, fittedDistance,
                capture.aspect, widthFraction, framingMargin, fieldOfView, maximumFieldOfView);
            capture.ResetProjectionMatrix();
            var projection = capture.projectionMatrix;
            projection.m02 += 1f - subjectViewportX * 2f;
            capture.projectionMatrix = projection;
        }

        public static bool TryGetSubjectBounds(Transform subject, Renderer[] renderers, int mask, out Bounds bounds)
        {
            bounds = default;
            if (!subject || renderers == null) return false;
            bool found = false;
            var body = subject.GetComponent<SkeletonBody>();
            foreach (var renderer in renderers)
            {
                if (!BelongsToSubject(renderer, subject, body, mask)) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return found;
        }

        private static bool BelongsToSubject(Renderer renderer, Transform subject, SkeletonBody body, int mask)
        {
            if (!renderer || !renderer.gameObject.activeInHierarchy || !renderer.enabled || renderer.forceRenderingOff ||
                (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) ||
                renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly || (mask & (1 << renderer.gameObject.layer)) == 0 ||
                renderer.GetComponentInParent<HeldItem>() != null) return false;
            var part = renderer.GetComponentInParent<SkeletonPartView>();
            bool installed = body && part && part.Location == PartLocation.Installed && part.Target == body.BodyId;
            return (renderer.transform.IsChildOf(subject) || installed) && (!part || installed);
        }
        public static Bounds TransformBounds(Bounds value, Matrix4x4 matrix)
        {
            var x = matrix.MultiplyVector(Vector3.right * value.extents.x);
            var y = matrix.MultiplyVector(Vector3.up * value.extents.y);
            var z = matrix.MultiplyVector(Vector3.forward * value.extents.z);
            var extent = new Vector3(Mathf.Abs(x.x) + Mathf.Abs(y.x) + Mathf.Abs(z.x),
                Mathf.Abs(x.y) + Mathf.Abs(y.y) + Mathf.Abs(z.y), Mathf.Abs(x.z) + Mathf.Abs(y.z) + Mathf.Abs(z.z));
            return new Bounds(matrix.MultiplyPoint3x4(value.center), extent * 2);
        }

        private void BeginRender(ScriptableRenderContext context, Camera camera)
        {
            if (!opened || camera != capture) return;
            try { presentationPose?.Apply(); }
            catch { presentationPose?.Restore(); throw; }
        }
        private void Rendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera != capture) return;
            presentationPose?.Restore();
            if (opened) present?.Invoke(texture);
        }

        public void Close()
        {
            opened = false;
            RenderPipelineManager.beginCameraRendering -= BeginRender;
            RenderPipelineManager.endCameraRendering -= Rendered;
            presentationPose?.Restore(); presentationPose = null;
            if (capture != null) capture.enabled = false;
            var notify = present;
            if (ownsMask && source != null && source.cullingMask == 0) source.cullingMask = originalMask;
            ownsMask = false;
            headLease?.Dispose(); headLease = null;
            fogLease?.Dispose(); fogLease = null;
            if (capture != null) { capture.targetTexture = null; DestroyOwned(capture.gameObject); }
            if (texture != null) { texture.Release(); DestroyOwned(texture); }
            subject = null; source = null; capture = null; texture = null; subjectRenderers = null;
            model = null; hands = null; locateBone = null; poseSeeded = false; focus = null;
            boundsReady = false; boundsRevision = -1;
            present = null; invalidated = null;
            notify?.Invoke(null);
        }
        private static void DestroyOwned(UnityEngine.Object value)
        {
            if (Application.isPlaying) Destroy(value); else DestroyImmediate(value);
        }
        private void Invalidate()
        {
            var notify = invalidated;
            Close();
            notify?.Invoke();
        }
        private void OnApplicationFocus(bool focused) { if (!focused && opened) Invalidate(); }
        private void OnDisable() { if (opened) Invalidate(); else Close(); }
        private void OnDestroy() => Close();
    }
}
