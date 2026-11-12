using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Rendering;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class WorkerDialogueSmoke
    {
        private static IEnumerator run;
        private static double next;
        private static readonly StringBuilder report = new StringBuilder();
        static WorkerDialogueSmoke() { EditorApplication.update += Tick; }
        private static void Tick()
        {
            string request=WorkerDialogueIntegration.Output+"/smoke.request";
            if(run==null && File.Exists(request))
            {
                File.Delete(request);report.Clear();
                if(!EditorApplication.isPlaying) { report.AppendLine("REFUSED: Play Mode required");Save();return; }
                run=Checks();
            }
            if(run==null || EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+.2;
            try { if(!run.MoveNext()) { (run as IDisposable)?.Dispose();run=null;Save(); } }
            catch(Exception e) { report.AppendLine("FAIL: "+e);(run as IDisposable)?.Dispose();run=null;Save();Debug.LogException(e); }
        }
        private static void Save() { Directory.CreateDirectory(WorkerDialogueIntegration.Output);File.WriteAllText(WorkerDialogueIntegration.Output+"/smoke-result.txt",report.ToString()); }
        private static void Capture(string name)
        {
            string path=WorkerDialogueIntegration.Output+"/smoke-"+name+".png";
            Directory.CreateDirectory(WorkerDialogueIntegration.Output);
            if(File.Exists(path))File.Delete(path);
            ScreenCapture.CaptureScreenshot(path);
            report.AppendLine("CAPTURE REQUESTED: "+path);
        }
        private static void Check(bool result,string label) { if(!result)throw new InvalidOperationException(label);report.AppendLine("PASS: "+label); }
        private static IEnumerator Checks()
        {
            var player=UnityEngine.Object.FindFirstObjectByType<WorkerDialogueInteractor>();
            var npc=UnityEngine.Object.FindObjectsByType<WorkerDialogueNpc>(FindObjectsSortMode.None).FirstOrDefault(worker=>worker.name=="OldWorker_DIALOGUE_PLACEHOLDER");
            var level=UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>();
            Check(player!=null&&npc!=null&&level!=null,"installed scene objects exist");
            var camera=player.ViewCamera;var gate=player.GetComponent<PlayerActionLocks>();
            Check(camera&&camera.isActiveAndEnabled&&gate,"active authored player camera and input gate");
            var position=player.transform.position;var rotation=player.transform.rotation;var cameraRotation=camera.transform.rotation;
            var cursor=Cursor.lockState;var visible=Cursor.visible;
            var phaseField=typeof(ConveyorLevel).GetField("phase",BindingFlags.Instance|BindingFlags.NonPublic);var phase=phaseField.GetValue(level);
            var flags=(HashSet<string>)typeof(WorkerDialogueInteractor).GetField("flags",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(player);
            var priorFlags=new HashSet<string>(flags);
            var stage=npc.GetComponent<WorkerDialogueStaging>();
            var outline=player.GetComponent<ConveyorAimHighlight>();
            IDisposable other=null; GameObject clone=null;
            try
            {
                player.Close();Check(!gate.IsBlocked,"no pre-existing input lock (refuse interfering smoke)");
                flags.Clear();
                phaseField.SetValue(level,ConveyorPhase.DayDelivery);
                var gameType=typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
                if(gameType!=null)EditorWindow.GetWindow(gameType).Focus();
                foreach (var tick in Aim(level,player,camera,npc)) yield return tick;
                report.AppendLine(AimDiagnostics(player,camera,npc,gate,outline));
                if(outline)
                {
                    Check(outline.HighlightedTarget==npc,"line-of-sight aim highlights the worker");
                    Capture("outline");
                    yield return null;
                }
                else report.AppendLine("NOT TESTED: interaction highlight component missing");
                Check(player.Open(npc),"real raycast Open succeeds");Check(gate.IsBlocked,"dialogue owns input lock");
                yield return null;
                if(outline)Check(outline.HighlightedTarget==null,"conversation suppresses interaction highlight");
                Check(player.IsTalking && npc.Display.TextPageCount>0,"parchment visible with the opening phrase");
                Capture("opening");
                yield return null;
                if(stage&&stage.HasAuthoredStages)
                {
                    Check(stage.ActiveStage=="worker.intro"&&stage.SampleTime>0,"opening phrase advances authored animation");
                    var choice=Array.Find(npc.GetComponentsInChildren<RectTransform>(),r=>r.name=="Choice 2");
                    var viewport=camera.WorldToViewportPoint(choice.TransformPoint(choice.rect.center));
                    var displayRect=camera.targetTexture?new Rect(0,0,Screen.width,Screen.height):camera.pixelRect;
                    if(camera.TryGetComponent<ReadablePixelCanvas>(out var canvas)&&canvas.TryGetDisplayRect(out var presented))displayRect=presented;
                    var point=displayRect.min+Vector2.Scale(displayRect.size,new Vector2(viewport.x,viewport.y));
                    Check(npc.Display.ChoiceAt(point,camera)==1,"presented pixel-canvas pointer hits the second response");
                    Check(player.ChooseIndex(1),"second offered response advances");
                    Check(stage.ActiveStage=="worker.blunt"&&stage.SampleTime>0,"next phrase enters authored still frame");
                    double frozen=stage.SampleTime;
                    yield return null;
                    Check(stage.SampleTime==frozen,"still frame remains fixed during view refresh");
                    Capture("still-frame");
                    yield return null;
                }
                else
                {
                    report.AppendLine("NOT TESTED: authored animation/still-frame bindings missing");
                    Check(player.ChooseIndex(0),"valid offered response advances");
                }
                Check(!player.ChooseIndex(-1),"invalid choice rejected");
                other=gate.Acquire();player.Close();Check(!stage||stage.ActiveStage==null,"close clears the active line stage");Check(gate.IsBlocked,"close preserves foreign lease");other.Dispose();other=null;Check(!gate.IsBlocked,"own lease released");
                foreach (var tick in Aim(level,player,camera,npc)) yield return tick;
                if(outline)Check(outline.HighlightedTarget==npc,"closing allows aim outline again");
                var away=Quaternion.Euler(0,170,0)*camera.transform.rotation;
                player.transform.rotation=Quaternion.Euler(0,away.eulerAngles.y,0);
                SetLook(player,camera,away);
                foreach (var tick in SettleFrames()) yield return tick;
                if(outline)Check(outline.HighlightedTarget==null,"looking away clears the aim outline");
                foreach (var tick in Aim(level,player,camera,npc)) yield return tick;Check(player.Open(npc),"reopen succeeds");npc.enabled=false;Check(!gate.IsBlocked,"NPC disable closes lease immediately");npc.enabled=true;
                foreach (var tick in Aim(level,player,camera,npc)) yield return tick;Check(player.Open(npc),"open before player disable");player.enabled=false;Check(!gate.IsBlocked,"interactor disable closes lease");player.enabled=true;
                other=gate.Acquire();
                typeof(WorkerDialogueInteractor).GetField("releaseGuard",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(player,gate.Acquire());
                player.enabled=false;Check(gate.IsBlocked,"actual disable of closing guard preserves foreign lease");
                other.Dispose();other=null;Check(!gate.IsBlocked,"actual disable releases closing guard");player.enabled=true;
                foreach (var tick in Aim(level,player,camera,npc)) yield return tick;Check(player.Open(npc),"open before phase change");phaseField.SetValue(level,ConveyorPhase.Rest);
                yield return null;
                Check(!player.IsTalking&&!gate.IsBlocked,"phase change closes via runtime Update");
                foreach (var tick in Aim(level,player,camera,npc)) yield return tick;float previousFov=camera.fieldOfView;Check(player.Open(npc),"open for mouse presentation");
                yield return null;
                Check(player.IsTalking&&gate.IsBlocked,"unlocked mouse presentation retains dialogue and lock");Check(Cursor.lockState==CursorLockMode.None&&Cursor.visible,"dialogue owns visible mouse cursor");
                Check(camera.fieldOfView<previousFov,"speaker framing narrows field of view");
                player.Close();Check(!gate.IsBlocked,"mouse presentation close releases own locks");Check(Mathf.Abs(camera.fieldOfView-previousFov)<.001f,"close restores exact field of view");Check(Cursor.lockState==CursorLockMode.Locked,"close restores gameplay cursor");
                npc.gameObject.SetActive(false);clone=UnityEngine.Object.Instantiate(npc.gameObject);clone.name="TEMP dialogue smoke NPC";clone.SetActive(true);var copy=clone.GetComponent<WorkerDialogueNpc>();
                foreach (var tick in Aim(level,player,camera,copy)) yield return tick;Check(player.Open(copy),"temporary real NPC clone opens");UnityEngine.Object.Destroy(clone);
                yield return null;
                Check(!player.IsTalking&&!gate.IsBlocked,"destroyed NPC releases lock");
                report.AppendLine("NOT TESTED: physical Esc key, network clients, final typography. Esc shares Close; manual keyboard check still required.");
            }
            finally
            {
                flags.Clear();flags.UnionWith(priorFlags);player.Close();other?.Dispose();if(clone!=null)UnityEngine.Object.Destroy(clone);if(npc!=null){npc.gameObject.SetActive(true);npc.enabled=true;}player.enabled=true;phaseField.SetValue(level,phase);level.Teleport(position);player.transform.rotation=rotation;SetLook(player,camera,cameraRotation);camera.transform.rotation=cameraRotation;Cursor.lockState=cursor;Cursor.visible=visible;
            }
        }
        private static IEnumerable<object> Aim(ConveyorLevel level, WorkerDialogueInteractor player, Camera camera, WorkerDialogueNpc npc)
        {
            level.Teleport(npc.transform.position+Vector3.right*2);
            player.transform.rotation=Quaternion.LookRotation(Vector3.left);
            Cursor.lockState=CursorLockMode.Locked;
            Cursor.visible=false;
            // The live skull camera settles after the player teleports; its old position cannot define the aim.
            foreach (var tick in SettleFrames()) yield return tick;
            var look=Quaternion.LookRotation(npc.transform.position+Vector3.up*.9f-camera.transform.position);
            var mover=player.GetComponent<PlayerBodyMover>();
            if(mover) mover.BeginRecoveryLook(look);
            SetLook(player,camera,look);
            try { foreach (var tick in SettleFrames()) yield return tick; }
            finally { if(mover) mover.EndRecoveryLook(); }
            Physics.SyncTransforms();
        }

        private static IEnumerable<object> SettleFrames()
        {
            int until=Time.frameCount+5;
            double deadline=EditorApplication.timeSinceStartup+5;
            while(Time.frameCount<until)
            {
                if(!EditorApplication.isPlaying||EditorApplication.timeSinceStartup>deadline)
                    throw new InvalidOperationException("Game view did not advance five frames for dialogue aim.");
                yield return null;
            }
        }

        private static string AimDiagnostics(WorkerDialogueInteractor player, Camera camera, WorkerDialogueNpc npc, PlayerActionLocks gate, ConveyorAimHighlight outline)
        {
            bool hasHit=Physics.Raycast(camera.transform.position,camera.transform.forward,out var hit,3.5f,~0,QueryTriggerInteraction.Ignore);
            var net=player.GetComponent<Unity.Netcode.NetworkObject>();
            var artifact=player.GetComponent<ArtifactAimFeedback>();
            return $"AIM frame={Time.frameCount} player={player.transform.position:F3} camera={camera.transform.position:F3} " +
                $"forward={camera.transform.forward:F3} npc={npc.transform.position:F3} hit={(hasHit ? hit.collider.name+"@"+hit.distance.ToString("F2") : "none")} " +
                $"aimed={player.AimedNpc?.name} highlighted={outline?.HighlightedTarget?.name} cursor={Cursor.lockState} " +
                $"gameplayCamera={DarkFantasy.Rendering.GameplayView.IsGameplayView(camera)} blocked={gate.IsBlocked} " +
                $"menu={DarkFantasy.UI.AdaptiveMainMenu.IsOpen} bodyInput={DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(player)} " +
                $"owner={(!net||!net.IsSpawned||net.IsOwner)} artifact={(artifact&&artifact.CanActivate)} timeScale={Time.timeScale}";
        }

        private static void SetLook(WorkerDialogueInteractor player, Camera camera, Quaternion direction)
        {
            player.GetComponent<FirstPersonController>()?.SetEventFocusLook(direction);
            player.GetComponent<PlayerBodyMover>()?.SetEventFocusLook(direction);
            player.GetComponent<PlayerRagdoll>()?.SetEventFocusLook(direction);
            player.GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.SetEventFocusLook(direction);
            camera.transform.rotation=direction;
        }
    }
}
