using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Rendering
{
    [ExecuteAlways, DisallowMultipleComponent, AddComponentMenu("Dark Fantasy/Rendering/Fog Route")]
    public sealed class FogRoute : MonoBehaviour
    {
        internal static readonly List<FogRoute> Active = new();
        [Header("Route and activation")]
        [SerializeField, Tooltip("Higher priority wins inside overlapping route corridors.")] private int priority;
        [SerializeField, Min(.1f), Tooltip("Distance from the path within which progress updates. Outside it the last state is retained.")] private float corridorRadius = 3f;
        [SerializeField, Range(4,64)] private int samplesPerSpan = 16;
        [SerializeField, Tooltip("Local scene points: A, optional bends, B. These do not carry fog settings.")]
        private Vector3[] points = { Vector3.zero, Vector3.forward * 10f };
        [Header("Fog transition")]
        [SerializeField] private FogState from = FogState.Default;
        [SerializeField] private FogState to = new FogState(1f,new Color(.045f,.052f,.065f),1.5f,6f,10f);
        [SerializeField, Tooltip("Fog interpolation over normalized distance along the entire path.")]
        private AnimationCurve transition = AnimationCurve.EaseInOut(0f,0f,1f,1f);
        private readonly List<Vector3> samples = new();
        private readonly List<float> lengths = new();
        private Matrix4x4 cachedMatrix;
        private bool dirty = true;
        public int Priority => priority;
        public float CorridorRadius => corridorRadius;
        public IReadOnlyList<Vector3> Samples { get { EnsureSamples(); return samples; } }
        public float Length { get { EnsureSamples(); return lengths.Count == 0 ? 0f : lengths[lengths.Count-1]; } }
        public FogState Evaluate(float progress) => FogState.Blend(from,to,
            transition == null ? Mathf.Clamp01(progress) : transition.Evaluate(Mathf.Clamp01(progress)));
        private bool CanRegister()
        {
            if(!gameObject.scene.IsValid()) return false;
#if UNITY_EDITOR
            // ExecuteAlways also runs in prefab/preview scenes; those are not world routes.
            if(UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)) return false;
#endif
            return true;
        }
        private void OnEnable() { if(CanRegister() && !Active.Contains(this)) Active.Add(this); dirty = true; }
        private void OnDisable() => Active.Remove(this);
        private void OnValidate()
        {
            from.Validate(); to.Validate(); corridorRadius = Mathf.Max(.1f,corridorRadius);
            samplesPerSpan = Mathf.Clamp(samplesPerSpan,4,64); dirty = true;
        }
        public void Invalidate() => dirty = true;
        public static Vector3 Spline(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            // Duplicated end points keep the path anchored at A and B.
            return .5f * (2f*b + (-a+c)*t + (2f*a-5f*b+4f*c-d)*t*t + (-a+3f*b-3f*c+d)*t*t*t);
        }
        private void EnsureSamples()
        {
            if (!dirty && cachedMatrix == transform.localToWorldMatrix) return;
            dirty = false; cachedMatrix = transform.localToWorldMatrix; samples.Clear(); lengths.Clear();
            if(points == null || points.Length < 2) return;
            var controls = new List<Vector3>();
            foreach(var point in points)
                if(controls.Count==0 || (controls[controls.Count-1]-point).sqrMagnitude>.000001f) controls.Add(point);
            if(controls.Count<2) return;
            for(int span=0;span<controls.Count-1;span++)
                for(int i=0;i<=samplesPerSpan;i++)
                {
                    if(span>0 && i==0) continue;
                    Vector3 p = transform.TransformPoint(Spline(controls[Mathf.Max(0,span-1)],controls[span],
                        controls[span+1],controls[Mathf.Min(controls.Count-1,span+2)],i/(float)samplesPerSpan));
                    float length = samples.Count==0 ? 0f : lengths[lengths.Count-1]+Vector3.Distance(samples[samples.Count-1],p);
                    samples.Add(p); lengths.Add(length);
                }
        }
        public bool Project(Vector3 position, float previousProgress, bool tracked, out float progress, out float distance, float maxArcChange = float.PositiveInfinity)
        {
            EnsureSamples(); progress = previousProgress; distance = float.PositiveInfinity;
            float totalLength = lengths.Count==0 ? 0f : lengths[lengths.Count-1];
            if(samples.Count<2 || totalLength<.001f) return false;
            float nearestDistance = float.PositiveInfinity;
            float bestContinuity = float.PositiveInfinity;
            for(int pass=0;pass<(tracked?2:1);pass++)
                for(int i=0;i<samples.Count-1;i++)
                {
                    Vector3 delta = samples[i+1]-samples[i];
                    float t = delta.sqrMagnitude>.000001f ? Mathf.Clamp01(Vector3.Dot(position-samples[i],delta)/delta.sqrMagnitude) : 0f;
                    float d = Vector3.Distance(position,samples[i]+delta*t);
                    float candidate = Mathf.Lerp(lengths[i],lengths[i+1],t)/totalLength;
                    float continuity = Mathf.Abs(candidate-previousProgress);
                    if(tracked && continuity>maxArcChange) continue;
                    if(pass==0 && d<nearestDistance)
                    { nearestDistance=d;distance=d;progress=candidate; }
                    // Compare against the true minimum, not a drifting sequence of near ties.
                    if(pass==1 && d<=corridorRadius && d<=nearestDistance+.05f && continuity<bestContinuity)
                    { bestContinuity=continuity;distance=d;progress=candidate; }
                }
            return distance<=corridorRadius;
        }
        private void OnDrawGizmosSelected()
        {
            EnsureSamples(); Gizmos.color = new Color(.4f,.75f,1f,.85f);
            for(int i=1;i<samples.Count;i++) Gizmos.DrawLine(samples[i-1],samples[i]);
            if(samples.Count>0) { Gizmos.DrawWireSphere(samples[0],corridorRadius); Gizmos.DrawWireSphere(samples[samples.Count-1],corridorRadius); }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RestoreSceneRoutes()
        {
            foreach(var route in FindObjectsByType<FogRoute>(FindObjectsInactive.Exclude))
                if(route.isActiveAndEnabled && route.CanRegister() && !Active.Contains(route)) Active.Add(route);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();
    }
}
