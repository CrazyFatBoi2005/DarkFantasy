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
        private static void BuildStations(Transform root, Transform bunker, ConveyorInteraction[] commands,
            TMP_Text inspection, TMP_Text routing, Materials m, Modules modules)
        {
            var booth = Group(root, "Inspection booth");
            Block(booth, "Blind pen-side return", new Vector3(25.92f, 1.47f, 37.73f), new Vector3(4.98f, 2.94f, .25f), m.Rock);
            Block(booth, "South timber screen", new Vector3(24.39f, 1.47f, 42.10f), new Vector3(2.23f, 2.94f, .28f), m.Wood);
            Block(booth, "Window sill", new Vector3(23.50f, .36f, 39.91f), new Vector3(.26f, .72f, 4.15f), m.Wood);
            Block(booth, "Window header", new Vector3(23.50f, 2.72f, 39.91f), new Vector3(.31f, .48f, 4.15f), m.Wood);
            Block(booth, "Inspection canopy", new Vector3(25.83f, 3.02f, 39.94f), new Vector3(4.96f, .19f, 4.66f), m.Wood);
            foreach (float z in new[] { 37.89f, 38.72f, 40.86f, 41.98f })
                Block(booth, "Window mullion", new Vector3(23.49f, 1.46f, z), new Vector3(.23f, 2.93f, .12f), m.Iron);
            var screen = Group(booth, "Inspection safety bars", new Vector3(23.50f, 0, 39.9f));
            for (int i = 0; i < 9; i++)
                Block(screen, "Forged bar", new Vector3(0, 1.50f, -1.63f + i * .4075f),
                    new Vector3(.08f, 1.85f, .055f), m.Iron);
            var railSide = Group(booth, "Blind screen along freight", new Vector3(22.10f, 0, 37.33f));
            Block(railSide, "Boarded return", new Vector3(1.04f, 1.62f, 0), new Vector3(2.23f, 3.24f, .22f), m.Wood);
            Block(booth, "Inspection counter", new Vector3(23.74f, .84f, 39.89f), new Vector3(.65f, .22f, 3.67f), m.Wood);
            PlacePrefab(modules.Lantern, booth, new Vector3(23.95f, 2.35f, 39.90f));
            Label(booth, "Inspection sign", "INSPECTION", new Vector3(24.75f, 2.32f, 42.28f), 180, 2.9f, m);

            var dispatch = Group(root, "Dispatch stations");
            PlacePrefab(modules.Worktable, dispatch, new Vector3(CatalogueX, 0, DispatchZ));
            PlacePrefab(modules.Worktable, dispatch, new Vector3(RegistryX, 0, DispatchZ));
            Label(dispatch, "Catalogue tab", "CATALOGUE", new Vector3(CatalogueX, .93f, DispatchZ + .43f), 180, 1.85f, m);
            Label(dispatch, "Manifest tab", "MANIFEST", new Vector3(RegistryX, .93f, DispatchZ + .43f), 180, 1.85f, m);
            PlacePrefab(modules.Lantern, dispatch, new Vector3(14.28f, 2.48f, 43.02f));
            Block(dispatch, "Dispatch lantern hook", new Vector3(14.28f, 2.82f, 42.72f), new Vector3(.115f, .13f, .73f), m.Iron, false);
            Block(dispatch, "Dispatch lantern pole", new Vector3(14.28f, 1.46f, 42.45f), new Vector3(.15f, 2.92f, .15f), m.Wood);
            Label(dispatch, "Dispatcher sign", "DISPATCH", new Vector3(14.28f, 2.21f, 42.68f), 180, 2.45f, m);

            var junction = Group(root, "Bell and junction");
            Block(junction, "Bell post", new Vector3(Bell.x, .85f, Bell.z), new Vector3(.27f, 1.70f, .27f), m.Wood);
            Block(junction, "Bell post cap", new Vector3(Bell.x, 1.70f, Bell.z), new Vector3(.43f, .14f, .43f), m.Iron, false);
            PlacePrefab(modules.Lantern, junction, new Vector3(27.95f, 2.30f, 42.96f));
            Block(junction, "Junction bracket", new Vector3(27.95f, 2.64f, 42.51f), new Vector3(.11f, .11f, .90f), m.Iron, false);
            Label(junction, "Mine-side wayfinding", "INTAKE BELL", new Vector3(28.47f, 1.95f, 43.98f), 180, 1.9f, m);
            Label(junction, "Return wayfinding", "LIFT  /  BUNKS", new Vector3(28.92f, 2.09f, 42.83f), 180, 2.1f, m);

            var bell = PlaceControl(commands, bunker, FarmAction.StartDelivery, Bell + Vector3.right * .22f, 90);
            var bellHousing = Primitive(bell, "Cast bell", PrimitiveType.Cylinder, new Vector3(0, .06f, 0),
                new Vector3(.30f, .16f, .30f), m.Iron, false);
            Block(bellHousing, "Bell lower lip", new Vector3(0, -.79f, 0), new Vector3(1.21f, .20f, 1.21f), m.Iron, false);
            Block(bell, "Bell pull", new Vector3(0, -.18f, .01f), new Vector3(.09f, .23f, .09f), m.Brass, false);

            var inspect = PlaceControl(commands, bunker, FarmAction.Inspect, new Vector3(23.83f, 1.00f, 39.91f), 270);
            Block(inspect, "Inspection brass button", Vector3.zero, new Vector3(.23f, .10f, .20f), m.Brass, false);
            var dial = PlaceControl(commands, bunker, FarmAction.Operator, Dial, 270);
            Block(dial, "Lever housing", new Vector3(0, -.07f, 0), new Vector3(.24f, .13f, .31f), m.Iron, false);
            var lever = Block(dial, "Lever shaft", new Vector3(0, .13f, 0), new Vector3(.055f, .33f, .055f), m.Iron, false);
            lever.localRotation = Quaternion.Euler(17, 0, 0);
            Block(dial, "Lever grip", new Vector3(0, .29f, .035f), new Vector3(.21f, .072f, .12f), m.Wood, false);
            var latch = PlaceControl(commands, bunker, FarmAction.Release, Latch, 270);
            Block(latch, "Latch backing", Vector3.zero, new Vector3(.33f, .25f, .10f), m.Iron, false);
            Block(latch, "Latch bar", new Vector3(0, .01f, -.09f), new Vector3(.28f, .075f, .115f), m.Brass, false);
            Label(booth, "Service latch plate", "SERVICE", new Vector3(23.64f, 1.43f, Latch.z), 270, 1.6f, m);

            var catalogue = PlaceControl(commands, bunker, FarmAction.Catalogue, new Vector3(CatalogueX, 1.11f, DispatchZ), 180);
            Block(catalogue, "Catalogue cover", Vector3.zero, new Vector3(.57f, .11f, .39f), m.Iron, false);
            Block(catalogue, "Catalogue parchment", new Vector3(0, .048f, .012f), new Vector3(.53f, .048f, .35f), m.Glow, false);
            var manifest = PlaceControl(commands, bunker, FarmAction.Clerk, new Vector3(RegistryX, 1.11f, DispatchZ), 180);
            Block(manifest, "Manifest board", Vector3.zero, new Vector3(.59f, .097f, .39f), m.Wood, false);
            Block(manifest, "Manifest sheet", new Vector3(0, .055f, .027f), new Vector3(.36f, .025f, .28f), m.Glow, false);

            Move(inspection.transform, bunker.TransformPoint(new Vector3(23.68f, 2.17f, 40.55f)), Quaternion.Euler(0, 270, 0));
            Move(routing.transform, bunker.TransformPoint(new Vector3(13.3f, 1.55f, 44.57f)), FacePens);
        }

        private static void FinishWorkArea(Scene scene, Transform root, ConveyorInteraction[] commands)
        {
            // This route traced the former cistern and bridge. Its posts are all at basement level.
            // The straight pier has its own rail along the actual open water.
            var fences = scene.GetRootGameObjects().Single(go => go.name == "Farm fences | authored routes");
            var obsolete = Require(fences.transform, "Fence route 06").GetComponent<FenceRoute>();
            if (!obsolete || obsolete.Points.Count != 6 || obsolete.Points.Any(point =>
                !point || Mathf.Abs(point.position.y - LowerOrigin.y) > .1f))
                throw new InvalidOperationException("The old cistern fence route has changed. Inspect its control points.");
            Retire(obsolete.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(obsolete.gameObject);

            foreach (var command in commands)
            {
                var label = command.transform.Find("Station label");
                if (!label) continue;
                if (command.Action is FarmAction.Inspect or FarmAction.Operator)
                {
                    // The player stands east of the counter. The front of a TMP world label is local -Z.
                    Undo.RecordObject(label, UndoName);
                    label.localRotation = Quaternion.identity;
                    var text = label.GetComponent<TMP_Text>();
                    text.rectTransform.anchoredPosition3D = new Vector3(0, .12f, -.25f);
                    Undo.RecordObject(text, UndoName);
                    text.fontSize = .92f;
                }
                else if (command.Action is FarmAction.Release or FarmAction.Clerk or FarmAction.Catalogue)
                {
                    // These controls have dedicated service, manifest and catalogue plaques on the new furniture.
                    Retire(label);
                }
            }
            var service = Require(root, "Inspection booth/Service latch plate").GetComponent<TMP_Text>();
            Undo.RecordObject(service.transform, UndoName);
            service.rectTransform.anchoredPosition3D = new Vector3(23.98f, 1.20f, Latch.z);
            Undo.RecordObject(service, UndoName);
            service.fontSize = .92f;
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Transform PlaceControl(ConveyorInteraction[] commands, Transform bunker, FarmAction action, Vector3 p, float yaw)
        {
            var command = commands.Single(c => c.Action == action);
            var control = command.transform;
            Move(control, bunker.TransformPoint(p), Quaternion.Euler(0, yaw, 0));
            var hit = control.GetComponent<BoxCollider>();
            if (hit)
            {
                Undo.RecordObject(hit, UndoName);
                hit.size = action is FarmAction.Catalogue or FarmAction.Clerk ?
                    new Vector3(.62f, .22f, .43f) : new Vector3(.37f, .42f, .37f);
                hit.center = action == FarmAction.Operator ? Vector3.up * .11f : Vector3.zero;
            }
            var r = control.GetComponent<MeshRenderer>();
            if (r && r.enabled)
            {
                Undo.RecordObject(r, UndoName);
                r.enabled = false;
            }
            var visuals = Group(control, $"Straight Dock | {action}");
            Undo.RegisterCreatedObjectUndo(visuals.gameObject, UndoName);
            return visuals;
        }

        private static void AddPenFixture(Transform pen, int index, Materials m)
        {
            // Fixtures occupy only perimeter strips, leaving both depth lanes clear for repeated deliveries.
            switch (index)
            {
                case 0:
                    Block(pen, "Rounded stone rest", new Vector3(-1.96f, .27f, -5.8f), new Vector3(.82f, .54f, 1.17f), m.Rock);
                    break;
                case 1:
                    Block(pen, "Roost rail", new Vector3(1.90f, .47f, -4.89f), new Vector3(.19f, .15f, 1.87f), m.Wood);
                    foreach (float z in new[] { -5.66f, -4.12f })
                        Block(pen, "Roost footing", new Vector3(1.9f, .24f, z), new Vector3(.19f, .48f, .22f), m.Wood);
                    break;
                case 2:
                    Block(pen, "Weathered feeding timber", new Vector3(-1.96f, .19f, -4.21f), new Vector3(.55f, .38f, 2.16f), m.Wood);
                    Block(pen, "Rust stone", new Vector3(-1.94f, .25f, -5.75f), new Vector3(.67f, .50f, .65f), m.Rock);
                    break;
                case 3:
                    Block(pen, "Kennel shelter beam", new Vector3(1.94f, .30f, -5.81f), new Vector3(.73f, .59f, .94f), m.Wood);
                    break;
                case 4:
                    Block(pen, "Low slate hide", new Vector3(-1.86f, .29f, -5.51f), new Vector3(1.04f, .58f, 1.12f), m.Rock);
                    break;
            }
        }

        // The same five silhouettes repeat across numbered plates. The center of each plaque is above the cage cap.
        private static void AddPenSymbol(Transform pen, int index, Materials m)
        {
            var stamp = Group(pen, "Species stamp", new Vector3(.25f, 3.05f, .275f));
            Vector2[][] strokes =
            {
                new[] { new Vector2(-.42f,.36f), new Vector2(-.35f,-.20f), new Vector2(0,-.37f), new Vector2(.35f,-.20f), new Vector2(.42f,.36f), new Vector2(.20f,.20f), new Vector2(0,.29f), new Vector2(-.20f,.20f), new Vector2(-.42f,.36f) },
                new[] { new Vector2(-.40f,-.29f), new Vector2(-.03f,-.17f), new Vector2(.14f,.04f), new Vector2(.05f,.32f), new Vector2(.21f,.42f), new Vector2(.35f,.31f), new Vector2(.25f,.20f), new Vector2(.49f,.19f), new Vector2(.18f,.05f) },
                new[] { new Vector2(-.40f,.40f), new Vector2(-.16f,.13f), new Vector2(-.34f,-.06f), new Vector2(-.28f,-.27f), new Vector2(0,-.37f), new Vector2(.28f,-.27f), new Vector2(.34f,-.06f), new Vector2(.16f,.13f), new Vector2(.40f,.40f) },
                new[] { new Vector2(-.43f,.37f), new Vector2(-.33f,-.12f), new Vector2(-.06f,-.37f), new Vector2(.30f,-.24f), new Vector2(.44f,-.08f), new Vector2(.14f,.09f), new Vector2(.10f,.38f), new Vector2(-.09f,.16f), new Vector2(-.43f,.37f) },
                new[] { new Vector2(-.43f,-.31f), new Vector2(-.32f,-.08f), new Vector2(.14f,.16f), new Vector2(.38f,.34f), new Vector2(.46f,.19f), new Vector2(.11f,.02f), new Vector2(-.18f,-.26f), new Vector2(-.43f,-.31f) }
            };
            var points = strokes[index];
            for (int i = 1; i < points.Length; i++)
                StampStroke(stamp, points[i - 1], points[i], m);
            if (index == 0)
            {
                StampStroke(stamp, new Vector2(-.13f, .05f), new Vector2(0, -.15f), m);
                StampStroke(stamp, new Vector2(0, -.15f), new Vector2(.13f, .05f), m);
            }
            if (index is 2 or 4)
                for (int i = 0; i < 4; i++)
                    StampStroke(stamp, new Vector2(-.26f + i * .15f, -.08f + i * .055f),
                        new Vector2(-.39f + i * .15f, -.30f + i * .055f), m);
        }

        private static void StampStroke(Transform stamp, Vector2 a, Vector2 b, Materials m)
        {
            var center = (a + b) / 2;
            var cut = Block(stamp, "Inlaid mark", new Vector3(center.x, center.y, 0), new Vector3((b - a).magnitude + .025f, .067f, .035f), m.Glow, false);
            cut.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg);
        }

        private sealed class Modules
        {
            public readonly GameObject GatePanel, Pen, Lantern, Rail, Worktable;

            public Modules(Materials m)
            {
                if (!AssetDatabase.IsValidFolder(PrefabFolder))
                    AssetDatabase.CreateFolder(ConveyorArt.TrimEnd('/'), RootName);
                GatePanel = Prefab("Pen gate panel", panel =>
                {
                    for (int i = 0; i < 8; i++)
                        Block(panel, "Oak board", new Vector3(-.17f - i * .338f, 1.21f, 0), new Vector3(.323f, 2.31f, .13f), m.Wood, false);
                    foreach (float y in new[] { .33f, 1.20f, 2.08f })
                        Block(panel, "Forged cross strap", new Vector3(-GateWidth / 2, y, -.083f), new Vector3(2.69f, .14f, .065f), m.Iron, false);
                    var collision = panel.gameObject.AddComponent<BoxCollider>();
                    collision.size = new Vector3(2.70f, 2.31f, .16f);
                    collision.center = new Vector3(-1.35f, 1.21f, 0);
                });
                Lantern = Prefab("Caged lantern", lamps =>
                {
                    Block(lamps, "Lantern glass and flame", Vector3.zero, new Vector3(.19f, .32f, .19f), m.Glow, false);
                    foreach (float y in new[] { -.197f, .197f })
                        Block(lamps, "Iron lantern cap", new Vector3(0, y, 0), new Vector3(.25f, .075f, .25f), m.Iron, false);
                    foreach (float x in new[] { -.098f, .098f })
                    foreach (float z in new[] { -.098f, .098f })
                        Block(lamps, "Iron cage bar", new Vector3(x, 0, z), new Vector3(.034f, .39f, .034f), m.Iron, false);
                    var point = lamps.gameObject.AddComponent<Light>();
                    point.type = LightType.Point;
                    point.range = 5.15f;
                    point.intensity = 1.75f;
                    point.color = new Color(1, .70f, .42f);
                    point.shadows = LightShadows.None;
                });
                Pen = Prefab("Receiving pen bay", pen =>
                {
                    Block(pen, "Lintel", new Vector3(0, 2.66f, 0), new Vector3(DockSpacing, .47f, .48f), m.Rock);
                    Block(pen, "Upper masonry spandrel", new Vector3(0, 3.34f, 0), new Vector3(DockSpacing, .90f, .46f), m.Rock);
                    foreach (float x in new[] { -2.70f, 2.70f })
                    {
                        Block(pen, "Side wall half-width", new Vector3(x * .967f, 1.73f, -3.47f), new Vector3(.18f, 3.47f, 6.94f), m.Rock);
                        Block(pen, "Cut stone jamb", new Vector3(x * .767f, 1.24f, 0), new Vector3(1.39f, 2.48f, .46f), m.Rock);
                    }
                    Block(pen, "Plaque", new Vector3(-.20f, 3.10f, .242f), new Vector3(1.93f, .92f, .06f), m.Iron, false);
                    PlacePrefab(Lantern, pen, new Vector3(1.13f, 3.32f, .48f));
                    Block(pen, "Lamp bracket", new Vector3(1.13f, 3.56f, .37f), new Vector3(.09f, .09f, .39f), m.Iron, false);
                });
                Rail = Prefab("Pier railing section", rail =>
                {
                    Block(rail, "Oak rail post", new Vector3(0, .58f, 0), new Vector3(.115f, 1.16f, .20f), m.Wood);
                    Block(rail, "Middle rail", new Vector3(.50f, .48f, 0), new Vector3(1, .13f, .14f), m.Wood);
                    Block(rail, "Top rail", new Vector3(.50f, 1.06f, 0), new Vector3(1, .16f, .17f), m.Wood);
                    Block(rail, "Iron foot", new Vector3(0, .09f, 0), new Vector3(.145f, .18f, .22f), m.Iron, false);
                });
                Worktable = Prefab("Dispatch worktable", table =>
                {
                    Block(table, "Oak countertop", new Vector3(0, .91f, 0), new Vector3(1.46f, .17f, .77f), m.Wood);
                    foreach (float x in new[] { -.56f, .56f })
                    foreach (float z in new[] { -.26f, .26f })
                        Block(table, "Trestle leg", new Vector3(x, .43f, z), new Vector3(.16f, .86f, .16f), m.Wood);
                });
            }

            private static GameObject Prefab(string name, Action<Transform> build)
            {
                var path = PrefabFolder + "/" + name + ".prefab";
                var current = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (current) return current;
                var source = new GameObject(name);
                try
                {
                    build(source.transform);
                    var asset = PrefabUtility.SaveAsPrefabAsset(source, path);
                    if (!asset) throw new InvalidOperationException("Cannot save environment module: " + path);
                    return asset;
                }
                finally { Object.DestroyImmediate(source); }
            }
        }
    }
}
