using NUnit.Framework;
using UnityEngine;
using DarkFantasy.Stealth;
namespace DarkFantasy.EditorTests
{
    public sealed class CrawlCapsuleTests
    {
        [Test]
        public void PatrolUsesLowCapsuleAndShotsAboveCrawlingBodyMiss()
        {
            var actor=new GameObject("patrol collider test");
            try
            {
                actor.transform.position=new Vector3(700,10,700);
                var body=actor.AddComponent<CharacterController>();body.height=1.8f;body.radius=.18f;body.center=Vector3.up*.9f;
                var patrol=actor.AddComponent<DarkFantasy.Locomotion.PlatformPatrol>();
                typeof(DarkFantasy.Locomotion.PlatformPatrol).GetMethod("Awake",
                    System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(patrol,null);
                var posture=actor.GetComponent<CrawlCapsule>();
                var ray=new Ray(actor.transform.position+new Vector3(2,1.3f,0),Vector3.left);
                Physics.SyncTransforms();
                Assert.IsTrue(body.bounds.IntersectRay(ray));
                posture.ApplyRequest(patrol.WantsToCrawl);Physics.SyncTransforms();
                Assert.IsTrue(patrol.Sneaking);
                Assert.That(body.height,Is.EqualTo(.9f).Within(.001f));
                Assert.IsFalse(body.bounds.IntersectRay(ray),"A stone above the crawling body must miss even its bounding box.");
            }
            finally {Object.DestroyImmediate(actor);}
        }
        [Test]
        public void BottomStaysFixedWhenHeightChanges()
        {
            Vector3 centre=new Vector3(.1f,.7f,.2f);
            Vector3 low=CrawlCapsule.CentreKeepingBottom(centre,1.4f,.84f);
            Assert.That(low.y-.84f*.5f,Is.EqualTo(centre.y-1.4f*.5f).Within(.000001));
            Assert.That(low.x,Is.EqualTo(centre.x));Assert.That(low.z,Is.EqualTo(centre.z));
        }
        [Test]
        public void StandingPlayerCrouchesOnlyWhenThereIsARealObstructionAndEnoughRoomBelow()
        {
            var player = new GameObject("player under a low roof");
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                player.transform.position = new Vector3(580f, 10f, 580f);
                var body = player.AddComponent<CharacterController>();
                body.height = 1.8f;
                body.radius = .3f;
                body.center = Vector3.up * .9f;
                body.skinWidth = .05f;
                var posture = player.AddComponent<CrawlCapsule>();
                var resolve = typeof(CrawlCapsule).GetMethod("ApplyPlayerRequest",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                void Tick(LowPosture request = LowPosture.Standing)
                {
                    Physics.SyncTransforms();
                    resolve.Invoke(posture, new object[] { request });
                }

                roof.transform.localScale = new Vector3(3f, .2f, 3f);
                void SetUnderside(float height)
                    => roof.transform.position = player.transform.position + Vector3.up * (height + .1f);

                SetUnderside(1.78f);
                Tick();
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Standing), "normal skin contact");

                SetUnderside(1.42f);
                roof.GetComponent<Collider>().isTrigger = true;
                Tick();
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Standing), "triggers are not ceilings");
                roof.GetComponent<Collider>().isTrigger = false;

                SetUnderside(.85f);
                Tick();
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Standing), "crouch would still be blocked");

                SetUnderside(1.42f);
                Tick();
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Crouch));
                Assert.That(body.center.y - body.height * .5f, Is.Zero.Within(.001f));
                Tick();
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Crouch));
                Assert.That(posture.StandBlocked, Is.False, "no denied cue during automatic recovery");

                roof.transform.position += Vector3.right * 4f;
                Tick();
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Standing));
                Assert.That(body.height, Is.EqualTo(1.8f).Within(.001f));

                SetUnderside(1.42f);
                Tick();
                roof.transform.position += Vector3.right * 4f;
                Tick(LowPosture.Crouch);
                Assert.That(posture.Posture, Is.EqualTo(LowPosture.Crouch), "manual crouch still wins after leaving the roof");
            }
            finally
            {
                Object.DestroyImmediate(player);
                Object.DestroyImmediate(roof);
            }
        }

        [Test]
        public void CeilingKeepsPlayerLowUntilEntireStandingVolumeIsFree()
        {
            var player=new GameObject("capsule test");
            var roof=GameObject.CreatePrimitive(PrimitiveType.Cube);
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                player.transform.position=new Vector3(500,10,500);
                var body=player.AddComponent<CharacterController>();body.radius=.18f;body.height=1.4f;body.center=new Vector3(0,.7f,0);body.skinWidth=.02f;
                var posture=player.AddComponent<CrawlCapsule>();
                roof.transform.position=player.transform.position+new Vector3(0,1.05f,0);roof.transform.localScale=new Vector3(3,.2f,3);
                floor.transform.position=player.transform.position+Vector3.down*.1f;floor.transform.localScale=new Vector3(8,.2f,8);
                Physics.SyncTransforms();
                posture.ApplyRequest(true);
                Assert.IsTrue(posture.IsLowered);Assert.That(body.height,Is.LessThan(.9f));
                float height=body.height;
                for(int i=0;i<10;i++)posture.ApplyRequest(false);
                Assert.IsTrue(posture.StandBlocked);Assert.IsTrue(posture.IsLowered);Assert.That(body.height,Is.EqualTo(height));
                var rb=roof.AddComponent<Rigidbody>();rb.isKinematic=true;
                roof.transform.position+=Vector3.right*1.45f;Physics.SyncTransforms();
                posture.ApplyRequest(false);
                Assert.IsTrue(posture.IsLowered,"A roof edge touching the capsule still blocks standing.");
                roof.transform.position+=Vector3.right*3;Physics.SyncTransforms();
                posture.ApplyRequest(false);
                Assert.IsFalse(posture.IsLowered);Assert.IsFalse(posture.StandBlocked);
                Assert.That(body.height,Is.EqualTo(1.4f).Within(.001f));Assert.That(body.center.y,Is.EqualTo(.7f).Within(.001f));
                roof.transform.position=player.transform.position+new Vector3(0,1.05f,0);
                roof.GetComponent<Collider>().isTrigger=true;Physics.SyncTransforms();
                posture.ApplyRequest(true);posture.ApplyRequest(false);
                Assert.IsFalse(posture.IsLowered,"Triggers do not stop standing.");
            }
            finally {Object.DestroyImmediate(player);Object.DestroyImmediate(roof);Object.DestroyImmediate(floor);}
        }
    }
}
