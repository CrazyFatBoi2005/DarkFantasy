using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmPigSetup
    {
        private const string Art = "Assets/Game/Art/FarmLivestock/";
        private const string Folder = Art + "Generated/";
        private const string Pig = Folder + "LivestockPart02.prefab";
        private const string SkinAsset = Folder + "FarmPigSkinned.asset";
        private const string MudPrefab = Art + "PigWallow.prefab";
        private static readonly Vector3 TorsoPivot = new(0f, .278f, -.03f);

        [MenuItem("Dark Fantasy/Franks Conveyor/Rig pen pigs")]
        public static void Apply()
        {
            RigPrefab();
            var scene = EditorSceneManager.OpenScene(FarmHenSetup.ScenePath);
            ConfigurePen(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save pig pen.");
        }

        internal static void RigPrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(Pig);
            try
            {
                var body = Joint(root.transform, "Body", TorsoPivot);
                var head = Joint(body, "Head", new Vector3(.04f, .30f, .13f) - TorsoPivot);
                var legs = new[]
                {
                    Joint(body, "Front left", new Vector3(-.077f,.21f,.135f) - TorsoPivot),
                    Joint(body, "Front right", new Vector3(.134f,.21f,.135f) - TorsoPivot),
                    Joint(body, "Hind left", new Vector3(-.13f,.215f,-.23f) - TorsoPivot),
                    Joint(body, "Hind right", new Vector3(.052f,.215f,-.23f) - TorsoPivot)
                };
                var bones = new[] { body, head }.Concat(legs).ToArray();
                var source = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "LivestockPart02.asset");
                var baked = Object.Instantiate(source);
                baked.name = "Farm pig skin";
                baked.bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
                baked.boneWeights = baked.vertices.Select(Weights).ToArray();
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(SkinAsset);
                if (mesh)
                {
                    EditorUtility.CopySerialized(baked, mesh);
                    Object.DestroyImmediate(baked);
                    EditorUtility.SetDirty(mesh);
                }
                else
                {
                    mesh = baked;
                    AssetDatabase.CreateAsset(mesh, SkinAsset);
                }

                if (!root.TryGetComponent<SkinnedMeshRenderer>(out var skin))
                {
                    Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
                    Object.DestroyImmediate(root.GetComponent<MeshFilter>());
                    skin = root.AddComponent<SkinnedMeshRenderer>();
                }
                skin.rootBone = root.transform;
                skin.sharedMesh = mesh;
                skin.bones = bones;
                skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Folder + "LivestockAtlas.mat");
                skin.localBounds = new Bounds(Vector3.up * .23f, new Vector3(1f, .85f, 1.12f));
                if (!root.TryGetComponent<FarmPig>(out var pig)) pig = root.AddComponent<FarmPig>();
                pig.SetRig(body, head, legs);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Pig)) throw new InvalidOperationException("Could not save the pig rig.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static Transform Joint(Transform parent, string name, Vector3 point)
        {
            var joint = parent.Find(name);
            if (!joint) joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = point;
            return joint;
        }

        private static BoneWeight Weights(Vector3 p)
        {
            // The original mesh faces slightly across its local Z axis. Split each leg at its own hip line.
            bool front = p.z > -.038f;
            bool right = p.x > (front ? .03f : -.043f);
            int leg = (front ? 2 : 4) + (right ? 1 : 0);
            float distance = Mathf.Abs(p.z - (front ? .133f : -.245f));
            float legWeight = (1f - Smooth(.096f, .164f, distance)) * (1f - Smooth(.111f, .248f, p.y));
            float headWeight = Smooth(.12f, .23f, p.z) * Smooth(.145f, .245f, p.y);
            int joint = headWeight > legWeight ? 1 : leg;
            float weight = Mathf.Max(headWeight, legWeight);
            return weight > .5f
                ? new BoneWeight { boneIndex0 = joint, weight0 = weight, boneIndex1 = 0, weight1 = 1f - weight }
                : new BoneWeight { boneIndex0 = 0, weight0 = 1f - weight, boneIndex1 = joint, weight1 = weight };
        }

        private static float Smooth(float min, float max, float value) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(min, max, value));

        internal static void ConfigurePen(Scene scene)
        {
            var pigs = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FarmPig>(true))
                .OrderBy(p => p.name, StringComparer.Ordinal).ToArray();
            if (pigs.Length != 2) throw new InvalidOperationException("Expected the two existing pen pigs.");
            var terrain = GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();
            Physics.SyncTransforms();

            PlacePig(pigs[0], terrain, new Vector2(-22.25f, 66.72f), .9f, true, 5.3f);
            PlacePig(pigs[1], terrain, new Vector2(-24.82f, 66.63f), .77f, false, 11.1f);
            var parent = pigs[0].transform.parent;
            var mud = parent.Find("Pig wallow");
            if (!mud)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MudPrefab);
                mud = ((GameObject)PrefabUtility.InstantiatePrefab(prefab, parent)).transform;
                mud.name = "Pig wallow";
            }
            mud.position = Ground(terrain, new Vector2(-23.52f, 66.67f)) + Vector3.up * .012f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(mud);
        }

        private static void PlacePig(FarmPig pig, Collider terrain, Vector2 location, float radius, bool right, float offset)
        {
            var anchor = Ground(terrain, location);
            pig.transform.SetPositionAndRotation(anchor + Vector3.up * .014f, Quaternion.Euler(0f, 5f, 0f));
            pig.SetRoute(radius, right, offset);
            pig.name = right ? "Pig 1" : "Pig 2";
            PrefabUtility.RecordPrefabInstancePropertyModifications(pig.gameObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pig.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(pig);
        }

        private static Vector3 Ground(Collider terrain, Vector2 p)
        {
            if (terrain.Raycast(new Ray(new Vector3(p.x, 10f, p.y), Vector3.down), out var hit, 30f)) return hit.point;
            throw new InvalidOperationException($"No pen ground at {p}.");
        }
    }
}
