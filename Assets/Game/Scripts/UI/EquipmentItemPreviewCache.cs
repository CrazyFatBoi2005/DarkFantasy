using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace DarkFantasy.UI
{
    public sealed class EquipmentItemPreviewCache : IDisposable
    {
        private const int PreviewLayer = 31;
        private readonly int resolution;
        public EquipmentItemPreviewCache(int resolution=192){this.resolution=Mathf.Clamp(resolution,32,512);}
        private readonly Dictionary<GameObject, Entry> entries = new Dictionary<GameObject, Entry>();
        private sealed class Entry { public GameObject Source; public Sprite Sprite; public Texture2D Texture; }
        public int Count => entries.Count;
        public static GameObject ModelFor(DarkFantasy.Equipment.EquipmentDefinition definition,DarkFantasy.Equipment.EquipmentVisuals visuals)
            => definition==null?null:definition.PreviewModel!=null?definition.PreviewModel:visuals?.PreviewFor(definition);

        public Sprite Get(GameObject source)
        {
            if (source == null || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return null;
            var key = source;
            if (entries.TryGetValue(key, out var entry) && entry.Source == source) return entry.Sprite;
            entry = Render(source,resolution);
            entries[key] = entry;
            return entry.Sprite;
        }

        private static Entry Render(GameObject source,int resolution)
        {
            var entry = new Entry { Source = source };
            var root = new GameObject("Equipment item preview (visual meshes only)") { hideFlags = HideFlags.HideAndDontSave, layer = PreviewLayer };
            // Keep small equipment near the origin so GPU precision cannot shift its thumbnail.
            root.transform.position = Vector3.zero;
            root.transform.localScale = source.transform.lossyScale;
            var baked = new List<Mesh>();
            RenderTexture target = null;
            GameObject cameraObject = null;
            var previous = RenderTexture.active;
            try
            {
                CopyVisuals(source.transform, root.transform, baked);
                var renderers = root.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) return entry;
                Bounds bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                cameraObject = new GameObject("Item preview camera") { hideFlags = HideFlags.HideAndDontSave };
                // The camera must not inherit a held item's non-uniform scale.
                var camera = cameraObject.AddComponent<Camera>();
                camera.enabled = false; camera.cameraType = CameraType.Preview;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                camera.cullingMask = 1 << PreviewLayer; camera.orthographic = true;
                camera.orthographicSize = Mathf.Max(.01f, bounds.extents.magnitude) * 1.12f;
                camera.aspect = 1; camera.nearClipPlane = .01f; camera.farClipPlane = Mathf.Max(10, bounds.size.magnitude * 8);
                camera.allowHDR = false; camera.allowMSAA = false; camera.useOcclusionCulling = false;
                var rotation = Quaternion.Euler(8, -18, 0);
                camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * Mathf.Max(2, bounds.size.magnitude * 3), rotation);
                var additional = camera.GetUniversalAdditionalCameraData();
                additional.renderPostProcessing = false; additional.renderShadows = false;
                MakeLight(root.transform, new Vector3(35, -35, 0), 2f);
                MakeLight(root.transform, new Vector3(-20, 145, 0), .8f);
                target = new RenderTexture(resolution, resolution, 24, RenderTextureFormat.ARGB32) { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1 };
                target.Create();
                if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                    UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                else { camera.targetTexture = target; camera.Render(); }
                RenderTexture.active = target;
                entry.Texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
                {
                    name = "Rendered item: " + source.name, hideFlags = HideFlags.DontSave,
                    filterMode = resolution<=80?FilterMode.Point:FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                entry.Texture.ReadPixels(new Rect(0, 0, resolution, resolution), 0, 0); entry.Texture.Apply();
                entry.Sprite = Sprite.Create(entry.Texture, new Rect(0, 0, resolution, resolution), Vector2.one * .5f);
                entry.Sprite.name = entry.Texture.name; entry.Sprite.hideFlags = HideFlags.DontSave;
                return entry;
            }
            catch
            {
                Destroy(entry.Sprite); Destroy(entry.Texture); throw;
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(cameraObject);
                root.SetActive(false); Destroy(root);
                if (target != null) { target.Release(); Destroy(target); }
                foreach (var mesh in baked) Destroy(mesh);
            }
        }
        private static void MakeLight(Transform parent, Vector3 euler, float intensity)
        {
            var light = new GameObject("Item preview light").AddComponent<Light>();
            light.transform.SetParent(parent, false); light.transform.rotation = Quaternion.Euler(euler);
            light.type = LightType.Directional; light.intensity = intensity;
            light.cullingMask = 1 << PreviewLayer; light.shadows = LightShadows.None;
        }
        internal static void CopyVisuals(Transform source, Transform destination, List<Mesh> baked)
        {
            // Never instantiate the gameplay prefab: Awake/physics/network/item scripts must not run for a thumbnail.
            Mesh mesh = null; Renderer original = null;
            if (source.TryGetComponent<SkinnedMeshRenderer>(out var skin) && skin.sharedMesh != null)
            {
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave }; skin.BakeMesh(mesh); baked.Add(mesh); original = skin;
            }
            else if (source.TryGetComponent<MeshFilter>(out var filter) && source.TryGetComponent<MeshRenderer>(out var renderer))
            { mesh = filter.sharedMesh; original = renderer; }
            if (mesh != null && original != null)
            {
                destination.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                var copy = destination.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = original.sharedMaterials; copy.shadowCastingMode = ShadowCastingMode.Off;
                copy.receiveShadows = false; copy.lightProbeUsage = LightProbeUsage.Off; copy.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var properties = new MaterialPropertyBlock(); original.GetPropertyBlock(properties); copy.SetPropertyBlock(properties);
            }
            foreach (Transform child in source)
            {
                var copy = new GameObject(child.name) { layer = PreviewLayer, hideFlags = HideFlags.HideAndDontSave };
                copy.transform.SetParent(destination, false); copy.transform.localPosition = child.localPosition;
                copy.transform.localRotation = child.localRotation; copy.transform.localScale = child.localScale;
                CopyVisuals(child, copy.transform, baked);
            }
        }
        public void Dispose()
        {
            foreach (var entry in entries.Values) { Destroy(entry.Sprite); Destroy(entry.Texture); }
            entries.Clear();
        }
        private static void Destroy(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
