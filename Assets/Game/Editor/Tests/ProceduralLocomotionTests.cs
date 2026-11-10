using System.Text.RegularExpressions;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Utils;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// Covers every stateless piece of the procedural locomotion rig. Nothing here touches a
    /// scene: the maths is deliberately separated from the MonoBehaviours so it can be run
    /// without an Animator, exactly like MovementSpeedTests does for the controller.
    /// </summary>
    public class ProceduralLocomotionTests
    {
        /// <summary>Measured off zombie-rigged.fbx on 2026-07-27. Used so the derived
        /// values in these tests read against a real character, not invented numbers.</summary>
        private static RigMetrics Zombie()
        {
            return new RigMetrics
            {
                Height = 1.8115f,
                LegLength = 0.5191f,
                Thigh = 0.3242f,
                Shin = 0.1391f,
                StanceWidth = 0.3640f,
                AnkleHeight = 0.0605f,
                HipToJointDrop = -0.0030f,
                RootToSole = 0.9264f,
                ArmLength = 0.5009f,
                HeadSize = 0.6910f,
                TorsoLength = 0.6021f,
            };
        }

        [Test]
        public void LiveFootSwingPublishesMoreThanFourArcPoses()
        {
            var m = Zombie();
            var planner = new FootPlanner { ContinuousSwing = true };
            float stride = m.Scaled(.7f);
            planner.Reset(Vector3.zero, Vector3.forward, Vector3.up, StridePhase.StepInterval(stride), m);
            var samples = new System.Collections.Generic.HashSet<Vector3>();
            Vector3 ground = Vector3.zero;
            float displacement = stride * .8f * FrameSeconds;
            bool began = false;
            for (int frame = 0; frame < 600; frame++)
            {
                ground += Vector3.forward * displacement;
                PlannerFrame(planner, m, Wrongness.Evaluate(0f), true, ground,
                    Vector3.forward, displacement, FlatGround(), Vector3.forward);
                if (planner.Left.Swinging) { began = true; samples.Add(planner.Left.Position); }
                else if (began) break;
            }
            Assert.That(samples.Count, Is.GreaterThan(8), "Live mode must bypass the old four-pose swing grid.");
        }

        [Test]
        public void RigMetrics_LegChainIsThighPlusShin()
        {
            Assert.That(Zombie().LegChain, Is.EqualTo(0.4633f).Within(1e-4f));
        }

        [Test]
        public void RigMetrics_ReachLimitComesFromTheChainNotTheHipHeight()
        {
            RigMetrics m = Zombie();

            Assert.That(m.ReachLimit, Is.EqualTo(0.98f * m.LegChain).Within(1e-5f));
            Assert.That(
                m.ReachLimit,
                Is.LessThan(m.LegLength),
                "The knee sits low on this rig: the bone chain is shorter than hip height, " +
                "so using LegLength as the reach limit would ask for a pose the leg cannot hit.");
        }

        [Test]
        public void RigMetrics_HipToJointDropReconcilesHipHeightWithTheChain()
        {
            RigMetrics m = Zombie();

            Assert.That(m.IkRootHeight, Is.EqualTo(m.LegLength - m.HipToJointDrop).Within(1e-6f));
            Assert.That(m.RestLegSpan, Is.EqualTo(m.LegLength - m.HipToJointDrop - m.AnkleHeight).Within(1e-6f));

            Assert.That(
                m.RestLegSpan,
                Is.GreaterThan(m.ReachLimit),
                "LegLength is measured Hips-to-sole while the chain starts at the UpperLeg joint. " +
                "On this rig the joints sit level with the pelvis, so standing the hips at LegLength " +
                "asks the chain to span more than it has even with zero stride. Anything computing a " +
                "rest height must go through HipsHeightForReach, not LegLength.");
        }

        [Test]
        public void RigMetrics_HipsHeightForReachKeepsAStridingFootInsideTheChainForTheWholeStance()
        {
            RigMetrics m = Zombie();
            float stride = m.Scaled(0.7f);              // spec 12: strideFactor 0.7
            float plantAhead = stride * 0.5f;           // spec 12: the foot plants half a stride ahead of the hips

            // The reach-critical instant is the end of stance, not the plant. A planted foot
            // holds a world position while the hips walk away from it, so its offset only comes
            // back to a mirror image of the plant because the trigger period agrees with the
            // plant offset: a step every half stride, two feet alternating, so a given foot
            // holds for exactly one stride of travel. Feed StridePhase the stride itself and
            // that becomes two strides, the foot ends up 1.5 strides behind, and no hips height
            // exists that keeps it reachable.
            float travelWhilePlanted = StridePhase.StepInterval(stride) * StridePhase.StepsPerStride;
            float offsetAtLiftOff = plantAhead - travelWhilePlanted;

            Assert.That(
                offsetAtLiftOff,
                Is.EqualTo(-plantAhead).Within(1e-5f),
                "Plant and lift-off must be mirror images, otherwise one end of the stance sits " +
                "further out than the hips height was ever solved for.");

            float hips = m.HipsHeightForReach(plantAhead);
            float span = hips - m.HipToJointDrop - m.AnkleHeight;

            for (int i = 0; i <= 20; i++)
            {
                float offset = Mathf.Lerp(plantAhead, offsetAtLiftOff, i / 20f);
                float distance = Mathf.Sqrt(span * span + offset * offset);

                Assert.That(
                    distance,
                    Is.LessThanOrEqualTo(m.ReachLimit + 1e-5f),
                    "The whole point of the metric: the foot stays reachable for the whole stance. " +
                    "Fore-aft offset " + offset + " is outside the chain at this hips height.");
            }

            Assert.That(
                hips,
                Is.LessThan(m.LegLength),
                "The pelvis has to stand lower than LegLength for the stride to be reachable at all.");
        }

        [Test]
        public void RigMetrics_HipsHeightForReachClampsInsteadOfGoingNaN()
        {
            RigMetrics m = Zombie();

            float impossible = m.HipsHeightForReach(m.LegChain * 10f);

            Assert.That(float.IsNaN(impossible), Is.False, "A negative square root must not escape.");
            Assert.That(
                impossible,
                Is.EqualTo(m.AnkleHeight + m.HipToJointDrop).Within(1e-6f),
                "Past the chain the best the hips can do is sit level with the target.");
        }

        [Test]
        public void RigMetrics_FactorsScaleWithTheRig()
        {
            RigMetrics m = Zombie();

            Assert.That(m.Scaled(0.7f), Is.EqualTo(0.7f * m.LegLength).Within(1e-5f));

            RigMetrics twice = m;
            twice.LegLength = m.LegLength * 2f;
            Assert.That(
                twice.Scaled(0.7f),
                Is.EqualTo(2f * m.Scaled(0.7f)).Within(1e-5f),
                "Doubling the rig must double every derived length without touching the factor.");
        }

        [Test]
        public void StridePhase_AStepIsHalfAStrideSoEachFootHoldsForExactlyOne()
        {
            RigMetrics m = Zombie();
            float stride = m.Scaled(0.7f);
            float interval = StridePhase.StepInterval(stride);

            Assert.That(
                interval,
                Is.EqualTo(stride * 0.5f).Within(1e-6f),
                "A stride is the full cycle and holds one step per foot.");

            bool step;
            int steps = 0;
            float accum = 0f;
            for (int i = 0; i < 4; i++)          // quarters of a stride: exact in binary floats
            {
                accum = StridePhase.Advance(accum, stride / 4f, interval, out step);
                if (step)
                {
                    steps++;
                }
            }

            Assert.That(
                steps,
                Is.EqualTo(StridePhase.StepsPerStride),
                "One stride of travel is two footfalls. Trigger once per stride instead and a " +
                "given foot only re-plants every second stride, dragging it a stride and a half " +
                "behind the hips — past the reach limit, where TwoBoneIk straightens and the " +
                "foot slides off its world target.");
        }

        [Test]
        public void StridePhase_TriggersExactlyAtTheStepInterval()
        {
            bool step;
            float accum = StridePhase.Advance(0f, 0.3f, 0.5f, out step);
            Assert.That(step, Is.False);
            Assert.That(accum, Is.EqualTo(0.3f).Within(1e-5f));

            accum = StridePhase.Advance(accum, 0.2f, 0.5f, out step);
            Assert.That(step, Is.True, "Reaching the step interval exactly must fire the step.");
            Assert.That(accum, Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void StridePhase_CarriesTheRemainder()
        {
            bool step;
            float accum = StridePhase.Advance(0f, 0.8f, 0.5f, out step);

            Assert.That(step, Is.True);
            Assert.That(
                accum,
                Is.EqualTo(0.3f).Within(1e-5f),
                "Dropping the remainder would make fast movement drift out of phase.");
        }

        [Test]
        public void StridePhase_OneHugeFrameFiresOneStepAndBanksNoBacklog()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));

            // A hitch at sprint speed, or a replicated position snapping after a netcode
            // correction: one frame covering twenty step intervals at once.
            bool step;
            float accum = StridePhase.Advance(0f, interval * 20f, interval, out step);

            Assert.That(step, Is.True);
            Assert.That(
                accum,
                Is.LessThan(interval),
                "Subtracting a single interval would leave a carry of nineteen more, and the "
                + "planner would then fire a footfall every frame until the backlog drained.");

            // The frames after the hitch: the body is standing still, so no foot may move.
            for (int i = 0; i < 5; i++)
            {
                accum = StridePhase.Advance(accum, 0f, interval, out step);
                Assert.That(step, Is.False, "Standing still must never produce a step, frame " + i);
            }
        }

        [Test]
        public void StridePhase_TurningInPlaceStillSteps()
        {
            RigMetrics m = Zombie();
            float yawRate = 180f * Mathf.Deg2Rad;      // half a turn per second
            float displacement = yawRate * 0.5f * (m.StanceWidth * 0.5f);

            // Initialised because the loop condition reads it before the first Advance call:
            // C# definite-assignment does not accept an `out` write from inside the body there.
            bool step = false;
            float accum = 0f;
            for (int i = 0; i < 60 && !step; i++)
            {
                accum = StridePhase.Advance(
                    accum, displacement / 60f * 2f, StridePhase.StepInterval(m.Scaled(0.7f)), out step);
            }

            Assert.That(step, Is.True, "Spinning on the spot must eventually trigger a step.");
        }

        [Test]
        public void StridePhase_ZeroStepIntervalNeverSteps()
        {
            bool step;
            float accum = StridePhase.Advance(5f, 5f, 0f, out step);

            Assert.That(step, Is.False, "A zero stride must not divide by zero or spin the planner.");
            Assert.That(
                accum,
                Is.EqualTo(5f).Within(1e-5f),
                "The banked distance must survive untouched. Stride is strideFactor * LegLength, so "
                + "a zero typed into the inspector while tuning is the ordinary way to reach this "
                + "path — losing the accumulator there would reset the gait on every keystroke.");
        }

        [Test]
        public void StridePhase_StepDistanceCarriesTheYawTermTheAccumulatorIsFedWith()
        {
            RigMetrics m = Zombie();
            const float dt = 1f / 60f;
            float travel = 1f * dt;
            const float yawRate = 2.4f;

            float distance = StridePhase.StepDistance(travel, yawRate, m.StanceWidth, dt);

            Assert.That(
                distance,
                Is.EqualTo(travel + yawRate * m.StanceWidth * 0.5f * dt).Within(1e-7f),
                "Spec 12, 'Планировщик шага': strideAccum += |YawRate| * stanceWidth/2. Half the "
                + "stance is the lever arm the foot rides on while the body pivots.");

            Assert.That(
                StridePhase.StepDistance(travel, -yawRate, m.StanceWidth, dt),
                Is.EqualTo(distance).Within(1e-7f),
                "Which way the body turns cannot matter: the foot sweeps the same arc either way.");

            Assert.That(
                distance / dt,
                Is.GreaterThan(1f),
                "This — not the body's linear speed — is the rate SwingTiming.Duration has to be "
                + "given. It exceeds the linear speed by the whole yaw term, so a duration solved "
                + "against the linear speed is fitted to a gap that is never delivered.");
        }

        /// <summary>
        /// Seconds between two consecutive footfalls, obtained by running the real accumulator
        /// rather than by re-deriving <c>stepInterval / rate</c>. A test that recomputes
        /// SwingTiming's own expression agrees with it whatever that expression happens to be;
        /// this one disagrees the moment the duration is solved against a different quantity than
        /// the trigger — which is exactly what a missing yaw term is.
        ///
        /// The shortest observed gap is used, and frame quantisation can shorten it by at most
        /// one frame (the carry left by <c>accum %= interval</c> is below one frame's distance),
        /// so with a step far below the gap this is a safe stand-in for the continuous gap.
        /// </summary>
        private static float MeasuredStepGapSeconds(float stepInterval, float perFrame, float dt)
        {
            const int maxFrames = 200000;
            if (perFrame <= 0f)
            {
                return float.PositiveInfinity;
            }

            float accum = 0f;
            bool step = false;

            // Run up to the first footfall so the measurement starts on a trigger boundary.
            for (int i = 0; i < maxFrames && !step; i++)
            {
                accum = StridePhase.Advance(accum, perFrame, stepInterval, out step);
            }

            float shortest = float.PositiveInfinity;
            for (int gapIndex = 0; gapIndex < 4; gapIndex++)
            {
                int frames = 0;
                step = false;
                while (frames < maxFrames && !step)
                {
                    accum = StridePhase.Advance(accum, perFrame, stepInterval, out step);
                    frames++;
                }

                if (!step)
                {
                    return float.PositiveInfinity;
                }

                shortest = Mathf.Min(shortest, frames * dt);
            }

            return shortest;
        }

        [Test]
        public void SwingTiming_SwingAlwaysFinishesBeforeThatSameFootIsDueAgain()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));
            const float dt = 1e-4f;          // fine enough that the quantised gap stands in for the real one
            const float ceiling = 0.6f;

            int stepIndex = 0;
            foreach (float speed in new[] { 0f, 0.3f, 1f, 2.8f, 5f, 12f })
            {
                foreach (float yawRate in new[] { 0f, 1.66f, 3f, 6f })
                {
                    float perFrame = StridePhase.StepDistance(speed * dt, yawRate, m.StanceWidth, dt);
                    if (perFrame <= 0f)
                    {
                        continue;        // standing perfectly still: no trigger ever falls due
                    }

                    float gap = MeasuredStepGapSeconds(interval, perFrame, dt);
                    float rate = perFrame / dt;

                    foreach (float duty in new[] { 0.7f, 1f, 1.4f, SwingTiming.MaxDuty, 5f })
                    {
                        foreach (float jitter in new[] { 0f, 0.2f })
                        {
                            float duration =
                                SwingTiming.Duration(interval, rate, duty, ceiling, jitter, stepIndex++);

                            Assert.That(
                                duration,
                                Is.LessThan(SwingTiming.GapsPerSwing * gap),
                                "speed " + speed + ", yaw " + yawRate + ", duty " + duty + ", jitter "
                                + jitter + ": the swing outlives that foot's own next trigger, so the "
                                + "footfall lands on a foot already in the air. The planner cannot "
                                + "honour it and the accumulator has already spent the distance, so "
                                + "the planted foot holds its world target while the body travels on "
                                + "and the leg is dragged past its reach limit.");

                            Assert.That(
                                duration,
                                Is.LessThanOrEqualTo(ceiling + 1e-6f),
                                "The ceiling has to survive the jitter. Applied on top of an "
                                + "already-capped duration it returns ceiling * (1 + jitter), so the "
                                + "cap is not a cap; it is reserved inside Duration instead.");
                        }
                    }
                }
            }
        }

        [Test]
        public void SwingTiming_TurningOnTheSpotShortensTheSwingLikeTravellingDoes()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));
            const float dt = 1f / 60f;
            const float ceiling = 0.6f;
            const float yawRate = 6f;        // ~344 deg/s: one fast mouse flick, body standing still

            float rate = StridePhase.StepDistance(0f, yawRate, m.StanceWidth, dt) / dt;
            Assert.That(rate, Is.EqualTo(yawRate * m.StanceWidth * 0.5f).Within(1e-5f));

            float gap = interval / rate;
            float duration = SwingTiming.Duration(interval, rate, 0.7f, ceiling, 0f, 0);

            Assert.That(
                duration,
                Is.EqualTo(gap * 0.7f).Within(1e-5f),
                "Pivoting fills the accumulator at |yawRate| * stanceWidth/2, so footfalls fall due "
                + "every " + gap + " s even though the body has not moved. Solving the duration "
                + "against the body's linear speed — zero here — returns the ceiling " + ceiling
                + " s, more than three times the gap, and every trigger after the first lands on a "
                + "foot still in the air.");

            Assert.That(duration, Is.LessThan(ceiling));
        }

        [Test]
        public void SwingTiming_DutyAboveOneOpensTheFlightPhase()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));
            const float rate = 5f;           // sprintSpeed, the rate F_SprintLane is built around
            float gap = interval / rate;

            Assert.That(
                SwingTiming.Duration(interval, rate, 0.7f, 0.6f, 0f, 0),
                Is.LessThan(gap),
                "Below one gap there is double support for part of every cycle.");

            Assert.That(
                SwingTiming.Duration(interval, rate, 1.5f, 0.6f, 0f, 0),
                Is.GreaterThan(gap * 1.4f),
                "Spec 12, 'Проводка стопы': above the running threshold both feet may be airborne "
                + "at once and the flight phase has to appear on its own, with no separate 'run' "
                + "state. Clamping duty to 1 caps the swing at one footfall gap, which holds double "
                + "support at or above zero forever — the character can never leave the ground and "
                + "F_SprintLane reads as very fast walking.");

            Assert.That(
                SwingTiming.Duration(interval, rate, 99f, 10f, 0f, 0),
                Is.LessThan(gap * SwingTiming.GapsPerSwing),
                "...but never past that same foot's own next trigger, which is two footfalls away, "
                + "not one, because the feet alternate.");
        }

        [Test]
        public void SwingTiming_StandingStillClampsInsteadOfDividingByZero()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));
            const float ceiling = 0.6f;

            float duration = SwingTiming.Duration(interval, 0f, 0.7f, ceiling, 0f, 0);

            Assert.That(float.IsInfinity(duration) || float.IsNaN(duration), Is.False);
            Assert.That(duration, Is.EqualTo(ceiling).Within(1e-5f), "Clamps to the ceiling, not to zero.");

            for (int step = 0; step < 32; step++)
            {
                Assert.That(
                    SwingTiming.Duration(interval, 0f, 0.7f, ceiling, 0.2f, step),
                    Is.LessThanOrEqualTo(ceiling + 1e-6f),
                    "Step " + step + ": with the gap infinite the ceiling is the only bound left, so "
                    + "this is where jitter applied on top of the result shows up as ceiling * 1.2.");
            }

            Assert.That(
                SwingTiming.Duration(0f, 4f, 0.7f, ceiling, 0f, 0),
                Is.EqualTo(ceiling).Within(1e-5f),
                "A zero stride typed into the inspector while tuning must not divide by zero either.");
        }

        [Test]
        public void SwingTiming_JitterIsSymmetricAndBounded()
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));
            const float rate = 1f;
            const float duty = 0.7f;
            const float ceiling = 10f;       // far above the gap, so only the jitter moves the result
            float nominal = interval / rate * duty;

            Assert.That(
                SwingTiming.Duration(interval, rate, duty, ceiling, 0f, 0),
                Is.EqualTo(nominal).Within(1e-6f),
                "Zero wrongness must not jitter.");

            bool sawShorter = false;
            bool sawLonger = false;
            for (int step = 0; step < 32; step++)
            {
                float jittered = SwingTiming.Duration(interval, rate, duty, ceiling, 0.2f, step);

                Assert.That(jittered, Is.InRange(nominal * 0.8f - 1e-5f, nominal * 1.2f + 1e-5f));
                sawShorter |= jittered < nominal - 1e-4f;
                sawLonger |= jittered > nominal + 1e-4f;
            }

            Assert.That(
                sawShorter && sawLonger,
                Is.True,
                "The jitter has to go both ways. Reserving its room inside the budget must not turn "
                + "it into a one-sided shortening of every step.");

            Assert.That(
                SwingTiming.Duration(interval, rate, duty, ceiling, 0.2f, 7),
                Is.EqualTo(SwingTiming.Duration(interval, rate, duty, ceiling, 0.2f, 7)).Within(1e-6f),
                "Must be a pure function of the step index — a Random call here would desync "
                + "every client's gait and make the bug unreproducible.");
        }

        [Test]
        public void TwoBoneIk_ReachableTargetIsHitExactly()
        {
            RigMetrics m = Zombie();
            var root = new Vector3(0f, m.LegLength, 0f);
            var target = new Vector3(0.1f, m.LegLength - m.ReachLimit * 0.9f, 0.1f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(Vector3.Distance(end, target), Is.LessThan(1e-3f));
            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f), "Thigh must not stretch.");
            Assert.That(Vector3.Distance(mid, end), Is.EqualTo(m.Shin).Within(1e-3f), "Shin must not stretch.");
        }

        [Test]
        public void TwoBoneIk_UnreachableTargetStraightensInsteadOfStretching()
        {
            RigMetrics m = Zombie();
            var root = Vector3.zero;
            var target = new Vector3(0f, -(m.LegChain * 3f), 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(
                Vector3.Distance(root, end),
                Is.EqualTo(m.LegChain).Within(1e-3f),
                "Out of range the leg extends to its full chain and stops — it must never stretch.");
            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f));
        }

        [Test]
        public void TwoBoneIk_TargetInsideTheFoldedLengthStopsInsteadOfTurningTheLegInsideOut()
        {
            RigMetrics m = Zombie();
            var root = Vector3.zero;

            // 0.1851 m on this rig. A human thigh and shin are near enough equal that this floor
            // is almost zero and never bites; here the thigh is 2.33x the shin, so it is 40% of
            // the whole chain and every crouch, step-up and Wrongness deformation runs into it.
            float folded = Mathf.Abs(m.Thigh - m.Shin);
            var target = new Vector3(0f, -folded * 0.5f, 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(Vector3.Distance(root, mid), Is.EqualTo(m.Thigh).Within(1e-3f), "Thigh must not stretch.");
            Assert.That(
                Vector3.Distance(mid, end), Is.EqualTo(m.Shin).Within(1e-3f),
                "Shin must not stretch. Take the target as given inside the folded length and the " +
                "returned triangle stops matching the bones: the shin comes out 61% over length and " +
                "the knee lands below the ankle — the leg inverted and punched through the floor.");
            Assert.That(
                Vector3.Distance(root, end), Is.EqualTo(folded).Within(1e-3f),
                "Nearer than the folded length the ankle stops there, mirroring the way it stops at " +
                "the full chain when the target is too far.");
            Assert.That(
                mid.y, Is.LessThan(end.y),
                "The knee stays above the ankle: a leg that folds the other way is the visible symptom.");
        }

        [Test]
        public void TwoBoneIk_KneeComesOutOnTheSideOfThePole()
        {
            RigMetrics m = Zombie();
            var root = Vector3.zero;
            var target = new Vector3(0f, -m.LegChain * 0.8f, 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out mid, out end);

            Assert.That(
                Vector3.Dot(mid - root, Vector3.forward), Is.GreaterThan(0.01f),
                "bendDirection is the pole and the knee must break toward it. Cross the pole with " +
                "the limb the other way round and the knee mirrors through the root-to-target line " +
                "— bone lengths, ankle position and NaN-freeness all stay correct, so nothing but " +
                "this assertion catches a backwards knee before it reaches the scene.");
            Assert.That(
                mid.x, Is.EqualTo(0f).Within(1e-4f),
                "Neither the limb nor the pole has any x, so the knee must stay in the y-z plane.");
        }

        [Test]
        public void TwoBoneIk_FlippingThePoleMirrorsTheKneeAndLeavesTheAnkleAlone()
        {
            RigMetrics m = Zombie();
            var root = Vector3.zero;
            var target = new Vector3(0f, -m.LegChain * 0.8f, 0f);

            Vector3 forwardMid, forwardEnd;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.forward, out forwardMid, out forwardEnd);

            Vector3 backMid, backEnd;
            TwoBoneIk.Solve(root, m.Thigh, m.Shin, target, Vector3.back, out backMid, out backEnd);

            Assert.That(
                backMid.z, Is.EqualTo(-forwardMid.z).Within(1e-4f),
                "Reversing the pole must reverse the knee, and by the same amount.");
            Assert.That(
                Vector3.Distance(backEnd, forwardEnd), Is.LessThan(1e-4f),
                "The pole chooses the knee only: the ankle is fixed by the target and must not move.");
        }

        [Test]
        public void TwoBoneIk_DegenerateTargetProducesNoNaN()
        {
            RigMetrics m = Zombie();

            Vector3 mid, end;
            TwoBoneIk.Solve(Vector3.zero, m.Thigh, m.Shin, Vector3.zero, Vector3.forward, out mid, out end);

            Assert.That(float.IsNaN(mid.x) || float.IsNaN(mid.y) || float.IsNaN(mid.z), Is.False);
            Assert.That(float.IsNaN(end.x) || float.IsNaN(end.y) || float.IsNaN(end.z), Is.False);
        }

        [Test]
        public void TwoBoneIk_BendDirectionParallelToTheLegDoesNotProduceNaN()
        {
            RigMetrics m = Zombie();
            var target = new Vector3(0f, -m.LegChain * 0.5f, 0f);

            Vector3 mid, end;
            TwoBoneIk.Solve(Vector3.zero, m.Thigh, m.Shin, target, Vector3.down, out mid, out end);

            Assert.That(float.IsNaN(mid.x) || float.IsNaN(mid.y) || float.IsNaN(mid.z), Is.False,
                "A pole vector parallel to the limb is a degenerate cross product and must be handled.");
        }

        /// <summary>Flat ground at y = 0 everywhere. </summary>
        private static FootTarget.GroundProbe FlatGround()
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, 0f, from.z);
                normal = Vector3.up;
                return from.y >= 0f && from.y - 0f <= maxDistance;
            };
        }

        /// <summary>Flat ground that simply stops existing past a line — the edge of a platform.</summary>
        private static FootTarget.GroundProbe GroundEndingAt(float maxZ)
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, 0f, from.z);
                normal = Vector3.up;
                return from.z <= maxZ && from.y >= 0f && from.y <= maxDistance;
            };
        }

        /// <summary>
        /// A ramp tilted by <paramref name="degrees"/> about +X that crosses y = 0 at
        /// z = <paramref name="crossZ"/>. The one thing the flat fakes cannot express: a normal
        /// that is not world up, on a surface shallow enough to be accepted.
        /// </summary>
        private static FootTarget.GroundProbe Slope(float degrees, float crossZ)
        {
            Vector3 slopeNormal = (Quaternion.AngleAxis(degrees, Vector3.right) * Vector3.up).normalized;

            // Derived from the normal rather than from the angle, so the surface and the normal
            // it reports cannot drift apart whichever way the rotation happens to turn.
            float gradient = -slopeNormal.z / slopeNormal.y;

            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, (from.z - crossZ) * gradient, from.z);
                normal = slopeNormal;
                return from.y >= point.y && from.y - point.y <= maxDistance;
            };
        }

        [Test]
        public void FootTarget_OnFlatGroundTakesTheFirstProbeAndLiftsByAnkleHeight()
        {
            RigMetrics m = Zombie();
            var desired = new Vector3(0.2f, 0f, 0.5f);
            var hipsGround = new Vector3(0.2f, 0f, 0f);

            Vector3 target, normal;
            int attempts;
            bool found = FootTarget.Resolve(
                desired, hipsGround, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, FlatGround(), out target, out normal, out attempts);

            Assert.That(found, Is.True);
            Assert.That(attempts, Is.EqualTo(1));
            Assert.That(target.y, Is.EqualTo(m.AnkleHeight).Within(1e-4f),
                "The Foot bone is the ankle, not the sole: without the lift the foot sinks into the floor.");
            Assert.That(target.z, Is.EqualTo(0.5f).Within(1e-4f));
        }

        [Test]
        public void FootTarget_OnASlopeLiftsAlongTheSurfaceNormalNotWorldUp()
        {
            RigMetrics m = Zombie();

            foreach (float degrees in new[] { 30f, 50f })
            {
                // The probe column crosses the ramp exactly at y = 0, so the hit point is the
                // desired spot itself and everything left over is the ankle lift.
                var desired = new Vector3(0f, 0f, 0.5f);

                Vector3 target, normal;
                int attempts;
                bool found = FootTarget.Resolve(
                    desired, Vector3.zero, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                    m.AnkleHeight, Slope(degrees, 0.5f), out target, out normal, out attempts);

                Assert.That(found, Is.True, degrees + " degrees is inside the 55 degree limit and must be walkable.");
                Assert.That(attempts, Is.EqualTo(1));

                Assert.That(
                    Vector3.Angle(normal, Vector3.up), Is.EqualTo(degrees).Within(1e-3f),
                    "The surface normal has to come back out, not the up vector that went in. The " +
                    "planner hands it straight to the foot's rotation, so returning up would lay the " +
                    "foot flat across a ramp and every flat-ground test would still pass.");

                Assert.That(
                    Vector3.Dot(target - desired, normal), Is.EqualTo(m.AnkleHeight).Within(1e-4f),
                    "The lift is measured along the normal: that is what keeps the sole on the ramp.");
                Assert.That(
                    Vector3.Distance(target, desired), Is.EqualTo(m.AnkleHeight).Within(1e-4f),
                    "And it is only the lift — with the length along the normal already pinned, this " +
                    "leaves target - point no room to be anything but normal * ankleHeight.");

                float cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
                Assert.That(
                    target.y, Is.EqualTo(m.AnkleHeight * cos).Within(1e-4f),
                    "Lifting along world up instead is indistinguishable on flat ground and wrong " +
                    "everywhere else: at " + degrees + " degrees it drives the sole " +
                    (m.AnkleHeight * (1f - cos)) + " m into the slope (spec 12: the offset goes " +
                    "along the surface normal, not along world up).");
            }
        }

        [Test]
        public void FootTarget_ShortensTowardTheBodyWhenTheGroundRunsOut()
        {
            RigMetrics m = Zombie();
            var desired = new Vector3(0f, 0f, 1.0f);
            var hipsGround = Vector3.zero;

            Vector3 target, normal;
            int attempts;
            bool found = FootTarget.Resolve(
                desired, hipsGround, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, GroundEndingAt(0.6f), out target, out normal, out attempts);

            Assert.That(found, Is.True);
            Assert.That(attempts, Is.GreaterThan(1), "The first probe is past the edge and must miss.");
            Assert.That(target.z, Is.LessThan(0.6f).And.GreaterThan(0f),
                "The foot must land short of the edge, not in the void and not under the hips.");
        }

        [Test]
        public void FootTarget_GivesUpAfterThreeAttemptsAndFallsBackUnderTheHips()
        {
            RigMetrics m = Zombie();
            FootTarget.GroundProbe never = (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = Vector3.zero;
                normal = Vector3.up;
                return false;
            };

            Vector3 target, normal2;
            int attempts;
            bool found = FootTarget.Resolve(
                new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, never, out target, out normal2, out attempts);

            Assert.That(found, Is.False);
            Assert.That(attempts, Is.EqualTo(3), "A frame over a pit must cost three probes, not an unbounded loop.");
            Assert.That(
                target,
                Is.EqualTo(new Vector3(0f, m.AnkleHeight, 0f)).Using(Vector3EqualityComparer.Instance),
                "The fallback must return an ankle position like the success path does, not the raw " +
                "sole plane: hipsGround is the ground under the body, and the planner assigns this " +
                "target to the foot whether the bool came back true or false. Hand it back bare and " +
                "every ledge and pit — the only place the fallback ever runs — plants the foot " +
                "0.06 m inside the floor.");
        }

        [Test]
        public void FootTarget_RejectsGroundSteeperThanTheSlopeLimit()
        {
            RigMetrics m = Zombie();
            FootTarget.GroundProbe steep = (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, 0f, from.z);
                normal = Quaternion.AngleAxis(70f, Vector3.right) * Vector3.up;
                return true;
            };

            Vector3 target, normal3;
            int attempts;
            bool found = FootTarget.Resolve(
                new Vector3(0f, 0f, 1f), Vector3.zero, Vector3.up, m.Scaled(0.5f), m.Scaled(1f), 55f,
                m.AnkleHeight, steep, out target, out normal3, out attempts);

            Assert.That(found, Is.False, "70 degrees is past the 55 degree limit and must be refused.");
            Assert.That(attempts, Is.EqualTo(3));
        }

        [Test]
        public void StepArc_EndsLandExactlyOnStartAndTarget()
        {
            RigMetrics m = Zombie();
            var from = new Vector3(0f, m.AnkleHeight, -0.2f);
            var to = new Vector3(0f, m.AnkleHeight, 0.2f);
            float arc = m.Scaled(0.12f);

            Assert.That(Vector3.Distance(StepArc.Sample(from, to, arc, Vector3.up, 0f), from), Is.LessThan(1e-4f));
            Assert.That(Vector3.Distance(StepArc.Sample(from, to, arc, Vector3.up, 1f), to), Is.LessThan(1e-4f));
        }

        [Test]
        public void StepArc_LiftsTheFootByTheFullArcHeightAtMidSwing()
        {
            RigMetrics m = Zombie();
            var from = new Vector3(0f, m.AnkleHeight, -0.2f);
            var to = new Vector3(0f, m.AnkleHeight, 0.2f);
            float arc = m.Scaled(0.12f);

            Vector3 apex = StepArc.Sample(from, to, arc, Vector3.up, 0.5f);

            Assert.That(
                apex.y, Is.EqualTo(m.AnkleHeight + arc).Within(1e-4f),
                "The lift is the only thing the swing phase does that is visible from across the " +
                "room. Both endpoint tests probe progress 0 and 1, where the half-sine is zero by " +
                "construction, and the flat-ground test starts and ends at the same height — so " +
                "dropping the arc term entirely leaves a plain lerp that passes both. This is the " +
                "assertion that notices.");

            Vector3 twiceAsHigh = StepArc.Sample(from, to, arc * 2f, Vector3.up, 0.5f);
            Assert.That(
                twiceAsHigh.y - m.AnkleHeight, Is.EqualTo(2f * (apex.y - m.AnkleHeight)).Within(1e-4f),
                "arcHeight has to be read, and read linearly: Wrongness.LeftArcScale modulates " +
                "exactly this term — 0.1 of it at full wrongness — so a Sample that ignores the " +
                "argument turns the dragging foot into a normal one.");

            Vector3 sideways = StepArc.Sample(from, to, arc, Vector3.right, 0.5f);
            Assert.That(
                sideways.x, Is.EqualTo(arc).Within(1e-4f),
                "And the lift goes along the up vector that was passed in, not world up: on a ramp " +
                "the planner hands in the surface normal so the foot clears the slope instead of " +
                "ploughing along it.");
            Assert.That(sideways.y, Is.EqualTo(m.AnkleHeight).Within(1e-4f));
        }

        [Test]
        public void StepArc_RisesToMidSwingThenFallsWithNoSecondHump()
        {
            RigMetrics m = Zombie();
            var from = new Vector3(0f, m.AnkleHeight, -0.2f);
            var to = new Vector3(0f, m.AnkleHeight, 0.2f);
            float arc = m.Scaled(0.12f);

            float previous = StepArc.Sample(from, to, arc, Vector3.up, 0f).y - m.AnkleHeight;
            for (int i = 1; i <= 20; i++)
            {
                float lift = StepArc.Sample(from, to, arc, Vector3.up, i / 20f).y - m.AnkleHeight;

                if (i <= 10)
                {
                    Assert.That(lift, Is.GreaterThan(previous), "Lift must still be rising at " + i + "/20.");
                }
                else
                {
                    Assert.That(lift, Is.LessThan(previous), "Lift must already be falling at " + i + "/20.");
                }

                previous = lift;
            }
        }

        [Test]
        public void StepArc_NeverDipsBelowTheGroundLine()
        {
            RigMetrics m = Zombie();
            var from = new Vector3(0f, m.AnkleHeight, -0.2f);
            var to = new Vector3(0f, m.AnkleHeight, 0.2f);

            for (int i = 0; i <= 20; i++)
            {
                Vector3 p = StepArc.Sample(from, to, m.Scaled(0.12f), Vector3.up, i / 20f);
                Assert.That(p.y, Is.GreaterThanOrEqualTo(m.AnkleHeight - 1e-4f), "Progress " + i);
            }
        }

        [Test]
        public void HipsHeight_FollowsTheLowerFoot()
        {
            RigMetrics m = Zombie();
            float restHeight = m.LegLength;

            float onFlat = HipsHeight.Solve(0f, 0f, restHeight, m.Scaled(0.4f));
            float oneFootDown = HipsHeight.Solve(-0.15f, 0f, restHeight, m.Scaled(0.4f));

            Assert.That(onFlat, Is.EqualTo(restHeight).Within(1e-4f));
            Assert.That(
                oneFootDown, Is.LessThan(onFlat),
                "The hips must sink toward the lower foot, otherwise the other leg cannot reach.");
        }

        [Test]
        public void HipsHeight_DescentIsClamped()
        {
            RigMetrics m = Zombie();
            float restHeight = m.LegLength;
            float maxDrop = m.Scaled(0.4f);

            float deepDrop = HipsHeight.Solve(-10f, 0f, restHeight, maxDrop);

            Assert.That(
                deepDrop, Is.EqualTo(restHeight - maxDrop).Within(1e-4f),
                "One foot dangling into a hole must not drag the whole body down with it.");
        }

        /// <summary>
        /// One <see cref="HipsSolver.Solve"/> call at spec 12's tunables — strideFactor 0.7,
        /// full bob — so the tests below read against the numbers the game will ship rather
        /// than against eighteen positional arguments repeated five times.
        /// </summary>
        private static HipsSolver.Result SolveHips(
            HipsSolver solver,
            RigMetrics m,
            WrongnessProfile wrongness,
            float stepPhase,
            Vector3 facing,
            float leftAnkleHeight,
            float rightAnkleHeight,
            float hipsDescentFactor = 0.4f,
            float maxYawLagDegrees = 25f,
            float secondsSinceLastSolve = 1f / 12f,
            float bobScale = 1f,
            float landingImpact = 0f)
        {
            // Two heights alone describe the rest stance at those heights, so the feet go half a
            // StanceWidth either side of the ground point — where FootPlanner and RestStance both
            // put them, and directly under their own hips. Dropped on the centre line instead they
            // would read as 0.182 m of horizontal reach each, which is more than the whole stride
            // budget the envelope is solved for.
            Vector3 side = Vector3.Cross(Vector3.up, facing).normalized * (m.StanceWidth * 0.5f);
            return SolveHips(
                solver, m, wrongness, stepPhase, facing,
                Vector3.up * leftAnkleHeight - side, Vector3.up * rightAnkleHeight + side,
                hipsDescentFactor, maxYawLagDegrees, secondsSinceLastSolve, bobScale, landingImpact);
        }

        /// <summary>As the height-only overload, with the feet's whole offsets from the ground
        /// point — which is what the solver takes, because the reach envelope is two-dimensional
        /// and a slope moves a foot horizontally as well as vertically.</summary>
        private static HipsSolver.Result SolveHips(
            HipsSolver solver,
            RigMetrics m,
            WrongnessProfile wrongness,
            float stepPhase,
            Vector3 facing,
            Vector3 leftFootOffset,
            Vector3 rightFootOffset,
            float hipsDescentFactor = 0.4f,
            float maxYawLagDegrees = 25f,
            float secondsSinceLastSolve = 1f / 12f,
            float bobScale = 1f,
            float landingImpact = 0f)
        {
            return solver.Solve(
                secondsSinceLastSolve,
                leftFootOffset,
                rightFootOffset,
                Vector3.zero,
                facing,
                landingImpact,
                stepPhase,
                m.Scaled(0.7f),
                m,
                wrongness,
                bobScale,
                hipsDescentFactor,
                2f,                   // leanPerAccel
                8f,                   // maxLeanDegrees
                0.12f,                // yawLagTime
                maxYawLagDegrees,
                0.02f,                // squatFactorPerImpact
                0.25f);               // squatRecoveryTime
        }

        /// <summary>
        /// A facing that far round from world +Z. Written out rather than built with
        /// <c>Quaternion.AngleAxis</c> because the solver only reads <c>Atan2(x, z)</c> off it and
        /// the rest of this file is deliberately maths a test can run without an engine.
        /// </summary>
        private static Vector3 Facing(float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0f, Mathf.Cos(radians));
        }

        [Test]
        public void HipsSolver_PelvisNeverRisesPastWhatTheLegCanSpan()
        {
            RigMetrics m = Zombie();

            foreach (float w in new[] { 0f, 0.5f, 1f })
            {
                WrongnessProfile profile = Wrongness.Evaluate(w);
                var solver = new HipsSolver();

                // Peak horizontal offset of a planted foot from the pelvis. The foot plants half a
                // stepping stride ahead and holds its world position for one full stride of travel,
                // so it lifts the same distance behind — the whole StepInterval at each end, not
                // half of it — and the lateral sway walks the pelvis sideways on top of that.
                float foreAft = StridePhase.StepInterval(
                    m.Scaled(0.7f) * Mathf.Max(profile.LeftStrideScale, profile.RightStrideScale));
                float sway = m.Scaled(profile.LateralSwayFactor);
                float horizontal = Mathf.Sqrt(foreAft * foreAft + sway * sway);

                // Flat ground, so both feet sit at exactly one AnkleHeight: these are ankle
                // positions, which is what FootTarget.Resolve returns and what FootPlanner carries.
                // Zero here would be the sole frame and would double-count the ankle offset.
                float highest = float.NegativeInfinity;
                for (int i = 0; i <= 24; i++)
                {
                    HipsSolver.Result r = SolveHips(
                        solver, m, profile, i / 24f, Vector3.forward, m.AnkleHeight, m.AnkleHeight);
                    highest = Mathf.Max(highest, r.Height);
                }

                float span = highest - m.HipToJointDrop - m.AnkleHeight;
                float distance = Mathf.Sqrt(span * span + horizontal * horizontal);

                Assert.That(
                    distance,
                    Is.LessThanOrEqualTo(m.ReachLimit + 1e-4f),
                    "At wrongness " + w + " the pelvis stands at " + highest + ", which asks the "
                    + "chain to span " + distance + " against a ReachLimit of " + m.ReachLimit
                    + ". TwoBoneIk answers an out-of-range target by straightening, so this reads "
                    + "as knees locking and the stance foot skating, with nothing logged.");

                Assert.That(
                    highest,
                    Is.LessThanOrEqualTo(m.HipsHeightForReach(horizontal) + 1e-4f),
                    "HipsHeightForReach is a ceiling, not a mean: the bob has to fit underneath it "
                    + "rather than being added on top.");
            }
        }

        [Test]
        public void HipsSolver_PelvisPaysForTheHipJointsItsOwnRotationSwings()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            var solver = new HipsSolver();

            // Seed the yaw from the facing, then flick most of the way round so the lag clamps.
            SolveHips(solver, m, none, 0f, Facing(0f), m.AnkleHeight, m.AnkleHeight);
            HipsSolver.Result turned = SolveHips(
                solver, m, none, 0f, Facing(170f), m.AnkleHeight, m.AnkleHeight);

            Assert.That(
                Mathf.Abs(turned.YawLag), Is.GreaterThan(1f),
                "The flick has to produce a real lag or this test proves nothing.");

            // Where the caller actually puts the two IK roots. ProceduralRig.ApplyHips rotates the
            // Hips bone by exactly these three angles about the character's own axes and the joints
            // ride round with it, so the swing is worked out from the rotated joint positions rather
            // than from a chord added onto the span: a displacement only costs reach to the extent
            // it runs along the line from the joint to its own foot target, and a yaw lag mostly
            // runs across that line.
            float worst = WorstOverReachOfTheTurnedPelvis(m, turned, StridePhase.StepInterval(m.Scaled(0.7f)));

            Assert.That(
                worst,
                Is.LessThanOrEqualTo(1e-4f),
                "A " + turned.YawLag + " degree yaw lag left a foot " + worst + " m outside a "
                + "ReachLimit of " + m.ReachLimit + " somewhere in its stroke. The reach envelope "
                + "is solved with zero margin, so anything that moves the joint has to be paid for "
                + "— TwoBoneIk answers the overshoot by straightening, i.e. a locked knee and the "
                + "stance foot off its world target for the whole turn.");
        }

        /// <summary>
        /// Worst distance past <see cref="RigMetrics.ReachLimit"/> either leg is asked for while the
        /// pelvis carries <paramref name="pose"/>'s rotation and each foot sweeps its whole planted
        /// stroke, on flat ground. Negative while both stay inside.
        ///
        /// Built from the rotated joint positions because that is what the caller produces, and
        /// because the two joints do not move together: a roll drops one and raises the other, a yaw
        /// lag swings one forward and one back.
        /// </summary>
        private static float WorstOverReachOfTheTurnedPelvis(
            RigMetrics m, HipsSolver.Result pose, float foreAft)
        {
            Vector3 facing = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;
            Quaternion lean = Quaternion.AngleAxis(pose.Pitch, right)
                              * Quaternion.AngleAxis(pose.Roll, facing)
                              * Quaternion.AngleAxis(pose.YawLag, Vector3.up);

            float worst = float.NegativeInfinity;
            foreach (bool isLeft in new[] { true, false })
            {
                Vector3 rest = right * (m.StanceWidth * 0.5f * (isLeft ? -1f : 1f))
                               + Vector3.up * -m.HipToJointDrop;
                Vector3 joint = Vector3.up * pose.Height + lean * rest;

                for (int i = 0; i <= 40; i++)
                {
                    Vector3 foot = right * (m.StanceWidth * 0.5f * (isLeft ? -1f : 1f))
                                   + Vector3.up * m.AnkleHeight
                                   + facing * Mathf.Lerp(-foreAft, foreAft, i / 40f);
                    worst = Mathf.Max(worst, Vector3.Distance(joint, foot) - m.ReachLimit);
                }
            }

            return worst;
        }

        [Test]
        public void PlayerZombieMover_DirectionalSpeedFactorBlendsByDirectionNotByMagnitude()
        {
            Assert.That(
                PlayerZombieMover.DirectionalSpeedFactor(Vector2.zero, 0.7f, 0.8f),
                Is.EqualTo(1f),
                "No input is no scaling: the factor multiplies a wish speed of zero and must "
                + "not carry a stale directional discount into the next press.");

            Assert.That(
                PlayerZombieMover.DirectionalSpeedFactor(Vector2.up, 0.7f, 0.8f),
                Is.EqualTo(1f), "Dead ahead is full speed.");
            Assert.That(
                PlayerZombieMover.DirectionalSpeedFactor(Vector2.down, 0.7f, 0.8f),
                Is.EqualTo(0.7f).Within(1e-5f),
                "Straight back is the backward factor — the planner's backward profile plants "
                + "short, and full speed against short plants is the torso sailing off its feet.");
            Assert.That(
                PlayerZombieMover.DirectionalSpeedFactor(Vector2.right, 0.7f, 0.8f),
                Is.EqualTo(0.8f).Within(1e-5f), "Square across is the strafe factor.");

            Assert.That(
                PlayerZombieMover.DirectionalSpeedFactor(new Vector2(1f, 1f), 0.7f, 0.8f),
                Is.EqualTo(Mathf.Lerp(1f, 0.8f, Mathf.Sqrt(0.5f))).Within(1e-5f),
                "Diagonals blend by direction. And by DIRECTION only:");
            Assert.That(
                PlayerZombieMover.DirectionalSpeedFactor(new Vector2(0.1f, 0.1f), 0.7f, 0.8f),
                Is.EqualTo(PlayerZombieMover.DirectionalSpeedFactor(new Vector2(1f, 1f), 0.7f, 0.8f))
                    .Within(1e-5f),
                "a gentle stick and a slammed one at the same angle get the same factor — "
                + "magnitude already scales the wish speed once, and scaling it twice through "
                + "the factor would square analog input.");
        }

        [Test]
        public void SpringChain_RestOffsetEscapesTheClampSoACarryPoseSurvivesASmallMaxDegrees()
        {
            var root = new GameObject("SpringChain_RestOffset");
            try
            {
                Transform bone = new GameObject("Bone").transform;
                bone.SetParent(root.transform, false);
                Transform tip = new GameObject("Tip").transform;
                tip.SetParent(bone, false);
                tip.localPosition = Vector3.down;

                var springs = new[]
                {
                    new SpringChain.BoneSpring
                    {
                        Bone = bone,
                        Stiffness = 90f,
                        Damping = 17f,
                        DegreesPerAcceleration = 1.6f,
                        MaxDegrees = 10f,
                        SwingAxis = Vector3.right,
                        SwingLever = new Vector3(0f, -0.707f, -0.707f),
                        RestOffsetDegrees = -50f,
                    },
                };

                var chain = new SpringChain();
                chain.Tick(0.1f, springs, Vector3.zero, 1f, true);

                float applied = Quaternion.Angle(Quaternion.identity, bone.localRotation);
                Assert.That(
                    applied, Is.EqualTo(50f).Within(10f + 1e-3f),
                    "A -50 degree carry pose on a 10 degree spring must survive: MaxDegrees "
                    + "bounds the RESPONSE and the response swings around the pose. Clamped "
                    + "together the pose itself would be eaten down to 10 degrees and holding "
                    + "an item would be impossible on any sanely-clamped arm.");
                Assert.That(
                    applied, Is.GreaterThanOrEqualTo(40f - 1e-3f),
                    "And the sprung part on top stays inside its own clamp.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void HipsSolver_ResultTweenIsExactAtTheEndsLinearBetweenAndClamped()
        {
            var from = new HipsSolver.Result
            {
                Height = 0.52f, LateralOffset = -0.02f, Pitch = 4f, Roll = -2f, YawLag = 10f,
            };
            var to = new HipsSolver.Result
            {
                Height = 0.46f, LateralOffset = 0.03f, Pitch = -6f, Roll = 3f, YawLag = -15f,
            };

            HipsSolver.Result atZero = HipsSolver.Result.Tween(from, to, 0f);
            Assert.That(atZero.Height, Is.EqualTo(from.Height), "t=0 must be `from`, bit for bit");
            Assert.That(atZero.Pitch, Is.EqualTo(from.Pitch));
            Assert.That(atZero.YawLag, Is.EqualTo(from.YawLag));

            HipsSolver.Result atOne = HipsSolver.Result.Tween(from, to, 1f);
            Assert.That(
                atOne.Height, Is.EqualTo(to.Height),
                "t=1 must be `to` exactly: torsoSmoothing 0 collapses the tween through this end, "
                + "and anything short of the held solve there would be the old stepped look "
                + "quietly shifted");
            Assert.That(atOne.Roll, Is.EqualTo(to.Roll));
            Assert.That(atOne.LateralOffset, Is.EqualTo(to.LateralOffset));

            HipsSolver.Result mid = HipsSolver.Result.Tween(from, to, 0.5f);
            Assert.That(mid.Height, Is.EqualTo(0.49f).Within(1e-6f), "plain Lerp, no easing");
            Assert.That(mid.Pitch, Is.EqualTo(-1f).Within(1e-6f));
            Assert.That(mid.YawLag, Is.EqualTo(-2.5f).Within(1e-6f));

            Assert.That(
                HipsSolver.Result.Tween(from, to, -3f).Height, Is.EqualTo(from.Height),
                "t clamps below: a stale clock must park the torso at an end, never extrapolate");
            Assert.That(
                HipsSolver.Result.Tween(from, to, 7f).Pitch, Is.EqualTo(to.Pitch),
                "and above: a long-overdue tick eases nothing past the held solve");
        }

        [Test]
        public void HipsSolver_BobRidesTheStepFrequencyAndOnlyEverCompresses()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            var solver = new HipsSolver();

            float ceiling = m.HipsHeightForReach(StridePhase.StepInterval(m.Scaled(0.7f)));
            float lowest = float.PositiveInfinity;
            int compressions = 0;
            float previous = SolveHips(solver, m, none, 0f, Vector3.forward, m.AnkleHeight, m.AnkleHeight).Height;
            bool falling = false;

            for (int i = 1; i <= 120; i++)
            {
                float height = SolveHips(
                    solver, m, none, i / 120f, Vector3.forward, m.AnkleHeight, m.AnkleHeight).Height;

                Assert.That(
                    height, Is.LessThanOrEqualTo(ceiling + 1e-4f),
                    "The pelvis rose above the reach ceiling at step phase " + i / 120f + ".");

                if (height < previous - 1e-6f)
                {
                    falling = true;
                }
                else if (falling && height > previous + 1e-6f)
                {
                    compressions++;
                    falling = false;
                }

                lowest = Mathf.Min(lowest, height);
                previous = height;
            }

            Assert.That(
                compressions, Is.EqualTo(StridePhase.StepsPerStride),
                "Two footfalls per stride means two compressions per stride — running the bob once "
                + "per stride would beat against the left/right stride asymmetry.");

            // Derived, not tuned: the reach envelope's own difference between a foot gathered under
            // its hip and the same foot at the end of its stroke. 0.0379 m here, against the 0.0519
            // that spec 12's bobFactor 0.1 asked for — 37% more travel than the envelope has, and
            // inside design/12's own rescaling of spec 11's 5-8 cm to this rig ("=3-4.6 cm").
            float headroom = m.HipsHeightForReach(0f)
                             - m.HipsHeightForReach(StridePhase.StepInterval(m.Scaled(0.7f)));

            Assert.That(
                ceiling - lowest, Is.EqualTo(headroom).Within(1e-4f),
                "The bob is the full travel below the ceiling and its amplitude comes off the rig, "
                + "not out of the inspector — a tuned metre has nothing to be right against.");

            // Crest at the footfall, trough halfway between. GaitPhase advances half a turn per
            // footfall, so phase 0 and 0.5 are footfalls and 0.25 and 0.75 are the middles.
            //
            // That way round because the footfall is the one moment the annulus has no room at
            // either end: the feet are a whole step interval apart, so the trailing one is on the
            // reach limit and the leading one is directly under its own hip, as near the fold limit
            // as it ever comes. All the room to descend is in the middle of the step, and that is
            // also where HipsHeight.Solve's own ceiling peaks — so the bob smooths that sawtooth
            // rather than doubling it.
            float atFootfall = SolveHips(
                solver, m, none, 0f, Vector3.forward, m.AnkleHeight, m.AnkleHeight).Height;
            float atMidStep = SolveHips(
                solver, m, none, 0.25f, Vector3.forward, m.AnkleHeight, m.AnkleHeight).Height;

            Assert.That(
                atFootfall, Is.EqualTo(ceiling).Within(1e-4f),
                "A free-running bob puts its trough wherever it lands. The footfall is the one "
                + "phase it must not land on.");
            Assert.That(
                atMidStep, Is.EqualTo(ceiling - headroom).Within(1e-4f),
                "and the trough belongs halfway between, where both feet are gathered under the "
                + "body and the pelvis has somewhere to go.");
        }

        [Test]
        public void HipsSolver_FootHeightsAreAnklesAndTheOffsetIsNotCountedTwice()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);

            // Step phase 0 is a footfall, which is where the phase-locked bob crests, so this is
            // the pure rest pose.
            float flat = SolveHips(
                new HipsSolver(), m, none, 0f, Vector3.forward, m.AnkleHeight, m.AnkleHeight).Height;

            Assert.That(
                flat,
                Is.EqualTo(m.HipsHeightForReach(StridePhase.StepInterval(m.Scaled(0.7f)))).Within(1e-4f),
                "On flat ground the pelvis must stand exactly at the reach height. Pass ankle "
                + "heights against a sole-frame restHeight and it stands one AnkleHeight higher, "
                + "which alone is 9% past the whole LegChain at mid-stance.");

            Assert.That(
                flat, Is.LessThan(m.LegLength),
                "RestLegSpan already exceeds ReachLimit on this rig, so LegLength is unreachable.");
        }

        [Test]
        public void HipsSolver_DescentLimitIsTheCallersFactorNotABuriedConstant()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            float hole = m.AnkleHeight - 10f;

            // bobScale 0, so what is compared is the descent limit and nothing else. With the bob on,
            // the deep case bottoms out on the fold floor — the standing foot is directly under its
            // own hip and 0.45 of a leg down is already inside FoldLimit — and the difference then
            // carries however much of the bob that floor refused, which is a different measurement.
            float shallow = SolveHips(
                new HipsSolver(), m, none, 0f, Vector3.forward, hole, m.AnkleHeight,
                hipsDescentFactor: 0.15f, bobScale: 0f).Height;
            float deep = SolveHips(
                new HipsSolver(), m, none, 0f, Vector3.forward, hole, m.AnkleHeight,
                hipsDescentFactor: 0.45f, bobScale: 0f).Height;

            Assert.That(
                shallow - deep, Is.EqualTo(m.Scaled(0.45f) - m.Scaled(0.15f)).Within(1e-4f),
                "FootPlanner.StepDownBudget spends the same factor to decide which holes it may "
                + "step into. Hardcode it here and the planner commits to drops the pelvis refuses "
                + "to follow, handing the difference to TwoBoneIk as over-reach on every ledge.");
        }

        [Test]
        public void HipsSolver_YawLagStartsFromTheFacingAndStaysBounded()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            var solver = new HipsSolver();

            // The zombie is spawned yawed in the test scene — 75 degrees, not facing world +Z.
            Vector3 spawned = Facing(75f);

            HipsSolver.Result first = SolveHips(
                solver, m, none, 0f, spawned, m.AnkleHeight, m.AnkleHeight);

            Assert.That(
                Mathf.Abs(first.YawLag), Is.LessThan(1e-3f),
                "yawLag holds an absolute world yaw, so starting it at zero means 'the torso faces "
                + "+Z'. On a character spawned yawed the first frame would twist the pelvis by the "
                + "whole spawn yaw and unwind it over yawLagTime.");

            // A mouse flick most of the way round.
            Vector3 flicked = Facing(75f + 170f);
            HipsSolver.Result flick = SolveHips(
                solver, m, none, 0f, flicked, m.AnkleHeight, m.AnkleHeight);

            Assert.That(
                Mathf.Abs(flick.YawLag), Is.LessThanOrEqualTo(25f + 1e-3f),
                "Mathf.DeltaAngle returns the full +/-180 and the caller applies it as a rotation "
                + "of the Hips bone, so an unbounded lag wrings the torso round backwards.");

            solver.Reset();
            HipsSolver.Result resumed = SolveHips(
                solver, m, none, 0f, spawned, m.AnkleHeight, m.AnkleHeight);

            Assert.That(
                Mathf.Abs(resumed.YawLag), Is.LessThan(1e-3f),
                "Reset runs on every exit from a suppressed full-body clip. It must not make the "
                + "pelvis snap to world +Z on the way back in.");
        }

        [Test]
        public void HipsSolver_TimeConstantsRunOffElapsedTimeNotTheRenderFrame()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 from = Facing(0f);
            Vector3 to = Facing(20f);

            // One 12 fps pose tick's worth of wall time, delivered as one call.
            var onePose = new HipsSolver();
            SolveHips(onePose, m, none, 0f, from, m.AnkleHeight, m.AnkleHeight);
            float pose = SolveHips(
                onePose, m, none, 0f, to, m.AnkleHeight, m.AnkleHeight,
                secondsSinceLastSolve: 1f / 12f).YawLag;

            // The same wall time delivered as one 60 fps render frame — the mistake the parameter
            // name exists to prevent. Five times less time means five times more residual lag.
            var oneFrame = new HipsSolver();
            SolveHips(oneFrame, m, none, 0f, from, m.AnkleHeight, m.AnkleHeight);
            float frame = SolveHips(
                oneFrame, m, none, 0f, to, m.AnkleHeight, m.AnkleHeight,
                secondsSinceLastSolve: 1f / 60f).YawLag;

            Assert.That(
                Mathf.Abs(frame), Is.GreaterThan(Mathf.Abs(pose) + 1e-3f),
                "secondsSinceLastSolve is wall time since the previous Solve, not Time.deltaTime. "
                + "Pass a render frame while solving at 12 fps and every time constant in here "
                + "runs slow by the framerate ratio, so the gait changes with the player's monitor.");
        }

        /// <summary>
        /// The pelvis position <c>ProceduralRig</c> actually writes, not the offset the solver
        /// returns. <see cref="HipsSolver.Solve"/> is handed foot heights measured against the
        /// ground plane and returns a height above that same plane, and <c>ApplyHips</c> adds the
        /// plane back on — so this composition, never <c>Solve</c> alone, is what decides where the
        /// character is in the world.
        /// </summary>
        private static float HipsWorldY(
            RigMetrics m, WrongnessProfile wrongness,
            float groundY, float leftFootWorldY, float rightFootWorldY)
        {
            // Step phase 0 is a footfall, where the bob crests, and a fresh solver has no squat
            // banked, so
            // the only thing moving between two calls here is the geometry under test.
            HipsSolver.Result r = SolveHips(
                new HipsSolver(), m, wrongness, 0f, Vector3.forward,
                leftFootWorldY - groundY, rightFootWorldY - groundY);
            return groundY + r.Height;
        }

        /// <summary>One 60 fps frame. Every airborne number in these tests is quoted at this rate,
        /// which is also the rate the bench is tuned at.</summary>
        private const float FrameSeconds = 1f / 60f;

        [Test]
        public void AirPose_ReachDividesTwoNegativesWithoutAMinus()
        {
            // The trap the spec spends a paragraph on: terminal is negative, falling speed is
            // negative, so the quotient is positive AS IS. Add a minus and reach is zero forever.
            Assert.That(AirPose.Reach(-5.4f, -5.4f), Is.EqualTo(1f).Within(1e-5f));
            Assert.That(AirPose.Reach(-2.7f, -5.4f), Is.EqualTo(0.5f).Within(1e-5f));
            Assert.That(AirPose.Reach(0f, -5.4f), Is.EqualTo(0f).Within(1e-5f));
            Assert.That(AirPose.Reach(3f, -5.4f), Is.EqualTo(0f).Within(1e-5f), "Rising is not reaching.");
            Assert.That(AirPose.Reach(-3f, 0f), Is.EqualTo(0f), "A degenerate terminal must not divide by zero.");
        }

        [Test]
        public void AirPose_FootLiftTucksOnTheRiseAndIsGoneByTheFall()
        {
            const float Full = 0.23f;

            Assert.That(AirPose.FootLift(5.52f, 5.52f, -5.4f, Full), Is.EqualTo(Full).Within(1e-4f),
                "Full tuck at take-off speed.");
            Assert.That(AirPose.FootLift(0f, 5.52f, -5.4f, Full), Is.EqualTo(0f).Within(1e-4f),
                "Neutral at the apex.");
            Assert.That(AirPose.FootLift(-5.4f, 5.52f, -5.4f, Full), Is.EqualTo(0f),
                "Falling, the legs extend to rest — never past it; the envelope owns anything further.");
            Assert.That(AirPose.FootLift(-2f, 5.52f, -5.4f, Full), Is.EqualTo(0f),
                "The reach cancels the tuck, and the floor is zero, not negative.");
        }

        [Test]
        public void AirPose_SpringDriveKeepsOnlyTheHorizontalAcceleration()
        {
            var landingSpike = new Vector3(1.5f, 300f, 0.5f);

            Vector3 drive = AirPose.SpringDrive(landingSpike);

            Assert.That(drive.y, Is.EqualTo(0f).Within(1e-5f),
                "Vertical acceleration is never a drive: flight's version is constant gravity "
                + "(arms pinned for the whole arc), the ground's version is the landing spike "
                + "(arms thrown UP at touchdown). Both jump reads belong to the airborne pose "
                + "and the ground-transition kick now.");
            Assert.That(drive.x, Is.EqualTo(landingSpike.x).Within(1e-5f),
                "Starts, stops and turns are horizontal and must still reach the springs.");
            Assert.That(drive.z, Is.EqualTo(landingSpike.z).Within(1e-5f));
        }

        [Test]
        public void SpringChain_AirborneLiftPressesRisingRaisesFallingAndLandsWithMomentum()
        {
            var bone = new GameObject("air_arm").transform;
            try
            {
                var springs = new[]
                {
                    new SpringChain.BoneSpring
                    {
                        Bone = bone, Stiffness = 90f, Damping = 17f, DegreesPerAcceleration = 0f,
                        MaxDegrees = 45f, SwingAxis = Vector3.forward,
                        // Tilted off the axis-normal plane so CheckVerticalResponse stays quiet —
                        // its LogError would fail this test before the first assert.
                        SwingLever = new Vector3(-0.707f, -0.707f, 0f),
                        AirbornePressDegrees = 15f, AirborneRaiseDegrees = -130f,
                    },
                };
                var chain = new SpringChain();
                chain.Bind(springs);

                float Swing() => Vector3.SignedAngle(
                    Vector3.up, bone.localRotation * Vector3.up, Vector3.forward);

                for (int i = 0; i < 120; i++)
                {
                    chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true, 0f, 0f, 1f);
                }

                float pressed = Swing();
                Assert.That(pressed, Is.GreaterThan(10f),
                    "Rising at full lift the arm must settle near the press angle.");

                for (int i = 0; i < 240; i++)
                {
                    chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true, 0f, 0f, -1f);
                }

                float raised = Swing();
                Assert.That(raised, Is.LessThan(-100f),
                    "Falling at full lift the arm must reach toward the head, far past the "
                    + "MaxDegrees clamp — the flight pose is a pose, not a response.");

                chain.KickAirPose(springs, 1f);
                bool overshot = false;
                for (int i = 0; i < 240; i++)
                {
                    chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true, 0f, 0f, 0f);
                    if (Swing() > 5f)
                    {
                        overshot = true;
                    }
                }

                Assert.That(overshot, Is.True,
                    "Landing snaps the target to zero and kicks toward the press, and the "
                    + "fall's momentum must carry the arm THROUGH idle into a visible press — "
                    + "the sprung inertia the design asks for, not a fade.");
                Assert.That(Mathf.Abs(Swing()), Is.LessThan(3f),
                    "And it must settle back to idle afterwards.");
            }
            finally
            {
                Object.DestroyImmediate(bone.gameObject);
            }
        }

        [Test]
        public void SpringChain_PoseShiftCarriesTheArmSpringilyAndSurvivesResetMotion()
        {
            var bone = new GameObject("stance_arm").transform;
            try
            {
                var springs = new[]
                {
                    new SpringChain.BoneSpring
                    {
                        Bone = bone, Stiffness = 90f, Damping = 17f, DegreesPerAcceleration = 0f,
                        MaxDegrees = 45f, SwingAxis = Vector3.forward,
                        SwingLever = new Vector3(-0.707f, -0.707f, 0f),
                    },
                };
                var chain = new SpringChain();
                chain.Bind(springs);

                float Swing() => Vector3.SignedAngle(
                    Vector3.up, bone.localRotation * Vector3.up, Vector3.forward);

                chain.SetPoseShiftTarget(springs, bone, -40f);
                chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true);
                float firstFrame = Swing();
                Assert.That(Mathf.Abs(firstFrame), Is.LessThan(20f),
                    "A grip change must not snap: one frame in, the arm has only begun to move.");

                for (int i = 0; i < 240; i++)
                {
                    chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true);
                }

                Assert.That(Swing(), Is.EqualTo(-40f).Within(2f),
                    "The stance shift is a sprung pose: the arm settles on the item's declared "
                    + "carry, outside the MaxDegrees clamp's reach.");

                chain.ResetMotion();
                for (int i = 0; i < 240; i++)
                {
                    chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true);
                }

                Assert.That(Swing(), Is.EqualTo(-40f).Within(2f),
                    "ResetMotion clears the MOTION, not the grip: after a full-body clip the "
                    + "hand still holds what it held and must settle back onto the same stance.");

                chain.SetPoseShiftTarget(springs, bone, 0f);
                for (int i = 0; i < 240; i++)
                {
                    chain.Tick(1f / 60f, springs, Vector3.zero, 1f, true);
                }

                Assert.That(Mathf.Abs(Swing()), Is.LessThan(2f),
                    "Dropping the item is target zero, and the arm returns to the tuned rest.");
            }
            finally
            {
                Object.DestroyImmediate(bone.gameObject);
            }
        }

        [Test]
        public void FootPlanner_ABiasedPlantLandsCloserUnderTheBodyThanItTrails()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner { PlantBias = 0.4f };
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            float stride = m.Scaled(0.8f);
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            Vector3 travel = facing;
            float speed = stride * 2.3f;
            float perFrame = speed * FrameSeconds;

            float worstAhead = float.NegativeInfinity;
            float worstTrailing = float.NegativeInfinity;
            for (int frame = 0; frame < 300; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);

                if (frame < 60)
                {
                    continue;
                }

                foreach (var foot in new[] { planner.Left, planner.Right })
                {
                    float ahead = Vector3.Dot(foot.Position - ground, facing);
                    worstAhead = Mathf.Max(worstAhead, ahead);
                    worstTrailing = Mathf.Max(worstTrailing, -ahead);
                }
            }

            Assert.That(
                worstAhead,
                Is.LessThanOrEqualTo(stride * 0.4f + 0.02f),
                "The plant must land no further ahead than its bias share of the stride. The "
                + "symmetric plant put the leading leg a quarter-metre out front on a half-metre "
                + "leg, which is the exact frame the tester photographed.");
            Assert.That(
                worstAhead,
                Is.LessThan(StridePhase.StepInterval(stride)),
                "The whole point of the bias: strictly inside the symmetric half-stride reach.");
            // The crossing gate may defer a lift until the torso passes the support, and the
            // trailing foot keeps drifting for exactly that allowance: the plant offset minus the
            // slice of the interval the swing's lead has not consumed. Same formula as the
            // planner's own designedForeAft.
            float gateAllowance = Mathf.Max(
                0f, stride * 0.4f + StridePhase.StepInterval(stride) * (0.7f - 1f));
            Assert.That(
                worstTrailing,
                Is.LessThanOrEqualTo(stride * 0.6f + gateAllowance + 0.02f),
                "And the trailing side stays inside its designed share plus the crossing gate's "
                + "own allowance — never more.");
        }

        [Test]
        public void FootPlanner_TheTrailingFootWaitsUntilTheTorsoCrossesTheSupport()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner { PlantBias = 0.3f };
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            float stride = m.Scaled(0.65f);
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            Vector3 travel = facing;
            float speed = stride * 3.4f;              // the bench's own tuned walk
            float perFrame = speed * FrameSeconds;

            bool leftWasSwinging = false, rightWasSwinging = false;
            int lifts = 0;
            for (int frame = 0; frame < 400; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);

                // A lift is the frame a planted foot becomes a swinging one. At that instant the
                // OTHER foot is the support, and the torso must already be over or past it —
                // lifting earlier is the "меняет ногу до того как туловище преодолело точку
                // опоры" the tester photographed.
                if (frame > 60)
                {
                    if (!leftWasSwinging && planner.Left.Swinging)
                    {
                        lifts++;
                        Assert.That(
                            Vector3.Dot(planner.Right.Position - ground, facing),
                            Is.LessThanOrEqualTo(perFrame + 1e-4f),
                            "Left lifted while the right support was still ahead of the torso.");
                    }

                    if (!rightWasSwinging && planner.Right.Swinging)
                    {
                        lifts++;
                        Assert.That(
                            Vector3.Dot(planner.Left.Position - ground, facing),
                            Is.LessThanOrEqualTo(perFrame + 1e-4f),
                            "Right lifted while the left support was still ahead of the torso.");
                    }
                }

                leftWasSwinging = planner.Left.Swinging;
                rightWasSwinging = planner.Right.Swinging;
            }

            Assert.That(lifts, Is.GreaterThan(6), "The gate must delay steps, not stop the gait.");
        }

        [Test]
        public void FootPlanner_ACrossMarginHoldsTheTrailingFootPastTheCrossing()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            float stride = m.Scaled(0.65f);
            float margin = stride * 0.15f;
            var planner = new FootPlanner { PlantBias = 0.3f, CrossMargin = margin };
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            Vector3 travel = facing;
            float perFrame = stride * 3.4f * FrameSeconds;

            bool lw = false, rw = false;
            int lifts = 0;
            for (int frame = 0; frame < 400; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);

                if (frame > 60)
                {
                    if (!lw && planner.Left.Swinging)
                    {
                        lifts++;
                        Assert.That(
                            Vector3.Dot(planner.Right.Position - ground, facing),
                            Is.LessThanOrEqualTo(-margin + perFrame + 1e-4f),
                            "With a cross margin the support must be that far BEHIND the torso "
                            + "before the trailing foot lifts — not merely level with it.");
                    }

                    if (!rw && planner.Right.Swinging)
                    {
                        lifts++;
                        Assert.That(
                            Vector3.Dot(planner.Left.Position - ground, facing),
                            Is.LessThanOrEqualTo(-margin + perFrame + 1e-4f));
                    }
                }

                lw = planner.Left.Swinging;
                rw = planner.Right.Swinging;
            }

            Assert.That(lifts, Is.GreaterThan(6), "The margin must delay lifts, not stop the gait.");
        }

        [Test]
        public void FootPlanner_TheCrossingRuleHoldsWalkingBackwardsToo()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            float stride = m.Scaled(0.65f);
            float margin = stride * 0.15f;
            var planner = new FootPlanner { PlantBias = 0.3f, CrossMargin = margin };
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            // Reversing: the face points one way, the body travels the other. The gate is
            // travel-relative, so "the torso crossed the support" must mean crossed along the
            // direction of MOTION — the tester asked for the same rule walking backwards.
            Vector3 travel = -facing;
            float perFrame = stride * 3.4f * FrameSeconds;

            bool lw = false, rw = false;
            int lifts = 0;
            for (int frame = 0; frame < 400; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);

                if (frame > 60)
                {
                    if (!lw && planner.Left.Swinging)
                    {
                        lifts++;
                        Assert.That(
                            Vector3.Dot(planner.Right.Position - ground, travel.normalized),
                            Is.LessThanOrEqualTo(-margin + perFrame + 1e-4f),
                            "Walking backwards the support must likewise be past the torso, "
                            + "measured along the travel, before the trailing foot lifts.");
                    }

                    if (!rw && planner.Right.Swinging)
                    {
                        lifts++;
                        Assert.That(
                            Vector3.Dot(planner.Left.Position - ground, travel.normalized),
                            Is.LessThanOrEqualTo(-margin + perFrame + 1e-4f));
                    }
                }

                lw = planner.Left.Swinging;
                rw = planner.Right.Swinging;
            }

            Assert.That(lifts, Is.GreaterThan(6), "The reversed gait must keep stepping.");
        }

        [Test]
        public void FootPlanner_StoppingShortGathersTheFeetInsteadOfLeavingThemLedAhead()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner { PlantBias = 0.4f };
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            float stride = m.Scaled(0.8f);
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            Vector3 travel = facing;
            float speed = stride * 2.3f;
            float perFrame = speed * FrameSeconds;

            // Walk until a swing is in flight toward a led target, then STOP DEAD — the wall, the
            // rubble box, the ledge. The led target is where the body was going to be; the body
            // never arrives.
            for (int frame = 0; frame < 90; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);
            }

            for (int frame = 0; frame < 240; frame++)
            {
                PlannerFrame(planner, m, wrongness, true, ground, facing, 0f, FlatGround(), Vector3.zero);
            }

            float budget = stride * 0.6f + m.AnkleHeight + 0.02f;
            foreach (var foot in new[] { planner.Left, planner.Right })
            {
                Assert.That(
                    Mathf.Abs(Vector3.Dot(foot.Position - ground, facing)),
                    Is.LessThanOrEqualTo(budget),
                    "Standing, every planted foot must be gathered back inside its own stance. "
                    + "Left led ahead it stays a full swing's travel out front forever: no "
                    + "displacement means no trigger, and OutOfReach is silent because the pelvis "
                    + "sinks after the far foot instead of losing it.");
            }
        }

        [Test]
        public void FootPlanner_TheStanceIsCentredBecauseThePlantLeadsTheBody()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner();
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            float stride = m.Scaled(0.8f);
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            // Forward walk at the bench's own cadence. The target is chosen a swing BEFORE the
            // foot lands, so it must be measured from where the body will be at touchdown — anchor
            // it to the trigger-time body instead and the body walks most of the plant offset away
            // during the swing: the foot lands nearly under the hip and peaks 1.5 intervals
            // trailing, which walking backwards reads as feet parked 0.3 m in front.
            Vector3 travel = facing;
            float speed = stride * 2.3f;
            float perFrame = speed * FrameSeconds;

            float worstTrailing = float.NegativeInfinity;
            for (int frame = 0; frame < 300; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);

                if (frame < 60)
                {
                    continue;   // let the gait settle out of the reset stance
                }

                worstTrailing = Mathf.Max(
                    worstTrailing,
                    Mathf.Max(
                        Vector3.Dot(ground - planner.Left.Position, facing),
                        Vector3.Dot(ground - planner.Right.Position, facing)));
            }

            float interval = StridePhase.StepInterval(stride);
            Assert.That(
                worstTrailing,
                Is.LessThanOrEqualTo(interval * 1.6f),
                "A planted foot should peak about one step interval behind the hips. Half a swing "
                + "of unled travel adds itself on top of that every single step.");
        }

        [Test]
        public void FootPlanner_HoldingATurnReplantsTheFeetInsteadOfWindingThemUp()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner();
            var ground = Vector3.zero;
            float stride = m.Scaled(0.8f);
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(stride), m);

            // A held turn at the bench's own 220 deg/s: the body yaws 3.67 degrees a frame while
            // covering no distance. The planted feet are fixed in the world, so without a yaw
            // staleness check the hip anchors rotate away from them — 57 degrees between the
            // distance-fed re-plants — and the legs straighten past ReachLimit with nothing logged.
            //
            // The yaw RATE is reported, exactly as ProceduralRig reports source.YawRate on the
            // bench. Withhold it — as the first edition of this test did — and the swing duration
            // falls back to its standing-still ceiling of 0.6 s, the body rotates 132 degrees
            // under every swing, and both feet land simultaneously out of reach: the test then
            // fails in the both-stranded Reset branch on input no caller produces.
            const float DegreesPerSecond = 220f;
            float perFrame = DegreesPerSecond * FrameSeconds;
            float yawRate = DegreesPerSecond * Mathf.Deg2Rad;
            float worstYaw = 0f;

            for (int frame = 0; frame < 360; frame++)
            {
                var facing = Quaternion.AngleAxis(perFrame * frame, Vector3.up) * Vector3.forward;
                planner.Step(
                    FrameSeconds, true, ground, facing, Vector3.zero, Vector3.up, 0f, yawRate,
                    stride, m.Scaled(0.12f), 0.7f, 0.6f, 55f, 0.5f, 1f, 0.4f,
                    m.Scaled(0.12f), m, wrongness, FlatGround());

                foreach (var foot in new[] { planner.Left, planner.Right })
                {
                    if (foot.Swinging)
                    {
                        continue;
                    }

                    worstYaw = Mathf.Max(worstYaw, Vector3.Angle(
                        Vector3.ProjectOnPlane(foot.PlantFacing, Vector3.up),
                        Vector3.ProjectOnPlane(facing, Vector3.up)));
                }
            }

            // The derived limit is 28.9 degrees on this rig plus whatever accrues during the one
            // swing it takes to re-plant — a frame of slack on top, not a multiple.
            Assert.That(
                worstYaw,
                Is.LessThan(50f),
                "A planted foot must be re-planted once the body has yawed past the plant-yaw "
                + "limit, or holding a turn key drags it past the reach limit and the character "
                + "reads as toppling.");

            Assert.That(
                planner.StepIndex,
                Is.GreaterThan(4),
                "The re-plants must go through the ordinary single-foot path, which advances the "
                + "gait, not through Reset, which would re-phase it on every held turn.");
        }

        [Test]
        public void FootPlanner_ASwingRendersAFixedNumberOfPosesAtAnyCadence()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner();
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            float stride = m.Scaled(0.8f);
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            // Sprint, where the swing is far shorter than a 12 fps cell and the arc used to
            // vanish entirely: the foot teleported from lift to plant.
            float speed = stride * 4.0f;
            float perFrame = speed * FrameSeconds;

            var rendered = new System.Collections.Generic.HashSet<Vector3>();
            bool sawSwing = false;
            for (int frame = 0; frame < 240; frame++)
            {
                ground += facing * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), facing);

                if (planner.Left.Swinging)
                {
                    sawSwing = true;
                    rendered.Add(planner.Left.Position);
                }
                else if (sawSwing)
                {
                    break;   // one full swing collected
                }
            }

            Assert.That(sawSwing, Is.True, "The gait never swung the left foot — the test drove nothing.");
            Assert.That(
                rendered.Count,
                Is.InRange(2, 5),
                "The swing renders on its own grid of four cells plus the landing. One position "
                + "means the arc vanished again; more than five means the quantisation is gone and "
                + "the swing is back to sliding every frame.");
        }

        [Test]
        public void FootPlanner_WalkingBackwardsPlantsBehindTheBodyNotInFrontOfIt()
        {
            RigMetrics m = Zombie();
            var wrongness = Wrongness.Evaluate(0f);
            var planner = new FootPlanner();
            var facing = Vector3.forward;
            var ground = Vector3.zero;
            float stride = m.Scaled(0.7f);
            planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(stride), m);

            // The body reverses: same facing, travel the other way.
            Vector3 travel = -facing;
            float speed = stride * 2.6f;                  // the bench's own walk speed
            float perFrame = speed * FrameSeconds;

            float worstAhead = float.NegativeInfinity;
            for (int frame = 0; frame < 240; frame++)
            {
                ground += travel * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, FlatGround(), travel);

                // How far in FRONT of the body each foot sits, along facing. Walking backwards this
                // must stay bounded; it is the quantity that ran away before the fix, because every
                // plant went along facing while the body went the other way.
                worstAhead = Mathf.Max(
                    worstAhead,
                    Mathf.Max(
                        Vector3.Dot(planner.Left.Position - ground, facing),
                        Vector3.Dot(planner.Right.Position - ground, facing)));
            }

            Assert.That(
                worstAhead,
                Is.LessThanOrEqualTo(m.ReachLimit),
                "Walking backwards must plant the feet behind the body. Stepping along facing "
                + "instead leaves every foot further in front than the last, and once the lead "
                + "exceeds the reach limit TwoBoneIk straightens and the foot drags with no error.");
        }

        /// <summary>
        /// One <see cref="FootPlanner.Step"/> at <c>ProceduralRig</c>'s serialized defaults, so the
        /// tests below read as "a frame of the bench" rather than as nineteen positional arguments.
        /// Everything passed is a factor of the rig, exactly as it is in the inspector.
        /// </summary>
        /// <summary>
        /// <paramref name="travel"/> defaults to zero, which is what the planner reads as "standing
        /// or turning on the spot" and answers by stepping along <paramref name="facing"/> — the
        /// behaviour every test written before the direction split relied on, so they keep their
        /// meaning unchanged. Pass a direction explicitly to walk sideways or backwards.
        /// </summary>
        [TestCase(0f)]
        [TestCase(20f)]
        [TestCase(-20f)]
        [TestCase(40f)]
        [TestCase(-40f)]
        public void FootPlanner_FirstGroundedFrameProbesTheResetStanceOnce(float degrees)
        {
            RigMetrics m = Zombie();
            var planner = new FootPlanner();
            planner.Reset(Vector3.zero, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(.7f)), m);
            var ramp = Slope(degrees, 0f);
            int probes = 0;
            FootTarget.GroundProbe counted = (Vector3 from, float distance, out Vector3 point, out Vector3 normal) =>
            { probes++; return ramp(from, distance, out point, out normal); };
            SlopePlannerFrame(planner, m, Wrongness.Evaluate(0f), Vector3.zero, Vector3.forward, 0f, counted);
            foreach(var foot in new[] { planner.Left, planner.Right })
            {
                Assert.That(Vector3.Angle(foot.Normal, Vector3.up), Is.EqualTo(Mathf.Abs(degrees)).Within(.001f));
                Vector3 sole = foot.Position - foot.Normal*m.AnkleHeight;
                Assert.That(sole.y, Is.EqualTo(-sole.z*Mathf.Tan(degrees*Mathf.Deg2Rad)).Within(1e-4f));
            }
            Assert.That(planner.Stepped, Is.EqualTo(degrees != 0f), "Only changed contacts need an immediate pose.");
            Assert.That(planner.StepIndex, Is.Zero);
            int firstProbes=probes;
            for(int i=0;i<30;i++)
                SlopePlannerFrame(planner, m, Wrongness.Evaluate(0f), Vector3.zero, Vector3.forward, 0f, counted);
            Assert.That(probes, Is.EqualTo(firstProbes), "A stationary stance must not re-probe every frame.");
            Assert.That(planner.StepIndex, Is.Zero);
        }

                [Test]
                public void FootPlanner_ResetBeforeFlightProbesOnlyOnceAtTouchdown()
                {
                    RigMetrics m = Zombie();
                    WrongnessProfile none = Wrongness.Evaluate(0f);
                    var planner = new FootPlanner();
                    planner.Reset(Vector3.zero, Vector3.forward, Vector3.up,
                        StridePhase.StepInterval(m.Scaled(.7f)), m);

                    var floor = FlatGround();
                    int probes = 0;
                    FootTarget.GroundProbe counted =
                        (Vector3 from, float distance, out Vector3 point, out Vector3 normal) =>
                        {
                            probes++;
                            return floor(from, distance, out point, out normal);
                        };

                    // No grounded Step has consumed the reset's pending probe.
                    foreach (float height in new[] { m.Height * .6f, m.Height * .3f })
                    {
                        PlannerFrame(planner, m, none, false, Vector3.up * height,
                            Vector3.forward, 0f, counted);
                        Assert.That(planner.Hanging, Is.True);
                        Assert.That(planner.Stepped, Is.False);
                        Assert.That(probes, Is.Zero, "Airborne startup must not probe the floor.");
                    }

                    PlannerFrame(planner, m, none, true, Vector3.zero,
                        Vector3.forward, 0f, counted);

                    Assert.That(probes, Is.EqualTo(2),
                        "Touchdown resolves each flat-ground contact once, without a second startup probe.");
                    Assert.That(planner.Hanging, Is.False);
                    Assert.That(planner.Stepped, Is.True);
                    Assert.That(planner.StepIndex, Is.Zero);
                    Assert.That(planner.StrideAccum, Is.Zero);
                    Assert.That(planner.Left.Position.y, Is.EqualTo(m.AnkleHeight).Within(1e-4f));
                    Assert.That(planner.Right.Position.y, Is.EqualTo(m.AnkleHeight).Within(1e-4f));

                    for (int i = 0; i < 30; i++)
                    {
                        PlannerFrame(planner, m, none, true, Vector3.zero,
                            Vector3.forward, 0f, counted);
                        Assert.That(planner.Stepped, Is.False,
                            "Touchdown must also consume the pending startup probe.");
                    }
                    Assert.That(probes, Is.EqualTo(2));
                    Assert.That(planner.StepIndex, Is.Zero);
                }

                [Test]
                public void FootPlanner_RestoredStandingPlantsBypassTheResetProbe()
                {
                    RigMetrics m = Zombie();
                    WrongnessProfile none = Wrongness.Evaluate(0f);
                    float interval = StridePhase.StepInterval(m.Scaled(.7f));

                    // Capture a legitimate settled slope stance, as recovery does.
                    var donor = new FootPlanner();
                    donor.Reset(Vector3.zero, Vector3.forward, Vector3.up, interval, m);
                    SlopePlannerFrame(donor, m, none, Vector3.zero, Vector3.forward,
                        0f, Slope(20f, 0f));
                    var left = donor.Left;
                    var right = donor.Right;
                    Vector3 plane = donor.PlantGround;

                    var planner = new FootPlanner();
                    planner.RestoreStandingPlants(Vector3.zero, Vector3.forward, interval, m,
                        left.Position, right.Position, left.Normal, right.Normal, plane);

                    int probes = 0;
                    var differentFloor = FlatGround();
                    FootTarget.GroundProbe counted =
                        (Vector3 from, float distance, out Vector3 point, out Vector3 normal) =>
                        {
                            probes++;
                            return differentFloor(from, distance, out point, out normal);
                        };

                    for (int i = 0; i < 30; i++)
                    {
                        SlopePlannerFrame(planner, m, none, Vector3.zero, Vector3.forward,
                            0f, counted);
                        Assert.That(planner.Stepped, Is.False);
                    }

                    Assert.That(probes, Is.Zero,
                        "Restored contacts are authoritative; Reset must not leave a startup probe armed.");
                    Assert.That(planner.Left.Position, Is.EqualTo(left.Position));
                    Assert.That(planner.Right.Position, Is.EqualTo(right.Position));
                    Assert.That(planner.Left.Normal, Is.EqualTo(left.Normal));
                    Assert.That(planner.Right.Normal, Is.EqualTo(right.Normal));
                    Assert.That(Vector3.Distance(planner.PlantGround, plane), Is.LessThan(1e-5f));
                    Assert.That(planner.StepIndex, Is.Zero);
                    Assert.That(planner.StrideAccum, Is.Zero);
                }

        private static float SlopeDescent(RigMetrics m) => SlopeBudget.DescentFactor(m, m.Scaled(.7f), SlopeBudget.MaxDegrees(m, m.Scaled(.7f), 55f), .4f);
        private static void SlopePlannerFrame(FootPlanner planner, RigMetrics m, WrongnessProfile w, Vector3 ground, Vector3 facing, float displacement, FootTarget.GroundProbe probe, float dt = FrameSeconds)
        {
            planner.Step(dt, true, ground, facing, facing * (displacement / dt), Vector3.up, displacement, 0f,
                m.Scaled(.7f), m.Scaled(.12f), .7f, .6f, SlopeBudget.MaxDegrees(m, m.Scaled(.7f), 55f), .5f, 1f, SlopeDescent(m), m.Scaled(.12f), m, w, probe);
        }

        private static void PlannerFrame(
            FootPlanner planner, RigMetrics m, WrongnessProfile wrongness,
            bool grounded, Vector3 ground, Vector3 facing, float displacement,
            FootTarget.GroundProbe probe, Vector3 travel = default)
        {
            planner.Step(
                FrameSeconds, grounded, ground, facing, travel, Vector3.up, displacement, 0f,
                m.Scaled(0.7f),        // strideFactor
                m.Scaled(0.12f),       // arcFactor
                0.7f,                  // swingDuty
                0.6f,                  // swingCeiling
                55f,                   // maxSlopeDegrees
                0.5f,                  // probeHeightFactor
                1f,                    // maxDropFactor
                0.4f,                  // hipsDescentFactor
                m.Scaled(0.12f),       // contactGraceFactor
                m, wrongness, probe);
        }

        /// <summary>
        /// Walks the planner forward at <c>DebugMover</c>'s walk speed — 1.1 strides per second of
        /// a 0.7 stride factor, 0.3997 m/s on this rig — moving the body as well as feeding the
        /// accumulator, so the planted feet end up genuinely offset from the body rather than
        /// merely counted past. Returns the ground point it finished at.
        /// </summary>
        private static Vector3 WalkPlanner(
            FootPlanner planner, RigMetrics m, WrongnessProfile wrongness,
            Vector3 ground, Vector3 facing, int frames, FootTarget.GroundProbe probe)
        {
            float perFrame = m.Scaled(0.7f) * 1.1f * FrameSeconds;
            for (int i = 0; i < frames; i++)
            {
                ground += facing * perFrame;
                PlannerFrame(planner, m, wrongness, true, ground, facing, perFrame, probe);
            }

            return ground;
        }

        /// <summary>Touchdown speed of <c>DebugMover</c>'s jump on this rig: apex
        /// <c>Height * jumpHeightFactor</c> under gravity -14, i.e. 5.517 m/s.</summary>
        private static float TouchdownSpeed(RigMetrics m)
        {
            return Mathf.Sqrt(2f * 14f * m.Height * 0.6f);
        }

        [Test]
        public void FootPlanner_TouchdownRePlantsBothFeetOnTheFloorInsteadOfTheAirTheyHungIn()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            FootTarget.GroundProbe floor = FlatGround();

            var planner = new FootPlanner();
            var ground = new Vector3(0.4f, 0f, -0.9f);
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, floor);
            int gaitBefore = planner.StepIndex;

            // The flight, hung off the capsule. Only the last frame decides where the feet are left
            // behind, but the whole arc is run so the planner is genuinely hanging rather than still
            // inside its contact grace.
            float apex = m.Height * 0.6f;

            // One 60 fps frame of touchdown speed, and the whole bug: LateUpdate's last airborne
            // frame reads ILocomotionSource.GroundPoint as the capsule bottom still 0.092 m above
            // the floor, hangs both ankles off that plane — and nothing afterwards corrects it.
            // FootPlanner.Tick re-probes a foot only through BeginStep, and OutOfReach needs the
            // target more than ReachLimit 0.4540 from the hip segment, so 0.09 m never fires it.
            float lastAirborne = TouchdownSpeed(m) * FrameSeconds;

            foreach (float y in new[] { apex, apex * 0.5f, lastAirborne })
            {
                PlannerFrame(planner, m, none, false, ground + Vector3.up * y, Vector3.forward, 0f, floor);
            }

            Assert.That(
                planner.Left.Position.y, Is.EqualTo(ground.y + lastAirborne + m.AnkleHeight).Within(1e-4f),
                "Sanity: the last airborne frame hangs the feet off a body that is still a frame "
                + "above the floor. That is the plane the old code carried into the landing.");

            float hungPelvis = HipsWorldY(
                m, none, ground.y, planner.Left.Position.y, planner.Right.Position.y);

            // Touchdown. controller.Move has already seated the capsule on the floor by the time
            // LateUpdate runs, so this frame's ground point is the floor itself.
            PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, floor);

            Assert.That(
                planner.Left.Position.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f),
                "The airborne->grounded edge has to re-probe both feet. Inherited instead, the "
                + "ankles keep the take-off frame's height error for as long as the character "
                + "stands still, and clear it only after a full step interval of travel per foot.");
            Assert.That(
                planner.Right.Position.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f));

            Assert.That(
                Mathf.Abs(Vector3.Dot(planner.Left.Position - planner.Right.Position, Vector3.right)),
                Is.EqualTo(m.StanceWidth).Within(1e-4f),
                "And on the rig's own stance, not stacked on the centre line: FootTarget.Resolve's "
                + "miss exit puts a target under the hips, which is right for a swing at a ledge "
                + "and wrong for a landing stance. Measured across the facing, because the two are "
                + "also staggered along it — see RestStance, which lands them where the gait would "
                + "have them rather than side by side.");

            float seatedPelvis = HipsWorldY(
                m, none, ground.y, planner.Left.Position.y, planner.Right.Position.y);

            Assert.That(
                hungPelvis - seatedPelvis, Is.EqualTo(lastAirborne).Within(1e-3f),
                "The error goes straight into the pelvis one for one: HipsHeight.Solve is handed "
                + "footY - groundY and ApplyHips adds the ground back. 0.092 m is 18% of LegLength "
                + "and 1.5x AnkleHeight, and it doubles at 30 fps.");

            Assert.That(
                planner.Stepped, Is.True,
                "Both world targets moved, so the pose clock has to sample this frame instead of "
                + "holding the airborne pose to the next 1/12 s boundary.");
            Assert.That(planner.Left.Swinging || planner.Right.Swinging, Is.False);
            Assert.That(
                planner.StepIndex, Is.EqualTo(gaitBefore),
                "A landing re-plants; it does not re-phase. The accumulator, the alternation and "
                + "the step index have to survive the jump exactly as they survive the hang.");
            Assert.That(
                planner.Hanging, Is.False,
                "And the rig is back on the world, so ProceduralRig stops re-deriving the targets "
                + "every frame and puts them back on the pose grid.");
        }

        [Test]
        public void FootPlanner_AOneFrameContactDropoutDoesNotThrowAwayThePlantedFeet()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            FootTarget.GroundProbe floor = FlatGround();

            var planner = new FootPlanner();
            var ground = Vector3.zero;
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, floor);

            // Let the swing in flight land, so what is being protected is a plain planted stance
            // and not an arc sample.
            for (int i = 0; i < 60; i++)
            {
                PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, floor);
            }

            Vector3 leftBefore = planner.Left.Position;
            Vector3 rightBefore = planner.Right.Position;

            float trail = Mathf.Max(
                Mathf.Abs(Vector3.Dot(leftBefore - ground, Vector3.forward)),
                Mathf.Abs(Vector3.Dot(rightBefore - ground, Vector3.forward)));
            Assert.That(
                trail, Is.GreaterThan(m.Scaled(0.1f)),
                "Precondition: a stance foot is genuinely offset from the rest stance. It legitimately "
                + "trails the hips by up to StridePhase.StepInterval = 0.1817 m at lift-off, which is "
                + "exactly how far a spurious hang would teleport it.");

            // The flicker. CharacterController.isGrounded drops for a single frame at a step edge or
            // a slope crest — DebugMover's groundStickFactor comment names both — with the body still
            // at the same height over the same floor.
            PlannerFrame(planner, m, none, false, ground, Vector3.forward, 0f, floor);

            Assert.That(
                Vector3.Distance(planner.Left.Position, leftBefore), Is.LessThan(1e-5f),
                "One dropped frame is not a jump. Hanging on it snaps both feet to the stance "
                + "directly under the pelvis, which on C_Steps and D_Slopes is a per-edge skate of "
                + "up to 0.18 m plus a vertical pop, and it overwrites a swing mid-arc as well.");
            Assert.That(
                Vector3.Distance(planner.Right.Position, rightBefore), Is.LessThan(1e-5f));
            Assert.That(
                planner.Hanging, Is.False,
                "Inside the grace the feet are still standing on the world, so the orchestrator must "
                + "not switch to re-deriving them from the body either.");

            // Back on the ground: no landing correction either, because nothing was ever given up.
            PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, floor);

            Assert.That(Vector3.Distance(planner.Left.Position, leftBefore), Is.LessThan(1e-5f));
            Assert.That(Vector3.Distance(planner.Right.Position, rightBefore), Is.LessThan(1e-5f));
        }

        [Test]
        public void FootPlanner_TheContactGraceDoesNotSwallowTheStartOfARealJump()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            FootTarget.GroundProbe floor = FlatGround();

            var planner = new FootPlanner();
            var ground = Vector3.zero;
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, floor);

            // The other half of the grace's job. One 60 fps frame of DebugMover's 5.517 m/s take-off
            // already lifts the body 0.092 m, half again the ankle height and past Scaled(0.12) =
            // 0.0623 — so a real jump hangs on its very first airborne frame while a flicker, which
            // moves the body 0.0019 m in its first frame of free fall, does not.
            float rise = TouchdownSpeed(m) * FrameSeconds;
            Assert.That(
                rise, Is.GreaterThan(m.Scaled(0.12f)),
                "If this ever stops holding the grace is swallowing the jump it exists to tell "
                + "apart from a dropped frame.");

            PlannerFrame(planner, m, none, false, ground + Vector3.up * rise, Vector3.forward, 0f, floor);

            Assert.That(planner.Hanging, Is.True);
            Assert.That(
                planner.Left.Position.y, Is.EqualTo(ground.y + rise + m.AnkleHeight).Within(1e-4f),
                "Airborne the feet ride the body one for one — with the world targets left on the "
                + "take-off floor the two ground terms cancel and the whole mesh stays behind on it.");
            Assert.That(
                planner.Right.Position.y, Is.EqualTo(ground.y + rise + m.AnkleHeight).Within(1e-4f));
        }

        [Test]
        public void Airborne_TheRigRidesTheBodyInsteadOfHangingFromTheTakeOffFloor()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);

            // DebugMover's jump on this rig: jumpHeightFactor 0.6 of Height.
            float apex = m.Height * 0.6f;
            var takeOff = new Vector3(3f, 0f, -2f);
            var atApex = new Vector3(3f, apex, -2f);

            var planner = new FootPlanner();
            planner.Reset(takeOff, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);

            // Walk a few steps first, so the gait carries real state into the jump.
            for (int i = 0; i < 40; i++)
            {
                PlannerFrame(
                    planner, m, none, true, takeOff, Vector3.forward,
                    m.Scaled(0.7f) / 30f, FlatGround());
            }

            int gaitBefore = planner.StepIndex;

            // The trap, kept as arithmetic so it cannot come back unseen. The planner is the only
            // thing gated on IsGrounded, so the world foot targets stay where take-off left them
            // and the two ground terms cancel exactly:
            // hipsWorldY = (footWorldY - groundY) + restHeight + groundY = footWorldY + restHeight.
            float onTheFloor = HipsWorldY(
                m, none, takeOff.y, planner.Left.Position.y, planner.Right.Position.y);
            float frozenAtApex = HipsWorldY(
                m, none, atApex.y, planner.Left.Position.y, planner.Right.Position.y);

            Assert.That(
                frozenAtApex - onTheFloor,
                Is.EqualTo(0f).Within(1e-4f),
                "Frozen world foot targets pin the pelvis to a constant world height with no "
                + "dependence at all on where the body has got to. Every bone is a child of Hips, "
                + "so that is the whole mesh left standing on the take-off floor for the length of "
                + "the jump. This assertion documents the cancellation; the ones below are the fix.");

            // Hung from the body instead: foot minus ground is the constant AnkleHeight, so the
            // pelvis tracks the capsule one for one. The apex is 1.0869 m above the plant, far past
            // the contact grace, so this hangs on the frame it is asked.
            PlannerFrame(planner, m, none, false, atApex, Vector3.forward, 0f, FlatGround());
            float hungAtApex = HipsWorldY(
                m, none, atApex.y, planner.Left.Position.y, planner.Right.Position.y);

            Assert.That(
                hungAtApex - onTheFloor,
                Is.EqualTo(apex).Within(1e-4f),
                "Airborne the rig has to ride the capsule one for one. The leg shaping up there — "
                + "spec 12's tuck and reach — is a separate job, but until it lands the mesh still "
                + "must not come off the collider.");

            Assert.That(
                hungAtApex,
                Is.EqualTo(atApex.y + m.HipsHeightForReach(
                    StridePhase.StepInterval(m.Scaled(0.7f)))).Within(1e-4f),
                "And the pose it rides in is the ordinary rest stance, so the legs stay inside the "
                + "chain the whole way up rather than going bar-straight.");

            Assert.That(
                planner.Left.Swinging || planner.Right.Swinging, Is.False,
                "A swing in progress at take-off is aiming at a spot on a floor the character has "
                + "left; it has to end rather than carry the foot across the sky to it.");
            Assert.That(
                planner.StepIndex, Is.EqualTo(gaitBefore),
                "Hanging is not a Reset: the accumulator, the alternation and the step index have "
                + "to survive the jump, or every landing re-phases the walk from scratch.");
        }

        [Test]
        public void RestStance_PutsBothFeetUnderTheBodyAndMovesThemWithIt()
        {
            RigMetrics m = Zombie();
            Vector3 facing = Facing(75f);            // the zombie is spawned yawed in the test scene
            var ground = new Vector3(-13f, 1.2f, -13f);

            Vector3 left, right;
            RestStance.Feet(ground, facing, Vector3.up, m, out left, out right);

            Assert.That(
                Vector3.Distance(left, right), Is.EqualTo(m.StanceWidth).Within(1e-4f),
                "The stance comes from the rig, never from a typed-in width.");
            Assert.That(left.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f),
                "An ankle, not a sole: the Foot bone is the ankle everywhere else in this system.");
            Assert.That(right.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f));
            Assert.That(
                Vector3.Dot(right - left, facing), Is.EqualTo(0f).Within(1e-4f),
                "The feet sit side by side across the facing, not one in front of the other.");

            var moved = ground + new Vector3(0.4f, 1.0869f, -0.7f);
            Vector3 movedLeft, movedRight;
            RestStance.Feet(moved, facing, Vector3.up, m, out movedLeft, out movedRight);

            Assert.That(
                movedLeft - left, Is.EqualTo(moved - ground).Using(Vector3EqualityComparer.Instance),
                "One for one with the body, which is the whole point in the air.");
            Assert.That(
                movedRight - right, Is.EqualTo(moved - ground).Using(Vector3EqualityComparer.Instance));
        }

        [Test]
        public void CapsuleGround_ComesFromTheColliderAndNotFromWhereTheModelWasParked()
        {
            RigMetrics m = Zombie();
            const float radius = 0.25f;
            const float skin = 0.025f;
            float height = m.Height;

            // The bench recipe's centre: it puts the capsule's ground plane on the mover's own
            // origin, so transform.position IS the plane the character stands on.
            var centre = new Vector3(0f, height * 0.5f - skin, 0f);
            var position = new Vector3(-13f, 1.2f, -13f);

            Vector3 ground = CapsuleGround.Point(position, centre, height, radius, skin);

            Assert.That(
                ground, Is.EqualTo(position).Using(Vector3EqualityComparer.Instance),
                "With centre = height/2 - skinWidth the capsule stands on the object's own origin.");

            Assert.That(
                CapsuleGround.Point(position + Vector3.up * 2f, centre, height, radius, skin).y,
                Is.EqualTo(ground.y + 2f).Within(1e-5f),
                "It tracks the mover one for one — that is the whole reason the rig asks the mover "
                + "for it instead of deriving a plane from the model, whose pivot is at the waist "
                + "and whose local height nothing checks.");

            Assert.That(
                CapsuleGround.Point(position, centre, radius, radius, skin).y,
                Is.EqualTo(position.y + centre.y - radius + skin).Within(1e-5f),
                "Unity refuses a capsule shorter than its own diameter and behaves as a sphere. "
                + "Reading the typed height back would put the reported plane inside the collider.");
        }

        [Test]
        public void ZoneWeight_PartialWeightBlendsInsteadOfRunningAtFullStrength()
        {
            Quaternion incoming = Quaternion.identity;
            Quaternion solved = Quaternion.AngleAxis(40f, Vector3.right);

            Assert.That(
                Quaternion.Angle(ZoneWeight.Blend(incoming, solved, 1f), solved), Is.LessThan(1e-3f),
                "Full weight is exactly the solved pose, not a slerp that happens to land on it.");
            Assert.That(
                Quaternion.Angle(ZoneWeight.Blend(incoming, solved, 0f), incoming), Is.LessThan(1e-3f));

            Assert.That(
                Quaternion.Angle(incoming, ZoneWeight.Blend(incoming, solved, 0.5f)),
                Is.EqualTo(20f).Within(1e-2f),
                "legWeight is a blend weight on the pelvis — a Lerp on the height, a scale on pitch, "
                + "roll and yaw lag — so it has to mean the same thing on the legs. Read as a "
                + "boolean there, weight 0.5 gives a half-placed pelvis with the legs solved at 100% "
                + "against it, which is not a pose anything asked for.");
        }

        [Test]
        public void ZoneWeight_PartialWeightDoesNotCreepToFullOverFrames()
        {
            Quaternion rest = Quaternion.identity;
            Quaternion solved = Quaternion.AngleAxis(40f, Vector3.right);
            const float weight = 0.5f;

            // The bench has no AnimatorController, so nothing resets these bones between frames and
            // the "incoming" pose is this component's own output from last frame. Slerping toward
            // the solve from there is an exponential: any weight above zero converges on full
            // strength within a few frames, and the weight quietly behaves as 1 exactly where the
            // numbers get tuned.
            Quaternion bone = rest;
            Quaternion lastWritten = rest;
            bool written = false;

            for (int frame = 0; frame < 120; frame++)
            {
                Quaternion incoming = bone;
                if (written && ZoneWeight.IsOwnOutput(incoming, lastWritten))
                {
                    incoming = rest;
                }

                bone = ZoneWeight.Blend(incoming, solved, weight);
                lastWritten = bone;
                written = true;
            }

            Assert.That(
                Quaternion.Angle(rest, bone), Is.EqualTo(20f).Within(1e-2f),
                "Recognising our own untouched output and blending from the rest pose instead is "
                + "what keeps a partial weight meaning the same thing with and without an Animator.");
        }

        [Test]
        public void ZoneWeight_SilenceThresholdIsSharedByEveryZone()
        {
            Assert.That(ZoneWeight.Silences(0f), Is.True);
            Assert.That(
                ZoneWeight.Silences(ZoneWeight.Silent), Is.True,
                "At the threshold the zone writes nothing at all rather than something that looks "
                + "like nothing: this runs after the Animator, so any write at zero destroys the clip.");
            Assert.That(ZoneWeight.Silences(0.01f), Is.False);
            Assert.That(ZoneWeight.Silences(1f), Is.False);
            Assert.That(ZoneWeight.Silences(float.NaN), Is.True, "A NaN weight must silence, not write.");
        }

        [Test]
        public void Wrongness_AtZeroTheTwoSidesAreIdenticalAndExactlyNeutral()
        {
            WrongnessProfile p = Wrongness.Evaluate(0f);

            Assert.That(p.LeftStrideScale, Is.EqualTo(p.RightStrideScale).Within(1e-6f));
            Assert.That(p.LeftArcScale, Is.EqualTo(p.RightArcScale).Within(1e-6f));

            // Identical to each other is not enough. Every multiplier has to be exactly 1: these
            // scale the tuned strideLength and arcHeight, so a baseline that drifted to, say,
            // 0.9 on both sides would still be symmetric — and would permanently shorten every
            // stride and shrink every foot lift at wrongness 0, which is precisely where spec 12
            // and concept 02 promise a correct human walk.
            Assert.That(p.LeftStrideScale, Is.EqualTo(1f).Within(1e-6f), "Wrongness 0 must not shorten the stride.");
            Assert.That(p.RightStrideScale, Is.EqualTo(1f).Within(1e-6f), "Wrongness 0 must not lengthen the stride.");
            Assert.That(p.LeftArcScale, Is.EqualTo(1f).Within(1e-6f), "Wrongness 0 must not shrink the foot lift.");
            Assert.That(p.RightArcScale, Is.EqualTo(1f).Within(1e-6f), "Wrongness 0 must not shrink the foot lift.");

            Assert.That(p.TimingJitter, Is.EqualTo(0f).Within(1e-6f));
            Assert.That(p.LateralSwayFactor, Is.EqualTo(0f).Within(1e-6f));
        }

        [Test]
        public void Wrongness_AtOneOneFootDragsAndTheSidesDiverge()
        {
            WrongnessProfile p = Wrongness.Evaluate(1f);

            Assert.That(p.LeftArcScale, Is.LessThan(0.2f), "At full wrongness one foot scrapes the floor.");
            Assert.That(
                Mathf.Abs(p.LeftStrideScale - p.RightStrideScale), Is.GreaterThan(0.2f),
                "Symmetry is the thing that reads as robotic; full wrongness must break it.");
        }

        [Test]
        public void Wrongness_IsClampedOutsideZeroToOne()
        {
            Assert.That(
                Wrongness.Evaluate(-5f).LateralSwayFactor,
                Is.EqualTo(Wrongness.Evaluate(0f).LateralSwayFactor).Within(1e-6f));
            Assert.That(
                Wrongness.Evaluate(5f).LateralSwayFactor,
                Is.EqualTo(Wrongness.Evaluate(1f).LateralSwayFactor).Within(1e-6f));
        }

        [Test]
        public void PoseClock_HoldsWithinAStepAndAdvancesAcrossOne()
        {
            var clock = new PoseClock(12);

            Assert.That(clock.Tick(0.000f), Is.True, "First sample must always tick.");
            Assert.That(clock.Tick(0.040f), Is.False, "Still inside the first 1/12 second.");
            Assert.That(clock.Tick(0.083f), Is.False, "1/12 = 0.08333, so 0.083 is still inside.");
            Assert.That(clock.Tick(0.084f), Is.True, "Crossed into the next step.");
            Assert.That(clock.Tick(0.090f), Is.False);
        }

        [Test]
        public void PoseClock_ZeroFpsTicksEveryFrame()
        {
            var clock = new PoseClock(0);

            Assert.That(clock.Tick(0f), Is.True);
            Assert.That(clock.Tick(0.0001f), Is.True, "Quantisation off means the pose is live.");
            Assert.That(clock.Tick(0.0002f), Is.True);
        }

        [Test]
        public void PoseClock_SkippingSeveralStepsStillTicksExactlyOnce()
        {
            var clock = new PoseClock(12);
            clock.Tick(0f);

            Assert.That(clock.Tick(5f), Is.True, "A hitch must resync, not queue up ticks.");
            Assert.That(clock.Tick(5.001f), Is.False);
        }

        [Test]
        public void PoseClock_ForcedTickSamplesOffTheGrid()
        {
            var clock = new PoseClock(12);
            clock.Tick(0f);

            Assert.That(clock.Tick(0.040f), Is.False, "Sanity: mid-cell without the trigger holds.");
            Assert.That(
                clock.Tick(0.040f, true), Is.True,
                "design/12: the step trigger updates the target immediately, off the grid.");
        }

        [Test]
        public void PoseClock_ForcedTickKeepsTheGridPhase()
        {
            var clock = new PoseClock(12);
            clock.Tick(0f);
            clock.Tick(0.040f, true);

            Assert.That(
                clock.Tick(0.083f), Is.False,
                "Forcing spends the current cell, it does not restart the grid from the trigger.");
            Assert.That(
                clock.Tick(0.084f), Is.True,
                "The next natural tick is on the boundary it always would have been.");
        }

        [Test]
        public void PoseClock_ForcedTickIsHarmlessWithQuantisationOff()
        {
            var clock = new PoseClock(0);

            Assert.That(clock.Tick(0f, true), Is.True);
            Assert.That(clock.Tick(0.0001f, false), Is.True, "Still live, forced or not.");
        }

        /// <summary>Flat ground at an arbitrary height — a stair tread, or the floor the capsule
        /// has just been lifted onto.</summary>
        private static FootTarget.GroundProbe PlaneAt(float y)
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                point = new Vector3(from.x, y, from.z);
                normal = Vector3.up;
                return from.y >= y && from.y - y <= maxDistance;
            };
        }

        /// <summary>Flat ground that drops to a lower plateau past a line — a ledge with a floor
        /// under it, which is what distinguishes a step down from the void <see cref="GroundEndingAt"/>
        /// models. The drop is what <c>FootPlanner.StepDownBudget</c> decides whether to commit to.</summary>
        private static FootTarget.GroundProbe StepDownAt(float edgeZ, float depth)
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                float y = from.z <= edgeZ ? 0f : -depth;
                point = new Vector3(from.x, y, from.z);
                normal = Vector3.up;
                return from.y >= y && from.y - y <= maxDistance;
            };
        }

        /// <summary>
        /// A stair tread the body has not climbed yet — the mirror of <see cref="StepDownAt"/>, and
        /// what a swing foot is committed to while the body is still on the floor below it.
        ///
        /// Modelled as a <em>solid box</em> standing on the floor, not as a second infinite plane,
        /// because the difference is the whole of the probe-height question.
        /// <c>Physics.Raycast</c> does not report a collider whose inside the ray starts in, so a
        /// probe column that begins below the tread but inside the riser's footprint does not miss:
        /// it passes through the riser and comes back with the floor the riser is standing on, at
        /// <c>y = 0</c>, and <see cref="FootTarget.Resolve"/> accepts that as ground and plants the
        /// foot inside the step. A plane-shaped fake reports a clean miss there instead, which is a
        /// kinder answer than the engine gives and hides the failure completely.
        /// </summary>
        private static FootTarget.GroundProbe SolidStepAt(float edgeZ, float rise)
        {
            return (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
            {
                normal = Vector3.up;
                float surface = from.z > edgeZ && from.y >= rise ? rise : 0f;
                point = new Vector3(from.x, surface, from.z);
                return from.y >= surface && from.y - surface <= maxDistance;
            };
        }

        /// <summary>
        /// Frames of walking it takes to fill the step accumulator once out of a
        /// <see cref="FootPlanner.Reset"/> — the trigger is distance-driven, so the frame it fires
        /// on is arithmetic rather than a guess. 28 at this rig's walk speed and 60 fps.
        /// </summary>
        private static int FramesToFirstFootfall(RigMetrics m)
        {
            float perFrame = m.Scaled(0.7f) * 1.1f * FrameSeconds;
            return Mathf.CeilToInt(StridePhase.StepInterval(m.Scaled(0.7f)) / perFrame);
        }

        /// <summary>
        /// Where <c>ProceduralRig</c> puts one <c>UpperLeg</c> joint, given the pelvis's world
        /// height: converted to the joint by <see cref="RigMetrics.HipToJointDrop"/> and offset half
        /// a stance across the facing, on the body's own horizontal position.
        ///
        /// That last offset is what makes the check meaningful rather than circular: the foot
        /// targets carry the same lateral offset (<c>FootPlanner.BeginStep</c> and
        /// <see cref="RestStance"/> both build it from <c>Cross(up, facing) * StanceWidth/2</c>), so
        /// the two cancel and what is left is the fore-aft and vertical geometry the envelope is
        /// actually solved for.
        ///
        /// A <em>world</em> pelvis height and not a height above a ground plane, because those are
        /// two different planes the moment the pose grid is in play: <c>ProceduralRig</c> solves the
        /// height against the ground it sampled on the tick and holds both until the next one — see
        /// <see cref="HipsSolver_WalkingASlopeKeepsEveryFootInsideTheReachEnvelope"/>.
        /// </summary>
        private static Vector3 UpperLegJointAt(
            RigMetrics m, Vector3 ground, Vector3 facing, float hipsWorldY, bool left)
        {
            Vector3 side = Vector3.Cross(Vector3.up, facing).normalized * (m.StanceWidth * 0.5f);
            return new Vector3(ground.x, hipsWorldY - m.HipToJointDrop, ground.z)
                   + (left ? -side : side);
        }

        /// <summary>As <see cref="UpperLegJointAt"/>, for a pelvis height measured above
        /// <paramref name="ground"/> itself — the live-solve case, where the two planes coincide.</summary>
        private static Vector3 UpperLegJoint(
            RigMetrics m, Vector3 ground, Vector3 facing, float hipsHeight, bool left)
        {
            return UpperLegJointAt(m, ground, facing, ground.y + hipsHeight, left);
        }

        /// <summary>
        /// Worst over-reach of either leg this frame: joint-to-target distance past
        /// <see cref="RigMetrics.ReachLimit"/>, negative while both are inside. The foot targets are
        /// passed in rather than read off the planner because what <c>ProceduralRig.ApplyLeg</c>
        /// solves against is the <em>held</em> pair, not the live one.
        /// </summary>
        private static float WorstOverReach(
            RigMetrics m, Vector3 ground, Vector3 facing, float hipsWorldY,
            Vector3 leftFoot, Vector3 rightFoot)
        {
            float left = Vector3.Distance(
                UpperLegJointAt(m, ground, facing, hipsWorldY, true), leftFoot);
            float right = Vector3.Distance(
                UpperLegJointAt(m, ground, facing, hipsWorldY, false), rightFoot);
            return Mathf.Max(left, right) - m.ReachLimit;
        }

        /// <summary>As above, for a live solve against the planner's current feet.</summary>
        private static float WorstOverReach(
            FootPlanner planner, RigMetrics m, Vector3 ground, Vector3 facing, float hipsHeight)
        {
            return WorstOverReach(
                m, ground, facing, ground.y + hipsHeight,
                planner.Left.Position, planner.Right.Position);
        }

        [TestCase(30, 12)]
        [TestCase(60, 12)]
        [TestCase(120, 12)]
        [TestCase(60, 24)]
        public void HipsSolver_WalkingASlopeKeepsEveryFootInsideTheReachEnvelope(int renderFps, int poseFps)
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            float limit = SlopeBudget.MaxDegrees(m, m.Scaled(.7f), 55f);
            float dt = 1f / renderFps;
            foreach (float degrees in new[] { 0f, 20f, -20f, 40f, -40f, limit, -limit })
            {
                var planner = new FootPlanner {
                    PlantBias = Mathf.Clamp(.12f / m.Scaled(.7f), .1f, .9f),
                    CrossMargin = m.Scaled(.7f) * .15f
                };
                var solver = new HipsSolver();
                var clock = new PoseClock(poseFps);
                var ramp = Slope(degrees, 0f);
                float gradient = -Mathf.Tan(degrees * Mathf.Deg2Rad);
                Vector3 ground = Vector3.zero;
                planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(.7f)), m);
                Vector3 heldGround = ground, sampledBody = ground;
                Vector3 heldLeft = default, heldRight = default;
                HipsSolver.Result held = default;
                float leftAllowance = 0f, rightAllowance = 0f, sinceSolve = 0f;
                int heldFrames = 0, exactChecks = 0, stanceFrames = 0, contacts = 0;
                for (int frame = 0; frame < renderFps * 5; frame++)
                {
                    float displacement = m.Scaled(.7f) * 1.1f * dt;
                    ground.z += displacement;
                    ground.y = ground.z * gradient;
                    SlopePlannerFrame(planner, m, none, ground, Vector3.forward, displacement, ramp, dt);
                    sinceSolve += dt;
                    bool sampled = clock.Tick(frame * dt, planner.Stepped);
                    if (sampled)
                    {
                        heldGround = planner.PlantGround;
                        sampledBody = ground;
                        heldLeft = planner.Left.Position;
                        heldRight = planner.Right.Position;
                        held = SolveHips(solver, m, none, planner.GaitPhase, Vector3.forward,
                            heldLeft - heldGround, heldRight - heldGround,
                            bobScale: 0f, secondsSinceLastSolve: sinceSolve, hipsDescentFactor: SlopeDescent(m));
                        sinceSolve = 0f;
                        // Independent geometric budget: the accepted trailing shuffle may exceed
                        // the designed horizontal span; descent has a separate finite limit. Neither
                        // allowance is measured from the solver result under test.
                        float leftCeiling = SampleWorldHipCeiling(m, heldGround, heldLeft, heldRight, true);
                        float rightCeiling = SampleWorldHipCeiling(m, heldGround, heldRight, heldLeft, false);
                        float expectedPelvis = Mathf.Max(Mathf.Min(leftCeiling, rightCeiling),
                            Mathf.Max(leftCeiling, rightCeiling) - m.Scaled(SlopeDescent(m)));
                        Assert.That(heldGround.y + held.Height, Is.EqualTo(expectedPelvis).Within(1e-4f),
                            "The sampled pelvis must compose in world space without double-counting the ramp.");
                        leftAllowance = SampleReachAllowance(m, heldGround, heldLeft, heldRight, true);
                        rightAllowance = SampleReachAllowance(m, heldGround, heldRight, heldLeft, false);
                    }
                    else heldFrames++;

                    float bodyOffPlant = ground.y - planner.PlantGround.y;
                    float pelvisY = heldGround.y + held.Height + bodyOffPlant;
                    float cellTravel = Vector3.ProjectOnPlane(ground - sampledBody, Vector3.up).magnitude
                        + Mathf.Abs(bodyOffPlant);
                    foreach (bool isLeft in new[] { true, false })
                    {
                        Vector3 foot = isLeft ? heldLeft : heldRight;
                        Vector3 joint = UpperLegJointAt(m, ground, Vector3.forward, pelvisY, isLeft);
                        float allowance = (isLeft ? leftAllowance : rightAllowance) + cellTravel;
                        float distance = Vector3.Distance(joint, foot);
                        Assert.That(distance - m.ReachLimit, Is.LessThanOrEqualTo(allowance + 1e-4f),
                            $"{degrees} degrees, frame {frame}: unexplained pre-clamp reach error");
                        Assert.That(distance, Is.GreaterThanOrEqualTo(m.FoldLimit - 1e-4f),
                            $"{degrees} degrees, frame {frame}: folded knee before IK");
                        Vector3 clamped = ReachEnvelope.Clamp(joint, foot, m.ReachLimit);
                        Assert.That(Vector3.Distance(clamped, foot), Is.LessThanOrEqualTo(allowance + 1e-4f));
                        Assert.That(Vector3.Distance(joint, clamped), Is.InRange(m.FoldLimit - 1e-4f, m.ReachLimit + 1e-4f));
                        if (sampled && allowance <= 1e-6f)
                        {
                            exactChecks++;
                            Assert.That(distance, Is.LessThanOrEqualTo(m.ReachLimit + 1e-4f));
                        }
                        FootPlanner.Foot live = isLeft ? planner.Left : planner.Right;
                        if (!live.Swinging && degrees != 0f && Mathf.Abs(degrees) <= 40f)
                            Assert.That(Vector3.Angle(live.Normal, Vector3.up), Is.EqualTo(Mathf.Abs(degrees)).Within(.001f));
                        if (!live.Swinging && Vector3.Angle(live.Normal, Vector3.up) > .01f)
                        {
                            Vector3 sole = live.Position - live.Normal * m.AnkleHeight;
                            Assert.That(sole.y - sole.z * gradient, Is.EqualTo(0f).Within(1e-4f));
                            Assert.That(Vector3.Angle(live.Normal, Vector3.up), Is.EqualTo(Mathf.Abs(degrees)).Within(.001f));
                            contacts++;
                        }
                    }
                    if (!planner.Left.Swinging && !planner.Right.Swinging) stanceFrames++;
                }
                Assert.That(heldFrames, Is.GreaterThan(0), "The held-pose path must actually run.");
                Assert.That(exactChecks, Is.GreaterThan(0), "Strict unclamped reach must be exercised.");
                Assert.That(stanceFrames, Is.GreaterThan(0));
                if (degrees != 0f) Assert.That(contacts, Is.GreaterThan(0));
            }
        }

        private static float SampleWorldHipCeiling(RigMetrics m, Vector3 plane, Vector3 foot, Vector3 other, bool left)
        {
            float horizontal = Vector3.ProjectOnPlane(foot - plane
                + Vector3.right * (left ? m.StanceWidth * .5f : -m.StanceWidth * .5f), Vector3.up).magnitude;
            float design = StridePhase.StepInterval(m.Scaled(.7f));
            float reserve = Mathf.Min(foot.y, other.y) - plane.y < -m.AnkleHeight * .25f
                ? Mathf.Max(design, horizontal) : design;
            return foot.y + m.HipToJointDrop
                + Mathf.Sqrt(Mathf.Max(0f, m.ReachLimit * m.ReachLimit - reserve * reserve));
        }

        private static float SampleReachAllowance(RigMetrics m, Vector3 plane, Vector3 foot, Vector3 other, bool left)
        {
            float interval = StridePhase.StepInterval(m.Scaled(.7f));
            float side = m.StanceWidth * .5f;
            float horizontal = Vector3.ProjectOnPlane(foot - plane + Vector3.right * (left ? side : -side), Vector3.up).magnitude;
            float otherHorizontal = Vector3.ProjectOnPlane(other - plane + Vector3.right * (left ? -side : side), Vector3.up).magnitude;
            bool terrainDrop = Mathf.Min(foot.y, other.y) - plane.y < -m.AnkleHeight * .25f;
            float reserve = terrainDrop ? Mathf.Max(interval, horizontal) : interval;
            float otherReserve = terrainDrop ? Mathf.Max(interval, otherHorizontal) : interval;
            float span = Mathf.Sqrt(Mathf.Max(0f, m.ReachLimit * m.ReachLimit - reserve * reserve));
            float otherSpan = Mathf.Sqrt(Mathf.Max(0f, m.ReachLimit * m.ReachLimit - otherReserve * otherReserve));
            float descentShortfall = Mathf.Max(0f, other.y + otherSpan - foot.y - span - m.Scaled(SlopeDescent(m)));
            return Mathf.Max(0f, Mathf.Sqrt(horizontal * horizontal + (span + descentShortfall) * (span + descentShortfall)) - m.ReachLimit);
        }

        /// <summary>Closest either <c>UpperLeg</c> joint gets to its own foot target this frame,
        /// i.e. how near the pose is to the fold end of the annulus. The mirror of
        /// <see cref="WorstOverReach"/>, and needed for the same reason: <c>TwoBoneIk</c> clamps
        /// both ends and is silent at both.</summary>
        private static float WorstUnderReach(
            RigMetrics m, Vector3 ground, Vector3 facing, float hipsWorldY,
            Vector3 leftFoot, Vector3 rightFoot)
        {
            float left = Vector3.Distance(
                UpperLegJointAt(m, ground, facing, hipsWorldY, true), leftFoot);
            float right = Vector3.Distance(
                UpperLegJointAt(m, ground, facing, hipsWorldY, false), rightFoot);
            return Mathf.Min(left, right);
        }

        /// <summary>
        /// Ankle position of a foot planted <paramref name="foreAft"/> along the walk from the body's
        /// ground point, on a ramp of <paramref name="degrees"/> that rises with +Z.
        ///
        /// The ankle offset goes along the surface normal, not world up — <see cref="FootTarget.Resolve"/>
        /// and design/12 both insist on it, and it is what pushes the downhill foot further out
        /// horizontally than the stride alone accounts for.
        /// </summary>
        private static Vector3 RampAnkle(RigMetrics m, float degrees, float foreAft)
        {
            float theta = degrees * Mathf.Deg2Rad;
            Vector3 normal = new Vector3(0f, Mathf.Cos(theta), -Mathf.Sin(theta));
            return new Vector3(0f, foreAft * Mathf.Tan(theta), foreAft) + normal * m.AnkleHeight;
        }

        [Test]
        public void HipsSolver_WalkingASlopeKeepsEveryFootOutsideTheFoldLimit()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 facing = Vector3.forward;
            float stride = m.Scaled(0.7f);
            float h = StridePhase.StepInterval(stride);

            // The stance is placed rather than walked into. FootPlanner cannot be driven up a ramp
            // this steep at present — its own staleness test re-plants both feet flat every few
            // frames and the gait never reaches this pose — and that is a planner defect, not a
            // reason to leave the pelvis unguarded against the pose the reach budget is documented
            // against. StridePhase's own remark is the model used here: the foot plants a step
            // interval ahead of the hips and holds its world position for one full stride of travel,
            // so the pair sweeps from (+interval, 0) to (0, -interval) across one step.
            float cap = SlopeBudget.MaxDegrees(m, stride, 55f);
            float descent = SlopeBudget.DescentFactor(m, stride, cap, 0.4f);

            foreach (float magnitude in new[] { 20f, 30f, 40f, 45f, cap })
            {
                foreach (float degrees in new[] { magnitude, -magnitude })
                {
                    float closest = float.PositiveInfinity;
                    string where = "never";

                    for (int i = 0; i <= 40; i++)
                    {
                        // Fraction of the step, and the gait phase that goes with it: StepsPerStride
                        // footfalls make one stride, so one step is half a turn of GaitPhase.
                        float f = i / 40f;
                        float stepPhase = f / StridePhase.StepsPerStride;

                        Vector3 left = RampAnkle(m, degrees, h * (1f - f));
                        Vector3 right = RampAnkle(m, degrees, -h * f);

                        // Placed under their own hips, exactly as HipsSolver's call site expects.
                        Vector3 side = Vector3.Cross(Vector3.up, facing).normalized
                                       * (m.StanceWidth * 0.5f);
                        HipsSolver.Result pose = SolveHips(
                            new HipsSolver(), m, none, stepPhase, facing,
                            left - side, right + side,
                            hipsDescentFactor: descent);

                        float under = WorstUnderReach(
                            m, Vector3.zero, facing, pose.Height, left - side, right + side);

                        if (under < closest)
                        {
                            closest = under;
                            where =
                                "step fraction " + f.ToString("F3")
                                + ", pelvis " + pose.Height.ToString("F4")
                                + ", left " + (left - side).ToString("F4")
                                + ", right " + (right + side).ToString("F4");
                        }
                    }

                    Assert.That(
                        closest, Is.GreaterThanOrEqualTo(m.FoldLimit - 1e-4f),
                        "At " + degrees + " degrees a foot target came " + closest + " m from its "
                        + "own UpperLeg joint, inside the fold limit " + m.FoldLimit + ". "
                        + "HipsSolver enforces a reach ceiling and no floor, then walks the bob and "
                        + "the landing squat down from it — and on a ramp that ceiling is already "
                        + "the LOW foot's, so every millimetre of the descent comes out of the HIGH "
                        + "foot's fold margin. TwoBoneIk answers by laying the shin flat back along "
                        + "the thigh and leaving the foot short of its world target, as silently as "
                        + "it answers the far end by straightening. At " + where);
                }
            }
        }

        [Test]
        public void HipsSolver_FoldFloorSurvivesThePoseCellTheSolveIsHeldFor()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 facing = Vector3.forward;
            float stride = m.Scaled(0.7f);
            float h = StridePhase.StepInterval(stride);

            float cap = SlopeBudget.MaxDegrees(m, stride, 55f);
            float descent = SlopeBudget.DescentFactor(m, stride, cap, 0.4f);

            // One pose cell of travel, which is the whole point of this test as against
            // HipsSolver_WalkingASlopeKeepsEveryFootOutsideTheFoldLimit above. ProceduralRig holds
            // heldHips and the held foot targets on a PoseClock(12) while ApplyHips keeps the
            // pelvis's horizontal on the capsule every frame — it overwrites only .y — so the body
            // walks out from under a solve that is not re-made until the next tick. The speed is
            // the one HipsSolver_WalkingASlopeKeepsEveryFootInsideTheReachEnvelope walks the bench
            // at, m.Scaled(0.7f) * 1.1f metres a second.
            const float poseFps = 12f;
            float drift = stride * 1.1f / poseFps;

            foreach (float degrees in new[] { 0f, 20f, -20f, 40f, -40f, 45f, -45f, cap, -cap })
            {
                float closest = float.PositiveInfinity;
                string where = "never";

                for (int i = 0; i <= 40; i++)
                {
                    float f = i / 40f;
                    float stepPhase = f / StridePhase.StepsPerStride;

                    Vector3 left = RampAnkle(m, degrees, h * (1f - f));
                    Vector3 right = RampAnkle(m, degrees, -h * f);
                    Vector3 side = Vector3.Cross(Vector3.up, facing).normalized
                                   * (m.StanceWidth * 0.5f);

                    HipsSolver.Result pose = SolveHips(
                        new HipsSolver(), m, none, stepPhase, facing,
                        left - side, right + side,
                        hipsDescentFactor: descent);

                    // The tick's own ground point is the origin. A cell later the body — and with
                    // it both UpperLeg joints — is `drift` further along the walk, while the pelvis
                    // height and the two foot targets are still the ones solved at the tick. Only
                    // x and z of this are read; the height is passed as a world y of its own,
                    // exactly as ProceduralRig writes heldGround.y + heldHips.Height.
                    var drifted = new Vector3(0f, 0f, drift);

                    float under = WorstUnderReach(
                        m, drifted, facing, pose.Height, left - side, right + side);

                    if (under < closest)
                    {
                        closest = under;
                        where =
                            "step fraction " + f.ToString("F3")
                            + ", pelvis " + pose.Height.ToString("F4")
                            + ", left " + (left - side).ToString("F4")
                            + ", right " + (right + side).ToString("F4");
                    }
                }

                Assert.That(
                    closest, Is.GreaterThanOrEqualTo(m.FoldLimit - 1e-4f),
                    "At " + degrees + " degrees a foot target came " + closest + " m from its own "
                    + "UpperLeg joint, inside the fold limit " + m.FoldLimit + ", one pose cell "
                    + "after the solve that was supposed to keep it out. The fold floor is solved "
                    + "from the foot's INSTANTANEOUS horizontal offset while the reach ceiling is "
                    + "solved from the widest that offset gets — but a planted foot lands at "
                    + "+StepInterval from its own hip and leaves stance at -StepInterval, so its "
                    + "offset passes through zero and the stroke carries it INTO the fold for the "
                    + "whole first half of stance. TwoBoneIk answers by laying the shin flat back "
                    + "along the thigh, and ReachEnvelope.Clamp deliberately does not clamp the "
                    + "near end. At " + where);
            }
        }

        [Test]
        public void SlopeBudget_CapsTheRampAtWhatTheLegCanActuallyStandOn()
        {
            RigMetrics m = Zombie();
            float stride = m.Scaled(0.7f);
            float h = StridePhase.StepInterval(stride);

            // ProceduralRig's serialized appetites, which are what the shipped bench runs at.
            float accepted = SlopeBudget.MaxDegrees(m, stride, 55f);
            float descent = m.Scaled(SlopeBudget.DescentFactor(m, stride, accepted, 0.4f));

            Assert.That(
                accepted, Is.GreaterThan(0f).And.LessThanOrEqualTo(55f),
                "The serialized number is an appetite: it may be lowered by the geometry, never "
                + "raised by it.");

            // Every angle the planner is allowed to plant on has to leave the pelvis somewhere legal
            // for the whole stance. The stance a ramp produces is fixed: the two planted feet sit
            // one StepInterval apart along the walk, and the ankle offset goes along the surface
            // normal, so the downhill foot also carries AnkleHeight*sin(theta) of extra horizontal.
            for (float degrees = 1f; degrees <= accepted + 1e-3f; degrees += 1f)
            {
                float theta = degrees * Mathf.Deg2Rad;
                float lift = m.AnkleHeight * Mathf.Sin(theta);
                float drop = h * Mathf.Tan(theta);

                // Low foot, a whole step interval behind and down the ramp: its ceiling is the
                // highest the joint may stand. High foot, under its own hip: its fold span is the
                // lowest the joint may stand.
                float ceiling = -drop + m.ReachSpan(h + lift);
                float floor = m.FoldSpan(lift);

                Assert.That(
                    ceiling, Is.GreaterThanOrEqualTo(floor),
                    "At " + degrees + " degrees the low foot's reach ceiling is " + ceiling
                    + " and the high foot's fold floor is " + floor + ": there is no pelvis height "
                    + "that serves both, so one leg locks straight or the other folds inside out "
                    + "whatever the solver does. The planner must not accept ground it cannot be "
                    + "stood on.");

                // And the pelvis has to be ALLOWED to go there. HipsHeight.Solve hangs the pelvis
                // off the lower ceiling but refuses to descend more than the descent budget below
                // the higher one, so a budget smaller than the spread the ramp opens up holds the
                // pelvis above the low foot's own envelope — over-reach produced by the limit that
                // exists to prevent it.
                float spread = drop + m.ReachSpan(h) - m.ReachSpan(h + lift);

                Assert.That(
                    descent, Is.GreaterThanOrEqualTo(spread - 1e-4f),
                    "At " + degrees + " degrees the two feet's ceilings lie " + spread
                    + " m apart and the pelvis may only descend " + descent + " m, so it is held "
                    + (spread - descent) + " m above the trailing foot's own reach envelope. "
                    + "hipsDescentFactor and maxSlopeDegrees are set in the same component with "
                    + "nothing relating them; one of the two has to be derived from the other.");
            }
        }

        [Test]
        public void SlopeBudget_DescentBudgetStaysInsideTheFoldEndItIsSpentAgainst()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 facing = Vector3.forward;
            float stride = m.Scaled(0.7f);
            float h = StridePhase.StepInterval(stride);

            float cap = SlopeBudget.MaxDegrees(m, stride, 55f);
            float factor = SlopeBudget.DescentFactor(m, stride, cap, 0.4f);

            // The budget is one scalar and it is spent on every kind of ground, not only on the
            // ramp it was derived for: ProceduralRig evaluates DescentFactor once at the derived
            // CAP and hands the answer to HipsSolver and to FootPlanner.StepDownBudget on every
            // frame, flat ground included. So it has to be legal at the tightest ground it can be
            // spent on, and that is flat: the standing foot at a footfall is directly under its own
            // hip, so nothing but the pelvis height keeps it out of the fold.
            float ceiling = m.ReachSpan(h) - m.FoldSpan(0f);

            Assert.That(
                m.Scaled(factor), Is.LessThanOrEqualTo(ceiling + 1e-4f),
                "The descent budget is " + m.Scaled(factor) + " m against a fold-feasible maximum "
                + "of " + ceiling + " m. DescentFactor is derived against the reach spread alone "
                + "and never checked against the fold end, so it authorises a pelvis the leg "
                + "cannot fold that far for.");

            // And the same thing through the solver, which is where it is actually spent: step off
            // a ledge deeper than the budget and HipsHeight.Solve returns the standing foot's own
            // ceiling less the whole budget. The fold floor cannot catch it — it is Min()ed against
            // that solve, and where the two conflict the Min takes the solve by design.
            float pelvis = SolveHips(
                new HipsSolver(), m, none, 0f, facing,
                m.AnkleHeight - 1f, m.AnkleHeight,
                hipsDescentFactor: factor, bobScale: 0f).Height;

            Vector3 side = Vector3.Cross(Vector3.up, facing).normalized * (m.StanceWidth * 0.5f);
            float closest = WorstUnderReach(
                m, Vector3.zero, facing, pelvis,
                Vector3.up * (m.AnkleHeight - 1f) - side, Vector3.up * m.AnkleHeight + side);

            Assert.That(
                closest, Is.GreaterThanOrEqualTo(m.FoldLimit - 1e-4f),
                "Walking off a ledge deeper than the descent budget left the standing foot "
                + closest + " m from its own UpperLeg joint, inside the fold limit " + m.FoldLimit
                + " and inside TwoBoneIk's own clamp of " + Mathf.Abs(m.Thigh - m.Shin) + ". "
                + "FootPlanner.StepDownBudget commits to exactly this drop, so it is ground the "
                + "planner walks onto rather than a pose only the bench can reach.");
        }

        [Test]
        public void HipsSolver_HoldingATurnCostsOnlyTheReachTheTwistActuallySpends()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            var solver = new HipsSolver();
            float h = StridePhase.StepInterval(m.Scaled(0.7f));

            // Hold a turn: seed the yaw, then flick so the lag sits on its bound. bobScale 0 so the
            // only thing between the pelvis and its reach ceiling is the rotation under test.
            SolveHips(solver, m, none, 0f, Facing(0f), m.AnkleHeight, m.AnkleHeight, bobScale: 0f);
            HipsSolver.Result turned = SolveHips(
                solver, m, none, 0f, Facing(170f), m.AnkleHeight, m.AnkleHeight, bobScale: 0f);

            Assert.That(
                Mathf.Abs(turned.YawLag), Is.GreaterThan(20f),
                "The flick has to leave a real lag or this test proves nothing.");

            // Where the caller actually puts the two IK roots: ProceduralRig.ApplyHips rotates the
            // Hips bone by exactly these three angles about the character's own axes, and the joints
            // are children of it. Rebuilt here from the returned angles rather than assumed, because
            // the whole question is what that rotation costs.
            Vector3 facing = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;
            Quaternion lean = Quaternion.AngleAxis(turned.Pitch, right)
                              * Quaternion.AngleAxis(turned.Roll, facing)
                              * Quaternion.AngleAxis(turned.YawLag, Vector3.up);

            // The largest hips height at which both feet stay inside ReachLimit for the whole
            // designed stance, worked out from the rotated joints themselves. This is the number the
            // solver is allowed to spend, and no more: charge the excursion twice — once off the
            // limit and again by keeping the full designed horizontal — and the character crouches
            // for the whole turn.
            float exact = float.PositiveInfinity;
            foreach (bool isLeft in new[] { true, false })
            {
                Vector3 rest = right * (m.StanceWidth * 0.5f * (isLeft ? -1f : 1f))
                               + Vector3.up * -m.HipToJointDrop;
                Vector3 shift = lean * rest - rest;

                for (int i = 0; i <= 40; i++)
                {
                    // The foot sweeps the whole step interval either side while planted.
                    Vector3 foot = Vector3.up * m.AnkleHeight
                                   + facing * Mathf.Lerp(-h, h, i / 40f);
                    Vector3 fromJoint = foot - shift;
                    float horizontal = Vector3.ProjectOnPlane(fromJoint, Vector3.up).magnitude;

                    // joint = hips + rest + shift, so hips = footY + ReachSpan - rest.y - shift.y.
                    exact = Mathf.Min(
                        exact,
                        foot.y + m.ReachSpan(horizontal) + m.HipToJointDrop - shift.y);
                }
            }

            Assert.That(
                turned.Height, Is.LessThanOrEqualTo(exact + 1e-4f),
                "The pelvis stood at " + turned.Height + " where the rotated joints only allow "
                + exact + ".");

            Assert.That(
                turned.Height, Is.GreaterThanOrEqualTo(exact - 1e-3f),
                "The pelvis dropped to " + turned.Height + " where the rotated joints allow "
                + exact + " — " + (exact - turned.Height) + " m of crouch nothing asked for. "
                + "The reserve is charged as a sum of three chords handed to BOTH feet, but a roll "
                + "drops one UpperLeg joint and raises the other and a yaw lag swings one forward "
                + "and one back, so each foot pays for the other's excursion as well as its own. "
                + "design/12 lists only the bob and the landing squat as pelvis-height motion; a "
                + "crouch that appears with the turn key is neither.");
        }

        [Test]
        public void FootPlanner_AStepUpUnderTheBodyRePlantsTheFeetInsteadOfLeavingThemBelowIt()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);

            var planner = new FootPlanner();
            var ground = Vector3.zero;
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, FlatGround());

            // Let the swing in flight land, so both feet are genuinely planted on the lower floor.
            for (int i = 0; i < 60; i++)
            {
                PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, FlatGround());
            }

            Assert.That(
                planner.Left.Position.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f),
                "Precondition: both feet are standing on the floor the character came from.");

            // C_Steps' shortest tread. CharacterController.Move lifts the capsule the whole 0.35 m
            // in one frame and stays grounded throughout, so nothing in the contact handling ever
            // sees it: Step's grace only runs while IsGrounded is false, and Tick re-probes a foot
            // only through BeginStep, which is driven by distance travelled — and stepping up on
            // the spot travels none.
            const float rise = 0.35f;
            Vector3 tread = ground + Vector3.up * rise;

            float trailing = Mathf.Max(
                Mathf.Abs(Vector3.Dot(planner.Left.Position - ground, Vector3.forward)),
                Mathf.Abs(Vector3.Dot(planner.Right.Position - ground, Vector3.forward)));
            float asMeasuredFromThePlane = Mathf.Sqrt(
                (rise - m.AnkleHeight) * (rise - m.AnkleHeight) + trailing * trailing);
            Assert.That(
                asMeasuredFromThePlane, Is.LessThan(m.ReachLimit),
                "And this is why nothing fired: measured from the ground plane under the hip the "
                + "stale foot is only " + asMeasuredFromThePlane + " m away, inside ReachLimit "
                + m.ReachLimit + ". The UpperLeg joint can never be on that plane — HipsHeight.Solve "
                + "floors it a whole rest height higher — so the test has to be made from where the "
                + "joint can actually be, or it is blind to everything below the body.");

            PlannerFrame(planner, m, none, true, tread, Vector3.forward, 0f, PlaneAt(rise));

            Assert.That(
                planner.Left.Position.y, Is.EqualTo(tread.y + m.AnkleHeight).Within(1e-4f),
                "The body is a step above the feet and no amount of standing still will fix it: the "
                + "gait re-plants on distance travelled, and a step up travels none. The reach test "
                + "is the only thing that can notice, and it has to notice downwards.");
            Assert.That(
                planner.Right.Position.y, Is.EqualTo(tread.y + m.AnkleHeight).Within(1e-4f));
            Assert.That(
                Mathf.Abs(Vector3.Dot(planner.Left.Position - planner.Right.Position, Vector3.right)),
                Is.EqualTo(m.StanceWidth).Within(1e-4f),
                "Both feet were stranded at once, which is a discontinuity and not a gait failure: "
                + "they are planted under the body on the rig's own stance rather than swung across.");
            Assert.That(
                planner.Stepped, Is.True,
                "Both world targets moved, so the pose clock has to sample this frame rather than "
                + "hold the old pose to the next 1/12 s boundary.");
        }

        [Test]
        public void FootPlanner_AnOrdinaryCurbUnderTheBodyRePlantsTheFeetInsteadOfDraggingThePelvis()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);

            var planner = new FootPlanner();
            var ground = Vector3.zero;
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, FlatGround());

            for (int i = 0; i < 60; i++)
            {
                PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, FlatGround());
            }

            Assert.That(
                planner.Left.Position.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f),
                "Precondition: both feet are standing on the floor the character came from.");

            // A curb, not C_Steps' shortest tread. 0.15 m is inside every budget the reach test
            // has: the joint the hips solver produces comes down one for one with the stale feet,
            // so the pose stays geometrically legal at any hips height the solver will pick and no
            // reach arm, however long, can see it. What is wrong is not the leg, it is that the
            // feet are not on the surface the body is standing on.
            const float rise = 0.15f;
            Vector3 tread = ground + Vector3.up * rise;

            float onTheFlat = HipsWorldY(
                m, none, ground.y, ground.y + m.AnkleHeight, ground.y + m.AnkleHeight);
            float dragged = HipsWorldY(
                m, none, tread.y, planner.Left.Position.y, planner.Right.Position.y);
            Assert.That(
                dragged, Is.EqualTo(onTheFlat).Within(1e-4f),
                "And this is the damage: HipsHeight.Solve hangs the pelvis off the feet, so with "
                + "both of them left " + rise + " m below the body the pelvis does not rise with "
                + "the capsule at all — the mesh simply detaches by the whole tread. The gait "
                + "re-plants on distance travelled, so standing still after the step up leaves it "
                + "there forever.");

            // One frame of drift must NOT replant. Judged instantaneously this fired on every
            // frame of a rubble traversal — the capsule rides edges and the ground plane
            // flickers between levels — and the per-frame Resets glued the feet to a gliding
            // body for the whole obstacle. An edge flicker passes; a real level change HOLDS
            // its drift and is answered a sixth of a second later.
            PlannerFrame(planner, m, none, true, tread, Vector3.forward, 0f, PlaneAt(rise));
            Assert.That(
                planner.Left.Position.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f),
                "One frame above the feet's plane is an edge flicker, not a discontinuity — "
                + "replanting here is the per-frame Reset storm the debounce exists to stop.");

            bool sawReplantFrame = false;
            for (int i = 0; i < 12; i++)
            {
                PlannerFrame(planner, m, none, true, tread, Vector3.forward, 0f, PlaneAt(rise));
                sawReplantFrame |= planner.Stepped;
            }

            Assert.That(
                planner.Left.Position.y, Is.EqualTo(tread.y + m.AnkleHeight).Within(1e-4f),
                "The drift held for a fifth of a second, so it is a real discontinuity: neither "
                + "foot is on the surface the body is standing on. Distinguishing that from one "
                + "foot legitimately down a hole is what the nearer-of-the-two plant drift is "
                + "for: a real dip leaves the other foot level with the body.");
            Assert.That(
                planner.Right.Position.y, Is.EqualTo(tread.y + m.AnkleHeight).Within(1e-4f));
            Assert.That(
                sawReplantFrame, Is.True,
                "Both world targets moved on the replant frame, so the pose clock had to be told "
                + "to sample it.");
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(120)]
        public void FootPlanner_ClimbingASteepRampDoesNotReTriggerStepsOffTheGait(int renderFps)
        {
            RigMetrics m = Zombie();
            float interval = StridePhase.StepInterval(m.Scaled(.7f));
            float limit = SlopeBudget.MaxDegrees(m, m.Scaled(.7f), 55f);
            float dt = 1f / renderFps;
            foreach (float degrees in new[] { 20f, -20f, 40f, -40f, limit, -limit })
            {
                var planner = new FootPlanner {
                    PlantBias = Mathf.Clamp(.12f / m.Scaled(.7f), .1f, .9f),
                    CrossMargin = m.Scaled(.7f) * .15f
                };
                planner.Reset(Vector3.zero, Vector3.forward, Vector3.up, interval, m);
                var ramp = Slope(degrees, 0f);
                float gradient = -Mathf.Tan(degrees * Mathf.Deg2Rad);
                Vector3 ground = Vector3.zero;
                int starts = 0, landings = 0, stanceFrames = 0;
                for (int i = 0; i < renderFps * 5; i++)
                {
                    var previous = new[] { planner.Left, planner.Right };
                    int oldIndex = planner.StepIndex;
                    float displacement = m.Scaled(.7f) * 1.1f * dt;
                    ground.z += displacement;
                    ground.y = ground.z * gradient;
                    SlopePlannerFrame(planner, m, Wrongness.Evaluate(0f), ground, Vector3.forward, displacement, ramp, dt);
                    Assert.That(planner.StepIndex, Is.GreaterThanOrEqualTo(oldIndex), "A Reset must not hide phantom steps.");
                    var current = new[] { planner.Left, planner.Right };
                    for (int side = 0; side < 2; side++)
                    {
                        if (previous[side].Swinging && current[side].Swinging)
                        {
                            Assert.That(current[side].SwingProgress, Is.GreaterThanOrEqualTo(previous[side].SwingProgress));
                            Assert.That(current[side].SwingTo, Is.EqualTo(previous[side].SwingTo), "An in-flight target must not be re-probed.");
                        }
                        if (!previous[side].Swinging && current[side].Swinging)
                        {
                            starts++;
                            Vector3 anchor = ground + Vector3.right * (side == 0 ? -m.StanceWidth * .5f : m.StanceWidth * .5f);
                            float lead = displacement / dt * current[side].SwingDuration;
                            float maxAhead = lead + m.Scaled(.7f) * planner.PlantBias + m.AnkleHeight;
                            Assert.That(Vector3.ProjectOnPlane(current[side].SwingTo - anchor, Vector3.up).magnitude,
                                Is.LessThanOrEqualTo(maxAhead + 1e-4f), "A runaway target must not enlarge its own reach allowance.");
                            if (current[side].SwingToNormal == Vector3.up)
                                Assert.That(Vector3.Distance(current[side].SwingTo, anchor + Vector3.forward * lead + Vector3.up * m.AnkleHeight),
                                    Is.LessThan(1e-4f), "An unaccepted slope target must use the short fallback.");
                        }
                        if (previous[side].Swinging && !current[side].Swinging) landings++;
                        // Apart from initial surface acquisition, a planted target is world-fixed.
                        if (i > 0 && !previous[side].Swinging && !current[side].Swinging)
                            Assert.That(current[side].Position, Is.EqualTo(previous[side].Position));
                    }
                    if (!planner.Left.Swinging && !planner.Right.Swinging) stanceFrames++;
                }
                int gaitSteps = Mathf.CeilToInt(ground.z / interval);
                Assert.That(planner.StepIndex, Is.InRange(2, gaitSteps + 1));
                Assert.That(starts, Is.EqualTo(planner.StepIndex));
                Assert.That(landings, Is.GreaterThan(1));
                Assert.That(stanceFrames, Is.GreaterThan(0));
            }
        }

        [TestCase(50f)]
        [TestCase(-50f)]
        public void FootPlanner_OverBudgetSlopeShortensTheStepInsteadOfAcceptingItsNormal(float degrees)
        {
            RigMetrics m = Zombie();
            float limit = SlopeBudget.MaxDegrees(m, m.Scaled(.7f), 55f);
            Assert.That(limit, Is.LessThan(Mathf.Abs(degrees)));
            var planner = new FootPlanner();
            float interval = StridePhase.StepInterval(m.Scaled(.7f));
            planner.Reset(Vector3.zero, Vector3.forward, Vector3.up, interval, m);
            // The capsule remains on its accessible ground; only the proposed footfall hits the
            // rejected face. Forcing the whole body through an unwalkable infinite ramp is not a
            // supported locomotion contract.
            var ramp = Slope(degrees, 0f);
            float displacement = m.Scaled(.7f) * 1.1f * FrameSeconds;
            Vector3 ground = Vector3.zero;
            for (int frame = 0; frame < 90 && !planner.Left.Swinging; frame++)
            {
                ground.z += displacement;
                SlopePlannerFrame(planner, m, Wrongness.Evaluate(0f), ground, Vector3.forward, displacement, ramp);
            }
            Assert.That(planner.Left.Swinging, Is.True);
            Assert.That(planner.Left.SwingToNormal, Is.EqualTo(Vector3.up));
            float lead = displacement / FrameSeconds * planner.Left.SwingDuration;
            Vector3 expected = ground + new Vector3(-m.StanceWidth * .5f, m.AnkleHeight, lead);
            Assert.That(Vector3.Distance(planner.Left.SwingTo, expected), Is.LessThan(1e-4f),
                "The rejected step must spend its plant-ahead distance and keep its own hip anchor.");
        }

        [Test]
        public void FootPlanner_NeverCommitsToAStepDownThePelvisCannotFollow()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 facing = Vector3.forward;

            // Just inside the budget, just outside it, and far outside. The middle one is the whole
            // finding: (ReachLimit - span) + Scaled(0.4) = 0.2456 on this rig, so a 0.24 m drop used
            // to be committed to.
            foreach (float depth in new[] { 0.15f, 0.24f, 0.35f })
            {
                FootTarget.GroundProbe ledge = StepDownAt(0f, depth);

                var planner = new FootPlanner();
                var solver = new HipsSolver();
                var ground = new Vector3(0f, 0f, -1.4f);
                planner.Reset(ground, facing, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);

                float perFrame = m.Scaled(0.7f) * 1.1f * FrameSeconds;
                float worst = float.NegativeInfinity;

                // Walk up to the lip and no further: the body stays on the upper floor, which is
                // where a CharacterController still is on the frame its swing foot is being
                // committed to the drop.
                while (ground.z + perFrame < -0.02f)
                {
                    ground += facing * perFrame;
                    PlannerFrame(planner, m, none, true, ground, facing, perFrame, ledge);

                    HipsSolver.Result r = SolveHips(
                        solver, m, none, planner.GaitPhase, facing,
                        planner.Left.Position - ground, planner.Right.Position - ground,
                        bobScale: 0f);

                    // Judged foot by foot, and only the foot that has actually gone over the
                    // edge. On the flat a trailing foot may sit up to the crossing gate's
                    // allowance outside the reach budget while the pelvis ceiling holds at the
                    // design — HipsSolver.HorizontalFromJoint ignores the measured horizontal
                    // there on purpose (following it was a ~0.13 m pelvis dive at every footfall),
                    // and ReachEnvelope.Clamp slides the foot its last centimetre instead: the
                    // shuffle. That slide is not what this test polices. What it polices is the
                    // COMMIT: a foot the planner sent below the body's plane is a promise the
                    // pelvis must keep — the solver follows true horizontals again the moment a
                    // foot is deeper than a quarter ankle — so for that foot the old zero
                    // tolerance stands.
                    foreach (bool isLeft in new[] { true, false })
                    {
                        Vector3 foot = isLeft ? planner.Left.Position : planner.Right.Position;
                        if (foot.y - ground.y >= -m.AnkleHeight * 0.25f)
                        {
                            continue;
                        }

                        worst = Mathf.Max(
                            worst,
                            Vector3.Distance(
                                UpperLegJointAt(m, ground, facing, ground.y + r.Height, isLeft),
                                foot)
                            - m.ReachLimit);
                    }
                }

                Assert.That(
                    worst, Is.LessThanOrEqualTo(1e-4f),
                    "A " + depth + " m drop left the committed foot " + worst + " m outside "
                    + "ReachLimit " + m.ReachLimit + ". The leg's headroom at the plant offset, "
                    + "ReachLimit - span, is not spare capacity on top of the pelvis descent: span "
                    + "IS the most the chain can span at that offset and the flat pose already "
                    + "stands on all of it, so the only thing that pays for a step down is the "
                    + "pelvis following the foot. FootTarget.Resolve never retries on 'too far to "
                    + "reach' — it shortens the horizontal, never the vertical — so whatever budget "
                    + "it is handed is stepped onto, and TwoBoneIk straightens the difference away "
                    + "in silence.");
            }
        }

        [Test]
        public void ReachEnvelope_PullsAnOutOfRangeTargetOntoTheLimitAndLeavesTheRestAlone()
        {
            RigMetrics m = Zombie();
            var joint = new Vector3(0.4f, 0.4736f, -0.9f);

            Vector3 inside = joint + new Vector3(0.1f, -0.3f, 0.05f);
            Assert.That(
                ReachEnvelope.Clamp(joint, inside, m.ReachLimit),
                Is.EqualTo(inside).Using(Vector3EqualityComparer.Instance),
                "A reachable target must come back untouched, bit for bit: this runs on every leg "
                + "every frame and the ordinary gait is entirely inside the envelope.");

            Vector3 direction = new Vector3(0.3f, -0.9f, 0.2f).normalized;
            Vector3 outside = joint + direction * (m.ReachLimit + 0.2f);
            Vector3 clamped = ReachEnvelope.Clamp(joint, outside, m.ReachLimit);

            Assert.That(
                Vector3.Distance(joint, clamped), Is.EqualTo(m.ReachLimit).Within(1e-5f),
                "An out-of-range target lands exactly on the limit — not on LegChain, which is the "
                + "singularity ReachLimit keeps its 2% standoff from.");
            Assert.That(
                Vector3.Angle(clamped - joint, outside - joint), Is.LessThan(1e-2f),
                "And along the same line, so the foot misses in the one direction the leg cannot "
                + "follow rather than swinging sideways.");

            Assert.That(
                ReachEnvelope.Clamp(joint, joint, m.ReachLimit),
                Is.EqualTo(joint).Using(Vector3EqualityComparer.Instance),
                "A target on the joint itself is a zero-length direction and must not divide by it. "
                + "TwoBoneIk owns the near end — it folds at |Thigh - Shin| = 0.1851 on this rig — "
                + "and pushing a too-close target outward here would move the foot away from where "
                + "the planner asked for it.");
        }

        [Test]
        public void FootPlanner_AGiveUpPlantAtALipStaysUnderItsOwnHip()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 facing = Vector3.forward;
            Vector3 right = Vector3.Cross(Vector3.up, facing).normalized;

            // A_GapLane's lip: floor up to z = 0, void past it. The counter is what makes the
            // assertions below about the give-up exit specifically, rather than about whatever
            // FootTarget.Resolve happened to return — three attempts and no hit is the exit.
            FootTarget.GroundProbe lip = GroundEndingAt(0f);
            int calls = 0;
            int hits = 0;
            FootTarget.GroundProbe counted =
                (Vector3 from, float maxDistance, out Vector3 point, out Vector3 normal) =>
                {
                    calls++;
                    bool found = lip(from, maxDistance, out point, out normal);
                    if (found)
                    {
                        hits++;
                    }

                    return found;
                };

            var planner = new FootPlanner();
            float interval = StridePhase.StepInterval(m.Scaled(0.7f));
            float perFrame = m.Scaled(0.7f) * 1.1f * FrameSeconds;
            int frames = FramesToFirstFootfall(m);

            // Placed so the body is 0.05 m short of the lip on the frame the footfall falls due.
            // That is inside the window where even the third and most pulled-back attempt — 0.5625
            // of a step interval, 0.1022 m ahead — is still over the void, so the step is certain
            // to run out of attempts rather than merely to shorten.
            var ground = new Vector3(0f, 0f, -0.05f - frames * perFrame);
            planner.Reset(ground, facing, Vector3.up, interval, m);

            for (int i = 0; i < frames; i++)
            {
                ground += facing * perFrame;
                calls = 0;
                hits = 0;
                PlannerFrame(planner, m, none, true, ground, facing, perFrame, counted);
            }

            Assert.That(
                planner.StepIndex, Is.EqualTo(1),
                "Precondition: one ordinary footfall, on the distance trigger — not an off-gait "
                + "re-plant, which would be a different code path with different arithmetic.");
            Assert.That(
                calls, Is.EqualTo(3),
                "Precondition: the give-up exit, i.e. all three attempts spent. One frame over a "
                + "pit costs three probes and no more.");
            Assert.That(hits, Is.Zero, "Precondition: every attempt was over the void.");
            Assert.That(
                planner.Left.Swinging, Is.True,
                "Precondition: the left foot is the one due out of a reset, so it is the one that "
                + "gave up.");

            Assert.That(
                Vector3.Dot(planner.Left.SwingTo - ground, right),
                Is.EqualTo(-m.StanceWidth * 0.5f).Within(1e-4f),
                "The give-up plant has to land under its own hip. Dropped onto the body's centre "
                + "line instead — which is what happens when the lateral half of the desired spot "
                + "is not passed through — the stance is half a StanceWidth narrower on the frame "
                + "it fires, and after two consecutive misses both ankles occupy the identical "
                + "world point: stance width zero, feet interpenetrating, and each of them exactly "
                + "ReachSpan(StanceWidth/2) below and StanceWidth/2 across from its own UpperLeg "
                + "joint, i.e. " + m.ReachLimit + " away — ReachLimit to the digit, both knees "
                + "locked bar-straight. This is the state at every ledge lip, every gap lip and, "
                + "while the probe starts below the tread, the base of every step.");

            Assert.That(
                Vector3.Dot(planner.Left.SwingTo - planner.Right.Position, right),
                Is.EqualTo(-m.StanceWidth).Within(1e-4f),
                "And it keeps the whole stance against the other foot, which is still planted where "
                + "the gait put it.");

            Assert.That(
                Vector3.Dot(planner.Left.SwingTo - ground, facing), Is.EqualTo(0f).Within(1e-4f),
                "Fore-aft it does collapse onto the body, and that is the designed answer: spec 12, "
                + "'не нашли — нога под таз. Персонаж семенит у края вместо шага в пустоту'. The "
                + "stride is what has to be given up at a lip, never the stance.");
            Assert.That(
                planner.Left.SwingTo.y, Is.EqualTo(ground.y + m.AnkleHeight).Within(1e-4f),
                "Still an ankle and not a sole, exactly as the success path returns.");
        }

        [Test]
        public void FootPlanner_ProbesFromAboveTheBenchRisersInsteadOfFromInsideThem()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            Vector3 facing = Vector3.forward;

            // C_Steps verbatim. These are world lengths off the bench, not rig lengths, and that is
            // the difficulty: probeHeight is a factor of LegLength and still has to come out above
            // them on a character whose whole leg is 0.5191 m.
            foreach (float rise in new[] { 0.35f, 0.50f, 0.70f })
            {
                Assert.That(
                    m.Scaled(0.5f), Is.LessThan(rise),
                    "Precondition, and the finding: spec 12's probeHeight = 0.5 x LegLength is "
                    + m.Scaled(0.5f) + " m, below the top of this riser. FootTarget.Resolve starts "
                    + "its ray at desired + up * probeHeight and desired sits on the plane the BODY "
                    + "is standing on, so every attempt starts inside the riser's box.");

                var planner = new FootPlanner();
                float interval = StridePhase.StepInterval(m.Scaled(0.7f));
                float perFrame = m.Scaled(0.7f) * 1.1f * FrameSeconds;
                int frames = FramesToFirstFootfall(m);

                // Same placement as the lip test: the body is 0.05 m short of the riser on the
                // frame the footfall falls due, so all three attempts — 0.1817 m down to 0.1022 m
                // ahead — stand on the riser's footprint and none of them can reach past it.
                var ground = new Vector3(0f, 0f, -0.05f - frames * perFrame);
                planner.Reset(ground, facing, Vector3.up, interval, m);

                for (int i = 0; i < frames; i++)
                {
                    ground += facing * perFrame;
                    PlannerFrame(planner, m, none, true, ground, facing, perFrame, SolidStepAt(0f, rise));
                }

                Assert.That(
                    planner.StepIndex, Is.EqualTo(1),
                    "Precondition: one ordinary footfall, on the distance trigger.");
                Assert.That(planner.Left.Swinging, Is.True, "Precondition: the left foot is due.");
                Assert.That(
                    Vector3.Dot(planner.Left.SwingTo - ground, facing), Is.GreaterThan(0f),
                    "Precondition: the plant is ahead of the body, i.e. on the riser's footprint.");

                Assert.That(
                    planner.Left.SwingTo.y, Is.EqualTo(rise + m.AnkleHeight).Within(1e-4f),
                    "The foot has to land on the " + rise + " m tread. Probed from " + m.Scaled(0.5f)
                    + " m the ray starts inside the riser, Physics.Raycast reports no collider it "
                    + "starts inside, and the ray carries on through and comes back with the floor "
                    + "the riser stands on — so the foot is planted at ankle height inside the step "
                    + "and the character never climbs anything on C_Steps. Pulling back does not "
                    + "help: it shortens the horizontal, so every attempt stays in the footprint "
                    + "whenever the body is within 0.1022 m of the riser.");
            }
        }

        /// <summary>
        /// One arm of the Task 15 bench, built by hand: an <c>UpperArm</c> hanging straight down
        /// from a chest, with a <c>LowerArm</c> under it so <c>SpringChain.Bind</c> has a child to
        /// measure the bone direction off. World and local frames are deliberately the same here,
        /// so the numbers in the assertions are readable.
        /// </summary>
        private static Transform HangingArm(out Transform root)
        {
            root = new GameObject("Chest").transform;
            root.position = new Vector3(0f, 1.4f, 0f);

            Transform upper = new GameObject("LeftUpperArm").transform;
            upper.SetParent(root, false);
            upper.localPosition = Vector3.zero;
            upper.localRotation = Quaternion.identity;

            Transform lower = new GameObject("LeftLowerArm").transform;
            lower.SetParent(upper, false);
            lower.localPosition = new Vector3(0f, -0.25f, 0f);

            return upper;
        }

        /// <summary>Task 15's arm spring verbatim, minus the lever the recipe's table did not have
        /// a column for.</summary>
        private static SpringChain.BoneSpring[] ArmSpring(Transform bone, Vector3 lever)
        {
            return new[]
            {
                new SpringChain.BoneSpring
                {
                    Bone = bone,
                    Stiffness = 90f,
                    Damping = 14f,
                    DegreesPerAcceleration = 1.6f,
                    MaxDegrees = 45f,
                    SwingAxis = Vector3.right,
                    SwingLever = lever,
                },
            };
        }

        /// <summary>Half a second of <see cref="SpringChain.Tick"/> at 60 fps under one constant
        /// acceleration, then how far the bone ended up off its bind rotation.</summary>
        private static float SwingDegrees(
            SpringChain chain, SpringChain.BoneSpring[] springs, Transform bone, Vector3 acceleration)
        {
            Quaternion bind = bone.localRotation;
            for (int i = 0; i < 30; i++)
            {
                chain.Tick(FrameSeconds, springs, acceleration, 1f, true);
            }

            return Quaternion.Angle(bind, bone.localRotation);
        }

        [Test]
        public void SpringChain_TheTakeOffSwingsTheArmEvenThoughNobodyTypedALever()
        {
            Transform root;
            Transform arm = HangingArm(out root);

            try
            {
                // The recipe's row, exactly as Task 15 had it: Stiffness / Damping / Deg-per-accel /
                // MaxDeg / Axis and no lever at all, so SwingLever arrives as the default zero.
                SpringChain.BoneSpring[] springs = ArmSpring(arm, Vector3.zero);

                var chain = new SpringChain();
                chain.Bind(springs);

                // The drive is dot(a, cross(axisWorld, leverWorld)). Measured off the children the
                // lever comes back as (0,-1,0) — straight down the hanging bone — and with an axis
                // of (1,0,0) that cross is (0,0,-1), whose dot with a purely vertical acceleration
                // is exactly zero. Not small: zero.
                float takeOff = SwingDegrees(chain, springs, arm, Vector3.up * 10f);

                Assert.That(
                    takeOff, Is.GreaterThan(5f),
                    "design/12 hangs the whole procedural decision on this one behaviour — "
                    + "\"таз ускоряется вверх -> маятник рук отстаёт -> руки падают сами, ноль строк "
                    + "кода\" — and Task 15's bench checklist says to look for it. A lever left "
                    + "along an upright or hanging bone annihilates the vertical component of the "
                    + "acceleration exactly, so the arms neither fall at take-off nor overshoot on "
                    + "landing, and nothing about the spring looks broken: it integrates, clamps "
                    + "and writes a rotation every frame.");

                // And the walk is not paid for to buy the jump: the derived lever is tilted 45
                // degrees off the bone precisely so a horizontal shove still drives it, with the
                // same gain.
                var walkChain = new SpringChain();
                SpringChain.BoneSpring[] walkSprings = ArmSpring(arm, Vector3.zero);
                arm.localRotation = Quaternion.identity;
                walkChain.Bind(walkSprings);
                float walk = SwingDegrees(walkChain, walkSprings, arm, Vector3.forward * 10f);

                Assert.That(
                    walk, Is.EqualTo(takeOff).Within(0.5f),
                    "45 degrees is the one tilt that does not silently prefer the jump over the "
                    + "walk's arm swing or the other way round: sin and cos are equal exactly "
                    + "there, so a vertical shove and an equal horizontal one drive the spring the "
                    + "same amount.");
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void SpringChain_ALeverAlongTheBoneIsReportedRatherThanQuietlyAccepted()
        {
            Transform root;
            Transform arm = HangingArm(out root);

            try
            {
                // A declared lever, and the one the doc warns about: straight down the hanging bone.
                // It is respected — a typed vector is not quietly repaired — but it cannot be
                // silent, because what it produces is a spring that runs and answers nothing.
                SpringChain.BoneSpring[] springs = ArmSpring(arm, Vector3.down);

                LogAssert.Expect(LogType.Error, new Regex("dead to the vertical"));

                var chain = new SpringChain();
                chain.Bind(springs);

                float takeOff = SwingDegrees(chain, springs, arm, Vector3.up * 10f);

                Assert.That(
                    takeOff, Is.LessThan(1e-3f),
                    "Precondition, and the reason the error above has to exist: this really is a "
                    + "dead spring, not a weak one.");
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void HipsSolver_ALandingSquatSurvivesThePoseCellItLandedIn()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);

            // DebugMover clamps the fall at terminal = StrideLength * -13 = -4.7238 m/s on this rig,
            // and both bench landings — the 1.087 m jump and Ledge_1.3m — arrive at exactly that,
            // so this is the deepest landing the bench can show.
            float terminal = m.Scaled(0.7f) * 13f;
            float deepest = terminal * m.Scaled(0.02f);

            Assert.That(deepest, Is.EqualTo(0.049042f).Within(1e-5f));
            Assert.That(
                deepest, Is.LessThan(m.Scaled(0.3f) / 0.25f / 12f),
                "Precondition, and the whole defect: one pose cell of the old recovery rate — "
                + "Scaled(0.3)/squatRecoveryTime = 0.6229 m/s, i.e. 0.0519 m per cell at 12 fps — "
                + "was larger than the deepest squat this mover can produce.");

            var solver = new HipsSolver();
            float standing = SolveHips(
                solver, m, none, 0f, Vector3.forward, m.AnkleHeight, m.AnkleHeight).Height;

            // The touchdown. ProceduralRig only invokes Solve on PoseClock ticks, so the elapsed
            // time handed over with the impulse is a whole cell — the impulse's own age is zero.
            float landed = SolveHips(
                solver, m, none, 0f, Vector3.forward, m.AnkleHeight, m.AnkleHeight,
                landingImpact: terminal).Height;

            Assert.That(
                standing - landed, Is.EqualTo(deepest).Within(1e-4f),
                "The impulse was added and then decayed by the time that elapsed BEFORE it existed, "
                + "up to a full 1/12 s cell of it. The rendered depth was therefore a function of "
                + "where inside the cell the touchdown happened to fall — anywhere from the full "
                + "amplitude to exactly zero — and at this rig's numbers a full cell erased more "
                + "than the deepest landing there is.");

            // And it comes back over squatRecoveryTime, which now means what its name says at every
            // depth rather than at the one depth Scaled(0.3f) happened to name.
            float afterOneTimeConstant = SolveHips(
                solver, m, none, 0f, Vector3.forward, m.AnkleHeight, m.AnkleHeight,
                secondsSinceLastSolve: 0.25f).Height;

            Assert.That(
                standing - afterOneTimeConstant,
                Is.EqualTo(deepest / Mathf.Exp(1f)).Within(1e-4f),
                "squatRecoveryTime is a time constant. As a constant RATE against Scaled(0.3) it "
                + "was a promise about a 0.1557 m squat, a depth nothing in this system can reach, "
                + "so every real landing recovered in 0.079 s instead.");
        }

        /// <summary>
        /// The pelvis position <c>ProceduralRig</c> writes, composed the way <c>ApplyHips</c>
        /// composes it: the solve measures the feet from the plane the plant was made against and
        /// returns a height above it, and the pelvis then goes on that plane plus however far the
        /// capsule has since left it. The two terms are the same number on every frame except the
        /// ones inside the contact grace — see <see cref="FootPlanner.PlantGround"/>.
        /// </summary>
        private static float PelvisWorldY(
            RigMetrics m, WrongnessProfile wrongness, FootPlanner planner, Vector3 liveGround)
        {
            Vector3 plant = planner.PlantGround;
            HipsSolver.Result r = SolveHips(
                new HipsSolver(), m, wrongness, 0f, Vector3.forward,
                planner.Left.Position - plant, planner.Right.Position - plant);
            return plant.y + r.Height + (liveGround.y - plant.y);
        }

        [Test]
        public void FootPlanner_APlantHeldThroughADropoutStillLetsThePelvisFollowTheBody()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            FootTarget.GroundProbe floor = FlatGround();

            var planner = new FootPlanner();
            var ground = Vector3.zero;
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, floor);

            // Let the swing in flight land, so what is held through the dropout is a plain planted
            // stance rather than an arc sample.
            for (int i = 0; i < 60; i++)
            {
                PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, floor);
            }

            float lipY = ground.y;
            float pelvisOnTheLip = PelvisWorldY(m, none, planner, ground);

            // Walking off a lip: DebugMover's gravity is -14, so free fall from rest covers the
            // contact grace — Scaled(0.12) = 0.0623 m — in about six 60 fps frames. Five of them
            // stay inside it, which is exactly the window the grace exists to hold the plant through
            // and exactly the window the pelvis used to spend welded to the lip.
            var fallen = new float[5];
            for (int i = 0; i < fallen.Length; i++)
            {
                float t = (i + 1) * FrameSeconds;
                ground = new Vector3(ground.x, lipY - 0.5f * 14f * t * t, ground.z);
                PlannerFrame(planner, m, none, false, ground, Vector3.forward, 0f, floor);

                Assert.That(
                    planner.Hanging, Is.False,
                    "Precondition: still inside the contact grace, so the feet keep their world "
                    + "plant. Frame " + i + " has the body " + (lipY - ground.y) + " m down against "
                    + "a grace of " + m.Scaled(0.12f) + " m.");

                fallen[i] = PelvisWorldY(m, none, planner, ground);

                Assert.That(
                    fallen[i] - pelvisOnTheLip, Is.EqualTo(ground.y - lipY).Within(1e-4f),
                    "The pelvis is bolted to the capsule, not to the feet. Measure the feet from the "
                    + "live plane while they hold the lip and the two ground terms cancel exactly — "
                    + "hipsWorldY = footY + rest, constant in world, no dependence at all on where "
                    + "the body has got to. That is the pre-fix airborne bug verbatim, and every "
                    + "ledge on E_Heights, every lip of A_GapLane and every stair tread walks into "
                    + "it on the way down.");
            }

            // And the frame the plant is finally given up is not a step. Hang puts the feet back in
            // the rest stance under the body and the plane goes back to the capsule's own in the
            // same call, so the pelvis carries straight on down instead of dropping the whole grace
            // at once — up to 0.0623 m, 12% of LegLength, in one frame.
            float lastGraceY = ground.y;
            float lastGracePelvis = fallen[fallen.Length - 1];

            float tAfter = (fallen.Length + 1) * FrameSeconds;
            ground = new Vector3(ground.x, lipY - 0.5f * 14f * tAfter * tAfter, ground.z);
            PlannerFrame(planner, m, none, false, ground, Vector3.forward, 0f, floor);

            Assert.That(
                planner.Hanging, Is.True,
                "Precondition: the drift has passed the grace, so this is the frame the plant is "
                + "given up.");

            float hungPelvis = PelvisWorldY(m, none, planner, ground);

            Assert.That(
                hungPelvis - lastGracePelvis, Is.EqualTo(ground.y - lastGraceY).Within(2e-3f),
                "The give-up frame has to be one more frame of falling and nothing else. Held on "
                + "the lip through the grace and then released, it is instead the whole banked "
                + "drift arriving in a single frame.");
        }

        [Test]
        public void FootPlanner_TheFrameContactReturnsInsideTheGraceIsNotAPelvisStep()
        {
            RigMetrics m = Zombie();
            WrongnessProfile none = Wrongness.Evaluate(0f);
            FootTarget.GroundProbe floor = FlatGround();

            var planner = new FootPlanner();
            var ground = Vector3.zero;
            planner.Reset(ground, Vector3.forward, Vector3.up, StridePhase.StepInterval(m.Scaled(0.7f)), m);
            ground = WalkPlanner(planner, m, none, ground, Vector3.forward, 80, floor);

            // Let the swing in flight land, so what is held through the dropout is a plain planted
            // stance rather than an arc sample.
            for (int i = 0; i < 60; i++)
            {
                PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, floor);
            }

            float lipY = ground.y;
            float grace = m.Scaled(0.12f);

            // The grace has two exits and this is the other one: contact comes BACK rather than
            // staying away long enough to hang the feet. It is the case contactGrace's own doc names
            // as its reason to exist — a slope crest, where the capsule goes ballistic over the top
            // and re-contacts a few centimetres lower — and any step down shorter than the grace.
            // Anything taller drifts past it and hangs instead, which is why the bench lanes (
            // C_Steps 0.35 m, E_Heights 0.6/1.0/1.3 m) cannot show this one.
            float drop = grace * 0.65f;
            FootTarget.GroundProbe lower = PlaneAt(lipY - drop);

            float pelvisBefore = 0f;
            float groundBefore = 0f;
            for (int i = 0; i < 3; i++)
            {
                float t = (i + 1) * FrameSeconds;
                ground = new Vector3(ground.x, lipY - 0.5f * 14f * t * t, ground.z);
                PlannerFrame(planner, m, none, false, ground, Vector3.forward, 0f, lower);

                Assert.That(
                    planner.Hanging, Is.False,
                    "Precondition: the whole dropout stays inside the grace, so the feet keep their "
                    + "world plant and this never reaches the hang exit.");

                groundBefore = ground.y;
                pelvisBefore = PelvisWorldY(m, none, planner, ground);
            }

            // Contact returns: the controller puts the capsule down on the lower surface.
            ground = new Vector3(ground.x, lipY - drop, ground.z);
            PlannerFrame(planner, m, none, true, ground, Vector3.forward, 0f, lower);

            Assert.That(
                planner.Hanging, Is.False,
                "Precondition: the grace closed by regaining contact, not by giving the plant up.");
            Assert.That(
                lipY - ground.y, Is.LessThan(grace),
                "Precondition: the whole drop is inside the grace, so neither Step's airborne test "
                + "nor Tick's stalePlant — which is the identical comparison — can fire.");

            float pelvisAfter = PelvisWorldY(m, none, planner, ground);

            Assert.That(
                pelvisAfter - pelvisBefore, Is.EqualTo(ground.y - groundBefore).Within(1e-4f),
                "The frame contact returns has to be one more frame of the body moving and nothing "
                + "else. Snap the plant plane to the live one while the feet are still up on the "
                + "lip and bodyOffPlant goes from -d to exactly 0 with nothing having moved the "
                + "feet: landed is false so Land never re-probes, and stalePlant is the same "
                + "comparison the grace has just guaranteed was never crossed, so the out-of-turn "
                + "re-plant cannot fire either. The pelvis then takes the whole banked drift in one "
                + "frame — up to Scaled(0.12) = 0.0623 m, 12% of LegLength — which is the pre-fix "
                + "airborne bug relocated from the hang edge to the re-ground edge.");
        }

        /// <summary>
        /// One take-off through a spring built by hand, returning the swing as a <em>signed</em>
        /// angle. <c>SpringChain</c> writes <c>base * AngleAxis(angle, axis)</c> and every axis here
        /// is ±X off an identity bind, so the result is a pure rotation about X and the sign — which
        /// is the whole question — reads straight off the quaternion. <see cref="SwingDegrees"/>
        /// cannot answer it: <c>Quaternion.Angle</c> is a magnitude.
        /// </summary>
        private static float SignedSwingDegrees(
            Transform bone, Vector3 lever, Vector3 axis, Vector3 acceleration)
        {
            bone.localRotation = Quaternion.identity;

            SpringChain.BoneSpring[] springs = ArmSpring(bone, lever);
            springs[0].SwingAxis = axis;

            var chain = new SpringChain();
            chain.Bind(springs);
            for (int i = 0; i < 30; i++)
            {
                chain.Tick(FrameSeconds, springs, acceleration, 1f, true);
            }

            Quaternion local = bone.localRotation;
            float degrees = 2f * Mathf.Atan2(local.x, local.w) * Mathf.Rad2Deg;
            return Mathf.Repeat(degrees + 180f, 360f) - 180f;
        }

        [Test]
        public void SpringChain_FlippingTheAxisOfATypedLeverChangesNothingAtAll()
        {
            Transform root;
            Transform arm = HangingArm(out root);

            try
            {
                // Task 15's typed lever, in this arm's frame: the bone direction and the tilt
                // +axis x bone, both at cos 45. The recipe writes it (0, 0.707, 0.707) for a bone
                // whose local +Y runs along the segment; this one hangs down -Y, so it is the same
                // vector mirrored.
                Vector3 alongBone = Vector3.down;
                Vector3 tilt = Vector3.Cross(Vector3.right, alongBone);
                Vector3 typed = (alongBone + tilt).normalized;

                Vector3 takeOff = Vector3.up * 10f;
                Vector3 walk = Vector3.forward * 10f;

                float straight = SignedSwingDegrees(arm, typed, Vector3.right, takeOff);
                float axisFlipped = SignedSwingDegrees(arm, typed, Vector3.left, takeOff);

                Assert.That(
                    Mathf.Abs(straight), Is.GreaterThan(5f),
                    "Precondition: the typed lever drives this spring, so there is a sign to argue "
                    + "about in the first place.");

                Assert.That(
                    axisFlipped, Is.EqualTo(straight).Within(1e-4f),
                    "Flipping SwingAxis on a DECLARED lever is a bit-exact no-op, and the recipe "
                    + "and SpringChain.DeriveLever's own log both name it as the sign remedy. "
                    + "drive = dot(a, cross(axisWorld, leverWorld)) negates with the axis and the "
                    + "write is AngleAxis(angle, axis), so AngleAxis(-angle, -axis) == "
                    + "AngleAxis(angle, axis): identical pose. CheckVerticalResponse passes either "
                    + "way — the gain is 0.707 both signs — so the console says nothing and the "
                    + "tester concludes the spring is dead.");

                // What does flip it: the tilt half of the lever, which is exactly what DeriveLever
                // rebuilds when the axis is flipped and the lever is NOT declared.
                Vector3 tiltFlipped = (alongBone - tilt).normalized;
                float flipped = SignedSwingDegrees(arm, tiltFlipped, Vector3.right, takeOff);

                Assert.That(
                    flipped, Is.EqualTo(-straight).Within(1e-4f),
                    "Negating the lever's tilt component is the flip that works: same magnitude, "
                    + "opposite side. This is the remedy the bench needs, and it is the one neither "
                    + "the plan nor the runtime log states.");

                // And it costs the walk its sign, which is the whole point of tilting rather than
                // negating DegreesPerAcceleration. Read as gains in the bind pose, where the two
                // halves are separable: drive = dot(a, cross(axis, lever)), so the y of that cross
                // is what a vertical shove drives and the z what a forward one does — the same
                // decomposition CheckVerticalResponse reads.
                Vector3 gainStraight = Vector3.Cross(Vector3.right, typed);
                Vector3 gainFlipped = Vector3.Cross(Vector3.right, tiltFlipped);

                Assert.That(
                    gainFlipped.y, Is.EqualTo(-gainStraight.y).Within(1e-5f),
                    "The along-the-bone half — the jump — is the one that flips.");
                Assert.That(
                    gainFlipped.z, Is.EqualTo(gainStraight.z).Within(1e-5f),
                    "The across-the-bone half — the walk's arm swing — must not. Negate "
                    + "DegreesPerAcceleration instead and this reverses too.");

                float walkStraight = SignedSwingDegrees(arm, typed, Vector3.right, walk);
                float walkFlipped = SignedSwingDegrees(arm, tiltFlipped, Vector3.right, walk);

                Assert.That(
                    Mathf.Sign(walkFlipped), Is.EqualTo(Mathf.Sign(walkStraight)),
                    "And the arm still swings the same way through a walk. Only the same way, not "
                    + "the same amount: the drive is read off bone.TransformDirection every substep, "
                    + "so once the bone has left its bind pose the rotated lever is no longer the "
                    + "mirror of the other one and the two equilibria differ.");
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }

        [Test]
        public void SpringChain_TheDerivedLeverLogNamesTheFlipThatWorksOnATypedLever()
        {
            Transform root;
            Transform arm = HangingArm(out root);

            try
            {
                // The log's two instructions are read in order: type the printed vector in, then
                // fix the sign. Naming SwingAxis as the sign fix makes the second one inert the
                // moment the first has been carried out — see
                // SpringChain_FlippingTheAxisOfATypedLeverChangesNothingAtAll for the arithmetic.
                LogAssert.Expect(
                    LogType.Warning, new Regex("negat(e|ing) the tilt component"));

                var chain = new SpringChain();
                chain.Bind(ArmSpring(arm, Vector3.zero));
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
            }
        }
    }
}
