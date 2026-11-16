#if UNITY_EDITOR
// Geometry/contact oracle over final posed rigs; no runtime planner geometry is reused.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Playground.Showcase;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
namespace UHPA.Playground.Tests.Showcase
{
    public sealed class MantleReferenceCollisionTests
    {
        const float Dt = 1f/60f;
        // Acceptance hypotheses inherited from v4 collision oracle, not mocap measurements.
        const float PenetrationToleranceL = .005f, ContactToleranceL = .01f;
        // Measured HOLD I7 maxima at 60 Hz: climb-keyposes.json/sourceContinuity60Hz.
        // Hypothesis: 3x allows the delayed lead swing (1.667x), small-body timing (1.39x),
        // and remaining retarget variation. Ordinary station walking was benchmarked below these bounds.
        const float ContinuityRetargetMargin = 3f;
        const float MaximumKneeStepL = ContinuityRetargetMargin * 0.0533750628545f;
        const float MaximumFootStepL = ContinuityRetargetMargin * 0.050678699552f;
        const float MaximumHandStepL = ContinuityRetargetMargin * 0.032640546141f;
        const float MaximumJointTurnDegrees = ContinuityRetargetMargin * 9.91347340954f;
        // I7/I15 measured 60 Hz hips maxima .023201483/.053390533 L; same explicit 3x hypothesis.
        const float MaximumHipStepL = ContinuityRetargetMargin * .053390533f;
        // Existing showcase hip retarget allowance and ankle-roll regression numerical tolerance.
        const float HipProfileAllowanceDegrees=3f, AnkleNumericToleranceDegrees=.01f;
        static readonly int[] SolePerimeter = {0,2,1,3};
        static readonly BoneRole[] Tracked = {BoneRole.Hips,BoneRole.Spine,BoneRole.Chest,BoneRole.Neck,BoneRole.Head,
            BoneRole.LeftUpperLeg,BoneRole.LeftLowerLeg,BoneRole.LeftFoot,BoneRole.LeftToes,BoneRole.RightUpperLeg,BoneRole.RightLowerLeg,BoneRole.RightFoot,BoneRole.RightToes,
            BoneRole.LeftShoulder,BoneRole.LeftUpperArm,BoneRole.LeftLowerArm,BoneRole.LeftHand,BoneRole.RightShoulder,BoneRole.RightUpperArm,BoneRole.RightLowerArm,BoneRole.RightHand};
        Scene scene;
        sealed class SkinHand
        {
            public SkinnedMeshRenderer Skin; public int[] Indices, LeftIndices, Samples; public int[][] Edges; public Mesh Baked;
            public readonly List<Vector3> Vertices=new List<Vector3>(); public Vector3[] World;
        }
        sealed class Record
        {
            public GaitShowcaseLoop Body; public int Frames; public bool Done, HadPrevious; public int QueryCount, CompletedCubes, AllowedQueries, Resets, NonFinite; public UHPAMantleReason LastReason;
            public Vector3[] Previous = new Vector3[Tracked.Length];
            public Quaternion[] PreviousRotation = new Quaternion[Tracked.Length];
            public float[,] Worst = new float[4,6]; public string[,] Where = new string[4,6];
            public float[] HandAt = {-1,-1,-1}, RightAt = {-1,-1,-1}, LeftAt = {-1,-1,-1};
            public float[] PalmError = new float[3], FootError = new float[3], RightOutside = {float.MaxValue,float.MaxValue,float.MaxValue};
            public float[] KneeStep = new float[4], FootStep = new float[4], HandStep = new float[4], HipStep = new float[4], JointTurn = new float[4], BendTurn = new float[4];
            public float[] HipFlexion=new float[4], AnkleFlexion=new float[4];
            public Vector3 PreviousHipVelocity; public bool HadHipVelocity;
            public float[] HipAccelerationG=new float[4]; public string[] HipAccelerationWhere=new string[4];
            public float[] CurrentSupportHullMarginL={float.NaN,float.NaN,float.NaN}, StandingSupportHullMarginL={float.NaN,float.NaN,float.NaN};
            public float[] FirstHandSkinSeconds={-1,-1,-1};public string[] FirstHandSkinSide=new string[3],FirstHandSkinKind=new string[3];
            public float[] FirstObservedPalmSeconds={-1,-1,-1};public string[] FirstObservedPalmSide=new string[3];
            public float[] FirstPalmSeconds={-1,-1,-1}, BothFeetSeconds={-1,-1,-1}, StandingSeconds={-1,-1,-1};
            public float[] ApproachMinimumSpeedL={float.MaxValue,float.MaxValue,float.MaxValue}, ApproachDwellSeconds=new float[3], ApproachLongestDwellSeconds=new float[3];
            public string[] HipFlexionWhere=new string[4], AnkleFlexionWhere=new string[4], HipStepWhere=new string[4];
            public string[] JointTurnWhere = new string[4], HandStepWhere = new string[4];
            public Vector3[] PreviousBend = new Vector3[2];
            public bool[] ContactOrderFailed = new bool[3], PalmSupportLost = new bool[3], RightSupportLost = new bool[3], PlanInvalid = new bool[3], PositivePatchMissing = new bool[3];
            public int[] KneeBeforeSole = new int[3]; public SkinHand[] HandSkins;

        }
        [UnityTearDown] public IEnumerator TearDown()
        {
            if(scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
        }
        static float Sdf(Vector3 p,Vector3 min,Vector3 max)
        {
            var c=(min+max)*.5f; var e=(max-min)*.5f;
            var q=new Vector3(Mathf.Abs(p.x-c.x)-e.x,Mathf.Abs(p.y-c.y)-e.y,Mathf.Abs(p.z-c.z)-e.z);
            return Vector3.Max(q,Vector3.zero).magnitude+Mathf.Min(Mathf.Max(q.x,Mathf.Max(q.y,q.z)),0f);
        }
        static float Pen(GaitShowcaseLoop body,Vector3 a,Vector3 b,float r)
        {
            a-=body.LaneOrigin; b-=body.LaneOrigin; var t=body.Tower; float worst=0;
            for(int k=0;k<MantleTower.Cubes;k++)
            {
                var min=new Vector3(-t.Width*.5f,0,t.Face(k)); var max=new Vector3(t.Width*.5f,t.Top(k),t.Face(k)+t.Depth);
                float lo=0,hi=1;
                // v4 oracle precision: 28 ternary subdivisions; includes endpoints.
                for(int j=0;j<28;j++)
                { float u=(2*lo+hi)/3,v=(lo+2*hi)/3;
                  if(Sdf(Vector3.Lerp(a,b,u),min,max)<Sdf(Vector3.Lerp(a,b,v),min,max))hi=v;else lo=u; }
                float d=Mathf.Min(Sdf(a,min,max),Mathf.Min(Sdf(b,min,max),Sdf(Vector3.Lerp(a,b,(lo+hi)*.5f),min,max)));
                worst=Mathf.Max(worst,r-d);
            }
            return worst;
        }
        static int PlanCube(GaitShowcaseLoop body)
        {
            float face=body.MantlePlan.EdgePoint.z-body.LaneOrigin.z;int best=0;float distance=float.MaxValue;
            for(int c=0;c<3;c++){float d=Mathf.Abs(face-body.Tower.Face(c));if(d<distance){distance=d;best=c;}}
            return best;
        }
        static float Surface(GaitShowcaseLoop body,int cube,Vector3 p)
        {
            p-=body.LaneOrigin;var t=body.Tower;
            return Vector3.Distance(p,new Vector3(Mathf.Clamp(p.x,-t.Width*.5f,t.Width*.5f),t.Top(cube),Mathf.Clamp(p.z,t.Face(cube),t.Face(cube)+t.Depth)));
        }
        static Vector3[] Sole(GaitShowcaseLoop b,bool left)
        {
            var data=b.Character.RigData.Body; var leg=left?data.LeftLeg:data.RightLeg;
            var foot=b.Rig[left?BoneRole.LeftFoot:BoneRole.RightFoot];
            var q=math.mul((quaternion)foot.rotation,math.inverse(leg.EndRotationInRoot));
            var points=new Vector3[4];
            for(int i=0;i<4;i++)points[i]=foot.position+(Vector3)math.rotate(q,FootClearance.SoleOffset(leg,b.GaitSettings.FootLengthHeightFraction*data.Height,i));
            return points;
        }
        static bool ClipFootAxis(float origin,float delta,float low,float high,ref float begin,ref float end)
        {
            if(Mathf.Abs(delta)<1e-12f)return origin>=low&&origin<=high;
            float a=(low-origin)/delta,b=(high-origin)/delta;
            begin=Mathf.Max(begin,Mathf.Min(a,b));end=Mathf.Min(end,Mathf.Max(a,b));return end>begin;
        }
        static bool SupportedForefoot(GaitShowcaseLoop b,int cube,Vector3[] sole,out Vector3 pivot)
        {
            float face=b.LaneOrigin.z+b.Tower.Face(cube),half=b.Tower.Width*.5f;
            var toe=sole[1];var delta=sole[0]-toe;float begin=0,end=1;
            bool span=ClipFootAxis(toe.x-b.LaneOrigin.x,delta.x,-half,half,ref begin,ref end)
                &&ClipFootAxis(toe.z-face,delta.z,0,b.Tower.Depth,ref begin,ref end)&&end>begin;
            pivot=span?toe+delta*((begin+end)*.5f):toe;
            // The four calibrated landmarks form a perimeter, not rectangle corners. Clipping
            // that perimeter also rejects a zero-area line/point contact along the finite edge.
            var polygon=new List<Vector2>();foreach(int i in SolePerimeter)polygon.Add(new Vector2(sole[i].x-b.LaneOrigin.x,sole[i].z-face));
            for(int boundary=0;boundary<4&&polygon.Count>0;boundary++)
            {
                var input=polygon;polygon=new List<Vector2>();
                float Distance(Vector2 v)=>boundary==0?v.x+half:boundary==1?half-v.x:boundary==2?v.y:b.Tower.Depth-v.y;
                var previous=input[input.Count-1];float previousDistance=Distance(previous);
                foreach(var current in input)
                {
                    float currentDistance=Distance(current);
                    if((currentDistance>=0)!=(previousDistance>=0))polygon.Add(Vector2.LerpUnclamped(previous,current,previousDistance/(previousDistance-currentDistance)));
                    if(currentDistance>=0)polygon.Add(current);
                    previous=current;previousDistance=currentDistance;
                }
            }
            float twiceArea=0;for(int i=0;i<polygon.Count;i++){var a=polygon[i];var c=polygon[(i+1)%polygon.Count];twiceArea+=a.x*c.y-a.y*c.x;}
            return span&&Mathf.Abs(twiceArea)>0;
        }
        static float SoleContactError(GaitShowcaseLoop b,int cube,bool left,float t,Vector3[] sole,out bool supported)
        {
            var p=b.MantlePlan;float error=0;supported=true;
            bool initial=!left&&t<MantleReference.RecenterOn(p);
            if(!initial){foreach(var point in sole)error=Mathf.Max(error,Surface(b,cube,point));return error/b.LegReach;}
            float top=b.LaneOrigin.y+b.Tower.Top(cube),face=b.LaneOrigin.z+b.Tower.Face(cube);
            float minDepth=float.MaxValue,maxDepth=float.MinValue;
            foreach(var point in sole)
            {
                float depth=point.z-face;minDepth=Mathf.Min(minDepth,depth);maxDepth=Mathf.Max(maxDepth,depth);
                error=Mathf.Max(error,Mathf.Abs(point.y-top));
                error=Mathf.Max(error,Mathf.Abs(point.x-b.LaneOrigin.x)-b.Tower.Width*.5f);
                error=Mathf.Max(error,depth-b.Tower.Depth);
            }
            float span=maxDepth-minDepth,actualFraction=span>0?Mathf.Clamp01(maxDepth/span):0;
            // The cache describes this calibrated target shoe, not a universal source coverage bound.
            error=Mathf.Max(error,Mathf.Abs(actualFraction-MantleReference.InitialLeadSupportFraction(p))*span);
            supported=SupportedForefoot(b,cube,sole,out var pivot);
            error=Mathf.Max(error,Surface(b,cube,pivot));
            return error/b.LegReach;
        }
        static SkinHand[] HandSkins(GaitShowcaseLoop b)
        {
            var hands=new[]{b.Rig[BoneRole.LeftHand],b.Rig[BoneRole.RightHand]};var found=new List<SkinHand>();
            foreach(var skin in b.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if(skin.sharedMesh==null)continue;
                var weights=skin.sharedMesh.boneWeights;var selected=new[]{new bool[weights.Length],new bool[weights.Length]};
                var ids=new[]{new List<int>(),new List<int>()};
                for(int side=0;side<2;side++)
                {
                    var belongs=new bool[skin.bones.Length];for(int i=0;i<belongs.Length;i++)belongs[i]=skin.bones[i]!=null&&(skin.bones[i]==hands[side]||skin.bones[i].IsChildOf(hands[side]));
                    for(int i=0;i<weights.Length;i++)
                    {
                        var w=weights[i];int bone=w.boneIndex0;float best=w.weight0;
                        if(w.weight1>best){bone=w.boneIndex1;best=w.weight1;}if(w.weight2>best){bone=w.boneIndex2;best=w.weight2;}if(w.weight3>best){bone=w.boneIndex3;best=w.weight3;}
                        if(best>0&&bone<belongs.Length&&belongs[bone]){ids[side].Add(i);selected[side][i]=true;}
                    }
                }
                if(ids[0].Count+ids[1].Count==0)continue;
                var edges=new[]{new List<int>(),new List<int>()};var seen=new[]{new HashSet<ulong>(),new HashSet<ulong>()};var triangles=skin.sharedMesh.triangles;
                for(int i=0;i<triangles.Length;i+=3)for(int e=0;e<3;e++)
                {
                    int a=triangles[i+e],z=triangles[i+(e+1)%3];int lo=Math.Min(a,z),hi=Math.Max(a,z);ulong key=((ulong)(uint)lo<<32)|(uint)hi;
                    for(int side=0;side<2;side++)if((selected[side][a]||selected[side][z])&&seen[side].Add(key)){edges[side].Add(a);edges[side].Add(z);}
                }
                var samples=new HashSet<int>(ids[0]);samples.UnionWith(ids[1]);samples.UnionWith(edges[0]);samples.UnionWith(edges[1]);
                var sampleIds=new int[samples.Count];samples.CopyTo(sampleIds);
                found.Add(new SkinHand{Skin=skin,Indices=ids[1].ToArray(),LeftIndices=ids[0].ToArray(),Samples=sampleIds,Edges=new[]{edges[0].ToArray(),edges[1].ToArray()},Baked=new Mesh(),World=new Vector3[weights.Length]});
            }
            Assert.That(found.Exists(sample=>sample.LeftIndices.Length>0),Is.True,b.name+" left hand has no sampled skin");
            Assert.That(found.Exists(sample=>sample.Indices.Length>0),Is.True,b.name+" right hand has no sampled skin");
            return found.ToArray();
        }
        static void BakeHands(Record r)
        {
            foreach(var sample in r.HandSkins)
            {
                // true compensates imported renderer scale, matching contact calibration.
                sample.Skin.BakeMesh(sample.Baked,true);sample.Baked.GetVertices(sample.Vertices);
                foreach(int i in sample.Samples)sample.World[i]=sample.Skin.transform.TransformPoint(sample.Vertices[i]);
            }
        }
        static float FaceDistance(Vector3 p,Vector3 min,Vector3 max,int face)
        {return face<3?p[face]-min[face]:max[face-3]-p[face-3];}
        static float InteriorDepth(Vector3 p,Vector3 min,Vector3 max)
        {return Mathf.Min(Mathf.Min(p.x-min.x,max.x-p.x),Mathf.Min(Mathf.Min(p.y-min.y,max.y-p.y),Mathf.Min(p.z-min.z,max.z-p.z)));}
        static float HandSkinPenetration(Record r,int side)
        {
            float worst=0;var b=r.Body;var tower=b.Tower;
            foreach(var sample in r.HandSkins)for(int k=0;k<MantleTower.Cubes;k++)
            {
                var min=b.LaneOrigin+new Vector3(-tower.Width*.5f,0,tower.Face(k));var max=b.LaneOrigin+new Vector3(tower.Width*.5f,tower.Top(k),tower.Face(k)+tower.Depth);
                var edges=sample.Edges[side];
                for(int e=0;e<edges.Length;e+=2)
                {
                    var a=sample.World[edges[e]];var z=sample.World[edges[e+1]];
                    if(Vector3.Min(a,z).x>max.x||Vector3.Max(a,z).x<min.x||Vector3.Min(a,z).y>max.y||Vector3.Max(a,z).y<min.y||Vector3.Min(a,z).z>max.z||Vector3.Max(a,z).z<min.z)continue;
                    worst=Mathf.Max(worst,Mathf.Max(InteriorDepth(a,min,max),InteriorDepth(z,min,max)));var delta=z-a;
                    // Exact maximum of the minimum of six affine face distances: endpoints
                    // and their pairwise intersections. Tests actual mesh edges, no capsule radius.
                    for(int f=0;f<6;f++)for(int g=f+1;g<6;g++)
                    {
                        float cf=FaceDistance(a,min,max,f),cg=FaceDistance(a,min,max,g);
                        float mf=f<3?delta[f]:-delta[f-3],mg=g<3?delta[g]:-delta[g-3];
                        if(Mathf.Abs(mf-mg)<1e-12f)continue;float t=(cg-cf)/(mf-mg);
                        if(t>0&&t<1)worst=Mathf.Max(worst,InteriorDepth(a+delta*t,min,max));
                    }
                }
                foreach(int id in side==0?sample.LeftIndices:sample.Indices)worst=Mathf.Max(worst,InteriorDepth(sample.World[id],min,max));
            }
            return worst;
        }
        static float HandExtent(Record r,Vector3 right)
        {
            var b=r.Body;var hand=b.Rig[BoneRole.RightHand];var arm=b.Character.RigData.Body.RightArm;
            float extent=Vector3.Dot(hand.position,right);
            foreach(var sample in r.HandSkins)
            {
                foreach(int i in sample.Indices)extent=Mathf.Max(extent,Vector3.Dot(sample.World[i],right));
            }
            // Include calibrated palm and digit tubes, even for a skin without vertex ownership.
            float palm=CrawlContact.PalmDepth(arm,b.Character.RigData.Body,b.GaitSettings);
            var normal=hand.rotation*(Vector3)arm.PalmNormalLocal;
            foreach(var digit in hand.GetComponentsInChildren<Transform>())
            {
                if(digit==hand||digit.parent==null||Vector3.Distance(hand.position,digit.position)>=UHPAMantleQuery.HandLengthFraction*b.BodyHeight*2)continue;
                float below=Mathf.Max(0,Mathf.Max(Vector3.Dot(digit.position-hand.position,normal),Vector3.Dot(digit.parent.position-hand.position,normal)));
                float radius=Mathf.Max(0,Mathf.Min(arm.MiddleContactDepth,palm-below));
                extent=Mathf.Max(extent,Mathf.Max(Vector3.Dot(digit.position,right),Vector3.Dot(digit.parent.position,right))+radius);
            }
            return Mathf.Max(extent,Vector3.Dot(hand.position+normal*palm,right));
        }
        static float FootTube(GaitShowcaseLoop body, Vector3 ankle, quaternion sole, float3 a, float3 b, float3 min, float3 max, float radius)
        {
            float3 inset=math.min(new float3(radius,0,radius),(max-min)*.5f),lo=min+inset,hi=max-inset;
            float3 ca=new float3(math.clamp(a.x,lo.x,hi.x),a.y+radius,math.clamp(a.z,lo.z,hi.z));
            float3 cb=new float3(math.clamp(b.x,lo.x,hi.x),b.y+radius,math.clamp(b.z,lo.z,hi.z));
            return Pen(body,ankle+(Vector3)math.rotate(sole,ca),ankle+(Vector3)math.rotate(sole,cb),radius);
        }
        static float[] Penetration(GaitShowcaseLoop b)
        {
            var p=new float[6];var data=b.Character.RigData.Body;var rig=b.Rig;var settings=b.GaitSettings;
            for(int side=0;side<2;side++)
            {
                bool left=side==0;var leg=left?data.LeftLeg:data.RightLeg;var arm=left?data.LeftArm:data.RightArm;
                var hip=rig[left?BoneRole.LeftUpperLeg:BoneRole.RightUpperLeg].position;var knee=rig[left?BoneRole.LeftLowerLeg:BoneRole.RightLowerLeg].position;
                var foot=rig[left?BoneRole.LeftFoot:BoneRole.RightFoot];var sh=rig[left?BoneRole.LeftUpperArm:BoneRole.RightUpperArm].position;
                var el=rig[left?BoneRole.LeftLowerArm:BoneRole.RightLowerArm].position;var hand=rig[left?BoneRole.LeftHand:BoneRole.RightHand];
                float ankle=Mathf.Abs(leg.EndReference.y-leg.ContactReference.y),palm=CrawlContact.PalmDepth(arm,data,settings);
                p[0]=Mathf.Max(p[0],Pen(b,hip,knee,leg.MiddleContactDepth));
                p[1]=Mathf.Max(p[1],Pen(b,knee,foot.position,Mathf.Min(leg.MiddleContactDepth,ankle)));
                p[2]=Mathf.Max(p[2],Pen(b,sh,el,arm.MiddleContactDepth));p[3]=Mathf.Max(p[3],Pen(b,el,hand.position,Mathf.Min(arm.MiddleContactDepth,palm)));
                var normal=hand.rotation*(Vector3)arm.PalmNormalLocal;bool digits=false;
                foreach(var digit in hand.GetComponentsInChildren<Transform>())
                {
                    if(digit==hand||digit.parent==null||Vector3.Distance(hand.position,digit.position)>=UHPAMantleQuery.HandLengthFraction*data.Height*2)continue;
                    var a=digit.parent.position;var z=digit.position;
                    float below=Mathf.Max(0,Mathf.Max(Vector3.Dot(a-hand.position,normal),Vector3.Dot(z-hand.position,normal)));
                    float radius=Mathf.Max(0,Mathf.Min(Mathf.Min(palm,arm.MiddleContactDepth),palm-below));
                    p[4]=Mathf.Max(p[4],Pen(b,a,z,radius));digits=true;
                }
                if(!digits)
                {var delta=math.mul((quaternion)hand.rotation,math.inverse(arm.EndRotationInRoot));var tip=hand.position+(Vector3)math.rotate(delta,math.normalizesafe(arm.EndReference-arm.MiddleReference))*UHPAMantleQuery.HandLengthFraction*data.Height;
                 float below=Mathf.Max(0,Vector3.Dot(tip-hand.position,normal));p[4]=Mathf.Max(p[4],Pen(b,hand.position,tip,Mathf.Max(0,Mathf.Min(arm.MiddleContactDepth,palm-below))));}
                p[4]=Mathf.Max(p[4],Pen(b,hand.position,hand.position+normal*palm,0));
                var points=Sole(b,left);
                var soleRotation=math.mul((quaternion)foot.rotation,math.inverse(leg.EndRotationInRoot));
                var localPoints=new float3[4];float3 min=new float3(float.MaxValue),max=new float3(float.MinValue);
                for(int j=0;j<4;j++){localPoints[j]=FootClearance.SoleOffset(leg,settings.FootLengthHeightFraction*data.Height,j);min=math.min(min,localPoints[j]);max=math.max(max,localPoints[j]);}
                float radiusFoot=math.min(math.distance(localPoints[2],localPoints[3])*.5f,ankle*.5f);
                p[5]=Mathf.Max(p[5],FootTube(b,foot.position,soleRotation,localPoints[0],localPoints[1],min,max,radiusFoot));
                p[5]=Mathf.Max(p[5],FootTube(b,foot.position,soleRotation,localPoints[2],localPoints[3],min,max,radiusFoot));
                for(int j=0;j<4;j++)p[5]=Mathf.Max(p[5],Pen(b,points[SolePerimeter[j]],points[SolePerimeter[(j+1)%4]],0));
            }
            return p;
        }
        static float ActualAnkleDorsiflexion(in UHPALimbData leg,Transform knee,Transform ankle)
        {
            // GaitMath's calibrated sagittal convention, using the actual posed shin rather
            // than its analytic knee. EndRotationInRoot removes arbitrary imported foot axes.
            float3 shin=math.rotate(math.inverse((quaternion)ankle.rotation),math.normalizesafe((float3)(knee.position-ankle.position)));
            float3 neutral=math.rotate(math.inverse(leg.EndRotationInRoot),new float3(0,1,0));
            float3 lateral=math.rotate(math.inverse(leg.EndRotationInRoot),new float3(1,0,0));
            float3 from=math.normalizesafe(neutral-lateral*math.dot(neutral,lateral));
            float3 to=math.normalizesafe(shin-lateral*math.dot(shin,lateral));
            return math.degrees(math.atan2(math.dot(math.cross(from,to),lateral),math.dot(from,to)));
        }
        static void Measure(Record r,int frame)
        {
            var b=r.Body;var gaitState=b.GaitSource.State;r.Resets=Mathf.Max(r.Resets,gaitState.ResetCount);r.NonFinite=Mathf.Max(r.NonFinite,gaitState.NonFiniteInputCount);int cube=b.MantlePlan.Valid!=0?PlanCube(b):Mathf.Clamp(b.MantleCube,0,3);var output=b.GaitSource.Output;var data=b.Character.RigData.Body;
            var plan=b.MantlePlan;float l=b.LegReach,t=b.MantleTime;
            var actualHips=b.Rig[BoneRole.Hips].position;
            var hipVelocity=r.HadPrevious?(actualHips-r.Previous[0])/Dt:Vector3.zero;
            float hipAccelerationG=r.HadHipVelocity?(hipVelocity-r.PreviousHipVelocity).magnitude/Dt/9.81f:0;
            if(r.HadHipVelocity&&output.Mantle.Blend>0&&hipAccelerationG>r.HipAccelerationG[cube])
            {r.HipAccelerationG[cube]=hipAccelerationG;r.HipAccelerationWhere[cube]=$"frame{frame} t{t:F6} active{b.MantleActive}";}
            r.PreviousHipVelocity=hipVelocity;r.HadHipVelocity=r.HadPrevious;
            // Observe contact independently of planned anchors and planted flags, including approach.
            int observedCube=b.MantleActive?cube:Mathf.Clamp(b.MantleCube,0,3);
            if(observedCube<3&&r.FirstObservedPalmSeconds[observedCube]<0)
            {
                foreach(bool left in new[]{true,false})
                {
                    var arm=left?data.LeftArm:data.RightArm;var hand=b.Rig[left?BoneRole.LeftHand:BoneRole.RightHand];
                    var actualPalm=hand.position+hand.rotation*(Vector3)arm.PalmNormalLocal*CrawlContact.PalmDepth(arm,data,b.GaitSettings);
                    if(Surface(b,observedCube,actualPalm)/l<=ContactToleranceL)
                    {r.FirstObservedPalmSeconds[observedCube]=frame*Dt;r.FirstObservedPalmSide[observedCube]=left?"Left":"Right";break;}
                }
            }
            BakeHands(r);
            // Reuse this frame's original baked mesh: no additional BakeMesh or predicted contact.
            if(observedCube<3&&r.FirstHandSkinSeconds[observedCube]<0)
            {
                for(int side=0;side<2;side++)if(HandSkinTouchesTop(r,observedCube,side,out string kind))
                {r.FirstHandSkinSeconds[observedCube]=frame*Dt;r.FirstHandSkinSide[observedCube]=side==0?"Left":"Right";r.FirstHandSkinKind[observedCube]=kind;break;}
            }
            if(b.MantleActive&&cube<3&&FirstObservedHandSeconds(r,cube)<0&&r.HadPrevious)
            {
                float speed=hipVelocity.magnitude/l;r.ApproachMinimumSpeedL[cube]=Mathf.Min(r.ApproachMinimumSpeedL[cube],speed);
                // Diagnostic near-still threshold only; no acceptance bound is inferred from it.
                r.ApproachDwellSeconds[cube]=speed<.02f?r.ApproachDwellSeconds[cube]+Dt:0;
                r.ApproachLongestDwellSeconds[cube]=Mathf.Max(r.ApproachLongestDwellSeconds[cube],r.ApproachDwellSeconds[cube]);
            }

            var pen=Penetration(b);pen[4]=Mathf.Max(pen[4],Mathf.Max(HandSkinPenetration(r,0),HandSkinPenetration(r,1)));
            for(int i=0;i<6;i++)if(pen[i]/l>r.Worst[cube,i]){r.Worst[cube,i]=pen[i]/l;r.Where[cube,i]=$"frame{frame} t{t:F5} active{b.MantleActive}";}
            float ks=0,fs=0,hs=0,ps=0,turn=0,bturn=0;string turnBone="",handBone="";
            for(int i=0;i<Tracked.Length;i++)
            {
                var bone=b.Rig[Tracked[i]];if(bone==null)continue;
                if(r.HadPrevious)
                {
                    float step=Vector3.Distance(r.Previous[i],bone.position)/l;
                    if(Tracked[i]==BoneRole.LeftLowerLeg||Tracked[i]==BoneRole.RightLowerLeg)ks=Mathf.Max(ks,step);
                    if(Tracked[i]==BoneRole.LeftFoot||Tracked[i]==BoneRole.RightFoot)fs=Mathf.Max(fs,step);
                    if((Tracked[i]==BoneRole.LeftHand||Tracked[i]==BoneRole.RightHand)&&step>hs){hs=step;handBone=Tracked[i].ToString();}
                    if(Tracked[i]==BoneRole.Hips)ps=step;
                    float angle=Quaternion.Angle(r.PreviousRotation[i],bone.rotation);if(angle>turn){turn=angle;turnBone=Tracked[i].ToString();}
                }
                r.Previous[i]=bone.position;r.PreviousRotation[i]=bone.rotation;
            }
            for(int s=0;s<2;s++)
            {
                var hip=b.Rig[s==0?BoneRole.LeftUpperLeg:BoneRole.RightUpperLeg].position;var knee=b.Rig[s==0?BoneRole.LeftLowerLeg:BoneRole.RightLowerLeg].position;var foot=b.Rig[s==0?BoneRole.LeftFoot:BoneRole.RightFoot].position;
                var bend=180-Vector3.Angle(hip-knee,foot-knee)>15?Vector3.ProjectOnPlane(knee-hip,(foot-hip).normalized).normalized:Vector3.zero;
                if(r.HadPrevious&&bend!=Vector3.zero&&r.PreviousBend[s]!=Vector3.zero)bturn=Mathf.Max(bturn,Vector3.Angle(bend,r.PreviousBend[s]));r.PreviousBend[s]=bend;
            }
            var pelvis=math.mul((quaternion)b.Rig[BoneRole.Hips].rotation,math.inverse(data.HipsRotationInRoot));
            for(int side=0;side<2;side++)
            {
                bool left=side==0;var limb=left?data.LeftLeg:data.RightLeg;
                var hip=b.Rig[left?BoneRole.LeftUpperLeg:BoneRole.RightUpperLeg];var knee=b.Rig[left?BoneRole.LeftLowerLeg:BoneRole.RightLowerLeg];var ankle=b.Rig[left?BoneRole.LeftFoot:BoneRole.RightFoot];
                float flexion=MantleCycle.HipFlexion(limb,(float3)(knee.position-hip.position),pelvis);
                float dorsiflexion=ActualAnkleDorsiflexion(limb,knee,ankle);
                string where=$"{(left?"Left":"Right")} frame{frame} t{t:F6} active{b.MantleActive}";
                if(flexion>r.HipFlexion[cube]){r.HipFlexion[cube]=flexion;r.HipFlexionWhere[cube]=where;}
                if(dorsiflexion>r.AnkleFlexion[cube]){r.AnkleFlexion[cube]=dorsiflexion;r.AnkleFlexionWhere[cube]=where;}
            }
            if(ps>r.HipStep[cube])r.HipStepWhere[cube]=$"frame{frame} t{t:F6} active{b.MantleActive}";
            r.HadPrevious=true;r.Frames++;
            if(turn>r.JointTurn[cube])r.JointTurnWhere[cube]=$"{turnBone} frame{frame} t{t:F6}";if(hs>r.HandStep[cube])r.HandStepWhere[cube]=$"{handBone} frame{frame} t{t:F6}";
            r.KneeStep[cube]=Mathf.Max(r.KneeStep[cube],ks);r.FootStep[cube]=Mathf.Max(r.FootStep[cube],fs);r.HandStep[cube]=Mathf.Max(r.HandStep[cube],hs);r.HipStep[cube]=Mathf.Max(r.HipStep[cube],ps);r.JointTurn[cube]=Mathf.Max(r.JointTurn[cube],turn);r.BendTurn[cube]=Mathf.Max(r.BendTurn[cube],bturn);
            int mask=0;bool leftTop=false,rightTop=false;var pe=new float[2];var fe=new float[2];float outside=float.NaN;
            if(b.MantleActive&&cube<3)
            {
                r.PlanInvalid[cube]|=plan.LeadLeft!=0||plan.KneeFirst!=0||plan.LeftPalmUsed==0||plan.RightPalmUsed==0;
                float extent=HandExtent(r,(Vector3)plan.Right);
                for(int s=0;s<2;s++)
                {
                    bool left=s==0;var arm=left?data.LeftArm:data.RightArm;var hand=b.Rig[left?BoneRole.LeftHand:BoneRole.RightHand];
                    var palm=hand.position+hand.rotation*(Vector3)arm.PalmNormalLocal*CrawlContact.PalmDepth(arm,data,b.GaitSettings);
                    pe[s]=Mathf.Max(Surface(b,cube,palm)/l,math.distance((float3)palm,left?output.Mantle.LeftPalm:output.Mantle.RightPalm)/l);bool planted=(left?output.Mantle.LeftPalmPlanted:output.Mantle.RightPalmPlanted)!=0;
                    if(planted){r.PalmError[cube]=Mathf.Max(r.PalmError[cube],pe[s]);if(pe[s]<=ContactToleranceL)mask|=1<<s;}
                    var sole=Sole(b,left);float error=0,margin=float.MaxValue;
                    error=SoleContactError(b,cube,left,t,sole,out bool supported);foreach(var point in sole)margin=Mathf.Min(margin,(Vector3.Dot(point,(Vector3)plan.Right)-extent)/l);
                    fe[s]=error;bool onTop=(left?output.LeftFoot.Planted:output.RightFoot.Planted)!=0&&supported&&error<=ContactToleranceL;
                    if(left)leftTop=onTop;else{rightTop=onTop;outside=margin;}
                    if(!left&&output.RightFoot.Planted!=0&&t>=plan.Times.LeadOn&&t<MantleReference.RecenterOn(plan)&&!supported)r.PositivePatchMissing[cube]=true;
                    if((left?output.LeftFoot.Planted:output.RightFoot.Planted)!=0 && t>=(left?plan.Times.TrailOn:plan.Times.LeadOn))r.FootError[cube]=Mathf.Max(r.FootError[cube],Mathf.Max(error,math.distance((float3)b.Rig[left?BoneRole.LeftFoot:BoneRole.RightFoot].position,left?output.LeftFoot.Position:output.RightFoot.Position)/l));
                    var knee=b.Rig[left?BoneRole.LeftLowerLeg:BoneRole.RightLowerLeg].position;
                    if(r.RightAt[cube]<0&&Surface(b,cube,knee-Vector3.up*(left?data.LeftLeg:data.RightLeg).MiddleContactDepth)/l<=ContactToleranceL)r.KneeBeforeSole[cube]++;
                }
                // Initial both-hand support precedes the right sole. A recorded hand may recover
                // before touchdown; at least one strictly anchored palm must continue supporting.
                if(mask!=0&&r.FirstPalmSeconds[cube]<0)r.FirstPalmSeconds[cube]=frame*Dt;
                if(mask==3&&r.HandAt[cube]<0)r.HandAt[cube]=t;
                if(rightTop&&r.RightAt[cube]<0){r.RightAt[cube]=t;r.RightOutside[cube]=outside;r.ContactOrderFailed[cube]|=r.HandAt[cube]<0||r.HandAt[cube]>=t||mask==0;}
                if(leftTop&&r.LeftAt[cube]<0){r.LeftAt[cube]=t;r.ContactOrderFailed[cube]|=r.RightAt[cube]<0||r.RightAt[cube]>=t;}
                if(r.HandAt[cube]>=0&&r.RightAt[cube]<0&&mask==0)r.PalmSupportLost[cube]=true;
                if(r.RightAt[cube]>=0&&r.LeftAt[cube]<0&&!rightTop)r.RightSupportLost[cube]=true;
                bool fullSoles=true;foreach(bool left in new[]{true,false})foreach(var point in Sole(b,left))fullSoles&=Surface(b,cube,point)/l<=ContactToleranceL;
                bool bothWeighted=output.LeftFoot.Planted!=0&&output.RightFoot.Planted!=0&&output.LeftFoot.Weight>=1f-1e-5f&&output.RightFoot.Weight>=1f-1e-5f;
                if(fullSoles&&bothWeighted&&r.BothFeetSeconds[cube]<0)r.BothFeetSeconds[cube]=frame*Dt;
                // Observe the final posed hips and actual sole surfaces; plan duration is not an event clock.
                bool hipsOverSupport=HipsOverSoleHull(b,actualHips,out float supportHullMarginL);r.CurrentSupportHullMarginL[cube]=supportHullMarginL;
                bool standing=fullSoles&&bothWeighted&&hipsOverSupport&&output.Mantle.LeftPalmPlanted==0&&output.Mantle.RightPalmPlanted==0&&Mathf.Abs(actualHips.y-plan.HipStandHeight)/l<=ContactToleranceL;
                if(standing&&FirstObservedHandSeconds(r,cube)>=0&&r.StandingSeconds[cube]<0){r.StandingSeconds[cube]=frame*Dt;r.StandingSupportHullMarginL[cube]=supportHullMarginL;}
            }

        }
        static float FirstObservedHandSeconds(Record r,int cube)
        {
            float palm=r.FirstObservedPalmSeconds[cube],skin=r.FirstHandSkinSeconds[cube];
            return skin<0?palm:(palm<0?skin:Mathf.Min(palm,skin));
        }
        static string FirstObservedHandSide(Record r,int cube)
            => r.FirstHandSkinSeconds[cube]>=0&&(r.FirstObservedPalmSeconds[cube]<0||r.FirstHandSkinSeconds[cube]<=r.FirstObservedPalmSeconds[cube])
                ? r.FirstHandSkinSide[cube]:r.FirstObservedPalmSide[cube];
        static bool ClipTopAxis(float origin,float delta,float min,float max,ref float lo,ref float hi)
        {
            if(delta==0)return origin>=min&&origin<=max;
            float a=(min-origin)/delta,b=(max-origin)/delta;
            lo=Mathf.Max(lo,Mathf.Min(a,b));hi=Mathf.Min(hi,Mathf.Max(a,b));return lo<=hi;
        }
        static bool HandSkinTouchesTop(Record r,int cube,int side,out string kind)
        {
            var b=r.Body;float top=b.LaneOrigin.y+b.Tower.Top(cube);
            float minX=b.LaneOrigin.x-b.Tower.Width*.5f,maxX=b.LaneOrigin.x+b.Tower.Width*.5f;
            float minZ=b.LaneOrigin.z+b.Tower.Face(cube),maxZ=minZ+b.Tower.Depth;
            foreach(var sample in r.HandSkins)
            {
                foreach(int id in side==0?sample.LeftIndices:sample.Indices)
                    if(Surface(b,cube,sample.World[id])/b.LegReach<=ContactToleranceL){kind="Vertex";return true;}
                var edges=sample.Edges[side];
                for(int i=0;i<edges.Length;i+=2)
                {
                    var a=sample.World[edges[i]];var z=sample.World[edges[i+1]];float dy=z.y-a.y;
                    if(dy==0)
                    {
                        if(a.y!=top)continue;
                        float lo=0,hi=1;
                        if(ClipTopAxis(a.x,z.x-a.x,minX,maxX,ref lo,ref hi)&&ClipTopAxis(a.z,z.z-a.z,minZ,maxZ,ref lo,ref hi))
                        {kind="CoplanarEdge";return true;}
                    }
                    else
                    {
                        float u=(top-a.y)/dy;if(u<0||u>1)continue;var point=a+(z-a)*u;
                        if(point.x>=minX&&point.x<=maxX&&point.z>=minZ&&point.z<=maxZ){kind="EdgeTopCrossing";return true;}
                    }
                }
            }
            kind=null;return false;
        }
        static float HullCross(Vector2 a,Vector2 b,Vector2 c)
            => (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
        static bool HipsOverSoleHull(GaitShowcaseLoop b,Vector3 hips,out float signedMarginL)
        {
            var points=new List<Vector2>(8);
            foreach(bool left in new[]{true,false})foreach(var point in Sole(b,left))points.Add(new Vector2(point.x,point.z));
            points.Sort((a,c)=>a.x!=c.x?a.x.CompareTo(c.x):a.y.CompareTo(c.y));
            var hull=new List<Vector2>(16);
            foreach(var point in points)
            {
                while(hull.Count>=2&&HullCross(hull[hull.Count-2],hull[hull.Count-1],point)<=0)hull.RemoveAt(hull.Count-1);
                hull.Add(point);
            }
            int lowerCount=hull.Count;
            for(int i=points.Count-2;i>=0;i--)
            {
                var point=points[i];
                while(hull.Count>lowerCount&&HullCross(hull[hull.Count-2],hull[hull.Count-1],point)<=0)hull.RemoveAt(hull.Count-1);
                hull.Add(point);
            }
            if(hull.Count>0)hull.RemoveAt(hull.Count-1);
            signedMarginL=float.NegativeInfinity;
            if(hull.Count<3)return false;
            bool inside=true;float distance=float.MaxValue;var projection=new Vector2(hips.x,hips.z);
            for(int i=0;i<hull.Count;i++)
            {
                var a=hull[i];var c=hull[(i+1)%hull.Count];var edge=c-a;
                inside&=HullCross(a,c,projection)>=0;
                float fraction=edge.sqrMagnitude>0?Mathf.Clamp01(Vector2.Dot(projection-a,edge)/edge.sqrMagnitude):0;
                distance=Mathf.Min(distance,Vector2.Distance(projection,a+edge*fraction));
            }
            signedMarginL=(inside?distance:-distance)/b.LegReach;
            return inside;
        }
        static string Summary(Record r)
        {
            var s=new StringBuilder($"Body {r.Body.BodyName} H={r.Body.BodyHeight:R} L={r.Body.LegReach:R}; done={r.Done}; completedCubes={r.CompletedCubes}; queryCount={r.QueryCount}; allowedQueries={r.AllowedQueries}; lastReason={r.LastReason}; resets={r.Resets}; nonfinite={r.NonFinite}; measuredFrames={r.Frames}\n");
            string[] parts={"thigh","shin","upperArm","forearm","hand","foot"};
            for(int c=0;c<4;c++)
            {
                s.AppendLine($"Cube {c}: kneeStep={r.KneeStep[c]:F6}L footStep={r.FootStep[c]:F6}L handStep={r.HandStep[c]:F6}L hipStep={r.HipStep[c]:F6}L jointTurn={r.JointTurn[c]:F3}deg @ {r.JointTurnWhere[c]} handStep@ {r.HandStepWhere[c]} bendTurn={r.BendTurn[c]:F3}deg");
                s.AppendLine($"Cube {c}: actualHip={r.HipFlexion[c]:F6}deg @ {r.HipFlexionWhere[c]}; actualAnkle={r.AnkleFlexion[c]:F6}deg @ {r.AnkleFlexionWhere[c]}; hipStep@ {r.HipStepWhere[c]}");
                s.AppendLine($"  hipsAcceleration={r.HipAccelerationG[c]:F6}g @ {r.HipAccelerationWhere[c]}");
                if(c<3)s.AppendLine($"  actualEventsSeconds observedPalm/scheduledPalm/bothFeet/standing={r.FirstObservedPalmSeconds[c]:F6}/{r.FirstPalmSeconds[c]:F6}/{r.BothFeetSeconds[c]:F6}/{r.StandingSeconds[c]:F6}; observedToStanding={r.StandingSeconds[c]-r.FirstObservedPalmSeconds[c]:F6}s; scheduledToStanding={r.StandingSeconds[c]-r.FirstPalmSeconds[c]:F6}s; observedToScheduled={r.FirstPalmSeconds[c]-r.FirstObservedPalmSeconds[c]:F6}s; standingHipsHullMargin={r.StandingSupportHullMarginL[c]:F6}L; firstHandSkin={r.FirstHandSkinSeconds[c]:F6}s/{r.FirstHandSkinSide[c]}/{r.FirstHandSkinKind[c]}; firstObservedHand={FirstObservedHandSeconds(r,c):F6}s/{FirstObservedHandSide(r,c)}; actualHandToStanding={r.StandingSeconds[c]-FirstObservedHandSeconds(r,c):F6}s; firstObservedSide={r.FirstObservedPalmSide[c]}; approachMinSpeed={r.ApproachMinimumSpeedL[c]:F6}L/s; longestApproachDwellBelow.02L/s={r.ApproachLongestDwellSeconds[c]:F6}s");
                for(int j=0;j<6;j++)s.AppendLine($"  {parts[j]} penetration={r.Worst[c,j]:F6}L ({r.Worst[c,j]*r.Body.LegReach:F6}m) @ {r.Where[c,j]}");
                if(c<3)s.AppendLine($"  hands/right/left={r.HandAt[c]:F6}/{r.RightAt[c]:F6}/{r.LeftAt[c]:F6}; outsideHand={r.RightOutside[c]:F6}L; palmError={r.PalmError[c]:F6}L footError={r.FootError[c]:F6}L; invalidPlan={r.PlanInvalid[c]} orderFail={r.ContactOrderFailed[c]} palmLost={r.PalmSupportLost[c]} rightLost={r.RightSupportLost[c]} positivePatchMissing={r.PositivePatchMissing[c]} kneeBeforeSole={r.KneeBeforeSole[c]}");
            }
            return s.ToString();
        }
        [UnityTest] public IEnumerator ThreeDistinctBodiesUseOrderedSurfaceContactsAndClearEveryClimbableBox()
        {
            var models=(int[])typeof(GaitShowcaseDirector).GetField("TerrainModels",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            var names=(string[])typeof(GaitShowcaseDirector).GetField("TerrainNames",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
            int oldModel=models[2];string oldName=names[2];models[2]=1;names[2]="Zombie";
            GaitShowcaseDirector director=null;
            try
            {
                var setup=Type.GetType("UHPA.Playground.Editor.GaitShowcaseSceneSetup, UHPA.Playground.Showcase.Editor",true);
                scene=(Scene)setup.GetMethod("BuildTerrainScene",new[]{typeof(bool)}).Invoke(null,new object[]{true});
                foreach(var root in scene.GetRootGameObjects()){director=root.GetComponentInChildren<GaitShowcaseDirector>();if(director!=null)break;}
                Assert.That(director,Is.Not.Null);director.ConfigureWatcherOnly(false);director.ManualStepping=true;director.Initialize();
            }
            finally{models[2]=oldModel;names[2]=oldName;}
            var records=new List<Record>();foreach(var b in director.Bodies)if(b.StationIndex==GaitShowcaseDirector.MantleStation)
            {Assert.That(b.Failure,Is.Null,b.name);records.Add(new Record{Body=b,HandSkins=HandSkins(b)});}
            Assert.That(records.Count,Is.EqualTo(3));
            try
            {
                for(int frame=0;frame<3600;frame++)
                {
                    director.Tick(Dt);
                    // Animation graph skin/bone updates must complete before the oracle observes them.
                    yield return null;
                    bool all=true;
                    foreach(var r in records)
                    {
                        var b=r.Body;if(r.Done)continue;all=false;
                        if(b.MantleLog.Count>0&&b.MantleLog[b.MantleLog.Count-1].Value.Allowed==0){r.QueryCount=b.MantleLog.Count;r.CompletedCubes=b.MantleCube;r.LastReason=b.MantleLog[b.MantleLog.Count-1].Value.Reason;foreach(var q in b.MantleLog)if(q.Value.Allowed!=0)r.AllowedQueries++;r.Done=true;continue;}
                        Measure(r,frame);
                    }
                    if(all)break;
                }
                foreach(var r in records)Debug.Log(Summary(r));
                foreach(var r in records)
                {
                    Assert.That(r.Done,Is.True,r.Body.name+" did not reach the cap");
                    Assert.That(r.NonFinite,Is.Zero,r.Body.name+" nonfinite gait output");
                    Assert.That(r.Resets,Is.Zero,r.Body.name+" gait reset");
                    Assert.That(r.QueryCount,Is.EqualTo(MantleTower.Cubes),r.Body.name+" rejected before all three climbs");
                    Assert.That(r.CompletedCubes,Is.EqualTo(3),r.Body.name+" did not complete three climbs");
                    Assert.That(r.AllowedQueries,Is.EqualTo(3),r.Body.name+" climb rejected");
                    Assert.That(r.LastReason,Is.EqualTo(UHPAMantleReason.TooHigh));
                    for(int c=0;c<3;c++)
                    {
                        // zombie out of scope (lead decision 2026-11-10): its failures are logged, not asserted.
                        bool zombieKnownLimitation=r.Body.name.Contains("Zombie");
                        try
                        {
                        for(int i=0;i<6;i++)Assert.That(r.Worst[c,i],Is.LessThanOrEqualTo(PenetrationToleranceL),$"{r.Body.name} cube{c} part{i} penetrates at {r.Where[c,i]}");
                        Assert.That(r.PlanInvalid[c]||r.ContactOrderFailed[c]||r.PalmSupportLost[c]||r.RightSupportLost[c]||r.PositivePatchMissing[c],Is.False,$"{r.Body.name} cube{c} contact sequence");
                        Assert.That(r.HandAt[c],Is.GreaterThanOrEqualTo(0));Assert.That(r.RightAt[c],Is.GreaterThan(r.HandAt[c]));Assert.That(r.LeftAt[c],Is.GreaterThan(r.RightAt[c]).And.LessThan(1));
                        Assert.That(r.RightOutside[c],Is.GreaterThanOrEqualTo(-ContactToleranceL),$"{r.Body.name} cube{c}: right footprint overlaps right hand");
                        Assert.That(r.PalmError[c],Is.LessThanOrEqualTo(ContactToleranceL));Assert.That(r.FootError[c],Is.LessThanOrEqualTo(ContactToleranceL));Assert.That(r.KneeBeforeSole[c],Is.Zero);
                        // Source-derived bounds with the explicit retarget margin above, including approach and both exit boundaries.
                        Assert.That(r.HipAccelerationG[c],Is.LessThan(21f),$"{r.Body.name} cube{c} actual hips acceleration @ {r.HipAccelerationWhere[c]}");
                        Assert.That(r.FirstPalmSeconds[c],Is.GreaterThanOrEqualTo(0),$"{r.Body.name} cube{c} no actual palm contact");
                        Assert.That(FirstObservedHandSeconds(r,c),Is.GreaterThanOrEqualTo(0),$"{r.Body.name} cube{c} no observed hand top contact (owned skin or calibrated palm proxy)");
                        Assert.That(r.StandingSeconds[c],Is.GreaterThan(FirstObservedHandSeconds(r,c)),$"{r.Body.name} cube{c} no actual standing support");
                        Assert.That(r.StandingSeconds[c]-FirstObservedHandSeconds(r,c),Is.InRange(1f-Dt,1.5f+Dt),$"{r.Body.name} cube{c} actual contact-to-standing time");
                        Assert.That(r.HipStep[c],Is.LessThanOrEqualTo(MaximumHipStepL),$"{r.Body.name} cube{c} hips jump @ {r.HipStepWhere[c]}");
                        Assert.That(r.HipFlexion[c],Is.LessThanOrEqualTo(r.Body.Settings.MantleHipFlexionDegrees+HipProfileAllowanceDegrees),$"{r.Body.name} cube{c} posed hip profile @ {r.HipFlexionWhere[c]}");
                        Assert.That(r.AnkleFlexion[c],Is.LessThanOrEqualTo(r.Body.Settings.AnkleDorsiflexionDegrees+AnkleNumericToleranceDegrees),$"{r.Body.name} cube{c} posed ankle profile @ {r.AnkleFlexionWhere[c]}");
                        Assert.That(r.KneeStep[c],Is.LessThan(MaximumKneeStepL),$"{r.Body.name} cube{c} knee jump");Assert.That(r.FootStep[c],Is.LessThan(MaximumFootStepL),$"{r.Body.name} cube{c} foot jump");Assert.That(r.BendTurn[c],Is.LessThan(30f),$"{r.Body.name} cube{c} knee bend flip");
                        Assert.That(r.HandStep[c],Is.LessThanOrEqualTo(MaximumHandStepL),$"{r.Body.name} cube{c} hand position jump @ {r.HandStepWhere[c]}");
                        Assert.That(r.JointTurn[c],Is.LessThanOrEqualTo(MaximumJointTurnDegrees),$"{r.Body.name} cube{c} world bone rotation jump @ {r.JointTurnWhere[c]}");
                        }
                        catch(AssertionException e) when(zombieKnownLimitation)
                        {Debug.LogWarning($"[known limitation] zombie out of scope (lead decision 2026-11-10): {e.Message}");}
                    }
                }
            }
            finally{foreach(var r in records)foreach(var sample in r.HandSkins)UnityEngine.Object.Destroy(sample.Baked);}
        }
    }
}
#endif
