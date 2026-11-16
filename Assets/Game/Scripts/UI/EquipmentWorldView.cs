using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.Net;
using DarkFantasy.Locomotion;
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
        [Header("Location background")]
        [SerializeField, Range(112, 720)] private int worldHeight = 224;
        [SerializeField, Tooltip("Keep the location backdrop level without changing the real gameplay look.")]
        private bool levelBackground = true;
        [Header("Character portrait")]
        [SerializeField, Range(256, 1024)] private int portraitHeight = 640;
        [SerializeField, Min(.01f), Tooltip("Unscaled camera response; the replica itself has a frozen standing pose.")]
        private float focusResponse = .085f;
        private Transform subject;
        private Camera source, capture;
        private RenderTexture texture;
        private IDisposable fogLease;
        private int originalMask, signature;
        private bool ownsMask, opened, reframe;
        private Action<Texture> present, presentPortrait;
        private Action invalidated;
        private EquipmentHudCell? focus;
        private EquipmentCharacterPreview portrait;
        private float portraitViewportScale = 1;
        private float portraitViewportAspect = EquipmentHudLayout.PortraitAspect;
        public bool IsOpen => opened;
        public bool HasStandingPresentation => portrait != null && portrait.IsStanding;
        public EquipmentHudCell? Focus => focus;
        public Camera CaptureCamera => portrait?.Camera;
        public Camera SourceCamera => source;
        public RenderTexture Texture => texture;
        public RenderTexture PortraitTexture => portrait?.Texture;
        public EquipmentCharacterPreview Portrait => portrait;

        public bool Open(Transform player, Camera eye, Action<Texture> onTexture, Action onInvalidated,
            Action<Texture> onPortrait = null)
        {
            Close();
            if (!isActiveAndEnabled || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return false;
            if (!player || !eye || !eye.isActiveAndEnabled || !eye.transform.IsChildOf(player) || eye.cullingMask == 0) return false;
            var network = player.GetComponent<NetPlayer>();
            if (network && (!network.IsSpawned || !network.IsOwner)) return false;
            subject = player; source = eye; present = onTexture; presentPortrait = onPortrait; invalidated = onInvalidated;
            originalMask = eye.cullingMask;
            try
            {
                var root = new GameObject("Equipment location camera") { hideFlags = HideFlags.DontSave };
                capture = root.AddComponent<Camera>(); capture.enabled = false; capture.CopyFrom(eye);
                if (player.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(root, player.gameObject.scene);
                capture.tag = "Untagged"; capture.cameraType = CameraType.Game;
                capture.depth = eye.depth - 10; capture.rect = new Rect(0, 0, 1, 1);
                capture.usePhysicalProperties = false; capture.allowDynamicResolution = false; capture.allowMSAA = false;
                var additional = capture.GetUniversalAdditionalCameraData();
                if (eye.TryGetComponent<UniversalAdditionalCameraData>(out var original))
                {
                    JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(original), additional);
                    additional.volumeTrigger = original.volumeTrigger ? original.volumeTrigger : eye.transform;
                }
                additional.renderType = CameraRenderType.Base;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset) additional.cameraStack?.Clear();
                if (eye.TryGetComponent<Skybox>(out var sky) && sky.enabled && sky.material) root.AddComponent<Skybox>().material = sky.material;
                fogLease = FogController.RegisterCameraView(capture, eye);
                opened = true; reframe = true; focus = null;
                if (!EnsureTarget()) { Close(); return false; }
                UpdatePortrait();
                eye.cullingMask = 0; ownsMask = true;
                RenderPipelineManager.endCameraRendering += Rendered;
                capture.enabled = true;
                return true;
            }
            catch { Close(); throw; }
        }
        public void Reframe() => reframe = true;
        // Kept for the panel's public layout contract; portrait fitting belongs to its own viewport now.
        public void SetSubjectViewport(float x, float width = -1) { }
        public void SetPortraitViewport(Vector2 size)
        {
            if (float.IsNaN(size.x) || float.IsNaN(size.y) || float.IsInfinity(size.x) || float.IsInfinity(size.y) || size.x <= 0 || size.y <= 0) return;
            portraitViewportScale = size.y / EquipmentHudLayout.OverviewPortraitHeight;
            portraitViewportAspect = size.x / size.y;
        }
        public void SetFocus(EquipmentHudCell? cell)
            => focus = cell.HasValue && EquipmentHudLayout.IsValid(cell.Value) ? cell : null;
        private bool EnsureTarget()
        {
            int height = Mathf.Clamp(worldHeight, 112, 720);
            int width = Mathf.Clamp(Mathf.RoundToInt(height * Mathf.Max(1, Screen.width) / (float)Mathf.Max(1, Screen.height)), 128, 4096);
            if (texture && texture.width == width && texture.height == height) return true;
            if (texture) { present?.Invoke(null); capture.targetTexture = null; texture.Release(); DestroyOwned(texture); }
            texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            { name = "Equipment location", hideFlags = HideFlags.DontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, antiAliasing = 1 };
            if (!texture.Create()) return false;
            capture.targetTexture = texture; capture.aspect = width / (float)height;
            return true;
        }
        private bool Available()
        {
            if (!subject || !subject.gameObject.activeInHierarchy || !source || !source.isActiveAndEnabled || !source.transform.IsChildOf(subject)) return false;
            var network = subject.GetComponent<NetPlayer>();
            if (network && (!network.IsSpawned || !network.IsOwner || network.Caught || network.Escaped)) return false;
            var ragdoll = subject.GetComponentInChildren<PlayerRagdoll>();
            return !ragdoll || (!ragdoll.Dead && !ragdoll.KnockedDown && !ragdoll.Rising);
        }
        private void LateUpdate()
        {
            if (!opened) return;
            if (!Available() || !capture || !EnsureTarget()) { Invalidate(); return; }
            var forward = Vector3.ProjectOnPlane(source.transform.forward, Vector3.up);
            var rotation = levelBackground && forward.sqrMagnitude > .0001f
                ? Quaternion.LookRotation(forward.normalized, Vector3.up) : source.transform.rotation;
            capture.transform.SetPositionAndRotation(source.transform.position, rotation);
            UpdatePortrait();
        }
        private void UpdatePortrait()
        {
            var clips = subject.GetComponent<DarkFantasy.Locomotion.WatcherClipAnimation>();
            if (portrait == null || reframe || (clips && clips.HasStandingPresentation && !portrait.IsStanding))
            {
                var visuals = new HashSet<Renderer>(subject.GetComponentsInChildren<Renderer>(true));
                var body = subject.GetComponent<SkeletonBody>();
                if (body && body.World)
                    foreach (var part in body.World.Parts)
                        if (part && part.Location == PartLocation.Installed && part.Target == body.BodyId)
                            foreach (var renderer in part.GetComponentsInChildren<Renderer>(true)) visuals.Add(renderer);
                visuals.RemoveWhere(renderer => !BelongsToSubject(renderer, subject, body, ~0));
                int next = clips && clips.HasStandingPresentation ? 1 : 0;
                var hands = subject.GetComponent<ItemHands>();
                next = unchecked(next * 31 + (hands && hands.Held ? hands.Held.GetEntityId().GetHashCode() : 0));
                // An order-independent signature avoids rebuilding a stable portrait on every network poll.
                foreach (var renderer in visuals)
                {
                    int visual = renderer.GetEntityId().GetHashCode();
                    var mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh
                        : renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                    if (mesh) visual = unchecked(visual * 31 + mesh.GetEntityId().GetHashCode());
                    foreach (var material in renderer.sharedMaterials)
                        if (material) visual = unchecked(visual * 31 + material.GetEntityId().GetHashCode());
                    next = unchecked(next + visual * 397);
                }
                if (portrait == null || next != signature)
                {
                    var list = new Renderer[visuals.Count]; visuals.CopyTo(list);
                    var replacement = new EquipmentCharacterPreview(subject, list, portraitHeight);
                    var previous = portrait; portrait = replacement; signature = next;
                    previous?.Dispose();
                }
                reframe = false;
            }
            var itemHands = subject.GetComponent<ItemHands>();
            var skeleton = subject.GetComponent<SkeletonBody>();
            bool available = !skeleton || (!focus.HasValue || focus != EquipmentHudCell.Head || skeleton.HasHead)
                && (!focus.HasValue || !(EquipmentHudLayout.IsHand(focus.Value) || focus == EquipmentHudCell.Bracers) || skeleton.ArmCount > 0);
            portrait.SetViewportAspect(portraitViewportAspect);
            portrait.Render(available ? focus : null, itemHands && itemHands.UsesLeftHand, Time.unscaledDeltaTime, focusResponse, portraitViewportScale);
            presentPortrait?.Invoke(portrait.Texture);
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

        private void Rendered(ScriptableRenderContext context, Camera camera)
        {
            if (opened && camera == capture) present?.Invoke(texture);
        }
        public void Close()
        {
            opened = false;
            RenderPipelineManager.endCameraRendering -= Rendered;
            if (capture) capture.enabled = false;
            var notify = present; var notifyPortrait = presentPortrait;
            if (ownsMask && source && source.cullingMask == 0) source.cullingMask = originalMask;
            ownsMask = false;
            fogLease?.Dispose(); fogLease = null;
            portrait?.Dispose(); portrait = null;
            if (capture) { capture.targetTexture = null; DestroyOwned(capture.gameObject); }
            if (texture) { texture.Release(); DestroyOwned(texture); }
            subject = null; source = null; capture = null; texture = null; focus = null;
            present = null; presentPortrait = null; invalidated = null;
            try { notify?.Invoke(null); } finally { notifyPortrait?.Invoke(null); }
        }
        private static void DestroyOwned(UnityEngine.Object value)
        { if (Application.isPlaying) Destroy(value); else DestroyImmediate(value); }
        private void Invalidate() { var notify = invalidated; Close(); notify?.Invoke(); }
        private void OnApplicationFocus(bool focused) { if (!focused && opened) Invalidate(); }
        private void OnDisable() { if (opened) Invalidate(); else Close(); }
        private void OnDestroy() => Close();
    }
}
