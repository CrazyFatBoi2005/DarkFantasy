using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static class StoneItemSetup
    {
        public const string PrefabPath = "Assets/Game/Prefabs/Item_Stone.prefab";
        private const string Folder = "Assets/Game/Art/Stone";
        private const string ScenePath = "Assets/Game/Scenes/Tests/DarkFantasy_Test.unity";

        [MenuItem("Dark Fantasy/Build Stone Knockdown Test")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/Art", "Stone");
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/StoneMesh.asset");
            if (mesh == null)
            {
                mesh = MakeMesh();
                AssetDatabase.CreateAsset(mesh, Folder + "/StoneMesh.asset");
            }
            Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Stone.mat");
            if (material == null)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader");
                material = new Material(shader) { name = "Stone" };
                material.SetColor("_BaseColor", new Color(.32f, .30f, .27f));
                material.SetFloat("_Smoothness", 0f);
                AssetDatabase.CreateAsset(material, Folder + "/Stone.mat");
            }
            var temporary = new GameObject("Item_Stone");
            temporary.AddComponent<MeshFilter>().sharedMesh = mesh;
            temporary.AddComponent<MeshRenderer>().sharedMaterial = material;
            var stoneCollider = temporary.AddComponent<SphereCollider>();
            stoneCollider.radius = .09f;
            stoneCollider.sharedMaterial = AssetDatabase.LoadAssetAtPath<UnityEngine.PhysicsMaterial>(Folder + "/StonePhysics.asset");
            var body = temporary.AddComponent<Rigidbody>();
            body.mass = .8f;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            temporary.AddComponent<HeldItem>();
            temporary.AddComponent<ThrownStone>();
            temporary.AddComponent<StoneImpactAudio>().ConfigureSource();
            PrefabUtility.SaveAsPrefabAsset(temporary, PrefabPath);
            Object.DestroyImmediate(temporary);

            GameObject player = GameObject.Find("Player");
            ItemHands hands = player != null ? player.GetComponent<ItemHands>() : null;
            if (hands == null)
            {
                Debug.LogWarning("Stone prefab built. Open DarkFantasy_Test to place the practice setup.");
                AssetDatabase.SaveAssets();
                return;
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            for (int i = 0; i < 2; i++)
            {
                string name = "Practice_Stone_" + (i + 1);
                if (GameObject.Find(name) != null) continue;
                var stone = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                stone.name = name;
                Vector3 desired = player.transform.position + player.transform.forward * .8f
                    + player.transform.right * (i == 0 ? -.45f : .45f);
                stone.transform.position = OnFloor(desired) + Vector3.up * .11f;
                Undo.RegisterCreatedObjectUndo(stone, "Build Stone Knockdown Test");
            }
            if (GameObject.Find("Stone_Target_Zombie") == null)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab");
                var target = (GameObject)PrefabUtility.InstantiatePrefab(model);
                PrefabUtility.UnpackPrefabInstance(target, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                target.name = "Stone_Target_Zombie";
                // This is an offline practice target, not another local input owner.
                foreach (var network in target.GetComponentsInChildren<NetworkBehaviour>(true)) Object.DestroyImmediate(network);
                foreach (var network in target.GetComponentsInChildren<NetworkObject>(true)) Object.DestroyImmediate(network);
                foreach (var mover in target.GetComponentsInChildren<PlayerZombieMover>(true)) mover.enabled = false;
                foreach (var controls in target.GetComponentsInChildren<ItemHands>(true)) controls.enabled = false;
                foreach (var look in target.GetComponentsInChildren<HeadYawLook>(true)) look.enabled = false;
                foreach (var hide in target.GetComponentsInChildren<HeadSelfHide>(true)) hide.enabled = false;
                foreach (var camera in target.GetComponentsInChildren<Camera>(true)) camera.gameObject.SetActive(false);
                foreach (var listener in target.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                var receiver = target.GetComponent<ZombieImpactReceiver>();
                if (receiver == null) receiver = target.AddComponent<ZombieImpactReceiver>();
                var receiverSettings = new SerializedObject(receiver);
                receiverSettings.FindProperty("idlePracticeTarget").boolValue = true;
                receiverSettings.ApplyModifiedPropertiesWithoutUndo();
                target.transform.position = OnFloor(player.transform.position + player.transform.forward * 4f) + Vector3.up * .02f;
                target.transform.rotation = Quaternion.LookRotation(-player.transform.forward, Vector3.up);
                Undo.RegisterCreatedObjectUndo(target, "Build Stone Knockdown Test");
            }
            var practice = GameObject.Find("Stone_Target_Zombie");
            if (practice != null && practice.TryGetComponent(out ZombieImpactReceiver practiceReceiver))
            {
                var settings = new SerializedObject(practiceReceiver);
                settings.FindProperty("idlePracticeTarget").boolValue = true;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(player.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Stone ready: two pickup stones and Stone_Target_Zombie. Head hit knocks down for 3 seconds; body hit pushes.");
        }

        public static void BuildFromCommandLine()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Build();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        private static Vector3 OnFloor(Vector3 point)
        {
            return Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 6f)
                ? hit.point : point;
        }

        private static Mesh MakeMesh()
        {
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            Vector3[] source = { new(-1,t,0), new(1,t,0), new(-1,-t,0), new(1,-t,0),
                new(0,-1,t), new(0,1,t), new(0,-1,-t), new(0,1,-t),
                new(t,0,-1), new(t,0,1), new(-t,0,-1), new(-t,0,1) };
            int[] faces = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2,
                10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var vertices = new Vector3[faces.Length];
            var indices = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                int index = faces[i];
                vertices[i] = source[index].normalized * (.08f + (index % 3) * .004f);
                indices[i] = i;
            }
            var mesh = new Mesh { name = "Faceted Stone", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
