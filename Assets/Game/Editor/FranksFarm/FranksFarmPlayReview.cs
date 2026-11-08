using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using DarkFantasy.Tests;
using DarkFantasy.Locomotion;
using DarkFantasy.Rendering;
using UnityEditor.TestTools.TestRunner.Api;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FranksFarmPlayReview
    {
        const string Output="output/franks-farm-furniture";
        static double next;
        static int phase;
        static double deadline;
        static Dictionary<SheepWanderAgent,Vector3> positions;
        static List<string> errors=new List<string>();
        static FranksFarmPlayReview(){EditorApplication.update+=Tick;Application.logMessageReceived+=Log;}
        static void Log(string message,string trace,LogType type)
        {
            if(SessionState.GetBool("FarmReview.Play",false)&&(type==LogType.Exception||type==LogType.Error))errors.Add(message);
        }
        static void Tick()
        {
            if(EditorApplication.isCompiling||EditorApplication.isUpdating)return;
            if(File.Exists(Output+"/tests.request")&&!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                File.Delete(Output+"/tests.request");
                // Rendering regression expects darkness; isolate it from the farm's directional moon.
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
                UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene,UnityEditor.SceneManagement.NewSceneMode.Single);
                RenderSettings.ambientLight=Color.black;RenderSettings.fog=false;
                var api=ScriptableObject.CreateInstance<TestRunnerApi>();api.RegisterCallbacks(new Results());
                api.Execute(new ExecutionSettings(new Filter{testMode=TestMode.EditMode,testNames=new[]{"DarkFantasy.EditorTests.FranksFarmIntegrationTests"}}));return;
            }
            if(File.Exists(Output+"/play.request")&&!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                File.Delete(Output+"/play.request");
                if(File.Exists(Output+"/play-failure.txt"))File.Delete(Output+"/play-failure.txt");
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksFarm.unity");
                errors.Clear();SessionState.SetBool("FarmReview.Play",true);phase=0;EditorApplication.EnterPlaymode();return;
            }
            if(!SessionState.GetBool("FarmReview.Play",false)||!EditorApplication.isPlaying)return;
            if(EditorApplication.timeSinceStartup<next)return;next=EditorApplication.timeSinceStartup+.15;
            try
            {
                if(phase==0)
                {
                    positions=UnityEngine.Object.FindObjectsByType<SheepWanderAgent>(FindObjectsSortMode.None).ToDictionary(s=>s,s=>s.transform.position);
                    Place(new Vector3(-4,.1f,-21),10,-8);phase=1;deadline=EditorApplication.timeSinceStartup+5;return;
                }
                if(EditorApplication.timeSinceStartup<deadline)return;
                if(phase==1){ScreenCapture.CaptureScreenshot(Output+"/play-facade.png");phase=2;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==2){Place(new Vector3(-13.8f,.6f,9),-35);phase=3;deadline=EditorApplication.timeSinceStartup+4;return;}
                if(phase==3){ScreenCapture.CaptureScreenshot(Output+"/play-kitchen.png");phase=4;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==4){Place(new Vector3(-6.5f,4.4f,10.5f),200);phase=5;deadline=EditorApplication.timeSinceStartup+5;return;}
                if(phase==5){ScreenCapture.CaptureScreenshot(Output+"/play-nursery.png");phase=6;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==6){Place(new Vector3(0,.05f,50),180,-12);phase=7;deadline=EditorApplication.timeSinceStartup+4;return;}
                if(phase==7){ScreenCapture.CaptureScreenshot(Output+"/play-yard.png");phase=8;deadline=EditorApplication.timeSinceStartup+1;return;}
                if(phase==8)
                {
                    var moved=positions.Count(kv=>kv.Key!=null&&Vector3.Distance(kv.Value,kv.Key.transform.position)>.02f);
                    var pixel=UnityEngine.Object.FindFirstObjectByType<ReadablePixelCanvas>();
                    var renderer=UnityEngine.Object.FindFirstObjectByType<ReadableRendererPreview>();
                    var lines=new List<string>{"Sheep count: "+positions.Count,"Moved sheep (>2 cm): "+moved,"Readable renderer active: "+renderer.UsesReadableRenderer,"Pixel target: "+(pixel.WorldTarget?pixel.WorldTarget.width+"x"+pixel.WorldTarget.height:"MISSING"),"Runtime errors: "+errors.Count};lines.AddRange(errors);
                    if(moved==0||pixel.WorldTarget==null||!renderer.UsesReadableRenderer||errors.Count>0)lines.Add("FAIL");else lines.Add("PASS");
                    File.WriteAllLines(Output+"/play-report.txt",lines);SessionState.SetBool("FarmReview.Play",false);EditorApplication.ExitPlaymode();phase=0;
                }
            }
            catch(Exception e){File.WriteAllText(Output+"/play-failure.txt",e.ToString());SessionState.SetBool("FarmReview.Play",false);EditorApplication.ExitPlaymode();}
        }
        static void Place(Vector3 p,float yaw,float pitch=0)
        {
            var mover=UnityEngine.Object.FindFirstObjectByType<PlayerZombieMover>();var cc=mover.GetComponent<CharacterController>();cc.enabled=false;mover.transform.SetPositionAndRotation(p,Quaternion.Euler(0,yaw,0));cc.enabled=true;
            mover.BeginRecoveryLook(Quaternion.Euler(pitch,yaw,0));mover.EndRecoveryLook();
        }
        sealed class Results:ICallbacks
        {
            public void RunStarted(ITestAdaptor tests){}
            public void TestStarted(ITestAdaptor test){}
            public void TestFinished(ITestResultAdaptor result){}
            public void RunFinished(ITestResultAdaptor result)
            {
                TestRunnerApi.SaveResultToFile(result,Output+"/editmode-results.xml");
                File.WriteAllText(Output+"/tests-report.txt",result.ResultState+" passed="+result.PassCount+" failed="+result.FailCount);
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Game/Scenes/FranksFarm.unity");
            }
        }
    }
}
