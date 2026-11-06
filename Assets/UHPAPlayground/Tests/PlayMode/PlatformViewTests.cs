using System.Collections;
using NUnit.Framework;
using UHPA.Locomotion;
using UHPA.Transitions;
using UnityEngine;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests
{
    public sealed class PlatformViewTests
    {
        [UnityTest]
        public IEnumerator CarrierMovesTheViewFrameWithoutWaitingForOwnMotionSmoothing()
        {
            var go=new GameObject("Owned platform view anchor");
            try
            {
                var view=go.AddComponent<LabStableViewAnchor>();var origin=new Vector3(50,3,0);var state=new LabBodyViewState(origin,Quaternion.identity,TransitionMode.Normal,1.8f,.2f);var before=view.Evaluate(state,0);
                var q=Quaternion.Euler(0,30,0);var motion=new SupportTransport(new Pose(origin+Vector3.right*.02f-q*origin,q),Vector3.right,10);
                view.ApplyTransport(motion);var root=motion.Apply(new Pose(origin,Quaternion.identity));var result=view.Evaluate(new LabBodyViewState(root.position,root.rotation,TransitionMode.Normal,1.8f,.2f),0);var expected=motion.Apply(before);
                Assert.That(Vector3.Distance(result.position,expected.position),Is.LessThan(1e-5f));Assert.That(Quaternion.Angle(result.rotation,expected.rotation),Is.LessThan(.01f));
            }
            finally{Object.DestroyImmediate(go);}
            yield return null;
        }
        [UnityTest]
        public IEnumerator DefaultTransportCannotInitializeOrShiftAView()
        {
            var go=new GameObject("Owned empty transport view");
            try
            {
                var view=go.AddComponent<LabStableViewAnchor>();view.ApplyTransport(default);var origin=new Vector3(5,0,6);var result=view.Evaluate(new LabBodyViewState(origin,Quaternion.identity,TransitionMode.Normal,1.8f),0);
                Assert.That(Vector3.Distance(result.position,origin+Vector3.up*(1.8f*.88f)),Is.LessThan(1e-6f));
            }
            finally{Object.DestroyImmediate(go);}
            yield return null;
        }
        [UnityTest]
        public IEnumerator RelativeSmoothingIsCovariantUnderTheCarrierYawAndTranslation()
        {
            var a=new GameObject("Owned moved view");var b=new GameObject("Owned reference view");
            try
            {
                var moved=a.AddComponent<LabStableViewAnchor>();var reference=b.AddComponent<LabStableViewAnchor>();var initial=new LabBodyViewState(Vector3.zero,Quaternion.identity,TransitionMode.Normal,1.8f,.1f);moved.Evaluate(initial,0);reference.Evaluate(initial,0);
                var motion=new SupportTransport(new Pose(Vector3.right*.02f,Quaternion.Euler(0,10,0)),Vector3.right,10);var ground=motion.Apply(new Pose(Vector3.forward*.1f,Quaternion.identity));moved.ApplyTransport(motion);
                var actual=moved.Evaluate(new LabBodyViewState(ground.position,ground.rotation,TransitionMode.Normal,1.8f,.1f),.02f);var baseline=reference.Evaluate(new LabBodyViewState(Vector3.forward*.1f,Quaternion.identity,TransitionMode.Normal,1.8f,.1f),.02f);var expected=motion.Apply(baseline);
                Assert.That(Vector3.Distance(actual.position,expected.position),Is.LessThan(1e-5f));Assert.That(Quaternion.Angle(actual.rotation,expected.rotation),Is.LessThan(.01f));
            }
            finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);}
            yield return null;
        }
    }
}
