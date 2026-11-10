using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;
namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FranksConveyorReview
    {
        const string Output=FranksConveyorBuilder.Output;
        static double next,deadline,routeDeadline;
        static int phase;
        static readonly List<string> errors=new List<string>();
        static readonly List<string> report=new List<string>();
        static RuneFreightLift lift;
        static ConveyorLevel level;
        static ConveyorSorting sorting;
        static PlayerZombieMover mover;
        static FranksConveyorReview(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
        [MenuItem("Dark Fantasy/Franks Conveyor/Play Prototype")]
        public static void PlayPrototype()
        {
            SessionState.SetBool("ConveyorReview", false);
            if (!EditorApplication.isPlaying)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
                EditorApplication.playModeStateChanged += ConfirmPlayerLaunch;
                EditorApplication.EnterPlaymode();
            }
            EditorApplication.ExecuteMenuItem("Window/General/Game");
        }
        static void ConfirmPlayerLaunch(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            EditorApplication.playModeStateChanged -= ConfirmPlayerLaunch;
            File.WriteAllText(Output + "/player-launch.txt", UnityEngine.SceneManagement.SceneManager.GetActiveScene().path + " | Playing");
            EditorApplication.ExecuteMenuItem("Window/General/Game");
        }
        static void Log(string msg,string trace,LogType type){if(SessionState.GetBool("ConveyorReview",false)&&(type==LogType.Error||type==LogType.Exception))errors.Add(msg);}
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.timeSinceStartup<next)return;
            next=EditorApplication.timeSinceStartup+.2;
            if(!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                if(File.Exists(Output+"/tests.request"))
                {
                    File.Delete(Output+"/tests.request");EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                    var api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new Results());api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{"DarkFantasy.EditorTests.FranksConveyorTests"}}));return;
                }
                if(File.Exists(Output+"/play.request"))
                {
                    File.Delete(Output+"/play.request");EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);errors.Clear();report.Clear();phase=0;SessionState.SetBool("ConveyorReview",true);EditorApplication.EnterPlaymode();return;
                }
            }
            if(!EditorApplication.isPlaying||!SessionState.GetBool("ConveyorReview",false))return;
            if(EditorApplication.timeSinceStartup<deadline)return;
            try
            {
                if(phase==0){mover=UnityEngine.Object.FindFirstObjectByType<PlayerZombieMover>();level=UnityEngine.Object.FindFirstObjectByType<ConveyorLevel>();sorting=UnityEngine.Object.FindFirstObjectByType<ConveyorSorting>();lift=UnityEngine.Object.FindFirstObjectByType<RuneFreightLift>();Place(new Vector3(0,.2f,-12),0);phase++;deadline=EditorApplication.timeSinceStartup+3;return;}
                if(phase==1){ScreenCapture.CaptureScreenshot(Output+"/play-arrival.png");phase=11;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==11){Place(new Vector3(-5.5f,.15f,24),0);mover.Autopilot=true;mover.AutoMove=Vector2.up;mover.AutoSprint=true;routeDeadline=EditorApplication.timeSinceStartup+35;phase=12;deadline=0;return;}
                if(phase==12)
                {
                    if(mover.transform.position.z<77){if(EditorApplication.timeSinceStartup>routeDeadline)throw new Exception("Player blocked en route to wool at "+mover.transform.position);return;}
                    mover.AutoMove=Vector2.zero;mover.AutoSprint=false;mover.Autopilot=false;Require(mover.transform.position.z>=77,"Player physically reaches wool station along yard");Place(new Vector3(-5.5f,.15f,78),270);phase=13;deadline=EditorApplication.timeSinceStartup+1;return;
                }
                if(phase==13){ScreenCapture.CaptureScreenshot(Output+"/play-wool-access.png");Place(new Vector3(0,.1f,89.5f),0);phase=2;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==2){Require(lift.Request(false),"Lift departs downward");phase++;deadline=EditorApplication.timeSinceStartup+7;return;}
                if(phase==3){Require(!lift.IsMoving,"Lift arrived below");Require(Mathf.Abs(mover.transform.position.y+26)<1,"Passenger travelled down 26m");ScreenCapture.CaptureScreenshot(Output+"/play-lift.png");Require(lift.Request(true),"Return trip starts");phase++;deadline=EditorApplication.timeSinceStartup+7;return;}
                if(phase==4){Require(lift.AtUpper,"Lift returns to surface");Require(mover.transform.position.y>-.5f,"Passenger returned to surface");level.Interact(FarmAction.Feed);level.Interact(FarmAction.Pump);level.Interact(FarmAction.Brush);level.Interact(FarmAction.StartDelivery);Require(level.Phase==ConveyorPhase.DayDelivery,"Day shift starts");Place(new Vector3(0,-25.8f,98),10);phase++;deadline=EditorApplication.timeSinceStartup+2;return;}
                if(phase==5){ScreenCapture.CaptureScreenshot(Output+"/play-underground.png");phase++;deadline=0;return;}
                if(phase==6)
                {
                    if(level.Phase==ConveyorPhase.Rest){Require(sorting.Index==5,"Five day animals delivered");level.Interact(FarmAction.Rest);Require(level.Phase==ConveyorPhase.NightDelivery,"Night shift starts");phase++;return;}
                    PrepareManifest();phase=60;deadline=EditorApplication.timeSinceStartup+12;return;
                }
                if(phase==60){Require(sorting.Submit(),"Day manifest accepted "+sorting.Index);phase=6;deadline=0;return;}
                if(phase==7)
                {
                    if(sorting.Index==7){level.Interact(FarmAction.Release);Require(level.Phase==ConveyorPhase.Escape,"Target released and held");Place(new Vector3(0,.5f,4),0);phase++;deadline=EditorApplication.timeSinceStartup+2;return;}
                    PrepareManifest();phase=70;deadline=EditorApplication.timeSinceStartup+12;return;
                }
                if(phase==70){Require(sorting.Submit(),"Night manifest accepted "+sorting.Index);phase=7;deadline=0;return;}
                if(phase==8){ScreenCapture.CaptureScreenshot(Output+"/play-night-house.png");phase=80;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==80){level.Interact(FarmAction.Key);level.Interact(FarmAction.Exit);Require(level.HasKey,"Exit key collected");Place(new Vector3(0,.2f,-12),180);phase=9;deadline=EditorApplication.timeSinceStartup+2;return;}
                if(phase==9){Require(level.Phase==ConveyorPhase.Chase,"Mandatory chase after exit");level.Interact(FarmAction.Portal);Require(level.Phase==ConveyorPhase.Hub,"Portal returns to hub");Place(new Vector3(180,.1f,-5),0);phase++;deadline=EditorApplication.timeSinceStartup+2;return;}
                if(phase==10){level.Interact(FarmAction.Ritual);Require(level.Phase==ConveyorPhase.Complete,"Ritual complete");Place(new Vector3(180,.1f,-5),0);phase=101;deadline=EditorApplication.timeSinceStartup+2;return;}
                if(phase==101){ScreenCapture.CaptureScreenshot(Output+"/play-hub.png");phase=100;deadline=EditorApplication.timeSinceStartup+1;return;}
                var render=UnityEngine.Object.FindFirstObjectByType<ReadableRendererPreview>();Require(render!=null&&render.UsesReadableRenderer,"Project renderer active");Require(errors.Count==0,"No runtime exceptions");report.AddRange(errors);File.WriteAllLines(Output+"/play-report.txt",report);SessionState.SetBool("ConveyorReview",false);EditorApplication.ExitPlaymode();
            }
            catch(Exception e){report.Add("FAIL "+e);report.AddRange(errors);File.WriteAllLines(Output+"/play-report.txt",report);SessionState.SetBool("ConveyorReview",false);EditorApplication.ExitPlaymode();}
        }
        static void PrepareManifest(){for(int i=0;i<sorting.Index;i++)sorting.Species(1);for(int i=0;i<sorting.ExpectedPen;i++){sorting.Pen(1);sorting.MoveDock(1);}}
        static void Require(bool value,string text){if(!value)throw new Exception(text);report.Add("PASS "+text);}
        static void Place(Vector3 p,float yaw)
        {
            level.Teleport(p);mover.transform.rotation=Quaternion.Euler(0,yaw,0);mover.BeginRecoveryLook(Quaternion.Euler(0,yaw,0));mover.EndRecoveryLook();
        }
        sealed class Results:ICallbacks
        {
            public void RunStarted(ITestAdaptor tests){}public void TestStarted(ITestAdaptor test){}public void TestFinished(ITestResultAdaptor result){}
            public void RunFinished(ITestResultAdaptor result){TestRunnerApi.SaveResultToFile(result,Output+"/editmode-results.xml");File.WriteAllText(Output+"/tests-report.txt",result.ResultState+" passed="+result.PassCount+" failed="+result.FailCount);EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);}
        }
    }
}
