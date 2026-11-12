using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using TMPro;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using UHPA.Playground.Showcase;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds Assets/Game/Scenes/Tests/WatcherTerrainLab.unity: the player of ReadablePixelLab (same Watcher, rig, camera
    /// and render setup) on a loop of stations that reproduce the accepted UHPA showcase courses, so every mechanic can
    /// be played by hand. Geometry dimensions come from the showcase's own helpers (TerrainCourse, MantleTower,
    /// ObstacleCourse, WallCourse) and the measured leg reach L and body height H of the player's rig.
    ///
    /// ReadablePixelLab itself is never modified: the scene is opened, saved under the new path and then rebuilt.
    /// </summary>
    public static class WatcherTerrainLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/WatcherTerrainLab.unity";
        private const string SourceScene = "Assets/Game/Scenes/Tests/ReadablePixelLab.unity";
        private const string FloorMaterialPath = "Assets/Game/Materials/Floor.mat", StoneMaterialPath = "Assets/Game/Materials/Stone.mat";
        private const string TorchPath = "Assets/Game/Art/LightSources/Torch/Torch_Fitting.prefab";
        private static readonly string[] Keep = { "Player", "Moonlight", "ASCII Renderer B1", "FogRoute_Example" };

        // Loop: counter-clockwise, stations on the four edges of a rectangle, each in its own frame (+Z is the walking
        // direction of the station). The start is at the south-west corner facing east.
        public const float LoopWidth = 84f, LoopDepth = 66f;

        /// <summary>Measured rig dimensions every course is sized by.</summary>
        public struct Rig
        {
            public float Leg, Height, ShoulderWidth, Radius;
            public UHPABodyData Body;
            public RigBinding Binding;
            public UHPAGaitSettings Settings;
        }

        [MenuItem("Dark Fantasy/Watcher/Build Terrain Lab")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play first.");
            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            // Saved under the new path first: from here on the open scene is the lab, ReadablePixelLab stays as it was.
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new InvalidOperationException("Could not create " + ScenePath);
            foreach (var root in scene.GetRootGameObjects())
                if (Array.IndexOf(Keep, root.name) < 0) UnityEngine.Object.DestroyImmediate(root);

            var player = GameObject.Find("Player");
            if (player == null) throw new InvalidOperationException("ReadablePixelLab has no Player.");
            var rig = Measure(player);
            var floorMaterial = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(StoneMaterialPath);
            var root2 = new GameObject("Terrain Lab").transform;

            var floor = Box(root2, new Vector3(LoopWidth * .5f, -.5f, LoopDepth * .5f), new Vector3(LoopWidth + 60f, 1f, LoopDepth + 60f), Quaternion.identity, floorMaterial, "Lab floor");
            floor.gameObject.isStatic = true;

            var labels = new List<(Transform, string)>();
            BuildStations(root2, rig, material, labels);
            PlacePlayer(player);
            Lights(root2);
            foreach (var (station, text) in labels) Label(station, text, material);
            new GameObject("Terrain lab help").AddComponent<WatcherTerrainLabHelp>();
            // The lab is where the clip-driven body is developed; ReadablePixelLab keeps the procedural body only.
            var motionSet = AssetDatabase.LoadAssetAtPath<DarkFantasy.Locomotion.WatcherMotionSet>(WatcherClipAnimationBuilder.MotionSetPath);
            if (motionSet != null) WatcherClipAnimationBuilder.Install(player, motionSet);
            ReleaseMeasurement();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[DarkFantasy] Terrain lab saved: {ScenePath} (leg reach L={rig.Leg:F3} m, height H={rig.Height:F3} m).");
        }

        // ---- measurement ----------------------------------------------------------------------------------------

        private static UHPARigData rigData;

        public static Rig Measure(GameObject player)
        {
            var locomotion = player.GetComponent<WatcherUhpaLocomotion>();
            var serialized = new SerializedObject(locomotion);
            var anatomy = (RigDefinition)serialized.FindProperty("anatomy").objectReferenceValue;
            var model = (Animator)serialized.FindProperty("model").objectReferenceValue;
            if (!RigBinder.TryBind(model.transform, anatomy, out var binding, out _))
                throw new InvalidOperationException("The Watcher rig does not bind.");
            var measurements = HumanoidMeasurements.Capture(binding);
            rigData = UHPARigDataRegistry.Acquire(measurements);
            var body = rigData.Body;
            var controller = player.GetComponent<CharacterController>();
            return new Rig
            {
                Leg = measurements.MinimumLegReach, Height = binding.Height, Binding = binding, Body = body,
                ShoulderWidth = Mathf.Abs(body.RightArm.UpperReference.x - body.LeftArm.UpperReference.x),
                Radius = controller.radius, Settings = UHPAGaitSettings.Default
            };
        }

        private static void ReleaseMeasurement()
        {
            if (rigData != null) UHPARigDataRegistry.Release(rigData);
            rigData = null;
        }

        // ---- the stations ---------------------------------------------------------------------------------------

        private static Transform Station(Transform parent, string name, float x, float z, float yaw)
        {
            var station = new GameObject(name).transform;
            station.SetParent(parent, false);
            station.position = new Vector3(x, 0f, z);
            station.rotation = Quaternion.Euler(0f, yaw, 0f);
            return station;
        }

        private static void BuildStations(Transform root, Rig rig, Material material, List<(Transform, string)> labels)
        {
            float L = rig.Leg, H = rig.Height;
            const float south = 0f, east = LoopWidth, north = LoopDepth, west = 0f;

            // South edge, walking east (yaw 90): flat strip, hills, side slopes, stairs.
            var flat = Station(root, "1 Flat strip", 5f, south, 90f);
            FlatStrip(flat, material, 22f);
            labels.Add((flat, "1  FLAT STRIP 22 m\nwalk (WASD)  run (Shift)"));

            var hills = Station(root, "2 Slopes", 32f, south, 90f);
            float[] degrees = { 10f, 20f, 30f };
            for (int i = 0; i < 3; i++) Hill(hills, material, degrees[i], 4f * L, (i - 1) * 3.6f, "Hill " + degrees[i]);
            labels.Add((hills, "2  SLOPES 10 / 20 / 30 deg\nup, over the top, down"));

            var cross = Station(root, "3 Side slopes", 52f, south, 90f);
            for (int i = 0; i < 3; i++) SideSlope(cross, material, degrees[i], (i - 1) * 3.6f, "Side slope " + degrees[i]);
            labels.Add((cross, "3  SIDE SLOPES 10 / 20 / 30 deg\nwalk across"));

            var stairs = Station(root, "4 Stairs", 66f, south, 90f);
            StairsLane(stairs, material, TerrainCourse.Stairs(.25f * L, .45f * L, 6), -3.6f, "Low stairs");
            StairsLane(stairs, material, TerrainCourse.Stairs(.4f * L, .45f * L, 6), 0f, "High stairs");
            StairsLane(stairs, material, TerrainCourse.LandingStairs(L), 3.6f, "Stairs with landing");
            labels.Add((stairs, "4  STAIRS  low 0.25 L / high 0.4 L / landing\nup, then back down"));

            // East edge, walking north (yaw 0): uneven ground, gaps, step-over obstacles.
            var uneven = Station(root, "5 Uneven ground", east, 6f, 0f);
            Uneven(uneven, material, TerrainCourse.Uneven(L));
            labels.Add((uneven, "5  UNEVEN GROUND  stones and bumps"));

            var gaps = Station(root, "6 Gaps", east, 22f, 0f);
            Gaps(gaps, material, TerrainCourse.Gaps(L), rig.Radius);
            labels.Add((gaps, "6  GAPS AND EDGES  pit 1.5 L deep\nstand at the pit wall + Space to climb out"));

            var steps = Station(root, "7 Step-over", east, 52f, 0f);
            new ObstacleCourse(L, H).BuildGeometry(steps, steps.position, material, "Showcase obstacles");
            BoxRow(steps, material, L);
            labels.Add((steps, "7  STEP-OVER  curb .15 L, log .3 L, box .5 L, wide .2 L\nbox .7 L (the controller still steps up it)\nboxes .2 / .35 / .5 L in the side row"));

            // North edge, walking west (yaw 270): walls, vault, climb.
            var walls = Station(root, "8 Walls", east - 10f, north, 270f);
            WallLane(walls, material, rig);
            labels.Add((walls, "8  WALLS  wall alongside, corridor, dead end"));

            var vault = Station(root, "9 Vault walls", east - 32f, north, 270f);
            VaultWalls(vault, material, rig);
            labels.Add((vault, "9  VAULT  knee / hip / chest wall\nrun at a wall and press Space"));

            var climb = Station(root, "10 Climb ledges", east - 64f, north, 270f);
            Ledges(climb, material, rig);
            labels.Add((climb, "10  CLIMB  low / mid / high / too high\nstand in front, Space (hands must be free)"));

            // West edge, walking south (yaw 180): crawl bar and torch, then the leg-loss area in the middle.
            var crawl = Station(root, "11 Crawl under", west, north - 14f, 180f);
            CrawlBar(crawl, material, rig);
            labels.Add((crawl, "11  CRAWL UNDER  hold Ctrl\ntake the torch first (E): one hand held = slower crawl"));

            var plaza = Station(root, "12 Leg loss area", LoopWidth * .5f, LoopDepth * .5f, 0f);
            labels.Add((plaza, "12  OPEN AREA  K / L lose a leg  F9 restore\nthe body falls, then crawls; F9 stands it up"));
        }

        // ---- geometry (the showcase's builders, with lane widths a CharacterController can use) ------------------

        private static Transform Box(Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material, string name, bool collider = true)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localRotation = rotation;
            box.transform.localScale = size;
            if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
            if (!collider) UnityEngine.Object.DestroyImmediate(box.GetComponent<Collider>());
            return box.transform;
        }

        // The Box overload for a world-position parent frame (station roots are rotated, so positions are local).
        private static void FlatStrip(Transform station, Material material, float length)
        {
            for (float z = 0f; z <= length + .01f; z += 5f)
                Box(station, new Vector3(0f, .006f, z), new Vector3(3.2f, .012f, .06f), Quaternion.identity, material, "Tick " + z + " m", false);
            Box(station, new Vector3(-1.6f, .006f, length * .5f), new Vector3(.06f, .012f, length), Quaternion.identity, material, "Edge L", false);
            Box(station, new Vector3(1.6f, .006f, length * .5f), new Vector3(.06f, .012f, length), Quaternion.identity, material, "Edge R", false);
        }

        // Up the slope of the showcase (TerrainCourse.Slope: run 4 L), a level top, down again.
        private static void Hill(Transform station, Material material, float degrees, float run, float lateral, string name)
        {
            var course = TerrainCourse.Slope(degrees, run);
            float top = course.Top, length = run / Mathf.Cos(course.SlopeRadians), thickness = Mathf.Max(.2f, top), plateau = 3f, width = 3.2f;
            var up = Quaternion.Euler(-degrees, 0f, 0f);
            var down = Quaternion.Euler(degrees, 0f, 0f);
            Box(station, new Vector3(lateral, top * .5f, run * .5f) - up * Vector3.up * (thickness * .5f), new Vector3(width, thickness, length), up, material, name + " up");
            Box(station, new Vector3(lateral, top * .5f, run + plateau * .5f), new Vector3(width, top, plateau), Quaternion.identity, material, name + " top");
            Box(station, new Vector3(lateral, top * .5f, run + plateau + run * .5f) - down * Vector3.up * (thickness * .5f), new Vector3(width, thickness, length), down, material, name + " down");
        }

        // TerrainCourse.Cross geometry (a side slope with its low edge on the floor), 3.2 m wide so the capsule fits.
        private static void SideSlope(Transform station, Material material, float degrees, float lateral, string name)
        {
            float width = 3.2f, length = 9f;
            float baseHeight = .5f * width * Mathf.Tan(degrees * Mathf.Deg2Rad);
            var course = TerrainCourse.Cross(degrees, length, baseHeight);
            float thickness = Mathf.Max(.2f, course.CrossBase * 2f);
            var rotation = Quaternion.Euler(0f, 0f, course.CrossRadians * Mathf.Rad2Deg);
            var surfaceMid = new Vector3(lateral, course.CrossBase, length * .5f);
            Box(station, surfaceMid - rotation * Vector3.up * (thickness * .5f),
                new Vector3(width / Mathf.Cos(course.CrossRadians), thickness, length), rotation, material, name);
        }

        // TerrainCourse stairs (one box per step from the floor, as the showcase) with a plateau after them.
        private static void StairsLane(Transform station, Material material, TerrainCourse course, float lateral, string name)
        {
            float width = 3.2f, plateau = 4f;
            if (course.HasLanding)
            {
                for (int k = 1; k <= 3; k++)
                {
                    float level = k * course.Rise;
                    Box(station, new Vector3(lateral, level * .5f, (k - .5f) * course.Tread), new Vector3(width, level, course.Tread), Quaternion.identity, material, name + " first flight " + k);
                    level = 3f * course.Rise + k * course.SecondRise;
                    Box(station, new Vector3(lateral, level * .5f, course.SecondFlightStart + (k - .5f) * course.Tread), new Vector3(width, level, course.Tread), Quaternion.identity, material, name + " second flight " + k);
                }
                float landing = 3f * course.Rise;
                Box(station, new Vector3(lateral, landing * .5f, course.FirstFlightEnd + course.LandingLength * .5f), new Vector3(width, landing, course.LandingLength), Quaternion.identity, material, name + " landing");
            }
            else
            {
                for (int k = 1; k <= course.Steps; k++)
                    Box(station, new Vector3(lateral, k * course.Rise * .5f, (k - .5f) * course.Tread), new Vector3(width, k * course.Rise, course.Tread), Quaternion.identity, material, name + " step " + k);
            }
            float top = course.Top;
            Box(station, new Vector3(lateral, top * .5f, course.Run + plateau * .5f), new Vector3(width, top, plateau), Quaternion.identity, material, name + " plateau");
        }

        // TerrainCourse.Uneven: stones plus the bump strip (the showcase's BuildUnevenLane).
        private static void Uneven(Transform station, Material material, TerrainCourse course)
        {
            for (int row = 0; row < TerrainCourse.StoneRows; row++)
                for (int column = 0; column < TerrainCourse.StoneColumns; column++)
                {
                    course.Stone(row, column, out var center, out var size, out var rotation);
                    Box(station, center, size, rotation, material, "Stone " + row + "-" + column);
                }
            const int segments = 48;
            float spacing = (course.Run - course.BumpsStart) / segments;
            for (int k = 0; k < segments; k++)
            {
                float z0 = course.BumpsStart + k * spacing, z1 = z0 + spacing;
                float y0 = course.BumpHeight(z0), y1 = course.BumpHeight(z1);
                float angle = Mathf.Atan2(y1 - y0, spacing);
                var rotation = Quaternion.Euler(-angle * Mathf.Rad2Deg, 0f, 0f);
                float thickness = .1f * course.Leg;
                var surface = new Vector3(0f, .5f * (y0 + y1), .5f * (z0 + z1));
                Box(station, surface - rotation * Vector3.up * (thickness * .5f), new Vector3(2.4f * course.Leg, thickness, spacing / Mathf.Cos(angle)), rotation, material, "Bump " + k);
            }
        }

        // TerrainCourse.Gaps (BuildGapLane): banks at 1.5 L over the floor, so the openings are genuinely absent
        // support. Ramps lead up to the first bank and down from the last; the floor below is the pit.
        private static void Gaps(Transform station, Material material, TerrainCourse course, float capsuleRadius)
        {
            float leg = course.Leg, lift = 1.5f * leg;
            void Platform(float from, float to, float width, string title)
                => Box(station, new Vector3(0f, lift - .2f * leg, .5f * (from + to)), new Vector3(width, .4f * leg, to - from), Quaternion.identity, material, title);
            Platform(-6f * leg, course.SmallGapStart, 2.4f * leg, "Approach bank");
            Platform(course.SmallGapEnd, course.LedgeStart, 2.4f * leg, "Small gap far bank");
            // The showcase ledge (0.9 L) is narrower than this controller capsule; it is widened to fit it.
            Platform(course.LedgeStart, course.LedgeEnd, Mathf.Max(course.LedgeWidth, 2f * capsuleRadius + .3f), "Narrow ledge");
            Platform(course.LedgeEnd, course.WideGapStart, 2.4f * leg, "Stopping bank");
            Platform(course.WideGapEnd, course.Run + 6f * leg, 2.4f * leg, "Wide gap far bank");
            // Access ramps (12 degrees) on the banks' ends.
            float ramp = lift / Mathf.Tan(12f * Mathf.Deg2Rad), slope = ramp / Mathf.Cos(12f * Mathf.Deg2Rad), thick = .3f;
            var up = Quaternion.Euler(-12f, 0f, 0f);
            Box(station, new Vector3(0f, lift * .5f, -6f * leg - ramp * .5f) - up * Vector3.up * (thick * .5f), new Vector3(2.4f * leg, thick, slope), up, material, "Ramp up");
            var down = Quaternion.Euler(12f, 0f, 0f);
            float exitZ = course.Run + 6f * leg;
            Box(station, new Vector3(0f, lift * .5f, exitZ + ramp * .5f) - down * Vector3.up * (thick * .5f), new Vector3(2.4f * leg, thick, slope), down, material, "Ramp down");
        }

        // Three low boxes at 0.2 / 0.35 / 0.5 leg lengths (the task's step-over row), beside the showcase obstacles.
        private static void BoxRow(Transform station, Material material, float leg)
        {
            float[] heights = { .2f, .35f, .5f };
            for (int i = 0; i < 3; i++)
                Box(station, new Vector3(-3.6f - i * 3f, heights[i] * leg * .5f, 0f), new Vector3(2.2f, heights[i] * leg, .5f), Quaternion.identity, material, "Step-over box " + heights[i] + " L");
            // A walkway of floor tick marks leading to them.
            Box(station, new Vector3(-6.6f, .006f, -2.2f), new Vector3(9f, .012f, .06f), Quaternion.identity, material, "Row tick", false);
        }

        // The showcase wall course (WallCourse): along a wall, a narrow corridor, a hard stop. The corridor is widened
        // when the CharacterController would not fit through the showcase's shoulder-sized gap.
        private static void WallLane(Transform station, Material material, Rig rig)
        {
            var course = new WallCourse(rig.Body, 1f, rig.Radius, rig.Settings.GaitResponseSeconds);
            float corridor = Mathf.Max(course.CorridorWidth, 2f * rig.Radius + .3f);
            float extra = .5f * (corridor - course.CorridorWidth);
            for (int i = 0; i < course.WallCount; i++)
            {
                var bounds = course.Wall(i);
                Vector3 center = bounds.center;
                if (i == 1) center.x -= extra;
                else if (i == 2) center.x += extra;
                Vector3 size = bounds.size;
                size.y = Mathf.Max(size.y, 2.2f);
                center.y = size.y * .5f;
                if (i == 3) size.x = Mathf.Max(size.x, corridor + 2f);
                Box(station, center, size, Quaternion.identity, material, i == 0 ? "Along wall" : i == 3 ? "Hard stop wall" : "Corridor wall " + i);
            }
        }

        // Heights as the showcase's VaultWallHeight: knee, hip and chest above the sole-contact floor.
        public static float VaultWallHeight(Rig rig, int index)
        {
            var body = rig.Body;
            float floor = .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            if (index == 0)
            {
                float knee = .5f * (body.LeftLeg.MiddleReference.y + body.RightLeg.MiddleReference.y) - floor;
                return Mathf.Max(knee, (UHPAVaultQuery.MinimumLegFraction + rig.Settings.VaultClearanceFraction) * rig.Leg);
            }
            if (index == 1) return body.HipsReference.y - floor;
            float chest = rig.Binding[BoneRole.Chest] != null ? body.ChestReference.y
                : .5f * (body.LeftArm.UpperReference.y + body.RightArm.UpperReference.y);
            return chest - floor;
        }

        // Three walls in three parallel lanes (the showcase has them in one row, 6 L apart): each lane gives a 6 m run.
        private static void VaultWalls(Transform station, Material material, Rig rig)
        {
            float depth = .12f * rig.Height;
            for (int k = 0; k < 3; k++)
            {
                float height = VaultWallHeight(rig, k);
                Box(station, new Vector3((k - 1) * 4f, height * .5f, VaultFront + depth * .5f), new Vector3(3f, height, depth), Quaternion.identity, material,
                    k == 0 ? "Knee wall" : k == 1 ? "Hip wall" : "Chest wall");
            }
        }
        public const float VaultFront = 6f;

        // The showcase tower's three climbable heights (MantleTower.Rise 0..2) and the over-cap one (.9 H), each a
        // box standing on the floor so every mantle starts from the floor.
        private static void Ledges(Transform station, Material material, Rig rig)
        {
            var tower = new MantleTower(rig.Leg, rig.Height);
            for (int k = 0; k < MantleTower.Cubes; k++)
            {
                float height = tower.Rise(k);
                Box(station, new Vector3((k - 1.5f) * 3.4f, height * .5f, tower.Depth * .5f + 1f), new Vector3(tower.Width, height, tower.Depth), Quaternion.identity, material,
                    k < 3 ? "Ledge " + (k == 0 ? "low" : k == 1 ? "mid" : "high") : "Ledge too high");
            }
        }

        private static void CrawlBar(Transform station, Material material, Rig rig)
        {
            // The crawl capsule is half the standing height; the bar leaves a hand's width above it.
            float clearance = .5f * 1.7f + .12f, thickness = .3f, length = 4f, width = 3.4f;
            Box(station, new Vector3(0f, clearance + thickness * .5f, 3f + length * .5f), new Vector3(width, thickness, length), Quaternion.identity, material, "Crawl bar");
            for (int side = -1; side <= 1; side += 2)
                Box(station, new Vector3(side * (width * .5f + .2f), (clearance + thickness) * .5f, 3f + length * .5f), new Vector3(.4f, clearance + thickness, length), Quaternion.identity, material, "Crawl bar pier");
            // The torch on a small stand before the bar.
            Box(station, new Vector3(1.2f, .25f, 0f), new Vector3(.5f, .5f, .5f), Quaternion.identity, material, "Torch stand");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TorchPath);
            if (prefab != null)
            {
                var torch = (GameObject)PrefabUtility.InstantiatePrefab(prefab, station.gameObject.scene);
                torch.transform.SetParent(station, false);
                torch.transform.localPosition = new Vector3(1.2f, .62f, 0f);
                torch.transform.localRotation = Quaternion.identity;
            }
        }

        // ---- player, lights, labels -----------------------------------------------------------------------------

        private static void PlacePlayer(GameObject player)
        {
            var controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.SetPositionAndRotation(new Vector3(2f, .04f, 0f), Quaternion.Euler(0f, 90f, 0f));
            controller.enabled = true;
            // Empty hands: the torch the scene hangs on the player's hand socket is removed; one lies on its stand at the crawl bar.
            foreach (var item in player.GetComponentsInChildren<HeldItem>(true)) UnityEngine.Object.DestroyImmediate(item.gameObject);
            var hands = player.GetComponent<ItemHands>();
            var serialized = new SerializedObject(hands);
            serialized.FindProperty("startingItem").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        // The Readable renderer is tuned for a dark scene lit by warm local lights (the source room has four torches of
        // intensity 3.9, range 8); the lab uses stronger warm lamps (the course is much larger than the room), one every 8 m along the loop and a few over the open area.
        private static void Lights(Transform root)
        {
            var spots = new List<Vector2>();
            for (float x = 2f; x <= LoopWidth; x += 7f) { spots.Add(new Vector2(x, 0f)); spots.Add(new Vector2(x, LoopDepth)); }
            for (float z = 7f; z < LoopDepth; z += 7f) { spots.Add(new Vector2(0f, z)); spots.Add(new Vector2(LoopWidth, z)); }
            spots.Add(new Vector2(LoopWidth * .5f - 6f, LoopDepth * .5f - 6f)); spots.Add(new Vector2(LoopWidth * .5f + 6f, LoopDepth * .5f - 6f));
            spots.Add(new Vector2(LoopWidth * .5f - 6f, LoopDepth * .5f + 6f)); spots.Add(new Vector2(LoopWidth * .5f + 6f, LoopDepth * .5f + 6f));
            foreach (var spot in spots)
            {
                var lamp = new GameObject("Lab lamp").AddComponent<Light>();
                lamp.transform.SetParent(root, false);
                lamp.transform.position = new Vector3(spot.x, 3.2f, spot.y);
                lamp.type = LightType.Point;
                lamp.color = new Color(1f, .72f, .45f);
                lamp.intensity = 120f;
                lamp.range = 14f;
                lamp.shadows = LightShadows.None;
            }
        }

        private static void Label(Transform station, string text, Material material)
        {
            var post = Box(station, new Vector3(-2.4f, 1.1f, -2.5f), new Vector3(.08f, 2.2f, .08f), Quaternion.identity, material, "Sign post", false);
            var go = new GameObject("Label " + text.Split('\n')[0]);
            go.transform.SetParent(station, false);
            go.transform.localPosition = new Vector3(-2.4f, 2.7f, -2.5f);
            var label = go.AddComponent<TextMeshPro>();
            label.text = text;
            label.fontSize = 3f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = new Color(1f, .93f, .7f);
            label.rectTransform.sizeDelta = new Vector2(7f, 2f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            _ = post;
        }
    }
}
