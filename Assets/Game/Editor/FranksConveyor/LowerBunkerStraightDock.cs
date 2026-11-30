using System;
using System.Linq;
using DarkFantasy.FranksConveyor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        public const string RootName = "Straight Dock";
        private const string UndoName = "Install the conveyor's straight dock";
        private const string RailsRoot = "08 | Conveyor rails and pens";
        private const string MineArt = "Assets/Game/Art/LowerBunkerMineCorridor/";
        private const string FarmArt = "Assets/Game/Art/FranksFarmArchitecture/";
        private const string ConveyorArt = "Assets/Game/Art/FranksConveyor/";
        private const string PrefabFolder = ConveyorArt + RootName;
        private const float DeckJointZ = 42.60f;
        private const float DeckMinX = -3.10f;
        private const float DeckMaxX = 28.62f;
        private const float DeckMinZ = 30.80f;
        private const float RailZ = 39.90f;
        private const float GateZ = 37.98f;
        private const float DockSpacing = 5.40f;
        private const float IntakeX = 21.70f;
        private const float FirstDockX = IntakeX - DockSpacing;
        private const float GateWidth = 2.76f;
        private const float GateHeight = 2.42f;
        private const float CargoFloor = .19f;
        private const float PenBackZ = 31.05f;
        private const float RegistryX = 13.30f;
        private const float CatalogueX = 15.28f;
        private const float DispatchZ = 44.70f;
        private static readonly Quaternion FacePens = Quaternion.Euler(0, 180, 0);
        private static readonly Vector3 LowerOrigin = new(0, -26, 89.5f);
        private static readonly Vector3 InspectionEntrance = new(27.25f, 0, 42.1f);
        private static readonly Vector3 Bell = new(28.5f, 1.18f, 43.88f);
        private static readonly Vector3 Dial = new(23.7f, 1.08f, 40.91f);
        private static readonly Vector3 Latch = new(23.7f, 1.08f, 38.63f);

        private static float DockX(int index) => FirstDockX - index * DockSpacing;

        [MenuItem("Dark Fantasy/Franks Conveyor/Install Straight Dock")]
        private static void ApplyToOpenScene() => Apply(EditorSceneManager.GetActiveScene());

        public static void Apply(Scene scene)
        {
            if (scene.path != FranksConveyorBuilder.ScenePath || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open FranksConveyor in Edit Mode to install the straight dock.");

            var bunker = scene.GetRootGameObjects().Single(go => go.name == LowerBunkerPass.RootName).transform;
            if ((bunker.position - LowerOrigin).sqrMagnitude > .01f || Quaternion.Angle(bunker.rotation, Quaternion.identity) > 1f)
                throw new InvalidOperationException("The lower bunker coordinates have changed.");
            var rails = scene.GetRootGameObjects().Single(go => go.name == RailsRoot).transform;
            var commands = rails.GetComponentsInChildren<ConveyorInteraction>(true);
            var existing = bunker.Find(RootName);
            if (existing)
            {
                PositionPlayerSlots(Require(existing, "Markers"));
                FinishWorkArea(scene, existing, commands);
                DressShift(scene, bunker);
                InstallFreightRoute(scene);
                InstallEnclosure(scene);
                InstallMineTimber(scene);
                LowerShiftIntegration.FitCargoToLowerDeck(scene);
                OffsetDeckFlames(scene);
                return;
            }

            var sorting = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<ConveyorSorting>(true)).Single();
            var sortingData = new SerializedObject(sorting);
            var platform = sortingData.FindProperty("platform").objectReferenceValue as Transform;
            var docks = ReadTransforms(sortingData, "docks");
            var gates = ReadTransforms(sortingData, "gates");
            var releases = ReadTransforms(sortingData, "releasePoints");
            if (!platform || !platform.IsChildOf(rails) || docks.Concat(gates).Concat(releases).Any(t => !t || !t.IsChildOf(rails)))
                throw new InvalidOperationException("The five lower conveyor scene anchors and the carriage are required.");
            var board = bunker.GetComponent<ConveyorLoadBoard>();
            if (!board) throw new InvalidOperationException("The existing double-sided cargo board is required.");
            var boardData = new SerializedObject(board);
            var inspection = (TMP_Text)boardData.FindProperty("inspection").objectReferenceValue;
            var routing = (TMP_Text)boardData.FindProperty("routing").objectReferenceValue;
            if (!inspection || !routing) throw new InvalidOperationException("Both existing cargo labels are required.");
            var materials = new Materials();

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(UndoName);
            try
            {
                var modules = new Modules(materials);
                RetireFormerWorkArea(bunker, platform);
                var root = Group(bunker, RootName);
                Undo.RegisterCreatedObjectUndo(root.gameObject, UndoName);
                var markers = Group(root, "Markers");
                BuildHall(root, materials);
                BuildStations(root, bunker, commands, inspection, routing, materials, modules);
                BuildMarkers(markers);
                BuildPens(root, markers, bunker, docks, gates, releases, sortingData, materials, modules);
                Move(platform, bunker.TransformPoint(new Vector3(IntakeX, 0, RailZ)), FacePens);
                BuildCarriage(platform, sortingData);
                sortingData.ApplyModifiedProperties();
                MoveWorkDeckSupport(scene, bunker);
                FinishWorkArea(scene, root, commands);
                DressShift(scene, bunker);
                InstallFreightRoute(scene);
                InstallEnclosure(scene);
                InstallMineTimber(scene);
                LowerShiftIntegration.FitCargoToLowerDeck(scene);
                OffsetDeckFlames(scene);
                ValidateClearance(root, markers);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Installed Straight Dock geometry and rebound the existing sorting references. The scene is ready to integrate and save.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        private static void RetireFormerWorkArea(Transform bunker, Transform platform)
        {
            var hall = Require(bunker, "03 | Water hall and two tiers of pens");
            string[] keepHall = { "Cistern water", "High black cistern roof", "Rough west shell", "North vault backing",
                "North wall return beside preserved barn", "Northwest masonry beyond preserved barn" };
            foreach (Transform child in hall)
                if (!keepHall.Contains(child.name)) Retire(child);

            var deck = Require(bunker, "05 | South work deck and bridge");
            foreach (Transform child in deck)
                if (child.name != "South task platform" && child.name != "South dark vault backing" &&
                    child.name != "South working deck east wall" && child.name != "South working deck west wall")
                    Retire(child);

            string[] oldGroups = {
                "04 | Southwest barred inspection booth",
                "09 | Pen threshold task lights",
                "10 | Lower bunker R2 dressing/Inspection | continuous stone docking pocket",
                "10 | Lower bunker R2 dressing/Task lights | physical housings/One booth work light | iron lantern",
                "10 | R2 vaulted stone, iron fronts and bridge joinery/02 | Two tiers of framed opaque iron",
                "10 | R2 vaulted stone, iron fronts and bridge joinery/03 | Bridge timber joinery and iron straps",
                "11 | R2 local task lighting",
                "12 | Lower bunker rebuild/03 | Cistern bridge and retaining walls",
                "12 | Lower bunker rebuild/04 | Barred intake and feed tunnel",
                "12 | Lower bunker rebuild/05 | Dispatch apron",
                "12 | Winding mine descent and timbered lower rooms/03 | Cistern walls and work deck",
                "12 | Winding mine descent and timbered lower rooms/04 | Inspection and staircase",
                "12 | Winding mine descent and timbered lower rooms/06 | Bridge underframe and pen sill",
                "13 | Rooms with separate silhouettes/03 | Iron inspection station",
                "13 | Rooms with separate silhouettes/05 | Dispatch over the water",
            };
            foreach (var path in oldGroups) Retire(Require(bunker, path));

            var embers = Require(bunker, "07 | First material and task light pass");
            foreach (Transform ember in embers)
                if (ember.localPosition.x < 30 && ember.localPosition.z < 50) Retire(ember);

            Retire(Require(platform, "Bunker | enclosed cargo shell on existing carriage"));
        }

        private static void BuildHall(Transform root, Materials m)
        {
            var hall = Group(root, "Working deck");
            Group(root, "Water edges");
            Group(root, "Straight freight track");
            Block(hall, "Low saloon vault", new Vector3(7.52f, 4.66f, 36.67f),
                new Vector3(41.7f, .45f, 11.54f), m.Rock);
        }

        private static void BuildPens(Transform root, Transform markers, Transform bunker, Transform[] docks,
            Transform[] gates, Transform[] releases, SerializedObject sorting, Materials m, Modules modules)
        {
            string[] names = { "Owlbear", "Cockatrice", "Rust monster", "Blink dog", "Basilisk" };
            var row = Group(root, "Receiving pens");
            var thresholds = new Transform[5];
            var extraSlots = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                float x = DockX(i);
                int number = i + 1;
                var pen = Group(row, $"Dock {number} | {names[i]}", new Vector3(x, 0, GateZ));
                PlacePrefab(modules.Pen, pen, Vector3.zero);
                var plaque = Label(pen, "Dock number", $"{number}", new Vector3(-.76f, 3.10f, .28f), 180, 4.4f, m);
                plaque.color = new Color(.89f, .77f, .53f);
                AddPenSymbol(pen, i, m);

                // The hinge sits at the west jamb. Positive local yaw opens the leaf into the pen.
                var gate = gates[i];
                Move(gate, bunker.TransformPoint(new Vector3(x - GateWidth / 2, 0, GateZ)), FacePens);
                Undo.RecordObject(gate, UndoName);
                gate.localScale = Vector3.one;
                DisableOriginalGateParts(gate);
                var panel = PlacePrefab(modules.GatePanel, gate, Vector3.zero);
                Undo.RegisterCreatedObjectUndo(panel.gameObject, UndoName);

                Move(docks[i], bunker.TransformPoint(new Vector3(x, 0, RailZ)), FacePens);
                thresholds[i] = Group(markers, $"Pen {number} Threshold", new Vector3(x, .05f, GateZ - .10f), 180);
                bool repeatedPen = i is 1 or 3;
                Move(releases[i], bunker.TransformPoint(new Vector3(x + (repeatedPen ? -.85f : 0), 0, 34.15f)), FacePens);
                extraSlots[i] = Group(markers, $"Pen {number} Second Slot", new Vector3(x + .85f, 0, 34.15f), 180);
                AddPenFixture(pen, i, m);
            }
            BindArray(sorting, "penThresholds", thresholds);
            BindArray(sorting, "secondPenSlots", extraSlots);
        }

        private static void DisableOriginalGateParts(Transform gate)
        {
            foreach (var r in gate.GetComponents<Renderer>())
            {
                Undo.RecordObject(r, UndoName);
                r.enabled = false;
            }
            foreach (var collider in gate.GetComponents<Collider>())
            {
                Undo.RecordObject(collider, UndoName);
                collider.enabled = false;
            }
        }

        private static void BuildMarkers(Transform markers)
        {
            const float landing = LowerBunkerMineCorridorPass.LandingRise;
            Group(markers, "Day Entry", new Vector3(0, landing, 4.22f));
            Group(markers, "Night Entry", new Vector3(25.7f, 0, 45.05f), 252);
            PositionPlayerSlots(markers);
            Group(markers, "Inspector Ready", new Vector3(25.0f, 0, 39.82f), 270);
            Group(markers, "Operator Ready", new Vector3(25.0f, 0, 41.13f), 270);
            Group(markers, "Classifier Ready", new Vector3(CatalogueX, 0, DispatchZ + 1.15f), 180);
            Group(markers, "Registrar Ready", new Vector3(RegistryX, 0, DispatchZ + 1.15f), 180);
            Group(markers, "Service Latch Approach", new Vector3(24.87f, 0, 38.81f), 270);
            Group(markers, "Carry Return", new Vector3(29.91f, 0, 42.99f), 180);
            Group(markers, "Inspection Entrance", InspectionEntrance, 180);
        }

        private static void PositionPlayerSlots(Transform markers)
        {
            const float landing = LowerBunkerMineCorridorPass.LandingRise;
            PlaceSlots(Require(markers, "Day Entry"), new Vector3(-.58f, landing, 4.15f),
                new Vector3(.25f, landing, 4.46f), new Vector3(-.49f, landing, 5.49f), new Vector3(.73f, landing, 5.53f));
            var dayEntry = Require(markers, "Day Entry");
            var mineTurn = markers.TransformPoint(new Vector3(1.7f, landing, 7.5f));
            for (int i = 0; i < dayEntry.childCount; i++)
            {
                var slot = dayEntry.GetChild(i);
                slot.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(mineTurn - slot.position, Vector3.up));
            }
            PlaceSlots(Require(markers, "Night Entry"), new Vector3(25.7f, 0, 45.05f),
                new Vector3(24.25f, 0, 45.05f), new Vector3(25.7f, 0, 46.55f), new Vector3(24.25f, 0, 46.55f));
        }

        private static void PlaceSlots(Transform entry, params Vector3[] positions)
        {
            for (int i = 0; i < positions.Length; i++)
            {
                string name = $"Slot {i + 1}";
                var position = entry.InverseTransformPoint(entry.parent.TransformPoint(positions[i]));
                var slot = entry.Find(name);
                if (!slot) Group(entry, name, position);
                else if ((slot.localPosition - position).sqrMagnitude > .000001f)
                {
                    Undo.RecordObject(slot, UndoName);
                    slot.localPosition = position;
                    EditorSceneManager.MarkSceneDirty(entry.gameObject.scene);
                }
            }
        }

        private static void BuildCarriage(Transform platform, SerializedObject sorting)
        {
            var cage = Group(platform, "Straight Dock Carriage");
            Undo.RegisterCreatedObjectUndo(cage.gameObject, UndoName);
            var shutter = Group(cage, "Cargo Shutter", new Vector3(0, .19f, 1.49f));
            var seat = Group(platform, "Cargo Seat", new Vector3(0, CargoFloor, 0));
            Undo.RegisterCreatedObjectUndo(seat.gameObject, UndoName);
            BindTransform(sorting, "cargoSeat", seat);
            BindTransform(sorting, "cargoShutter", shutter);
            var inspectionShutter = Group(cage, "Inspection Shutter", new Vector3(-1.49f, 1.32f, 0));
            BindTransform(sorting, "inspectionShutter", inspectionShutter);
        }
    }
}
