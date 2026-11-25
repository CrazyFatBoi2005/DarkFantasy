using System;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Map;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FranksConveyorMapSetup
    {
        const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        const string DefinitionPath = "Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset";
        static readonly Rect Bounds = new Rect(-64, -192, 264, 344);
        const int SampleSize = 384;

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var player = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<PlayerBodyMover>(true))
                .Single(o => o.gameObject.name == "Player");
            var definition = AssetDatabase.LoadAssetAtPath<MapDefinition>(DefinitionPath);
            if (!definition)
            {
                definition = ScriptableObject.CreateInstance<MapDefinition>();
                AssetDatabase.CreateAsset(definition, DefinitionPath);
                var data = new SerializedObject(definition);
                data.FindProperty("locationId").stringValue = "franks-conveyor";
                data.FindProperty("worldBounds").rectValue = Bounds;
                data.FindProperty("cellSize").floatValue = 2;
                var floors = data.FindProperty("floors");
                floors.arraySize = 2;
                SetFloor(floors.GetArrayElementAtIndex(0), definition, "surface", "Farm", -13, 30, 1,
                    new Rect(-40, -120, 250, 238), Surface, new[]
                {
                    ("Portal", new Vector2(0, -98)), ("Frank's house", Vector2.zero),
                    ("Yard", new Vector2(0, 29)), ("Lift", new Vector2(0, 89.5f)),
                    ("Castle", new Vector2(180, -7))
                });
                SetFloor(floors.GetArrayElementAtIndex(1), definition, "lower", "Intake", -34, -13, -25,
                    new Rect(-32, 76, 91, 74), Lower, new[]
                {
                    ("Lift", new Vector2(0, 89.5f)), ("Storage", new Vector2(35, 124)),
                    ("Intake", new Vector2(17.5f, 134.25f)), ("Controls", new Vector2(-10.65f, 127.3f))
                });
                data.ApplyModifiedPropertiesWithoutUndo();
                if (!definition.IsValid) throw new InvalidOperationException("Invalid farm map bounds.");
            }
            var map = Object.FindAnyObjectByType<MapSession>();
            if (!map) map = new GameObject("FranksConveyor · Field map").AddComponent<MapSession>();
            var settings = new SerializedObject(map);
            settings.FindProperty("definition").objectReferenceValue = definition;
            settings.FindProperty("offlinePlayer").objectReferenceValue = player.transform;
            settings.FindProperty("campaignId").stringValue = "franks-conveyor";
            settings.FindProperty("toggleKey").intValue = (int)Key.M;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("FRANKS_MAP_SETUP_OK");
        }

        static void SetFloor(SerializedProperty floor, MapDefinition asset, string id, string label, float min, float max,
            float markerHeight, Rect overview, Func<Vector2, Color32> paint, (string, Vector2)[] labels)
        {
            floor.FindPropertyRelative("id").stringValue = id;
            floor.FindPropertyRelative("label").stringValue = label;
            floor.FindPropertyRelative("minHeight").floatValue = min;
            floor.FindPropertyRelative("maxHeight").floatValue = max;
            floor.FindPropertyRelative("markerHeight").floatValue = markerHeight;
            floor.FindPropertyRelative("overviewBounds").rectValue = overview;
            var texture = new Texture2D(SampleSize, SampleSize, TextureFormat.RGB24, false) { name = label, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[SampleSize * SampleSize];
            for (int y = 0; y < SampleSize; y++)
                for (int x = 0; x < SampleSize; x++)
                    pixels[x + y * SampleSize] = paint(new Vector2(
                        Mathf.Lerp(Bounds.xMin, Bounds.xMax, (x + .5f) / SampleSize),
                        Mathf.Lerp(Bounds.yMin, Bounds.yMax, (y + .5f) / SampleSize)));
            texture.SetPixels32(pixels);
            texture.Apply();
            AssetDatabase.AddObjectToAsset(texture, asset);
            floor.FindPropertyRelative("plan").objectReferenceValue = texture;
            var landmarks = floor.FindPropertyRelative("landmarks");
            landmarks.arraySize = labels.Length;
            for (int i = 0; i < labels.Length; i++)
            {
                var landmark = landmarks.GetArrayElementAtIndex(i);
                landmark.FindPropertyRelative("label").stringValue = labels[i].Item1;
                landmark.FindPropertyRelative("position").vector2Value = labels[i].Item2;
            }
        }

        static Color32 Surface(Vector2 p)
        {
            // shortcut: known gameplay route and footprints; replace these with authored floor art when available.
            bool estate = new Rect(-40, -102, 78, 200).Contains(p);
            bool road = new Rect(-40, -102, 78, 94).Contains(p) && Mathf.Abs(p.x - TerrainRemodelPass.HillRoadCentre(p.y)) < 2.2f;
            bool yardRoad = new Rect(-2, 19, 4, 69).Contains(p);
            bool house = new Rect(-10, -5.6f, 20, 25).Contains(p);
            bool lift = new Rect(-3, 86, 6, 7).Contains(p);
            bool hub = new Rect(164, -26, 35, 39).Contains(p);
            if (house || lift || hub) return new Color32(68, 57, 48, 255);
            if (road || yardRoad) return new Color32(126, 112, 80, 255);
            return estate ? new Color32(87, 88, 68, 255) : new Color32(45, 50, 45, 255);
        }

        static Color32 Lower(Vector2 p)
        {
            p.y -= 89.5f;
            bool route = new Rect(-2, 0, 4, 9).Contains(p) || new Rect(0, 6, 31.5f, 3).Contains(p)
                || new Rect(28.5f, 7, 3, 39).Contains(p) || new Rect(-7, 43, 38, 4).Contains(p)
                || new Rect(-9.5f, 43, 5.5f, 9).Contains(p) || new Rect(6.5f, 27, 3, 18).Contains(p);
            bool room = new Rect(33, 17, 6.5f, 10).Contains(p) || new Rect(33, 30, 6.5f, 9).Contains(p)
                || new Rect(12, 43, 12, 8).Contains(p) || new Rect(-14, 35, 7, 10).Contains(p);
            return route ? new Color32(141, 125, 88, 255) : room ? new Color32(98, 86, 67, 255) : new Color32(39, 35, 29, 255);
        }
    }
}
