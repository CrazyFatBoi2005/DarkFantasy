using System;
using System.Linq;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Rendering;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class FrankNightCaptureAuthoring
    {
        private const string FarmScene = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string SceneGroup = "Frank | night capture";
        private const string CaptureAudio = "Assets/Game/Art/FranksConveyor/CaptiveCellHorror.wav";
        private const float UpperFloor = 2.72f, Basement = -2.55f, WindowZ = -3.93f;

        [MenuItem("Dark Fantasy/Franks Conveyor/Bind night capture")]
        public static void Bind()
        {
            var scene = EditorSceneManager.OpenScene(FarmScene, OpenSceneMode.Single);
            var level = Object.FindAnyObjectByType<ConveyorLevel>();
            if (!level) throw new InvalidOperationException("FranksConveyor has no level controller.");
            using var levelSettings = new SerializedObject(level);
            var houseVolume = (BoxCollider)levelSettings.FindProperty("houseInterior").objectReferenceValue;
            if (!houseVolume) throw new InvalidOperationException("The existing shared house is not bound.");
            var home = houseVolume.transform;
            var ladder = home.GetComponentsInChildren<HouseWindowLadder>(true).Single();
            var exitKey = (GameObject)levelSettings.FindProperty("key").objectReferenceValue;
            if (!exitKey || !exitKey.TryGetComponent<ConveyorInteraction>(out var exitInteraction))
                throw new InvalidOperationException("The exit key is missing.");
            exitInteraction.Configure(FarmAction.Key, "Ключ от двери", level);
            PrefabUtility.RecordPrefabInstancePropertyModifications(exitInteraction);
            ExtinguishCellarFixture(home);
            if (!AssetDatabase.IsValidFolder(Props))
                AssetDatabase.CreateFolder("Assets/Game/Art/FranksConveyor", "NightCapture");

            var prior = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SceneGroup);
            if (prior) Object.DestroyImmediate(prior);
            var sceneRoot = Group(SceneGroup);
            var cell = Place(BuildCell(), "Basement cell", new Vector3(7.05f, Basement, -1.52f));
            var door = cell.Find(GateName).GetComponent<DoorInteract>();
            door.gameObject.AddComponent<ConveyorInteraction>().Configure(FarmAction.CellDoor, "Открыть клетку", level);
            var wife = Place(BuildBody(), "Shrouded body | Frank’s wife", new Vector3(7.40f, Basement, .44f), 90);
            var key = Place(BuildKey(), "Cage key", new Vector3(7.07f, Basement + .05f, -.11f), -22);
            key.Rotate(90f, 0f, 0f, Space.Self);
            var keyInteraction = key.gameObject.AddComponent<ConveyorInteraction>();
            keyInteraction.Configure(FarmAction.CellKey, "Ключ от клетки", level);

            var cageArrival = Point("Captive arrival", new Vector3(7.05f, Basement + .115f, -1.53f));
            cageArrival.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(wife.position - cageArrival.position, Vector3.up));
            var grab = Point("Frank reaches from the window", new Vector3(8.83f, UpperFloor + .50f, WindowZ));
            grab.rotation = Quaternion.LookRotation(home.right);
            var threshold = Point("House threshold | release shared camera", new Vector3(8.13f, UpperFloor + .50f, WindowZ));
            if (!level.TryGetComponent<FrankHunt>(out var hunt))
                throw new InvalidOperationException("The existing Frank hunt is not bound.");
            var route = BuildEscortRoute(hunt, home, sceneRoot);
            var focusPoint = Point("Capture focus | window", new Vector3(9.46f, UpperFloor + 1.37f, WindowZ));
            var anchorIdentity = focusPoint.gameObject.AddComponent<NetworkObject>();
            anchorIdentity.SynchronizeTransform = false;
            var focus = focusPoint.gameObject.AddComponent<EventFocusSource>();
            focus.Configure(focusPoint, FocusAudience.All);
            var doors = home.GetComponentsInChildren<DoorInteract>(true)
                .Where(x => x.name.StartsWith("Office and nursery from hall", StringComparison.Ordinal)
                    || x.name.StartsWith("Workshop door", StringComparison.Ordinal)
                    || x.name.StartsWith("Living room and kitchen divider", StringComparison.Ordinal)
                    || x.name.StartsWith("East rooms and basement entrance", StringComparison.Ordinal))
                .ToArray();
            level.ConfigureNightCapture(ladder, focus, grab, threshold, route, cageArrival, door, keyInteraction,
                new[] { Asset<AudioClip>(CaptureAudio) }, doors);

            var tree = Place(Asset<GameObject>("Assets/Game/Art/NightMeshy/Generated/Tree/Tree.prefab"),
                "Raven’s lookout tree", new Vector3(12.82f, -.08f, -1.00f), 43);
            var perch = Group("Low branch | raven perch", tree);
            perch.position = home.TransformPoint(new Vector3(12.20f, 2.45f, -1.10f));
            var branch = Block(perch, "Low branch", new Vector3(.36f, -.085f, .08f),
                new Vector3(1.19f, .14f, .14f), Asset<Material>(HouseArt + "/HouseExterior/HouseOak64.mat"));
            branch.localRotation = Quaternion.Euler(0, 6, 5);
            var landing = Group("Raven landing | night lookout", perch);
            landing.SetPositionAndRotation(perch.position,
                Quaternion.LookRotation(Vector3.ProjectOnPlane(ladder.transform.position - perch.position, Vector3.up)));
            var raven = (GameObject)PrefabUtility.InstantiatePrefab(
                Asset<GameObject>("Assets/Game/Resources/Raven_V19.prefab"), tree.parent);
            raven.name = "Raven | night lookout";
            raven.transform.SetPositionAndRotation(landing.position, landing.rotation);
            raven.SetActive(false);
            levelSettings.Update();
            levelSettings.FindProperty("nightRaven").objectReferenceValue = raven;
            levelSettings.FindProperty("nightRavenLanding").objectReferenceValue = landing;
            levelSettings.ApplyModifiedPropertiesWithoutUndo();
            FrankHuntRoomAuthoring.Bind(hunt, home);
            EditorUtility.SetDirty(level);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save FranksConveyor.");
            Debug.Log($"[DarkFantasy] Bound night capture, {route.Length} escort points, {doors.Length} doors, two keys and a Raven lookout.");

            Transform Point(string name, Vector3 at)
            {
                var point = Group(name, sceneRoot);
                point.SetPositionAndRotation(home.TransformPoint(at), home.rotation);
                return point;
            }

            Transform Place(GameObject asset, string name, Vector3 at, float yaw = 0)
            {
                var instance = ((GameObject)PrefabUtility.InstantiatePrefab(asset, sceneRoot)).transform;
                instance.name = name;
                instance.SetPositionAndRotation(home.TransformPoint(at), home.rotation * Quaternion.Euler(0, yaw, 0));
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                return instance;
            }
        }

        private static Transform[] BuildEscortRoute(FrankHunt hunt, Transform home, Transform root)
        {
            using var huntSettings = new SerializedObject(hunt);
            var data = (NavMeshData)huntSettings.FindProperty("navigation").objectReferenceValue;
            if (!data) throw new InvalidOperationException("Frank's house has no baked navigation.");
            var navigation = NavMesh.AddNavMeshData(data);
            try
            {
                var office = home.TransformPoint(new Vector3(7.58f, UpperFloor, -3.93f));
                var cage = home.TransformPoint(new Vector3(7.05f, Basement, -.22f));
                if (!NavMesh.SamplePosition(office, out var start, .67f, NavMesh.AllAreas)
                    || !NavMesh.SamplePosition(cage, out var finish, .67f, NavMesh.AllAreas))
                    throw new InvalidOperationException($"No walkable escort endpoints in the office or workshop: {office}, {cage}.");
                var route = new NavMeshPath();
                if (!NavMesh.CalculatePath(start.position, finish.position, NavMesh.AllAreas, route)
                    || route.status != NavMeshPathStatus.PathComplete)
                    throw new InvalidOperationException("No complete escort route from the office window to the basement cell.");
                return route.corners.Select((corner, index) =>
                {
                    var point = Group($"Escort | {index + 1:00}", root);
                    point.position = corner + Vector3.up * .50f;
                    return point;
                }).ToArray();
            }
            finally { navigation.Remove(); }
        }

        private static void ExtinguishCellarFixture(Transform home)
        {
            var fixture = home.Find("House | mounted lighting/Workshop | task light");
            var fire = fixture ? fixture.GetComponentInChildren<Fire>(true) : null;
            if (!fire) throw new InvalidOperationException("Could not bind the workshop’s unlit fixture.");
            using var settings = new SerializedObject(fire);
            settings.FindProperty("litOnStart").boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.RecordPrefabInstancePropertyModifications(fire);
        }

        private static T Asset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset) throw new InvalidOperationException("Missing asset: " + path);
            return asset;
        }

        private static Transform Group(string name, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            if (parent) t.SetParent(parent, false);
            return t;
        }
    }
}
