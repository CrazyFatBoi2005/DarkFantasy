using UHPA.Animation;
using UHPA.Baked;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    // Main-thread, allocation-free physics adapter. The UHPA package stays independent of scene physics.
    public sealed class WatcherGroundProbe
    {
        private readonly Transform owner;
        private readonly int mask;
        private readonly float height, distance;
        private readonly RaycastHit[] hits=new RaycastHit[32];
        private struct FootFilter { public bool Ready; public float Height,Velocity; public float3 Previous; }
        private FootFilter leftFilter,rightFilter;
        public float MaximumOriginHeight { get; set; } = float.PositiveInfinity;
        public WatcherGroundProbe(Transform ignoreRoot,int groundMask,float castHeight=.65f,float castDistance=1.8f)
        {owner=ignoreRoot;mask=groundMask;height=castHeight;distance=castDistance;}

        internal void TranslateCache(float3 delta)
        {
            leftFilter.Height += delta.y;
            rightFilter.Height += delta.y;
            leftFilter.Previous += delta;
            rightFilter.Previous += delta;
        }

        public UHPAGroundHit Sample(Vector3 point)
        {
            Vector3 origin = point + Vector3.up * height;
            float retraction = Mathf.Max(0f, origin.y - MaximumOriginHeight);
            float range = distance - retraction;
            if (range <= 0f) return default;
            origin.y -= retraction;
            int count=Physics.RaycastNonAlloc(origin,Vector3.down,hits,range,mask,QueryTriggerInteraction.Ignore);
            float nearest=float.PositiveInfinity;var result=new UHPAGroundHit();
            for(int i=0;i<count;i++)
            {
                var h=hits[i];
                if(h.distance>=nearest || h.normal.y<.35f || (owner && h.transform.IsChildOf(owner))
                    || WatcherSurfaceBatch.IgnorePlayerCapsule(h.collider))continue;
                nearest=h.distance;result=new UHPAGroundHit{Valid=1,Point=h.point,Normal=h.normal};
            }
            return result;
        }

        // The package's four sole landmarks bound a plane. Stair edges also need its rectangle corners.
        public static float3 EnvelopeOffset(in UHPALimbData limb,int point)
        {
            float length=limb.Reach*.3f;
            // Toe-off rotates the top of the toe beyond the bottom edge: bound the foot volume too.
            if(point>=8)return EnvelopeOffset(limb,point-8)
                +new float3(0,math.abs(limb.ContactReference.y-limb.EndReference.y),0);
            if(point<4)return FootClearance.SoleOffset(limb,length,point);
            float3 center=limb.ContactReference-limb.EndReference;
            return FootClearance.SoleOffset(limb,length,(point-4)/2)
                +FootClearance.SoleOffset(limb,length,2+(point-4)%2)-center;
        }

        public void Conform(ref UHPALimbTarget foot,in UHPALimbData limb,in UHPAGaitInput input,bool planted,float dt=0)
        {
            quaternion worldRotation=math.mul(input.RootRotation,foot.Rotation);
            float3 worldAnkle=input.RootPosition+math.rotate(input.RootRotation,foot.Position);
            // The centre can be beyond a ledge while the heel still overlaps the surface.
            // Query the complete envelope before deciding that the foot has no support.
            quaternion surface=math.mul(worldRotation,math.inverse(limb.EndRotationInRoot));
            bool left=limb.EndRole==(int)UHPA.Anatomy.BoneRole.LeftFoot;
            var filter=left?leftFilter:rightFilter;
            if(filter.Ready && math.distance(filter.Previous,worldAnkle)>1f)filter.Ready=false;
            float3 advance=float3.zero;
            if(filter.Ready && dt>0 && !planted)
            {
                advance=(worldAnkle-filter.Previous)/dt;advance.y=0;
                advance=math.normalizesafe(advance)*math.min(3,math.length(advance))*.12f;
            }
            float required=float.NegativeInfinity,futureFloor=float.NegativeInfinity;
            for(int i=0;i<16;i++)
            {
                float3 point=worldAnkle+math.rotate(surface,EnvelopeOffset(limb,i));
                var hit=Sample((Vector3)point);
                if(hit.Valid!=0)
                {
                    // Reuse UHPA's whole-sole clearance against every encountered plane.
                    // Testing only the ray's point misses a riser cutting between toe and heel.
                    float clearance=FootClearance.MinimumHeight(worldAnkle,worldRotation,limb,
                        limb.Reach*.3f,hit.Point,hit.Normal);
                    required=math.max(required,(.004f-clearance)/math.max(.35f,hit.Normal.y));
                }
                if(math.lengthsq(advance)>.000001f)
                {
                    var ahead=Sample((Vector3)(point+advance));
                    if(ahead.Valid!=0)
                    {
                        float gap=FootClearance.MinimumHeight(worldAnkle+advance,worldRotation,limb,
                            limb.Reach*.3f,ahead.Point,ahead.Normal);
                        futureFloor=math.max(futureFloor,worldAnkle.y+(.004f-gap)/math.max(.35f,ahead.Normal.y));
                    }
                }
            }
            float floor=worldAnkle.y+required;
            float target=math.max(worldAnkle.y,math.max(floor,futureFloor));
            if(!math.isfinite(target))return;
            if(!filter.Ready){filter.Height=target;filter.Velocity=0;filter.Ready=true;}
            else if(dt>0)filter.Height=Mathf.SmoothDamp(filter.Height,target,ref filter.Velocity,.09f,Mathf.Infinity,dt);
            filter.Height=math.max(filter.Height,floor);
            filter.Previous=worldAnkle;
            worldAnkle.y=dt>0?filter.Height:math.max(target,filter.Height);
            if(left)leftFilter=filter;else rightFilter=filter;
            foot.Position=math.rotate(math.inverse(input.RootRotation),worldAnkle-input.RootPosition);
            foot.Rotation=math.mul(math.inverse(input.RootRotation),worldRotation);
        }
    }
}
