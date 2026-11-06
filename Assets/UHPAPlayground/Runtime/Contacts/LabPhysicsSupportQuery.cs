using System;
using UHPA.Contacts;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Clinical line query. The host synchronizes moved collider transforms once per sample; this class does not mutate them.</summary>
    public sealed class LabPhysicsSupportQuery:ISupportQuery,IDisposable
    {
        private readonly Transform excludedRoot;
        private readonly bool hadExcludedRoot,ownsRegistry;
        private readonly int layerMask;
        private readonly RaycastHit[] buffer;
        private readonly Collider[] originBuffer;
        private readonly LabSupportFrameRegistry registry;
        private bool disposed;
        public LabPhysicsSupportQuery(Transform excludedRoot=null,int capacity=32,LabSupportFrameRegistry registry=null,int layerMask=UnityEngine.Physics.DefaultRaycastLayers)
        {
            if(capacity<1||capacity>4096)throw new ArgumentOutOfRangeException(nameof(capacity));
            this.excludedRoot=excludedRoot;hadExcludedRoot=!ReferenceEquals(excludedRoot,null);this.layerMask=layerMask;
            buffer=new RaycastHit[capacity];originBuffer=new Collider[capacity];ownsRegistry=registry==null;this.registry=registry??new LabSupportFrameRegistry();
        }
        private bool Available => !disposed&&!registry.IsDisposed&&(!hadExcludedRoot||excludedRoot!=null);
        private bool IsOwn(Collider collider)=>hadExcludedRoot&&(collider.transform==excludedRoot||collider.transform.IsChildOf(excludedRoot));
        public SupportProbeResult Probe(in SupportProbeRequest request)
        {
            if(!Available)return SupportProbeResult.Rejected(SupportProbeFailure.QueryUnavailable);
            if(!request.IsValid)return SupportProbeResult.Rejected(SupportProbeFailure.InvalidRequest);
            // A ray starting inside a solid may miss it. Require a small clear origin region first.
            float margin=Mathf.Clamp(Mathf.Min(request.RayDistance,request.MaxJointDistance)*1e-5f,1e-5f,.001f);
            int overlaps=UnityEngine.Physics.OverlapSphereNonAlloc(request.RayOrigin,margin,originBuffer,layerMask,QueryTriggerInteraction.Ignore);
            if(overlaps>=originBuffer.Length)return SupportProbeResult.Rejected(SupportProbeFailure.BufferFull);
            for(int i=0;i<overlaps;i++)if(originBuffer[i]!=null&&!IsOwn(originBuffer[i]))return SupportProbeResult.Rejected(SupportProbeFailure.OriginObstructed);
            int count=UnityEngine.Physics.RaycastNonAlloc(request.RayOrigin,request.RayDirection,buffer,request.RayDistance,layerMask,QueryTriggerInteraction.Ignore);
            // At capacity, Unity does not prove that the returned subset contains the nearest external hit.
            if(count>=buffer.Length)return SupportProbeResult.Rejected(SupportProbeFailure.BufferFull);
            int closest=-1;float distance=float.PositiveInfinity;
            for(int i=0;i<count;i++)
            {
                var collider=buffer[i].collider;if(collider==null)continue;
                if(IsOwn(collider))continue;
                if(buffer[i].distance<distance){closest=i;distance=buffer[i].distance;}
            }
            if(closest<0)return SupportProbeResult.Rejected(SupportProbeFailure.NoSurface);
            var hit=buffer[closest];var frame=registry.Register(hit.collider);
            // PhysX point reconstruction on wide boxes can introduce lateral float error.
            // Its ray parameter is authoritative: reconstruct on the actual query ray,
            // preserving the selected collider, distance and measured normal.
            var point=request.RayOrigin+request.RayDirection*hit.distance;
            return SupportProbeValidator.Evaluate(request,new SupportHit(frame,point,hit.normal));
        }
        public bool TryGetFrame(ulong id,out SupportFrame frame)
        {frame=default;return Available&&registry.TryGetFrame(id,out frame);}
        public void Dispose(){if(disposed)return;disposed=true;Array.Clear(buffer,0,buffer.Length);Array.Clear(originBuffer,0,originBuffer.Length);if(ownsRegistry)registry.Dispose();}
    }
}
