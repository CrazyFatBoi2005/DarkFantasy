using System;
using UnityEngine;
namespace DarkFantasy.FranksConveyor
{
    // Scene-local restoration data; original objects and collider assets remain intact.
    public sealed class OvernightEnvironmentState : MonoBehaviour
    {
        [Serializable] public struct Pose { public Transform target; public Vector3 position; public Quaternion rotation; }
        [Serializable] public struct Visibility { public Renderer target; public bool enabled; }
        [Serializable] public struct Collision { public Collider target; public bool enabled; }
        [SerializeField] private Pose[] poses;
        [SerializeField] private Visibility[] renderers;
        [SerializeField] private Collision[] colliders;
        public void Configure(Pose[] p, Visibility[] r, Collision[] c) { poses=p;renderers=r;colliders=c; }
        public void Restore()
        {
            if(poses!=null)foreach(var p in poses)if(p.target){p.target.position=p.position;p.target.rotation=p.rotation;}
            if(renderers!=null)foreach(var r in renderers)if(r.target)r.target.enabled=r.enabled;
            if(colliders!=null)foreach(var c in colliders)if(c.target)c.target.enabled=c.enabled;
        }
    }
}
