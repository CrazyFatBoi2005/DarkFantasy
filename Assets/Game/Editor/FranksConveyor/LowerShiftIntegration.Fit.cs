using System;
using System.Collections.Generic;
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
        private const float FreightAnimalScale = 1.5f;
        private static readonly Dictionary<Hash128, Vector2> CargoEnvelopes = new();

        public static void FitCargoToLowerDeck(Scene scene)
        {
            if (scene.path != FarmScene || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Fit cargo in the authored lower dock, in Edit Mode.");

            var data = new SerializedObject(ComponentInScene<ConveyorSorting>(scene));
            var roster = data.FindProperty("animals");
            if (roster.arraySize != 8) throw new InvalidOperationException("Expected the eight lower cargo placements.");
            var preview = EditorSceneManager.NewPreviewScene();
            try
            {
                // The final living sheep shares the yard creature's carry rig and retains its shipping scale.
                for (int i = 0; i < roster.arraySize - 1; i++)
                {
                    var cargo = (GameObject)roster.GetArrayElementAtIndex(i).FindPropertyRelative("visual").objectReferenceValue;
                    if (!cargo || !cargo.TryGetComponent<ConveyorCreaturePresentation>(out var motion)) continue;
                    var prefab = PrefabUtility.GetCorrespondingObjectFromSource(cargo);
                    if (!prefab) throw new InvalidOperationException("Cargo " + cargo.name + " lost its source prefab.");
                    var envelope = MeasureCargo(prefab, preview) * FreightAnimalScale;
                    const float skinClearance = .025f;
                    float near = ConveyorCreaturePresentation.InspectionBarsDepth - envelope.x - skinClearance;
                    float far = envelope.y + skinClearance - ConveyorCreaturePresentation.BlindWallDepth;
                    if (far >= near)
                        throw new InvalidOperationException($"{cargo.name} exceeds the freight cell. Pose envelope front {envelope.x:F2}, rear {envelope.y:F2}.");
                    cargo.transform.localScale = prefab.transform.localScale * FreightAnimalScale;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(cargo.transform);
                    var fit = new SerializedObject(motion);
                    fit.FindProperty("cageTravel").vector2Value = new Vector2(far, near);
                    fit.FindProperty("strideScale").floatValue = FreightAnimalScale;
                    fit.ApplyModifiedPropertiesWithoutUndo();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(motion);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(preview); }

            // The two birds and two dogs have separate turning lanes. Maintain the existing release and gate references.
            var thresholds = data.FindProperty("penThresholds");
            foreach (int pen in new[] { 1, 3 })
            {
                var doorway = (Transform)thresholds.GetArrayElementAtIndex(pen).objectReferenceValue;
                foreach (bool second in new[] { false, true })
                {
                    var slots = data.FindProperty(second ? "secondPenSlots" : "releasePoints");
                    var landing = (Transform)slots.GetArrayElementAtIndex(pen).objectReferenceValue;
                    var p = doorway.InverseTransformPoint(landing.position);
                    p.x = second ? -1.23f : 1.23f;
                    landing.position = doorway.TransformPoint(p);
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static Vector2 MeasureCargo(GameObject prefab, Scene preview)
        {
            var hash = AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(prefab));
            if (CargoEnvelopes.TryGetValue(hash, out var found)) return found;
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, preview);
            var mesh = new Mesh();
            try
            {
                instance.SetActive(true);
                var animator = instance.GetComponentInChildren<Animator>(true);
                var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                var vertices = new List<Vector3>();
                var limits = Vector2.zero;
                // Both bind-pose length and folded wings are misleading for the feelers or a dog lunging.
                // Sample the original skinned art (including night-only replacements), not the much smaller body hitbox.
                foreach (var clip in animator.runtimeAnimatorController.animationClips)
                {
                    for (int frame = 0; frame <= 8; frame++)
                    {
                        clip.SampleAnimation(animator.gameObject, clip.length * frame / 8f);
                        foreach (var skin in skins)
                        {
                            skin.BakeMesh(mesh, false);
                            mesh.GetVertices(vertices);
                            var toCargo = instance.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                            foreach (var vertex in vertices)
                            {
                                var v = toCargo.MultiplyPoint3x4(vertex);
                                limits.x = Mathf.Max(limits.x, ProjectedExtent(v.z, v.x));
                                limits.y = Mathf.Max(limits.y, ProjectedExtent(-v.z, v.x));
                            }
                        }
                    }
                }
                if (limits.x < .01f || limits.y < .01f)
                    throw new InvalidOperationException("Empty animated freight footprint on " + prefab.name);
                CargoEnvelopes[hash] = limits;
                return limits;
            }
            finally { Object.DestroyImmediate(mesh); Object.DestroyImmediate(instance); }
        }

        // Most protruding point as the animal looks up to 15 degrees either side of the viewing face.
        private static float ProjectedExtent(float forward, float lateral)
        {
            float side = Mathf.Abs(lateral);
            return forward > 0 && side < forward * .2679492f
                ? Mathf.Sqrt(side * side + forward * forward)
                : forward * .9659258f + side * .2588190f;
        }
    }
}
