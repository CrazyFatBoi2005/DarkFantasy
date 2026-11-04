using UnityEngine;
namespace DarkFantasy.Locomotion
{
    /// <summary>Starts inside the body capsule, not at an animated skull which can lean through geometry.</summary>
    public sealed class CameraWallClamp
    {
        private readonly RaycastHit[] hits=new RaycastHit[32];
        private readonly Collider[] overlaps=new Collider[32];
        public Vector3 Resolve(Transform owner, Vector3 anchor, Vector3 desired, float radius, int mask)
        {
            Vector3 delta=desired-anchor;float distance=delta.magnitude;
            if(distance<.00001f)return anchor;
            int count=Physics.SphereCastNonAlloc(anchor,radius,delta/distance,hits,distance,mask,QueryTriggerInteraction.Ignore);
            float safe=distance;
            if(count==hits.Length)safe=0;
            for(int i=0;i<count;i++)
                if(hits[i].collider!=null && !hits[i].transform.IsChildOf(owner))
                    safe=Mathf.Min(safe,Mathf.Max(0,hits[i].distance-.01f));
            Vector3 candidate=anchor+delta/distance*safe;
            // A cast can miss an initially overlapping collider; never accept an occupied endpoint.
            if(!Clear(owner,candidate,radius,mask))
            {
                if(!Clear(owner,anchor,radius,mask))return anchor;
                float low=0,high=safe;
                for(int i=0;i<12;i++)
                {
                    float mid=(low+high)*.5f;
                    if(Clear(owner,anchor+delta/distance*mid,radius,mask))low=mid;else high=mid;
                }
                candidate=anchor+delta/distance*Mathf.Max(0,low-.005f);
            }
            return candidate;
        }
        private bool Clear(Transform owner,Vector3 point,float radius,int mask)
        {
            int count=Physics.OverlapSphereNonAlloc(point,radius,overlaps,mask,QueryTriggerInteraction.Ignore);
            if(count==overlaps.Length)return false;
            for(int i=0;i<count;i++)if(overlaps[i]!=null && !overlaps[i].transform.IsChildOf(owner))return false;
            return true;
        }
        public static Vector3 BodyAnchor(Transform owner,CharacterController body,Vector3 desired)
        {
            if(body==null)return owner.position;
            var local=owner.InverseTransformPoint(desired);
            local.x=body.center.x;local.z=body.center.z;
            local.y=Mathf.Clamp(local.y,body.center.y-body.height*.5f+body.radius,body.center.y+body.height*.5f-body.radius);
            return owner.TransformPoint(local);
        }
    }
}
