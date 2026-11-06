using System;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Bounded top-face contact permission. Borrows its registry and owns the strict fixed-buffer query.</summary>
    public sealed class LabContactBoxClearanceQuery:IContactSwingQuery,IDisposable
    {
        private readonly LabBoxSupportCaps registry;
        private readonly LabBoxClearanceQuery strict;
        private bool disposed;
        public ISwingClearanceQuery FreeSpace=>strict;
        public LabContactBoxClearanceQuery(LabBoxSupportCaps registry,Transform excludedRoot=null,int capacity=32,int layerMask=UnityEngine.Physics.DefaultRaycastLayers)
        {this.registry=registry??throw new ArgumentNullException(nameof(registry));strict=new LabBoxClearanceQuery(excludedRoot,capacity,layerMask);}
        public bool TryResolve(in SupportCap token,out SupportCap canonical)
        {canonical=default;return !disposed&&registry.TryResolve(token,out canonical);}
        public ContactCheck CheckContact(in SupportedBoxSweep sweep)
        {
            if(disposed)return ContactCheck.Rejected(ContactFailure.QueryUnavailable);
            if(!sweep.IsValid)return ContactCheck.Rejected(ContactFailure.InvalidRequest);
            if(!registry.TryCollider(sweep.Support,out var canonical,out var support)||!strict.CanUseSupport(support))return ContactCheck.Rejected(ContactFailure.SupportUnavailable);
            // Caller-supplied plane/tolerance are never authority to ignore native geometry.
            var verified=new SupportedBoxSweep(sweep.Sweep,canonical);
            if(!verified.RespectsPlane)return ContactCheck.Rejected(ContactFailure.PlaneViolation);
            var result=strict.CheckWithVerifiedSupport(sweep.Sweep,support,out bool encountered);
            if(!result.Succeeded)return ContactCheck.Rejected(ContactFailure.ClearanceRejected,result.Failure);
            if(!encountered)return ContactCheck.Rejected(ContactFailure.SupportUnavailable);
            if(!registry.TryCollider(canonical,out _,out var current)||current!=support)return ContactCheck.Rejected(ContactFailure.SupportUnavailable);
            return ContactCheck.Clear();
        }
        public void Dispose(){if(disposed)return;disposed=true;strict.Dispose();}
    }
}
