using System;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class WorkerDialogueLinePass
    {
        private const string ArtFolder = "Assets/Game/Art/WorkerDialogue";
        private const string ExampleClip = ArtFolder + "/Worker_Placeholder_Nod.anim";

        [MenuItem("Dark Fantasy/Dialogue/Install line staging and interaction outlines")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Requires stable Edit Mode");
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor" || scene.isDirty || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Requires clean saved FranksConveyor");

            var roots = scene.GetRootGameObjects();
            var npc = roots.SelectMany(root => root.GetComponentsInChildren<WorkerDialogueNpc>(true)).Single(item => item.name == "OldWorker_DIALOGUE_PLACEHOLDER");
            var player = roots.SelectMany(root => root.GetComponentsInChildren<WorkerDialogueInteractor>(true)).Single();
            if (!player.GetComponent<ConveyorPlayerInteraction>() || !player.ViewCamera || !npc.Display)
                throw new InvalidOperationException("Existing dialogue staging/player binding is missing.");
            var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/PigArtifact/TargetFeedback.mat");
            if (!material) throw new InvalidOperationException("Existing artifact target outline material is missing.");
            var placeholder = npc.transform.Find("PLACEHOLDER — replace with approved worker model");
            var example = placeholder && (!placeholder.TryGetComponent<Animator>(out var current) || !current.runtimeAnimatorController)
                ? LoadOrCreateExample() : null;
            Directory.CreateDirectory(WorkerDialogueIntegration.Output);
            string backup = Path.Combine(WorkerDialogueIntegration.Output, "before-line-staging-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".unity");
            File.Copy(scene.path, backup);

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Install dialogue line staging and aim outlines");
            try
            {
                var outline = player.GetComponent<ConveyorAimHighlight>();
                if (!outline)
                {
                    outline = Undo.AddComponent<ConveyorAimHighlight>(player.gameObject);
                    outline.Configure(material);
                    EditorUtility.SetDirty(outline);
                }

                var staging = npc.GetComponent<WorkerDialogueStaging>();
                if (!staging) staging = Undo.AddComponent<WorkerDialogueStaging>(npc.gameObject);
                if (!staging.HasAuthoredStages && example)
                {
                    var animator = placeholder.GetComponent<Animator>();
                    if (!animator) animator = Undo.AddComponent<Animator>(placeholder.gameObject);
                    Undo.RecordObject(staging, "Set editable example dialogue stages");
                    staging.ConfigureExample(animator, example);
                    EditorUtility.SetDirty(staging);
                }
                Undo.RecordObject(npc, "Bind line staging");
                npc.ConfigureLineStaging(staging);
                EditorUtility.SetDirty(npc);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save line staging.");
                Undo.CollapseUndoOperations(group);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        private static AnimationClip LoadOrCreateExample()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(ExampleClip);
            if (clip) return clip;
            if (!AssetDatabase.IsValidFolder(ArtFolder)) AssetDatabase.CreateFolder("Assets/Game/Art", "WorkerDialogue");
            clip = new AnimationClip { name = "Worker placeholder nod", frameRate = 30 };
            clip.SetCurve("", typeof(Transform), "localEulerAnglesRaw.z",
                new AnimationCurve(new Keyframe(0, 0), new Keyframe(.38f, -9), new Keyframe(.82f, 0)));
            AssetDatabase.CreateAsset(clip, ExampleClip);
            return clip;
        }
    }
}
