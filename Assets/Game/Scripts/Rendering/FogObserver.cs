using UnityEngine;

namespace DarkFantasy.Rendering
{
    // One instance per view: stepping off the path must not borrow another player's progress.
    public sealed class FogObserver
    {
        private FogRoute route;
        private float progress;
        private FogState retained;
        private bool hasRetained;
        private bool wasInside;
        private Vector3 previousPosition;
        public FogRoute Route => route;
        public float Progress => progress;
        public FogState Resolve(Vector3 position, FogState baseline)
        {
            FogRoute best = null; float bestProgress = 0f;
            foreach(var candidate in FogRoute.Active)
            {
                if(candidate == null || !candidate.isActiveAndEnabled) continue;
                bool tracked = candidate==route && wasInside;
                float maxAdvance = tracked ? (Vector3.Distance(position,previousPosition)*2f+.25f)/Mathf.Max(.001f,candidate.Length) : float.PositiveInfinity;
                if(!candidate.Project(position,progress,tracked,out float p,out _,maxAdvance)) continue;
                if(best == null || candidate.Priority>best.Priority || candidate.Priority==best.Priority &&
                    candidate==route)
                { best=candidate; bestProgress=p; }
            }
            if(best!=null)
            {
                route=best; progress=bestProgress; retained=best.Evaluate(progress); hasRetained=true;
            }
            else if(!ReferenceEquals(route,null) && (route==null || !route.isActiveAndEnabled)) { route=null; hasRetained=false; }
            previousPosition=position;wasInside=best!=null;
            return hasRetained ? retained : baseline;
        }
    }
}
