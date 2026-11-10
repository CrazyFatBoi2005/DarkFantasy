using System.IO;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace DarkFantasy.EditorTools
{
    // Explicit scene installation only; this utility never runs without an installation request.
    public static class WorkerDialogueInstaller
    {
        private const string RootName = "OldWorker_DIALOGUE_PLACEHOLDER";
        private const string DataPath = "Assets/Game/Scripts/Dialogue/OldWorkerDialogue.json";
        [MenuItem("Dark Fantasy/Dialogue/Install worker placeholder at selected marker")]
        public static void InstallSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Install in Edit Mode only");
            var marker = Selection.activeTransform;
            if (marker == null) throw new System.InvalidOperationException("Select a placement marker first");
            Install(marker.position, marker.rotation);
        }
        public static GameObject Install(Vector3 position, Quaternion rotation)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) throw new System.InvalidOperationException("Wait for stable Edit Mode before installation");
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor") throw new System.InvalidOperationException("Active scene must be FranksConveyor");
            const string source = "docs/game-design/Конвеер Фрэнка/old-worker-dialogue.json";
            DialogueGraph.Parse(File.ReadAllText(source));
            var level = Object.FindFirstObjectByType<ConveyorLevel>();
            var player = Object.FindFirstObjectByType<ConveyorPlayerInteraction>();
            if (level == null || player == null || level.gameObject.scene != scene || player.gameObject.scene != scene || player.GetComponentInChildren<Camera>() == null) throw new System.InvalidOperationException("Active farm level/player/camera not found");
            var root = GameObject.Find(RootName);
            if (root != null) throw new System.InvalidOperationException("Worker already exists. Inspect its graph, view and player interactor; installer will not overwrite it.");
            File.Copy(source, DataPath, true); AssetDatabase.ImportAsset(DataPath);
            var data = AssetDatabase.LoadAssetAtPath<TextAsset>(DataPath);
            if (data == null) throw new System.InvalidOperationException("Dialogue data import failed");
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install worker dialogue");
            try
            {
            root = new GameObject(RootName); Undo.RegisterCreatedObjectUndo(root, "Install worker dialogue"); root.transform.SetPositionAndRotation(position, rotation);
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule); body.name = "PLACEHOLDER — replace with approved worker model"; body.transform.SetParent(root.transform, false); body.transform.localPosition = Vector3.up * .8f; body.transform.localScale = new Vector3(.5f,.8f,.5f);
            var neutral = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Prop_Rocks.mat");
            if (neutral != null) body.GetComponent<Renderer>().sharedMaterial = neutral;
            var npc = root.AddComponent<WorkerDialogueNpc>(); var display = root.AddComponent<WorkerDialogueView>();
            var canvasGo = new GameObject("Dialogue prototype world panel", typeof(Canvas)); canvasGo.transform.SetParent(root.transform, false);
            var canvas = canvasGo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
            var rect = canvasGo.GetComponent<RectTransform>(); rect.sizeDelta = new Vector2(640,640); rect.localPosition = new Vector3(0,2,-.25f); rect.localScale = Vector3.one * .0035f;
            var bg = new GameObject("Paper",typeof(RectTransform),typeof(Image)); bg.transform.SetParent(canvasGo.transform,false); Stretch(bg.GetComponent<RectTransform>()); bg.GetComponent<Image>().color = new Color(.07f,.08f,.11f,.96f);
            var labelGo = new GameObject("Text",typeof(RectTransform),typeof(Text)); labelGo.transform.SetParent(bg.transform,false); Stretch(labelGo.GetComponent<RectTransform>()); labelGo.GetComponent<RectTransform>().offsetMin = Vector2.one*24; labelGo.GetComponent<RectTransform>().offsetMax = Vector2.one*-24;
            var text = labelGo.GetComponent<Text>(); text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize=22; text.color=new Color(.74f,.73f,.66f); text.alignment=TextAnchor.UpperLeft; text.raycastTarget=false;
            display.Configure(text,canvasGo); npc.Configure(data, display);
            var input = player.GetComponent<WorkerDialogueInteractor>(); if (input == null) input = Undo.AddComponent<WorkerDialogueInteractor>(player.gameObject);
            Undo.RecordObject(input, "Configure worker dialogue");
            input.Configure(player.GetComponentInChildren<Camera>(),level); EditorUtility.SetDirty(input);
            var hint = new GameObject("F — поговорить · ПРОТОТИП",typeof(TextMesh)); hint.transform.SetParent(root.transform,false); hint.transform.localPosition=new Vector3(0,1.8f,-.3f); var mesh=hint.GetComponent<TextMesh>(); mesh.text="F — поговорить"; mesh.characterSize=.035f; mesh.fontSize=40; mesh.anchor=TextAnchor.MiddleCenter;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
            Debug.Log("[DarkFantasy] Installed 1 placeholder NPC, 1 local dialogue interactor; scene not saved"); Undo.CollapseUndoOperations(group); return root;
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
        public static bool TryPlacementOnSurface(Collider floor, Vector3 preferred, out Vector3 position)
        {
            position = default;
            if (floor == null || !floor.enabled || floor.isTrigger) return false;
            var bounds = floor.bounds;
            const float margin = .65f;
            if (bounds.size.x < margin * 2 || bounds.size.z < margin * 2) return false;
            position = new Vector3(Mathf.Clamp(preferred.x, bounds.min.x + margin, bounds.max.x - margin), bounds.max.y + .02f, Mathf.Clamp(preferred.z, bounds.min.z + margin, bounds.max.z - margin));
            foreach (var hit in Physics.OverlapCapsule(position + Vector3.up * .35f, position + Vector3.up * 1.3f, .3f, ~0, QueryTriggerInteraction.Ignore))
                if (hit != floor) return false;
            return true;
        }
        private static void Stretch(RectTransform rect) { rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero; }
    }
}
