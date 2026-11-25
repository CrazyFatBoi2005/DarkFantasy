using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    internal sealed class RouteClearanceWindow : EditorWindow
    {
        private const int ManualPointLimit = 128;
        private const int IssueListLimit = 12;
        private const float MarkerHeight = .07f;
        private static readonly Color ClearColor = new Color(.20f, .92f, .48f);
        private static readonly Color BodyColor = new Color(1, .25f, .30f);
        private static readonly Color CargoColor = new Color(.99f, .35f, .85f);
        private static readonly Color SteepColor = new Color(1, .72f, .19f);
        private static readonly Color GroundColor = new Color(.30f, .70f, 1f);

        [SerializeField] private bool useWaypoint = true;
        [SerializeField] private WaypointPath path;
        [SerializeField] private bool usePathGround = true;
        [SerializeField] private List<Vector3> manualPoints = new List<Vector3>();
        [SerializeField] private List<Collider> manualGround = new List<Collider>();
        [SerializeField] private RouteClearanceSettings settings = new RouteClearanceSettings();
        [SerializeField] private bool drawManual;
        [SerializeField] private int activePoint;
        private Scene checkedScene;
        private List<RouteClearanceSample[]> result;
        private string error;
        private Vector2 scroll;

        [MenuItem("Dark Fantasy/Environment/Check Route Clearance")]
        private static void Open() => ShowFor(Selection.activeGameObject
            ? Selection.activeGameObject.GetComponent<WaypointPath>() : null);

        [MenuItem("CONTEXT/WaypointPath/Check Route Clearance")]
        private static void OpenForPath(MenuCommand command) => ShowFor(command.context as WaypointPath);

        private static void ShowFor(WaypointPath waypoint)
        {
            var window = GetWindow<RouteClearanceWindow>("Route Clearance");
            if (waypoint)
            {
                window.path = waypoint;
                window.useWaypoint = true;
                window.Invalidate();
            }
            window.Show();
        }

        private void OnEnable() => SceneView.duringSceneGui += DrawScene;
        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawScene;
            SceneView.RepaintAll();
        }

        private void OnGUI()
        {
            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            EditorGUILayout.HelpBox(
                "Checks standing body and cargo clearance at sampled points. Rerun after scene edits. Gameplay, jumps, moving objects and team movement need a playtest.",
                MessageType.Info);

            using var fields = new SerializedObject(this);
            fields.Update();
            var fromPath = fields.FindProperty(nameof(useWaypoint));
            fromPath.boolValue = EditorGUILayout.Popup("Source", fromPath.boolValue ? 0 : 1,
                new[] { "Waypoint Path", "Manual points" }) == 0;
            if (fromPath.boolValue)
            {
                EditorGUILayout.PropertyField(fields.FindProperty(nameof(path)));
                EditorGUILayout.PropertyField(fields.FindProperty(nameof(usePathGround)), new GUIContent("Use Waypoint Path ground"));
            }
            else
            {
                EditorGUILayout.PropertyField(fields.FindProperty(nameof(drawManual)), new GUIContent("Draw with Shift-click"));
                EditorGUILayout.PropertyField(fields.FindProperty(nameof(manualPoints)), true);
                EditorGUILayout.PropertyField(fields.FindProperty(nameof(manualGround)), new GUIContent("Ground colliders (optional)"), true);
            }
            EditorGUILayout.PropertyField(fields.FindProperty(nameof(settings)), new GUIContent("Body, cargo and filters"), true);
            if (fields.ApplyModifiedProperties()) Invalidate();

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!useWaypoint && manualPoints.Count > 0 && GUILayout.Button("Clear manual points"))
                {
                    manualPoints.Clear();
                    Invalidate();
                }
                if (GUILayout.Button("Check route")) CheckRoute();
            }
            if (error != null) EditorGUILayout.HelpBox(error, MessageType.Warning);
            if (result != null) DrawResults();
        }

        private void CheckRoute()
        {
            Invalidate();
            if (useWaypoint && (!path || !path.gameObject.scene.IsValid() || !path.gameObject.scene.isLoaded))
            {
                error = "Choose a Waypoint Path in a loaded scene.";
                return;
            }

            var scene = useWaypoint ? path.gameObject.scene : SceneManager.GetActiveScene();
            IEnumerable<IReadOnlyList<Vector3>> routes = new[] { manualPoints };
            IEnumerable<Collider> ground = ManualGround();
            if (useWaypoint)
            {
                if (!WaypointPathEditor.TrySampleRoutes(path, out var curves, out _, out error)) return;
                routes = curves;
                ground = null;
                if (usePathGround)
                {
                    var colliders = path.GroundColliders.Where(collider => WaypointPathEditor.IsAllowedGround(path, collider)).ToArray();
                    if (colliders.Length == 0)
                    {
                        error = "The path has no active ground colliders. Assign them on the path or turn off Use Waypoint Path ground.";
                        return;
                    }
                    ground = colliders;
                }
            }

            var probe = new RouteClearanceProbe(scene, settings, ground);
            if (!probe.TryCheck(routes, out result, out error))
            {
                result = null;
                return;
            }
            checkedScene = scene;
            SceneView.RepaintAll();
        }

        private void DrawResults()
        {
            var samples = result.SelectMany(curve => curve).ToArray();
            EditorGUILayout.LabelField($"{samples.Length} samples across {result.Count} route sections", EditorStyles.boldLabel);
            DrawLegend("Clear", samples.Count(sample => sample.Issues == RouteClearanceIssue.None), ClearColor);
            DrawLegend("Body blocked", Count(samples, RouteClearanceIssue.BodyBlocked), BodyColor);
            if (settings.CheckCargo) DrawLegend("Cargo blocked", Count(samples, RouteClearanceIssue.CargoBlocked), CargoColor);
            DrawLegend("Steep", Count(samples, RouteClearanceIssue.Steep), SteepColor);
            DrawLegend("No ground", Count(samples, RouteClearanceIssue.MissingGround), GroundColor);

            int shown = 0;
            foreach (var curve in result)
                for (int i = 0; i < curve.Length && shown < IssueListLimit; i++)
                {
                    var sample = curve[i];
                    if (sample.Issues == RouteClearanceIssue.None ||
                        i > 0 && SameIssue(curve[i - 1], sample)) continue;

                    shown++;
                    var collider = sample.BodyObstacle ? sample.BodyObstacle : sample.CargoObstacle;
                    string caption = collider ? $"{sample.Issues} at {collider.name}" : sample.Issues.ToString();
                    using var row = new EditorGUILayout.HorizontalScope();
                    EditorGUILayout.LabelField(caption);
                    if (GUILayout.Button("Focus", GUILayout.Width(54)))
                        SceneView.lastActiveSceneView?.Frame(new Bounds(sample.Position, Vector3.one * 3), false);
                }
        }

        private static int Count(RouteClearanceSample[] samples, RouteClearanceIssue issue) =>
            samples.Count(sample => (sample.Issues & issue) != 0);

        private static bool SameIssue(RouteClearanceSample a, RouteClearanceSample b) =>
            a.Issues == b.Issues && a.BodyObstacle == b.BodyObstacle && a.CargoObstacle == b.CargoObstacle;

        private static void DrawLegend(string label, int count, Color color)
        {
            using var row = new EditorGUILayout.HorizontalScope();
            Rect swatch = GUILayoutUtility.GetRect(12, 12, GUILayout.ExpandWidth(false));
            swatch.y += 3;
            EditorGUI.DrawRect(swatch, color);
            EditorGUILayout.LabelField($"{label}  {count}");
        }

        private void DrawScene(SceneView view)
        {
            if (!useWaypoint && !EditorApplication.isPlayingOrWillChangePlaymode)
                DrawManualPoints();

            if (result == null || !checkedScene.isLoaded || Event.current.type != EventType.Repaint) return;
            foreach (var curve in result)
                for (int i = 0; i < curve.Length; i++)
                {
                    var sample = curve[i];
                    var position = sample.Position + Vector3.up * MarkerHeight;
                    using var drawing = new Handles.DrawingScope(ColorFor(sample.Issues));
                    if (i > 0) Handles.DrawLine(curve[i - 1].Position + Vector3.up * MarkerHeight, position, 3f);
                    if (sample.Issues != RouteClearanceIssue.None && (i == 0 || !SameIssue(curve[i - 1], sample)))
                        Handles.SphereHandleCap(0, position, Quaternion.identity,
                            HandleUtility.GetHandleSize(position) * .055f, EventType.Repaint);
                }
        }

        private void DrawManualPoints()
        {
            var current = Event.current;
            var scene = SceneManager.GetActiveScene();
            if (drawManual && current.shift && !current.alt && scene.isLoaded)
            {
                if (current.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
                if (current.type == EventType.MouseDown && current.button == 0 && manualPoints.Count < ManualPointLimit)
                {
                    var probe = new RouteClearanceProbe(scene, settings, ManualGround());
                    try
                    {
                        var ray = HandleUtility.GUIPointToWorldRay(current.mousePosition);
                        if (probe.TryPickGround(ray, out var hit))
                        {
                            manualPoints.Add(hit.point);
                            activePoint = manualPoints.Count - 1;
                            Invalidate();
                            Repaint();
                        }
                    }
                    catch (System.InvalidOperationException failure)
                    {
                        error = failure.Message;
                        Repaint();
                    }
                    current.Use();
                }
            }

            if (manualPoints.Count == 0) return;
            activePoint = Mathf.Clamp(activePoint, 0, manualPoints.Count - 1);
            if (result == null && manualPoints.Count > 1)
                using (new Handles.DrawingScope(Color.white))
                    Handles.DrawAAPolyLine(2f, manualPoints.ToArray());

            for (int i = 0; i < manualPoints.Count; i++)
            {
                var point = manualPoints[i];
                if (i == activePoint) continue;
                float size = HandleUtility.GetHandleSize(point) * .06f;
                if (Handles.Button(point, Quaternion.identity, size, size, Handles.DotHandleCap))
                    activePoint = i;
            }

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(manualPoints[activePoint], Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                manualPoints[activePoint] = moved;
                Invalidate();
                Repaint();
            }
        }

        private IEnumerable<Collider> ManualGround() =>
            manualGround.Any(collider => collider) ? manualGround.Where(collider => collider) : null;

        private void Invalidate()
        {
            result = null;
            error = null;
            SceneView.RepaintAll();
        }

        private static Color ColorFor(RouteClearanceIssue issue)
        {
            if ((issue & RouteClearanceIssue.BodyBlocked) != 0) return BodyColor;
            if ((issue & RouteClearanceIssue.CargoBlocked) != 0) return CargoColor;
            if ((issue & RouteClearanceIssue.MissingGround) != 0) return GroundColor;
            if ((issue & RouteClearanceIssue.Steep) != 0) return SteepColor;
            return ClearColor;
        }
    }
}
