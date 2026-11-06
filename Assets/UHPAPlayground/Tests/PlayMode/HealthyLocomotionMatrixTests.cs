#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    public sealed class HealthyLocomotionMatrixTests
    {
        [Serializable] private sealed class Row { public string fixture,route,reason;public bool passed,settled;public int steps;public float segment,contact,penetration,rootStep,elapsed; }
        [Serializable] private sealed class Report { public string utc,unity,quality;public List<Row> cases=new List<Row>(); }
        [UnityTest]
        public IEnumerator ThreeSkeletonsSevenFlatRoutes()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            Assert.That(matrix.Fixtures.Count,Is.EqualTo(3));
            var quality=matrix.Limits.Capture();
            var report=new Report {utc=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"),unity=Application.unityVersion,quality=quality.Signature};
            foreach(var fixture in matrix.Fixtures) foreach(var route in new[]{"idle","walk","stop","run","back","strafe","turn"})
            {
                var actor=UnityEngine.Object.Instantiate(fixture.Prefab,new Vector3(50,0,0),Quaternion.identity);
                foreach(var animator in actor.GetComponentsInChildren<Animator>(true)) animator.enabled=false;
                var row=new Row{fixture=fixture.Name,route=route};report.cases.Add(row);
                try
                {
                    RigBinding rig;RigValidationReport validation;
                    Assert.That(RigBinder.TryBind(actor.transform.Find("Visual"),fixture.Profile,out rig,out validation),Is.True);
                    var ground=new Pose(new Vector3(50,0,0),Quaternion.identity);
                    var state=new BodyState(LimbAvailability.All,HandMask.None,0);
                    using(var driver=new HumanoidLocomotionDriver(rig,GaitSettings.Neutral,new HumanoidMotionInput(new Pose(rig.Root.position,rig.Root.rotation),Vector3.zero,0,ground,Vector3.up,state),quality))
                    {
                        const float dt=.02f;
                        for(int i=0;i<400;i++)
                        {
                            float t=i*dt;bool moving=t>=1&&t<(route=="stop"?1.37f:5f);
                            var direction=route=="back"?Vector3.back:route=="strafe"?Vector3.right:Vector3.forward;
                            var velocity=moving&&route!="idle"&&route!="turn"?direction*driver.Measurements.MinimumLegReach*(route=="run"?1.4f:.6f):Vector3.zero;
                            float yaw=moving&&route=="turn"?45:0;
                            var before=actor.transform.position;actor.transform.position+=velocity*dt;actor.transform.Rotate(Vector3.up,yaw*dt,Space.World);
                            var result=driver.Step(new HumanoidMotionInput(new Pose(rig.Root.position,rig.Root.rotation),velocity,yaw,ground,Vector3.up,state,route=="run"),dt);
                            row.elapsed=t;row.segment=Mathf.Max(row.segment,result.MaxSegmentError);row.contact=Mathf.Max(row.contact,result.MaxContactError);row.penetration=Mathf.Max(row.penetration,result.MaxSupportPenetration);row.rootStep=Mathf.Max(row.rootStep,Vector3.Distance(before,actor.transform.position)/rig.Height);
                            if(result.Failed){row.reason="t="+t+": "+result.Reason;break;}
                        }
                        row.steps=driver.TotalSteps;row.settled=driver.LeftFoot.Planted&&driver.RightFoot.Planted;
                        row.passed=row.reason==null&&row.settled&&row.segment<=quality.RelativeSegmentError&&row.contact<=quality.RelativeContactError&&row.penetration<=quality.RelativePenetration&&row.rootStep<=quality.RelativeRootJump&&(route=="idle"?row.steps==0:row.steps>2);
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(actor); }
                yield return null;
            }
            Directory.CreateDirectory("output/uhpa/stage-4/runs");
            File.WriteAllText("output/uhpa/stage-4/runs/"+report.utc+"-matrix.json",JsonUtility.ToJson(report,true));
            Assert.That(report.cases.Count(r=>!r.passed),Is.Zero,string.Join("\n",report.cases.Where(r=>!r.passed).Select(r=>r.fixture+"/"+r.route+": "+r.reason+" settled="+r.settled)));
        }
    }
}
#endif
