using AOT;
using System.Runtime.InteropServices;
using UHPA.Baked;
using Unity.Burst;

namespace UHPA.Gait
{
    /// <summary>Cached native entry points for the pure traversal searches. Compile before routes start,
    /// so planning does not interpret hundreds of complete trajectories on the Mono main thread.</summary>
    [BurstCompile]
    public static class UHPATraversalPlanner
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void VaultDelegate(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, in UHPAGaitOutput output,
            in GaitCycle.VaultPlanContext context, out GaitCycle.VaultPlanChoice choice);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int MantleDelegate(in UHPAMantleResult result, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAMantleQueryInput input, out UHPAMantlePlan plan);

        private static readonly VaultDelegate Vault;
        private static readonly MantleDelegate Mantle;

        static UHPATraversalPlanner()
        {
            Vault = BurstCompiler.CompileFunctionPointer<VaultDelegate>(PlanVault).Invoke;
            Mantle = BurstCompiler.CompileFunctionPointer<MantleDelegate>(PlanMantle).Invoke;
        }

        /// <summary>Call during host setup; synchronous Burst compilation must not occur at an obstacle.</summary>
        public static void Warmup() { }

        // Burst callers already compile the search as part of their job. Only Mono needs dispatch.
        [BurstDiscard]
        internal static void TryVault(ref bool executed, ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, in UHPAGaitOutput output,
            in GaitCycle.VaultPlanContext context, out GaitCycle.VaultPlanChoice choice)
        {
            Vault(ref state, body, settings, input, output, context, out choice);
            executed = true;
        }

        public static bool TryPlanMantle(in UHPAMantleResult result, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAMantleQueryInput input, out UHPAMantlePlan plan)
            => Mantle(result, body, settings, input, out plan) != 0;

        [BurstCompile(DisableDirectCall = true, CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        [MonoPInvokeCallback(typeof(VaultDelegate))]
        private static void PlanVault(ref UHPAGaitState state, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAGaitInput input, in UHPAGaitOutput output,
            in GaitCycle.VaultPlanContext context, out GaitCycle.VaultPlanChoice choice)
            => GaitCycle.VaultArmSearch(ref state, body, settings, input, output, context, out choice);

        [BurstCompile(DisableDirectCall = true, CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.High)]
        [MonoPInvokeCallback(typeof(MantleDelegate))]
        private static int PlanMantle(in UHPAMantleResult result, in UHPABodyData body,
            in UHPAGaitSettings settings, in UHPAMantleQueryInput input, out UHPAMantlePlan plan)
            => MantleCycle.TryPlan(result, body, settings, input, out plan) ? 1 : 0;
    }
}
