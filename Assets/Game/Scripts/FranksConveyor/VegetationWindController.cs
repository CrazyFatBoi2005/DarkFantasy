using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    /// <summary>Shared GPU wind field. Gusts run in shaders; no per-frame scene or physics updates.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class VegetationWindController : MonoBehaviour
    {
        [Tooltip("World X/Z direction the vegetation bends toward. Does not rotate plants or colliders.")]
        public Vector2 direction = new Vector2(.91f,.415f);
        [Range(0,2), Tooltip("Shared wind strength. 1 is the authored strong coastal wind; 0 leaves only authored lean.")]
        public float strength = 1;
        [Range(0,1), Tooltip("Gust contrast: 0 steady pressure, 1 broad peaks and lulls.")]
        public float gustAmount = .9f;
        [Range(.15f,2), Tooltip("Slow gust rate in radians/second. .65 gives a roughly ten-second primary wave.")]
        public float gustSpeed = .65f;
        [Range(.01f,.2f), Tooltip("Spatial wave scale. Adjacent plants share a gust with position-dependent delay.")]
        public float gustSpatialScale = .055f;
        [Min(0), Tooltip("Full leaf flutter and deformed normals up to this camera distance.")]
        public float fullDetailDistance = 28;
        [Min(1), Tooltip("Beyond this distance keep broad crown motion, skip fine flutter/normal sampling.")]
        public float coarseDistance = 65;
        [Tooltip("-1 uses live time. Nonnegative values freeze this wind field for matched captures.")]
        public float captureTime = -1;
        static readonly List<VegetationWindController> Active = new List<VegetationWindController>();
        static readonly int FieldId=Shader.PropertyToID("_DFWindField");
        static readonly int GustId=Shader.PropertyToID("_DFWindGust");
        static readonly int DetailId=Shader.PropertyToID("_DFWindDetail");
        static Vector4 savedField,savedGust,savedDetail;
        void OnEnable()
        {
            if(Active.Contains(this))return;
            if(Active.Count==0){savedField=Shader.GetGlobalVector(FieldId);savedGust=Shader.GetGlobalVector(GustId);savedDetail=Shader.GetGlobalVector(DetailId);}
            Active.Add(this);Apply();
        }
        void OnValidate(){Apply();}
        public void Apply()
        {
            if(Active.Count==0 || Active[Active.Count-1]!=this)return;
            var d=WindDirection;
            Shader.SetGlobalVector(FieldId,new Vector4(d.x,d.y,Mathf.Clamp(strength,0,2),1));
            Shader.SetGlobalVector(GustId,new Vector4(Mathf.Clamp(gustSpeed,.15f,2),Mathf.Clamp01(gustAmount),Mathf.Clamp(gustSpatialScale,.01f,.2f),captureTime));
            Shader.SetGlobalVector(DetailId,new Vector4(Mathf.Max(0,fullDetailDistance),Mathf.Max(fullDetailDistance+1,coarseDistance),0,0));
        }
        Vector2 WindDirection => direction.sqrMagnitude>.0001f ? direction.normalized : Vector2.right;

        void OnDrawGizmosSelected()
        {
            var d=WindDirection;
            var forward=new Vector3(d.x,0,d.y);
            var side=Vector3.Cross(Vector3.up,forward);
            var start=transform.position;
            var tip=start+forward*5f;
            Gizmos.color=new Color(.2f,.85f,1f);
            Gizmos.DrawLine(start,tip);
            Gizmos.DrawLine(tip,tip-forward*.85f+side*.35f);
            Gizmos.DrawLine(tip,tip-forward*.85f-side*.35f);
        }

        void OnDisable()
        {
            bool owner=Active.Count>0&&Active[Active.Count-1]==this;
            Active.Remove(this);if(!owner)return;
            if(Active.Count>0)Active[Active.Count-1].Apply();
            else {Shader.SetGlobalVector(FieldId,savedField);Shader.SetGlobalVector(GustId,savedGust);Shader.SetGlobalVector(DetailId,savedDetail);}
        }
    }
}
