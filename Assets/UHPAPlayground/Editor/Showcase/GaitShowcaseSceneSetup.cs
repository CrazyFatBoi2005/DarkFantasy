using UHPA.Anatomy;
using System;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace UHPA.Playground.Editor
{
    /// <summary>Builds disposable showcase content without changing fixtures or other labs.</summary>
    public static class GaitShowcaseSceneSetup
    {
        public const string ScenePath = "Assets/UHPAPlayground/Scenes/GaitShowcase.unity";
        public const string TerrainScenePath = "Assets/UHPAPlayground/Scenes/TerrainShowcase.unity";
        private const string ProfilePath = "Assets/UHPAPlayground/Data/Profiles/GaitShowcase-phase-A.asset";
        private const string ExistingProfilePath = "Assets/UHPAPlayground/Data/Profiles/HealthyGait-phase-A.asset";

        [MenuItem("UHPA/Playground/Open Gait Showcase")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before opening Gait Showcase.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }
            RequireFixtures();
            var profile = AssetDatabase.LoadAssetAtPath<UHPAGaitProfile>(ProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<UHPAGaitProfile>();
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }
            var scene = BuildScene(false);
            if (!AssetDatabase.IsValidFolder("Assets/UHPAPlayground/Scenes"))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new InvalidOperationException("Could not save Gait Showcase scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("[UHPA] Gait Showcase saved: 9 stations, 30 runtime actors. Press Play to inspect.");
        }

        [MenuItem("UHPA/Playground/Rebuild Gait Showcase")]
        public static void Rebuild()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before rebuilding Gait Showcase.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(ScenePath);
            }
            Open();
        }

        [MenuItem("UHPA/Playground/Open Terrain Showcase")]
        public static void OpenTerrain()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before opening Terrain Showcase.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TerrainScenePath) != null)
            {
                EditorSceneManager.OpenScene(TerrainScenePath);
                return;
            }
            var scene = BuildTerrainScene(false);
            if (!AssetDatabase.IsValidFolder("Assets/UHPAPlayground/Scenes"))
                AssetDatabase.CreateFolder("Assets/UHPAPlayground", "Scenes");
            if (!EditorSceneManager.SaveScene(scene, TerrainScenePath))
                throw new InvalidOperationException("Could not save Terrain Showcase scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("[UHPA] Terrain Showcase saved: 12 stations (slopes, stairs, cross slope, backward, sideways, mantle, jumps, vaults). Press Play.");
        }

        [MenuItem("UHPA/Playground/Rebuild Terrain Showcase")]
        public static void RebuildTerrain()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before rebuilding Terrain Showcase.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(TerrainScenePath) != null)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(TerrainScenePath);
            }
            OpenTerrain();
        }

        /// <summary>Creates an unsaved scene; tests own and close this scene without touching ScenePath.</summary>
        public static Scene BuildScene(bool additive = true) => BuildScene(additive, false);

        /// <summary>Unsaved terrain showcase scene (tests own and close it).</summary>
        public static Scene BuildTerrainScene(bool additive = true) => BuildScene(additive, true);

        private static Scene BuildScene(bool additive, bool terrain)
        {
            var matrix = RequireFixtures();
            var profile = AssetDatabase.LoadAssetAtPath<UHPAGaitProfile>(ProfilePath);
            if (profile == null) profile = AssetDatabase.LoadAssetAtPath<UHPAGaitProfile>(ExistingProfilePath);
            float spacing = GaitShowcaseDirector.MeasureSpacing(matrix);
            var previous = SceneManager.GetActiveScene();
            Scene scene;
            if (Application.isPlaying)
            {
                scene = SceneManager.CreateScene(terrain ? "Terrain Showcase test" : "Gait Showcase test");
                SceneManager.SetActiveScene(scene);
            }
            else
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                    additive ? NewSceneMode.Additive : NewSceneMode.Single);
            try
            {
                var root = new GameObject(terrain ? "UHPA Terrain Showcase" : "UHPA Gait Showcase");
                var director = root.AddComponent<GaitShowcaseDirector>();
                director.Configure(matrix, profile);
                director.ConfigureTerrain(terrain);
                director.ConfigureFont(AssetDatabase.LoadAssetAtPath<Font>("Assets/TextMesh Pro/Fonts/LiberationSans.ttf"));
                float width = spacing * 4f;
                // Terrain: the 3 x 3 grid of stations, half a spacing of floor around it (stations 10–12 stand
                // beside it on their own floors).
                float depth = spacing * (terrain ? 3f : 2f);
                var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "Flat showcase floor";
                floor.transform.SetParent(root.transform, false);
                floor.transform.position = Vector3.down * .25f;
                floor.transform.localScale = new Vector3(width, .5f, depth);
                SetMaterial(floor, "Assets/UHPAPlayground/Data/HealthyLabFloor.mat");
                var grid = AssetDatabase.LoadAssetAtPath<Material>("Assets/UHPAPlayground/Data/HealthyLabGrid.mat");
                float gridStep = Mathf.Max(1f, spacing / 16f);
                for (int axis = 0; axis < 2; axis++)
                {
                    float extent = (axis == 0 ? width : depth) * .5f;
                    int count = Mathf.FloorToInt(extent / gridStep);
                    for (int i = -count; i <= count; i++)
                    {
                        var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        line.name = "Subtle floor grid";
                        line.transform.SetParent(root.transform, false);
                        line.transform.position = axis == 0
                            ? new Vector3(i * gridStep, .002f, 0)
                            : new Vector3(0, .002f, i * gridStep);
                        line.transform.localScale = axis == 0
                            ? new Vector3(.015f, .002f, depth)
                            : new Vector3(width, .002f, .015f);
                        UnityEngine.Object.DestroyImmediate(line.GetComponent<Collider>());
                        var renderer = line.GetComponent<Renderer>();
                        if (grid != null) renderer.sharedMaterial = grid;
                        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                    }
                }
                var light = new GameObject("Showcase key light").AddComponent<Light>();
                light.transform.SetParent(root.transform, false);
                light.type = LightType.Directional;
                light.intensity = 1.5f;
                light.transform.rotation = Quaternion.Euler(48, -30, 0);
                var camera = new GameObject("Main Camera").AddComponent<Camera>();
                camera.transform.SetParent(root.transform, false);
                camera.tag = "MainCamera";
                camera.nearClipPlane = .03f;
                camera.farClipPlane = Mathf.Max(300f, spacing * 12f);
                camera.fieldOfView = 55f;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.055f, .065f, .085f);
                camera.transform.position = new Vector3(-spacing * 1.7f, spacing * 2.7f, -spacing * 3.2f);
                camera.transform.LookAt(Vector3.zero);
                camera.gameObject.AddComponent<GaitShowcaseCamera>().Configure(director);
                return scene;
            }
            catch
            {
                if (Application.isPlaying) SceneManager.UnloadSceneAsync(scene);
                else EditorSceneManager.CloseScene(scene, true);
                throw;
            }
            finally
            {
                // Additive test construction must not redirect later test objects into our scene.
                if (additive && previous.IsValid() && previous.isLoaded)
                    SceneManager.SetActiveScene(previous);
            }
        }

        // The main game body (Watcher) leads the showcase; zombie and mannequin stay as comparison
        // bodies. Stored as an asset so the scene keeps its reference after reload.
        public const string ShowcaseFixturesPath = "Assets/UHPAPlayground/Data/ShowcaseFixtures.asset";
        private const string WatcherPrefabPath = "Assets/Game/Art/Watcher/WatcherShowcase.prefab";
        private const string WatcherModelPath = "Assets/Game/Art/Watcher/WatcherPlayer.fbx";
        private const string WatcherAnatomyPath = "Assets/Game/Art/Watcher/WatcherAnatomy.asset";

        private static DamageRiskMatrix RequireFixtures()
        {
            var lab = AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(LabFixtureBuilder.MatrixPath);
            if (lab == null || lab.Fixtures.Count != 3)
                throw new InvalidOperationException("Gait Showcase requires the three lab fixtures. Build lab fixtures first.");
            var watcher = AssetDatabase.LoadAssetAtPath<GameObject>(WatcherPrefabPath);
            var anatomy = AssetDatabase.LoadAssetAtPath<RigDefinition>(WatcherAnatomyPath);
            if (watcher == null || anatomy == null)
                throw new InvalidOperationException("Gait Showcase requires the Watcher showcase prefab: run Dark Fantasy > Watcher > Build UHPA Showcase Prefab.");
            var showcase = AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>(ShowcaseFixturesPath);
            if (showcase == null)
            {
                showcase = ScriptableObject.CreateInstance<DamageRiskMatrix>();
                AssetDatabase.CreateAsset(showcase, ShowcaseFixturesPath);
            }
            showcase.Configure(new[] { new LabRigFixture("Watcher", WatcherModelPath, watcher, anatomy), lab.Fixtures[1], lab.Fixtures[2] }, lab.Limits);
            EditorUtility.SetDirty(showcase);
            AssetDatabase.SaveAssetIfDirty(showcase);
            return showcase;
        }

        private static void SetMaterial(GameObject target, string path)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) target.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
