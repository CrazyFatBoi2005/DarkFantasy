#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class HealthyControllerTests
    {
        [Serializable] private sealed class Row {public string fixture;public int route,steps;public bool passed,flight;public string failure;public float length,contact,penetration,renderedPenetration,distance,rootStep,viewStep,hipStep,dt;}
        [Serializable] private sealed class Report {public string utc;public List<Row> cases=new List<Row>();}
        [UnityTest]
        public IEnumerator ChangingPendingSelectionDoesNotMutateAnActiveRunAndRestartCleansUp()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var host=new GameObject("Owned healthy selection fixture");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));
            var previous=Camera.main;bool enabledBefore=previous!=null&&previous.enabled;
            try
            {
                demo.Select(0,1);demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);var first=demo.Actor;
                demo.Select(2,3);demo.Tick(.02f);Assert.That(demo.ActiveRoute,Is.EqualTo(1));Assert.That(demo.Actor,Is.EqualTo(first));
                demo.StartRun();Assert.That(demo.ActiveRoute,Is.EqualTo(3));Assert.That(demo.Actor,Is.Not.EqualTo(first));Assert.That(first.gameObject.activeSelf,Is.False);
                demo.StopRun();if(previous!=null)Assert.That(previous.enabled,Is.EqualTo(enabledBefore));
                Assert.That(demo.Actor,Is.Null);yield return null;Assert.That(first==null,Is.True);
            }
            finally{demo.StopRun();UnityEngine.Object.DestroyImmediate(host);}
        }
        [UnityTest]
        public IEnumerator ReadableSoleCannotHideTangentialFootDrift()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var actor=UnityEngine.Object.Instantiate(matrix.Fixtures[1].Prefab,new Vector3(50,0,0),Quaternion.identity);
            try
            {
                foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
                UHPA.Anatomy.RigBinding rig;UHPA.Anatomy.RigValidationReport report;
                Assert.That(UHPA.Anatomy.RigBinder.TryBind(actor.transform.Find("Visual"),matrix.Fixtures[1].Profile,out rig,out report),Is.True);
                var input=new UHPA.Locomotion.HumanoidMotionInput(new Pose(rig.Root.position,rig.Root.rotation),Vector3.zero,0,new Pose(actor.transform.position,Quaternion.identity),Vector3.up,new UHPA.Body.BodyState(UHPA.Body.LimbAvailability.All,UHPA.Body.HandMask.None,0));
                using(var driver=new UHPA.Locomotion.HumanoidLocomotionDriver(rig,UHPA.Locomotion.GaitSettings.Neutral,input))
                {
                    Assert.That(driver.Step(input,.02f).Failed,Is.False);
                    rig[UHPA.Anatomy.BoneRole.LeftFoot].position+=Vector3.right*rig.Height*.1f;
                    var measured=driver.MeasureCurrentPose(input);
                    Assert.That(measured.MaxContactError,Is.GreaterThan(.08f),"A sole near the plane must still expose lateral anchor drift.");
                    Assert.That(measured.Failed,Is.True);
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(actor);}
            yield return null;
        }
        [UnityTest]
        public IEnumerator ControllerAndGaitRunAllTwentyOneCasesWithoutChangingThePhysicsClock()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var report=new Report{utc=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")};
            float originalStep=Time.fixedDeltaTime;
            var floor=new GameObject("Owned healthy controller floor");floor.transform.position=new Vector3(50,-.5f,0);floor.AddComponent<BoxCollider>().size=new Vector3(24,1,24);
            var host=new GameObject("Owned healthy controller demo");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,-3));
            UnityEngine.Physics.SyncTransforms();
            try
            {
                foreach(float dt in new[]{1f/30,1f/60,1f/120})for(int body=0;body<3;body++)for(int route=0;route<7;route++)
                {
                    var row=new Row{fixture=matrix.Fixtures[body].Name,route=route,dt=dt};report.cases.Add(row);
                    demo.Select(body,route);demo.StartRun();
                    Assert.That(demo.Running,Is.True,demo.LastFailure);
                    var start=demo.Actor.position;float reach=Vector3.Distance(demo.Rig[UHPA.Anatomy.BoneRole.LeftUpperLeg].position,demo.Rig[UHPA.Anatomy.BoneRole.LeftLowerLeg].position)+Vector3.Distance(demo.Rig[UHPA.Anatomy.BoneRole.LeftLowerLeg].position,demo.Rig[UHPA.Anatomy.BoneRole.LeftFoot].position);
                    for(int i=0;i<Mathf.CeilToInt(8.1f/dt)&&demo.Running;i++)
                    {
                        var previousHip=demo.Rig[UHPA.Anatomy.BoneRole.Hips].position;var previousRoot=demo.Actor.position;var previousView=demo.ViewPose.position;demo.Tick(dt);demo.RefreshViews(dt);var result=demo.LastResult;
                        row.hipStep=Mathf.Max(row.hipStep,Vector3.Distance(previousHip,demo.Rig[UHPA.Anatomy.BoneRole.Hips].position)/demo.Rig.Height);row.rootStep=Mathf.Max(row.rootStep,Vector3.Distance(previousRoot,demo.Actor.position)/demo.Rig.Height);row.viewStep=Mathf.Max(row.viewStep,Vector3.Distance(previousView,demo.ViewPose.position)/demo.Rig.Height);
                        row.length=Mathf.Max(row.length,result.MaxSegmentError);row.contact=Mathf.Max(row.contact,result.MaxContactError);row.penetration=Mathf.Max(row.penetration,result.MaxSupportPenetration);
                        if(i%Mathf.Max(1,Mathf.RoundToInt(.1f/dt))==0 || route==3&&demo.BothFeetInSwing)
                        {
                            Bounds rendered;
                            if(UHPA.Diagnostics.RigGeometry.TryMeasureWorldBounds(demo.Actor,out rendered)){row.renderedPenetration=Mathf.Max(row.renderedPenetration,Mathf.Max(0,-rendered.min.y)/demo.Rig.Height);row.flight|=rendered.min.y>demo.Rig.Height*.001f;}
                        }
                    }
                    row.failure=demo.LastFailure;row.steps=demo.StepCount;row.distance=Vector3.ProjectOnPlane(demo.Actor.position-start,Vector3.up).magnitude;
                    row.passed=demo.Complete&&row.failure==null&&row.length<=matrix.Limits.RelativeSegmentError&&row.contact<=matrix.Limits.RelativeContactError&&row.penetration<=matrix.Limits.RelativePenetration&&row.renderedPenetration<=matrix.Limits.RelativePenetration&&row.hipStep<=matrix.Limits.RelativeRootJump&&row.rootStep<=matrix.Limits.RelativeRootJump&&row.viewStep<=matrix.Limits.RelativeCameraJump&&(route!=3||row.flight)&&(route==0||route==6||row.distance>reach*.12f);
                    Assert.That(Time.fixedDeltaTime,Is.EqualTo(originalStep));
                    demo.StopRun();yield return null;
                }
            }
            finally{demo.StopRun();UnityEngine.Object.DestroyImmediate(host);UnityEngine.Object.DestroyImmediate(floor);Directory.CreateDirectory("output/uhpa/stage-4/runs");File.WriteAllText("output/uhpa/stage-4/runs/"+report.utc+"-controller.json",JsonUtility.ToJson(report,true));}
            foreach(var row in report.cases)Assert.That(row.passed,Is.True,row.fixture+"/"+row.route+": "+row.failure+" dt="+row.dt+" rendered="+row.renderedPenetration+" distance="+row.distance+" hip="+row.hipStep+" view="+row.viewStep);
        }
    }
}
#endif
