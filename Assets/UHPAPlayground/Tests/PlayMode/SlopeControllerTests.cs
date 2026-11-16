using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Locomotion;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class SlopeControllerTests
    {
        [Serializable] private sealed class Row{public string fixture,failure;public int route,steps;public float slope,dt,length,contact,penetration,bakedPenetration,rootStep,viewStep,hipStep,hipPeakSeconds,initialHipPlacement,travel,standingDrift;public bool flight,passed;}
        [Serializable] private sealed class Report{public string utc;public List<Row> cases=new List<Row>();}
        private static float BakedMinimum(Transform actor,Vector3 plane,Vector3 normal)
        {
            float minimum=float.PositiveInfinity;
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var mesh=new Mesh();try{skin.BakeMesh(mesh,true);foreach(var vertex in mesh.vertices)minimum=Mathf.Min(minimum,Vector3.Dot(skin.transform.TransformPoint(vertex)-plane,normal));}finally{UnityEngine.Object.DestroyImmediate(mesh);}
            }
            foreach(var filter in actor.GetComponentsInChildren<MeshFilter>())
            {var renderer=filter.GetComponent<MeshRenderer>();if(filter.sharedMesh==null||renderer==null||!renderer.enabled)continue;foreach(var vertex in filter.sharedMesh.vertices)minimum=Mathf.Min(minimum,Vector3.Dot(filter.transform.TransformPoint(vertex)-plane,normal));}
            return minimum;
        }
        [UnityTest]
        public IEnumerator ThreeBodiesTraverseContinuousSlopesThroughTheRealController()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var report=new Report{utc=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")};float clock=Time.fixedDeltaTime;
            var plate=new GameObject("Owned continuous slope");plate.transform.position=new Vector3(50,0,0);plate.AddComponent<LabSurfaceIdentity>();var floor=new GameObject("Owned continuous slope collision");floor.transform.SetParent(plate.transform,false);floor.transform.localPosition=Vector3.down*.25f;floor.AddComponent<BoxCollider>().size=new Vector3(24,.5f,24);
            var host=new GameObject("Owned slope host");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigurePlatform(plate.transform,false);demo.ConfigureSurfacePolicy(new SurfaceContactPolicy(15,.2f));
            try
            {
                foreach(float dt in new[]{1f/30,1f/60,1f/120})foreach(float slope in new[]{-8f,-5f,5f,8f})for(int body=0;body<3;body++)for(int route=0;route<7;route++)
                {
                    plate.transform.rotation=Quaternion.Euler(slope,0,0);UnityEngine.Physics.SyncTransforms();var normal=plate.transform.up;var row=new Row{fixture=matrix.Fixtures[body].Name,route=route,slope=slope,dt=dt};report.cases.Add(row);
                    demo.Select(body,route);demo.StartRun();
                    if(!demo.Running){row.failure=demo.LastFailure;demo.StopRun();yield return null;continue;}
                    row.initialHipPlacement=demo.InitialPlacementRelativeHipChange;var start=demo.Actor.position;var lastRoot=start;var lastView=demo.ViewPose.position;var lastHip=demo.Rig[BoneRole.Hips].position;
                    for(int i=0;i<Mathf.CeilToInt(8.1f/dt)&&demo.Running;i++)
                    {
                        demo.Tick(dt);demo.RefreshViews(dt);var result=demo.LastResult;
                        row.length=Mathf.Max(row.length,result.MaxSegmentError);row.contact=Mathf.Max(row.contact,result.MaxContactError);row.penetration=Mathf.Max(row.penetration,result.MaxSupportPenetration);
                        row.rootStep=Mathf.Max(row.rootStep,Vector3.Distance(lastRoot,demo.Actor.position)/demo.Rig.Height);row.viewStep=Mathf.Max(row.viewStep,Vector3.Distance(lastView,demo.ViewPose.position)/demo.Rig.Height);float hipStep=Vector3.Distance(lastHip,demo.Rig[BoneRole.Hips].position)/demo.Rig.Height;if(hipStep>row.hipStep){row.hipStep=hipStep;row.hipPeakSeconds=(i+1)*dt;}
                        lastRoot=demo.Actor.position;lastView=demo.ViewPose.position;lastHip=demo.Rig[BoneRole.Hips].position;
                        if(i%Mathf.Max(1,Mathf.RoundToInt(.1f/dt))==0||route==3&&demo.BothFeetInSwing)
                        {float height=BakedMinimum(demo.Actor,plate.transform.position,normal);row.bakedPenetration=Mathf.Max(row.bakedPenetration,Mathf.Max(0,-height)/demo.Rig.Height);row.flight|=height>demo.Rig.Height*.001f;}
                    }
                    row.failure=demo.LastFailure;row.steps=demo.StepCount;row.travel=Vector3.ProjectOnPlane(demo.Actor.position-start,Vector3.up).magnitude/demo.Rig.Height;row.standingDrift=route==0?row.travel:0;
                    row.passed=demo.Complete&&row.failure==null&&row.length<=matrix.Limits.RelativeSegmentError&&row.contact<=matrix.Limits.RelativeContactError&&row.penetration<=matrix.Limits.RelativePenetration&&row.bakedPenetration<=matrix.Limits.RelativePenetration&&row.rootStep<=matrix.Limits.RelativeRootJump&&row.hipStep<=matrix.Limits.RelativeRootJump&&row.viewStep<=matrix.Limits.RelativeCameraJump&&(route!=3||row.flight)&&((route==0||route==6)||row.travel>.05f)&&(route!=0||row.steps==0&&row.standingDrift<.001f);
                    Assert.That(Time.fixedDeltaTime,Is.EqualTo(clock));demo.StopRun();yield return null;
                }
            }
            finally{demo.StopRun();UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(plate);Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/"+report.utc+"-slope-controller.json",JsonUtility.ToJson(report,true));}
            foreach(var row in report.cases)Assert.That(row.passed,Is.True,row.fixture+" route="+row.route+" slope="+row.slope+" dt="+row.dt+" "+row.failure+" contact="+row.contact+" baked="+row.bakedPenetration+" root="+row.rootStep+" view="+row.viewStep+" hip="+row.hipStep+" drift="+row.standingDrift);
        }
    }
}
