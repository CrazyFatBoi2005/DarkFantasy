using System.Collections;
using NUnit.Framework;
using UHPA.Contacts;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class PlatformRayPrecisionTests
    {
        [UnityTest]
        public IEnumerator WideBoxContactsRemainOnTheirRayAtFractionalWorldCoordinates()
        {
            var floor=new GameObject("Owned wide collider precision test");floor.transform.position=new Vector3(130,-.25f,0);floor.AddComponent<BoxCollider>().size=new Vector3(200,.5f,30);
            try
            {
                UnityEngine.Physics.SyncTransforms();using(var query=new LabPhysicsSupportQuery())
                for(int i=0;i<54;i++)for(int j=0;j<20;j++)
                {
                    var point=new Vector3(49.81213f+i*3+j*.001137f,0,.1397f+j*.00079f);
                    var request=new SupportProbeRequest(point+Vector3.up*.4f,point,Quaternion.identity,Vector3.zero,Vector3.up,.3f,.36f,0,.6f,0);
                    var result=query.Probe(request);Assert.That(result.Succeeded,Is.True,"point="+point.ToString("F8")+" failure="+result.Failure);
                    Assert.That(Vector3.Distance(result.ContactPose.position,point),Is.LessThan(2e-6f));
                }
            }
            finally{Object.DestroyImmediate(floor);}
            yield return null;
        }
    }
}
