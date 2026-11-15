using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmPlaytestRepairs
    {
        private const string ScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string Architecture = "Assets/Game/Art/FranksFarmArchitecture/";
        private const string Review = "output/farm-coop-fixes/retest/";
        private const string WagonAsset = "Assets/AssetReview/q_medieval-village-megakit/FBX_Medieval_Village_MegaKit[Standard]/Prop_Wagon.fbx";

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string name) => all.Single(t => t && t.name == name);
            Directory.CreateDirectory(Review);
            var rollback = Review + "FranksConveyor.before.unity";
            if (!File.Exists(rollback)) File.Copy(ScenePath, rollback);

            var entrance = Find("Front door | locked at night");
            entrance.gameObject.SetActive(true);
            InstallHouseDoor(entrance);
            var privy = Find("Toilet | west upper yard");
            RestorePrivy(privy);

            foreach (var t in all.Where(t => t && t.GetComponent<TextMesh>()
                && (t.name.StartsWith("F — поговорить") || t.GetComponent<TextMesh>().text.Contains("ПРОТОТИП"))))
                Object.DestroyImmediate(t.gameObject);
            var oldWorkerBlock = all.FirstOrDefault(t => t && t.name.StartsWith("PLACEHOLDER — replace with approved worker"));
            if (oldWorkerBlock && oldWorkerBlock.TryGetComponent<Renderer>(out var marker)) marker.enabled = false;

            foreach (var t in all.Where(t => t && t.GetComponent<Renderer>() && t.position.y > 2f
                && t.position.z > -8f && t.position.z < 20f && Mathf.Abs(t.position.x) < 14f
                && (t.name == "Crate_Wooden" || t.name == "Barrel_Apples" || t.name == "Chopping block"
                    || t.name.Contains("| west work bay") || t.name.Contains("| east threshold side"))))
                AddPropCollider(t);

            // Consecutive segments turned toward the following point shared a coplanar face.
            foreach (var t in all.Where(t => t && t.name == "Bridge parapet masonry" && t.parent.name == "Overnight | relief and meadow r1"))
                if (t.localScale.z >= 1.499f) t.localScale -= Vector3.forward * .045f;

            var lift = Object.FindAnyObjectByType<RuneFreightLift>();
            var glow = Find("Local blue floor glow");
            if (!glow.TryGetComponent<LiftFloorGlow>(out _))
                SetLiftGlow(lift, glow, Find("Magic under carved slots").GetComponent<Renderer>());
            InstallLiftWisps(lift, glow.GetComponent<LiftFloorGlow>());
            foreach (var t in all.Where(t => t && t.name == "Stone threshold | fixed landing" && t.parent == lift.Cabin.parent))
            {
                // Retain the continuous path for collision. Keep the drawn stone from sitting in the platform plane.
                var surface = t.GetComponent<Renderer>();
                if (!surface.enabled) continue;
                var skin = Object.Instantiate(t.gameObject, t.parent);
                skin.name = "Fixed landing stone finish";
                Object.DestroyImmediate(skin.GetComponent<Collider>());
                skin.transform.position -= Vector3.up * .022f;
                surface.enabled = false;
            }

            var terrain = Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();
            if (!Object.FindAnyObjectByType<FarmRoadWagon>())
            {
                var path = all.Where(t => t && t.TryGetComponent<WaypointPath>(out var candidate) && candidate.Points.Count >= 2)
                    .Select(t => t.GetComponent<WaypointPath>()).First(v => v.name.Contains("Main approach"));
                AddWagon(path, terrain);
            }
            var playerPrefab = PrefabUtility.LoadPrefabContents("Assets/Game/Art/FarmSheepIntake/FarmCoopPlayer.prefab");
            try
            {
                var rig = playerPrefab.GetComponent<ProceduralRig>();
                var settings = new SerializedObject(rig);
                settings.FindProperty("poseFps").intValue = 8;
                if (settings.ApplyModifiedPropertiesWithoutUndo())
                    PrefabUtility.SaveAsPrefabAsset(playerPrefab, "Assets/Game/Art/FarmSheepIntake/FarmCoopPlayer.prefab");
            }
            finally { PrefabUtility.UnloadPrefabContents(playerPrefab); }

            Physics.SyncTransforms();
            if (!privy.GetComponentInChildren<DoorInteract>() || !entrance.GetComponentInParent<DoorInteract>()
                || !Object.FindAnyObjectByType<FarmRoadWagon>() || !glow.GetComponent<LiftFloorGlow>()
                || lift.Cabin.parent.Cast<Transform>().Count(t => t.name == "Fixed landing stone finish") != 4)
                throw new InvalidOperationException("Farm repair scene assertions failed.");
            RemovePrototypePresentation(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save farm.");
            Debug.Log("Applied Frank's Farm playtest repairs.");
        }

        private static Transform New(string name, Transform parent)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent, false);
            return result;
        }

        private static void RestorePrivy(Transform privy)
        {
            var approved = AssetDatabase.LoadAssetAtPath<GameObject>(Architecture + "PrivyDoorLeaf.prefab");
            if (!approved || !approved.GetComponent<BoxCollider>()) throw new InvalidOperationException("The approved privy leaf is missing.");
            if (privy.Find("Privy hinge/PrivyDoorLeaf")) return;

            var previous = privy.Find("Privy hinge/Privy door") ?? privy.Find("Privy door");
            Bounds opening = previous.GetComponent<BoxCollider>().bounds;
            var oldHinge = privy.Find("Privy hinge");
            var timber = previous.GetComponent<Renderer>().sharedMaterial;
            var width = approved.GetComponent<BoxCollider>().size.x;
            var height = approved.GetComponent<BoxCollider>().size.y;
            var floor = new Vector3(opening.center.x, opening.min.y, opening.center.z);
            var hinge = oldHinge ? oldHinge : New("Privy hinge", privy);
            foreach (var oldLeaf in hinge.Cast<Transform>().ToArray()) Object.DestroyImmediate(oldLeaf.gameObject);
            if (previous) Object.DestroyImmediate(previous.gameObject);
            hinge.SetPositionAndRotation(floor - Vector3.right * width * .5f, Quaternion.identity);
            PrefabUtility.InstantiatePrefab(approved, hinge);
            if (!hinge.TryGetComponent<DoorInteract>(out var door)) door = hinge.gameObject.AddComponent<DoorInteract>();
            door.Configure(84);
            if (!hinge.TryGetComponent<ConveyorInteraction>(out var control)) control = hinge.gameObject.AddComponent<ConveyorInteraction>();
            control.Configure(FarmAction.Door, "открыть дверь", null);

            float jamb = (opening.size.x - width) * .5f;
            foreach (float side in new[] { -1f, 1f })
                Jamb("Privy side jamb", privy, opening.center + Vector3.right * side * (width + jamb) * .5f,
                    new Vector3(jamb, opening.size.y, .13f), timber);
            float header = opening.size.y - height;
            Jamb("Privy head jamb", privy, floor + Vector3.up * (height + header * .5f),
                new Vector3(width, header, .13f), timber);
        }

        private static void InstallHouseDoor(Transform entrance)
        {
            if (entrance.GetComponentInParent<DoorInteract>()) return;
            var solid = entrance.GetComponent<Collider>();
            var bounds = solid.bounds;
            var hinge = New("House entrance | hinge", entrance.parent);
            hinge.position = new Vector3(bounds.min.x, bounds.min.y, bounds.min.z - .015f);
            entrance.SetParent(hinge, true);
            var painted = entrance.GetComponent<Renderer>();
            var timber = painted.sharedMaterial;
            painted.enabled = false;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AssetReview/q_medieval-village-megakit/FBX_Medieval_Village_MegaKit[Standard]/Door_2_Flat.fbx");
            if (!model) throw new InvalidOperationException("House door model is missing.");
            var leaf = ((GameObject)PrefabUtility.InstantiatePrefab(model, hinge)).transform;
            var parts = leaf.GetComponentsInChildren<Renderer>();
            foreach (var renderer in parts) renderer.sharedMaterial = timber;
            var mesh = parts[0].bounds;
            foreach (var part in parts) mesh.Encapsulate(part.bounds);
            leaf.localScale = Vector3.Scale(leaf.localScale, new Vector3(bounds.size.x / mesh.size.x,
                bounds.size.y / mesh.size.y, bounds.size.z / Mathf.Max(mesh.size.z, .015f)));
            mesh = parts[0].bounds;
            foreach (var part in parts) mesh.Encapsulate(part.bounds);
            leaf.position += bounds.center - mesh.center;
            foreach (var collider in leaf.GetComponentsInChildren<Collider>())
                collider.enabled = false;
            hinge.gameObject.AddComponent<DoorInteract>().Configure(96, true);
        }

        private static void Jamb(string name, Transform parent, Vector3 center, Vector3 size, Material material)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.position = center;
            g.transform.localScale = size;
            g.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void AddPropCollider(Transform t)
        {
            if (t.GetComponentInChildren<Collider>() || !t.TryGetComponent<MeshFilter>(out var filter) || !filter.sharedMesh) return;
            var collider = t.gameObject.AddComponent<BoxCollider>();
            collider.center = filter.sharedMesh.bounds.center;
            collider.size = filter.sharedMesh.bounds.size;
        }

        private static void SetLiftGlow(RuneFreightLift lift, Transform lamp, Renderer subfloor)
        {
            var t = New("Cold motes rising from circular floor joints", lift.Cabin);
            t.localPosition = Vector3.up * .014f;
            t.localRotation = Quaternion.Euler(-90, 0, 0);
            var motes = t.gameObject.AddComponent<ParticleSystem>();
            var main = motes.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.35f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.15f, .65f);
            main.startSize = new ParticleSystem.MinMaxCurve(.022f, .062f);
            main.startColor = new Color(.28f, .58f, .81f, .64f);
            main.maxParticles = 52;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 1.39f;
            shape.radiusThickness = .36f;
            shape.alignToDirection = false;
            var velocity = motes.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.y = .65f;
            var emission = motes.emission;
            emission.rateOverTime = 4f;
            motes.GetComponent<ParticleSystemRenderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/AirMotes.mat");
            lamp.gameObject.AddComponent<LiftFloorGlow>().Configure(lift, motes, subfloor);
        }

        private static void InstallLiftWisps(RuneFreightLift lift, LiftFloorGlow glow)
        {
            const string folder = "Assets/Game/Art/StoneLiftManual/";
            var particles = lift.Cabin.Find("Cold motes rising from circular floor joints").GetComponent<ParticleSystem>();
            var main = particles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .042f);
            main.startColor = new Color(.43f, .66f, .88f, .71f);
            var mote = AssetDatabase.LoadAssetAtPath<Material>(folder + "FloorMagicMotes.mat");
            if (!mote)
            {
                mote = new Material(Shader.Find("DarkFantasy/Fog Ember"));
                mote.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/Wayfinding/SoftMote.asset"));
                AssetDatabase.CreateAsset(mote, folder + "FloorMagicMotes.mat");
            }
            particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = mote;

            var flow = lift.Cabin.Find("Magic | smoke from circular stone grooves");
            if (flow) return;
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "FloorMagic.mat");
            if (!material)
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(folder + "FloorMagic.shader");
                if (!shader) throw new InvalidOperationException("Lift magic shader is missing.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, folder + "FloorMagic.mat");
            }
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + "FloorMagicWisps.asset");
            if (!mesh)
            {
                const int segments = 48;
                const int bands = 4;
                var positions = new List<Vector3>();
                var texcoords = new List<Vector2>();
                var faces = new List<int>();
                foreach (float radius in new[] { .63f, 1.29f })
                {
                    int start = positions.Count;
                    for (int i = 0; i <= segments; i++)
                    {
                        float a = i / (float)segments * Mathf.PI * 2;
                        for (int j = 0; j <= bands; j++)
                        {
                            float h = j / (float)bands;
                            float spread = radius + h * (.06f + .10f * Mathf.Cos(a * 3 + radius));
                            positions.Add(new Vector3(Mathf.Sin(a) * spread, h * .87f, Mathf.Cos(a) * spread));
                            texcoords.Add(new Vector2(i / (float)segments, h));
                            if (i == 0 || j == 0) continue;
                            int v = start + i * (bands + 1) + j;
                            faces.AddRange(new[] { v - bands - 2, v - 1, v, v - bands - 2, v, v - bands - 1 });
                        }
                    }
                }
                mesh = new Mesh { name = "Lift subfloor wisps" };
                mesh.SetVertices(positions);
                mesh.SetUVs(0, texcoords);
                mesh.SetTriangles(faces, 0);
                mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, folder + "FloorMagicWisps.asset");
            }
            flow = New("Magic | smoke from circular stone grooves", lift.Cabin);
            flow.localPosition = Vector3.up * .018f;
            flow.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = flow.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glow.ConfigureWisps(renderer);
        }

        private static void AddWagon(WaypointPath path, Collider ground)
        {
            if (!WaypointPathEditor.TrySampleCenterline(path.Points.Select(v => v.position).ToArray(),
                float.MaxValue, .65f, out var curve, out var error, path.Smoothness))
                throw new InvalidOperationException(error);
            var route = curve.Where(v => v.z is < -33 and > -135).OrderByDescending(v => v.z)
                .Select(v =>
                {
                    if (!ground.Raycast(new Ray(new Vector3(v.x, 50, v.z), Vector3.down), out var hit, 120))
                        throw new InvalidOperationException("Wagon route leaves ground at " + v);
                    return hit.point + Vector3.up * .025f;
                }).ToArray();
            if (route.Length < 25 || route[0].z - route[^1].z < 45)
                throw new InvalidOperationException("Wagon route does not cross the road from the farm.");
            var root = New("Intro | passing covered wagon", null);
            root.position = route[0];
            var visual = New("Wagon movement", root);
            InstallWagonModel(visual);
            root.gameObject.AddComponent<FarmRoadWagon>().Configure(visual, route);
        }

        public static void AlignWagonInScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var wagon = Object.FindAnyObjectByType<FarmRoadWagon>();
            if (!wagon) throw new InvalidOperationException("The scene has no road wagon.");
            var visual = (Transform)new SerializedObject(wagon).FindProperty("vehicle").objectReferenceValue;
            Directory.CreateDirectory(Review);
            var rollback = Review + "FranksConveyor.before-wagon-axis.unity";
            if (!File.Exists(rollback)) File.Copy(ScenePath, rollback);
            InstallWagonModel(visual);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unable to save wagon alignment.");
        }

        public static void ClearFarmPlaceholdersInScene()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Directory.CreateDirectory(Review);
            var rollback = Review + "FranksConveyor.before-placeholder-cleanup.unity";
            if (!File.Exists(rollback)) File.Copy(ScenePath, rollback);
            RemovePrototypePresentation(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Unable to save farm cleanup.");
        }

        private static void RemovePrototypePresentation(UnityEngine.SceneManagement.Scene scene)
        {
            var oldYard = scene.GetRootGameObjects().Single(g => g.name == "04 | Spacious surface farm").transform;
            foreach (var name in new[] { "Water pump", "Pump handle", "Feed crate", "Brush bench" })
            {
                var prop = oldYard.Find(name);
                if (prop && !prop.GetComponentInChildren<ConveyorInteraction>(true))
                    Object.DestroyImmediate(prop.gameObject);
            }

            var oldLabels = new HashSet<string> { "ОСМОТР", "ЗДОРОВЫЕ", "КАРАНТИН" };
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "09 | Safe castle ritual room") continue;
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t) continue;
                    bool oldSign = t.name.StartsWith("Sign | ", StringComparison.Ordinal) && t.GetComponent<TMPro.TMP_Text>();
                    bool sheepSign = root.name == "Surface | sheep inspection and quarantine"
                        && oldLabels.Contains(t.name) && t.GetComponent<TextMesh>();
                    if (oldSign || sheepSign) Object.DestroyImmediate(t.gameObject);
                }
            }

            // These designer cubes still own their action and hit target. Replace only the visible piece.
            var controls = scene.GetRootGameObjects().Where(g => g.name != "09 | Safe castle ritual room")
                .SelectMany(g => g.GetComponentsInChildren<ConveyorInteraction>(true))
                .Where(c => c.name is "Portal return seal" or "Call lift from pier" or "Rest bed" or "Barn game");
            var stone = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Weathered_limestone.mat");
            var iron = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Black_iron.mat");
            foreach (var control in controls)
            {
                var marker = control.GetComponent<MeshRenderer>();
                if (!marker || !marker.enabled || marker.sharedMaterial.name != "Brass") continue;
                var fixture = New("Control | dark metal and stone", control.transform.parent);
                fixture.position = control.transform.position;
                fixture.rotation = Quaternion.Euler(0, control.transform.eulerAngles.y, 0);
                Part(PrimitiveType.Cube, "Stone mount", new Vector3(0, -.62f, 0),
                    new Vector3(.28f, 1.20f, .27f), stone);
                var face = Part(PrimitiveType.Cylinder, "Iron face", new Vector3(0, -.04f, 0),
                    new Vector3(.43f, .055f, .43f), iron);
                if (control.Action is FarmAction.Portal or FarmAction.LiftDown)
                    face.localRotation = Quaternion.Euler(90, 0, 0);
                if (control.Action == FarmAction.LiftDown)
                    Part(PrimitiveType.Cube, "Lever arm", new Vector3(.08f, .13f, 0),
                        new Vector3(.075f, .38f, .075f), iron).localRotation = Quaternion.Euler(0, 0, -29);
                fixture.SetParent(control.transform, true);
                marker.enabled = false;

                Transform Part(PrimitiveType type, string name, Vector3 position, Vector3 size, Material material)
                {
                    var part = GameObject.CreatePrimitive(type);
                    part.name = name;
                    part.transform.SetParent(fixture, false);
                    part.transform.localPosition = position;
                    part.transform.localScale = size;
                    part.GetComponent<MeshRenderer>().sharedMaterial = material;
                    Object.DestroyImmediate(part.GetComponent<Collider>());
                    return part.transform;
                }
            }
            FinishControlProps(scene);
        }

        // Keep the authored hit boxes and action references; replace only the blockout surfaces.
        private static void FinishControlProps(UnityEngine.SceneManagement.Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            var remaining = roots.SelectMany(g => g.GetComponentsInChildren<ConveyorInteraction>(true))
                .Where(c => c.gameObject.activeInHierarchy && c.name is ("Portal return seal" or "Call lift from yard" or "Wife letter" or "Ritual seal"))
                .ToArray();
            var iron = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Black_iron.mat");
            var stone = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Weathered_limestone.mat");
            var oak = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Old_oak.mat");
            var wax = AssetDatabase.LoadAssetAtPath<Material>(Architecture + "Faded_red_cloth.mat");
            var rune = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Cold_rune.mat");
            foreach (var action in remaining)
            {
                var marker = action.GetComponent<MeshRenderer>();
                if (action.Action == FarmAction.Portal)
                {
                    FitPortalSeal(action, marker, iron, rune);
                    continue;
                }
                var name = "Presentation | " + action.name;
                if (!marker || action.transform.Find(name)) continue;
                var visual = New(name, null);
                visual.position = marker.bounds.center;
                if (action.Action == FarmAction.Lore)
                {
                    const string paperPath = "Assets/Game/Art/FranksConveyor/Folded_Farm_Paper.mat";
                    var paper = AssetDatabase.LoadAssetAtPath<Material>(paperPath);
                    if (!paper)
                    {
                        paper = new Material(marker.sharedMaterial);
                        paper.SetColor("_BaseColor", new Color(.77f, .69f, .59f, 1));
                        paper.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/QuestGuide/QuestGuide_Paper.png"));
                        AssetDatabase.CreateAsset(paper, paperPath);
                    }
                    var room = roots.Single(g => g.name == "03 | Rooms and story props");
                    var table = room.transform.Find("Broken table top").GetComponent<Collider>();
                    var ray = new Ray(visual.position + Vector3.up, Vector3.down);
                    Physics.SyncTransforms();
                    if (!table.Raycast(ray, out var hit, 2f))
                        throw new InvalidOperationException("The replacement letter must rest on Frank's existing broken table.");
                    visual.SetPositionAndRotation(hit.point + hit.normal * .016f,
                        Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0, -12f, 0));
                    Part(PrimitiveType.Cube, "Folded parchment", Vector3.zero, new Vector3(.33f, .010f, .42f), paper);
                    Part(PrimitiveType.Cube, "Turned edge", new Vector3(.128f, .010f, .02f),
                        new Vector3(.064f, .010f, .37f), paper).localRotation = Quaternion.Euler(0, 0, 10);
                    for (int i = 0; i < 5; i++)
                        Part(PrimitiveType.Cube, "Faded ink", new Vector3(-.026f, .006f, -.07f+i*.04f),
                            new Vector3(i==4?.095f:.18f+(i%2)*.031f, .0012f, .0035f), oak);
                    Part(PrimitiveType.Cylinder, "Broken wax seal", new Vector3(.066f, .012f, -.109f),
                        new Vector3(.063f, .006f, .057f), wax);
                }
                else
                {
                    bool lift = action.Action == FarmAction.LiftUp;
                    if (!lift && action.Action != FarmAction.Ritual)
                        throw new InvalidOperationException("Unexpected blockout control " + action.name);
                    float height = lift ? 1.18f : 1.0f;
                    float radius = lift ? .21f : .34f;
                    Vector3 front = lift ? Vector3.back : Vector3.forward;
                    visual.rotation = Quaternion.LookRotation(front);
                    Part(PrimitiveType.Cylinder, "Stone footing", new Vector3(0,-height+.052f,0),
                        new Vector3(radius+.12f,.055f,radius+.12f), stone);
                    Part(PrimitiveType.Cylinder, "Stone pedestal", new Vector3(0,-height*.5f,0),
                        new Vector3(radius,height*.5f,radius), stone);
                    if (lift)
                    {
                        Part(PrimitiveType.Cylinder, "Iron pivot", new Vector3(0, .025f,.07f),
                            new Vector3(.21f,.047f,.21f), iron).localRotation = Quaternion.Euler(90,0,0);
                        Part(PrimitiveType.Cube, "Forged arm", new Vector3(.03f,.10f,.14f),
                            new Vector3(.051f,.22f,.057f), iron).localRotation = Quaternion.Euler(0,0,-31);
                        Part(PrimitiveType.Cylinder, "Oak grip", new Vector3(.085f,.201f,.148f),
                            new Vector3(.074f,.061f,.074f), oak).localRotation = Quaternion.Euler(0,0,90);
                    }
                    else
                    {
                        Part(PrimitiveType.Cylinder, "Iron rim", new Vector3(0,.022f,0),
                            new Vector3(.50f,.028f,.50f), iron);
                        Part(PrimitiveType.Cylinder, "Seal tablet", new Vector3(0,.057f,0),
                            new Vector3(.39f,.022f,.39f), stone);
                        foreach (float angle in new[]{45f,-45f})
                            Part(PrimitiveType.Cube, "Rune inlay", new Vector3(0,.081f,0),
                                new Vector3(.038f,.006f,.21f), rune).localRotation=Quaternion.Euler(0,angle,0);
                    }
                }
                visual.SetParent(action.transform, true);
                marker.enabled = false;

                Transform Part(PrimitiveType type, string name, Vector3 position, Vector3 size, Material material)
                {
                    var part = GameObject.CreatePrimitive(type);
                    part.name = name;
                    part.layer = action.gameObject.layer;
                    part.transform.SetParent(visual, false);
                    part.transform.localPosition = position;
                    part.transform.localScale = size;
                    part.GetComponent<MeshRenderer>().sharedMaterial = material ? material :
                        throw new InvalidOperationException("Missing visual material for " + part.name);
                    Object.DestroyImmediate(part.GetComponent<Collider>());
                    return part.transform;
                }
            }
        }

        private static void FitPortalSeal(ConveyorInteraction action, MeshRenderer marker, Material dark, Material rune)
        {
            const string name = "Presentation | etched return rune";
            if (action.transform.Find(name)) return;
            const string path = "Assets/Game/Art/PortalArrival/R6/PortalReturnEtching.asset";
            var stone = action.gameObject.scene.GetRootGameObjects().Single(g => g.name == "Portal arrival | art pass")
                .transform.Find("Stone portal | continuous R6");
            var colliders = stone.GetComponentsInChildren<MeshCollider>().Where(c => c.enabled).ToArray();
            var target = action.GetComponent<BoxCollider>();
            Physics.SyncTransforms();
            var aim = new Vector3(.6f, .24f, 1f).normalized;
            var eye = target.bounds.center + aim * 1.65f;
            var viewRight = Vector3.Cross(Vector3.up, aim).normalized;
            var viewUp = Vector3.Cross(aim, viewRight);
            var offsets = Enumerable.Range(-4,9).SelectMany(x=>Enumerable.Range(-4,9)
                .Select(y=>new Vector2(x,y)*.048f)).OrderBy(p=>p.sqrMagnitude).ToArray();
            RaycastHit centre=default;
            float radius=0;
            foreach (float size in new[]{.176f,.152f,.130f})
            {
                foreach (var move in offsets)
                {
                    var ray = new Ray(eye+viewRight*move.x+viewUp*move.y,-aim);
                    if (!target.Raycast(ray,out var box,2.4f) || !Cast(ray,2.4f,out var candidate) ||
                        box.distance>candidate.distance+.012f || candidate.normal.y>.84f) continue;
                    var n = candidate.normal;
                    var across = Vector3.Cross(Vector3.up,n).normalized;
                    var vertical = Vector3.Cross(n,across);
                    bool fits=true;
                    for(int i=0;i<32 && fits;i++)
                    {
                        float a=i*2f*Mathf.PI/32f;
                        var point=candidate.point+(size+.013f)*(across*Mathf.Cos(a)+vertical*Mathf.Sin(a));
                        fits=Cast(new Ray(point+n*.14f,-n),.28f,out var sample) &&
                            Vector3.Dot(n,sample.normal)>.72f && Mathf.Abs(sample.distance-.14f)<.061f;
                    }
                    if (!fits) continue;
                    centre=candidate;
                    radius=size;
                    break;
                }
                if (radius>0) break;
            }
            if (radius==0) throw new InvalidOperationException("No continuous portal stone inside the seal's hit target.");
            var normal = centre.normal;
            var right = Vector3.Cross(Vector3.up, normal).normalized;
            var up = Vector3.Cross(normal, right);

            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var recess = new List<int>();
            var inlay = new List<int>();
            // Sample the actual stone surface rather than placing a flat disc over the moulding.
            void Vertex(Vector2 p, float lift)
            {
                var onPlane = centre.point + right*p.x + up*p.y;
                if (!Cast(new Ray(onPlane + normal*.14f, -normal), .28f, out var hit) ||
                    Vector3.Dot(normal,hit.normal) < .65f)
                    throw new InvalidOperationException("The carving crosses the edge of the portal stone.");
                vertices.Add(action.transform.InverseTransformPoint(hit.point + hit.normal*lift));
                uv.Add(p*3f + Vector2.one*.5f);
            }
            void Cut(Vector2 a, Vector2 b, float width, float lift, List<int> indices)
            {
                Vector2 side = Vector2.Perpendicular((b-a).normalized)*width*.5f;
                int steps = Mathf.CeilToInt(Vector2.Distance(a,b)/.014f);
                for (int j=0; j<steps; j++)
                {
                    int n=vertices.Count;
                    var start=Vector2.Lerp(a,b,(float)j/steps);
                    var end=Vector2.Lerp(a,b,(float)(j+1)/steps);
                    Vertex(start-side,lift);Vertex(end-side,lift);Vertex(end+side,lift);Vertex(start+side,lift);
                    indices.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
                }
            }
            Vector2 Around(int i)
            {
                float a = i*2f*Mathf.PI/32f;
                return new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(radius+.004f*Mathf.Sin(i*1.33f));
            }
            for (int i=0; i<32; i++)
                if (i!=7 && i!=21) Cut(Around(i),Around(i+1),i%3==0?.013f:.010f,.0014f,recess);
            var glyph = new[]{new Vector2(-.074f,.079f),new Vector2(.060f,-.072f),
                new Vector2(.069f,.087f),new Vector2(-.063f,-.087f),new Vector2(0,.110f),new Vector2(0,.061f)};
            for (int i=0; i<glyph.Length; i+=2)
            {
                Cut(glyph[i]*(radius/.176f),glyph[i+1]*(radius/.176f),.027f,.0016f,recess);
                Cut(glyph[i]*(radius/.176f),glyph[i+1]*(radius/.176f),.014f,.0025f,inlay);
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = new Mesh {name="Etched portal return rune"};
                AssetDatabase.CreateAsset(mesh, path);
            }
            mesh.Clear(); mesh.SetVertices(vertices); mesh.SetUVs(0,uv);
            mesh.subMeshCount=2; mesh.SetTriangles(recess,0); mesh.SetTriangles(inlay,1);
            mesh.RecalculateBounds(); mesh.RecalculateNormals(); EditorUtility.SetDirty(mesh);
            var output = New(name, action.transform);
            output.localPosition=Vector3.zero; output.localRotation=Quaternion.identity; output.localScale=Vector3.one;
            output.gameObject.layer=action.gameObject.layer;
            output.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=output.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=new[]{dark,rune};
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            foreach (var oldName in new[]{"Control | dark metal and stone", "Presentation | Portal return seal"})
                if (action.transform.Find(oldName) is Transform old && old) Object.DestroyImmediate(old.gameObject);
            marker.enabled=false;
            AssetDatabase.SaveAssets();

            bool Cast(Ray ray, float distance, out RaycastHit nearest)
            {
                nearest=default; bool found=false;
                foreach(var collider in colliders)
                    if(collider.Raycast(ray,out var hit,distance) && (!found||hit.distance<nearest.distance))
                    { nearest=hit; found=true; }
                return found;
            }
        }

        private static void InstallWagonModel(Transform visual)
        {
            var previous = visual.childCount > 0 ? visual.GetChild(0) : null;
            if (previous && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(previous) == WagonAsset)
            {
                FitWagonModel(previous);
                return;
            }
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(WagonAsset);
            if (!source) throw new InvalidOperationException("The wheeled wagon asset is missing.");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(source, visual);
            FitWagonModel(model.transform);
            if (previous) Object.DestroyImmediate(previous.gameObject);
        }

        private static void FitWagonModel(Transform cart)
        {
            var source = PrefabUtility.GetCorrespondingObjectFromSource(cart);
            if (!source) throw new InvalidOperationException("Wagon must use an imported model prefab.");
            var renderers = cart.GetComponentsInChildren<Renderer>();
            var before = cart.localEulerAngles;
            cart.localPosition = Vector3.zero;
            cart.localRotation = source.localRotation;
            cart.localScale = source.localScale;
            // The FBX root stands the model up. Turn it around Unity's up axis without replacing that rotation.
            if (ModelBounds().size.x > ModelBounds().size.z)
                cart.localRotation = Quaternion.Euler(0, 90, 0) * source.localRotation;
            cart.localScale *= 3.5f / Mathf.Max(ModelBounds().size.z, .01f);
            var bounds = ModelBounds();
            cart.position += cart.parent.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(cart);
            var up = cart.localRotation * Quaternion.Inverse(source.localRotation) * Vector3.up;
            if (Vector3.Dot(up, Vector3.up) < .999f)
                throw new InvalidOperationException("Fitting the wagon changed the model's imported up axis.");
            Debug.Log($"Wagon FBX orientation {source.localEulerAngles:F1}; scene {before:F1} → {cart.localEulerAngles:F1}; bounds {bounds.size:F2}.");

            Bounds ModelBounds()
            {
                var b = renderers[0].bounds;
                foreach (var r in renderers) b.Encapsulate(r.bounds);
                return b;
            }
        }
    }
}
