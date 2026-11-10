using System;
using System.Linq;
using DarkFantasy.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class PresentationLanternCarryPass
    {
        const string OriginalPath = "Assets/Game/Art/LightSources/GripProfiles/RingLantern_Fitting_Grip.asset";
        const string CandidateName = "FranksFarm_RingLantern_Carry";
        const string CandidatePath = "Assets/Game/Art/LightSources/GripProfiles/" + CandidateName + ".asset";
        static readonly Vector3 StandardAnchor = new Vector3(.79f, .50f, .30f);
        static readonly Vector3 CandidateAnchor = new Vector3(.80f, .47f, .48f);

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview Higher Starting Lantern Framing")]
        public static void ApplySecondCandidate()
        {
            const string secondName = CandidateName + "_R2";
            const string secondPath = "Assets/Game/Art/LightSources/GripProfiles/" + secondName + ".asset";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
                throw new InvalidOperationException("Open FranksConveyor in Edit mode first.");

            var player = scene.GetRootGameObjects().Single(g => g.name == "Player");
            var hands = player.GetComponent<ItemHands>();
            if (!hands)
                throw new InvalidOperationException("Expected ItemHands on the farm player.");
            var item = new SerializedObject(hands).FindProperty("startingItem").objectReferenceValue as HeldItem;
            if (!item || item.name != "Starting ring lantern" || !item.transform.IsChildOf(player.transform) ||
                item.HandCount != 1 || !item.GripProfile || !item.GripProfile.DisplayAnchorEnabled)
                throw new InvalidOperationException("Expected the installed one-handed starting ring lantern.");

            var first = item.GripProfile;
            var path = AssetDatabase.GetAssetPath(first);
            if (path == secondPath) return;
            var baseAnchor = player.TryGetComponent<ItemCarryPose>(out var carry)
                ? carry.BaseDisplayViewport : StandardAnchor;
            if (path != CandidatePath || (first.DisplayTrim - (CandidateAnchor - baseAnchor)).sqrMagnitude > 1e-8f)
                throw new InvalidOperationException("First farm candidate or its exact trim is not installed.");

            var anchor = new Vector3(.80f, .65f, .57f);
            var draft = UnityEngine.Object.Instantiate(first);
            draft.name = secondName;
            draft.SetDisplayTrim(anchor - baseAnchor);
            var second = AssetDatabase.LoadAssetAtPath<GripPoseProfile>(secondPath);
            if (second)
            {
                var equivalent = EditorJsonUtility.ToJson(second) == EditorJsonUtility.ToJson(draft);
                UnityEngine.Object.DestroyImmediate(draft);
                if (!equivalent)
                    throw new InvalidOperationException("Existing second candidate has custom changes; preserving it.");
            }
            else
            {
                if (AssetDatabase.LoadMainAssetAtPath(secondPath))
                {
                    UnityEngine.Object.DestroyImmediate(draft);
                    throw new InvalidOperationException("A different asset occupies the second candidate path.");
                }
                AssetDatabase.CreateAsset(draft, secondPath);
                second = draft;
            }
            Undo.RecordObject(item, "Preview higher farm lantern framing");
            item.SetGripProfile(second);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[DarkFantasy] Starting ring lantern second candidate: {anchor:F2}. Preview before saving.");
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview Starting Lantern Framing")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
                EditorApplication.isUpdating)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit mode first.");

            var player = scene.GetRootGameObjects().Single(g => g.name == "Player");
            if (!player.TryGetComponent<ItemHands>(out var hands))
                throw new InvalidOperationException("Expected ItemHands on the farm player.");
            var item = new SerializedObject(hands).FindProperty("startingItem").objectReferenceValue as HeldItem;
            if (!item || item.name != "Starting ring lantern" || !item.transform.IsChildOf(player.transform) ||
                item.HandCount != 1 || !item.GripProfile || !item.GripProfile.DisplayAnchorEnabled)
                throw new InvalidOperationException("Expected the installed one-handed starting ring lantern.");
            var original = item.GripProfile;
            var profilePath = AssetDatabase.GetAssetPath(original);
            if (profilePath == CandidatePath)
                return;
            if (profilePath != OriginalPath)
                throw new InvalidOperationException("Starting lantern already uses a different grip profile.");

            // The default pose component is added by ItemHands if the scene does not serialize it.
            var baseAnchor = player.TryGetComponent<ItemCarryPose>(out var carry)
                ? carry.BaseDisplayViewport : StandardAnchor;
            var draft = UnityEngine.Object.Instantiate(original);
            draft.name = CandidateName;
            draft.SetDisplayTrim(CandidateAnchor - baseAnchor);
            var candidate = AssetDatabase.LoadAssetAtPath<GripPoseProfile>(CandidatePath);
            if (candidate)
            {
                var equivalent = EditorJsonUtility.ToJson(candidate) == EditorJsonUtility.ToJson(draft);
                UnityEngine.Object.DestroyImmediate(draft);
                if (!equivalent)
                    throw new InvalidOperationException("Existing scene-specific profile has custom changes; preserving it.");
            }
            else
            {
                if (AssetDatabase.LoadMainAssetAtPath(CandidatePath))
                {
                    UnityEngine.Object.DestroyImmediate(draft);
                    throw new InvalidOperationException("A different asset occupies the candidate profile path.");
                }
                AssetDatabase.CreateAsset(draft, CandidatePath);
                candidate = draft;
            }

            Undo.RecordObject(item, "Preview farm starting lantern framing");
            item.SetGripProfile(candidate);
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[DarkFantasy] Starting ring lantern display anchor {baseAnchor + original.DisplayTrim:F2} → {CandidateAnchor:F2}; " +
                      "scene instance only, actual grip and model size preserved. Preview before saving.");
        }
    }
}
