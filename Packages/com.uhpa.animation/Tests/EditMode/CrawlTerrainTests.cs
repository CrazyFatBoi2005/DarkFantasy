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

            public override string ToString() =>
                $"palm pen {PalmPenetration:F3} float {PalmFloat:F3} | knee pen {KneePenetration:F3} float {KneeFloat:F3} | "
                + $"swing pen {SwingPenetration:F3} | shin pen {ShinPenetration:F3} | arm {ArmOverstretch:F2} | thigh err {ThighError:F3} | "
                + $"trunk pitch {TrunkPitch:F1} roll {TrunkRoll:F1} | resets {Resets} reseeds {Reseeds} nan {NonFinite} steps {Steps}";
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
            float speed = .6f * CrawlCycle.SpeedCap(body, settings, input);
            float direction = down ? -1f : 1f;
            bool stairs = surface.Rise > 0f;
            float courseEnd = stairs ? surface.Start + surface.Steps * surface.Tread : 3f * L;
            float courseStart = stairs ? surface.Start : -3f * L;
            float margin = 2.5f * L;
            float z = down ? courseEnd + margin : courseStart - margin;
            float end = down ? courseStart - margin : courseEnd + margin;
            int frames = (int)(math.abs(end - z) / (speed * input.DeltaTime));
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
            for (int frame = 0; frame < frames; frame++)
            {
                s += speed * input.DeltaTime;
                var previous = input.RootPosition;
                input.RootPosition = Root(surface, origin + travel * s);
                input.ActualVelocity = (input.RootPosition - previous) / input.DeltaTime;
                input.GroundPoint = input.RootPosition;
                input.GroundNormal = surface.RootNormal(input.RootPosition.z);
                var probed = Probe(input, state, surface, probes);
                GaitCycle.Step(ref state, body, settings, probed, out var output);
                if (wasInitialized != 0 && state.Crawl.Initialized == 0) m.Reseeds++;
                wasInitialized = state.Crawl.Initialized;
                if (frame < 240 || output.CrawlBlend < .999f) continue;
                if (!AllFinite(output)) { m.NonFinite++; continue; }
                var c = state.Crawl;
                Support(output.LeftPalm, surface, ref m.PalmPenetration, ref m.PalmFloat, ref m.SwingPenetration);
                Support(output.RightPalm, surface, ref m.PalmPenetration, ref m.PalmFloat, ref m.SwingPenetration);
                Support(output.LeftKnee, surface, ref m.KneePenetration, ref m.KneeFloat, ref m.SwingPenetration);
                Support(output.RightKnee, surface, ref m.KneePenetration, ref m.KneeFloat, ref m.SwingPenetration);
                quaternion root = input.RootRotation;
                float3 Pelvis(float3 local) => input.RootPosition + math.rotate(root, body.HipsReference + output.PelvisOffsetInRoot
                    + math.rotate(output.PelvisRotation, local));
                float3 leftShoulder = Pelvis(CrawlBodySolver.ShoulderLocal(body, true));
                float3 rightShoulder = Pelvis(CrawlBodySolver.ShoulderLocal(body, false));
                float3 leftHip = Pelvis(CrawlBodySolver.HipLocal(body.LeftLeg, body));
                float3 rightHip = Pelvis(CrawlBodySolver.HipLocal(body.RightLeg, body));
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
                        m.ArmOverstretch = math.max(m.ArmOverstretch, math.distance(left ? leftShoulder : rightShoulder, wrist)
                            / CrawlBodySolver.MaximumArmDistance(arm));
                    }
                    var knee = left ? output.LeftKnee : output.RightKnee;
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    var kneeState = left ? c.LeftKnee : c.RightKnee;
                    if (knee.Planted == 0) continue;
                    float3 n = kneeState.Normal;
                    float3 joint = knee.Position + n * leg.MiddleContactDepth;
                    m.ThighError = math.max(m.ThighError,
                        math.abs(math.distance(left ? leftHip : rightHip, joint) - leg.UpperLength) / leg.UpperLength);
                    // The shin the IK lays behind the knee: the trailing direction, floor side offset by the depth.
                    float3 shin = math.normalizesafe(math.rotate(root, Trailing(leg, probed, left, input)));
                    for (int k = 1; k <= 16; k++)
                    {
                        float t = leg.LowerLength * k / 16f;
                        float3 p = joint + shin * t + CrawlContact.KneeOffset(shin, n, leg.MiddleContactDepth);
                        m.ShinPenetration = math.max(m.ShinPenetration, -Height(surface, p) / L);
                    }
                }
                // Trunk line from the hip midpoint to the shoulder midpoint, relative to the travel direction.
                float3 trunk = .5f * (leftShoulder + rightShoulder) - .5f * (leftHip + rightHip);
                float3 forward = math.rotate(root, new float3(0, 0, 1)), right = math.rotate(root, new float3(1, 0, 0));
                pitchSum += math.degrees(math.atan2(trunk.y, math.dot(trunk, forward)));
                float3 across = rightShoulder - leftShoulder;
                rollSum += math.degrees(math.atan2(across.y, math.dot(across, right)));
                postureFrames++;
            }
            var cs = state.Crawl;
            m.Steps = cs.LeftPalm.StepCount + cs.RightPalm.StepCount + cs.LeftKnee.StepCount + cs.RightKnee.StepCount;
            m.Resets = state.ResetCount;
            m.NonFinite += state.NonFiniteInputCount;
            m.TrunkPitch = pitchSum / math.max(1, postureFrames);
            m.TrunkRoll = rollSum / math.max(1, postureFrames);
            m.PalmPenetration /= L; m.PalmFloat /= L; m.KneePenetration /= L; m.KneeFloat /= L; m.SwingPenetration /= L;
            return m;
        }

        /// <summary>Trailing shin direction in the root frame, as the motion source hands it to the IK.</summary>
        private float3 Trailing(in UHPALimbData leg, in UHPAGaitInput input, bool left, in UHPAGaitInput frame)
        {
            CrawlContact.KneelingFoot(leg, out _, out float3 trailing);
            return trailing;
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
            input.LeftGroundHit = Hit(crawling ? Target(c.LeftKnee) : input.RootPosition, surface);
            input.RightGroundHit = Hit(crawling ? Target(c.RightKnee) : input.RootPosition, surface);
            return input;
        }

        private static Surface Slope(float degrees) => new Surface { SlopeRadians = math.radians(degrees) };
        private static Surface Cross(float degrees) => new Surface { CrossRadians = math.radians(degrees) };
        private Surface Stairs(float rise) => new Surface
        {
            Rise = rise * body.MinimumLegReach, Tread = .45f * body.MinimumLegReach, Start = 0f, Steps = 8
        };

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
