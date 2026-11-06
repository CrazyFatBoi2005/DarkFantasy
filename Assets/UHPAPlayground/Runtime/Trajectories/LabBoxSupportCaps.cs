using System;
using System.Collections.Generic;
using System.Threading;
using UHPA.Trajectories;
using UnityEngine;
namespace UHPA.Playground
{
    /// <summary>Authoritative main-thread permission registry for frozen, positive, unsheared BoxCollider top faces only.</summary>
    public sealed class LabBoxSupportCaps:IDisposable
    {
        private sealed class Entry
        {
            public BoxCollider Collider;
            public Matrix4x4 Matrix;
            public Vector3 Center,Size;
            public int Layer;
            public SupportCap Cap;
            public bool Retired;
        }
        private static long nextId;
        private readonly Dictionary<ulong,Entry> entries=new Dictionary<ulong,Entry>();
        private bool disposed;
        private static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        private static bool Finite(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
        private static bool Eligible(BoxCollider box)
        {
            if(box==null||!box.enabled||!box.gameObject.activeInHierarchy||box.isTrigger||box.attachedRigidbody!=null)return false;
            if(!Finite(box.center)||!Finite(box.size)||box.size.x<=0||box.size.y<=0||box.size.z<=0)return false;
            for(var t=box.transform;t!=null;t=t.parent){var s=t.localScale;if(!Finite(s)||s.x<=0||s.y<=0||s.z<=0)return false;}
            var m=box.transform.localToWorldMatrix;Vector3 x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2);
            if(!Finite(x)||!Finite(y)||!Finite(z)||x.sqrMagnitude<1e-12f||y.sqrMagnitude<1e-12f||z.sqrMagnitude<1e-12f)return false;
            x.Normalize();y.Normalize();z.Normalize();
            // PhysX primitives cannot represent a sheared transform. Approximation would make an exclusion unsafe.
            if(Mathf.Abs(Vector3.Dot(x,y))>1e-6f||Mathf.Abs(Vector3.Dot(y,z))>1e-6f||Mathf.Abs(Vector3.Dot(z,x))>1e-6f)return false;
            var q=box.transform.rotation;return Vector3.Dot(x,q*Vector3.right)>.999999f&&Vector3.Dot(y,q*Vector3.up)>.999999f&&Vector3.Dot(z,q*Vector3.forward)>.999999f;
        }
        public bool TryRegisterTop(Collider source,float tolerance,out SupportCap cap)
        {
            cap=default;var box=source as BoxCollider;
            if(disposed||!Finite(tolerance)||tolerance<=0||tolerance>.01f||!Eligible(box))return false;
            var matrix=box.transform.localToWorldMatrix;var point=matrix.MultiplyPoint3x4(box.center+Vector3.up*(box.size.y*.5f));Vector3 normal=matrix.GetColumn(1);normal.Normalize();if(!Finite(point))return false;
            double envelope=8*1.1920928955078125e-7*Math.Max(1,Math.Max(Math.Abs(point.x),Math.Max(Math.Abs(point.y),Math.Abs(point.z))));
            for(int i=0;i<8;i++)
            {
                var corner=box.center+Vector3.Scale(box.size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));var world=matrix.MultiplyPoint3x4(corner);
                double signed=((double)world.x-point.x)*normal.x+((double)world.y-point.y)*normal.y+((double)world.z-point.z)*normal.z;
                if(!Finite(world)||signed>envelope)return false;
            }
            long serial=Interlocked.Increment(ref nextId);if(serial<=0)throw new InvalidOperationException("Contact permission identity exhausted.");
            cap=new SupportCap((ulong)serial,1,point,normal,tolerance);entries.Add(cap.Id,new Entry{Collider=box,Matrix=matrix,Center=box.center,Size=box.size,Layer=box.gameObject.layer,Cap=cap});return true;
        }
        public bool TryResolve(in SupportCap token,out SupportCap canonical)
        {return TryCollider(token,out canonical,out _);}
        internal bool TryCollider(in SupportCap token,out SupportCap canonical,out BoxCollider collider)
        {
            canonical=default;collider=null;if(disposed||!token.IsValid||!entries.TryGetValue(token.Id,out var entry)||entry.Retired||token.Revision!=entry.Cap.Revision)return false;
            var box=entry.Collider;
            if(!Eligible(box)||!box.transform.localToWorldMatrix.Equals(entry.Matrix)||!box.center.Equals(entry.Center)||!box.size.Equals(entry.Size)||box.gameObject.layer!=entry.Layer){entry.Retired=true;return false;}
            canonical=entry.Cap;collider=box;return true;
        }
        public void Dispose(){if(disposed)return;disposed=true;entries.Clear();}
    }
}
