using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class GroundedCameraHeightTests
    {
        [TestCase(30)] [TestCase(60)] [TestCase(144)]
        public void GroundedStairRiseAndDescentAreSmoothAndConverge(int hz)
        {
            var filter=new GroundedCameraHeight();float dt=1f/hz;
            filter.Step(1.6f,Vector3.zero,true,.18f,dt);
            float first=filter.Step(1.75f,Vector3.up*.15f,true,.18f,dt);
            Assert.That(first,Is.InRange(1.6f,1.62f));
            float eye=first;
            for(int i=0;i<hz;i++)eye=filter.Step(1.75f,Vector3.up*.15f,true,.18f,dt);
            Assert.That(eye,Is.EqualTo(1.75f).Within(.001f));
            first=filter.Step(1.6f,Vector3.zero,true,.18f,dt);
            Assert.That(first,Is.GreaterThan(1.73f));
            for(int i=0;i<hz;i++)eye=filter.Step(1.6f,Vector3.zero,true,.18f,dt);
            Assert.That(eye,Is.EqualTo(1.6f).Within(.001f));
        }
        [TestCase(true)] [TestCase(false)]
        public void PlatformTranslationIsImmediateAndAppliedOnlyOnce(bool grounded)
        {
            var filter = new GroundedCameraHeight();
            filter.Step(1.6f, Vector3.zero, grounded, .18f, 1f / 60);
            var eye = filter.Step(1.45f, Vector3.down * .15f, grounded, .18f, 1f / 60, -.15f);
            Assert.That(eye, Is.EqualTo(1.45f).Within(.001f));
        }

        [Test]
        public void JumpFollowsRootImmediatelyAndTeleportReseeds()
        {
            var filter=new GroundedCameraHeight();filter.Step(1.6f,Vector3.zero,true,.18f,1f/60);
            float eye=filter.Step(1.7f,Vector3.up*.1f,false,.18f,1f/60);
            Assert.That(eye,Is.EqualTo(1.7f).Within(.00001f));
            eye=filter.Step(6.6f,new Vector3(5,5,0),true,.18f,1f/60);
            Assert.That(eye,Is.EqualTo(6.6f));
        }
    }
}
