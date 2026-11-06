using System;
using NUnit.Framework;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Tests
{
    public sealed class ContactSwingTests
    {
        private sealed class Query:IContactSwingQuery,ISwingClearanceQuery
        {
            public bool Lost,Unknown,BlockFree,BlockContact,ChangeOnFinalResolve;public int Resolutions,Contacts,FreeChecks;
            public ISwingClearanceQuery FreeSpace=>this;
            public bool TryResolve(in SupportCap token,out SupportCap canonical)
            {Resolutions++;canonical=token;if(Lost)return false;if(ChangeOnFinalResolve&&Resolutions>2)canonical=new SupportCap(token.Id,token.Revision,token.Point+Vector3.up*.01f,token.Normal,token.Tolerance);return true;}
            public ContactCheck CheckContact(in SupportedBoxSweep sweep)
            {Contacts++;if(Unknown)return default;if(!sweep.RespectsPlane)return ContactCheck.Rejected(ContactFailure.PlaneViolation);return BlockContact?ContactCheck.Rejected(ContactFailure.ClearanceRejected,SwingFailure.Blocked):ContactCheck.Clear();}
            public ClearanceCheck Check(in BoxSweep sweep){FreeChecks++;return BlockFree?ClearanceCheck.Rejected(SwingFailure.Blocked):ClearanceCheck.Clear();}
        }
        private static SupportCap Cap(ulong id,float y)=>new SupportCap(id,1,new Vector3(0,y,0),Vector3.up,.002f);
        private static ContactSwingPolicy Policy()=>new ContactSwingPolicy(new SwingPathPolicy(128,4,.001f,.02f),.02f,.5f,2,.2f,.002f,15);
        private static ContactSwingRequest Request(bool down=false)
        {
            var a=new Pose(new Vector3(.5f,down?.1f:0,0),Quaternion.identity);var b=new Pose(new Vector3(1.5f,down?0:.1f,0),Quaternion.Euler(0,30,0));
            return new ContactSwingRequest(a,b,new SwingBox(Vector3.one*.03f,Vector3.up*.03f),Vector3.up,Cap(7,a.position.y),Cap(8,b.position.y));
        }
        [TestCase(false)] [TestCase(true)]
        public void UpAndDownHaveContinuousContactAirAndLandingPhases(bool down)
        {
            var query=new Query();var request=Request(down);var result=new ContactSwingPlanner(query,Policy()).Plan(request);Assert.That(result.Succeeded,Is.True,result.Failure.ToString());Assert.That(result.Phase,Is.EqualTo(ContactPhase.Complete));var path=result.Path;
            Assert.That(path.Evaluate(0).position,Is.EqualTo(request.Start.position));Assert.That(path.Evaluate(1).position,Is.EqualTo(request.End.position));Assert.That(path.ReleaseSweep.RespectsPlane,Is.True);Assert.That(path.LandingSweep.RespectsPlane,Is.True);Assert.That(path.AirStart.position.y,Is.GreaterThan(.1f));Assert.That(path.AirEnd.position.y,Is.EqualTo(path.AirStart.position.y).Within(1e-6f));
            Assert.That(Vector3.Distance(path.Evaluate(.25f).position,path.Transfer.Evaluate(0).position),Is.LessThan(1e-6f));Assert.That(Vector3.Distance(path.Evaluate(.75f).position,path.Transfer.Evaluate(1).position),Is.LessThan(1e-6f));Assert.That(Quaternion.Angle(path.Evaluate(.25f).rotation,path.Transfer.Evaluate(0).rotation),Is.LessThan(.001f));Assert.That(Quaternion.Angle(path.Evaluate(.75f).rotation,path.Transfer.Evaluate(1).rotation),Is.LessThan(.001f));Assert.That(query.Contacts,Is.EqualTo(2));Assert.That(query.Resolutions,Is.EqualTo(4));
        }
        [Test]
        public void RotatedGravityFrameProducesTheSameThreePhaseGeometry()
        {
            var source=Request();var rotation=Quaternion.Euler(37,19,-24);var offset=new Vector3(2,-3,1);
            var a=new SupportCap(source.StartSupport.Id,1,offset+rotation*source.StartSupport.Point,rotation*Vector3.up,.002f);var b=new SupportCap(source.EndSupport.Id,1,offset+rotation*source.EndSupport.Point,rotation*Vector3.up,.002f);
            var request=new ContactSwingRequest(new Pose(offset+rotation*source.Start.position,rotation*source.Start.rotation),new Pose(offset+rotation*source.End.position,rotation*source.End.rotation),source.Box,rotation*source.Up,a,b);
            var original=new ContactSwingPlanner(new Query(),Policy()).Plan(source);var rotated=new ContactSwingPlanner(new Query(),Policy()).Plan(request);Assert.That(rotated.Succeeded,Is.True,rotated.Failure.ToString());
            for(int i=0;i<=100;i++)Assert.That(Vector3.Distance(rotated.Path.Evaluate(i/100f).position,offset+rotation*original.Path.Evaluate(i/100f).position),Is.LessThan(1e-4f));
        }
        [Test]
        public void EveryValidPhaseIncludingJoinNeighbourFloatsStaysOnTheCertifiedPath()
        {
            var result=new ContactSwingPlanner(new Query(),Policy()).Plan(Request());Assert.That(result.Succeeded,Is.True);
            for(int i=0;i<=100000;i++)Assert.DoesNotThrow(()=>result.Path.Evaluate(i/100000f));
            for(int i=0;i<1000;i++){float phase=.75f-i*5.960464477539063e-8f;Assert.DoesNotThrow(()=>result.Path.Evaluate(phase));}
        }
        [Test]
        public void WholeFixedOrientationSweepMustStayInsideTheExplicitContactSlab()
        {
            var plane=Cap(7,0);var good=new SupportedBoxSweep(new BoxSweep(new Vector3(0,.03f,0),new Vector3(0,.2f,0),Vector3.one*.03f,Quaternion.identity),plane);Assert.That(good.RespectsPlane,Is.True);
            var bad=new SupportedBoxSweep(new BoxSweep(new Vector3(0,.02f,0),new Vector3(0,.2f,0),Vector3.one*.03f,Quaternion.identity),plane);Assert.That(bad.RespectsPlane,Is.False);Assert.That(bad.MinimumDistance,Is.LessThan(-.009));
            Assert.Throws<ArgumentException>(()=>new SupportedBoxSweep(default,plane));Assert.Throws<ArgumentException>(()=>new SupportCap(0,1,Vector3.zero,Vector3.up,.002f));Assert.Throws<ArgumentException>(()=>new SupportCap(1,1,Vector3.zero,Vector3.zero,.002f));
        }
        [Test]
        public void UnknownLostOrChangedSupportNeverCertifiesAPath()
        {
            Assert.That(new ContactSwingPlanner(new Query{Lost=true},Policy()).Plan(Request()).Failure,Is.EqualTo(ContactFailure.SupportUnavailable));Assert.That(new ContactSwingPlanner(new Query{Unknown=true},Policy()).Plan(Request()).Succeeded,Is.False);Assert.That(new ContactSwingPlanner(new Query{ChangeOnFinalResolve=true},Policy()).Plan(Request()).Failure,Is.EqualTo(ContactFailure.SupportUnavailable));Assert.That(default(ContactCheck).Succeeded,Is.False);Assert.That(default(ContactSwingResult).Succeeded,Is.False);Assert.That(default(ContactSwingPath).IsValid,Is.False);
        }
        [Test]
        public void ObstacleFailuresIdentifyTheRejectedPhase()
        {
            var release=new ContactSwingPlanner(new Query{BlockContact=true},Policy()).Plan(Request());Assert.That(release.Succeeded,Is.False);Assert.That(release.Phase,Is.EqualTo(ContactPhase.Release));
            var free=new ContactSwingPlanner(new Query{BlockFree=true},Policy()).Plan(Request());Assert.That(free.Succeeded,Is.False);Assert.That(free.Phase,Is.EqualTo(ContactPhase.Transfer));
        }
        [Test]
        public void FloatingEndpointsDeepPenetrationAndPolicyLimitsAreRejected()
        {
            var request=Request();var floating=new ContactSwingRequest(new Pose(request.Start.position+Vector3.up*.02f,request.Start.rotation),request.End,request.Box,request.Up,request.StartSupport,request.EndSupport);Assert.That(new ContactSwingPlanner(new Query(),Policy()).Plan(floating).Failure,Is.EqualTo(ContactFailure.PlaneViolation));
            var limited=new ContactSwingPolicy(new SwingPathPolicy(128,4,.001f,.02f),.02f,.05f,2,.2f,.002f,15);Assert.That(new ContactSwingPlanner(new Query(),limited).Plan(request).Failure,Is.EqualTo(ContactFailure.PolicyLimit));Assert.That(new ContactSwingPlanner(new Query(),Policy()).Plan(default).Failure,Is.EqualTo(ContactFailure.InvalidRequest));Assert.Throws<ArgumentException>(()=>new ContactSwingPlanner(new Query(),default));
        }
    }
}
