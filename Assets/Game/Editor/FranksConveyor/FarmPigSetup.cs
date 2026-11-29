using System;
using System.Linq;
using System.Collections.Generic;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine.Rendering;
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
                skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "PigCoat.mat");
                skin.localBounds = new Bounds(Vector3.up * .23f, new Vector3(1.55f, 1.2f, 1.2f));
                GetOrAdd<NetworkObject>(root);
                var sync = GetOrAdd<NetworkTransform>(root);
                sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
                var rb = GetOrAdd<Rigidbody>(root);
                rb.isKinematic = true;
                rb.useGravity = false;
                var hull = GetOrAdd<BoxCollider>(root);
                hull.size = new Vector3(.33f, .37f, .72f);
                hull.center = new Vector3(0f, .24f, -.003f);
                var pose = GetOrAdd<FarmPigPose>(root);
                pose.Bind(body, head, legs, SupportPoints(mesh, bones));
                var mud = GetOrAdd<FarmPigMud>(root);
                mud.Bind(AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "PigMudLeft.png"),
                    AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "PigMudRight.png"), Spray(root));
                GetOrAdd<FarmPig>(root);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Pig)) throw new InvalidOperationException("Could not save the pig rig.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static T GetOrAdd<T>(GameObject obj) where T : Component =>
            obj.TryGetComponent<T>(out var component) ? component : obj.AddComponent<T>();

        private static FarmPigPose.ContactPoint[] SupportPoints(Mesh mesh, Transform[] bones)
        {
            var vertices = mesh.vertices;
            var weights = mesh.boneWeights;
            var bind = mesh.bindposes;
            var result = new List<FarmPigPose.ContactPoint>();
            for (int bone = 0; bone < bones.Length; bone++)
            {
                int[] rigid = Enumerable.Range(0,vertices.Length)
                    .Where(i => weights[i].boneIndex0 == bone && weights[i].weight0 > .88f).ToArray();
                var indices = new HashSet<int>();
                // Bake a small envelope of real skin points around the back, flanks, snout and feet.
                for (int angle = 0; angle < 360; angle += 30)
                for (int pitch = -50; pitch <= 50; pitch += 50)
                {
                    var direction = Quaternion.Euler(pitch,0f,angle) * Vector3.down;
                    indices.Add(rigid.OrderByDescending(i => Vector3.Dot(vertices[i],direction)).First());
                }
                foreach (int i in indices.OrderBy(id => id))
                    result.Add(new FarmPigPose.ContactPoint { joint = bones[bone], local = bind[bone].MultiplyPoint3x4(vertices[i]) });
            }
            return result.ToArray();
        }

        private static ParticleSystem Spray(GameObject root)
        {
            var spray = root.transform.Find("Mud spray");
            if (!spray)
            {
                spray = new GameObject("Mud spray").transform;
                spray.SetParent(root.transform, false);
            }
            var particles = GetOrAdd<ParticleSystem>(spray.gameObject);
            var main = particles.main;
            main.playOnAwake = false;
            main.loop = false;
            main.startSize3D = true;
            main.startRotation3D = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 56;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = ClodMesh();
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "MudClods.mat");
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return particles;
        }

        private static Mesh ClodMesh()
        {
            const string path = Folder + "MudClod.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;
            mesh = new Mesh { name = "Mud clod" };
            var vertices = new[] { new Vector3(.06f,.45f,.1f), new Vector3(-.05f,-.4f,-.07f),
                new Vector3(.52f,.07f,.03f), new Vector3(.22f,-.06f,.43f), new Vector3(-.29f,.06f,.38f),
                new Vector3(-.47f,-.03f,-.08f), new Vector3(-.14f,-.03f,-.47f), new Vector3(.31f,.04f,-.32f) };
            var triangles = new List<int>();
            for (int i = 0; i < 6; i++)
            {
                int a = i+2, b = (i+1)%6+2;
                triangles.AddRange(new[] { 0,b,a, 1,a,b });
            }
            mesh.vertices = vertices; mesh.triangles = triangles.ToArray();
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            return mesh;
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

            var round = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<FarmSheepRound>()).Single();
            var walk = new SerializedObject(round).FindProperty("pastureWalk");
            var points = Enumerable.Range(0,walk.arraySize)
                .Select(i => (Transform)walk.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            PlacePig(pigs[0], terrain, points, new Vector2(-21.35f, 68.1f), new Vector2(-22.25f, 67.03f), true);
            PlacePig(pigs[1], terrain, points, new Vector2(-25.7f, 67.1f), new Vector2(-24.82f, 66.97f), false);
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

        private static void PlacePig(FarmPig pig, Collider terrain, Transform[] pasture, Vector2 location, Vector2 bath, bool right)
        {
            var anchor = Ground(terrain, location);
            pig.transform.SetPositionAndRotation(anchor + Vector3.up * .014f, Quaternion.Euler(0f, 5f, 0f));
            pig.SetPen(terrain, pasture, Ground(terrain,bath) + Vector3.up * .012f, right, right);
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
