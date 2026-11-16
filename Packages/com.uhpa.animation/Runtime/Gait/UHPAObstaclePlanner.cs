using AOT;
using System.Runtime.InteropServices;
using UHPA.Baked;
using Unity.Burst;
using Unity.Mathematics;

namespace UHPA.Gait
{
    /// <summary>Coarse native calls for obstacle math; all perception stays in the shared query batch.</summary>
    [BurstCompile]
    public static class UHPAObstaclePlanner
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void SweepDelegate(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in float3 direction);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void AnkleDelegate(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void LandingDelegate(ref UHPAFootGaitState foot, in float3 target, int left,
            in UHPAGaitState state, in UHPALimbData limb, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, ref float3 landingRoot, int neutral, out float3 result, out int pairedAdmission);

        private static readonly SweepDelegate Sweep;
        private static readonly AnkleDelegate Ankle;
        private static readonly LandingDelegate Landing;

        static UHPAObstaclePlanner()
        {
            Sweep = BurstCompiler.CompileFunctionPointer<SweepDelegate>(SweepNative).Invoke;
            Ankle = BurstCompiler.CompileFunctionPointer<AnkleDelegate>(AnkleNative).Invoke;
            Landing = BurstCompiler.CompileFunctionPointer<LandingDelegate>(LandingNative).Invoke;
        }

        /// <summary>Compile at host setup, never on the first curb frame.</summary>
        public static void Warmup() { }

        [BurstDiscard]
        internal static void TrySweep(ref bool executed, ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in float3 direction)
        { if (!BurstCompiler.IsEnabled) return; Sweep(ref foot, limb, state, body, settings, direction); executed = true; }

        [BurstDiscard]
        internal static void TryAnkle(ref bool executed, ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
        { if (!BurstCompiler.IsEnabled) return; Ankle(ref foot, limb, state, body, settings, input); executed = true; }

        [BurstDiscard]
        internal static void TryLanding(ref bool executed, ref UHPAFootGaitState foot, in float3 target, bool left,
            in UHPAGaitState state, in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitInput input, ref float3 landingRoot, bool neutral, ref float3 result, ref bool pairedAdmission)
        {
            pairedAdmission = false;
            if (!BurstCompiler.IsEnabled) return;
            Landing(ref foot, target, left ? 1 : 0, state, limb, body, settings, input, ref landingRoot, neutral ? 1 : 0, out result, out int proof);
            pairedAdmission = proof != 0; executed = true;
        }

        [BurstCompile(DisableDirectCall = true, CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        [MonoPInvokeCallback(typeof(SweepDelegate))]
        private static void SweepNative(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in float3 direction)
            => GaitCycle.ObstacleSweepExtentsCore(ref foot, limb, state, body, settings, direction);

        [BurstCompile(DisableDirectCall = true, CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        [MonoPInvokeCallback(typeof(AnkleDelegate))]
        private static void AnkleNative(ref UHPAFootGaitState foot, in UHPALimbData limb,
            in UHPAGaitState state, in UHPABodyData body, in UHPAGaitSettings settings, in UHPAGaitInput input)
            => GaitCycle.ConstrainObstacleAnkleCore(ref foot, limb, state, body, settings, input);

        [BurstCompile(DisableDirectCall = true, CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        [MonoPInvokeCallback(typeof(LandingDelegate))]
        private static void LandingNative(ref UHPAFootGaitState foot, in float3 target, int left,
            in UHPAGaitState state, in UHPALimbData limb, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitInput input, ref float3 landingRoot, int neutral, out float3 result, out int pairedAdmission)
        {
            result = GaitCycle.PlanObstacleLandingCore(ref foot, target, left != 0, state, limb, body, settings, input, ref landingRoot, neutral != 0, out bool proof);
            pairedAdmission = proof ? 1 : 0;
        }
    }
}
