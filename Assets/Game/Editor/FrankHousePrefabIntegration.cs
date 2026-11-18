using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankHousePrefabIntegration
    {
        public const string HouseScene = "Assets/Game/Scenes/Tests/FrankHouseFirstFloor.unity";
        public const string FarmScene = "Assets/Game/Scenes/FranksConveyor.unity";
        public const string Art = "Assets/Game/Art/FranksFarmArchitecture/FrankHouse";
        public const string PrefabPath = Art + "/FrankHouse.prefab";
        const string HouseName = "Frank's house | three-floor greybox";
        static readonly Vector3 FarmPosition = new(-4.0716f, 6, 5.0752f);

        [MenuItem("Dark Fantasy/House/Package saved house as shared prefab")]
        public static void Package()
        {
            RequireSaved(HouseScene);
            var scene = SceneManager.GetActiveScene();
            var house = scene.GetRootGameObjects().Single(g => g.name == HouseName);
            if (PrefabUtility.IsPartOfPrefabInstance(house)) throw new InvalidOperationException("House is already packaged; edit its shared prefab.");
            var layout = house.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.GetEntityId(), t => (t.localPosition,t.localRotation,t.localScale));
            var channel = scene.GetRootGameObjects().Single(g => g.name == "Frank house | shared noise");
            channel.transform.SetParent(house.transform, true);
            // Test approaches belong to the sandbox; the ladder and its anchors travel with the house.
            var approaches = new GameObject("House sandbox | approach paving");
            foreach (var name in new[] {"Path from the front door", "Ladder approach"})
                house.transform.Find("Outer route/" + name).SetParent(approaches.transform, true);
            var preview = scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FrankHousePlaytest>()).Single();
            var previewSettings = new SerializedObject(preview);Set(previewSettings,"approachPaving",approaches.transform);previewSettings.ApplyModifiedPropertiesWithoutUndo();
            Directory.CreateDirectory(Art + "/Meshes"); AssetDatabase.Refresh();
            int index = 0;
            foreach (var filter in house.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (!mesh || AssetDatabase.Contains(mesh)) continue;
                AssetDatabase.CreateAsset(mesh, Art + "/Meshes/House_" + (index++).ToString("D4") + ".asset");
            }
            foreach (var pb in house.GetComponentsInChildren<ProBuilderMesh>(true)) pb.preserveMeshAssetOnDestroy = true;
            PrefabUtility.SaveAsPrefabAssetAndConnect(house, PrefabPath, InteractionMode.AutomatedAction);
            foreach (var t in house.GetComponentsInChildren<Transform>(true))
                if (layout.TryGetValue(t.GetEntityId(), out var pose) && (t.localPosition != pose.Item1 || t.localRotation != pose.Item2 || t.localScale != pose.Item3))
                    throw new InvalidOperationException("Authored placement changed: " + t.name);
            CastleTutorialBuilder.FinalizeNetworkIds(scene);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("[House prefab] Packaged saved manual layout; persisted " + index + " scene meshes; sandbox paving excluded.");
        }

        [MenuItem("Dark Fantasy/House/Replace conveyor house with shared prefab")]
        public static void Replace()
        {
            RequireSaved(FarmScene);
            var scene = SceneManager.GetActiveScene();
            var roots = scene.GetRootGameObjects();
            if (roots.Any(g => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == PrefabPath))
                throw new InvalidOperationException("Shared house already installed.");
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            var settings = new SerializedObject(level);
            var oldDoor = (GameObject)settings.FindProperty("frontDoor").objectReferenceValue;
            var frank = (GameObject)settings.FindProperty("frank").objectReferenceValue;
            var oldWindow = (Light)settings.FindProperty("windowLight").objectReferenceValue;
            frank.transform.SetParent(level.transform, true);
            var house = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), scene);
            house.name = "Frank's house | shared furnished prefab";
            house.transform.position = FarmPosition;
            var front = Find(house, "Entry wall | door").GetComponent<DoorInteract>();
            var panel = front.transform.Find("Replaceable greybox panel").gameObject;
            front.Configure(100, true);
            PrefabUtility.RecordPrefabInstancePropertyModifications(front);
            PrefabUtility.RecordPrefabInstancePropertyModifications(house.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(house);
            Object.DestroyImmediate(front.GetComponent<ConveyorInteraction>());
            panel.AddComponent<ConveyorInteraction>().Configure(FarmAction.Exit, "Входная дверь | ключ Фрэнка", level);
            var key = Find(house, "G01 | non-emissive key proxy");
            AddInteraction(key, FarmAction.Key, "Ключ от входной двери", level, new Vector3(.14f,.06f,.08f));
            var letter = Find(house, "Letter on broken desk");
            AddInteraction(letter, FarmAction.Lore, "Письмо жены Фрэнка", level, new Vector3(.24f,.025f,.3f));
            var lantern = Find(house, "Bedroom | Frank's unlit lantern");
            var fire = lantern.GetComponentInChildren<Fire>(true);
            var light = (Light)new SerializedObject(fire).FindProperty("sourceLight").objectReferenceValue;
            var wake = new GameObject("Frank | ground hall pursuit arrival").transform;
            wake.SetParent(house.transform, false); wake.localPosition = new Vector3(3.915f,.5f,3.4f);
            var volume = house.AddComponent<BoxCollider>(); volume.enabled = false; volume.isTrigger = true;
            volume.center = new Vector3(0,1.5f,0); volume.size = new Vector3(18,9,9.76f);
            Set(settings,"frontDoor",panel); Set(settings,"key",key); Set(settings,"windowLight",light);
            Set(settings,"windowFire",fire); Set(settings,"frankWakePoint",wake); Set(settings,"houseInterior",volume);
            settings.FindProperty("houseFloorOffset").floatValue = FarmPosition.y;
            settings.ApplyModifiedPropertiesWithoutUndo();
            var round = Object.FindAnyObjectByType<FarmSheepRound>();
            var roundSettings = new SerializedObject(round);
            Set(roundSettings,"entrance",panel);
            var threshold = (Transform)roundSettings.FindProperty("doorway").objectReferenceValue;
            threshold.position = house.transform.TransformPoint(new Vector3(3.915f,0,-4.88f));
            roundSettings.ApplyModifiedPropertiesWithoutUndo();
            Object.DestroyImmediate(oldWindow.gameObject);
            Object.DestroyImmediate(oldDoor.GetComponentInParent<DoorInteract>().gameObject);
            foreach (var name in new[] {"02 | Compact house shell", "03 | Rooms and story props"})
                Object.DestroyImmediate(roots.Single(g => g && g.name == name));
            var candidates = roots.Single(g => g && g.name.StartsWith("Night Meshy"));
            var entrance = candidates.transform.GetChild(0);
            foreach (Transform child in entrance.Cast<Transform>().ToArray())
                if (child.name.Contains("porch") || child.name.Contains("Porch") || child.name == "Forged lantern suspension")
                    Object.DestroyImmediate(child.gameObject);
            var frontage = roots.Single(g => g && g.name == "House approach | studio dressing").transform.GetChild(0);
            foreach (Transform child in frontage.Cast<Transform>().ToArray())
                if (child.name.StartsWith("Porch iron")) Object.DestroyImmediate(child.gameObject);
            var corridor=round.transform.Find("Corridor | closed side doors");
            if(corridor)Object.DestroyImmediate(corridor.gameObject);
            var study=roots.FirstOrDefault(g=>g && g.name=="FranksConveyor | Visual experiments");
            if(study)
                foreach(var name in new[]{"Porch lantern | visual study","Warm porch pool | independent of Frank awake signal"})
                    if(study.transform.Find(name))Object.DestroyImmediate(study.transform.Find(name).gameObject);
            CutBasement(house);
            CastleTutorialBuilder.FinalizeNetworkIds(scene);
            Physics.SyncTransforms();
            Validate();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log("[House prefab] Replaced conveyor house, story bindings and basement terrain. Surrounding farm retained.");
        }
        public static void Validate()
        {
            var scene = SceneManager.GetActiveScene();
            var house = scene.GetRootGameObjects().Single(g => PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(g) == PrefabPath);
            if(scene.path==FarmScene && Vector3.Distance(house.transform.position,FarmPosition)>.001f) throw new Exception("House placement override is missing.");
            foreach (var filter in house.GetComponentsInChildren<MeshFilter>(true))
                if (!filter.GetComponent<AnimatedBillboard>() && (!filter.sharedMesh || !AssetDatabase.Contains(filter.sharedMesh))) throw new Exception("Unpersisted mesh: " + filter.name);
            if (house.GetComponentsInChildren<DoorInteract>(true).Length != 13) throw new Exception("Missing house doors.");
            int missing = house.GetComponentsInChildren<Transform>(true).Sum(t => GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject));
            if (missing != 0) throw new Exception("Missing house scripts: " + missing);
            if (house.GetComponentsInChildren<Camera>(true).Length != 0 || house.GetComponentInChildren<Unity.Netcode.NetworkManager>(true))
                throw new Exception("Sandbox setup leaked into prefab.");
            if (scene.path == FarmScene)
            {
                var terrain = GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
                foreach (var local in new[] {new Vector3(0,0,-3),new Vector3(2,0,0),new Vector3(8,0,-3)})
                {
                    var world = house.transform.TransformPoint(local);
                    if (terrain.Raycast(new Ray(world + Vector3.up*2,Vector3.down), out var hit, 5))
                        throw new Exception("Terrain fills basement at " + local);
                }
                foreach (var world in new[] {new Vector3(0,8,-6),new Vector3(8,8,8),new Vector3(0,8,15)})
                    if (!terrain.Raycast(new Ray(world,Vector3.down),out var hit,4)) throw new Exception("Exterior terrain missing: " + world);
                var level = Object.FindAnyObjectByType<ConveyorLevel>(); var so = new SerializedObject(level);
                foreach (var field in new[] {"frontDoor","key","windowLight","windowFire","frankWakePoint","houseInterior"})
                    if (!so.FindProperty(field).objectReferenceValue) throw new Exception("Missing binding " + field);
            }
        }
        static GameObject Find(GameObject root,string name) => root.GetComponentsInChildren<Transform>(true).Single(t => t.name == name).gameObject;
        static void Set(SerializedObject target,string field,Object value) => target.FindProperty(field).objectReferenceValue=value;
        static void AddInteraction(GameObject target,FarmAction action,string label,ConveyorLevel level,Vector3 size)
        {
            var box=target.AddComponent<BoxCollider>(); box.size=size;
            target.AddComponent<ConveyorInteraction>().Configure(action,label,level);
        }
        static void RequireSaved(string path)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().path != path || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved stopped scene: " + path);
        }
    }
}
