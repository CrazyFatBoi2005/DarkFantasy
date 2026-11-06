using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Locomotion;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class IndependentSurfacePoseTests
    {
        [Serializable] private sealed class Row{public string fixture,failure;public int variant,steps;public float dt,length,contact,penetration,bakedContact,bakedPenetration;public bool passed;}
        [Serializable] private sealed class Report{public string utc;public List<Row> cases=new List<Row>();}
        private static GameObject Patch(Vector3 contact,Vector3 normal,float width,float reach,Transform parent)
        {
            var go=new GameObject("Owned independent support patch");go.transform.SetParent(parent);go.transform.SetPositionAndRotation(contact-normal*reach*.075f,Quaternion.FromToRotation(Vector3.up,normal));
            go.AddComponent<BoxCollider>().size=new Vector3(width,reach*.15f,reach*1.2f);return go;
        }
        private static float BakedMinimum(RigBinding rig,LimbAnatomy leg,Vector3 plane,Vector3 normal)
        {
            float min=float.PositiveInfinity;var upper=rig[leg.UpperRole];int measured=0;
            foreach(var skin in rig.Root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(skin.sharedMesh==null)continue;var weights=skin.sharedMesh.boneWeights;var bones=skin.bones;var baked=new Mesh();
                try
                {
                    skin.BakeMesh(baked,true);var vertices=baked.vertices;
                    bool Own(int index)=>index>=0&&index<bones.Length&&bones[index]!=null&&(bones[index]==upper||bones[index].IsChildOf(upper));
                    for(int i=0;i<vertices.Length;i++)
                    {var w=weights[i];float share=(Own(w.boneIndex0)?w.weight0:0)+(Own(w.boneIndex1)?w.weight1:0)+(Own(w.boneIndex2)?w.weight2:0)+(Own(w.boneIndex3)?w.weight3:0);if(share<.5f)continue;min=Mathf.Min(min,Vector3.Dot(skin.transform.TransformPoint(vertices[i])-plane,normal));measured++;}
                }
                finally{UnityEngine.Object.DestroyImmediate(baked);}
            }
            Assert.That(measured,Is.GreaterThan(0),"A real baked leg, not just a joint target, must be measured.");return min;
        }
        [UnityTest]
        public IEnumerator ThreeRealBodiesStandOnSeparatePhysicalHeightsAndNormals()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var report=new Report{utc=DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")};float clock=Time.fixedDeltaTime;
            try
            {
                foreach(float dt in new[]{1f/30,1f/60,1f/120})for(int body=0;body<3;body++)for(int variant=0;variant<5;variant++)
                {
                    var f=matrix.Fixtures[body];var row=new Row{fixture=f.Name,variant=variant,dt=dt};report.cases.Add(row);
                    var actor=UnityEngine.Object.Instantiate(f.Prefab,new Vector3(50,0,0),Quaternion.identity);var surfaces=new GameObject("Owned separate surfaces");HumanoidLocomotionDriver driver=null;LabPhysicsSupportQuery query=null;
                    try
                    {
                        foreach(var a in actor.GetComponentsInChildren<Animator>(true))a.enabled=false;RigBinding rig;RigValidationReport validation;Assert.That(RigBinder.TryBind(actor.transform.Find("Visual"),f.Profile,out rig,out validation),Is.True);
                        var m=HumanoidMeasurements.Capture(rig);var root=new Pose(rig.Root.position,rig.Root.rotation);float h=variant==1?.05f:variant==2?-.05f:variant==4?.04f:0;float angle=variant==3?5:variant==4?8:0;
                        var left=root.position+root.rotation*m.LeftLeg.ContactReference+Vector3.up*h*m.MinimumLegReach;var right=root.position+root.rotation*m.RightLeg.ContactReference;var ln=Quaternion.AngleAxis(angle,root.rotation*Vector3.forward)*Vector3.up;var rn=Quaternion.AngleAxis(-angle,root.rotation*Vector3.forward)*Vector3.up;
                        float width=Vector3.ProjectOnPlane(left-right,Vector3.up).magnitude*.8f;Patch(left,ln,width,m.MinimumLegReach,surfaces.transform);Patch(right,rn,width,m.MinimumLegReach,surfaces.transform);UnityEngine.Physics.SyncTransforms();query=new LabPhysicsSupportQuery(actor.transform);
                        var input=new HumanoidMotionInput(root,Vector3.zero,0,new Pose(new Vector3(50,0,0),Quaternion.identity),Vector3.up,new BodyState(LimbAvailability.All,HandMask.None,0));
                        driver=new HumanoidLocomotionDriver(rig,GaitSettings.Neutral,input,matrix.Limits.Capture(),query,null,new SurfaceContactPolicy(15,.15f));
                        for(int i=0;i<Mathf.CeilToInt(2/dt);i++)
                        {var result=driver.Step(input,dt);row.length=Mathf.Max(row.length,result.MaxSegmentError);row.contact=Mathf.Max(row.contact,result.MaxContactError);row.penetration=Mathf.Max(row.penetration,result.MaxSupportPenetration);if(result.Failed)throw new InvalidOperationException(result.Reason);Assert.That(rig.Root.position,Is.EqualTo(root.position));}
                        float l=BakedMinimum(rig,m.LeftLeg,left,ln),r=BakedMinimum(rig,m.RightLeg,right,rn);row.bakedContact=Mathf.Max(Mathf.Abs(l),Mathf.Abs(r))/rig.Height;row.bakedPenetration=Mathf.Max(0,-Mathf.Min(l,r))/rig.Height;row.steps=driver.TotalSteps;
                        Assert.That(Vector3.Angle(driver.LeftFoot.GroundNormal,ln),Is.LessThan(.02f));Assert.That(Vector3.Angle(driver.RightFoot.GroundNormal,rn),Is.LessThan(.02f));Assert.That(driver.LeftFoot.SupportId,Is.Not.EqualTo(driver.RightFoot.SupportId));
                        row.passed=row.steps==0&&row.length<=matrix.Limits.RelativeSegmentError&&row.contact<=matrix.Limits.RelativeContactError&&row.penetration<=matrix.Limits.RelativePenetration&&row.bakedContact<=matrix.Limits.RelativeContactError&&row.bakedPenetration<=matrix.Limits.RelativePenetration;
                    }
                    catch(Exception e){row.failure=e.Message;}
                    finally{driver?.Dispose();query?.Dispose();UnityEngine.Object.DestroyImmediate(actor);UnityEngine.Object.DestroyImmediate(surfaces);}
                    Assert.That(Time.fixedDeltaTime,Is.EqualTo(clock));yield return null;
                }
            }
            finally{Directory.CreateDirectory("output/uhpa/stage-5/runs");File.WriteAllText("output/uhpa/stage-5/runs/"+report.utc+"-separate-surfaces.json",JsonUtility.ToJson(report,true));}
            foreach(var row in report.cases)Assert.That(row.passed,Is.True,row.fixture+" variant="+row.variant+" dt="+row.dt+" "+row.failure+" baked="+row.bakedContact+" contact="+row.contact);
        }
    }
}
