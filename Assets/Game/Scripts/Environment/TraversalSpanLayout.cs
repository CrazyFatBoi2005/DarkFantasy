using UnityEngine;

namespace DarkFantasy
{
    public readonly struct TraversalSpanLayout
    {
        public const float MinimumRun = .1f;
        public const float MinimumRise = .01f;
        public const float MinimumWidth = .1f;
        public const float MinimumRiserLimit = .01f;
        public const int MaximumSteps = 256;

        public Vector3 LowerLanding { get; }
        public Vector3 UpperLanding { get; }
        public Vector3 Direction { get; }
        public float Run { get; }
        public float Rise { get; }
        public float Width { get; }
        public int Steps { get; }
        public float Riser => Rise / Steps;
        public float Tread => Run / Steps;
        public float Angle => Mathf.Atan2(Rise, Run) * Mathf.Rad2Deg;

        private TraversalSpanLayout(Vector3 lower, Vector3 upper, Vector3 direction, float run, float width, int steps)
        {
            LowerLanding = lower;
            UpperLanding = upper;
            Direction = direction;
            Run = run;
            Rise = upper.y - lower.y;
            Width = width;
            Steps = steps;
        }

        public static bool TryMeasure(Vector3 first, Vector3 second, float width, bool ramp, float maxRiser,
            out TraversalSpanLayout layout, out string error)
        {
            layout = default;
            if (!Finite(first) || !Finite(second) || !float.IsFinite(width) || width < MinimumWidth)
            {
                error = $"Use finite landing coordinates and a width of at least {MinimumWidth:F2} m.";
                return false;
            }

            Vector3 lower = first.y <= second.y ? first : second;
            Vector3 upper = first.y <= second.y ? second : first;
            Vector3 horizontal = Vector3.ProjectOnPlane(upper - lower, Vector3.up);
            float run = horizontal.magnitude;
            float rise = upper.y - lower.y;
            if (!float.IsFinite(run) || !float.IsFinite(rise) || run < MinimumRun || rise < MinimumRise)
            {
                error = $"Landings need at least {MinimumRun:F2} m of horizontal run and {MinimumRise:F2} m of rise.";
                return false;
            }

            int steps = 1;
            if (!ramp)
            {
                if (!float.IsFinite(maxRiser) || maxRiser < MinimumRiserLimit)
                {
                    error = $"Maximum riser height must be at least {MinimumRiserLimit:F2} m.";
                    return false;
                }

                float count = rise / maxRiser;
                if (count > MaximumSteps)
                {
                    error = $"This stair flight would need more than {MaximumSteps} steps.";
                    return false;
                }

                steps = Mathf.CeilToInt(count);
            }

            layout = new TraversalSpanLayout(lower, upper, horizontal / run, run, width, steps);
            error = null;
            return true;
        }

        private static bool Finite(Vector3 value) => float.IsFinite(value.x) && float.IsFinite(value.y) && float.IsFinite(value.z);
    }
}
