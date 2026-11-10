using System;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DarkFantasy.EditorTools
{
    public static class FrankSurfaceDialoguePass
    {
        public const string FrankName = "Frank | silhouette proxy";

        [MenuItem("Dark Fantasy/Dialogue/Connect surface Frank greeting")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Requires stable Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor" || scene.isDirty || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Requires clean saved FranksConveyor.");
            var roots = scene.GetRootGameObjects();
            var frank = roots.SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Single(t => t.name == FrankName);
            var level = roots.SelectMany(root => root.GetComponentsInChildren<ConveyorLevel>(true)).Single();
            var input = roots.SelectMany(root => root.GetComponentsInChildren<WorkerDialogueInteractor>(true)).Single();
            if (frank.GetComponent<WorkerDialogueNpc>())
            {
                Debug.Log("[DarkFantasy] Surface Frank dialogue already connected.");
                return;
            }
            if (!input.ViewCamera || !input.GetComponent<DarkFantasy.EventFocus.EventFocusPlayer>())
                throw new InvalidOperationException("Install existing worker dialogue and camera bindings first.");
            var head = frank.Find("Head");
            var coat = frank.Find("Coat");
            if (!head || !coat || !coat.TryGetComponent<MeshRenderer>(out var coatRenderer))
                throw new InvalidOperationException("The existing Frank proxy has no head or coat.");
            const string graphPath = "Assets/Game/Scripts/Dialogue/FrankSurfaceDialogue.json";
            var graph = AssetDatabase.LoadAssetAtPath<TextAsset>(graphPath);
            var font = AssetDatabase.LoadAssetAtPath<Font>("Assets/SourceFiles/Fonts/Inter-Variable.ttf") ??
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!graph || !font) throw new InvalidOperationException("The surface greeting or font failed import.");
            DialogueGraph.Parse(graph.text);

            Directory.CreateDirectory(WorkerDialogueIntegration.Output);
            File.Copy(scene.path, WorkerDialogueIntegration.Output + "/before-surface-frank-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".unity");
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Connect surface Frank greeting");
            try
            {
                var interaction = new GameObject("Frank greeting | daytime interaction");
                Undo.RegisterCreatedObjectUndo(interaction, "Create greeting interaction");
                interaction.transform.SetParent(frank, false);
                var hitbox = interaction.AddComponent<CapsuleCollider>();
                Vector3 center = frank.InverseTransformPoint(coatRenderer.bounds.center);
                hitbox.center = center;
                hitbox.height = 1.6f;
                hitbox.radius = .4f;
                var hintObject = new GameObject("F — поговорить с Фрэнком");
                hintObject.transform.SetParent(interaction.transform, false);
                hintObject.transform.localPosition = frank.InverseTransformPoint(head.position) + Vector3.up * .45f;
                var hint = hintObject.AddComponent<TextMesh>();
                hint.text = "F — поговорить с Фрэнком";
                hint.font = font;
                hintObject.GetComponent<MeshRenderer>().sharedMaterial = font.material;
                hint.anchor = TextAnchor.MiddleCenter;
                hint.characterSize = .038f;
                hint.fontSize = 42;

                var panel = new GameObject("Frank dialogue world panel", typeof(Canvas));
                Undo.RegisterCreatedObjectUndo(panel, "Create greeting canvas");
                panel.transform.SetParent(frank, false);
                panel.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
                var label = new GameObject("Dialogue caption", typeof(RectTransform), typeof(Text));
                label.transform.SetParent(panel.transform, false);
                var text = label.GetComponent<Text>();
                text.font = font;
                var display = Undo.AddComponent<WorkerDialogueView>(frank.gameObject);
                display.Configure(text, panel);
                display.ConfigureFont(font);
                var npc = Undo.AddComponent<WorkerDialogueNpc>(frank.gameObject);
                npc.Configure(graph, display);
                npc.ConfigureStaging(head, 48);

                // Frank previously had no collision during the chase. The night transition retires the greeting hull.
                var settings = new SerializedObject(level);
                settings.FindProperty("surfaceGreeting").objectReferenceValue = interaction;
                settings.ApplyModifiedProperties();
                EditorUtility.SetDirty(npc);
                EditorUtility.SetDirty(display);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the surface greeting.");
                Undo.CollapseUndoOperations(group);
                Debug.Log($"[DarkFantasy] Frank greeting connected at {frank.position:F2}. Aim at his coat and press F before the night shift.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }
    }
}
