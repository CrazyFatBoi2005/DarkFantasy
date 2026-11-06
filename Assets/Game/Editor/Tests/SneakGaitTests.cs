using NUnit.Framework;
using DarkFantasy.Locomotion;
namespace DarkFantasy.EditorTests
{
    public sealed class SneakGaitTests
    {
        [Test]
        public void OccupiedHandsSlowOrBlockCrawling()
        {
            Assert.IsTrue(DarkFantasy.Stealth.StealthTarget.CanCrawl(0));
            Assert.IsTrue(DarkFantasy.Stealth.StealthTarget.CanCrawl(1));
            Assert.IsFalse(DarkFantasy.Stealth.StealthTarget.CanCrawl(2));
            Assert.That(DarkFantasy.Stealth.StealthTarget.CrawlSpeedFactor(0,.65f),Is.EqualTo(1));
            Assert.That(DarkFantasy.Stealth.StealthTarget.CrawlSpeedFactor(1,.65f),Is.EqualTo(.65f));
            Assert.That(DarkFantasy.Stealth.StealthTarget.CrawlSpeedFactor(2,.65f),Is.EqualTo(0));
        }
        [Test]
        public void PalmSwingLandsExactlyWithoutOvershoot()
        {
            var start=UnityEngine.Vector3.zero;var end=UnityEngine.Vector3.forward;
            Assert.That(CrawlHands.SwingPoint(start,end,0,.04f),Is.EqualTo(start));
            Assert.That(UnityEngine.Vector3.Distance(CrawlHands.SwingPoint(start,end,1,.04f),end),Is.LessThan(.000001f));
            Assert.That(CrawlHands.SwingPoint(start,end,.5f,.04f).y,Is.EqualTo(.04f).Within(.00001f));
        }
        [Test]
        public void EveryFacingEventuallyShowsAllThreeGaits()
        {
            var seen=new bool[4,3];
            for(int pass=0;pass<12;pass++) seen[pass%4,PlatformPatrol.ResolveGait(pass)]=true;
            for(int facing=0;facing<4;facing++)for(int gait=0;gait<3;gait++)Assert.IsTrue(seen[facing,gait]);
        }
        [Test]
        public void LoweredHipsRespectHighFootAndNeverRaiseOriginalPose()
        {
            Assert.That(ProceduralRig.SneakHipHeight(.55f,0,.11f,.2f),Is.EqualTo(.44f).Within(.0001f));
            Assert.That(ProceduralRig.SneakHipHeight(.55f,.3f,.11f,.2f),Is.EqualTo(.5f).Within(.0001f));
            Assert.That(ProceduralRig.SneakHipHeight(.4f,.3f,.11f,.2f),Is.EqualTo(.4f));
            Assert.That(ProceduralRig.SneakHipHeight(.55f,0,0,.2f),Is.EqualTo(.55f));
        }
    }
}
