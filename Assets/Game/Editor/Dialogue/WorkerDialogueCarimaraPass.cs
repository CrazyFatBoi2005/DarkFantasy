using System;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
    public static class WorkerDialogueCarimaraPass
    {
        [MenuItem("Dark Fantasy/Dialogue/Apply parchment staging to existing worker")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)throw new InvalidOperationException("Requires stable Edit Mode");
            var scene=SceneManager.GetActiveScene();
            if(scene.name!="FranksConveyor"||scene.isDirty||string.IsNullOrEmpty(scene.path))throw new InvalidOperationException("Requires clean saved FranksConveyor");
            var npcs=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<WorkerDialogueNpc>(true)).ToArray();
            if(npcs.Length==0){WorkerDialogueIntegration.InstallBarn();npcs=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<WorkerDialogueNpc>(true)).ToArray();}
            var player=UnityEngine.Object.FindObjectsByType<ConveyorPlayerInteraction>(FindObjectsSortMode.None).FirstOrDefault(p=>p.gameObject.scene==scene);
            if(!player||!player.GetComponentInChildren<Camera>())throw new InvalidOperationException("Farm player camera missing");
            Directory.CreateDirectory("output/worker-dialogue");
            File.Copy(scene.path,"output/worker-dialogue/before-parchment.unity",true);
            var font=AssetDatabase.LoadAssetAtPath<Font>("Assets/SourceFiles/Fonts/Inter-Variable.ttf")??Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            foreach(var npc in npcs)
            {
                var face=npc.transform.Find("Dialogue face focus");
                if(!face){var go=new GameObject("Dialogue face focus");Undo.RegisterCreatedObjectUndo(go,"Dialogue face target");face=go.transform;face.SetParent(npc.transform,false);face.localPosition=Vector3.up*1.45f;}
                Undo.RecordObject(npc,"Dialogue staging");npc.ConfigureStaging(face,36);EditorUtility.SetDirty(npc);
                if(npc.Display){Undo.RecordObject(npc.Display,"Dialogue typography");npc.Display.ConfigureFont(font);EditorUtility.SetDirty(npc.Display);}
            }
            var camera=player.GetComponentInChildren<Camera>();
            var input=player.GetComponent<WorkerDialogueInteractor>()??Undo.AddComponent<WorkerDialogueInteractor>(player.gameObject);
            Undo.RecordObject(input,"Dialogue player binding");input.Configure(camera,UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>());EditorUtility.SetDirty(input);
            var focus=player.GetComponent<EventFocusPlayer>()??Undo.AddComponent<EventFocusPlayer>(player.gameObject);
            Undo.RecordObject(focus,"Dialogue focus camera");focus.SetView(camera);EditorUtility.SetDirty(focus);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save staged dialogue");
            File.WriteAllText("output/worker-dialogue/parchment-apply.txt","Configured existing graph/NPC, top parchment, answer strips, face focus 36 FOV. NPC model unchanged. Runtime validation pending.");
        }
    }
}
