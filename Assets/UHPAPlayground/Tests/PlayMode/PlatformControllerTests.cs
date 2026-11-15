using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class PlatformControllerTests
    {
        private readonly System.Collections.Generic.List<GameObject> ownedFixtures=new System.Collections.Generic.List<GameObject>();
        private GameObject Own(string label){var go=new GameObject(label);ownedFixtures.Add(go);return go;}
        [UnityTearDown]
        public IEnumerator CleanupEvenWhenTheRunnerAbortsAtAnUnexpectedExternalLog()
        {
            // Iterator finally blocks are not sufficient when the Unity runner aborts on an external log.
            // Only fixtures registered by this test instance are eligible for cleanup.
            for(int i=ownedFixtures.Count-1;i>=0;i--)
            {var go=ownedFixtures[i];if(go==null)continue;var demo=go.GetComponent<LabHealthyDemo>();if(demo!=null)demo.StopRun();Object.DestroyImmediate(go);}
            ownedFixtures.Clear();yield return null;
        }
        [System.Serializable] private sealed class Row{public string fixture,failure;public int route,mode,steps;public float dt,length,contact,penetration,renderedPenetration,rootResidual,viewResidual,rawWorldRootStep,rawWorldViewStep,materialTravel;public bool flight,passed;}
        [System.Serializable] private sealed class Report{public string utc;public System.Collections.Generic.List<Row> cases=new System.Collections.Generic.List<Row>();}
        [UnityTest]
        public IEnumerator AllRoutesAndPlatformModesKeepThreeBodiesWithinTheExistingLimits()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var plate=Own("Owned matrix platform");plate.transform.position=new Vector3(50,0,0);plate.AddComponent<LabSurfaceIdentity>();
            var floor=Own("Owned matrix collision");floor.transform.SetParent(plate.transform,false);floor.transform.localPosition=Vector3.down*.25f;floor.AddComponent<BoxCollider>().size=new Vector3(24,.5f,24);
            var host=Own("Owned platform matrix");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigurePlatform(plate.transform);
            var report=new Report{utc=System.DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")};float clock=Time.fixedDeltaTime;
            try
            {
                foreach(float dt in new[]{1f/30,1f/60,1f/120})for(int mode=0;mode<4;mode++)for(int body=0;body<3;body++)for(int route=0;route<7;route++)
                {
                    var row=new Row{fixture=matrix.Fixtures[body].Name,dt=dt,mode=mode,route=route};report.cases.Add(row);
                    demo.Select(body,route);demo.SelectPlatformMode(mode);demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);
                    var localStart=plate.transform.InverseTransformPoint(demo.Actor.position);
                    for(int i=0;i<Mathf.CeilToInt(8.1f/dt)&&demo.Running;i++)
                    {
                        var previousRoot=new Pose(demo.Actor.position,demo.Actor.rotation);var previousView=demo.ViewPose;
                        demo.Tick(dt);demo.RefreshViews(dt);var result=demo.LastResult;
                        row.length=Mathf.Max(row.length,result.MaxSegmentError);row.contact=Mathf.Max(row.contact,result.MaxContactError);row.penetration=Mathf.Max(row.penetration,result.MaxSupportPenetration);
                        row.rootResidual=Mathf.Max(row.rootResidual,Vector3.Distance(demo.Actor.position,demo.LastTransport.Apply(previousRoot).position)/demo.Rig.Height);
                        row.viewResidual=Mathf.Max(row.viewResidual,Vector3.Distance(demo.ViewPose.position,demo.LastTransport.Apply(previousView).position)/demo.Rig.Height);
                        row.rawWorldRootStep=Mathf.Max(row.rawWorldRootStep,Vector3.Distance(demo.Actor.position,previousRoot.position)/demo.Rig.Height);row.rawWorldViewStep=Mathf.Max(row.rawWorldViewStep,Vector3.Distance(demo.ViewPose.position,previousView.position)/demo.Rig.Height);
                        if(i%Mathf.Max(1,Mathf.RoundToInt(.1f/dt))==0||route==3&&demo.BothFeetInSwing)
                        {Bounds bounds;if(UHPA.Diagnostics.RigGeometry.TryMeasureWorldBounds(demo.Actor,out bounds)){row.renderedPenetration=Mathf.Max(row.renderedPenetration,Mathf.Max(0,-bounds.min.y)/demo.Rig.Height);row.flight|=bounds.min.y>demo.Rig.Height*.001f;}}
                    }
                    row.materialTravel=Vector3.ProjectOnPlane(plate.transform.InverseTransformPoint(demo.Actor.position)-localStart,Vector3.up).magnitude/demo.Rig.Height;
                    row.failure=demo.LastFailure;row.steps=demo.StepCount;
                    row.passed=demo.Complete&&row.failure==null&&row.length<=matrix.Limits.RelativeSegmentError&&row.contact<=matrix.Limits.RelativeContactError&&row.penetration<=matrix.Limits.RelativePenetration&&row.renderedPenetration<=matrix.Limits.RelativePenetration&&row.rootResidual<=matrix.Limits.RelativeRootJump&&row.viewResidual<=matrix.Limits.RelativeCameraJump&&(route!=3||row.flight)&&((route==0||route==6)||row.materialTravel>.05f)&&(route!=0||row.steps==0);
                    Assert.That(Time.fixedDeltaTime,Is.EqualTo(clock));demo.StopRun();yield return null;
                }
            }
            finally{demo.StopRun();Object.DestroyImmediate(host);Object.DestroyImmediate(plate);System.IO.Directory.CreateDirectory("output/uhpa/stage-5/runs");System.IO.File.WriteAllText("output/uhpa/stage-5/runs/"+report.utc+"-platform-controller.json",JsonUtility.ToJson(report,true));}
            foreach(var row in report.cases)Assert.That(row.passed,Is.True,row.fixture+" route="+row.route+" mode="+row.mode+" dt="+row.dt+" "+row.failure+" length="+row.length+" contact="+row.contact+" penetration="+row.renderedPenetration+" root="+row.rootResidual+" view="+row.viewResidual);
        }
        [UnityTest]
        public IEnumerator RevisionTeleportAndPendingSelectionRespectOwnershipAndFreezeTheFailedActor()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            for(int mode=0;mode<3;mode++)
            {
                var plate=Own("Owned failure platform");plate.transform.position=new Vector3(50,0,0);plate.AddComponent<LabSurfaceIdentity>();
                var floor=Own("Owned failure collision");floor.transform.SetParent(plate.transform,false);floor.transform.localPosition=Vector3.down*.25f;floor.AddComponent<BoxCollider>().size=new Vector3(20,.5f,20);
                var host=Own("Owned failure host");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigurePlatform(plate.transform,false);
                try
                {
                    demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);var frozen=demo.Actor.position;
                    if(mode==0)floor.transform.localScale=new Vector3(1.1f,1,1);
                    if(mode==1)plate.transform.position+=Vector3.right*demo.Rig.Height;
                    if(mode==2)Object.DestroyImmediate(plate);
                    UnityEngine.Physics.SyncTransforms();demo.Tick(.02f);Assert.That(demo.LastFailure,Is.Not.Null);Assert.That(demo.Complete,Is.True);Assert.That(demo.Actor.position,Is.EqualTo(frozen));
                    demo.Tick(.02f);Assert.That(demo.Actor.position,Is.EqualTo(frozen));demo.StopRun();
                }
                finally{demo.StopRun();Object.DestroyImmediate(host);if(plate!=null)Object.DestroyImmediate(plate);}
                yield return null;
            }
            var platform=Own("Owned pending platform");platform.transform.position=new Vector3(50,0,0);platform.AddComponent<LabSurfaceIdentity>();var box=platform.AddComponent<BoxCollider>();box.center=Vector3.down*.25f;box.size=new Vector3(20,.5f,20);
            var pendingHost=Own("Owned pending host");var pending=pendingHost.AddComponent<LabHealthyDemo>();pending.enabled=false;pending.SelectPipeline(false);pending.Configure(matrix,new Vector3(50,.01f,0));pending.ConfigurePlatform(platform.transform);
            try{pending.SelectPlatformMode(3);pending.StartRun();pending.SelectPlatformMode(0);pending.ConfigurePlatform(null,false);pending.Tick(.02f);Assert.That(pending.LastFailure,Is.Null);Assert.That(platform.transform.position.x,Is.GreaterThan(50));pending.StartRun();Assert.That(pending.Running,Is.False);Assert.That(pending.LastFailure,Does.Contain("missing"));}
            finally{pending.StopRun();Object.DestroyImmediate(pendingHost);Object.DestroyImmediate(platform);}
        }
        [UnityTest]
        public IEnumerator MissingSupportStopsAndExternalPlatformIsNeverRewound()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var plate=Own("Owned borrowed platform");plate.transform.position=new Vector3(50,0,0);plate.AddComponent<LabSurfaceIdentity>();
            var floor=Own("Owned borrowed collision");floor.transform.SetParent(plate.transform,false);floor.transform.localPosition=Vector3.down*.25f;var collider=floor.AddComponent<BoxCollider>();collider.size=new Vector3(20,.5f,20);
            var host=Own("Owned borrowed host");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigurePlatform(plate.transform,false);
            try
            {
                demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);var before=demo.Actor.position;
                plate.transform.position+=Vector3.right*.001f;UnityEngine.Physics.SyncTransforms();demo.Tick(.02f);Assert.That(demo.LastFailure,Is.Null);
                collider.enabled=false;var frozen=demo.Actor.position;demo.Tick(.02f);Assert.That(demo.Running,Is.False);Assert.That(demo.LastFailure,Does.Contain("Root carry"));Assert.That(Vector3.Distance(frozen,demo.Actor.position),Is.LessThan(1e-6f));
                var external=plate.transform.position;demo.StopRun();Assert.That(plate.transform.position,Is.EqualTo(external));
                demo.StartRun();Assert.That(demo.Running,Is.False);Assert.That(demo.Actor,Is.Null);Assert.That(demo.LastFailure,Does.Contain("Root surface"));yield return null;
            }
            finally{demo.StopRun();Object.DestroyImmediate(host);Object.DestroyImmediate(plate);}
        }
        [UnityTest]
        public IEnumerator StandingPassengersAreCarriedWithoutMarchingOnThreeBodies()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            var plate=Own("Owned rigid platform");plate.transform.position=new Vector3(50,0,0);plate.AddComponent<LabSurfaceIdentity>();
            var floor=Own("Owned plate collision");floor.transform.SetParent(plate.transform,false);floor.transform.localPosition=Vector3.down*.25f;floor.AddComponent<BoxCollider>().size=new Vector3(20,.5f,20);
            var host=Own("Owned platform host");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigurePlatform(plate.transform);
            var initial=new Pose(plate.transform.position,plate.transform.rotation);float clock=Time.fixedDeltaTime;
            try
            {
                foreach(float dt in new[]{1f/30,1f/60,1f/120})for(int body=0;body<3;body++)
                {
                    demo.Select(body,0);demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);
                    var local=plate.transform.InverseTransformPoint(demo.Actor.position);
                    for(int i=0;i<Mathf.CeilToInt(8.1f/dt)&&demo.Running;i++){demo.Tick(dt);demo.RefreshViews(dt);}
                    Assert.That(demo.LastFailure,Is.Null,"body="+body+" dt="+dt+" "+demo.LastFailure);
                    Assert.That(demo.Complete,Is.True);Assert.That(demo.StepCount,Is.Zero,"Platform motion must not be interpreted as walking.");
                    var drift=plate.transform.InverseTransformPoint(demo.Actor.position)-local;
                    Assert.That(Vector3.ProjectOnPlane(drift,Vector3.up).magnitude/demo.Rig.Height,Is.LessThan(.001f));
                    Assert.That(Time.fixedDeltaTime,Is.EqualTo(clock));demo.StopRun();
                    Assert.That(Vector3.Distance(plate.transform.position,initial.position),Is.LessThan(1e-6f));Assert.That(Quaternion.Angle(plate.transform.rotation,initial.rotation),Is.LessThan(.001f));
                    yield return null;
                }
            }
            finally{demo.StopRun();Object.DestroyImmediate(host);Object.DestroyImmediate(plate);}
        }
    }
}
