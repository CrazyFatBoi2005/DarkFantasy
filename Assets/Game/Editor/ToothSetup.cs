using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Teeth;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Shared mesh/material and model-independent mouth authoring. Never bakes teeth into a head.</summary>
    public static class ToothSetup
    {
        public const string Folder = "Assets/Game/Art/Teeth";
        public const string InstalledPrefabPath = "Assets/Game/Prefabs/Tooth_Installed.prefab";
        public const string PickupPrefabPath = "Assets/Game/Prefabs/Item_Tooth.prefab";
        const string SocketRoot = "ToothSockets";

        [MenuItem("Dark Fantasy/Teeth/Build Assets")]
        public static void BuildAssets()
        {
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();
            string meshPath = Folder + "/OrdinaryTooth.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null) { mesh = new Mesh { name = "OrdinaryTooth" }; AssetDatabase.CreateAsset(mesh, meshPath); }
            else mesh.Clear();
            var vertices = new List<Vector3>();
            foreach (var section in new[] { new Vector3(.20f, 0f, .16f), new Vector3(.45f, .25f, .23f), new Vector3(.39f, 1f, .19f) })
            {
                vertices.Add(new Vector3(-section.x, section.y, -section.z));
                vertices.Add(new Vector3(section.x, section.y, -section.z));
                vertices.Add(new Vector3(section.x, section.y, section.z));
                vertices.Add(new Vector3(-section.x, section.y, section.z));
            }
            var triangles = new List<int> { 0, 2, 1, 0, 3, 2, 8, 9, 10, 8, 10, 11 };
            for (int ring = 0; ring < 2; ring++) for (int side = 0; side < 4; side++)
            {
                int a = ring * 4 + side, b = ring * 4 + (side + 1) % 4;
                triangles.AddRange(new[] { a, b, b + 4, a, b + 4, a + 4 });
            }
            // The ring is authored clockwise viewed from above; reverse to outward-facing triangles.
            for (int i = 0; i < triangles.Count; i += 3) (triangles[i + 1], triangles[i + 2]) = (triangles[i + 2], triangles[i + 1]);
            mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            string materialPath = Folder + "/OrdinaryTooth.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "OrdinaryTooth" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetColor("_BaseColor", new Color(.82f, .77f, .59f));
            material.SetFloat("_Smoothness", 0f); material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material);
            BuildPrefab(InstalledPrefabPath, mesh, material, false);
            BuildPrefab(PickupPrefabPath, mesh, material, true);
            AssetDatabase.SaveAssets();
        }
        static void BuildPrefab(string path, Mesh mesh, Material material, bool pickup)
        {
            var go = new GameObject(pickup ? "Item_Tooth" : "Tooth_Installed");
            try
            {
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = material;
                if (pickup)
                {
                    go.transform.localScale = Vector3.one * .06f;
                    var collider = go.AddComponent<BoxCollider>(); collider.center = Vector3.up * .5f; collider.size = new Vector3(.9f, 1f, .46f);
                    var body = go.AddComponent<Rigidbody>();
                    body.mass = .02f; body.isKinematic = true; body.useGravity = false;
                    go.AddComponent<HeldItem>();
                    go.AddComponent<NetworkObject>();
                    go.AddComponent<ToothPickup>();
                }
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
        }
        [MenuItem("Dark Fantasy/Teeth/Configure Selected Players")]
        public static void ConfigureSelected()
        {
            BuildAssets();
            foreach (var host in Selection.gameObjects) ConfigurePlayer(host);
        }
        /// <summary>Call after assigning the final model. Existing slot transforms are retained for artist tuning.</summary>
        public static ToothMouth ConfigurePlayer(GameObject host, bool rebuildSockets = false)
        {
            var visual = AssetDatabase.LoadAssetAtPath<GameObject>(InstalledPrefabPath);
            if (visual == null) { BuildAssets(); visual = AssetDatabase.LoadAssetAtPath<GameObject>(InstalledPrefabPath); }
            var animator = host.GetComponentInChildren<Animator>(true);
            var skin = host.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (animator == null || !animator.isHuman || skin == null) throw new InvalidOperationException("Teeth require the final humanoid model.");
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) throw new InvalidOperationException("Head bone required.");
            var layout = host.GetComponent<ToothMouthLayout>();
            if (layout == null) layout = host.AddComponent<ToothMouthLayout>();
            var mouth = host.GetComponent<ToothMouth>();
            if (mouth == null) mouth = host.AddComponent<ToothMouth>();
            if (rebuildSockets)
            {
                var previous = host.GetComponentsInChildren<ToothSocket>(true);
                var roots = previous.Select(s => s.transform.parent)
                    .Where(t => t != null && t.name.StartsWith(SocketRoot + "_", StringComparison.Ordinal)).Distinct().ToArray();
                foreach (Transform root in roots) Object.DestroyImmediate(root.gameObject);
                foreach (var old in previous) if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var authored = head.GetComponentsInChildren<ToothSocket>(true);
            var jaw = animator.GetBoneTransform(HumanBodyBones.Jaw);
            if (jaw != null) authored = authored.Concat(jaw.GetComponentsInChildren<ToothSocket>(true)).Distinct().ToArray();
            if (authored.Length == 0) authored = CreateSockets(host, head, jaw, RigMetrics.Measure(animator, skin).HeadSize, layout);
            mouth.Configure(visual, authored.OrderBy(s => s.name, StringComparer.Ordinal).ToArray());
            EditorUtility.SetDirty(host); EditorUtility.SetDirty(mouth);
            return mouth;
        }
        static ToothSocket[] CreateSockets(GameObject host, Transform head, Transform jaw, float measuredHeadSize, ToothMouthLayout layout)
        {
            float size = Mathf.Max(.05f, measuredHeadSize);
            var sockets = new List<ToothSocket>();
            for (int row = 0; row < 2; row++)
            {
                int perRow = Mathf.Clamp(row == 0 ? layout.upperTeeth : layout.lowerTeeth, 1, 32);
                Transform parent = row == 1 && jaw != null ? jaw : head;
                var root = new GameObject(SocketRoot + (row == 0 ? "_Upper" : "_Lower")).transform;
                root.SetParent(parent, false);
                for (int i = 0; i < perRow; i++)
                {
                    float angle = perRow == 1 ? 0 : (i / (float)(perRow - 1) - .5f) * Mathf.PI;
                    float x = Mathf.Sin(angle) * layout.rowWidth * .5f;
                    float y = (row == 0 ? 1f : -1f) * layout.rowGap * .5f + Mathf.Sin(i * 2.3f + row) * .003f;
                    float z = (Mathf.Cos(angle) - 1f) * layout.arcDepth;
                    Vector3 p = layout.mouthOffset + new Vector3(x, y, z);
                    var go = new GameObject((row == 0 ? "Upper_" : "Lower_") + i.ToString("D2"));
                    go.transform.SetParent(root, false);
                    go.transform.position = head.position + (host.transform.right * p.x + host.transform.up * p.y + host.transform.forward * p.z) * size;
                    go.transform.rotation = host.transform.rotation * Quaternion.Euler(0f, angle * Mathf.Rad2Deg,
                        (row == 0 ? 180f : 0f) + Mathf.Sin(i * 1.7f + row) * 7f);
                    Vector3 scale = root.lossyScale;
                    go.transform.localScale = new Vector3(size * layout.toothSize / Mathf.Max(1e-6f, Mathf.Abs(scale.x)),
                        size * layout.toothSize / Mathf.Max(1e-6f, Mathf.Abs(scale.y)), size * layout.toothSize / Mathf.Max(1e-6f, Mathf.Abs(scale.z)));
                    sockets.Add(go.AddComponent<ToothSocket>());
                }
            }
            return sockets.ToArray();
        }
    }
}
