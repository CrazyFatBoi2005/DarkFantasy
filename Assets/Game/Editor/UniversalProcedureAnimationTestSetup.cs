using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    public static class UniversalProcedureAnimationTestSetup
    {
        const string SceneName = "UniversalProcedureAnimationTest";
        const string MaterialsFolder = "Assets/Game/Materials/UniversalProcedureAnimationTest";

        [MenuItem("Dark Fantasy/Tests/Prepare Universal Procedure Animation Scene")]
        public static void Prepare()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying || scene.name != SceneName)
                throw new InvalidOperationException("Open UniversalProcedureAnimationTest outside Play first.");

            var stage = Root(scene, "TestStage");
            var environment = Child(stage.transform, "Environment");
            var markings = Child(stage.transform, "Markings");
            Child(stage.transform, "TestSubjects");
            var floorMaterial = Material("StageFloor", new Color(.29f, .33f, .38f), false);
            var gridMaterial = Material("StageGrid", new Color(.48f, .53f, .59f), true);
            var accentMaterial = Material("StageAccent", new Color(.95f, .64f, .19f), true);
            var xMaterial = Material("StageAxisX", new Color(.85f, .24f, .20f), true);
            var zMaterial = Material("StageAxisZ", new Color(.20f, .53f, .92f), true);

            var floor = environment.transform.Find("TestFloor")?.gameObject
                ?? scene.GetRootGameObjects().FirstOrDefault(g => g.name == "TestFloor");
            if (floor == null)
            {
                floor = ShapeGenerator.GenerateCube(PivotLocation.Center, Vector3.one).gameObject;
                floor.name = "TestFloor";
                Undo.RegisterCreatedObjectUndo(floor, "Create test platform");
            }
            Undo.RecordObject(floor.transform, "Position test platform");
            floor.transform.SetParent(environment.transform, false);
            floor.transform.localPosition = new Vector3(0f, -.25f, 0f);
            floor.transform.localRotation = Quaternion.identity;
            floor.transform.localScale = new Vector3(20f, .5f, 20f);
            floor.GetComponent<MeshRenderer>().sharedMaterial = floorMaterial;
            var meshCollider = floor.GetComponent<MeshCollider>();
            if (meshCollider != null) Undo.DestroyObjectImmediate(meshCollider);
            var box = floor.GetComponent<BoxCollider>();
            if (box == null) box = Undo.AddComponent<BoxCollider>(floor);
            box.center = Vector3.zero; box.size = Vector3.one; box.isTrigger = false;

            for (int offset = -8; offset <= 8; offset += 2)
            {
                if (offset == 0) continue;
                Line(markings.transform, "GridX_" + offset, gridMaterial, .015f,
                    new Vector3(-10f, .006f, offset), new Vector3(10f, .006f, offset));
                Line(markings.transform, "GridZ_" + offset, gridMaterial, .015f,
                    new Vector3(offset, .006f, -10f), new Vector3(offset, .006f, 10f));
            }
            Line(markings.transform, "AxisX", xMaterial, .045f,
                new Vector3(-9.9f, .012f, 0f), new Vector3(9.9f, .012f, 0f));
            Line(markings.transform, "AxisZ", zMaterial, .045f,
                new Vector3(0f, .012f, -9.9f), new Vector3(0f, .012f, 9.9f));
            Line(markings.transform, "Boundary", accentMaterial, .07f,
                new Vector3(-9.95f,.012f,-9.95f), new Vector3(-9.95f,.012f,9.95f),
                new Vector3(9.95f,.012f,9.95f), new Vector3(9.95f,.012f,-9.95f),
                new Vector3(-9.95f,.012f,-9.95f));
            var spawn = Child(stage.transform, "SpawnPoint");
            spawn.transform.localPosition = new Vector3(0f, .02f, -4f);
            Line(markings.transform, "SpawnMarker", accentMaterial, .055f,
                new Vector3(-.4f,.014f,-4.4f), new Vector3(-.4f,.014f,-3.6f),
                new Vector3(.4f,.014f,-3.6f), new Vector3(.4f,.014f,-4.4f),
                new Vector3(-.4f,.014f,-4.4f));

            var camera = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)).FirstOrDefault();
            if (camera == null) camera = Undo.AddComponent<Camera>(Root(scene, "Main Camera"));
            Undo.RecordObject(camera.transform, "Set overview camera");
            Undo.RecordObject(camera, "Set overview camera");
            camera.tag = "MainCamera";
            camera.transform.position = new Vector3(16f, 16f, -20f);
            camera.transform.LookAt(Vector3.zero);
            camera.orthographic = false; camera.fieldOfView = 50f;
            camera.nearClipPlane = .1f; camera.farClipPlane = 100f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.055f, .07f, .09f);
            if (camera.GetComponent<AudioListener>() == null) Undo.AddComponent<AudioListener>(camera.gameObject);
            var light = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true))
                .FirstOrDefault(l => l.type == LightType.Directional);
            if (light == null) light = Undo.AddComponent<Light>(Root(scene, "Directional Light"));
            Undo.RecordObject(light, "Set stage light");
            Undo.RecordObject(light.transform, "Set stage light");
            light.type = LightType.Directional; light.intensity = 1.5f;
            light.color = Color.white; light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.42f, .46f, .52f);
            RenderSettings.fog = false;
            UHPA.Playground.Editor.UHPAPlaygroundSetup.Prepare(scene, null);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save test scene.");
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = floor;
            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.Euler(45f, -35f, 0f), 20f);
            Debug.Log("[DarkFantasy] Prepared animation test stage: 20x20m floor, 2m grid, axes, spawn, overview camera and light.");
        }

        static GameObject Root(Scene scene, string name)
        {
            var existing = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (existing != null) return existing;
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            Undo.RegisterCreatedObjectUndo(go, "Create stage group");
            return go;
        }

        static GameObject Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing.gameObject;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(go, "Create stage object");
            return go;
        }

        static Material Material(string name, Color color, bool unlit)
        {
            if (!AssetDatabase.IsValidFolder(MaterialsFolder))
                AssetDatabase.CreateFolder("Assets/Game/Materials", SceneName);
            string path = MaterialsFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP shader missing.");
            material = new Material(shader) { name = name };
            material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static void Line(Transform parent, string name, Material material, float width, params Vector3[] points)
        {
            var go = Child(parent, name);
            var line = go.GetComponent<LineRenderer>();
            if (line == null) line = Undo.AddComponent<LineRenderer>(go);
            Undo.RecordObject(line, "Set stage marking");
            line.useWorldSpace = false; line.loop = false;
            line.positionCount = points.Length; line.SetPositions(points);
            line.startWidth = width; line.endWidth = width;
            line.sharedMaterial = material; line.startColor = Color.white; line.endColor = Color.white;
            line.shadowCastingMode = ShadowCastingMode.Off; line.receiveShadows = false;
            line.alignment = LineAlignment.TransformZ;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Points describe the ground plane in stage coordinates, independent of line facing.
            line.useWorldSpace = true;
            EditorUtility.SetDirty(line);
        }
    }
}
