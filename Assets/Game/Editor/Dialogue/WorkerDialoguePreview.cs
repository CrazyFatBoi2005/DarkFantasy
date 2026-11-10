using System;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class WorkerDialoguePreview
    {
        private static int stage, frame;
        private static double deadline;
        private static WorkerDialogueInteractor player;
        private static WorkerDialogueNpc npc;
        private static PlayerBodyMover mover;
        static WorkerDialoguePreview() { EditorApplication.update += Tick; }
        private static void Tick()
        {
            var directory=WorkerDialogueIntegration.Output;
            if (File.Exists(directory+"/capture.request"))
            {
                File.Delete(directory+"/capture.request");
                if (EditorApplication.isPlaying && player != null && player.IsTalking) { Dump("manual capture"); ScreenCapture.CaptureScreenshot(directory+"/preview.png"); }
                else File.WriteAllText(directory+"/preview-error.txt","Capture requires Play Mode and active dialogue");
            }
            if (File.Exists(directory+"/preview.request"))
            {
                File.Delete(directory+"/preview.request");
                try { Begin(); }
                catch (Exception e) { Fail(e); }
            }
            if(stage==0)return;
            try
            {
                if(!EditorApplication.isPlaying)throw new InvalidOperationException("Play ended before preview completed");
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Preview frame settlement timed out");
                if(Time.frameCount<frame)return;
                if(stage==1)
                {
                    Dump("after teleport settle");
                    var look=Quaternion.LookRotation(npc.transform.position+Vector3.up*.9f-player.ViewCamera.transform.position,Vector3.up);
                    mover.BeginRecoveryLook(look);
                    frame=Time.frameCount+5;stage=2;return;
                }
                if(stage==2)
                {
                    mover.EndRecoveryLook();
                    Physics.SyncTransforms();
                    if(!player.Open(npc))throw new InvalidOperationException("Real Open refused after movement/look settlement; check aim and cursor");
                    frame=Time.frameCount+5;stage=3;
                }
                else
                {
                    Dump("before capture");
                    if(!player.IsTalking)throw new InvalidOperationException("Dialogue closed before capture; image refused");
                    ScreenCapture.CaptureScreenshot(directory+"/preview.png");
                    File.WriteAllText(directory+"/preview-result.txt","Live Game preview open. Physical arrows/Enter/Esc remain manual. Screenshot requested after rendered frames; no runtime transforms saved.");
                    stage=0;
                }
            }
            catch(Exception e) { Fail(e); }
        }
        private static void Begin()
        {
            if(!EditorApplication.isPlaying||EditorApplication.isCompiling)throw new InvalidOperationException("Preview requires stable Play Mode; it never starts Play automatically");
            if(stage!=0)throw new InvalidOperationException("Preview already running");
            player=UnityEngine.Object.FindFirstObjectByType<WorkerDialogueInteractor>();npc=UnityEngine.Object.FindObjectsByType<WorkerDialogueNpc>(FindObjectsSortMode.None).FirstOrDefault(worker=>worker.name=="OldWorker_DIALOGUE_PLACEHOLDER");
            var level=UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>();
            if(player==null||npc==null||level==null)throw new InvalidOperationException("Installed worker/player/level missing");
            mover=player.GetComponent<PlayerBodyMover>();
            if(mover==null||player.ViewCamera==null)throw new InvalidOperationException("Actual player camera/mover missing");
            player.Close();
            var gameType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            if(gameType!=null)EditorWindow.GetWindow(gameType).Focus();
            level.Teleport(npc.transform.position+Vector3.right*2f);
            player.transform.rotation=Quaternion.LookRotation(Vector3.left,Vector3.up);
            Dump("immediately after teleport; camera not yet settled");
            foreach (var activeCamera in Camera.allCameras)
                File.AppendAllText(WorkerDialogueIntegration.Output + "/preview-state.txt", "CAMERA " + activeCamera.name + " position=" + activeCamera.transform.position.ToString("F3") + " depth=" + activeCamera.depth + " target=" + (activeCamera.targetTexture != null ? activeCamera.targetTexture.name : "screen") + "\n");
            frame=Time.frameCount+5;deadline=EditorApplication.timeSinceStartup+15;stage=1;
        }
        private static void Dump(string label)
        {
            var view=npc.GetComponent<WorkerDialogueView>();
            File.AppendAllText(WorkerDialogueIntegration.Output+"/preview-state.txt",label+" frame="+Time.frameCount+" player="+player.transform.position.ToString("F3")+" camera="+player.ViewCamera.transform.position.ToString("F3")+" forward="+player.ViewCamera.transform.forward.ToString("F3")+" npc="+npc.transform.position.ToString("F3")+" talking="+player.IsTalking+" cursor="+Cursor.lockState+" "+(view!=null?view.Diagnostics:"missing view")+"\n");
        }
        private static void Fail(Exception e)
        {
            stage=0;if(mover!=null)mover.EndRecoveryLook();if(player!=null)player.Close();
            Directory.CreateDirectory(WorkerDialogueIntegration.Output);File.WriteAllText(WorkerDialogueIntegration.Output+"/preview-error.txt",e.ToString());Debug.LogException(e);
        }
    }
}
