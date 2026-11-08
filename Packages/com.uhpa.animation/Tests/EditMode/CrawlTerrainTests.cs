using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using Surface = UHPA.Tests.TerrainGaitTests.Surface;

namespace UHPA.Tests
{
    /// <summary>
    /// Headless crawl terrain harness: the analytic slopes and stairs of <see cref="TerrainGaitTests"/>,
    /// with every crawl support (palms, knees, the shin lying behind each knee) measured against the true
    /// surface. Values are fractions of leg length (L) unless stated.
    /// </summary>
    public sealed class CrawlTerrainTests
    {
        private HumanoidTestRig rig;
        private UHPARigData baked;
        private UHPABodyData body;
        private UHPAGaitSettings settings;

        [SetUp]
        public void SetUp()
        {
            rig = new HumanoidTestRig();
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding));
            body = baked.Body;
            settings = UHPAGaitSettings.Default;
        }

        [TearDown]
        public void TearDown()
        {
            baked?.Dispose();
            rig?.Dispose();
        }

        /// <summary>How the host perceives the ground.</summary>
        internal enum Probes
        {
            /// <summary>The walking terrain host: feet only, no palm or knee hits.</summary>
            FeetOnly,
            /// <summary>Per-support hits: knee hits, palm hits and shin samples.</summary>
            Supports,
        }

        internal struct Metrics
        {
            public float PalmPenetration, PalmFloat, KneePenetration, KneeFloat;   // planted supports (L)
            public float SwingPenetration;                                          // any swinging support (L)
            public float ShinPenetration;                                           // planted knee shin line (L)
            public float ArmOverstretch;        // planted palm: shoulder-wrist over the profile's maximum arm distance
            public float ThighError;            // planted knee: |hip-knee - thigh| over thigh length
            public float TrunkPitch, TrunkRoll; // mean trunk line elevation along travel / across (deg)
            public int Resets, Reseeds, NonFinite, Steps;
            public string Worst, ArmWorst, ThighWorst, SwingWorst;
            public int Frames, ArmOverFrames, ThighOverFrames;
            public float MinimumStride;          // shortest crawl stride on the course (L)   // frames measured / with arm > 1.05 / thigh error > 0.1
            // Host turn-around (descending): frames with the root over the flight, of them facing uphill (backward)
            // and with a support below the top while still facing downhill (head first); the first frame the
            // crawl asked to descend backward; and how the run ended.
            public int FlightFrames, BackwardFlightFrames, HeadFirstBelowTop, DescendRequestFrame;
            public bool EndedFacingTravel, EndedDescending;
            public float MinimumCapRatio;        // smallest stairs speed factor (CrawlCycle.StairSpeedFactor)
            public float FlightSpeedRatio;       // mean host speed over the middle of the flight over the flat speed
            public float BackwardShareOnFlight => (float)BackwardFlightFrames / math.max(1, FlightFrames);
            public float ArmOverShare => (float)ArmOverFrames / math.max(1, Frames);
            public float ThighOverShare => (float)ThighOverFrames / math.max(1, Frames);

            public override string ToString() =>
                $"palm pen {PalmPenetration:F3} float {PalmFloat:F3} | knee pen {KneePenetration:F3} float {KneeFloat:F3} | "
                + $"swing pen {SwingPenetration:F3} | shin pen {ShinPenetration:F3} | arm {ArmOverstretch:F2} ({ArmOverShare:P0}) | thigh err {ThighError:F3} ({ThighOverShare:P0}) | "
                + $"trunk pitch {TrunkPitch:F1} roll {TrunkRoll:F1} | resets {Resets} reseeds {Reseeds} nan {NonFinite} steps {Steps}"
                + $" | cap {MinimumCapRatio:F2} flight speed {FlightSpeedRatio:F2} | backward {BackwardShareOnFlight:P0} head-first-below-top {HeadFirstBelowTop} request f{DescendRequestFrame} end facing travel {EndedFacingTravel} descending {EndedDescending}"
                + Worst + ArmWorst + ThighWorst + SwingWorst;
        }

        internal Metrics Run(Surface surface, bool down, Probes probes, float facingDegrees = 0f)
        {
            float L = body.MinimumLegReach;
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.RotateY((down ? math.PI : 0f) + math.radians(facingDegrees)),
                CrawlRequested = 1,
                GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity,
                DeltaTime = 1f / 120f
            };
            // The host: speed at 0.6 of the crawl's current cap (CrawlSpeedCap: lower on a flight, zero while it
            // must turn), accelerating within half a second; yaw toward the crawl's requested facing while it
            // descends backward, else the course facing, at 60 deg/s at most.
            float flatCap = CrawlCycle.SpeedCap(body, settings, input);
            float flatSpeed = .6f * flatCap, speed = flatSpeed;
            float direction = down ? -1f : 1f;
            float courseYaw = (down ? math.PI : 0f) + math.radians(facingDegrees), yaw = courseYaw;
            const float TurnRate = math.PI / 3f;
            bool stairs = surface.Rise > 0f;
            float courseEnd = stairs ? surface.Start + surface.Steps * surface.Tread : 3f * L;
            float courseStart = stairs ? surface.Start : -3f * L;
            float margin = 2.5f * L;
            float z = down ? courseEnd + margin : courseStart - margin;
            float end = down ? courseStart - margin : courseEnd + margin;
            float total = math.abs(end - z);
            int frames = 6 * (int)(total / (speed * input.DeltaTime));
            float3 travel = math.rotate(quaternion.RotateY(math.radians(facingDegrees)), new float3(0, 0, direction));
            float3 origin = new float3(0, 0, z);
            float s = 0f;
            input.RootPosition = Root(surface, origin);
            input.GroundPoint = input.RootPosition;
            input.GroundNormal = surface.RootNormal(input.RootPosition.z);
            GaitCycle.Initialize(ref state, body, settings, Probe(input, state, surface, probes));
            var m = new Metrics();
            float pitchSum = 0f, rollSum = 0f;
            int postureFrames = 0;
            int wasInitialized = 0;
            m.DescendRequestFrame = -1;
            m.MinimumCapRatio = 1f;
            float flightSpeedSum = 0f; int flightSpeedFrames = 0;
            var last = new UHPAGaitOutput { CrawlSpeedCap = flatCap };
            for (int frame = 0; frame < frames && s < total; frame++)
            {
                float desiredYaw = last.CrawlDescendBackward != 0 ? math.atan2(last.CrawlFacing.x, last.CrawlFacing.z) : courseYaw;
                float yawError = math.atan2(math.sin(desiredYaw - yaw), math.cos(desiredYaw - yaw));
                float yawStep = math.clamp(yawError, -TurnRate * input.DeltaTime, TurnRate * input.DeltaTime);
                yaw += yawStep;
                input.RootRotation = quaternion.RotateY(yaw);
                input.YawRate = yawStep / input.DeltaTime;
                float speedTarget = .6f * last.CrawlSpeedCap;
                speed += math.clamp(speedTarget - speed, -2f * flatCap * input.DeltaTime, 2f * flatCap * input.DeltaTime);
                s += speed * input.DeltaTime;
                var previous = input.RootPosition;
                input.RootPosition = Root(surface, origin + travel * s);
                input.ActualVelocity = (input.RootPosition - previous) / input.DeltaTime;
                input.GroundPoint = input.RootPosition;
                input.GroundNormal = surface.RootNormal(input.RootPosition.z);
                var probed = Probe(input, state, surface, probes);
                GaitCycle.Step(ref state, body, settings, probed, out var output);
                last = output;
                if (output.CrawlDescendBackward != 0 && m.DescendRequestFrame < 0) m.DescendRequestFrame = frame;
                if (output.CrawlBlend >= .999f) m.MinimumCapRatio = math.min(m.MinimumCapRatio, CrawlCycle.StairSpeedFactor(state.Crawl, body, settings));
                if (stairs)
                {
                    float rz = input.RootPosition.z;
                    bool onFlight = rz > surface.Start && rz < surface.Start + (surface.Steps - 1) * surface.Tread;
                    float3 facing = math.rotate(input.RootRotation, new float3(0, 0, 1));
                    float along = math.dot(facing, travel);
                    if (onFlight)
                    {
                        m.FlightFrames++;
                        if (along < -.9f) m.BackwardFlightFrames++;
                    }
                    if (rz > surface.Start + 2f * surface.Tread && rz < surface.Start + (surface.Steps - 3) * surface.Tread)
                    { flightSpeedSum += speed; flightSpeedFrames++; }
                    // Head first below the top: facing down the flight with a planted support already on a lower step.
                    if (down && along > .5f && state.Crawl.Initialized != 0)
                        foreach (var support in new[] { output.LeftPalm, output.RightPalm, output.LeftKnee, output.RightKnee })
                            if (support.Planted != 0 && surface.Level(support.ContactPosition.z) < surface.Steps
                                && surface.Level(support.ContactPosition.z) > 0)
                            {
                                if (m.HeadFirstBelowTop++ == 0)
                                    m.Worst += $"\n   head first f{frame} z {support.ContactPosition.z:F3} root z {rz:F3} along {along:F2} flag {output.CrawlDescendBackward} ahead {state.Crawl.AheadPoint}";
                                break;
                            }
                }
                if (wasInitialized != 0 && state.Crawl.Initialized == 0) m.Reseeds++;
                wasInitialized = state.Crawl.Initialized;
                if (frame < 240 || output.CrawlBlend < .999f) continue;
                if (!AllFinite(output)) { m.NonFinite++; continue; }
                var c = state.Crawl;
                float swingBefore = m.SwingPenetration;
                Support(output.LeftPalm, surface, ref m.PalmPenetration, ref m.PalmFloat, ref m.SwingPenetration);
                Support(output.RightPalm, surface, ref m.PalmPenetration, ref m.PalmFloat, ref m.SwingPenetration);
                Support(output.LeftKnee, surface, ref m.KneePenetration, ref m.KneeFloat, ref m.SwingPenetration);
                Support(output.RightKnee, surface, ref m.KneePenetration, ref m.KneeFloat, ref m.SwingPenetration);
                if (m.SwingPenetration > swingBefore + 1e-4f)
                    m.SwingWorst = $"\n   swing {m.SwingPenetration / L:F3} f{frame} LP {output.LeftPalm.ContactPosition} {output.LeftPalm.Planted} RP {output.RightPalm.ContactPosition} {output.RightPalm.Planted} LK {output.LeftKnee.ContactPosition} {output.LeftKnee.Planted} RK {output.RightKnee.ContactPosition} {output.RightKnee.Planted} root {input.RootPosition} back {state.Crawl.Backward:F2} yaw {math.degrees(yaw):F0}";
                quaternion root = input.RootRotation;
                float3 Pelvis(float3 local) => input.RootPosition + math.rotate(root, body.HipsReference + output.PelvisOffsetInRoot
                    + math.rotate(output.PelvisRotation, local));
                float3 leftShoulder = Pelvis(CrawlBodySolver.ShoulderLocal(body, true));
                float3 rightShoulder = Pelvis(CrawlBodySolver.ShoulderLocal(body, false));
                float3 leftHip = Pelvis(CrawlBodySolver.HipLocal(body.LeftLeg, body));
                float3 rightHip = Pelvis(CrawlBodySolver.HipLocal(body.RightLeg, body));
                bool armOver = false, thighOver = false;
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var palm = left ? output.LeftPalm : output.RightPalm;
                    var arm = left ? body.LeftArm : body.RightArm;
                    var palmHit = left ? probed.LeftPalmGroundHit : probed.RightPalmGroundHit;
                    float3 palmNormal = palmHit.Valid != 0 ? palmHit.Normal : input.GroundNormal;
                    if (palm.Planted != 0)
                    {
                        float3 wrist = palm.ContactPosition + palmNormal * CrawlContact.PalmDepth(arm, body, settings);
                        float ratio = math.distance(left ? leftShoulder : rightShoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm);
                        if (ratio > m.ArmOverstretch)
                            m.ArmWorst = $"\n   arm {ratio:F2} f{frame} left {left} palm z {palm.ContactPosition.z:F3} lvl {surface.Level(palm.ContactPosition.z)} shoulder {(left ? leftShoulder : rightShoulder)} wrist {wrist} root z {input.RootPosition.z:F3} stride {c.Stride / L:F2} rise {c.StairRise / L:F2}";
                        m.ArmOverstretch = math.max(m.ArmOverstretch, ratio);
                        if (ratio > 1.05f) armOver = true;
                    }
                    var knee = left ? output.LeftKnee : output.RightKnee;
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    var kneeState = left ? c.LeftKnee : c.RightKnee;
                    if (knee.Planted == 0) continue;
                    float3 n = kneeState.Normal;
                    float3 joint = knee.Position + n * leg.MiddleContactDepth;
                    float thighError = math.abs(math.distance(left ? leftHip : rightHip, joint) - leg.UpperLength) / leg.UpperLength;
                    if (thighError > m.ThighError)
                        m.ThighWorst = $"\n   thigh {thighError:F3} ({(math.distance(left ? leftHip : rightHip, joint) - leg.UpperLength) / leg.UpperLength:F3}) f{frame} left {left} knee z {knee.ContactPosition.z:F3} lvl {surface.Level(knee.ContactPosition.z)} other lvl {surface.Level((left ? output.RightKnee : output.LeftKnee).ContactPosition.z)} palms lvl {surface.Level(output.LeftPalm.ContactPosition.z)}/{surface.Level(output.RightPalm.ContactPosition.z)} planted {output.LeftPalm.Planted}{output.RightPalm.Planted}{output.LeftKnee.Planted}{output.RightKnee.Planted} root z {input.RootPosition.z:F3} y {input.RootPosition.y:F3} stride {c.Stride / L:F2} rise {c.StairRise / L:F2}";
                    m.ThighError = math.max(m.ThighError, thighError);
                    if (thighError > .1f) thighOver = true;
                    // The shin the IK lays behind the knee: the trailing direction, floor side offset by the depth.
                    CrawlContact.KneelingFoot(leg, out _, out float3 trailing);
                    float3 shin = math.normalizesafe(math.rotate(knee.Rotation, math.rotate(root, trailing)));
                    for (int k = 1; k <= 16; k++)
                    {
                        float t = leg.LowerLength * k / 16f;
                        float3 p = joint + shin * t + CrawlContact.KneeOffset(shin, n, leg.MiddleContactDepth);
                        if (-Height(surface, p) / L > m.ShinPenetration)
                            m.Worst = $"\n   shin {-Height(surface, p) / L:F3} f{frame} left {left} k {k} knee z {knee.ContactPosition.z:F3} y {knee.ContactPosition.y:F3} pos z {knee.Position.z:F3} p {p} shin {shin} swing {kneeState.SwingProgress:F2} phase {kneeState.Phase:F2} lvl {surface.Level(knee.ContactPosition.z)} pA {probed.LeftShinProfile.PointA}";
                        m.ShinPenetration = math.max(m.ShinPenetration, -Height(surface, p) / L);
                    }
                }
                m.Frames++;
                m.MinimumStride = m.Frames == 1 ? c.Stride / L : math.min(m.MinimumStride, c.Stride / L);
                if (armOver) m.ArmOverFrames++;
                if (thighOver) m.ThighOverFrames++;
                // Trunk line from the hip midpoint to the shoulder midpoint, relative to the travel direction.
                float3 trunk = .5f * (leftShoulder + rightShoulder) - .5f * (leftHip + rightHip);
                float3 forward = math.rotate(root, new float3(0, 0, 1)), right = math.rotate(root, new float3(1, 0, 0));
                pitchSum += math.degrees(math.atan2(trunk.y, math.dot(trunk, forward)));
                float3 across = rightShoulder - leftShoulder;
                rollSum += math.degrees(math.atan2(across.y, math.dot(across, right)));
                postureFrames++;
            }
            var cs = state.Crawl;
            m.EndedDescending = last.CrawlDescendBackward != 0;
            m.EndedFacingTravel = math.dot(math.rotate(input.RootRotation, new float3(0, 0, 1)), travel) > .95f;
            m.FlightSpeedRatio = flightSpeedSum / math.max(1, flightSpeedFrames) / flatSpeed;
            m.Steps = cs.LeftPalm.StepCount + cs.RightPalm.StepCount + cs.LeftKnee.StepCount + cs.RightKnee.StepCount;
            m.Resets = state.ResetCount;
            m.NonFinite += state.NonFiniteInputCount;
            m.TrunkPitch = pitchSum / math.max(1, postureFrames);
            m.TrunkRoll = rollSum / math.max(1, postureFrames);
            m.PalmPenetration /= L; m.PalmFloat /= L; m.KneePenetration /= L; m.KneeFloat /= L; m.SwingPenetration /= L;
            return m;
        }

        private static float3 Root(Surface surface, float3 p) => new float3(p.x, surface.RootHeight(p.z), p.z);

        // Height of a point above the true surface (along its normal there).
        private static float Height(Surface surface, float3 p)
            => math.dot(p - new float3(p.x, surface.Height(p.x, p.z), p.z), surface.Normal(p.z));

        private static void Support(in UHPAFootGaitOutput support, Surface surface, ref float penetration, ref float floating, ref float swing)
        {
            float h = Height(surface, support.ContactPosition);
            if (support.Planted != 0)
            {
                penetration = math.max(penetration, -h);
                floating = math.max(floating, h);
            }
            else swing = math.max(swing, -h);
        }

        private static bool AllFinite(in UHPAGaitOutput o)
            => math.all(math.isfinite(o.LeftPalm.ContactPosition)) && math.all(math.isfinite(o.RightPalm.ContactPosition))
            && math.all(math.isfinite(o.LeftKnee.Position)) && math.all(math.isfinite(o.RightKnee.Position))
            && math.all(math.isfinite(o.PelvisOffsetInRoot)) && math.all(math.isfinite(o.PelvisRotation.value));

        private static UHPAGroundHit Hit(float3 point, Surface surface)
            => new UHPAGroundHit { Point = new float3(point.x, surface.Height(point.x, point.z), point.z), Normal = surface.Normal(point.z), Valid = 1 };

        private static float3 Target(in UHPAFootGaitState s) => s.Planted != 0 ? s.ContactPosition : s.LandingTarget;

        private UHPAGaitInput Probe(UHPAGaitInput input, in UHPAGaitState state, Surface surface, Probes probes)
        {
            // The walking host: planted foot or landing target.
            input.LeftGroundHit = Hit(state.Initialized != 0 ? Target(state.LeftFoot) : input.RootPosition, surface);
            input.RightGroundHit = Hit(state.Initialized != 0 ? Target(state.RightFoot) : input.RootPosition, surface);
            if (probes == Probes.FeetOnly) return input;
            var c = state.Crawl;
            bool crawling = c.Initialized != 0;
            // Before the crawl seeds its supports, probe under the root (the supports land nearby).
            input.LeftPalmGroundHit = Hit(crawling ? Target(c.LeftPalm) : input.RootPosition, surface);
            input.RightPalmGroundHit = Hit(crawling ? Target(c.RightPalm) : input.RootPosition, surface);
            input.LeftKneeGroundHit = Hit(crawling ? Target(c.LeftKnee) : input.RootPosition, surface);
            input.RightKneeGroundHit = Hit(crawling ? Target(c.RightKnee) : input.RootPosition, surface);
            if (crawling)
            {
                input.LeftShinProfile = Shin(Target(c.LeftKnee), input.RootRotation, body.LeftLeg, surface);
                input.RightShinProfile = Shin(Target(c.RightKnee), input.RootRotation, body.RightLeg, surface);
                input.LeftKneeFrontHit = Hit(CrawlContact.KneeFrontPoint(Target(c.LeftKnee), input.RootRotation, body.LeftLeg), surface);
                input.RightKneeFrontHit = Hit(CrawlContact.KneeFrontPoint(Target(c.RightKnee), input.RootRotation, body.RightLeg), surface);
                input.CrawlAheadHit = Hit(c.AheadPoint, surface);
            }
            return input;
        }

        private static UHPAShinProfile Shin(float3 knee, quaternion root, UHPALimbData leg, Surface surface)
        {
            float3 Sample(int k) => Hit(CrawlContact.ShinSamplePoint(knee, root, leg, k), surface).Point;
            return new UHPAShinProfile { PointA = Sample(0), PointB = Sample(1), PointC = Sample(2), Valid = 1 };
        }

        private static Surface Slope(float degrees) => new Surface { SlopeRadians = math.radians(degrees) };
        private static Surface Cross(float degrees) => new Surface { CrossRadians = math.radians(degrees) };
        private Surface Stairs(float rise) => new Surface
        {
            Rise = rise * body.MinimumLegReach, Tread = .45f * body.MinimumLegReach, Start = 0f, Steps = 8
        };

        // Shared acceptance: every support rests on the true surface, nothing resets or turns non-finite,
        // and the crawl keeps stepping.
        private void AssertSupports(in Metrics m, float shinTolerance)
        {
            const float surface = .003f; // of L, as for the walking soles (TerrainGaitTests)
            Assert.That(m.Resets + m.Reseeds, Is.Zero, "gait reset");
            Assert.That(m.NonFinite, Is.Zero, "non-finite output");
            Assert.That(m.Steps, Is.GreaterThanOrEqualTo(40), "too few support steps");
            Assert.That(m.PalmPenetration, Is.LessThanOrEqualTo(surface), "planted palm in the surface");
            Assert.That(m.PalmFloat, Is.LessThanOrEqualTo(surface), "planted palm floating");
            Assert.That(m.KneePenetration, Is.LessThanOrEqualTo(surface), "planted knee in the surface");
            Assert.That(m.KneeFloat, Is.LessThanOrEqualTo(surface), "planted knee floating");
            Assert.That(m.SwingPenetration, Is.LessThanOrEqualTo(surface), "swinging support through an edge");
            Assert.That(m.ShinPenetration, Is.LessThanOrEqualTo(shinTolerance), "shin in the surface");
        }

        [TestCase(10f)]
        [TestCase(20f)]
        [TestCase(30f)]
        public void SlopesKeepEverySupportOnTheSurfaceAndTheTrunkAlongIt(float degrees)
        {
            // Supports and the shins lie on the slope (downhill the level shin cut 0.24 L into a 30 deg slope),
            // the trunk lies along the support plane (it followed 12% of the incline), the limbs stay within
            // reach (arm 1.22 of its limit downhill, thigh error 0.11 across).
            float flat = Run(new Surface(), false, Probes.Supports).TrunkPitch;
            foreach (int mode in new[] { 0, 1, 2 })
            {
                var m = mode == 2 ? Run(Cross(degrees), false, Probes.Supports) : Run(Slope(degrees), mode == 1, Probes.Supports);
                string name = mode == 0 ? "up" : mode == 1 ? "down" : "across";
                AssertSupports(m, .003f);
                Assert.That(m.ArmOverstretch, Is.LessThanOrEqualTo(1.01f), $"{name}: arm beyond its limit");
                Assert.That(m.ThighError, Is.LessThanOrEqualTo(.08f), $"{name}: thigh length error");
                float pitch = mode == 0 ? degrees : mode == 1 ? -degrees : 0f;
                // Across 30 deg the downhill arm works at its extension limit, which now also holds at touchdown
                // and liftoff (CrawlBodySolver reach bound): the trunk pitches ~0.5 deg lower there (-1.7 deg).
                Assert.That(m.TrunkPitch - flat, Is.EqualTo(pitch).Within(mode == 2 ? 2f : 1.5f), $"{name}: trunk pitch");
                Assert.That(m.TrunkRoll, Is.EqualTo(mode == 2 ? degrees : 0f).Within(1.5f), $"{name}: trunk roll");
            }
        }

        [TestCase(.25f, false)]
        [TestCase(.25f, true)]
        [TestCase(.4f, false)]
        [TestCase(.4f, true)]
        public void StairsKeepEverySupportOnTheTreadsOneStepAtATime(float rise, bool down)
        {
            // With per-support probes: palms and knees rest on the treads (knees floated a whole step above a
            // lower tread, a knee rolled into the riser ahead, the shin cut a rise into the steps), swings clear
            // the nosings, and the stride shortens to about one tread. Going down the crawl turns round and backs
            // down (StairsDownTurnRoundAndBackDownFeetFirst). The arm stays within its limit at the start and end
            // of a flight too (1.18-1.41 before the contact-weighted reach bound); the thigh error where the knees
            // sit on two treads is the remaining mismatch (0.15-0.22 before, measured bounds below).
            float L = body.MinimumLegReach;
            var flight = Stairs(rise);
            var m = Run(flight, down, Probes.Supports);
            UnityEngine.Debug.Log($"[CrawlStairs] rise {rise} down {down}: {m}");
            AssertSupports(m, .015f);
            Assert.That(m.MinimumStride, Is.EqualTo(flight.Tread / L).Within(.1f), "stride on the flight");
            Assert.That(m.ArmOverstretch, Is.LessThanOrEqualTo(1.03f), "arm beyond its limit");
            Assert.That(m.ArmOverShare, Is.Zero, "share of frames with the arm beyond 1.05 of its limit");
            Assert.That(m.ThighError, Is.LessThanOrEqualTo(rise > .3f ? .18f : .12f), "thigh length error");
            Assert.That(m.ThighOverShare, Is.LessThanOrEqualTo(.05f), "share of frames with thigh error over 0.1");
            if (!down) Assert.That(m.DescendRequestFrame, Is.EqualTo(-1), "climbing asked to descend backward");
            float stairPitch = math.degrees(math.atan(flight.Rise / flight.Tread));
            float flat = Run(new Surface(), false, Probes.Supports).TrunkPitch;
            // Means over the whole run, flat run-in and run-out included (about 40% of it). Facing up the flight
            // both ways: down it backs down feet first.
            Assert.That(m.TrunkPitch - flat, Is.GreaterThan(.3f * stairPitch), "trunk pitches up the flight");
        }

        [TestCase(.25f)]
        [TestCase(.4f)]
        public void StairsDownTurnRoundAndBackDownFeetFirst(float rise)
        {
            // The host walks the actor head first toward a flight going down and follows the crawl's facing
            // request (UHPAGaitOutput.CrawlDescendBackward / CrawlFacing). The crawl sees the drop ahead before
            // any support goes over the edge, the actor turns on the landing, backs down facing up the flight,
            // and turns back on the floor below. Before: head-first descent only.
            var m = Run(Stairs(rise), true, Probes.Supports);
            UnityEngine.Debug.Log($"[CrawlStairsBackward] rise {rise}: {m}");
            AssertSupports(m, .015f);
            Assert.That(m.DescendRequestFrame, Is.GreaterThanOrEqualTo(0), "no feet-first descent requested");
            Assert.That(m.HeadFirstBelowTop, Is.Zero, "frames head first with a support already down the flight");
            Assert.That(m.BackwardShareOnFlight, Is.GreaterThanOrEqualTo(.95f), "share of the flight backed down facing up");
            Assert.That(m.EndedDescending, Is.False, "still descending on the floor below");
            Assert.That(m.EndedFacingTravel, Is.True, "did not turn back at the bottom");
        }

        [Test]
        public void CrawlSlowsOnStairsByTheStrideRatio()
        {
            // Cadence held, speed = cadence x stride: one 0.45 L tread per cycle instead of the 0.8 L profile stride
            // caps the speed at about 0.56 of flat (the stride settles at 0.41-0.44 L: 0.5-0.55); flat stays 1.
            float L = body.MinimumLegReach;
            var flat = Run(new Surface(), false, Probes.Supports);
            Assert.That(flat.MinimumCapRatio, Is.EqualTo(1f).Within(1e-4f), "flat crawl slowed");
            foreach (bool down in new[] { false, true })
            {
                var m = Run(Stairs(.25f), down, Probes.Supports);
                Assert.That(m.MinimumCapRatio, Is.InRange(.5f, .6f), $"down {down}: stairs speed factor");
                Assert.That(m.FlightSpeedRatio, Is.EqualTo(m.MinimumCapRatio).Within(.08f), $"down {down}: host speed on the flight");
            }
            // The factor itself: stride ratio, scaled by the profile's stairs cadence on a flight.
            var state = new UHPACrawlState { Initialized = 1, Stride = .45f * L };
            Assert.That(CrawlCycle.StairSpeedFactor(state, body, settings), Is.EqualTo(.5625f).Within(1e-4f));
            var slow = settings; slow.CrawlStairCadenceFraction = .8f;
            // (the cadence fraction fades in as the stride shortens: 7/8 of it at this tread)
            Assert.That(CrawlCycle.StairSpeedFactor(state, body, slow), Is.EqualTo(.5625f * .8f).Within(.02f));
            state.Stride = settings.CrawlStrideFraction * L;
            Assert.That(CrawlCycle.StairSpeedFactor(state, body, slow), Is.EqualTo(1f).Within(1e-4f), "cadence applied off stairs");
        }

        [Test]
        public void MeasureCrawlOnTerrain()
        {
            var log = new System.Text.StringBuilder("[CrawlTerrain] L = " + body.MinimumLegReach.ToString("F3") + " m\n");
            foreach (Probes probes in new[] { Probes.FeetOnly, Probes.Supports })
            {
                void Line(string name, Metrics metrics) => log.AppendLine($"{probes,-9} {name,-14} {metrics}");
                Line("flat", Run(new Surface(), false, probes));
                foreach (float degrees in new[] { 10f, 20f, 30f })
                {
                    Line($"slope {degrees} up", Run(Slope(degrees), false, probes));
                    Line($"slope {degrees} down", Run(Slope(degrees), true, probes));
                    Line($"cross {degrees}", Run(Cross(degrees), false, probes));
                }
                foreach (float rise in new[] { .25f, .4f })
                {
                    Line($"stairs {rise} up", Run(Stairs(rise), false, probes));
                    Line($"stairs {rise} down", Run(Stairs(rise), true, probes));
                }
            }
            UnityEngine.Debug.Log(log.ToString());
        }
    }
}
