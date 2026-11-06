#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class SlopeKernelTimingTests
    {
        [Serializable] private sealed class Row{public int actors,frames;public string mode;public double meanMs,p95Ms,maxMs;public bool pngCapture,renderingIncluded;}
        [Serializable] private sealed class Report{public string utc,unity,processor;public List<Row> samples=new List<Row>();}
        [UnityTest]
        public IEnumerator MeasureOneAndFiftyFourIndependentSlopePoseKernelsWithoutCapture()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var report=new Report{utc=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),unity=Application.unityVersion,processor=SystemInfo.processorType};
            foreach(int count in new[]{1,54})foreach(var mode in new[]{"idle","walk","run"})
            {
                var floor=new GameObject("Owned queried timing floor");floor.transform.position=new Vector3(130,-.25f,0);floor.transform.rotation=Quaternion.Euler(8,0,0);floor.AddComponent<BoxCollider>().size=new Vector3(200,.5f,30);UnityEngine.Physics.SyncTransforms();
                var queries=new List<LabPhysicsSupportQuery>();
                var actors=new List<GameObject>();var drivers=new List<HumanoidLocomotionDriver>();var rigs=new List<RigBinding>();var grounds=new List<Pose>();
                try
                {
                    for(int i=0;i<count;i++)
                    {
                        var f=matrix.Fixtures[i%3];var actor=UnityEngine.Object.Instantiate(f.Prefab,new Vector3(50+i*3,0,0),Quaternion.identity);actors.Add(actor);
                        foreach(var a in actor.GetComponentsInChildren<Animator>(true))a.enabled=false;
                        foreach(var r in actor.GetComponentsInChildren<Renderer>(true))r.enabled=false;
                        RigBinding rig;RigValidationReport validation;Assert.That(RigBinder.TryBind(actor.transform.Find("Visual"),f.Profile,out rig,out validation),Is.True);rigs.Add(rig);
                        var ground=new Pose(actor.transform.position,Quaternion.identity);grounds.Add(ground);
                        var query=new LabPhysicsSupportQuery(actor.transform);queries.Add(query);
                        drivers.Add(new HumanoidLocomotionDriver(rig,GaitSettings.Neutral,new HumanoidMotionInput(new Pose(rig.Root.position,rig.Root.rotation),Vector3.zero,0,ground,Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0)),null,query,null,new SurfaceContactPolicy(15,.2f)));
                        Assert.That(drivers[i].Step(new HumanoidMotionInput(new Pose(rig.Root.position,rig.Root.rotation),Vector3.zero,0,ground,Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0)),.02f).Failed,Is.False);
                    }
                    yield return null;
                    var samples=new double[300];var watch=new Stopwatch();
                    for(int frame=0;frame<420;frame++)
                    {
                        watch.Restart();bool failed=false;
                        for(int i=0;i<count;i++)
                        {
                            var velocity=mode=="idle"?Vector3.zero:Vector3.forward*drivers[i].Measurements.MinimumLegReach*(mode=="run"?1.4f:.6f);
                            velocity.y=-Mathf.Tan(8*Mathf.Deg2Rad)*velocity.z;actors[i].transform.position+=velocity*.02f;grounds[i]=new Pose(actors[i].transform.position,Quaternion.identity);
                            var input=new HumanoidMotionInput(new Pose(rigs[i].Root.position,rigs[i].Root.rotation),velocity,0,grounds[i],Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0),mode=="run");
                            failed|=drivers[i].Step(input,.02f).Failed;
                        }
                        watch.Stop();if(frame>=120)samples[frame-120]=watch.Elapsed.TotalMilliseconds;
                        Assert.That(failed,Is.False,"Timing run must also remain valid.");
                    }
                    Array.Sort(samples);report.samples.Add(new Row{actors=count,frames=samples.Length,mode=mode,meanMs=samples.Average(),p95Ms=samples[(int)(samples.Length*.95)],maxMs=samples[samples.Length-1]});
                }
                finally{foreach(var query in queries)query.Dispose();UnityEngine.Object.DestroyImmediate(floor);foreach(var driver in drivers)driver.Dispose();foreach(var actor in actors)UnityEngine.Object.DestroyImmediate(actor);}
                yield return null;
            }
            Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/"+report.utc+"-slope-timing.json",JsonUtility.ToJson(report,true));
        }
    }
}
#endif
