using System;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class InteractiveWellSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/InteractiveWell.unity";
        private const string Art = "Assets/Game/Art/InteractiveWell/";
        private const string PrefabPath = Art + "InteractiveWell.prefab";

        [MenuItem("Dark Fantasy/Review/Open Interactive Well")]
        public static void Open()
        {
            if (!EditorApplication.isPlaying && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        public static void Build()
        {
            if (EditorApplication.isPlaying || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Save the active scene and stop Play Mode first.");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Interactive Well");
            var well = Model("WellOpen.glb", root.transform);
            const float wellScale = 3.25f;
            well.localScale = Vector3.one * wellScale;
            well.localPosition = Vector3.up * (wellScale * .5f);
            foreach (var filter in well.GetComponentsInChildren<MeshFilter>())
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;

            var pivot = new GameObject("Crank Pivot").transform;
            pivot.SetParent(root.transform, false);
            // glTFast mirrors X on import; the referenced bearing is on the Unity -X side.
            pivot.localPosition = new Vector3(-.48f, .5515f, .0012f) * wellScale;
            const float crankScale = .79f;
            var crank = Model("Crank.glb", pivot);
            crank.localScale = Vector3.one * crankScale;
            crank.localPosition = new Vector3(-.194f, -.2735f, .00275f) * crankScale;

            var hub = new GameObject("Crank Interaction");
            hub.transform.SetParent(root.transform, false);
            hub.transform.localPosition = pivot.localPosition + Vector3.left * .05f;
            hub.AddComponent<WellCrank>().Configure(pivot);
            hub.GetComponent<BoxCollider>().size = new Vector3(.30f, .29f, .29f);
            hub.AddComponent<ConveyorInteraction>().Configure(FarmAction.Crank, "удерживать: крутить рукоять", null);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.AutomatedAction);

            var ground = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Floor.mat");
            const float hole = .86f;
            const float yard = 7f;
            float side = yard - hole, center = (yard + hole) * .5f;
            Floor("Ground west", new Vector3(-center, -.14f, 0), new Vector3(side, .28f, yard * 2), ground);
            Floor("Ground east", new Vector3(center, -.14f, 0), new Vector3(side, .28f, yard * 2), ground);
            Floor("Ground south", new Vector3(0, -.14f, -center), new Vector3(hole * 2, .28f, side), ground);
            Floor("Ground north", new Vector3(0, -.14f, center), new Vector3(hole * 2, .28f, side), ground);
            Floor("Recessed shaft floor", Vector3.down * 1.3f, new Vector3(hole * 2, .28f, hole * 2),
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Stone.mat"));

            var player = new GameObject("Player");
            player.transform.position = new Vector3(-3.25f, .06f, -2.65f);
            var aim = Quaternion.LookRotation(hub.transform.position - (player.transform.position + Vector3.up * 1.66f));
            player.transform.rotation = Quaternion.Euler(0f, aim.eulerAngles.y, 0f);
            var camera = new GameObject("Player Camera").AddComponent<Camera>();
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = Vector3.up * 1.66f;
            camera.transform.rotation = aim;
            camera.tag = "MainCamera";
            camera.fieldOfView = 55f;
            camera.nearClipPlane = .05f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(44, 45, 53, 255);
            camera.gameObject.AddComponent<AudioListener>();
            var mover = player.AddComponent<FirstPersonController>();
            var moveSettings = new SerializedObject(mover);
            moveSettings.FindProperty("cameraPivot").objectReferenceValue = camera.transform;
            moveSettings.FindProperty("showDebugOverlay").boolValue = false;
            moveSettings.ApplyModifiedPropertiesWithoutUndo();
            var capsule = player.GetComponent<CharacterController>();
            capsule.radius = .28f;
            capsule.height = 1.8f;
            capsule.center = Vector3.up * .9f;
            player.AddComponent<ConveyorPlayerInteraction>();

            var key = new GameObject("Warm Key").AddComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(41, 24, 0);
            key.color = new Color(1f, .92f, .80f);
            key.intensity = 2.0f;
            key.shadows = LightShadows.Soft;
            key.shadowNormalBias = .65f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.45f, .46f, .49f);

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not save well review scene.");
            AssetDatabase.SaveAssets();
        }

        private static void Floor(string name, Vector3 position, Vector3 scale, Material material)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = name;
            floor.transform.position = position;
            floor.transform.localScale = scale;
            floor.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Transform Model(string file, Transform parent)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Art + file);
            if (!asset) throw new InvalidOperationException("Missing model: " + file);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            model.transform.SetParent(parent, false);
            return model.transform;
        }
    }
}
