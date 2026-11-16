using NUnit.Framework;
using UnityEngine;
using DarkFantasy.Locomotion;
namespace DarkFantasy.EditorTests
{
    public sealed class CameraWallTests
    {
        [Test]
        public void LensCannotCrossCloseWallEvenWhenSkullTargetIsBeyondIt()
        {
            var actor=new GameObject("camera owner");var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                actor.transform.position=new Vector3(600,10,600);
                var capsule=actor.AddComponent<CharacterController>();capsule.height=1.8f;capsule.center=Vector3.up*.9f;capsule.radius=.18f;
                var desired=actor.transform.position+new Vector3(0,1.2f,.5f);
                var anchor=CameraWallClamp.BodyAnchor(actor.transform,capsule,desired);
                wall.transform.position=anchor+Vector3.forward*.1f;wall.transform.localScale=new Vector3(4,4,.08f);
                Physics.SyncTransforms();
                var solver=new CameraWallClamp();
                var eye=solver.Resolve(actor.transform,anchor,desired,.04f,~0);
                Assert.That(eye.z-anchor.z,Is.LessThan(.02f));
                Assert.That(Vector3.Distance(wall.GetComponent<Collider>().ClosestPoint(eye),eye),Is.GreaterThanOrEqualTo(.039f));
                wall.GetComponent<Collider>().isTrigger=true;Physics.SyncTransforms();
                Assert.That(Vector3.Distance(solver.Resolve(actor.transform,anchor,desired,.04f,~0),desired),Is.LessThan(.001f));
            }
            finally {Object.DestroyImmediate(actor);Object.DestroyImmediate(wall);}
        }
        [Test]
        public void FallingEyeStaysAboveTheFloorEvenWhenSkullTouchesIt()
        {
            var actor = new GameObject("fallen camera owner");
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                actor.transform.position = new Vector3(600, 10, 600);
                floor.transform.position = actor.transform.position - Vector3.up * .5f;
                floor.transform.localScale = new Vector3(5, 1, 5);
                Physics.SyncTransforms();
                var solver = new CameraWallClamp();
                var desired = actor.transform.position + new Vector3(.12f, -.1f, 0f);
                var eye = solver.ResolveFromSkull(actor.transform, actor.transform.position + Vector3.up * .02f,
                    desired, .07f, ~0);
                Assert.That(eye.y - actor.transform.position.y, Is.GreaterThanOrEqualTo(.07f));

                floor.GetComponent<Collider>().isTrigger = true;
                var skull = actor.transform.position + Vector3.up * .2f;
                Assert.That(Vector3.Distance(solver.ResolveFromSkull(actor.transform, skull, desired, .07f, ~0), desired),
                    Is.LessThan(.001f));
            }
            finally { Object.DestroyImmediate(actor); Object.DestroyImmediate(floor); }
        }

        [Test]
        public void CrawlingAnchorStaysInsideLowBodyDespiteStandingEyeTarget()
        {
            var actor=new GameObject("low camera owner");
            try
            {
                var body=actor.AddComponent<CharacterController>();body.radius=.18f;body.height=.85f;body.center=Vector3.up*.425f;
                Vector3 anchor=CameraWallClamp.BodyAnchor(actor.transform,body,new Vector3(.5f,1.6f,.6f));
                Assert.That(anchor.x,Is.EqualTo(0));Assert.That(anchor.z,Is.EqualTo(0));
                Assert.That(anchor.y,Is.LessThanOrEqualTo(.671f));
            }
            finally {Object.DestroyImmediate(actor);}
        }
    }
}
