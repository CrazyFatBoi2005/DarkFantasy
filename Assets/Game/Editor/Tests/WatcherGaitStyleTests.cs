using DarkFantasy.Locomotion;
using NUnit.Framework;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class WatcherGaitStyleTests
    {
        [TestCase(0,1)] [TestCase(1,1)] [TestCase(0,0)]
        public void CarryMasksReserveArmsWithoutChangingFootCadence(byte left, byte right)
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var baseline=new WatcherStyleMotionSource(rig,WatcherGaitStyle.Default);
                var carrying=new WatcherStyleMotionSource(rig,WatcherGaitStyle.Default);
                for(int i=0;i<180;i++)
                {
                    var pos=new float3(0,0,i/60f);
                    var input=new UHPAGaitInput{RootPosition=pos,RootRotation=quaternion.identity,ActualVelocity=new float3(0,0,1),GroundPoint=pos,GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1};
                    baseline.SetInput(input);input.LeftHandHeld=left;input.RightHandHeld=right;carrying.SetInput(input);
                    var a=new UHPAPoseInput();var b=new UHPAPoseInput();baseline.Fill(ref a,1f/60);carrying.Fill(ref b,1f/60);
                    Assert.That(b.LeftArm.Weight,Is.EqualTo(left==0?1:0));Assert.That(b.RightArm.Weight,Is.EqualTo(right==0?1:0));
                    Assert.That(math.distance(a.LeftLeg.Position,b.LeftLeg.Position),Is.LessThan(.00001f));
                    Assert.That(math.distance(a.PelvisOffset,b.PelvisOffset),Is.LessThan(.00001f));
                    Assert.That(carrying.Phase,Is.EqualTo(baseline.Phase));
                }
            }
            finally{if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }

        [Test]
        public void EightFramePoseKeepsTheRootAndGaitLiveBetweenSamples()
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig = null;
            try
            {
                var anatomy = AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(root.transform, anatomy, out var binding, out _), Is.True);
                rig = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var source = new WatcherStyleMotionSource(rig, WatcherGaitStyle.Default) { PoseFps = 8 };
                var previous = new UHPAPoseInput();
                int changes = 0;
                for (int i = 1; i <= 120; i++)
                {
                    var pos = new float3(0, i / 240f, i / 60f);
                    source.SetInput(new UHPAGaitInput { RootPosition = pos, RootRotation = quaternion.identity,
                        ActualVelocity = new float3(0, 0, 1), GroundPoint = pos, GroundNormal = new float3(0, 1, 0),
                        SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                        HasGroundedSample = 1, Grounded = 1 });
                    var output = new UHPAPoseInput();
                    source.Fill(ref output, 1f / 60);
                    Assert.That(math.distance(pos, output.RootPosition), Is.LessThan(.00001f));
                    Assert.That(output.PelvisOffset.y, Is.GreaterThan(-.25f));
                    if (i > 1 && math.distancesq(previous.LeftLeg.Position, output.LeftLeg.Position) > 1e-8f) changes++;
                    previous = output;
                }
                Assert.That(changes, Is.InRange(12, 16));
            }
            finally { if (rig != null) UHPARigDataRegistry.Release(rig); Object.DestroyImmediate(root); }
        }

        [TestCase(60)]
        [TestCase(1000)]
        public void KneeSmoothingCannotRatchetTheTorsoIntoACrouch(int hz)
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var source=new WatcherStyleMotionSource(rig,AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>("Assets/Game/Art/Watcher/WatcherGait.asset").Style);
                for(int i=0;i<hz*8;i++)
                {
                    var pos=new float3(0,0,i/(float)hz);
                    source.SetInput(new UHPAGaitInput {RootPosition=pos,RootRotation=quaternion.identity,ActualVelocity=new float3(0,0,1),
                        GroundPoint=pos,GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1});
                    var pose=new UHPAPoseInput();source.Fill(ref pose,1f/hz);
                    Assert.That(pose.IsFinite,Is.True);
                    if(i>hz)Assert.That(pose.PelvisOffset.y,Is.GreaterThan(-.15f),"Knee smoothing must not progressively lower the body");
                }
            }
            finally{if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }

        [Test]
        public void SupportBlendAndKneeApproachHaveNoHardChangeAtTheLimit()
        {
            float center=WatcherStyleMotionSource.SmoothSupportCeiling(0,0,.015f);
            float left=WatcherStyleMotionSource.SmoothSupportCeiling(-.0001f,0,.015f);
            float right=WatcherStyleMotionSource.SmoothSupportCeiling(.0001f,0,.015f);
            Assert.That(center,Is.LessThanOrEqualTo(0));
            Assert.That(Mathf.Abs((center-left)-(right-center)),Is.LessThan(.000002f));
            float value=20,previousStep=float.PositiveInfinity;
            for(int i=0;i<30;i++)
            {
                float next=WatcherStyleMotionSource.ExtensionFloor(value,16,300,1f/60);
                float delta=value-next;
                Assert.That(next,Is.GreaterThanOrEqualTo(16));
                Assert.That(delta,Is.GreaterThanOrEqualTo(0));
                Assert.That(delta,Is.LessThanOrEqualTo(previousStep+.00001f));
                Assert.That(delta,Is.LessThanOrEqualTo(5));
                value=next;previousStep=delta;
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void AuthoredWalkTransfersSupportWithoutWaitingForBothFeet(int hz)
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var style=AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>("Assets/Game/Art/Watcher/WatcherGait.asset").Style;
                var source=new WatcherStyleMotionSource(rig,style);
                float dt=1f/hz;var pose=new UHPAPoseInput();
                for(int i=0;i<hz*10;i++)
                {
                    bool moving=i<hz*7;float z=Mathf.Min(i*dt,7);
                    source.SetInput(new UHPAGaitInput {RootPosition=new float3(0,0,z),RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,moving?1:0),GroundPoint=new float3(0,0,z),GroundNormal=new float3(0,1,0),
                        SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1});
                    source.Fill(ref pose,dt);
                    Assert.That(pose.IsFinite,Is.True);
                    if(i>hz*2 && moving)
                        Assert.That(source.GaitOutput.LeftFoot.Planted+source.GaitOutput.RightFoot.Planted,Is.EqualTo(1),
                            "Continuous walking transfers support directly, without a two-foot waiting phase or flight");
                }
                Assert.That(source.GaitOutput.LeftFoot.Planted+source.GaitOutput.RightFoot.Planted,Is.EqualTo(2),
                    "Stopping must still settle onto both feet");
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }

        [Test]
        public void ExistingRollSettingsShortenFlatFootPauseWithoutChangingStepTiming()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                RigBinder.TryBind(root.transform,anatomy,out var binding,out _);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var style=AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>("Assets/Game/Art/Watcher/WatcherGait.asset").Style;
                style.heelRollEnd=.35f;style.toeRollStart=.55f;
                var old=style;old.heelRollEnd=.15f;old.toeRollStart=.7f;
                var before=new WatcherStyleMotionSource(rig,old);var after=new WatcherStyleMotionSource(rig,style);
                int[] longest=new int[2],current=new int[2];var previous=new UHPAFootGaitOutput[2];
                var sources=new[]{before,after};
                for(int i=0;i<600;i++)
                {
                    var input=new UHPAGaitInput {RootPosition=new float3(0,0,i/60f),RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,1),GroundPoint=new float3(0,0,i/60f),GroundNormal=new float3(0,1,0),
                        SupportRotation=quaternion.identity,SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1};
                    for(int j=0;j<2;j++)
                    {
                        sources[j].SetInput(input);var pose=new UHPAPoseInput();sources[j].Fill(ref pose,1f/60);
                        var foot=sources[j].GaitOutput.LeftFoot;
                        bool still=i>120 && foot.Planted!=0 && previous[j].Planted!=0
                            && math.distance(foot.Position,previous[j].Position)<.0001f
                            && Quaternion.Angle(foot.Rotation,previous[j].Rotation)<.05f;
                        current[j]=still?current[j]+1:0;longest[j]=Mathf.Max(longest[j],current[j]);previous[j]=foot;
                    }
                    Assert.That(after.Phase,Is.EqualTo(before.Phase).Within(.00001f));
                }
                TestContext.WriteLine("Stationary stance frames, before="+longest[0]+", after="+longest[1]);
                Assert.That(longest[1],Is.LessThan(longest[0]*.7f));
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }

        [Test]
        public void InvalidControlsBecomeFiniteBoundedSettings()
        {
            var v=WatcherGaitStyle.Default;
            v.stride=float.NaN;v.arms=float.PositiveInfinity;v.elbow=-100;v.headTravel=999;
            var result=WatcherGaitStyle.Sanitize(v);
            Assert.That(result.stride,Is.EqualTo(WatcherGaitStyle.Default.stride));
            Assert.That(result.arms,Is.EqualTo(WatcherGaitStyle.Default.arms));
            Assert.That(result.elbow,Is.EqualTo(5));Assert.That(result.headTravel,Is.EqualTo(.15f));
            var settings=result.ToSettings();
            Assert.That(UHPAGaitValidation.Validate(ref settings),Is.Zero);
        }

        [TestCase(-.2f,.2f,1f)]
        [TestCase(.2f,-.2f,-1f)]
        [TestCase(.1f,.1f,0f)]
        public void ArmCounterSwingTracksActualFeet(float left,float right,float expectedSign)
        {
            Assert.That(math.sign(WatcherStyleMotionSource.CounterSwing(left,right,.4f)),Is.EqualTo(expectedSign));
        }

        [Test]
        public void SavedWatcherStyleStraightensSupportAndArmsCounterstep()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var anatomy=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(root.transform,anatomy,out var binding,out _),Is.True);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var saved=AssetDatabase.LoadAssetAtPath<WatcherGaitProfile>("Assets/Game/Art/Watcher/WatcherGait.asset");
                var source=new WatcherStyleMotionSource(rig,saved.Style);
                var pose=new UHPAPoseInput();float bestExtension=0;int armChecks=0;float previousFlexion=180;
                for(int i=0;i<600;i++)
                {
                    source.SetInput(new UHPAGaitInput {
                        RootPosition=new float3(0,0,i/60f),RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,1),GroundPoint=new float3(0,0,i/60f),
                        GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,
                        SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1 });
                    source.Fill(ref pose,1f/60);
                    Assert.That(pose.IsFinite,Is.True);
                    if(i<90)continue;
                    var output=source.GaitOutput;
                    float3 measuredHip=rig.Body.HipsReference+math.rotate(pose.PelvisRotation,rig.Body.LeftLeg.UpperReference-rig.Body.HipsReference)+pose.PelvisOffset;
                    float flexion=WatcherStyleMotionSource.KneeFlexion(rig.Body.LeftLeg,math.distance(measuredHip,pose.LeftLeg.Position));
                    if(i>91)Assert.That((previousFlexion-flexion)*60,Is.LessThanOrEqualTo(650),"Swing release must remain softer than the original near-straight IK snap");
                    previousFlexion=flexion;
                    if(output.LeftFoot.Planted!=0)
                    {
                        float3 hip=rig.Body.HipsReference+math.rotate(pose.PelvisRotation,rig.Body.LeftLeg.UpperReference-rig.Body.HipsReference)+pose.PelvisOffset;
                        float extension=math.distance(hip,pose.LeftLeg.Position)/rig.Body.LeftLeg.Reach;
                        Assert.That(extension,Is.LessThanOrEqualTo(1.0001f));
                        bestExtension=math.max(bestExtension,extension);
                    }
                    float separation=output.RightFoot.ContactPosition.z-output.LeftFoot.ContactPosition.z;
                    if(math.abs(separation)>.06f)
                    {
                        var carried=math.mul(math.mul(pose.SpineRotation,pose.ChestRotation),pose.PelvisRotation);
                        float l=math.rotate(math.inverse(carried),math.normalize(pose.LeftArm.BendHint)).z;
                        float r=math.rotate(math.inverse(carried),math.normalize(pose.RightArm.BendHint)).z;
                        Assert.That((l-r)*math.sign(separation),Is.GreaterThan(0),"Arm must follow the opposite leading leg");
                        armChecks++;
                    }
                }
                Assert.That(bestExtension,Is.GreaterThan(.985f),"Support leg must approach extension within the cycle");
                Assert.That(armChecks,Is.GreaterThan(100));
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }

        [TestCase(-1)] [TestCase(1)]
        public void WatcherStanceTravelsWithMovingPlatform(int direction)
        {
            var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig = null;
            try
            {
                var anatomy = AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(root.transform, anatomy, out var binding, out _), Is.True);
                rig = UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var source = new WatcherStyleMotionSource(rig, WatcherGaitStyle.Default);
                var input = new UHPAGaitInput {
                    RootRotation=quaternion.identity, GroundNormal=new float3(0,1,0),
                    SupportRotation=quaternion.identity, SupportDeltaRotation=quaternion.identity,
                    HasGroundedSample=1, Grounded=1
                };
                var standing = new UHPAPoseInput();
                source.SetInput(input);
                source.Fill(ref standing, 1f / 60);
                input.SupportId = 1;
                input.HasSupportTransport = 1;
                input.SupportDeltaPosition = new float3(0, direction * .05f, 0);
                for (int frame = 0; frame < 400; frame++)
                {
                    input.RootPosition += input.SupportDeltaPosition;
                    input.GroundPoint = input.SupportPosition = input.RootPosition;
                    source.SetInput(input);
                    var pose = new UHPAPoseInput();
                    source.Fill(ref pose, 1f / 60);
                    Assert.That(pose.PelvisOffset.y, Is.EqualTo(standing.PelvisOffset.y).Within(.06f));
                    Assert.That(pose.LeftLeg.Position.y, Is.EqualTo(standing.LeftLeg.Position.y).Within(.06f));
                    Assert.That(pose.RightLeg.Position.y, Is.EqualTo(standing.RightLeg.Position.y).Within(.06f));
                }
            }
            finally { if (rig != null) UHPARigDataRegistry.Release(rig); Object.DestroyImmediate(root); }
        }

        [Test]
        public void LiveStyleChangesPreservePhaseAndProduceFiniteWatcherPoses()
        {
            var root=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"));
            UHPARigData rig=null;
            try
            {
                var profile=AssetDatabase.LoadAssetAtPath<RigDefinition>("Assets/Game/Art/Watcher/WatcherAnatomy.asset");
                Assert.That(RigBinder.TryBind(root.transform,profile,out var binding,out _),Is.True);
                rig=UHPARigDataRegistry.Acquire(HumanoidMeasurements.Capture(binding));
                var source=new WatcherStyleMotionSource(rig,WatcherGaitStyle.Default);
                var pose=new UHPAPoseInput();
                for(int i=0;i<180;i++)
                {
                    source.SetInput(new UHPAGaitInput {
                        RootPosition=new float3(0,0,i/60f),RootRotation=quaternion.identity,
                        ActualVelocity=new float3(0,0,1),GroundPoint=new float3(0,0,i/60f),
                        GroundNormal=new float3(0,1,0),SupportRotation=quaternion.identity,
                        SupportDeltaRotation=quaternion.identity,HasGroundedSample=1,Grounded=1 });
                    if(i==90)
                    {
                        float phase=source.Phase;var style=WatcherGaitStyle.Default;
                        style.arms=45;style.asymmetry=-.3f;style.shoulderTilt=8;style.lift=.18f;
                        source.SetStyle(style);
                        Assert.That(source.Phase,Is.EqualTo(phase),"A slider must not restart the step");
                    }
                    source.Fill(ref pose,1f/60);
                    Assert.That(pose.IsFinite,Is.True);
                }
            }
            finally {if(rig!=null)UHPARigDataRegistry.Release(rig);Object.DestroyImmediate(root);}
        }
    }
}
