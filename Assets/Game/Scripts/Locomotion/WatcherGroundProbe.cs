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
        public WatcherGroundProbe(Transform ignoreRoot,int groundMask,float castHeight=.65f,float castDistance=1.8f)
        {owner=ignoreRoot;mask=groundMask;height=castHeight;distance=castDistance;}

        public UHPAGroundHit Sample(Vector3 point)
        {
            int count=Physics.RaycastNonAlloc(point+Vector3.up*height,Vector3.down,hits,distance,mask,QueryTriggerInteraction.Ignore);
            float nearest=float.PositiveInfinity;var result=new UHPAGroundHit();
            for(int i=0;i<count;i++)
            {
                var h=hits[i];
                if(h.distance>=nearest || h.normal.y<.35f || (owner && h.transform.IsChildOf(owner)))continue;
                nearest=h.distance;result=new UHPAGroundHit{Valid=1,Point=h.point,Normal=h.normal};
            }
            return result;
        }

        public void Conform(ref UHPALimbTarget foot,in UHPALimbData limb,in UHPAGaitInput input,bool planted)
        {
            quaternion worldRotation=math.mul(input.RootRotation,foot.Rotation);
            float3 worldAnkle=input.RootPosition+math.rotate(input.RootRotation,foot.Position);
            float3 offset=math.rotate(math.mul(worldRotation,math.inverse(limb.EndRotationInRoot)),limb.ContactReference-limb.EndReference);
            var center=Sample((Vector3)(worldAnkle+offset));
            if(center.Valid==0)return;
            quaternion surface=math.mul(worldRotation,math.inverse(limb.EndRotationInRoot));
            float lift=0;
            for(int i=0;i<4;i++)
            {
                float3 point=worldAnkle+math.rotate(surface,FootClearance.SoleOffset(limb,limb.Reach*.3f,i));
                var hit=Sample((Vector3)point);
                if(hit.Valid!=0)lift=math.max(lift,hit.Point.y+.004f-point.y);
            }
            worldAnkle.y+=lift;
            foot.Position=math.rotate(math.inverse(input.RootRotation),worldAnkle-input.RootPosition);
            foot.Rotation=math.mul(math.inverse(input.RootRotation),worldRotation);
        }
    }
}
