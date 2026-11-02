using System.Collections.Generic;
using DarkFantasy.Locomotion;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.UI
{
    /// <summary>Copies only transforms and skin data; no player, physics or network scripts are cloned.</summary>
    internal sealed class PortraitBodySnapshot : System.IDisposable
    {
        sealed class Skin
        {
            public SkinnedMeshRenderer source;
            public SkinnedMeshRenderer proxy;
            public Mesh mesh;
            public Material[] materials;
            public int[] headVertices;
        }
        readonly Transform source;
        readonly GameObject root;
        readonly Dictionary<Transform, Transform> bones = new Dictionary<Transform, Transform>();
        readonly List<Skin> skins = new List<Skin>();
        readonly HeadSelfHide selfHide;
        public bool HasGeometry { get; private set; }
        public Bounds Bounds { get; private set; }
        public Bounds HeadBounds { get; private set; }
        public string Diagnostics
        {
            get
            {
                var text = new System.Text.StringBuilder("skins=" + skins.Count + " bounds=" + Bounds);
                foreach (var skin in skins) text.Append(" vertices=").Append(skin.mesh.vertexCount).Append(" sourceBounds=").Append(skin.source != null ? skin.source.bounds.ToString() : "null").Append(" active=").Append(skin.source != null && skin.source.enabled && skin.source.gameObject.activeInHierarchy);
                return text.ToString();
            }
        }

        public PortraitBodySnapshot(Transform source, Shader shader)
        {
            this.source = source;
            selfHide = source.GetComponent<HeadSelfHide>();
            root = new GameObject("Menu portrait skeleton") { hideFlags = HideFlags.HideAndDontSave };
            if (Application.isPlaying) Object.DontDestroyOnLoad(root);
            bones[source] = root.transform;
            CloneChildren(source, root.transform);
            foreach (var renderer in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (renderer.sharedMesh == null) continue;
                var proxy = bones[renderer.transform].gameObject.AddComponent<SkinnedMeshRenderer>();
                proxy.enabled = false; // Only command-buffer meshes render, never the world scene.
                proxy.sharedMesh = renderer.sharedMesh;
                proxy.rootBone = Map(renderer.rootBone);
                var mapped = new Transform[renderer.bones.Length];
                for (int i = 0; i < mapped.Length; i++) mapped[i] = Map(renderer.bones[i]);
                proxy.bones = mapped;
                var originals = renderer.sharedMaterials;
                var materials = new Material[renderer.sharedMesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++)
                {
                    var original = originals.Length > i ? originals[i] : null;
                    var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    material.SetFloat("_DepthTest", (float)(SystemInfo.usesReversedZBuffer
                        ? UnityEngine.Rendering.CompareFunction.GreaterEqual
                        : UnityEngine.Rendering.CompareFunction.LessEqual));
                    if (original != null)
                    {
                        if (original.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", original.GetTexture("_BaseMap"));
                        else if (original.HasProperty("_MainTex")) material.SetTexture("_BaseMap", original.GetTexture("_MainTex"));
                        if (original.HasProperty("_BaseColor")) material.SetColor("_BaseColor", original.GetColor("_BaseColor"));
                        else if (original.HasProperty("_Color")) material.SetColor("_BaseColor", original.GetColor("_Color"));
                    }
                    materials[i] = material;
                }
                var headVertices = new List<int>();
                var weights = renderer.sharedMesh.boneWeights;
                bool HeadWeight(int index) => selfHide != null && index < renderer.bones.Length &&
                    renderer.bones[index] != null && (renderer.bones[index] == selfHide.HeadBone || renderer.bones[index].IsChildOf(selfHide.HeadBone));
                for (int i = 0; i < weights.Length; i++)
                {
                    var weight = weights[i];
                    float influence = (HeadWeight(weight.boneIndex0) ? weight.weight0 : 0f) +
                        (HeadWeight(weight.boneIndex1) ? weight.weight1 : 0f) +
                        (HeadWeight(weight.boneIndex2) ? weight.weight2 : 0f) +
                        (HeadWeight(weight.boneIndex3) ? weight.weight3 : 0f);
                    if (influence > 0.2f) headVertices.Add(i);
                }
                skins.Add(new Skin { source = renderer, proxy = proxy, materials = materials, headVertices = headVertices.ToArray(),
                    mesh = new Mesh { name = "Portrait pose", hideFlags = HideFlags.HideAndDontSave } });
            }
        }

        Transform Map(Transform bone) => bone != null && bones.TryGetValue(bone, out var proxy) ? proxy : null;

        void CloneChildren(Transform original, Transform parent)
        {
            foreach (Transform child in original)
            {
                var copy = new GameObject(child.name) { hideFlags = HideFlags.HideAndDontSave };
                copy.transform.SetParent(parent, false);
                bones[child] = copy.transform;
                CloneChildren(child, copy.transform);
            }
        }

        public void Sync(float time)
        {
            if (source == null) return;
            root.transform.localScale = source.lossyScale;
            foreach (var pair in bones)
            {
                if (pair.Key == null || pair.Key == source) continue;
                pair.Value.localPosition = pair.Key.localPosition;
                pair.Value.localRotation = pair.Key.localRotation;
                pair.Value.localScale = selfHide != null && pair.Key == selfHide.HeadBone
                    ? selfHide.VisibleHeadScale : pair.Key.localScale;
            }
            // Animate only the presentation skeleton: the network body and its hidden head stay intact.
            var head = selfHide != null ? Map(selfHide.HeadBone) : null;
            if (head != null)
                head.localRotation *= Quaternion.Euler(Mathf.Sin(time * 1.7f) * 5f,
                    Mathf.Sin(time * 0.85f) * 13f, Mathf.Sin(time * 1.1f) * 5f);
            root.transform.localPosition = Vector3.up * (Mathf.Sin(time * 1.8f) * 0.018f);
            HasGeometry = false;
            var combined = new Bounds();
            var headBounds = new Bounds();
            bool hasHead = false;
            foreach (var skin in skins)
            {
                if (skin.source == null || !skin.source.enabled || !skin.source.gameObject.activeInHierarchy) continue;
                skin.proxy.sharedMesh = skin.source.sharedMesh;
                if (skin.proxy.sharedMesh == null) continue;
                // Compensate the imported FBX renderer scale; the draw matrix applies it once.
                skin.proxy.BakeMesh(skin.mesh, true);
                skin.mesh.RecalculateBounds();
                if (skin.mesh.vertexCount == 0) continue;
                var local = skin.mesh.bounds;
                var matrix = skin.proxy.localToWorldMatrix;
                var vertices = skin.mesh.vertices;
                foreach (int index in skin.headVertices)
                {
                    if (index >= vertices.Length) continue;
                    var point = matrix.MultiplyPoint3x4(vertices[index]);
                    if (!hasHead) { headBounds = new Bounds(point, Vector3.zero); hasHead = true; }
                    else headBounds.Encapsulate(point);
                }
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = local.center + Vector3.Scale(local.extents, new Vector3(
                        (corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                    point = matrix.MultiplyPoint3x4(point);
                    if (!HasGeometry) { combined = new Bounds(point, Vector3.zero); HasGeometry = true; }
                    else combined.Encapsulate(point);
                }
            }
            Bounds = combined;
            HeadBounds = hasHead ? headBounds : combined;
        }

        public void Draw(CommandBuffer command, Matrix4x4 viewProjection)
        {
            foreach (var skin in skins)
            {
                if (skin.source == null || !skin.source.enabled || !skin.source.gameObject.activeInHierarchy || skin.mesh.vertexCount == 0) continue;
                for (int submesh = 0; submesh < Mathf.Min(skin.materials.Length, skin.mesh.subMeshCount); submesh++)
                {
                    skin.materials[submesh].SetMatrix("_PortraitVP", viewProjection);
                    skin.materials[submesh].SetMatrix("_PortraitObject", skin.proxy.localToWorldMatrix);
                    command.DrawMesh(skin.mesh, skin.proxy.localToWorldMatrix, skin.materials[submesh], submesh, 0);
                }
            }
        }

        public void Dispose()
        {
            foreach (var skin in skins)
            {
                Destroy(skin.mesh);
                foreach (var material in skin.materials) Destroy(material);
            }
            skins.Clear();
            Destroy(root);
        }
        internal static void Destroy(Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Object.Destroy(value); else Object.DestroyImmediate(value);
        }
    }
}
