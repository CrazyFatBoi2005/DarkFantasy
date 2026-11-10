using NUnit.Framework;
using UHPA.Gait;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Collections;
using Unity.Mathematics;

namespace UHPA.Tests
{
    public sealed class ObstacleRollCurveTests
    {
        // Interval costs bound each interval's MEAN rate to the setting; a cubic inside an interval can peak up to
        // ~1.5-1.9x its mean. The product bound used before stretched crossings to ~2 s, so peaks may exceed the mean budget.
        private const float PeakFactor = 2f;
        private static UHPAObstacleRollCurve Curve(float start = 0f)
        {
            FixedList128Bytes<float> values = default;
            values.Add(-.8f); values.Add(-.2f); values.Add(.3f); values.Add(.1f); values.Add(.2f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values, start); return curve;
        }

        [Test]
        public void SamplesAndEndpointAnglesArePreservedWithoutOvershoot()
        {
            var curve = Curve(.2f);
            // IEEE-half is the intentional storage contract; assertions compare exact decoded
            // knots, rather than weakening the source-curve interpolation requirement.
            float[] samples = { Half(-.8f), Half(-.2f), Half(.3f), Half(.1f), Half(.2f) };
            for (int i = 0; i < samples.Length; i++)
                Assert.That(curve.Evaluate(.2f + .8f * i / 4f), Is.EqualTo(samples[i]).Within(1e-6f));
            for (int i = 0; i < samples.Length - 1; i++)
                for (int k = 0; k <= 100; k++)
                {
                    float value = curve.Evaluate(.2f + .8f * (i + k / 100f) / 4f);
                    Assert.That(value, Is.InRange(math.min(samples[i], samples[i + 1]) - 1e-6f,
                        math.max(samples[i], samples[i + 1]) + 1e-6f));
                }
            Assert.That(curve.Evaluate(-1f), Is.EqualTo(Half(-.8f)));
            Assert.That(curve.Evaluate(2f), Is.EqualTo(Half(.2f)));
        }

        [Test]
        public void InterpolationVelocityIsContinuousAtEveryKnotAndZeroAtEndpoints()
        {
            var curve = Curve(); const float dt = .0001f;
            for (int i = 1; i < 4; i++)
            {
                float u = i / 4f;
                float before = (curve.Evaluate(u) - curve.Evaluate(u - dt)) / dt;
                float after = (curve.Evaluate(u + dt) - curve.Evaluate(u)) / dt;
                Assert.That(math.abs(before - after), Is.LessThan(.02f));
            }
            Assert.That(math.abs((curve.Evaluate(dt) - curve.Evaluate(0f)) / dt), Is.LessThan(.02f));
            Assert.That(math.abs((curve.Evaluate(1f) - curve.Evaluate(1f - dt)) / dt), Is.LessThan(.02f));
        }

        [Test]
        public void AnalyticDerivativeBoundCoversEverySampledVelocityAndScalesWithRemainingTime()
        {
            var curve = Curve(); var late = Curve(.5f); const float dt = .0001f;
            Assert.That(late.MaximumDerivative, Is.EqualTo(curve.MaximumDerivative * 2f).Within(1e-5f));
            for (int i = 0; i < 10000; i++)
            {
                float u = i * dt;
                float derivative = math.abs((curve.Evaluate(u + dt) - curve.Evaluate(u)) / dt);
                Assert.That(derivative, Is.LessThanOrEqualTo(curve.MaximumDerivative + .003f));
            }
        }

        [Test]
        public void LateReplanKeepsTheExactGlobalProgressDerivativeBound()
        {
            const float start = .99999f;
            FixedList128Bytes<float> values = default; values.Add(0f); values.Add(1f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values, start);
            float expected = 1.5f / (1f - start);
            Assert.That(curve.MaximumDerivative, Is.EqualTo(expected).Within(expected * 1e-6f));
            Assert.That(curve.Evaluate(start + (1f - start) * .5f), Is.EqualTo(.5f).Within(1e-6f));
            values.Clear();
            for (int i = 0; i < 26; i++) values.Add(i / 25f);
            curve.SetSamples(values, start);
            // Interior linear intervals have slope 1 / remaining global progress. Endpoint
            // flattening can only increase the maximum; it must never understate that slope.
            Assert.That(curve.MaximumDerivative, Is.GreaterThanOrEqualTo(1f / (1f - start)));
            for (int i = 0; i < 167; i++)
            {
                float a = math.lerp(start, 1f, i / 168f), b = math.lerp(start, 1f, (i + 1f) / 168f);
                if (b <= a) continue;
                float derivative = math.abs((curve.Evaluate(b) - curve.Evaluate(a)) / (b - a));
                Assert.That(derivative, Is.LessThanOrEqualTo(curve.MaximumDerivative * 1.0001f));
            }
        }

        [Test]
        public void ZeroRemainingProgressIsAConstantAcceptedEndpoint()
        {
            FixedList128Bytes<float> values = default; values.Add(-.8f); values.Add(.2f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values, 1f);
            Assert.That(curve.MaximumDerivative, Is.Zero);
            Assert.That(curve.Evaluate(.5f), Is.EqualTo(Half(.2f)));
            Assert.That(curve.Evaluate(1f), Is.EqualTo(Half(.2f)));
        }

        private static float Half(float value) => (float)(half)value;

        private static UHPAObstacleRollCurve LocalizedPitch(float start = 0f)
        {
            FixedList128Bytes<float> values = default;
            for (int i = 0; i < 26; i++) values.Add(i < 12 ? 0f : 1f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values, start); return curve;
        }

        [Test]
        public void LocalPitchConstraintStretchesItsOwnIntervalInsteadOfTheWholeSwing()
        {
            var curve = LocalizedPitch();
            float uniformSeconds = curve.MaximumDerivative / 4f;
            float[] source = new float[101];
            for (int i = 0; i <= 100; i++) source[i] = curve.Evaluate(i / 100f);
            curve.BuildTiming(.6f, 4f);
            Assert.That(curve.MinimumSeconds, Is.GreaterThanOrEqualTo(.6f));
            Assert.That(curve.MinimumSeconds, Is.LessThan(uniformSeconds * .5f),
                "A localized pitch change must not impose its worst rate on the entire geometric path.");
            for (int i = 0; i <= 100; i++)
                Assert.That(curve.Evaluate(i / 100f), Is.EqualTo(source[i]), "Retiming must leave the source-angle path unchanged.");
        }

        [Test]
        public void CoupledPhysicalTimeToSourcePitchRespectsItsAnalyticVelocityBudgets()
        {
            var curve = LocalizedPitch(); const float rate = 4f, baseSeconds = .6f, dt = .00005f;
            curve.BuildTiming(baseSeconds, rate);
            float previousSource = curve.GeometryProgress(0f), previousAngle = curve.Evaluate(previousSource);
            for (int i = 1; i <= 20000; i++)
            {
                float physical = i * dt;
                float source = curve.GeometryProgress(physical), angle = curve.Evaluate(source);
                Assert.That(source, Is.InRange(previousSource - 2e-6f, 1f));
                Assert.That(math.abs(angle - previousAngle) / (dt * curve.MinimumSeconds), Is.LessThanOrEqualTo(rate * PeakFactor));
                Assert.That((source - previousSource) / dt, Is.LessThanOrEqualTo(curve.MaximumSourceDerivative * 1.003f));
                previousSource = source; previousAngle = angle;
            }
            Assert.That(curve.MinimumSeconds, Is.GreaterThanOrEqualTo(baseSeconds * curve.MaximumSourceDerivative));
        }

        [Test]
        public void TimeMapPreservesLateAnchorsAndExactTerminalZeroAndOne()
        {
            foreach (float start in new[] { 0f, .7f, .99999f })
            {
                var curve = LocalizedPitch(start); curve.BuildTiming(.6f, 4f);
                Assert.That(curve.GeometryProgress(start), Is.EqualTo(start));
                Assert.That(curve.GeometryProgress(1f), Is.EqualTo(1f));
                Assert.That(curve.Evaluate(start), Is.EqualTo(0f));
                Assert.That(curve.Evaluate(1f), Is.EqualTo(1f));
                float previous = start;
                for (int i = 0; i <= 1000; i++)
                {
                    float p = math.lerp(start, 1f, i / 1000f);
                    float source = curve.GeometryProgress(p);
                    Assert.That(math.isfinite(source), Is.True);
                    Assert.That(source, Is.InRange(previous - 2e-6f, 1f)); previous = source;
                }
            }
        }

        [Test]
        public void FlatPitchKeepsExactIdentityTimingAndItsUnretimedBaseline()
        {
            FixedList128Bytes<float> values = default;
            for (int i = 0; i < 26; i++) values.Add(0f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values); curve.BuildTiming(.6f, 4f);
            Assert.That(curve.BaseSeconds, Is.EqualTo(.6f));
            Assert.That(curve.MinimumSeconds, Is.EqualTo(.6f).Within(1e-6f));
            Assert.That(curve.MaximumSourceDerivative, Is.EqualTo(1f));
            for (int i = 0; i <= 100; i++)
                Assert.That(curve.GeometryProgress(i / 100f), Is.EqualTo(i / 100f));
        }

        [Test]
        public void SameTransferRebuildCanReuseBaselineWithoutCompoundingTimeStretch()
        {
            var curve = LocalizedPitch(); curve.BuildTiming(.6f, 4f);
            float duration = curve.MinimumSeconds;
            FixedList128Bytes<float> values = default;
            for (int i = 0; i < 26; i++) values.Add(i < 12 ? 0f : 1f);
            for (int rebuild = 0; rebuild < 3; rebuild++)
            {
                float originalBase = curve.BaseSeconds;
                curve.SetSamples(values); curve.BuildTiming(originalBase, 4f);
                Assert.That(curve.BaseSeconds, Is.EqualTo(.6f));
                Assert.That(curve.MinimumSeconds, Is.EqualTo(duration).Within(1e-6f));
            }
        }

        [Test]
        public void NoTimingTableKeepsIdentityAndCompactCurveStaysWithinItsOriginalPayloadBudget()
        {
            var curve = Curve();
            for (int i = 0; i <= 100; i++) Assert.That(curve.GeometryProgress(i / 100f), Is.EqualTo(i / 100f));
            Assert.That(UnsafeUtility.SizeOf<UHPAObstacleRollCurve>(), Is.LessThanOrEqualTo(176),
                "Two compact tables and timing scalars must not grow the large gait state's outgoing-copy payload.");
        }

        [TestCase(false, 0f)] [TestCase(true, 0f)]
        [TestCase(false, .65f)] [TestCase(true, .65f)]
        public void MultiChannelClockBoundsActualComposedPitchSupportAndRootRates(bool trailing, float start)
        {
            var curve = LocalizedPitch(start);
            const float baseSeconds = .6f, rollRate = 4f, supportStart = .2f, supportEnd = -1f;
            const float rootDistance = .18f, rootSpeed = .5f, peak = .4f;
            float planStart = start > 0f ? .2f : 0f;
            curve.BuildTiming(baseSeconds, rollRate, planStart, supportStart, supportEnd,
                rootDistance, rootSpeed, trailing, peak);
            Assert.That(curve.MinimumSeconds, Is.GreaterThanOrEqualTo(baseSeconds));
            float previousSource = start, previousAngle = curve.Evaluate(start);
            float previousSupport = Support(start, planStart, supportStart, supportEnd, peak);
            float previousRoot = Root(start, planStart, rootDistance, trailing, peak);
            const int count = 20000;
            float peakPitch = 0f, peakSupport = 0f;
            float physicalDt = (1f - start) / count;
            for (int i = 1; i <= count; i++)
            {
                float physical = math.lerp(start, 1f, i / (float)count);
                float source = curve.GeometryProgress(physical), angle = curve.Evaluate(source);
                float support = Support(source, planStart, supportStart, supportEnd, peak);
                float root = Root(source, planStart, rootDistance, trailing, peak);
                float seconds = physicalDt * curve.MinimumSeconds;
                Assert.That(source, Is.InRange(previousSource - 2e-6f, 1f));
                peakPitch = math.max(peakPitch, math.abs(angle - previousAngle) / seconds);
                peakSupport = math.max(peakSupport, math.abs(support - previousSupport) / seconds);
                Assert.That(math.abs(root - previousRoot) / seconds, Is.LessThanOrEqualTo(rootSpeed * 1.01f), "Root translation rate");
                previousSource = source; previousAngle = angle; previousSupport = support; previousRoot = root;
            }
            Assert.That(peakPitch, Is.LessThanOrEqualTo(rollRate * PeakFactor), "Swing pitch rate peak");
            Assert.That(peakSupport, Is.LessThanOrEqualTo(rollRate * PeakFactor), "Supporting roll rate peak");
            Assert.That(curve.GeometryProgress(1f), Is.EqualTo(1f));
        }

        [Test]
        public void ExplicitChannelTimingDoesNotImposeAnUnrelatedGlobalSourceSpeedBudget()
        {
            foreach (float rate in new[] { .5f, 1f, 4f, 10f })
            {
                var legacy = LocalizedPitch(); var coupled = legacy;
                legacy.BuildTiming(.6f, rate);
                coupled.BuildTiming(.6f, rate, 0f, 0f, 0f, 0f, 1f, false, .4f);
                Assert.That(coupled.MinimumSeconds, Is.LessThanOrEqualTo(legacy.MinimumSeconds + 1e-6f));
                Assert.That(coupled.MinimumSeconds, Is.GreaterThanOrEqualTo(.6f), "The clock never runs faster than the base swing time.");
                for (int i = 0; i <= 100; i++)
                    Assert.That(coupled.Evaluate(i / 100f), Is.EqualTo(legacy.Evaluate(i / 100f)), "Only the clock changes.");
            }
        }

        [TestCase(false)] [TestCase(true)]
        public void FlatPitchStillRespectsTheCoupledSupportAndRootChannels(bool trailing)
        {
            FixedList128Bytes<float> values = default;
            for (int i = 0; i < 26; i++) values.Add(0f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values);
            curve.BuildTiming(.2f, 1f, 0f, .2f, -1f, .3f, .4f, trailing, .4f);
            float lastSupport = .2f, lastRoot = 0f;
            for (int i = 1; i <= 10000; i++)
            {
                float source = curve.GeometryProgress(i / 10000f);
                float support = Support(source, 0f, .2f, -1f, .4f);
                float root = Root(source, 0f, .3f, trailing, .4f);
                float seconds = curve.MinimumSeconds / 10000f;
                Assert.That(math.abs(support - lastSupport) / seconds, Is.LessThanOrEqualTo(1.01f));
                Assert.That(math.abs(root - lastRoot) / seconds, Is.LessThanOrEqualTo(.404f));
                lastSupport = support; lastRoot = root;
            }
        }

        private static float Support(float source, float planStart, float from, float to, float peak)
            => math.lerp(from, to, GaitMath.SmootherStep(math.saturate((source - planStart) / (1f - planStart)) / peak));

        private static float Root(float source, float planStart, float distance, bool trailing, float peak)
        {
            float local = math.saturate((source - planStart) / (1f - planStart));
            return distance * local; // the root now travels linearly through trail and lead transfers alike
        }

        [Test]
        public void TwoPointCurveHasExactCubicMaximumDerivative()
        {
            FixedList128Bytes<float> values = default; values.Add(0f); values.Add(1f);
            var curve = new UHPAObstacleRollCurve(); curve.SetSamples(values);
            Assert.That(curve.MaximumDerivative, Is.EqualTo(1.5f).Within(1e-6f));
            Assert.That(curve.Evaluate(.5f), Is.EqualTo(.5f).Within(1e-6f));
            curve.Invalidate(); Assert.That(curve.IsValid, Is.False);
        }
    }
}
