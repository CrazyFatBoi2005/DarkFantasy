using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DarkFantasy.UI
{
    /// <summary>Actual owned visuals, with copied bones and no gameplay components.</summary>
    public sealed class EquipmentCharacterPreview : IDisposable
    {
        private const int PreviewLayer = 30;
        private readonly Dictionary<Transform, Transform> copies = new Dictionary<Transform, Transform>();
        private readonly Dictionary<HumanBodyBones, Transform> landmarks = new Dictionary<HumanBodyBones, Transform>();
        private readonly List<Mesh> bakedMeshes = new List<Mesh>();
        private readonly Transform subject;
        private readonly GameObject root, lighting;
        private readonly Camera camera;
        private readonly Light keyLight;
        private RenderTexture texture;
        private Bounds bodyBounds, itemBounds, headBounds;
        private bool hasItem, hasHead, seeded, drawRequired;
        private EquipmentHudCell? lastFocus;
        private Vector3 center;
        private float halfHeight;
        public bool IsStanding { get; }
        public Camera Camera => camera;
        public RenderTexture Texture => texture;
        public Bounds BodyBounds => bodyBounds;
        public Bounds? HeadBounds => hasHead ? headBounds : (Bounds?)null;
        public Transform VisualRoot => root ? root.transform : null;

        public EquipmentCharacterPreview(Transform actor, Renderer[] renderers, int height = 640)
        {
            subject = actor;
            root = new GameObject("Equipment portrait — render data only") { hideFlags = HideFlags.HideAndDontSave, layer = PreviewLayer };
            root.SetActive(false);
            lighting = new GameObject("Equipment portrait lighting") { hideFlags = HideFlags.HideAndDontSave };
            lighting.SetActive(false);
            copies.Add(actor, root.transform);
            var body = actor.GetComponent<SkeletonBody>();
            var model = body && body.Model ? body.Model : actor.GetComponentInChildren<Animator>(true);
            foreach (var renderer in renderers)
            {
                CopyTransform(renderer.transform);
                if (renderer is SkinnedMeshRenderer skin)
                {
                    foreach (var bone in skin.bones) if (bone) CopyTransform(bone);
                    if (skin.rootBone) CopyTransform(skin.rootBone);
                }
            }
            if (model)
                for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
                {
                    var bone = CharacterBones.Resolve(model, (HumanBodyBones)i);
                    if (bone) landmarks[(HumanBodyBones)i] = CopyTransform(bone);
                }
            var clips = actor.GetComponent<WatcherClipAnimation>();
            IsStanding = clips && clips.CopyStandingPresentation(copies);
            var hide = actor.GetComponentInChildren<HeadSelfHide>();
            if (hide && hide.HeadBone && copies.TryGetValue(hide.HeadBone, out var visibleHead))
                visibleHead.localScale = hide.VisibleHeadScale;
            if (!IsStanding)
            {
                var gaze = actor.GetComponentInChildren<HeadYawLook>();
                if (gaze && gaze.TryGetNeutralPresentation(out var head, out var rotation) && copies.TryGetValue(head, out var target))
                    target.localRotation = rotation;
            }
            // The floating skull is not parented to the head. Use its ideal attachment, not spring lag.
            var skull = actor.GetComponentInChildren<WatcherFloatingSkull>();
            if (skull && skull.SkullRenderer && model && skull.TryGetLivingPose(out var skullPosition, out var skullRotation))
            {
                var head = CharacterBones.Resolve(model, HumanBodyBones.Head);
                if (head && copies.TryGetValue(head, out var cloneHead))
                {
                    var cloneSkull = CopyTransform(skull.SkullRenderer.transform);
                    var offset = Quaternion.Inverse(head.rotation) * (skullPosition - head.position);
                    var rotation = Quaternion.Inverse(head.rotation) * skullRotation;
                    cloneSkull.SetPositionAndRotation(cloneHead.position + cloneHead.rotation * offset, cloneHead.rotation * rotation);
                }
            }
            if (body && body.World)
                for (int i = 0; i < 3; i++)
                {
                    var part = body.World.Installed(body.BodyId, (SkeletonSlot)i);
                    var socket = body.Socket((SkeletonSlot)i);
                    if (part && socket && copies.TryGetValue(part.transform, out var clonePart))
                    {
                        var cloneSocket = CopyTransform(socket);
                        clonePart.SetPositionAndRotation(cloneSocket.position, cloneSocket.rotation);
                    }
                }
            var hands = actor.GetComponent<ItemHands>();
            var itemRenderers = new List<Renderer>();
            if (hands && hands.Held)
            {
                var hand = model ? CharacterBones.Resolve(model, hands.UsesLeftHand ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand) : null;
                var item = hands.Held.transform;
                var cloneItem = CopyTransform(item);
                if (hand)
                {
                    var grip = CopyTransform(hand);
                    cloneItem.SetPositionAndRotation(grip.TransformPoint(hand.InverseTransformPoint(item.position)),
                        grip.rotation * Quaternion.Inverse(hand.rotation) * item.rotation);
                }
                foreach (var renderer in item.GetComponentsInChildren<Renderer>())
                    if (Visible(renderer)) { CopyTransform(renderer.transform); itemRenderers.Add(renderer); }
            }
            // Canonical standing data can contain the current feet yaw. Face the paperdoll toward its own camera.
            if (landmarks.TryGetValue(HumanBodyBones.LeftUpperArm, out var left) && landmarks.TryGetValue(HumanBodyBones.RightUpperArm, out var right))
            {
                var forward = Vector3.Cross(right.position - left.position, Vector3.up); forward.y = 0;
                if (forward.sqrMagnitude > .0001f) root.transform.rotation = Quaternion.FromToRotation(forward.normalized, Vector3.forward);
            }
            bool found = false;
            foreach (var renderer in renderers)
            {
                var copy = CopyRenderer(renderer);
                if (!copy) continue;
                var bounds = GeometryBounds(copy);
                if (!found) { bodyBounds = bounds; found = true; } else bodyBounds.Encapsulate(bounds);
                var part = renderer.GetComponentInParent<SkeletonPartView>();
                if (skull && renderer == skull.SkullRenderer || part && part.Slot == SkeletonSlot.Skull)
                {
                    if (!hasHead) { headBounds = bounds; hasHead = true; } else headBounds.Encapsulate(bounds);
                }
            }
            foreach (var renderer in itemRenderers)
            {
                var copy = CopyRenderer(renderer);
                if (!copy) continue;
                var bounds = GeometryBounds(copy);
                if (!hasItem) { itemBounds = bounds; hasItem = true; } else itemBounds.Encapsulate(bounds);
            }
            if (!found) bodyBounds = new Bounds(Vector3.up, new Vector3(.8f, 2, .5f));
            var cameraObject = new GameObject("Equipment portrait camera") { hideFlags = HideFlags.HideAndDontSave };
            camera = cameraObject.AddComponent<Camera>(); camera.enabled = false; camera.cameraType = CameraType.Preview;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
            camera.cullingMask = 1 << PreviewLayer; camera.orthographic = true;
            camera.allowHDR = false; camera.allowMSAA = false; camera.useOcclusionCulling = false;
            camera.nearClipPlane = .01f; camera.farClipPlane = 100;
            var additional = camera.GetUniversalAdditionalCameraData();
            additional.renderPostProcessing = false; additional.renderShadows = false;
            keyLight = MakeLight(new Vector3(28, 155, 0), 1.8f, new Color(.9f, .91f, 1));
            MakeLight(new Vector3(-15, -35, 0), .7f, new Color(1, .84f, .66f));
            int targetHeight = Mathf.Clamp(height, 256, 1024);
            texture = new RenderTexture(Mathf.RoundToInt(targetHeight * EquipmentHudLayout.PortraitAspect), targetHeight, 24, RenderTextureFormat.ARGB32)
            { name = "Actual player portrait", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, antiAliasing = 1 };
            texture.Create(); camera.aspect = texture.width / (float)texture.height;
        }
        private Transform CopyTransform(Transform source)
        {
            if (copies.TryGetValue(source, out var existing)) return existing;
            var value = new GameObject(source.name) { hideFlags = HideFlags.HideAndDontSave, layer = PreviewLayer }.transform;
            copies.Add(source, value);
            var part = source.GetComponentInParent<SkeletonPartView>();
            var held = source.GetComponentInParent<HeldItem>();
            bool externalChild = part && source != part.transform || held && source != held.transform;
            if (source.parent && (source.IsChildOf(subject) || copies.ContainsKey(source.parent) || externalChild))
            {
                value.SetParent(CopyTransform(source.parent), false);
                value.SetLocalPositionAndRotation(source.localPosition, source.localRotation); value.localScale = source.localScale;
            }
            else
            {
                value.SetParent(root.transform, false);
                value.SetLocalPositionAndRotation(subject.InverseTransformPoint(source.position), Quaternion.Inverse(subject.rotation) * source.rotation);
                value.localScale = source.lossyScale;
            }
            return value;
        }
        private MeshRenderer CopyRenderer(Renderer source)
        {
            var target = CopyTransform(source.transform);
            Mesh mesh;
            if (source is SkinnedMeshRenderer skin && skin.sharedMesh)
            {
                var replica = target.gameObject.AddComponent<SkinnedMeshRenderer>();
                replica.sharedMesh = skin.sharedMesh; replica.sharedMaterials = skin.sharedMaterials;
                var bones = skin.bones; var mapped = new Transform[bones.Length];
                for (int i = 0; i < bones.Length; i++) mapped[i] = bones[i] ? CopyTransform(bones[i]) : null;
                replica.bones = mapped; replica.rootBone = skin.rootBone ? CopyTransform(skin.rootBone) : null;
                replica.localBounds = skin.localBounds; replica.updateWhenOffscreen = true;
                mesh = new Mesh { name = "Frozen " + skin.name, hideFlags = HideFlags.HideAndDontSave };
                for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++) replica.SetBlendShapeWeight(i, skin.GetBlendShapeWeight(i));
                replica.BakeMesh(mesh, useScale: false); mesh.RecalculateBounds(); bakedMeshes.Add(mesh); replica.enabled = false;
                // Modular parts retain unused source vertices. Fit only triangles that can actually be drawn.
                var vertices = mesh.vertices;
                bool found = false; Bounds drawn = default;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                    foreach (int index in mesh.GetIndices(sub))
                    {
                        if (!found) { drawn = new Bounds(vertices[index], Vector3.zero); found = true; }
                        else drawn.Encapsulate(vertices[index]);
                    }
                if (found) mesh.bounds = drawn;
                Destroy(replica);
            }
            else if (source.TryGetComponent<MeshFilter>(out var filter)) mesh = filter.sharedMesh;
            else return null;
            if (!mesh) return null;
            var geometry = new GameObject("Frozen geometry") { layer = PreviewLayer, hideFlags = HideFlags.HideAndDontSave };
            if (source is SkinnedMeshRenderer)
            {
                // BakeMesh(false) has already incorporated the skin's scale. Imported Watcher skins use x100.
                geometry.transform.SetParent(root.transform, false);
                geometry.transform.SetPositionAndRotation(target.position, target.rotation);
            }
            else geometry.transform.SetParent(target, false);
            geometry.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = geometry.AddComponent<MeshRenderer>(); renderer.sharedMaterials = source.sharedMaterials;
            renderer.shadowCastingMode = ShadowCastingMode.Off; renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off; renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var block = new MaterialPropertyBlock(); source.GetPropertyBlock(block); renderer.SetPropertyBlock(block);
            return renderer;
        }
        private Light MakeLight(Vector3 rotation, float intensity, Color color)
        {
            var light = new GameObject("Portrait light") { layer = PreviewLayer, hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            light.transform.SetParent(lighting.transform, false); light.transform.rotation = Quaternion.Euler(rotation);
            light.type = LightType.Directional; light.intensity = intensity; light.color = color;
            light.cullingMask = 1 << PreviewLayer; light.shadows = LightShadows.None;
            return light;
        }
        private static Bounds GeometryBounds(MeshRenderer renderer)
            => EquipmentWorldView.TransformBounds(renderer.GetComponent<MeshFilter>().sharedMesh.bounds, renderer.localToWorldMatrix);
        public Vector3? Locate(HumanBodyBones bone) => landmarks.TryGetValue(bone, out var target) && target ? target.position : (Vector3?)null;
        public void SetViewportAspect(float aspect)
        {
            if (float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect <= 0 || Mathf.Abs(camera.aspect - aspect) < .001f) return;
            var replacement = new RenderTexture(Mathf.Clamp(Mathf.RoundToInt(texture.height * aspect), 128, 4096), texture.height, 24, RenderTextureFormat.ARGB32)
            { name = texture.name, hideFlags = texture.hideFlags, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, antiAliasing = 1 };
            if (!replacement.Create()) { Destroy(replacement); return; }
            camera.targetTexture = null; texture.Release(); Destroy(texture); texture = replacement;
            camera.aspect = aspect; drawRequired = true;
        }
        public void Render(EquipmentHudCell? focus, bool leftHand, float deltaTime, float response, float viewportScale = 1)
        {
            var bounds = bodyBounds;
            if (focus.HasValue && EquipmentFocusFraming.TryBounds(focus.Value, Locate, bodyBounds.size.y, leftHand, out var region))
            {
                bounds = region;
                // The floating skull can extend above the anatomical head pivot; fit its drawn geometry.
                if (focus.Value == EquipmentHudCell.Head && hasHead) bounds = headBounds;
                if (EquipmentHudLayout.IsHand(focus.Value) && hasItem) bounds.Encapsulate(itemBounds);
            }
            // The portrait has its own viewport, so scene walls and dropped objects cannot change its scale.
            float targetHeight = Mathf.Max(bounds.extents.y / .84f, bounds.extents.x / (EquipmentHudLayout.PortraitAspect * .88f), .08f) * viewportScale;
            if (!drawRequired && seeded && focus == lastFocus && Vector3.SqrMagnitude(center - bounds.center) < .00000001f
                && Mathf.Abs(halfHeight - targetHeight) < .0001f) return;
            float blend = seeded ? EquipmentFocusFraming.Blend(deltaTime, response) : 1;
            center = Vector3.Lerp(center, bounds.center, blend); halfHeight = Mathf.Lerp(halfHeight, targetHeight, blend); seeded = true;
            lastFocus = focus;
            camera.orthographicSize = halfHeight;
            camera.transform.SetPositionAndRotation(center + Vector3.forward * 10, Quaternion.LookRotation(Vector3.back, Vector3.up));
            // Activate only during this synchronous draw: no other world or item-preview camera can see the replica.
            root.SetActive(true); lighting.SetActive(true);
            var originalSun = RenderSettings.sun;
            try
            {
                // The real material uses URP's main light; keep the scene's night sun out of this isolated draw.
                RenderSettings.sun = keyLight;
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                else { camera.targetTexture = texture; camera.Render(); }
            }
            finally { RenderSettings.sun = originalSun; root.SetActive(false); lighting.SetActive(false); }
            drawRequired = false;
        }
        public static bool Visible(Renderer renderer) => renderer && renderer.enabled && !renderer.forceRenderingOff
            && renderer.gameObject.activeInHierarchy && renderer.shadowCastingMode != ShadowCastingMode.ShadowsOnly
            && (renderer is MeshRenderer || renderer is SkinnedMeshRenderer);
        public void Dispose()
        {
            if (root) root.SetActive(false);
            if (lighting) lighting.SetActive(false);
            if (camera) { camera.targetTexture = null; Destroy(camera.gameObject); }
            if (texture) { texture.Release(); Destroy(texture); texture = null; }
            foreach (var mesh in bakedMeshes) Destroy(mesh);
            bakedMeshes.Clear(); Destroy(root); Destroy(lighting);
        }
        private static void Destroy(Object value) { if (!value) return; if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value); }
    }
}
