using System.Collections.Generic;
using DarkFantasy.VFX;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    public sealed class SkeletonReviveVisual : MonoBehaviour
    {
        private readonly List<Mesh> meshes = new();
        private Transform risingBody;
        private LineRenderer[] threads;
        private Material threadMaterial;
        private Vector3 ground, headLocal;
        private Quaternion headLocalRotation;
        private Color tint;
        private float height;
        private Light flash;
        private float flashTime;

        public void Begin(SkeletonBody body, Vector3 position, Quaternion rotation)
        {
            ClearBody();
            if (!body || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            ground = position;
            // Bake a freshly planted standing pose, not the airborne or collapsed death pose.
            var oldPosition = body.transform.position;
            var oldRotation = body.transform.rotation;
            try
            {
                body.transform.SetPositionAndRotation(position, rotation);
                body.SampleReviveStanding(position - Vector3.up * SkeletonWorld.ReviveFloorClearance);
                var skull = body.Socket(SkeletonSlot.Skull);
                var floating = body.GetComponentInChildren<WatcherFloatingSkull>(true);
                Vector3 headPosition = skull.position;
                Quaternion headRotation = skull.rotation;
                // The floating mesh still holds its previous spring pose; only the anatomical
                // target is valid immediately after the standing rig is sampled.
                if (floating && floating.TryGetLivingPose(out var livingPosition, out var livingRotation))
                {
                    headPosition = livingPosition;
                    headRotation = livingRotation;
                }
                headLocalRotation = Quaternion.Inverse(body.transform.rotation) * headRotation;
                headLocal = Quaternion.Inverse(body.transform.rotation) * (headPosition - body.transform.position);
                height = Mathf.Max(1f, headLocal.y + .1f);
                tint = NecromancerHeadVfx.PlayerColor(body.IsSpawned
                    ? (int)(body.OwnerClientId % 4) : (int)((body.BodyId - 1) % 4));
                risingBody = new GameObject("Body rising from ground").transform;
                risingBody.SetPositionAndRotation(ground - Vector3.up * height, rotation);
                var inverse = Quaternion.Inverse(body.transform.rotation);
                var sourceRenderers = new HashSet<Renderer>(body.DeathVisuals);
                sourceRenderers.UnionWith(body.InstalledArms());
                foreach (var source in sourceRenderers)
                {
                    if (!source || source.transform.IsChildOf(skull)) continue;
                    Mesh mesh;
                    Vector3 scale;
                    if (source is SkinnedMeshRenderer skin && skin.sharedMesh)
                    {
                        mesh = new Mesh();
                        skin.BakeMesh(mesh, useScale: false);
                        meshes.Add(mesh);
                        scale = Vector3.one;
                    }
                    else if (source.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh)
                    { mesh = filter.sharedMesh; scale = source.transform.lossyScale; }
                    else continue;
                    var part = new GameObject(source.name).transform;
                    part.SetParent(risingBody, false);
                    part.localPosition = inverse * (source.transform.position - body.transform.position);
                    part.localRotation = inverse * source.transform.rotation;
                    part.localScale = scale;
                    part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var proxy = part.gameObject.AddComponent<MeshRenderer>();
                    proxy.sharedMaterials = source.sharedMaterials;
                    proxy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            finally { body.transform.SetPositionAndRotation(oldPosition, oldRotation); }
        }

        public bool TryHeadPose(float progress, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!risingBody) return false;
            position = RisePosition(progress) + risingBody.rotation * headLocal;
            rotation = risingBody.rotation * headLocalRotation;
            return true;
        }

        private Vector3 RisePosition(float progress)
        {
            float rise = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.08f, .89f, progress));
            return ground - Vector3.up * (height * (1f - rise));
        }

        public void Evaluate(float progress, Vector3 skull)
        {
            if (risingBody)
            {
                risingBody.position = RisePosition(progress);
                if (progress > .72f)
                {
                    if (threads == null) CreateThreads();
                    if (threads != null)
                    {
                        var neck = risingBody.TransformPoint(headLocal - Vector3.up * .1f);
                        for (int i = 0; i < threads.Length; i++)
                        {
                            Vector3 edge = risingBody.right * ((i - 1) * .045f);
                            Vector3 middle = (neck + skull) * .5f + edge * 1.8f;
                            threads[i].SetPosition(0, neck + edge);
                            threads[i].SetPosition(1, middle);
                            threads[i].SetPosition(2, skull + edge * .4f);
                        }
                    }
                }
            }
            if (!flash) return;
            flashTime -= Time.deltaTime;
            flash.intensity = Mathf.Max(0f, flashTime * 28f);
            if (flashTime <= 0f) { Destroy(flash.gameObject); flash = null; }
        }

        private void CreateThreads()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) return;
            threadMaterial = new Material(shader);
            threadMaterial.SetColor("_BaseColor", tint * 1.8f);
            threads = new LineRenderer[3];
            for (int i = 0; i < threads.Length; i++)
            {
                var thread = new GameObject("Revive thread").AddComponent<LineRenderer>();
                thread.transform.SetParent(risingBody, false);
                thread.sharedMaterial = threadMaterial;
                thread.positionCount = 3;
                thread.startWidth = .013f;
                thread.endWidth = .008f;
                thread.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                threads[i] = thread;
            }
        }

        public void End(bool completed)
        {
            if (!completed && risingBody)
            {
                if (threads != null)
                    foreach (var line in threads) if (line) line.enabled = false;
                var ash = risingBody.gameObject.AddComponent<AshDestruction>();
                if (ash.TrySpawnEffect(Vector3.zero, out var effect))
                    effect.name = "Cancelled revival ash";
            }
            ClearBody();
            if (!completed || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            if (flash) Destroy(flash.gameObject);
            flash = new GameObject("Revival flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.color = tint;
            flash.range = 2f;
            flash.intensity = 5f;
            flashTime = .24f;
        }

        private void ClearBody()
        {
            if (risingBody) { risingBody.gameObject.SetActive(false); Destroy(risingBody.gameObject); }
            risingBody = null;
            foreach (var mesh in meshes) if (mesh) Destroy(mesh);
            meshes.Clear();
            if (threadMaterial) Destroy(threadMaterial);
            threadMaterial = null;
            threads = null;
        }

        private void OnDestroy() => ClearBody();
    }
}
