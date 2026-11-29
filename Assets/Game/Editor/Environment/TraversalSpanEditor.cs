using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [CustomEditor(typeof(TraversalSpan))]
    public sealed class TraversalSpanEditor : Editor
    {
        private const string PlayerPath = "Assets/Game/Prefabs/Player.prefab";
        internal const string DefaultMaterialPath = "Assets/Game/Art/FranksFarmArchitecture/Damp_foundation_stone.mat";
        private const float ComfortableTread = .25f;
        private const float UnitScaleTolerance = .001f;
        private const string RebuildAction = "Rebuild stairs or ramp";
        private CharacterController referenceController;

        [MenuItem("Dark Fantasy/Environment/Create Stairs or Ramp")]
        private static void Create()
        {
            var root = new GameObject("Stairs or ramp");
            if (SceneView.lastActiveSceneView) root.transform.position = SceneView.lastActiveSceneView.pivot;
            Undo.RegisterCreatedObjectUndo(root, "Create stairs or ramp");
            var span = Undo.AddComponent<TraversalSpan>(root);
            var settings = new SerializedObject(span);
            settings.FindProperty("material").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(DefaultMaterialPath);
            settings.ApplyModifiedProperties();
            Selection.activeGameObject = root;
            Debug.Log("[DarkFantasy] Created a stairs or ramp authoring object with two landing points.", span);
        }

        private void OnEnable()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath);
            referenceController = prefab ? prefab.GetComponentInChildren<CharacterController>(true) : null;
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var span = (TraversalSpan)target;
            DrawPropertiesExcluding(serializedObject, "m_Script", "maximumRiser");
            if (serializedObject.FindProperty("shape").intValue == (int)TraversalSpanShape.Stairs)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("maximumRiser"));
            serializedObject.ApplyModifiedProperties();

            bool valid = CanBuild(span, out var layout, out var error);
            if (valid)
            {
                bool ramp = span.Shape == TraversalSpanShape.Ramp;
                EditorGUILayout.LabelField(ramp
                    ? $"Ramp · {layout.Angle:F1}° · {layout.Run:F2} m run"
                    : $"{layout.Steps} steps · {layout.Riser:F2} m riser · {layout.Tread:F2} m tread");
                ShowTraversalWarnings(layout, ramp);
                EditorGUILayout.HelpBox("Place each handle on the walking surface at the landing edge. Rebuild replaces the generated geometry as one Undo action.", MessageType.Info);
            }
            else
                EditorGUILayout.HelpBox(error, MessageType.Warning);

            using (new EditorGUI.DisabledScope(!valid))
                if (GUILayout.Button(RebuildAction) && !TryRebuild(span, out error))
                    Debug.LogWarning("[DarkFantasy] Stairs or ramp unchanged. " + error, span);
        }

        private void ShowTraversalWarnings(TraversalSpanLayout layout, bool ramp)
        {
            if (!ramp && layout.Tread < ComfortableTread)
                EditorGUILayout.HelpBox($"Treads are shallower than {ComfortableTread:F2} m. Test the flight with the player.", MessageType.Warning);
            if (!referenceController) return;
            if (ramp && layout.Angle > referenceController.slopeLimit)
                EditorGUILayout.HelpBox($"Slope exceeds the player prefab's {referenceController.slopeLimit:F0}° limit.", MessageType.Warning);
            if (!ramp && layout.Riser > referenceController.stepOffset)
                EditorGUILayout.HelpBox($"Risers exceed the player prefab's starting step offset ({referenceController.stepOffset:F2} m). Step height varies with the player's state.", MessageType.Warning);
            float diameter = referenceController.radius * 2f;
            if (layout.Width <= diameter)
                EditorGUILayout.HelpBox($"Width is at or below the player capsule's {diameter:F2} m diameter.", MessageType.Warning);
        }

        private void OnSceneGUI()
        {
            var span = (TraversalSpan)target;
            Vector3 first = span.FirstLanding;
            Vector3 second = span.SecondLanding;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorGUI.BeginChangeCheck();
                first = Handles.PositionHandle(first, Quaternion.identity);
                second = Handles.PositionHandle(second, Quaternion.identity);
                if (EditorGUI.EndChangeCheck())
                {
                    serializedObject.Update();
                    serializedObject.FindProperty("firstLanding").vector3Value = span.transform.InverseTransformPoint(first);
                    serializedObject.FindProperty("secondLanding").vector3Value = span.transform.InverseTransformPoint(second);
                    serializedObject.ApplyModifiedProperties();
                }
            }

            Handles.Label(first, "First landing");
            Handles.Label(second, "Second landing");
            if (!span.TryMeasure(out var layout, out _)) return;

            using (new Handles.DrawingScope(new Color(.2f, .85f, .95f)))
            {
                Vector3 side = Vector3.Cross(Vector3.up, layout.Direction) * (layout.Width * .5f);
                Handles.DrawLine(layout.LowerLanding - side, layout.LowerLanding + side);
                Handles.DrawLine(layout.UpperLanding - side, layout.UpperLanding + side);
                Handles.DrawLine(layout.LowerLanding - side, layout.UpperLanding - side);
                Handles.DrawLine(layout.LowerLanding + side, layout.UpperLanding + side);
                Vector3 midpoint = (layout.LowerLanding + layout.UpperLanding) * .5f;
                Handles.ArrowHandleCap(0, midpoint, Quaternion.LookRotation(layout.UpperLanding - layout.LowerLanding),
                    HandleUtility.GetHandleSize(midpoint) * .65f, EventType.Repaint);
            }
        }

        private static bool CanBuild(TraversalSpan span, out TraversalSpanLayout layout, out string error)
        {
            layout = default;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(span))
            {
                error = "Rebuild from a scene or Prefab Mode in Edit Mode.";
                return false;
            }

            if (!HasUnitBasis(span.transform))
            {
                error = "Use unit world scale without mirrored or sheared axes.";
                return false;
            }

            if (!float.IsFinite(span.Depth) || span.Depth < TraversalSpan.MinimumDepth)
            {
                error = $"Depth must be at least {TraversalSpan.MinimumDepth:F2} m.";
                return false;
            }

            var generated = span.Generated;
            if (generated && (generated.parent != span.transform ||
                PrefabUtility.GetCorrespondingObjectFromSource(generated.gameObject)))
            {
                error = "Rebuild in the source prefab or restore the generated group's parent.";
                return false;
            }

            return span.TryMeasure(out layout, out error);
        }

        private static bool HasUnitBasis(Transform transform)
        {
            Vector3 right = transform.TransformVector(Vector3.right);
            Vector3 up = transform.TransformVector(Vector3.up);
            Vector3 forward = transform.TransformVector(Vector3.forward);
            return Mathf.Abs(right.sqrMagnitude - 1f) < UnitScaleTolerance &&
                Mathf.Abs(up.sqrMagnitude - 1f) < UnitScaleTolerance &&
                Mathf.Abs(forward.sqrMagnitude - 1f) < UnitScaleTolerance &&
                Vector3.Dot(Vector3.Cross(right, up), forward) > 1f - UnitScaleTolerance;
        }

        public static bool TryRebuild(TraversalSpan span, out string error)
        {
            if (!CanBuild(span, out var layout, out error)) return false;

            // Author new geometry before replacing the previous build so invalid edits leave it usable.
            var root = new GameObject("Generated traversal span");
            bool registered = false;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(RebuildAction);
            try
            {
                SceneManager.MoveGameObjectToScene(root, span.gameObject.scene);
                root.transform.SetParent(span.transform, false);
                root.layer = span.gameObject.layer;
                if (span.Shape == TraversalSpanShape.Ramp)
                    CreateRamp(root.transform, layout, span.Depth, span.Material);
                else
                    CreateSteps(root.transform, layout, span.Depth, span.Material);

                Undo.RegisterCreatedObjectUndo(root, RebuildAction);
                registered = true;
                if (span.Generated) Undo.DestroyObjectImmediate(span.Generated.gameObject);
                var settings = new SerializedObject(span);
                settings.FindProperty("generated").objectReferenceValue = root.transform;
                settings.ApplyModifiedProperties();
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(span.gameObject.scene);
                Debug.Log($"[DarkFantasy] Traversal span rebuilt with {root.transform.childCount} collidable piece(s).", span);
                return true;
            }
            catch (Exception exception)
            {
                if (registered) Undo.RevertAllDownToGroup(group);
                if (root) DestroyImmediate(root);
                error = exception.Message;
                return false;
            }
        }

        private static void CreateSteps(Transform parent, TraversalSpanLayout layout, float depth, Material material)
        {
            Quaternion rotation = Quaternion.LookRotation(layout.Direction);
            for (int index = 0; index < layout.Steps; index++)
            {
                float level = layout.Riser * (index + 1);
                float height = depth + level;
                Vector3 center = layout.LowerLanding + layout.Direction * (layout.Tread * (index + .5f)) +
                    Vector3.up * (level - depth) * .5f;
                CreatePiece(parent, $"Step {index + 1}", center, rotation,
                    new Vector3(layout.Width, height, layout.Tread), material);
            }
        }

        private static void CreateRamp(Transform parent, TraversalSpanLayout layout, float depth, Material material)
        {
            var climb = layout.UpperLanding - layout.LowerLanding;
            var rotation = Quaternion.LookRotation(climb);
            // Offset along the normal so the upper face meets both landing handles exactly.
            var center = (layout.UpperLanding + layout.LowerLanding) * .5f - rotation * Vector3.up * (depth * .5f);
            CreatePiece(parent, "Ramp deck", center, rotation, new Vector3(layout.Width, depth, climb.magnitude), material);
        }

        private static void CreatePiece(Transform parent, string name, Vector3 center, Quaternion rotation, Vector3 scale,
            Material material)
        {
            var piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(piece, parent.gameObject.scene);
            piece.name = name;
            piece.layer = parent.gameObject.layer;
            var transform = piece.transform;
            transform.SetParent(parent, false);
            transform.SetPositionAndRotation(center, rotation);
            transform.localScale = scale;
            if (material) piece.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
