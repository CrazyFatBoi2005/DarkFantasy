using DarkFantasy.Tests;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    public static class SheepWalkaroundLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/SheepWalkaroundLab.unity";
        private const string SheepAssets = "Assets/Game/Art/Sheep/GaitV4/";
        [MenuItem("Dark Fantasy/Sheep/Open Sheep Walkaround Lab")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[DarkFantasy] Stop Play before opening the sheep walkaround lab."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null) Build();
            EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Dark Fantasy/Sheep/Build Sheep Walkaround Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[DarkFantasy] Stop Play before building the sheep walkaround lab."); return; }
            var existing = SceneManager.GetSceneByPath(ScenePath);
            if (existing.IsValid() && existing.isLoaded) { Debug.LogWarning("[DarkFantasy] Close SheepWalkaroundLab before rebuilding it."); return; }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SheepAssets + "AnimatedSheepV4.prefab");
            if (prefab == null) throw new System.InvalidOperationException("The v4 sheep prefab is missing.");
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .59f, .63f);
                var floorMaterial = AssetDatabase.LoadAssetAtPath<Material>(SheepAssets + "ReviewFloor.mat");
                Box("Level review ground", new Vector3(0, -.15f, 0), new Vector3(20, .3f, 20), floorMaterial);
                Box("North boundary", new Vector3(0, .5f, 10), new Vector3(20, 1, .2f), floorMaterial);
                Box("South boundary", new Vector3(0, .5f, -10), new Vector3(20, 1, .2f), floorMaterial);
                Box("West boundary", new Vector3(-10, .5f, 0), new Vector3(.2f, 1, 20), floorMaterial);
                Box("East boundary", new Vector3(10, .5f, 0), new Vector3(.2f, 1, 20), floorMaterial);
                var sun = new GameObject("Soft daylight", typeof(Light)); var light = sun.GetComponent<Light>();
                light.type = LightType.Directional; light.intensity = 1.4f; light.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(45, -35, 0);
                var carrier = new GameObject("Walking sheep — path carrier", typeof(Rigidbody));
                var body = carrier.GetComponent<Rigidbody>(); body.isKinematic = true; body.useGravity = false; body.interpolation = RigidbodyInterpolation.Interpolate;
                var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene); model.transform.SetParent(carrier.transform, false);
                var animator = model.GetComponentInChildren<Animator>();
                animator.applyRootMotion = false; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                // FBX rest axes differ from Unity forward: derive heading from the authored skeleton.
                Transform head = null, hips = null;
                foreach (var bone in model.GetComponentsInChildren<Transform>()) { if (bone.name == "head") head = bone; if (bone.name == "Hips") hips = bone; }
                if (head != null && hips != null)
                {
                    var forward = Vector3.ProjectOnPlane(head.position - hips.position, Vector3.up);
                    if (forward.sqrMagnitude > .000001f) model.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(forward));
                }
                var renderer = model.GetComponentInChildren<SkinnedMeshRenderer>();
                var bounds = renderer.bounds;
                var collider = carrier.AddComponent<BoxCollider>(); collider.center = carrier.transform.InverseTransformPoint(bounds.center);
                collider.size = new Vector3(Mathf.Max(.2f, bounds.size.x * .8f), Mathf.Max(.3f, bounds.size.y * .85f), Mathf.Max(.3f, bounds.size.z * .8f));
                carrier.transform.rotation = Quaternion.LookRotation(Vector3.back);
                var controls = carrier.AddComponent<SheepWalkaroundLabControls>(); var settings = new SerializedObject(controls);
                settings.FindProperty("sheepBody").objectReferenceValue = body; settings.FindProperty("sheepAnimator").objectReferenceValue = animator;
                settings.FindProperty("sheepRenderer").objectReferenceValue = renderer;
                settings.FindProperty("normalMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SheepAssets + "SheepV4.mat");
                settings.FindProperty("humanEyesMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(SheepAssets + "SheepV4HumanEyes.mat");
                settings.FindProperty("reviewPipeline").objectReferenceValue = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(SheepAssets + "ReviewPipeline.asset");
                settings.ApplyModifiedPropertiesWithoutUndo();
                var player = new GameObject("Walkaround player", typeof(CharacterController)); player.transform.position = new Vector3(-1.5f, .02f, -2.8f); player.transform.rotation = Quaternion.Euler(0, 28, 0);
                var capsule = player.GetComponent<CharacterController>(); capsule.height = 1.7f; capsule.center = new Vector3(0, .85f, 0); capsule.radius = .25f;
                var eye = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); eye.tag = "MainCamera"; eye.transform.SetParent(player.transform, false); eye.transform.localPosition = new Vector3(0, 1.55f, 0);
                var camera = eye.GetComponent<Camera>(); camera.nearClipPlane = .03f; camera.farClipPlane = 60; camera.fieldOfView = 65; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.28f, .36f, .43f);
                var mover = player.AddComponent<FirstPersonController>(); var playerSettings = new SerializedObject(mover);
                playerSettings.FindProperty("cameraPivot").objectReferenceValue = eye.transform; playerSettings.FindProperty("showDebugOverlay").boolValue = false; playerSettings.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.SaveScene(scene, ScenePath);
                AddTwentyToCurrentScene();
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[DarkFantasy] Sheep Walkaround Lab built: walking v4 sheep, first-person controller, pause and eye toggle.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous); }
        }
        [MenuItem("Dark Fantasy/Sheep/Add 20 Sheep To Current Walkaround Lab")]
        public static void AddTwentyToCurrentScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Exit Play before adding sheep.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) throw new System.InvalidOperationException("Open SheepWalkaroundLab first; this operation never switches or rebuilds scenes.");
            SheepWalkaroundLabControls controls = null;
            foreach (var root in scene.GetRootGameObjects()) { controls = root.GetComponentInChildren<SheepWalkaroundLabControls>(); if (controls != null) break; }
            if (controls == null) throw new System.InvalidOperationException("Existing sheep controls not found.");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Add wandering sheep to current lab");
            var agents = new System.Collections.Generic.List<SheepWanderAgent>();
            foreach (var root in scene.GetRootGameObjects()) agents.AddRange(root.GetComponentsInChildren<SheepWanderAgent>());
            var original = controls.gameObject;
            var originalAgent = original.GetComponent<SheepWanderAgent>();
            if (originalAgent == null) { originalAgent = Undo.AddComponent<SheepWanderAgent>(original); agents.Add(originalAgent); ConfigureAgent(originalAgent, 1); }
            var sourceBounds = original.GetComponentInChildren<SkinnedMeshRenderer>().bounds;
            float minimumSpawnDistance = Mathf.Max(2.1f, new Vector2(sourceBounds.extents.x, sourceBounds.extents.z).magnitude * 2 + .1f);
            var originalSettings = new SerializedObject(originalAgent);
            originalSettings.FindProperty("separationDistance").floatValue = Mathf.Max(1.5f, minimumSpawnDistance - .1f); originalSettings.ApplyModifiedProperties();
            var candidates = new System.Collections.Generic.List<Vector3>();
            for (int x = 0; x < 6; x++) for (int z = 0; z < 5; z++) candidates.Add(new Vector3(-6.75f + x * 2.7f, original.transform.position.y, -5.4f + z * 2.7f));
            var rng = new System.Random(73019);
            for (int i = candidates.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); var temporary = candidates[i]; candidates[i] = candidates[j]; candidates[j] = temporary; }
            var player = UnityEngine.Object.FindFirstObjectByType<FirstPersonController>();
            foreach (var position in candidates)
            {
                if (agents.Count >= 20) break;
                bool free = true;
                foreach (var agent in agents) { var d = agent.transform.position - position; d.y = 0; if (d.sqrMagnitude < minimumSpawnDistance * minimumSpawnDistance) { free = false; break; } }
                if (player != null) { var d = player.transform.position - position; d.y = 0; if (d.sqrMagnitude < 1.5f * 1.5f) free = false; }
                if (!free) continue;
                var copy = UnityEngine.Object.Instantiate(original); copy.name = "Wandering sheep " + (agents.Count + 1).ToString("00");
                SceneManager.MoveGameObjectToScene(copy, scene); Undo.RegisterCreatedObjectUndo(copy, "Add sheep");
                Undo.DestroyObjectImmediate(copy.GetComponent<SheepWalkaroundLabControls>());
                copy.transform.position = position; copy.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0);
                var agentCopy = copy.GetComponent<SheepWanderAgent>(); ConfigureAgent(agentCopy, agents.Count + 1); agents.Add(agentCopy);
            }
            var so = new SerializedObject(controls); var flock = so.FindProperty("flock"); flock.arraySize = agents.Count;
            for (int i = 0; i < agents.Count; i++) flock.GetArrayElementAtIndex(i).objectReferenceValue = agents[i];
            so.ApplyModifiedProperties(); Undo.CollapseUndoOperations(group); EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Wandering sheep: " + agents.Count + "; original transform and user scene edits preserved. Scene intentionally not saved.");
        }
        private static void ConfigureAgent(SheepWanderAgent agent, int seed)
        {
            var so = new SerializedObject(agent); so.FindProperty("animator").objectReferenceValue = agent.GetComponentInChildren<Animator>();
            so.FindProperty("wool").objectReferenceValue = agent.GetComponentInChildren<SkinnedMeshRenderer>();
            so.FindProperty("randomSeed").intValue = seed;
            so.ApplyModifiedProperties();
        }
        private static void Box(string name, Vector3 position, Vector3 size, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube); box.name = name; box.transform.position = position; box.transform.localScale = size; box.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
