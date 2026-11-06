using System;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Main-thread clinical OBB query. Host synchronizes transforms once before the planning snapshot. No support collider is silently ignored.</summary>
    public sealed class LabBoxClearanceQuery:ISwingClearanceQuery,IDisposable
    {
        private readonly Transform excludedRoot;
        private readonly bool hadExcludedRoot;
        private readonly int layerMask;
        private readonly Collider[] overlaps;
        private readonly RaycastHit[] hits;
        private bool disposed;
        // Deliberately bounded laboratory envelope, not a claim about all possible PhysX coordinate scales.
        private const float MaxCoordinate=100000,MaxHalfExtent=1000,MaxDistance=10000;
        public LabBoxClearanceQuery(Transform excludedRoot=null,int capacity=32,int layerMask=UnityEngine.Physics.DefaultRaycastLayers)
        {
            if(capacity<1||capacity>4096)throw new ArgumentOutOfRangeException(nameof(capacity));
            this.excludedRoot=excludedRoot;hadExcludedRoot=!ReferenceEquals(excludedRoot,null);this.layerMask=layerMask;overlaps=new Collider[capacity];hits=new RaycastHit[capacity];
        }
        private bool Available=>!disposed&&(!hadExcludedRoot||excludedRoot!=null);
        private bool Own(Collider collider)=>hadExcludedRoot&&(collider.transform==excludedRoot||collider.transform.IsChildOf(excludedRoot));
        private static bool InRange(Vector3 v,float maximum)=>Mathf.Abs(v.x)<=maximum&&Mathf.Abs(v.y)<=maximum&&Mathf.Abs(v.z)<=maximum;
        internal bool CanUseSupport(Collider collider)=>Available&&collider!=null&&!Own(collider)&&(layerMask&(1<<collider.gameObject.layer))!=0;
        private ClearanceCheck Overlap(Vector3 center,Vector3 size,Quaternion rotation,Collider permitted,ref bool encountered)
        {
            int count=UnityEngine.Physics.OverlapBoxNonAlloc(center,size,overlaps,rotation,layerMask,QueryTriggerInteraction.Ignore);
            if(count>=overlaps.Length)return ClearanceCheck.Rejected(SwingFailure.BufferFull);
            for(int i=0;i<count;i++)
            {
                var collider=overlaps[i];if(collider==null||Own(collider))continue;
                if(collider==permitted){encountered=true;continue;}
                return ClearanceCheck.Rejected(SwingFailure.Blocked);
            }
            return ClearanceCheck.Clear();
        }
        public ClearanceCheck Check(in BoxSweep sweep)
        {return CheckWithVerifiedSupport(sweep,null,out _);}
        internal ClearanceCheck CheckWithVerifiedSupport(in BoxSweep sweep,Collider permitted,out bool encountered)
        {
            encountered=false;
            if(!Available)return ClearanceCheck.Rejected(SwingFailure.QueryUnavailable);
            if(!sweep.IsValid)return ClearanceCheck.Rejected(SwingFailure.InvalidRequest);
            if(!InRange(sweep.StartCenter,MaxCoordinate)||!InRange(sweep.EndCenter,MaxCoordinate)||!InRange(sweep.HalfExtents,MaxHalfExtent)||sweep.Distance>MaxDistance)return ClearanceCheck.Rejected(SwingFailure.QueryRangeUnsupported);
            var start=Overlap(sweep.StartCenter,sweep.HalfExtents,sweep.Orientation,permitted,ref encountered);if(!start.Succeeded)return start;
            var end=Overlap(sweep.EndCenter,sweep.HalfExtents,sweep.Orientation,permitted,ref encountered);if(!end.Succeeded)return end;
            if(sweep.Distance==0)return ClearanceCheck.Clear();
            int count=UnityEngine.Physics.BoxCastNonAlloc(sweep.StartCenter,sweep.HalfExtents,sweep.Direction,hits,sweep.Orientation,sweep.Distance,layerMask,QueryTriggerInteraction.Ignore);
            if(count>=hits.Length)return ClearanceCheck.Rejected(SwingFailure.BufferFull);
            for(int i=0;i<count;i++)
            {
                var collider=hits[i].collider;if(collider==null||Own(collider))continue;
                if(collider==permitted){encountered=true;continue;}
                return ClearanceCheck.Rejected(SwingFailure.Blocked);
            }
            return ClearanceCheck.Clear();
        }
        public void Dispose(){if(disposed)return;disposed=true;Array.Clear(overlaps,0,overlaps.Length);Array.Clear(hits,0,hits.Length);}
    }
}
