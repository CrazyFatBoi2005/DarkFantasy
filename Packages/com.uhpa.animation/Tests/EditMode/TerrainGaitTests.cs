using NUnit.Framework;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;

namespace UHPA.Tests
{
    /// <summary>
    /// Headless terrain harness (spec docs/uhpa/specs/terrain-phase-b.md): analytic slopes and stairs,
    /// per-foot ground hits probed like the terrain lab (planted contact or landing target), and sole
    /// landmark clearance against the true surface.
    /// </summary>
    public sealed partial class TerrainGaitTests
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

        internal struct Surface
        {
            public float SlopeRadians;     // slope along +Z (0 for stairs)
            public float CrossRadians;     // slope along +X (walking across a hillside)
            public float Rise, Tread;      // stairs from Start along +Z (Rise 0 = none)
            public float Start;
            public int Steps;

            public float Height(float x, float z)
            {
                if (Rise <= 0f) return z * math.tan(SlopeRadians) + x * math.tan(CrossRadians);
                if (z < Start) return 0f;
                int k = math.min(Steps, (int)math.floor((z - Start) / Tread) + 1);
                return k * Rise;
            }

            /// <summary>Step level under z (0 = floor before the flight, Steps = the top).</summary>
            public int Level(float z) => math.clamp((int)math.floor((z - Start) / Tread) + 1, 0, Steps);

            public float3 Normal(float z) => Rise > 0f ? new float3(0, 1, 0)
                : math.normalize(new float3(-math.tan(CrossRadians), 1, -math.tan(SlopeRadians)));

            // What a capsule controller rides on: the slope itself, or the ramp through the stair nosings
            // (step k's nosing is at z = Start + (k - 1) Tread, height k Rise).
            public float RootHeight(float z)
            {
                if (Rise <= 0f) return Height(0f, z);
                return math.clamp((z - Start) / Tread + 1f, 0f, Steps) * Rise;
            }

            public float3 RootNormal(float z)
            {
                if (Rise <= 0f) return Normal(z);
                bool onFlight = z > Start - Tread && z < Start + (Steps - 1) * Tread;
                return onFlight ? math.normalize(new float3(0, 1, -Rise / Tread)) : new float3(0, 1, 0);
            }
        }

        internal struct Metrics
        {
            public float WorstPenetration;     // deepest sole landmark below the surface (m)
            public float WorstSwingPenetration;// same, swinging feet only (toe into a riser)
            public float WorstReachRatio;      // hip-to-ankle over leg reach
            public float WorstPlantedReach;    // same, planted feet only
            public float PelvisDropMax;        // largest pelvis drop below the root (fraction of leg)
            public int Steps;
            public float MaxDorsi, MinDorsi;  // planted ankle dorsiflexion range (deg, + = shin over foot)
            public int Resets;
            public int SameTreadLandings;
            public int UnsupportedDescendingFrames, DescendingPlantEvents, SameTreadDescendingLandings;
            public int TreadSkips;               // stair touchdowns two or more step levels from the other foot
            public float LeanMean, HeadPitchMean; // torso lean and extra head pitch on the course (deg, + = forward/down)
            public float PelvisRollMax;          // largest pelvis roll (deg)
            public float LeftTilt, RightTilt;    // planted foot side tilt with the largest magnitude (deg, signed)               // gait resets after the start (must stay 0)
        }

        /// <param name="facingDegrees">Yaw of the body relative to its walking direction: 0 forward, 180
        /// walking backward, +-90 sideways.</param>
        /// <param name="crawl">Crawl request (speed is then capped at 0.6 of the crawl cap).</param>
        private Metrics Run(Surface surface, float froude, bool backwards = false, int frames = 1200,
            float facingDegrees = 0f, bool crawl = false, bool groundedSample = false)
        {
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.RotateY((backwards ? math.PI : 0f) + math.radians(facingDegrees)),
                CrawlRequested = (byte)(crawl ? 1 : 0),
                HasGroundedSample = (byte)(groundedSample ? 1 : 0), Grounded = 1,
                GroundNormal = new float3(0, 1, 0),
                SupportRotation = quaternion.identity,
                SupportDeltaRotation = quaternion.identity,
                DeltaTime = 1f / 120f
            };
            float speed = math.sqrt(froude * settings.Gravity * body.MinimumLegReach);
            if (crawl) speed = math.min(speed, .6f * CrawlCycle.SpeedCap(body, settings, input));
            float direction = backwards ? -1f : 1f;
            float z = backwards ? surface.Start + surface.Steps * surface.Tread + 2f * body.MinimumLegReach : -2f * body.MinimumLegReach;
            if (surface.Rise <= 0f) z = backwards ? 3f * body.MinimumLegReach : -3f * body.MinimumLegReach;
            input.RootPosition = new float3(0, surface.RootHeight(z), z);
            GaitCycle.Initialize(ref state, body, settings, Probe(input, state, surface));
            var metrics = new Metrics();
            float lift = settings.FootLengthHeightFraction * body.Height;
            int steps = 0;
            float leanSum = 0f, headSum = 0f;
            int postureFrames = 0;
            for (int frame = 0; frame < frames; frame++)
            {
                z += direction * speed * input.DeltaTime;
                var previous = input.RootPosition;
                input.RootPosition = new float3(0, surface.RootHeight(z), z);
                input.ActualVelocity = (input.RootPosition - previous) / input.DeltaTime;
                input.GroundPoint = input.RootPosition;
                input.GroundNormal = surface.RootNormal(z);
                var probed = Probe(input, state, surface);
                int before = state.LeftFoot.StepCount + state.RightFoot.StepCount;
                bool leftWasPlanted = state.LeftFoot.Planted != 0, rightWasPlanted = state.RightFoot.Planted != 0;
                GaitCycle.Step(ref state, body, settings, probed, out var output);
                if (input.HasGroundedSample != 0 && input.Grounded != 0 && surface.Rise > 0f
                    && input.ActualVelocity.y < 0f && state.Mode == UHPAGaitMode.Walk
                    && state.Transition == UHPAGaitTransition.Moving)
                {
                    if (state.LeftFoot.Planted == 0 && state.RightFoot.Planted == 0
                        || state.LeftFoot.LandingUnsupported != 0 && state.RightFoot.LandingUnsupported != 0)
                        metrics.UnsupportedDescendingFrames++;
                    if (!leftWasPlanted && state.LeftFoot.Planted != 0) metrics.DescendingPlantEvents++;
                    if (!rightWasPlanted && state.RightFoot.Planted != 0) metrics.DescendingPlantEvents++;
                    if (surface.Level(state.LeftFoot.ContactPosition.z) > 0
                        && surface.Level(state.LeftFoot.ContactPosition.z) < surface.Steps
                        && surface.Level(state.LeftFoot.ContactPosition.z) == surface.Level(state.RightFoot.ContactPosition.z)
                        && state.LeftFoot.Planted != 0 && state.RightFoot.Planted != 0
                        && (!leftWasPlanted || !rightWasPlanted)) metrics.SameTreadDescendingLandings++;
                }
                // Terrain §5, one tread per step: a landing is at most one step level from the other foot.
                if (surface.Rise > 0f && state.Initialized != 0)
                {
                    if (!leftWasPlanted && state.LeftFoot.Planted != 0
                        && surface.Level(state.LeftFoot.ContactPosition.z) > 0
                        && surface.Level(state.LeftFoot.ContactPosition.z) < surface.Steps
                        && surface.Level(state.LeftFoot.ContactPosition.z) == surface.Level(state.RightFoot.ContactPosition.z))
                        metrics.SameTreadLandings++;
                    if (!rightWasPlanted && state.RightFoot.Planted != 0
                        && surface.Level(state.RightFoot.ContactPosition.z) > 0
                        && surface.Level(state.RightFoot.ContactPosition.z) < surface.Steps
                        && surface.Level(state.RightFoot.ContactPosition.z) == surface.Level(state.LeftFoot.ContactPosition.z))
                        metrics.SameTreadLandings++;
                    if (!leftWasPlanted && state.LeftFoot.Planted != 0
                        && math.abs(surface.Level(state.LeftFoot.ContactPosition.z) - surface.Level(state.RightFoot.ContactPosition.z)) >= 2)
                        metrics.TreadSkips++;
                    if (!rightWasPlanted && state.RightFoot.Planted != 0
                        && math.abs(surface.Level(state.RightFoot.ContactPosition.z) - surface.Level(state.LeftFoot.ContactPosition.z)) >= 2)
                        metrics.TreadSkips++;
                }
                steps += state.LeftFoot.StepCount + state.RightFoot.StepCount - before;
                if (frame < 240) continue;
                // Posture over the course itself: the whole slope, or while the flight is detected.
                if (surface.Rise <= 0f || state.StairTread > 0f)
                {
                    leanSum += math.degrees(output.TorsoLeanRadians);
                    headSum += math.degrees(state.HeadPitchRadians);
                    postureFrames++;
                }
                metrics.PelvisDropMax = math.max(metrics.PelvisDropMax, -output.PelvisOffsetInRoot.y / body.MinimumLegReach);
                float3 pelvisUp = math.mul(output.PelvisRotation, new float3(0, 1, 0));
                metrics.PelvisRollMax = math.max(metrics.PelvisRollMax, math.degrees(math.abs(math.atan2(pelvisUp.x, pelvisUp.y))));
                Check(output.LeftFoot, state.LeftFoot, body.LeftLeg, surface, lift, ref metrics);
                Check(output.RightFoot, state.RightFoot, body.RightLeg, surface, lift, ref metrics);
                foreach (bool left in new[] { true, false })
                {
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    float3 hip = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot
                        + math.mul(output.PelvisRotation, leg.UpperReference - body.HipsReference));
                    float3 ankle = (left ? output.LeftFoot : output.RightFoot).Position;
                    metrics.WorstReachRatio = math.max(metrics.WorstReachRatio, math.distance(hip, ankle) / leg.Reach);
                    var fs = left ? state.LeftFoot : state.RightFoot;
                    if (fs.Planted != 0)
                    {
                        quaternion toRoot = math.inverse(input.RootRotation);
                        var footOut = left ? output.LeftFoot : output.RightFoot;
                        float d = math.degrees(UHPA.Gait.GaitMath.AnkleDorsiflexion(leg, math.mul(toRoot, hip - input.RootPosition),
                            math.mul(toRoot, footOut.Position - input.RootPosition), math.mul(toRoot, footOut.Rotation)));
                        metrics.MaxDorsi = math.max(metrics.MaxDorsi, d); metrics.MinDorsi = math.min(metrics.MinDorsi, d);
                    }
                    if (fs.Planted != 0)
                    {
                        var fo = left ? output.LeftFoot : output.RightFoot;
                        float3 soleUp = math.mul(math.mul(fo.Rotation, math.inverse(leg.EndRotationInRoot)), new float3(0, 1, 0));
                        float t = math.degrees(math.atan2(soleUp.x, soleUp.y));
                        if (left) metrics.LeftTilt = math.abs(t) > math.abs(metrics.LeftTilt) ? t : metrics.LeftTilt;
                        else metrics.RightTilt = math.abs(t) > math.abs(metrics.RightTilt) ? t : metrics.RightTilt;
                    }
                    if (fs.Planted != 0)
                        metrics.WorstPlantedReach = math.max(metrics.WorstPlantedReach, math.distance(hip, ankle) / leg.Reach);

                }
            }
            metrics.Steps = steps;
            metrics.Resets = state.ResetCount;
            metrics.LeanMean = leanSum / math.max(1, postureFrames);
            metrics.HeadPitchMean = headSum / math.max(1, postureFrames);
            return metrics;
        }

        private UHPAGaitInput Probe(UHPAGaitInput input, in UHPAGaitState state, Surface surface)
        {
            if (state.Initialized != 0)
            {
                foreach (bool left in new[] { true, false })
                {
                    var foot = left ? state.LeftFoot : state.RightFoot;
                    if (foot.Planted != 0) continue;
                    GaitCycle.LandingSolePoints(foot, left ? body.LeftLeg : body.RightLeg, body, settings, out var heel, out var toe, out var inner, out var outer);
                    if (left)
                    {
                        input.LeftHeelHit = Hit(heel, surface); input.LeftToeHit = Hit(toe, surface);
                        input.LeftInnerHit = Hit(inner, surface); input.LeftOuterHit = Hit(outer, surface);
                    }
                    else
                    {
                        input.RightHeelHit = Hit(heel, surface); input.RightToeHit = Hit(toe, surface);
                        input.RightInnerHit = Hit(inner, surface); input.RightOuterHit = Hit(outer, surface);
                    }
                }
            }
            input.LeftGroundHit = Hit(state.Initialized != 0 ? (state.LeftFoot.Planted != 0 ? state.LeftFoot.ContactPosition : state.LeftFoot.LandingTarget) : input.RootPosition, surface);
            input.RightGroundHit = Hit(state.Initialized != 0 ? (state.RightFoot.Planted != 0 ? state.RightFoot.ContactPosition : state.RightFoot.LandingTarget) : input.RootPosition, surface);
            input.LeftSwingProfile = Profile(state.LeftFoot, state.Initialized != 0, surface);
            input.RightSwingProfile = Profile(state.RightFoot, state.Initialized != 0, surface);
            return input;
        }

        // Spec §1: surface heights under the swing chord (the host's batched probes, here analytic).
        private static UHPASwingProfile Profile(in UHPAFootGaitState foot, bool initialized, Surface surface)
        {
            if (!initialized || foot.Planted != 0) return default;
            var profile = new UHPASwingProfile { Valid = 1 };
            for (int k = 0; k < UHPASwingProfile.Samples; k++)
            {
                float3 p = math.lerp(foot.LiftoffPoint, foot.LandingTarget, UHPASwingProfile.Parameter(k));
                if (k < 4) profile.HeightsA[k] = surface.Height(p.x, p.z); else profile.HeightsB[k - 4] = surface.Height(p.x, p.z);
            }
            return profile;
        }

        private static UHPAGroundHit Hit(float3 point, Surface surface)
            => new UHPAGroundHit { Point = new float3(point.x, surface.Height(point.x, point.z), point.z), Normal = surface.Normal(point.z), Valid = 1 };

        private static void Check(in UHPAFootGaitOutput foot, in UHPAFootGaitState footState, in UHPALimbData limb,
            Surface surface, float fallbackLength, ref Metrics metrics)
        {
            quaternion sole = math.mul(foot.Rotation, math.inverse(limb.EndRotationInRoot));
            for (int point = 0; point < 4; point++)
            {
                float3 world = foot.Position + math.mul(sole, FootClearance.SoleOffset(limb, fallbackLength, point));
                // Height above the true surface, measured along the surface normal under the point.
                float depth = math.dot(world - new float3(world.x, surface.Height(world.x, world.z), world.z), surface.Normal(world.z));
                if (depth < -metrics.WorstPenetration) metrics.WorstPenetration = -depth;
                if (footState.Planted == 0 && depth < -metrics.WorstSwingPenetration) metrics.WorstSwingPenetration = -depth;
            }
        }


        // Shared acceptance for every terrain run (spec terrain §4/§9): the gait never resets itself (a reset
        // left the slope tests passing with no steps at all), soles stay out of the surface, planted legs stay
        // within reach, and the ankle stays within its range: the heel rise catches up with the dorsiflexion
        // limit at three times the phase roll rate, so a planted ankle can overshoot it for a frame (worst
        // measured on the real rigs: 45.0 deg for one frame at the concave foot of the 30 deg slope, limit
        // 40). Plantar flexion stays within the 50 deg normal range (AAOS).
        private void AssertTerrain(in Metrics m)
        {
            Assert.That(m.Resets, Is.Zero, "gait reset on terrain");
            Assert.That(m.TreadSkips, Is.Zero, "a foot skipped a tread");
            Assert.That(m.Steps, Is.GreaterThanOrEqualTo(15), "too few steps");
            Assert.That(m.WorstPenetration, Is.LessThanOrEqualTo(.003f * body.MinimumLegReach));
            Assert.That(m.WorstPlantedReach, Is.LessThanOrEqualTo(settings.LegExtensionLimit + 1e-3f));
            Assert.That(m.MaxDorsi, Is.LessThanOrEqualTo(settings.AnkleDorsiflexionDegrees + 6f));
            Assert.That(m.MinDorsi, Is.GreaterThanOrEqualTo(-50f));
        }

        [TestCase(10f)]
        [TestCase(20f)]
        [TestCase(30f)]
        public void CrossSlopesKeepFeetWithinInversionAndEversion(float degrees)
        {
            // Spec terrain §4, walking across a hillside: each foot follows the slope only within the normal
            // side range (AAOS: inversion 35, eversion 15 deg) and rests on its uphill edge beyond it; the
            // pelvis keeps its own list instead of rolling with the slope. Uphill is +x, so the right foot's
            // inner edge is the lower one (eversion) and the left foot's outer edge (inversion).
            var m = Run(new Surface { CrossRadians = math.radians(degrees) }, .2f, false);
            AssertTerrain(m);
            Assert.That(math.abs(m.RightTilt), Is.LessThanOrEqualTo(math.min(degrees, settings.AnkleEversionDegrees) + .5f));
            Assert.That(math.abs(m.LeftTilt), Is.LessThanOrEqualTo(math.min(degrees, settings.AnkleInversionDegrees) + .5f));
            Assert.That(m.PelvisRollMax, Is.LessThanOrEqualTo(settings.PelvisListDegrees + .5f));
        }

        [TestCase(.25f)]
        [TestCase(.4f)]
        public void StairDescentKeepsHeelsClearOfTheNosings(float rise)
        {
            // Spec terrain §2/§3: walking down, the trailing heel passes over each nosing. A raised profile
            // sample only bounds the edge to within one sample spacing, so the lift holds until that whole
            // interval is behind the heel (without it the heel cut 0.16 L into the last step).
            float L = body.MinimumLegReach;
            AssertTerrain(Run(new Surface { Rise = rise * L, Tread = .45f * L, Start = 0f, Steps = 8 }, .2f, true));
        }

        [TestCase(.25f)]
        [TestCase(.4f)]
        public void StairAscentKeepsSolesOutOfTheStepsOneTreadPerStep(float rise)
        {
            // Spec terrain §2/§3/§5: the stride is capped at two treads (one tread per step), landings move
            // off risers until the whole sole is on a tread, and swings lift over the nosings in between.
            float L = body.MinimumLegReach;
            AssertTerrain(Run(new Surface { Rise = rise * L, Tread = .45f * L, Start = 0f, Steps = 8 }, .2f, false));
        }

        [Test]
        public void TrunkLeansWithTheTerrainAsInTheBiomechanics()
        {
            // Terrain §4/§5 (user decision 2026-11-08, "as in the research"): uphill and up stairs the trunk
            // leans forward (Leroux, Fung & Barbeau 2002; stair ascent flexion at least twice level walking),
            // down a slope it leans back (at most DownhillLeanMaxDegrees), down stairs it stays as upright as
            // on level ground while the head pitches toward the treads ahead (Zietz & Hollands 2009).
            float L = body.MinimumLegReach;
            float level = Run(new Surface(), .2f).LeanMean;
            float slope = math.radians(20f);
            float up = Run(new Surface { SlopeRadians = slope }, .2f).LeanMean - level;
            float down = Run(new Surface { SlopeRadians = slope }, .2f, true).LeanMean - level;
            Assert.That(up, Is.EqualTo(math.degrees(settings.TerrainLeanFraction * slope)).Within(1.5f), "uphill lean");
            Assert.That(down, Is.EqualTo(-math.min(math.degrees(settings.TerrainLeanFraction * slope), settings.DownhillLeanMaxDegrees)).Within(1.5f), "downhill lean");
            var flight = new Surface { Rise = .25f * L, Tread = .45f * L, Start = 0f, Steps = 8 };
            var ascent = Run(flight, .2f);
            var descent = Run(flight, .2f, true);
            float stairPitch = math.degrees(math.atan(flight.Rise / flight.Tread));
            UnityEngine.Debug.Log($"[Posture] level {level:F1} deg; slope 20: up {up:+0.0;-0.0}, down {down:+0.0;-0.0}; stairs ({stairPitch:F0} deg): up {ascent.LeanMean - level:+0.0;-0.0}, down {descent.LeanMean - level:+0.0;-0.0}, head down {descent.HeadPitchMean:F1}");
            Assert.That(ascent.LeanMean - level, Is.GreaterThan(.7f * settings.TerrainLeanFraction * stairPitch), "stair ascent lean");
            Assert.That(math.abs(descent.LeanMean - level), Is.LessThan(1.5f), "stair descent stays upright");
            Assert.That(descent.HeadPitchMean, Is.GreaterThan(3f), "head looks down the stairs");
            Assert.That(ascent.HeadPitchMean, Is.LessThan(.1f), "no head pitch going up");
        }

        [TestCase(false)] [TestCase(true)]
        public void ExplicitGroundedStateDoesNotTurnAContinuousSlopeIntoADrop(bool down)
        {
            var slope = new Surface { SlopeRadians = math.radians(30f) };
            var expected = Run(slope, .2f, down);
            var actual = Run(slope, .2f, down, groundedSample: true);
            AssertTerrain(actual);
            Assert.That(actual.MaxDorsi, Is.EqualTo(expected.MaxDorsi).Within(.001f));
            Assert.That(actual.Steps, Is.EqualTo(expected.Steps));
        }

        [TestCase(10f, false)]
        [TestCase(10f, true)]
        [TestCase(20f, false)]
        [TestCase(20f, true)]
        [TestCase(30f, false)]
        [TestCase(30f, true)]
        public void SlopesKeepSolesOutOfTheGroundAndBothLegsWithinReach(float degrees, bool down)
        {
            // Spec terrain §4: up to 30 deg. Uphill the heel rises once the ankle reaches its dorsiflexion
            // limit (65 deg measured without it on 30 deg) and touchdown is flat or toe-first. The pelvis follows the lower foot, so the trailing leg
            // stays reachable through liftoff (averaging planted feet left it at 1.30 of its reach).
            // Swing targets may brush full extension late in a downhill swing; the IK clamps those.
            AssertTerrain(Run(new Surface { SlopeRadians = math.radians(degrees) }, .2f, down));
        }

        [TestCase(20f, false)]
        [TestCase(20f, true)]
        public void WalkingBackwardOnSlopesMeetsTheTerrainAcceptance(float degrees, bool down)
        {
            // Backward walking (facing up the slope going down, and the reverse) meets the forward acceptance.
            // The foot touches down behind the hip, where the shin leans furthest over it: with the forward heel
            // strike the planted ankle reached 51 deg going down 20 deg (limit 40) and the pelvis dropped 0.04 L
            // in one sub-step at touchdown (the touchdown anticipation assumed a heel strike). Backward walking
            // rolls toe contact to heel off (GaitMath.Roll), and plantar flexion stayed beyond -50 deg uphill
            // (-57.5) with the forward toe-off at the end of stance.
            AssertTerrain(Run(new Surface { SlopeRadians = math.radians(degrees) }, .2f, down, facingDegrees: 180f));
        }

        [TestCase(.25f, false)]
        [TestCase(.25f, true)]
        [TestCase(.4f, false)]
        [TestCase(.4f, true)]
        public void WalkingBackwardOnStairsMeetsTheTerrainAcceptance(float rise, bool down)
        {
            // As above on stairs, one tread per step. Walking backward the toe trails the swing chord: the
            // liftoff-surface hold and the obstacle lift use the sole's real leading and trailing ends
            // (GaitCycle.SoleAlongChord); with the toe assumed ahead, the trailing toe cut 0.0096 L into the
            // nosing it was leaving going down 0.4 L risers. Ankle before the fix: 48.8 deg (0.25 L down) and
            // 52.6 deg (0.4 L down).
            float L = body.MinimumLegReach;
            AssertTerrain(Run(new Surface { Rise = rise * L, Tread = .45f * L, Start = 0f, Steps = 8 }, .2f, down,
                facingDegrees: 180f));
        }

    
        [TestCase(.25f, false, 90f, .1f)]
        [TestCase(.25f, true, 90f, .1f)]
        [TestCase(.4f, false, 90f, .1f)]
        [TestCase(.4f, true, 90f, .1f)]
        [TestCase(.25f, false, -90f, .1f)]
        [TestCase(.25f, true, -90f, .1f)]
        [TestCase(.4f, false, -90f, .1f)]
        [TestCase(.4f, true, -90f, .1f)]
        [TestCase(.25f, false, 90f, .2f)]
        [TestCase(.25f, true, 90f, .2f)]
        [TestCase(.4f, false, 90f, .2f)]
        [TestCase(.4f, true, 90f, .2f)]
        [TestCase(.25f, false, -90f, .2f)]
        [TestCase(.25f, true, -90f, .2f)]
        [TestCase(.4f, false, -90f, .2f)]
        [TestCase(.4f, true, -90f, .2f)]
        public void WalkingSidewaysOnStairsMeetsTheTerrainAcceptance(float rise, bool down, float facing, float froude)
        {
            // Sideways on stairs the feet step-to, one tread per cycle (GaitFootPlanning.OnTread): the leading
            // foot one tread beyond the trailing foot's, the trailing foot beside it. Before (froude 0.1, facing
            // 90): up to 2 tread skips, soles 0.07 L (0.25 L up) to 0.33 L (0.4 L down) into the steps, planted
            // reach 0.996. Causes: a sole crossing a riser sideways leads and trails with its edges, which the
            // swing lift did not know; the leading foot stepped from its own tread when it was already a tread
            // ahead; descents found the flight late (riser pairing signed for ascent only) and lost it half way
            // (single-riser chords never refined the tread); and the stair stride, in horizontal treads, was
            // compared with the phase's travel along the ramp, so the feet drew ahead of the body.
            float L = body.MinimumLegReach;
            var surface = new Surface { Rise = rise * L, Tread = .45f * L, Start = 0f, Steps = 8 };
            var m = Run(surface, froude, down, facingDegrees: facing);
            UnityEngine.Debug.Log($"[Sideways] rise {rise} down {down} facing {facing} froude {froude}: skips {m.TreadSkips}, pen {m.WorstPenetration / L:F4} L, swing pen {m.WorstSwingPenetration / L:F4} L, planted reach {m.WorstPlantedReach:F3}, dorsi {m.MaxDorsi:F1}, resets {m.Resets}, steps {m.Steps}");
            AssertTerrain(m);
        }
    }
}
