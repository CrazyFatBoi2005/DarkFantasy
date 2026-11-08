using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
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
        private static void Check(bool result,string label) { if(!result)throw new InvalidOperationException(label);report.AppendLine("PASS: "+label); }
        private static IEnumerator Checks()
        {
            var player=UnityEngine.Object.FindFirstObjectByType<WorkerDialogueInteractor>();
            var npc=UnityEngine.Object.FindFirstObjectByType<WorkerDialogueNpc>();
            var level=UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>();
            Check(player!=null&&npc!=null&&level!=null,"installed scene objects exist");
            var camera=player.GetComponentInChildren<Camera>();var gate=player.GetComponent<PlayerActionLocks>();
            var position=player.transform.position;var rotation=player.transform.rotation;var cameraRotation=camera.transform.rotation;
            var cursor=Cursor.lockState;var visible=Cursor.visible;
            var phaseField=typeof(ConveyorLevel).GetField("phase",BindingFlags.Instance|BindingFlags.NonPublic);var phase=phaseField.GetValue(level);
            IDisposable other=null; GameObject clone=null;
            try
            {
                player.Close();Check(!gate.IsBlocked,"no pre-existing input lock (refuse interfering smoke)");
                phaseField.SetValue(level,ConveyorPhase.DayDelivery);
                Action<WorkerDialogueNpc> aim=target=> { player.transform.position=target.transform.position+Vector3.right*2;camera.transform.LookAt(target.transform.position+Vector3.up*.9f);Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;Physics.SyncTransforms(); };
                aim(npc);Check(player.Open(npc),"real raycast Open succeeds");Check(gate.IsBlocked,"dialogue owns input lock");
                Check(player.ChooseIndex(0),"valid offered response advances");
                Check(!player.ChooseIndex(-1),"invalid choice rejected");
                other=gate.Acquire();player.Close();Check(gate.IsBlocked,"close preserves foreign lease");other.Dispose();other=null;Check(!gate.IsBlocked,"own lease released");
                aim(npc);Check(player.Open(npc),"reopen succeeds");npc.enabled=false;Check(!gate.IsBlocked,"NPC disable closes lease immediately");npc.enabled=true;
                aim(npc);Check(player.Open(npc),"open before player disable");player.enabled=false;Check(!gate.IsBlocked,"interactor disable closes lease");player.enabled=true;
                aim(npc);Check(player.Open(npc),"open before phase change");phaseField.SetValue(level,ConveyorPhase.Rest);
                yield return null;
                Check(!player.IsTalking&&!gate.IsBlocked,"phase change closes via runtime Update");
                aim(npc);Check(player.Open(npc),"open before external cursor unlock");Cursor.lockState=CursorLockMode.None;
                yield return null;
                Check(!player.IsTalking&&!gate.IsBlocked,"external UI cursor unlock closes without restoring cursor");Check(Cursor.lockState==CursorLockMode.None,"cursor ownership preserved");
                npc.gameObject.SetActive(false);clone=UnityEngine.Object.Instantiate(npc.gameObject);clone.name="TEMP dialogue smoke NPC";clone.SetActive(true);var copy=clone.GetComponent<WorkerDialogueNpc>();
                aim(copy);Check(player.Open(copy),"temporary real NPC clone opens");UnityEngine.Object.Destroy(clone);
                yield return null;
                Check(!player.IsTalking&&!gate.IsBlocked,"destroyed NPC releases lock");
                report.AppendLine("NOT TESTED: physical Esc key, network clients, final typography. Esc shares Close; manual keyboard check still required.");
            }
            finally
            {
                player.Close();other?.Dispose();if(clone!=null)UnityEngine.Object.Destroy(clone);if(npc!=null){npc.gameObject.SetActive(true);npc.enabled=true;}player.enabled=true;phaseField.SetValue(level,phase);player.transform.SetPositionAndRotation(position,rotation);camera.transform.rotation=cameraRotation;Cursor.lockState=cursor;Cursor.visible=visible;
            }
        }
    }
}
