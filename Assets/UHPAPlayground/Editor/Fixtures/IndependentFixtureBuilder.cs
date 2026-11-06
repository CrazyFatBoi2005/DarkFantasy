using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace UHPA.Playground.Editor
{
    public static class IndependentFixtureBuilder
    {
        public const string Folder = "Assets/UHPAPlayground/Fixtures/IndependentMannequin";
        public const string PrefabPath = Folder + "/IndependentMannequin.prefab";
        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }
        [MenuItem("UHPA/Fixtures/Build Independent Mannequin")]
        public static GameObject Build()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing != null)
                return existing;
            EnsureFolder(Folder);
            var root = new GameObject("IndependentMannequin");
            var bones = new List<Transform>();
            var verts = new List<Vector3>();
            var triangles = new List<int>();
            var weights = new List<BoneWeight>();
            try
            {
                Transform Bone(Transform parent, string name, Vector3 p, Quaternion rotation)
                {
                    var g = new GameObject(name);
                    g.transform.SetParent(parent, false);
                    g.transform.SetPositionAndRotation(p, rotation);
                    bones.Add(g.transform);
                    return g.transform;
                }
                var identity = Quaternion.identity;
                var pelvis = Bone(root.transform, "Centre", new Vector3(0, 1.05f, 0), Quaternion.Euler(0, 90, 0));
                var low = Bone(pelvis, "TorsoLow", new Vector3(0, 1.25f, 0), Quaternion.Euler(0, 0, 90));
                var high = Bone(low, "TorsoTop", new Vector3(0, 1.55f, 0), Quaternion.Euler(90, 0, 0));
                var neck = Bone(high, "NeckPivot", new Vector3(0, 1.72f, 0), identity);
                var head = Bone(neck, "Skull", new Vector3(0, 1.90f, 0), Quaternion.Euler(0, 30, 0));
                void Box(Transform bone, Vector3 centre, Vector3 size)
                {
                    int index = bones.IndexOf(bone), start = verts.Count;
                    for (int x = 0; x < 2; x++)
                        for (int y = 0; y < 2; y++)
                            for (int z = 0; z < 2; z++)
                            {
                                verts.Add(centre + Vector3.Scale(new Vector3(x - .5f, y - .5f, z - .5f), size));
                                weights.Add(new BoneWeight { boneIndex0 = index, weight0 = 1 });
                            }
                    int[] faces = { 0, 1, 3, 0, 3, 2, 4, 6, 7, 4, 7, 5, 0, 4, 5, 0, 5, 1, 2, 3, 7, 2, 7, 6, 0, 2, 6, 0, 6, 4, 1, 5, 7, 1, 7, 3 };
                    foreach (int i in faces)
                        triangles.Add(start + i);
                }
                Box(pelvis, new Vector3(0, 1.04f, 0), new Vector3(.40f, .20f, .23f));
                Box(low, new Vector3(0, 1.26f, 0), new Vector3(.32f, .26f, .22f));
                Box(high, new Vector3(0, 1.50f, 0), new Vector3(.48f, .27f, .25f));
                Box(neck, new Vector3(0, 1.72f, 0), new Vector3(.12f, .16f, .12f));
                Box(head, new Vector3(0, 1.94f, 0), new Vector3(.27f, .32f, .26f));
                foreach (int side in new[] { -1, 1 })
                {
                    string suffix = side < 0 ? "_L" : "_R";
                    var shoulder = Bone(high, "ArmMount" + suffix, new Vector3(side * .24f, 1.54f, 0), Quaternion.Euler(0, 0, side * 90));
                    var upper = Bone(shoulder, "ArmA" + suffix, new Vector3(side * .31f, 1.49f, 0), Quaternion.Euler(15, side * 20, side * 90));
                    var fore = Bone(upper, "ArmB" + suffix, new Vector3(side * .58f, 1.22f, .015f), Quaternion.Euler(0, side * 45, side * 90));
                    var hand = Bone(fore, "Palm" + suffix, new Vector3(side * .80f, 1.00f, .035f), Quaternion.Euler(0, 0, side * 90));
                    Box(upper, (upper.position + fore.position) * .5f, new Vector3(.17f, .34f, .16f));
                    Box(fore, (fore.position + hand.position) * .5f, new Vector3(.13f, .27f, .13f));
                    Box(hand, hand.position + new Vector3(side * .025f, -.05f, 0), new Vector3(.14f, .17f, .08f));
                    var thigh = Bone(pelvis, "LegA" + suffix, new Vector3(side * .16f, 1.02f, 0), Quaternion.Euler(0, side * 25, 90));
                    var shin = Bone(thigh, "LegB" + suffix, new Vector3(side * .18f, .55f, .045f), Quaternion.Euler(20, side * 35, 90));
                    var foot = Bone(shin, "FootBase" + suffix, new Vector3(side * .18f, .12f, 0), Quaternion.Euler(0, side * 35, 90));
                    Bone(foot, "Toe" + suffix, new Vector3(side * .18f, .06f, .20f), identity);
                    Box(thigh, (thigh.position + shin.position) * .5f, new Vector3(.20f, .43f, .20f));
                    Box(shin, (shin.position + foot.position) * .5f, new Vector3(.15f, .39f, .16f));
                    Box(foot, new Vector3(side * .18f, .07f, .08f), new Vector3(.21f, .14f, .38f));
                }
                var mesh = new Mesh { name = "IndependentMannequin" };
                mesh.SetVertices(verts);
                mesh.SetTriangles(triangles, 0);
                mesh.boneWeights = weights.ToArray();
                mesh.bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, Folder + "/IndependentMannequin.asset");
                var material = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "IndependentMannequin" };
                material.color = new Color(.24f, .60f, .64f);
                AssetDatabase.CreateAsset(material, Folder + "/IndependentMannequin.mat");
                var skin = root.AddComponent<SkinnedMeshRenderer>();
                skin.sharedMesh = mesh;
                skin.bones = bones.ToArray();
                skin.rootBone = pelvis;
                skin.sharedMaterial = material;
                skin.localBounds = mesh.bounds;
                root.AddComponent<Animator>();
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                AssetDatabase.SaveAssetIfDirty(mesh);
                AssetDatabase.SaveAssetIfDirty(material);
                Debug.Log("[UHPA] Original independent Generic mannequin built; no source character was modified.");
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
