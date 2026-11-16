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
        [SerializeField, Range(1f, 1.5f)] private float framingMargin = 1.12f;
        [SerializeField, Range(.55f, .95f), Tooltip("Vertical screen area reserved for the character between the heading and footer.")]
        private float verticalFraction = .8f;
        [SerializeField, Range(-60f, 60f)] private float frontAngle = 18f;
        [SerializeField, Range(-.2f, .4f)] private float elevation = .08f;
        [Header("Walls")]
        [SerializeField, Min(.02f)] private float clearanceRadius = .12f;
        [SerializeField] private LayerMask obstructionMask = ~0;
        private static readonly float[] AngleOffsets = { 0f, -36f, 36f, -72f, 72f };
        private readonly CameraWallClamp wallClamp = new CameraWallClamp();
        private Transform subject;
        private Camera source, capture;
        private RenderTexture texture;
        private IDisposable headLease, fogLease;
        private int originalMask;
        private bool ownsMask, opened, reframe;
        private float subjectViewportX = .5f;
        private Vector3 localCenter, extent;
        private Renderer[] subjectRenderers;
        private Action<Texture> present;
        private Action invalidated;
        public bool IsOpen => opened;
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
        public void SetSubjectViewport(float x) => subjectViewportX = Mathf.Clamp(x, .2f, .8f);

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
            if (reframe)
            {
                var renderers = new HashSet<Renderer>(subject.GetComponentsInChildren<Renderer>(true));
                var skeleton = subject.GetComponent<SkeletonBody>();
                if (skeleton && skeleton.World)
                    foreach (var part in skeleton.World.Parts)
                        if (part && part.Location == PartLocation.Installed && part.Target == skeleton.BodyId)
                            foreach (var renderer in part.GetComponentsInChildren<Renderer>(true)) renderers.Add(renderer);
                subjectRenderers = new Renderer[renderers.Count]; renderers.CopyTo(subjectRenderers);
                foreach (var renderer in subjectRenderers) if (renderer) capture.cullingMask |= 1 << renderer.gameObject.layer;
                reframe = false;
            }
            bool found = TryGetSubjectBounds(subject, subjectRenderers, capture.cullingMask, out var bounds);
            if (!found)
            {
                var capsule = subject.GetComponent<CharacterController>();
                bounds = capsule != null ? capsule.bounds : new Bounds(subject.position + Vector3.up, new Vector3(1, 2, 1));
            }
            // Animated poses and actor rotation can change world bounds while the window stays open.
            localCenter = subject.InverseTransformPoint(bounds.center);
            extent = new Vector3(Mathf.Max(.2f, bounds.extents.x), Mathf.Max(.4f, bounds.extents.y), Mathf.Max(.2f, bounds.extents.z));
            var center = subject.TransformPoint(localCenter);
            var anchor = CameraWallClamp.BodyAnchor(subject, subject.GetComponent<CharacterController>(), center);
            Vector3 best = center;
            float bestScore = -1f;
            float fittedDistance = 1f;
            float horizontalExtent = new Vector2(extent.x, extent.z).magnitude;
            float halfHeight = extent.y / Mathf.Clamp(verticalFraction, .55f, .95f);
            float distance = EquipmentCameraMath.DistanceToFit(horizontalExtent, halfHeight, horizontalExtent,
                fieldOfView, capture.aspect, centerFraction, framingMargin);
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
            capture.fieldOfView = EquipmentCameraMath.FovToFit(horizontalExtent, halfHeight, horizontalExtent, fittedDistance,
                capture.aspect, centerFraction, framingMargin, fieldOfView, maximumFieldOfView);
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
                if (!renderer || !renderer.gameObject.activeInHierarchy || !renderer.enabled || renderer.forceRenderingOff ||
                    (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) ||
                    renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly || (mask & (1 << renderer.gameObject.layer)) == 0 ||
                    renderer.GetComponentInParent<HeldItem>() != null) continue;
                var part = renderer.GetComponentInParent<SkeletonPartView>();
                bool installed = body && part && part.Location == PartLocation.Installed && part.Target == body.BodyId;
                // Cached renderers can outlive attachment: a dropped item must never pull the camera after it.
                if (!renderer.transform.IsChildOf(subject) && !installed) continue;
                if (part && !installed) continue;
                if (!found) { bounds = renderer.bounds; found = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            return found;
        }

        private void Rendered(ScriptableRenderContext context, Camera camera)
        {
            if (opened && camera == capture) present?.Invoke(texture);
        }

        public void Close()
        {
            opened = false;
            RenderPipelineManager.endCameraRendering -= Rendered;
            if (capture != null) capture.enabled = false;
            var notify = present;
            if (ownsMask && source != null && source.cullingMask == 0) source.cullingMask = originalMask;
            ownsMask = false;
            headLease?.Dispose(); headLease = null;
            fogLease?.Dispose(); fogLease = null;
            if (capture != null) { capture.targetTexture = null; DestroyOwned(capture.gameObject); }
            if (texture != null) { texture.Release(); DestroyOwned(texture); }
            subject = null; source = null; capture = null; texture = null; subjectRenderers = null;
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
