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
    public static partial class LowerShiftIntegration
    {
        public const string FarmScene = "Assets/Game/Scenes/FranksConveyor.unity";
        public const string Art = "Assets/Game/Art/LowerConveyorCreatures/";
        private static readonly string[] CargoPrefabs =
        {
            "Owlbear", "Cockatrice", "RustMonster", "BlinkDog", "Basilisk",
            "CockatriceNight", LowerConveyorCreatureArt.NightHound, "HumanEyedSheep"
        };

        [MenuItem("Dark Fantasy/Franks Conveyor/Authoring/Install Lower Shift")]
        public static void Install() => BindCargo(true);

        [MenuItem("Dark Fantasy/Franks Conveyor/Authoring/Place Imported Cargo")]
        public static void PlaceImportedCargo()
        {
            LowerConveyorCreatureArt.Bake();
            BindCargo(false);
            CreaturePensSetup.PlaceImportedCargo();
        }

        private static void BindCargo(bool requireAll)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Install the lower shift in Edit Mode.");

            var scene = SceneManager.GetActiveScene();
            if (scene.isDirty) throw new InvalidOperationException("Save the open scene before installing the lower shift.");
            if (scene.path != FarmScene) scene = EditorSceneManager.OpenScene(FarmScene);
            LowerConveyorCreatureArt.BakeNightSkins();
            var prefabs = CargoPrefabs.Select(id => AssetDatabase.LoadAssetAtPath<GameObject>(Art + id + ".prefab")).ToArray();
            var missing = CargoPrefabs.Where((_, i) => !prefabs[i]).Distinct().ToArray();
            if (missing.Length > 0)
            {
                string message = "Cargo prefabs awaiting authoring: " + string.Join(", ", missing);
                if (requireAll) throw new InvalidOperationException(message);
                Debug.LogWarning(message);
            }

            LowerBunkerStraightDock.Apply(scene);
            var sorting = ComponentInScene<ConveyorSorting>(scene);
            var serialized = new SerializedObject(sorting);
            var animals = serialized.FindProperty("animals");
            if (animals.arraySize != prefabs.Length)
                throw new InvalidOperationException("Expected eight cargo deliveries in the authored shift.");
            for (int i = 0; i < animals.arraySize; i++)
            {
                if (prefabs[i]) ReplaceVisual(animals.GetArrayElementAtIndex(i), prefabs[i], scene, i);
            }
            FitCargoToLowerDeck(scene);
            if (prefabs[6]) LowerBunkerStraightDock.InstallSevenReveal(scene);
            BindSpawns(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the lower shift.");
            LowerBunkerStraightDock.BakeMap();
            AssetDatabase.SaveAssets();
        }

        public static void InstallNightCargo(Scene scene)
        {
            LowerConveyorCreatureArt.BakeNightSkins();
            var data = new SerializedObject(ComponentInScene<ConveyorSorting>(scene));
            var roster = data.FindProperty("animals");
            for (int index = 5; index <= 6; index++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Art + CargoPrefabs[index] + ".prefab");
                if (!prefab) throw new InvalidOperationException($"Missing delivery {index + 1} prefab.");
                ReplaceVisual(roster.GetArrayElementAtIndex(index), prefab, scene, index);
            }
            FitCargoToLowerDeck(scene);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        internal static void ReplaceVisual(SerializedProperty entry, GameObject prefab, Scene scene, int i)
        {
            var visual = entry.FindPropertyRelative("visual");
            var old = (GameObject)visual.objectReferenceValue;
            if (!old) throw new InvalidOperationException($"Missing authored cargo for delivery {i + 1}.");
            if (PrefabUtility.GetCorrespondingObjectFromSource(old) == prefab) return;

            var placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            placed.name = $"Delivery {i + 1:00} | {CargoPrefabs[i]}";
            placed.transform.SetParent(old.transform.parent, false);
            placed.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            placed.SetActive(false);
            PrefabUtility.RecordPrefabInstancePropertyModifications(placed);
            visual.objectReferenceValue = placed;
            // Apply the replacement before destroying the previous reference.
            entry.serializedObject.ApplyModifiedPropertiesWithoutUndo();
            Object.DestroyImmediate(old);
        }

        internal static void BindSpawns(Scene scene)
        {
            var lobby = new SerializedObject(ComponentInScene<FarmSheepPlaytest>(scene));
            var markers = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .Single(t => t.name == "Markers" && t.parent && t.parent.name == "Straight Dock");
            BindStartSlots(lobby, markers, "daySpawnSlots", "Day Entry");
            BindStartSlots(lobby, markers, "nightSpawnSlots", "Night Entry");
            lobby.ApplyModifiedPropertiesWithoutUndo();
        }

        private static T ComponentInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();

        private static void BindStartSlots(SerializedObject lobby, Transform markers, string field, string groupName)
        {
            var group = markers.Find(groupName);
            var slots = lobby.FindProperty(field);
            if (!group || group.childCount != 4 || slots == null)
                throw new InvalidOperationException($"Missing four authored spawn slots in {groupName}.");
            slots.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                var slot = group.Find($"Slot {i + 1}");
                if (!slot) throw new InvalidOperationException($"Missing {groupName} slot {i + 1}.");
                slots.GetArrayElementAtIndex(i).objectReferenceValue = slot;
            }
        }
    }
}
