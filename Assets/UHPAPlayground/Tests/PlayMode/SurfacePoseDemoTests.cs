using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class SurfacePoseDemoTests
    {
        [UnityTest]
        public IEnumerator SurfaceClinicRestartsWithoutChangingPendingOrBorrowedCameraState()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var host=new GameObject("Owned surface UI test");var demo=host.AddComponent<LabSurfacePoseDemo>();demo.enabled=false;demo.Configure(matrix,new Vector3(50,0,0));var previous=Camera.main;bool wasEnabled=previous!=null&&previous.enabled;
            try
            {
                demo.Select(0,4);demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);var actor=demo.Actor;var root=actor.position;
                demo.Select(2,0);demo.Tick(.02f);Assert.That(demo.Actor,Is.EqualTo(actor));Assert.That(actor.position,Is.EqualTo(root));Assert.That(demo.StepCount,Is.Zero);
                demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);Assert.That(demo.Actor,Is.Not.EqualTo(actor));Assert.That(actor.gameObject.activeSelf,Is.False);
                demo.StopRun();Assert.That(demo.Actor,Is.Null);if(previous!=null)Assert.That(previous.enabled,Is.EqualTo(wasEnabled));yield return null;Assert.That(actor==null,Is.True);Assert.That(host.GetComponentsInChildren<Collider>(true),Is.Empty);
            }
            finally{demo.StopRun();Object.DestroyImmediate(host);}
        }
        [UnityTest]
        public IEnumerator LostPatchStopsTheStaticClinicAndCleanupRemovesEveryOwnedObject()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var host=new GameObject("Owned surface failure test");var demo=host.AddComponent<LabSurfacePoseDemo>();demo.enabled=false;demo.Configure(matrix,new Vector3(50,0,0));
            try
            {
                demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);host.GetComponentsInChildren<Collider>().Single(c=>c.name=="Левая опора").enabled=false;UnityEngine.Physics.SyncTransforms();demo.Tick(.02f);Assert.That(demo.Running,Is.False);Assert.That(demo.LastFailure,Is.Not.Null);demo.StopRun();yield return null;Assert.That(host.transform.childCount,Is.Zero);
            }
            finally{demo.StopRun();Object.DestroyImmediate(host);}
        }
    }
}
