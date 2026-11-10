using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class WindGpuBenchmark
    {
        const string Output="output/wind-gpu";
        const string Pending="DF.WindBenchmarkPending";
        const string PreviousTiming="DF.WindBenchmarkPreviousTiming";
        const string Bypass="DF_WIND_BYPASS";
        static readonly int Gust=Shader.PropertyToID("_DFWindGust");
        static readonly FrameTiming[] Timings=new FrameTiming[16];
        static readonly List<double>[] Samples={new(),new(),new(),new()};
        static readonly bool[] Off={false,true,true,false};
        static int phase,frames,lastFrame=-1;
        static ulong lastTimestamp;
        static double started;
        static Camera camera;
        static Vector3 position;
        static Quaternion rotation;
        static Vector4 previousGust;
        static float previousTimeScale;
        static bool previousBypass;
        static bool capturedState;
        static WindGpuBenchmark()
        {
            EditorApplication.update+=Tick;
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending,false)) { RestoreRuntime(); RestoreSettings(); }
            };
        }

        [MenuItem("Dark Fantasy/Environment/Measure Wind GPU Cost")]
        static void Start()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || SceneManager.GetActiveScene().name!="FranksConveyor")
                throw new InvalidOperationException("Open FranksConveyor in Edit Mode.");
            Directory.CreateDirectory(Output);
            SessionState.SetBool(PreviousTiming,PlayerSettings.enableFrameTimingStats);
            SessionState.SetBool(Pending,true);
            PlayerSettings.enableFrameTimingStats=true;
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            EditorApplication.isPlaying=true;
        }

        static void RestoreSettings()
        {
            SessionState.SetBool(Pending,false);
            PlayerSettings.enableFrameTimingStats=SessionState.GetBool(PreviousTiming,false);
        }

        static void Tick()
        {
            if(!EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Output+"/run.request"))
            {
                File.Delete(Output+"/run.request");
                try{Start();}catch(Exception e){File.WriteAllText(Output+"/error.txt",e.ToString());}
            }
            if(!EditorApplication.isPlaying || !SessionState.GetBool(Pending,false))return;
            try{Measure();}catch(Exception e){File.WriteAllText(Output+"/error.txt",e.ToString());Finish();}
        }

        static void Measure()
        {
            if(started==0)started=EditorApplication.timeSinceStartup;
            if(EditorApplication.timeSinceStartup-started>55)
                throw new InvalidOperationException($"Timed out: feature={FrameTimingManager.IsFeatureEnabled()}, GPU timer={FrameTimingManager.GetGpuTimerFrequency()}, phase={phase}, frames={frames}, samples={string.Join(",",Samples.Select(s=>s.Count))}.");
            if(Time.frameCount==lastFrame)return;
            lastFrame=Time.frameCount;
            if(!capturedState)
            {
                if(EditorApplication.timeSinceStartup-started<2 || !Camera.main)return;
                camera=Camera.main;
                var ground=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
                if(!ground.Raycast(new Ray(new Vector3(0,50,-36),Vector3.down),out var hit,100))
                    throw new InvalidOperationException("No ground for the benchmark camera.");
                position=hit.point+Vector3.up*1.6f;
                rotation=Quaternion.LookRotation(new Vector3(0,8,0)-position);
                previousTimeScale=Time.timeScale;
                previousGust=Shader.GetGlobalVector(Gust);
                previousBypass=Shader.IsKeywordEnabled(Bypass);
                var frozen=previousGust;frozen.w=previousGust.w<0?Time.time:previousGust.w;
                Shader.SetGlobalVector(Gust,frozen);
                Time.timeScale=0;
                RenderPipelineManager.beginCameraRendering+=FixCamera;
                capturedState=true;
                foreach(var list in Samples)list.Clear();
                phase=0;frames=0;lastTimestamp=0;
                Shader.DisableKeyword(Bypass);
                File.WriteAllText(Output+"/setup.txt",$"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType}\nGameView={Screen.width}x{Screen.height}\nCamera target={camera.targetTexture?.width}x{camera.targetTexture?.height}\nPosition={position} rotation={rotation.eulerAngles}\nWind={Shader.GetGlobalVector(Shader.PropertyToID("_DFWindField"))} gust={frozen}\n");
            }
            frames++;
            FrameTimingManager.CaptureFrameTimings();
            uint count=FrameTimingManager.GetLatestTimings((uint)Timings.Length,Timings);
            for(int i=(int)count-1;i>=0;i--)
            {
                var t=Timings[i];
                if(t.frameStartTimestamp<=lastTimestamp || t.gpuFrameTime<=0 || !double.IsFinite(t.gpuFrameTime))continue;
                lastTimestamp=t.frameStartTimestamp;
                if(frames>45 && Samples[phase].Count<90)Samples[phase].Add(t.gpuFrameTime);
            }
            if(Samples[phase].Count<90)return;
            if(++phase<Off.Length){frames=0;SetBypass(Off[phase]);return;}
            var culture=CultureInfo.InvariantCulture;
            var lines=Samples.SelectMany((s,p)=>s.Select(x=>$"{p+1},{(Off[p]?"off":"on")},{x.ToString("F6",culture)}"));
            File.WriteAllLines(Output+"/frames.csv",new[]{"block,wind,gpu_ms"}.Concat(lines));
            string Stats(IEnumerable<double> data)
            {
                var sorted=data.OrderBy(x=>x).ToArray();
                return $"n={sorted.Length}, median={((sorted[(sorted.Length-1)/2]+sorted[sorted.Length/2])*.5).ToString("F3",culture)} ms, p95={sorted[(int)Math.Ceiling(sorted.Length*.95)-1].ToString("F3",culture)} ms";
            }
            File.WriteAllLines(Output+"/result.txt",Samples.Select((s,p)=>$"Block {p+1} {(Off[p]?"off":"on")}: {Stats(s)}").Concat(new[]{
                "Wind on: "+Stats(Samples[0].Concat(Samples[3])),
                "Wind off: "+Stats(Samples[1].Concat(Samples[2]))
            }));
            Finish();
        }

        static void SetBypass(bool off) { if(off)Shader.EnableKeyword(Bypass);else Shader.DisableKeyword(Bypass); }

        static void FixCamera(ScriptableRenderContext _,Camera rendering)
        {
            if(rendering==camera)camera.transform.SetPositionAndRotation(position,rotation);
        }

        static void RestoreRuntime()
        {
            RenderPipelineManager.beginCameraRendering-=FixCamera;
            if(capturedState)
            {
                Time.timeScale=previousTimeScale;
                Shader.SetGlobalVector(Gust,previousGust);
                SetBypass(previousBypass);
            }
            capturedState=false;started=0;lastFrame=-1;
        }

        static void Finish()
        {
            RestoreRuntime();
            EditorApplication.isPlaying=false;
        }
    }
}
