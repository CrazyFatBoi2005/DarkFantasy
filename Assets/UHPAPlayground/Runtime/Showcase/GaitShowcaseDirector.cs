using System;
using TMPro;
using UHPA.Anatomy;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using UHPA.Locomotion;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>Owns the independent actors and the small, camera-facing review surface.</summary>
    // Apply label projection after the showcase camera settles in LateUpdate.
    [DefaultExecutionOrder(100)]
    public sealed class GaitShowcaseDirector : MonoBehaviour
    {
        [SerializeField] private DamageRiskMatrix fixtures;
        [SerializeField] private UHPAGaitProfile gaitProfile;
        [SerializeField] private Font labelFont;
        [SerializeField, Tooltip("Terrain showcase (spec terrain §8): slopes and stairs instead of the flat gait stations.")]
        private bool terrain;
        [SerializeField, Tooltip("Terrain showcase: show one Watcher per station. Disable before Play to compare all three lanes.")]
        private bool watcherOnly = true;
        public bool WatcherOnly => watcherOnly;
        private UHPASurfaceQueryBatch surfaceBatch;
        private PhysicsSupportFrameResolver surfaceResolver;
        public bool Terrain => terrain;
        private TMP_FontAsset runtimeFont;
        private Label[] labels;
        [Header("World labels")]
        [SerializeField, Tooltip("Approximate text height in screen pixels before scale clamps.")]
        private float bodyLabelPixels = 18f;
        [SerializeField] private float stationLabelPixels = 24f;
        [SerializeField] private float minimumLabelScale = .015f;
        [SerializeField] private float maximumLabelScale = 3f;
        [SerializeField, Tooltip("Names are hidden inside this camera distance, in metres.")]
        private float bodyLabelHideDistance = 1.5f;
        [SerializeField, Tooltip("Titles are hidden inside this distance from the station centre.")]
        private float stationLabelHideDistance = 4f;
        [SerializeField] private float labelFadeRange = 1f;
        private struct Label
        {
            public TextMeshPro Text;
            public GaitShowcaseLoop Body;
            public Vector3 ProximityAnchor;
            public Color Color;
        }
        private Camera view;
        private bool initialized;
        public bool ManualStepping { get; set; }
        public GaitShowcaseLoop[] Bodies { get; private set; } = Array.Empty<GaitShowcaseLoop>();
        public float StationSpacing { get; private set; }
        public Vector3 OverviewCenter => transform.position;
        private static readonly string[] Titles =
        {
            "Ходьба по кругу", "Бег по кругу", "Старт – стоп", "Разворот на месте",
            "Вперёд – назад", "Боком", "Разгон", "Покой", "Ползание"
        };
        private static readonly string[] Names = { "Watcher", "зомби", "манекен" };
        private static readonly string[] TerrainTitles =
        {
            "Склон 10°", "Склон 20°", "Склон 30°", "Лестница низкая (подступёнок 0,25 ноги)", "Лестница высокая (0,4 ноги)",
            "Склон 20° поперёк", "Лестница низкая — спиной вперёд", "Лестница низкая — боком", "Склон 20° — боком",
            "Залезание на кубы", "Прыжки и спрыгивания: 0,5 / 1 / 1,5 ноги", "Перелёт через препятствия", "Стены: вдоль стены, коридор, упор в стену",
            "Препятствия: бордюр, бревно, обломки, высокое",
            "Неровная земля (камни)", "Щели и края", "Лестница с площадкой"
        };
        /// <summary>Terrain station 10 (index 9): mantle onto cube towers (terrain spec §6b).</summary>
        public const int MantleStation = 9;
        // Body yaw relative to the walking direction per terrain station (0 forward, 180 backward, 90 sideways),
        // kept for the whole route including the turns at the ends.
        /// <summary>Terrain station 11 (index 10): standing and running jumps (spec jump.md).</summary>
        public const int JumpStation = 10;
        public const int VaultStation = 11;
        public const int WallsStation = 12;
        public const int ObstacleStation = 13;
        public const int UnevenStation = 14;
        public const int GapsStation = 15;
        public const int LandingStairsStation = 16;
        public static int TerrainStationCount => TerrainTitles.Length;
        private static readonly float[] TerrainFacing = { 0, 0, 0, 0, 0, 0, 180, 90, 90, 0, 0, 0, 0, 0, 0, 0, 0 };
        // Terrain lanes: the main body twice (normal and slower walk) and the mannequin for comparison.
        private static readonly int[] TerrainModels = { 0, 2, 0 };
        private static readonly string[] TerrainNames = { "Watcher", "манекен", "Watcher · медленно" };
        private static readonly float[] TerrainSpeeds = { 1f, 1f, .6f };

        public void Configure(DamageRiskMatrix matrix, UHPAGaitProfile profile)
        {
            fixtures = matrix; gaitProfile = profile;
            StationSpacing = MeasureSpacing(matrix);
        }
        public void ConfigureFont(Font font) => labelFont = font;
        public void ConfigureTerrain(bool value) => terrain = value;
        public void ConfigureWatcherOnly(bool value) => watcherOnly = value;

        private static void Measure(DamageRiskMatrix matrix, out float height, out float reach)
        {
            height = 1; reach = .5f;
            if (matrix == null) return;
            for (int i = 0; i < matrix.Fixtures.Count; i++)
            {
                var f = matrix.Fixtures[i];
                if (f.Prefab == null || f.Profile == null) continue;
                if (!RigBinder.TryBind(f.Prefab.transform.Find("Visual"), f.Profile, out var rig, out _)) continue;
                height = Mathf.Max(height, rig.Height);
                reach = Mathf.Max(reach, HumanoidMeasurements.Capture(rig).MinimumLegReach);
            }
        }
        public static float MeasureSpacing(DamageRiskMatrix matrix)
        {
            Measure(matrix, out var h, out var l);
            float walk = Mathf.Sqrt(.2f * 9.81f * l);
            float lane = Mathf.Max(2 * h, 2.5f * walk);
            float extent = lane + Mathf.Max(6 * l, 5.5f * walk) + h;
            return Mathf.Max(8, extent * 2 + h);
        }

        // Recompute serialized configuration before camera Start, regardless of script start order.
        private void Awake() => StationSpacing = MeasureSpacing(fixtures);
        private void Start() => Initialize();
        public void Initialize()
        {
            var tuning = GetComponent<GaitShowcaseTuning>();
            if (tuning == null) tuning = gameObject.AddComponent<GaitShowcaseTuning>();
            tuning.Bind(this, gaitProfile);
            GaitShowcaseLoop.RouteSpeedScale = 1f;
            GaitShowcaseLoop.StandingTurnSeconds = 1.25f;
            GaitShowcaseLoop.CrawlTurnSeconds = 5f;
            if (initialized) return;
            initialized = true;
            if (terrain) { InitializeTerrain(); return; }
            if (fixtures == null || fixtures.Fixtures.Count != 3)
                throw new InvalidOperationException("Gait Showcase requires the three lab fixtures.");
            Measure(fixtures, out var h, out var l);
            StationSpacing = MeasureSpacing(fixtures);
            float lane = Mathf.Max(2 * h, 2.5f * Mathf.Sqrt(.2f * 9.81f * l));
            if (labelFont != null)
            {
                runtimeFont = TMP_FontAsset.CreateFontAsset(labelFont);
                runtimeFont.TryAddCharacters("0123456789 ·– (предмет справа)" + string.Join("", Titles) + string.Join("", Names), out _);
            }
            Bodies = new GaitShowcaseLoop[30];
            labels = new Label[39];
            int actorIndex = 0;
            for (int station = 0; station < Titles.Length; station++)
            {
                var center = OverviewCenter + new Vector3((station % 4 - 1.5f) * StationSpacing, 0, (station / 4 - .5f) * StationSpacing);
                if (station == 8) CreateCrawlFloor(center);
                labels[station] = CreateLabel((station + 1) + " · " + Titles[station], center + Vector3.up * (h * 2.5f), Color.white, null, center);
                for (int body = 0; body < (station == 8 ? 6 : 3); body++)
                {
                    int model = body % 3;
                    bool rightHandItem = body >= 3;
                    string bodyName = Names[model] + (rightHandItem ? " (предмет справа)" : "");
                    var fixture = fixtures.Fixtures[model];
                    var origin = center + Vector3.right * ((model - 1) * lane) + Vector3.up * .01f;
                    if (station == 8) origin.z += (rightHandItem ? 1 : -1) * lane;
                    // Parent at instantiation time so even additive tests own every spawned object.
                    var actor = fixture.Prefab != null ? Instantiate(fixture.Prefab, transform) : new GameObject("Missing lab fixture");
                    actor.transform.SetParent(transform, true);
                    actor.name = (station + 1) + " · " + bodyName;
                    actor.transform.SetPositionAndRotation(origin, Quaternion.identity);
                    var loop = actor.AddComponent<GaitShowcaseLoop>();
                    Bodies[actorIndex] = loop;
                    loop.Initialize(fixture, gaitProfile, station, body, Titles[station], bodyName, center, StationSpacing * .5f, origin, rightHandItem);
                    string caption = loop.IsBound ? bodyName : bodyName + "\n" + loop.Failure;
                    labels[Titles.Length + actorIndex++] = CreateLabel(caption, loop.LabelPosition, loop.IsBound ? new Color(.8f,.88f,1) : Color.red, loop, origin);
                }
            }
            for (int i = 0; i < Bodies.Length; i++)
                for (int j = 0; j < i; j++) Bodies[i].IgnoreCollisionWith(Bodies[j]);
            UnityEngine.Physics.SyncTransforms();
            view = GetComponentInChildren<Camera>();
        }
        /// <summary>Course of a terrain station in leg reaches (spec terrain §8; same courses as TerrainGaitTests).</summary>
        public static TerrainCourse TerrainStationCourse(int station, float leg)
        {
            switch (station)
            {
                case 0: return TerrainCourse.Slope(10, 4 * leg);
                case 1: return TerrainCourse.Slope(20, 4 * leg);
                case 2: return TerrainCourse.Slope(30, 4 * leg);
                case 3: return TerrainCourse.Stairs(.25f * leg, .45f * leg, 6);
                case 4: return TerrainCourse.Stairs(.4f * leg, .45f * leg, 6);
                // Each lane has its own side-slope block (2 leg reaches wide), centre raised so its low edge is the floor.
                case 5: return TerrainCourse.Cross(20, 4 * leg, leg * Mathf.Tan(20 * Mathf.Deg2Rad));
                case 6:
                case 7: return TerrainCourse.Stairs(.25f * leg, .45f * leg, 6);
                case 8: return TerrainCourse.Slope(20, 4 * leg);
                case UnevenStation: return TerrainCourse.Uneven(leg);
                case GapsStation: return TerrainCourse.Gaps(leg);
                case LandingStairsStation: return TerrainCourse.LandingStairs(leg);
                // Mantle station: flat floor; each lane builds its own cube tower (MantleTower). Jumps: flat floor.
                default: return TerrainCourse.Slope(0, 4 * leg);
            }
        }

        private void InitializeTerrain()
        {
            if (fixtures == null || fixtures.Fixtures.Count != 3)
                throw new InvalidOperationException("Terrain Showcase requires the three lab fixtures.");
            Measure(fixtures, out var h, out var l);
            StationSpacing = MeasureSpacing(fixtures);
            float lane = Mathf.Max(2 * h, 2.5f * Mathf.Sqrt(.2f * 9.81f * l));
            // Courses are sized by the main body's leg (Watcher, fixture 0): the stair rises are fractions of
            // that leg, and the spec's one-tread-per-step rule holds up to 0.45 of the stepping leg.
            var main = fixtures.Fixtures[0];
            if (main.Prefab != null && main.Profile != null
                && RigBinder.TryBind(main.Prefab.transform.Find("Visual"), main.Profile, out var mainRig, out _))
                l = HumanoidMeasurements.Capture(mainRig).MinimumLegReach;
            if (labelFont != null)
            {
                runtimeFont = TMP_FontAsset.CreateFontAsset(labelFont);
                runtimeFont.TryAddCharacters("0123456789 ·–(),°" + string.Join("", TerrainTitles) + string.Join("", TerrainNames), out _);
            }
            int stations = TerrainTitles.Length;
            int bodyCount = watcherOnly ? 1 : 3;
            Bodies = new GaitShowcaseLoop[stations * bodyCount];
            labels = new Label[stations + Bodies.Length];
            Material material = null;
            var floor = transform.Find("Flat showcase floor");
            if (floor != null && floor.TryGetComponent<Renderer>(out var floorRenderer)) material = floorRenderer.sharedMaterial;
            int actorIndex = 0;
            for (int station = 0; station < stations; station++)
            {
                // Stations 1-9 keep the saved scene's 3 x 3 grid and floor; the mantle station stands right of
                // it on its own floor.
                int grid = Mathf.Min(stations, MantleStation);
                // The jump station stands left of the grid on its own floor.
                var center = station == MantleStation
                    ? OverviewCenter + new Vector3(2.5f * StationSpacing, 0, 0)
                    : station == JumpStation ? OverviewCenter + new Vector3(-2.5f * StationSpacing, 0, 0)
                    : station == VaultStation ? OverviewCenter + new Vector3(0, 0, 2.5f * StationSpacing)
                    : station == WallsStation ? OverviewCenter + new Vector3(0, 0, -2.5f * StationSpacing)
                    : station == ObstacleStation ? OverviewCenter + new Vector3(0, 0, -5f * StationSpacing)
                    : station >= UnevenStation ? OverviewCenter + new Vector3((station - GapsStation) * StationSpacing, 0, 4f * StationSpacing)
                    : OverviewCenter + new Vector3((station % 3 - 1f) * StationSpacing, 0,
                        (station / 3 - .5f * ((grid + 2) / 3 - 1)) * StationSpacing);
                if (station == MantleStation) CreateCrawlFloor(center, "Mantle station floor");
                if (station == JumpStation) CreateCrawlFloor(center, "Jump station floor");
                if (station == VaultStation) CreateCrawlFloor(center, "Vault station floor");
                if (station == WallsStation) CreateCrawlFloor(center, "Wall station floor");
                if (station == ObstacleStation) CreateCrawlFloor(center, "Obstacle station floor");
                if (station == UnevenStation || station == LandingStairsStation) CreateCrawlFloor(center, "Station " + (station + 1) + " floor");
                var course = TerrainStationCourse(station, l);
                var start = station == WallsStation ? center + Vector3.back * (6f * l) : station == VaultStation || station == ObstacleStation ? center : center + Vector3.back * (course.Run * .5f);
                bool mantleStation = station == MantleStation;
                if (!course.IsCross && !course.IsUneven && !course.IsGaps && !mantleStation && course.Top > 0f) BuildCourse(course, start, 3 * lane + h, material, "Station " + (station + 1));
                labels[station] = CreateLabel((station + 1) + " · " + TerrainTitles[station],
                    center + Vector3.up * (course.Top + h * (mantleStation ? 3.3f : 2.5f)), Color.white, null, center);
                for (int body = 0; body < bodyCount; body++)
                {
                    int model = TerrainModels[body];
                    var fixture = fixtures.Fixtures[model];
                    var origin = start + Vector3.right * ((watcherOnly ? 0 : body - 1) * lane);
                    if (course.IsGaps) origin.y += 1.5f * l;
                    if (course.IsUneven) BuildUnevenLane(course, origin, material, "Station " + (station + 1) + " lane " + (body + 1));
                    if (course.IsGaps) BuildGapLane(course, origin, material, "Station " + (station + 1) + " lane " + (body + 1));
                    if (course.IsCross) BuildCrossLane(course, origin, l, material, "Station " + (station + 1) + " lane " + (body + 1));
                    var actor = fixture.Prefab != null ? Instantiate(fixture.Prefab, transform) : new GameObject("Missing lab fixture");
                    actor.transform.SetParent(transform, true);
                    actor.name = (station + 1) + " · " + TerrainNames[body];
                    actor.transform.SetPositionAndRotation(origin, Quaternion.identity);
                    var loop = actor.AddComponent<GaitShowcaseLoop>();
                    loop.ConfigureTerrain(course, TerrainSpeeds[body], TerrainFacing[station]);
                    if (mantleStation) loop.ConfigureMantle();
                    if (station == JumpStation) loop.ConfigureJumps();
                    if (station == VaultStation) loop.ConfigureVaults();
                    if (station == WallsStation) loop.ConfigureWalls();
                    if (station == ObstacleStation) loop.ConfigureObstacles();
                    Bodies[actorIndex] = loop;
                    loop.Initialize(fixture, gaitProfile, station, body, TerrainTitles[station], TerrainNames[body], center, StationSpacing * .5f, origin);
                    if (station == JumpStation && loop.IsBound)
                        loop.DropCourse.BuildGeometry(transform, origin, material, actor.name);
                    if (mantleStation && loop.IsBound) BuildTower(loop.Tower, origin, material, "Station " + (station + 1) + " lane " + (body + 1));
                    if (station == VaultStation && loop.IsBound) BuildVaultWalls(loop, material);
                    if (station == WallsStation && loop.IsBound) loop.Walls.BuildGeometry(transform, origin, material, actor.name);
                    if (station == ObstacleStation && loop.IsBound)
                        loop.Obstacles.BuildGeometry(transform, origin, material, actor.name);
                    string caption = loop.IsBound ? TerrainNames[body] : TerrainNames[body] + "\n" + loop.Failure;
                    labels[stations + actorIndex++] = CreateLabel(caption, loop.LabelPosition, loop.IsBound ? new Color(.8f, .88f, 1) : Color.red, loop, origin);
                }
            }
            UnityEngine.Physics.SyncTransforms();
            // Register static route geometry during setup, rather than allocate on its first footfall.
            surfaceResolver = new PhysicsSupportFrameResolver();
            foreach (var collider in GetComponentsInChildren<Collider>(true))
                if (collider.enabled) surfaceResolver.Resolve(collider);
            surfaceBatch = new UHPASurfaceQueryBatch(gameObject.scene.GetPhysicsScene(),
                Bodies.Length * (UHPATerrainProbes.MaximumProbes + UHPAWallProbes.MaximumProbes + UHPAMantleProbes.MaximumProbes + UHPAVaultProbes.MaximumProbes),
                resolver: surfaceResolver);
            view = GetComponentInChildren<Camera>();
        }

        // Static colliders that are both the visible terrain and what the feet probe. Slopes are one
        // rotated box; stairs are one box per step from the floor; a plateau follows the course.
        private void BuildCourse(in TerrainCourse course, Vector3 start, float width, Material material, string name)
        {
            var root = new GameObject(name + " course").transform;
            root.SetParent(transform, true);
            float plateau = StationSpacing * .5f - course.Run * .5f;
            float top = course.Top;
            if (course.HasLanding)
            {
                for (int k = 1; k <= 3; k++)
                {
                    float level = k * course.Rise;
                    Box(root, start + new Vector3(0, level * .5f, (k - .5f) * course.Tread),
                        new Vector3(width, level, course.Tread), Quaternion.identity, material, "First flight " + k);
                    level = 3f * course.Rise + k * course.SecondRise;
                    Box(root, start + new Vector3(0, level * .5f, course.SecondFlightStart + (k - .5f) * course.Tread),
                        new Vector3(width, level, course.Tread), Quaternion.identity, material, "Second flight " + k);
                }
                float landingHeight = 3f * course.Rise;
                Box(root, start + new Vector3(0, landingHeight * .5f, course.FirstFlightEnd + course.LandingLength * .5f),
                    new Vector3(width, landingHeight, course.LandingLength), Quaternion.identity, material, "Level landing");
            }
            else if (course.IsStairs)
            {
                for (int k = 1; k <= course.Steps; k++)
                    Box(root, start + new Vector3(0, k * course.Rise * .5f, (k - .5f) * course.Tread),
                        new Vector3(width, k * course.Rise, course.Tread), Quaternion.identity, material, "Step " + k);
            }
            else
            {
                float length = course.Run / Mathf.Cos(course.SlopeRadians), thickness = Mathf.Max(.2f, top);
                var rotation = Quaternion.Euler(-course.SlopeRadians * Mathf.Rad2Deg, 0, 0);
                // The box's top face passes through the course start (floor level) and its top end.
                var surfaceMid = start + new Vector3(0, top * .5f, course.Run * .5f);
                Box(root, surfaceMid - rotation * Vector3.up * (thickness * .5f), new Vector3(width, thickness, length), rotation, material, "Slope");
            }
            Box(root, start + new Vector3(0, top * .5f, course.Run + plateau * .5f), new Vector3(width, top, plateau), Quaternion.identity, material, "Plateau");
        }

        private void BuildUnevenLane(in TerrainCourse course, Vector3 origin, Material material, string name)
        {
            var root = new GameObject(name + " rocks").transform;
            root.SetParent(transform, true);
            for (int row = 0; row < TerrainCourse.StoneRows; row++)
                for (int column = 0; column < TerrainCourse.StoneColumns; column++)
                {
                    course.Stone(row, column, out var center, out var size, out var rotation);
                    Box(root, origin + center, size, rotation, material, "Stone " + row + "-" + column);
                }
            const int segments = 48;
            float spacing = (course.Run - course.BumpsStart) / segments;
            for (int k = 0; k < segments; k++)
            {
                float z0 = course.BumpsStart + k * spacing, z1 = z0 + spacing;
                float y0 = course.BumpHeight(z0), y1 = course.BumpHeight(z1);
                float angle = Mathf.Atan2(y1 - y0, spacing);
                var rotation = Quaternion.Euler(-angle * Mathf.Rad2Deg, 0, 0);
                float thickness = .1f * course.Leg;
                var surface = origin + new Vector3(0, .5f * (y0 + y1), .5f * (z0 + z1));
                Box(root, surface - rotation * Vector3.up * (thickness * .5f),
                    new Vector3(2.4f * course.Leg, thickness, spacing / Mathf.Cos(angle)), rotation, material, "Bump " + k);
            }
        }

        private void BuildGapLane(in TerrainCourse course, Vector3 origin, Material material, string name)
        {
            var root = new GameObject(name + " gaps").transform;
            root.SetParent(transform, true);
            float leg = course.Leg;
            // No backing floor: both openings expose genuinely absent support to the shared query batch.
            void Platform(float from, float to, float width, string title)
            {
                Box(root, origin + new Vector3(0, -.2f * leg, .5f * (from + to)),
                    new Vector3(width, .4f * leg, to - from), Quaternion.identity, material, title);
            }
            Platform(-6f * leg, course.SmallGapStart, 2.4f * leg, "Approach bank");
            Platform(course.SmallGapEnd, course.LedgeStart, 2.4f * leg, "Small gap far bank");
            Platform(course.LedgeStart, course.LedgeEnd, course.LedgeWidth, "Narrow ledge");
            Platform(course.LedgeEnd, course.WideGapStart, 2.4f * leg, "Stopping bank");
            Platform(course.WideGapEnd, course.Run + 6f * leg, 2.4f * leg, "Wide gap far bank");
        }

        // Mantle lane: one box per cube from the floor to its top (the cubes' heights are the lane body's own).
        private void BuildTower(in MantleTower tower, Vector3 laneOrigin, Material material, string name)
        {
            var root = new GameObject(name + " tower").transform;
            root.SetParent(transform, true);
            for (int k = 0; k < MantleTower.Cubes; k++)
            {
                float top = tower.Top(k);
                Box(root, laneOrigin + new Vector3(0, top * .5f, tower.Face(k) + tower.Depth * .5f),
                    new Vector3(tower.Width, top, tower.Depth), Quaternion.identity, material, "Cube " + (k + 1));
            }
        }

        private void BuildVaultWalls(GaitShowcaseLoop body, Material material)
        {
            var root = new GameObject("Station 12 lane " + (body.BodyIndex + 1) + " walls").transform;
            root.SetParent(transform, true);
            for (int k = 0; k < GaitShowcaseLoop.VaultWallCount; k++)
            {
                float height = body.VaultWallHeight(k);
                Box(root, body.LaneOrigin + new Vector3(0, height * .5f, body.VaultWallFront(k) + body.VaultWallDepth * .5f),
                    new Vector3(body.BodyHeight, height, body.VaultWallDepth), Quaternion.identity, material,
                    k == 0 ? "Knee wall" : k == 1 ? "Hip wall" : "Chest wall");
            }
        }

        // A side-slope block for one lane: 2 Watcher leg reaches wide, the lane centre at CrossBase. Routes run
        // 2.5 of the body's own leg before and after the course, and other bodies have longer legs, so the
        // block extends 5 Watcher legs past each end.
        private void BuildCrossLane(in TerrainCourse course, Vector3 laneOrigin, float leg, Material material, string name)
        {
            var root = new GameObject(name + " course").transform;
            root.SetParent(transform, true);
            float width = 2f * leg, length = course.Run + 10f * leg, thickness = Mathf.Max(.2f, course.CrossBase * 2f);
            var rotation = Quaternion.Euler(0, 0, course.CrossRadians * Mathf.Rad2Deg);
            var surfaceMid = laneOrigin + new Vector3(0, course.CrossBase, course.Run * .5f);
            Box(root, surfaceMid - rotation * Vector3.up * (thickness * .5f),
                new Vector3(width / Mathf.Cos(course.CrossRadians), thickness, length), rotation, material, "Side slope");
        }

        private static void Box(Transform parent, Vector3 position, Vector3 size, Quaternion rotation, Material material, string name)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = name;
            box.transform.SetParent(parent, true);
            box.transform.SetPositionAndRotation(position, rotation);
            box.transform.localScale = size;
            if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
        }

        // One batch for every body per frame (spec terrain principles): move all roots, queue all probes,
        // run the casts once, then step every gait with its results.
        private void TickTerrain(float dt)
        {
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].MoveTerrain(dt);
            UnityEngine.Physics.SyncTransforms();
            surfaceBatch.Clear();
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].CollectTerrain(surfaceBatch);
            surfaceBatch.Schedule();
            surfaceBatch.Complete();
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].FeedTerrain(surfaceBatch, dt);
        }

        // The saved Phase A scene has only two rows of floor; keep it usable without rewriting the asset.
        private void CreateCrawlFloor(Vector3 center, string name = "Crawl station floor")
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = name;
            floor.transform.SetParent(transform, true);
            floor.transform.position = center + Vector3.down * .25f;
            floor.transform.localScale = new Vector3(StationSpacing, .5f, StationSpacing);
            var existing = transform.Find("Flat showcase floor");
            if (existing != null && existing.TryGetComponent<Renderer>(out var renderer))
                floor.GetComponent<Renderer>().sharedMaterial = renderer.sharedMaterial;
        }

        private Label CreateLabel(string text, Vector3 position, Color color, GaitShowcaseLoop body, Vector3 proximityAnchor)
        {
            var label = new GameObject("Showcase label").AddComponent<TextMeshPro>();
            label.transform.SetParent(transform, true);
            label.transform.position = position;
            if (runtimeFont != null) label.font = runtimeFont;
            label.text = text; label.fontSize = 10;
            label.color = color; label.alignment = TextAlignmentOptions.Bottom;
            label.isOverlay = false;
            label.rectTransform.pivot = new Vector2(.5f, 0);
            label.rectTransform.sizeDelta = new Vector2(32, 2);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            // Hide until the first camera update, including when Initialize is called by tests.
            label.renderer.enabled = false;
            return new Label { Text = label, Body = body, ProximityAnchor = proximityAnchor, Color = color };
        }
        private void Update() { if (!ManualStepping) Tick(Time.deltaTime); }
        public void Tick(float dt)
        {
            if (!initialized) Initialize();
            if (dt <= 0) return;
            if (terrain) { TickTerrain(dt); return; }
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].Tick(dt);
        }
        private void LateUpdate()
        {
            if (view == null || labels == null) return;
            var cameraTransform = view.transform;
            var rotation = cameraTransform.rotation;
            var cameraPosition = cameraTransform.position;
            float worldHeight = view.orthographic ? 2 * view.orthographicSize
                : 2 * Mathf.Tan(view.fieldOfView * .5f * Mathf.Deg2Rad);
            float pixelFraction = worldHeight / Mathf.Max(1, view.pixelHeight);
            for (int i = 0; i < labels.Length; i++)
            {
                var label = labels[i];
                bool isBody = label.Body != null;
                var target = label.Text.transform;
                if (isBody) target.position = label.Body.LabelPosition;
                target.rotation = rotation;
                float depth = Vector3.Dot(target.position - cameraPosition, cameraTransform.forward);
                var anchor = isBody ? label.Body.LabelPosition : label.ProximityAnchor;
                float alpha = ResolveLabelAlpha(Vector3.Distance(cameraPosition, anchor),
                    isBody ? bodyLabelHideDistance : stationLabelHideDistance, labelFadeRange);
                label.Text.renderer.enabled = depth > view.nearClipPlane && alpha > 0;
                float scale = ResolveLabelScale(view.orthographic ? 1 : depth, pixelFraction,
                    isBody ? bodyLabelPixels : stationLabelPixels, minimumLabelScale, maximumLabelScale);
                target.localScale = Vector3.one * scale;
                var color = label.Color;
                color.a *= alpha;
                label.Text.color = color;
            }
        }
        public static float ResolveLabelScale(float depth, float worldHeightPerPixel, float pixels, float minimum, float maximum)
            => Mathf.Clamp(Mathf.Max(0, depth) * worldHeightPerPixel * pixels, minimum, maximum);

        public static float ResolveLabelAlpha(float distance, float hideDistance, float fadeRange)
            => Mathf.SmoothStep(0, 1, Mathf.Clamp01((distance - hideDistance) / Mathf.Max(.001f, fadeRange)));

        public void RestartLoops()
        {
            for (int i = 0; i < Bodies.Length; i++) Bodies[i].RestartLoop();
            for (int i = 0; i < Bodies.Length; i++)
                for (int j = 0; j < i; j++) Bodies[i].IgnoreCollisionWith(Bodies[j]);
            UnityEngine.Physics.SyncTransforms();
        }
        private void OnDestroy()
        {
            surfaceBatch?.Dispose();
            surfaceBatch = null;
            surfaceResolver?.Dispose();
            surfaceResolver = null;
            if (runtimeFont == null) return;
            if (runtimeFont.material != null) Destroy(runtimeFont.material);
            var atlases = runtimeFont.atlasTextures;
            for (int i = 0; i < atlases.Length; i++) if (atlases[i] != null) Destroy(atlases[i]);
            Destroy(runtimeFont);
        }
    }
}
