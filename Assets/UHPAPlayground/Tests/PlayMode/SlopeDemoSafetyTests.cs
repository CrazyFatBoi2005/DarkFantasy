using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class SlopeDemoSafetyTests
    {
        private static GameObject Plate()
        {var go=new GameObject("Owned slope safety plate");go.transform.SetPositionAndRotation(new Vector3(50,0,0),Quaternion.Euler(0,23,0));go.AddComponent<LabSurfaceIdentity>();var box=go.AddComponent<BoxCollider>();box.center=Vector3.down*.25f;box.size=new Vector3(20,.5f,20);return go;}
        [UnityTest]
        public IEnumerator PendingSlopeAndPolicyDoNotMutateTheActiveRunAndFailedRestartRestoresTheOwnedPlatform()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");var plate=Plate();var original=plate.transform.rotation;var host=new GameObject("Owned slope safety host");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigureSlopeClinic(plate.transform);var previous=Camera.main;bool enabledBefore=previous!=null&&previous.enabled;
            try
            {
                demo.SelectSlope(0);demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);var active=plate.transform.rotation;var actor=demo.Actor;
                demo.SelectSlope(3);demo.ConfigureSurfacePolicy(UHPA.Locomotion.SurfaceContactPolicy.Flat);demo.Tick(.02f);Assert.That(demo.Running,Is.True,demo.LastFailure);Assert.That(demo.Actor,Is.EqualTo(actor));Assert.That(Quaternion.Angle(active,plate.transform.rotation),Is.LessThan(.001f));
                demo.StartRun();Assert.That(demo.Running,Is.False);Assert.That(demo.Actor,Is.Null);Assert.That(demo.LastFailure,Is.Not.Null);Assert.That(Quaternion.Angle(original,plate.transform.rotation),Is.LessThan(.001f));if(previous!=null)Assert.That(previous.enabled,Is.EqualTo(enabledBefore));
                demo.ConfigureSlopeClinic(plate.transform);demo.StartRun();Assert.That(demo.Running,Is.True,demo.LastFailure);demo.StopRun();Assert.That(Quaternion.Angle(original,plate.transform.rotation),Is.LessThan(.001f));yield return null;
            }
            finally{demo.StopRun();Object.DestroyImmediate(host);Object.DestroyImmediate(plate);}
        }
        [UnityTest]
        public IEnumerator InvalidInspectorConfigurationCannotRotateOrRewindAnUnacquiredPlatform()
        {
            var matrix=UnityEditor.AssetDatabase.LoadAssetAtPath<DamageRiskMatrix>("Assets/UHPAPlayground/Data/Scenarios/DamageRiskMatrix.asset");
            for(int invalid=0;invalid<3;invalid++)
            {
                var plate=Plate();var original=new Pose(plate.transform.position,plate.transform.rotation);var host=new GameObject("Owned invalid slope setup");var demo=host.AddComponent<LabHealthyDemo>();demo.enabled=false;demo.SelectPipeline(false);demo.Configure(matrix,new Vector3(50,.01f,0));demo.ConfigureSlopeClinic(plate.transform);
                try
                {
                    var serialized=new UnityEditor.SerializedObject(demo);if(invalid==0)serialized.FindProperty("maxSurfaceTilt").floatValue=90;if(invalid==1)serialized.FindProperty("drivePlatform").boolValue=false;if(invalid==2)serialized.FindProperty("useSurfaceQueries").boolValue=false;serialized.ApplyModifiedPropertiesWithoutUndo();
                    demo.StartRun();Assert.That(demo.Running,Is.False,"An invalid or borrowed setup cannot enter owned slope mode.");Assert.That(demo.LastFailure,Is.Not.Null);Assert.That(plate.transform.position,Is.EqualTo(original.position));Assert.That(Quaternion.Angle(plate.transform.rotation,original.rotation),Is.LessThan(.001f));Assert.That(demo.Actor,Is.Null);
                }
                finally{demo.StopRun();Object.DestroyImmediate(host);Object.DestroyImmediate(plate);}
                yield return null;
            }
        }
    }
}
