using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>Builds assets and adds a missing test rig. Caller owns scene opening/saving.</summary>
    public static class StoneCannonSetup
    {
        public const string PrefabPath = "Assets/Game/Prefabs/StoneCannon.prefab";
        public const string SceneObjectName = "Stone_Cannon_Test";

        [MenuItem("Dark Fantasy/Build Stone Cannon Test")]
        public static void Build()
        {
            HeldItem stone = AssetDatabase.LoadAssetAtPath<GameObject>(StoneItemSetup.PrefabPath)?.GetComponent<HeldItem>();
            if (stone == null) { Debug.LogError("Build Stone Knockdown Test first: Item_Stone is required."); return; }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
            {
                var root = new GameObject("StoneCannon");
                var cannon = root.AddComponent<StoneCannon>();
                var baseObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseObject.name = "Stone base";
                baseObject.transform.SetParent(root.transform, false);
                baseObject.transform.localPosition = Vector3.down * .6f;
                baseObject.transform.localScale = new Vector3(.65f, 1.1f, .65f);
                var barrel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                barrel.name = "Barrel";
                barrel.transform.SetParent(root.transform, false);
                barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                barrel.transform.localScale = new Vector3(.36f, .48f, .36f);
                var muzzle = new GameObject("Muzzle").transform;
                muzzle.SetParent(root.transform, false);
                muzzle.localPosition = Vector3.forward * 1.05f;
                Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/Stone/Stone.mat");
                baseObject.GetComponent<Renderer>().sharedMaterial = material;
                barrel.GetComponent<Renderer>().sharedMaterial = material;
                var settings = new SerializedObject(cannon);
                settings.FindProperty("stonePrefab").objectReferenceValue = stone;
                settings.FindProperty("muzzle").objectReferenceValue = muzzle;
                settings.ApplyModifiedPropertiesWithoutUndo();
                prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Object.DestroyImmediate(root);
            }
            // Upgrade the physical exit on existing prefab instances too. A generous distance
            // from the barrel tip avoids backward speculative CCD contacts at high shot speed.
            GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                Transform exit = contents.transform.Find("Muzzle");
                if (exit != null && !Mathf.Approximately(exit.localPosition.z, 1.05f))
                {
                    exit.localPosition = Vector3.forward * 1.05f;
                    PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (GameObject.Find(SceneObjectName) != null) return;
            GameObject player = GameObject.Find("Player");
            if (player == null) { Debug.Log("Cannon prefab ready. Open DarkFantasy_Test to add the test rig."); return; }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = SceneObjectName;
            var ragdoll = player.GetComponent<ZombieRagdoll>();
            Vector3 head = player.transform.position + Vector3.up * 1.6f;
            if (ragdoll != null && ragdoll.GetHeadSphere(out Vector3 centre, out _)) head = centre;
            Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            instance.transform.position = head + forward * 3.5f + right * 1.25f;
            instance.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(head - instance.transform.position, Vector3.up), Vector3.up);
            // Keep the stand on the floor even when the character's head height changes.
            Vector3 floorProbe = instance.transform.position + instance.transform.right * .8f + Vector3.up * .5f;
            if (Physics.Raycast(floorProbe, Vector3.down, out RaycastHit floor, 12f, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform stand = instance.transform.Find("Stone base");
                float height = Mathf.Max(.2f, instance.transform.position.y - floor.point.y - .1f);
                stand.localPosition = Vector3.down * (height * .5f + .1f);
                stand.localScale = new Vector3(.65f, height, .65f);
            }
            Undo.RegisterCreatedObjectUndo(instance, "Build Stone Cannon Test");
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(player.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Cannon ready: Esc frees cursor; click the test panel for one real shot at your head.");
        }
    }
}
