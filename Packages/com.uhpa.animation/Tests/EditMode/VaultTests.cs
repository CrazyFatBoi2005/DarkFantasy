using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Tests
{
    /// <summary>
    /// Speed vault (docs/uhpa/specs/vault.md) on the test rig: the query on analytic boxes (thin and low enough
    /// vaults; deep, high, low and slow do not), and a headless run of a body running at a thin wall: it takes off,
    /// crosses with no body capsule in the wall, lands and runs on without a gait reset or a pose pop.
    /// </summary>
    public sealed class VaultTests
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

        private float L => body.MinimumLegReach;
        private float H => body.Height;
        private float Capsule => .15f * H;
        private float RunSpeed(float froude) => math.sqrt(froude * settings.Gravity * L);

        // A wall across the run (facing -Z): face at `distance`, top at `height`, `depth` thick, 2 H wide.
        private static MantleTests.Box Wall(float height, float distance, float depth, float width)
            => new MantleTests.Box { Min = new float3(-.5f * width, 0, distance), Max = new float3(.5f * width, height, distance + depth) };

        private static UHPAMantleHit Cast(MantleTests.Box[] boxes, in UHPAMantleRay ray)
        {
            var best = new UHPAMantleHit();
            float nearest = float.MaxValue;
            foreach (var box in boxes)
            {
                if (box.Contains(ray.Origin)) return new UHPAMantleHit { Blocked = 1 };
                float t0 = 0f, t1 = ray.Length;
                float3 normal = default;
                bool miss = false;
                for (int a = 0; a < 3 && !miss; a++)
                {
                    float o = ray.Origin[a], d = ray.Direction[a];
                    if (math.abs(d) < 1e-8f) { if (o < box.Min[a] || o > box.Max[a]) miss = true; continue; }
                    float n = (box.Min[a] - o) / d, f = (box.Max[a] - o) / d;
                    if (n > f) (n, f) = (f, n);
                    if (n > t0) { t0 = n; normal = default; normal[a] = d > 0 ? -1f : 1f; }
                    t1 = math.min(t1, f);
                    if (t0 > t1) miss = true;
                }
                if (miss || t0 >= nearest) continue;
                nearest = t0;
                best = new UHPAMantleHit { Point = ray.Origin + ray.Direction * t0, Normal = normal, Valid = 1 };
            }
            return best;
        }

        private UHPAVaultResult Query(MantleTests.Box[] boxes, float speed, float rootZ = 0f, bool held = false)
        {
            var input = new UHPAVaultQueryInput
            {
                RootPosition = new float3(0, 0, rootZ), SupportPoint = new float3(0, 0, rootZ), RootRotation = quaternion.identity,
                CapsuleRadius = Capsule, Velocity = new float3(0, 0, speed), Grounded = 1,
                LeftHandHeld = (byte)(held ? 1 : 0), RightHandHeld = (byte)(held ? 1 : 0)
            };
            var floor = new MantleTests.Box { Min = new float3(-50f, -1f, -50f), Max = new float3(50f, 0f, 50f) };
            var all = new MantleTests.Box[boxes.Length + 1];
            boxes.CopyTo(all, 0);
            all[boxes.Length] = floor;
            var faces = new UHPAMantleFaceHits();
            for (int k = 0; k < UHPAVaultQuery.FaceRayCount; k++) faces[k] = Cast(all, UHPAVaultQuery.FaceRay(body, settings, input, k));
            var face = UHPAVaultQuery.Face(input, faces);
            var tops = new UHPAVaultTopHits();
            if (face.Valid != 0)
                for (int k = 0; k < UHPAVaultQuery.TopRayCount; k++) tops[k] = Cast(all, UHPAVaultQuery.TopRay(body, settings, input, face, k));
            return UHPAVaultQuery.Evaluate(body, settings, input, faces, tops);
        }

        [Test]
        public void QueryVaultsThinLowObstaclesOnly()
        {
            float run = RunSpeed(1.25f), thin = .12f * H, near = Capsule + L;
            var hip = Query(new[] { Wall(.53f * H, near, thin, 2f * H) }, run);
            Assert.That(hip.Allowed, Is.EqualTo(1), hip.Reason.ToString());
            Assert.That(hip.Obstacle.Height, Is.EqualTo(.53f * H).Within(1e-4f));
            Assert.That(hip.Obstacle.Depth, Is.EqualTo(thin).Within(1e-3f));
            Assert.That(hip.Obstacle.EdgePoint.z, Is.EqualTo(near).Within(1e-4f));
            Assert.That(hip.Obstacle.BackFloorHeight, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(Query(new[] { Wall(.285f * H, near, thin, 2f * H) }, run).Allowed, Is.EqualTo(1), "knee-high wall");
            Assert.That(Query(new[] { Wall(.65f * H, near, thin, 2f * H) }, run).Allowed, Is.EqualTo(1), "chest-high wall");
            Assert.That(Query(new[] { Wall(.45f * L, near, thin, 2f * H) }, run).Reason, Is.EqualTo(UHPAVaultReason.TooLow));
            Assert.That(Query(new[] { Wall((settings.VaultMaximumHeightFraction + .05f) * H, near, thin, 2f * H) }, run).Reason, Is.EqualTo(UHPAVaultReason.TooHigh));
            Assert.That(Query(new[] { Wall(.53f * H, near, .5f * H, 2f * H) }, run).Reason, Is.EqualTo(UHPAVaultReason.TooDeep), "a deep block is a mantle");
            Assert.That(Query(new[] { Wall(.53f * H, near, thin, 2f * H) }, RunSpeed(.2f)).Reason, Is.EqualTo(UHPAVaultReason.TooSlow), "a walk does not vault");
            Assert.That(Query(new[] { Wall(.53f * H, near, thin, .1f * H) }, run).Reason, Is.EqualTo(UHPAVaultReason.TooNarrow));
            // A beam over the landing at head height.
            var beam = new MantleTests.Box { Min = new float3(-H, .95f * H, near), Max = new float3(H, 1.2f * H, near + .5f * L) };
            Assert.That(Query(new[] { Wall(.53f * H, near, thin, 2f * H), beam }, run).Allowed, Is.Zero, "overhead beam must reject traversal, including an obstructed top probe");
            // The probe reaches farther at a run (GASP: 0.75 m standing to 3.5 m at 5 m/s).
            Assert.That(Query(new[] { Wall(.53f * H, Capsule + 2.2f * L, thin, 2f * H) }, run).Allowed, Is.EqualTo(1), "far wall at a run");
        }

        [TestCase(.5f)]
        [TestCase(1f)]
        [TestCase(2f)]
        public void HurdleChoiceUsesMeasuredLegLengthAndFallsBackAboveItsTestedRange(float scale)
        {
            baked.Dispose();
            baked = null;
            rig.Root.transform.localScale *= scale;
            Assert.That(RigBinder.TryBind(rig.Root.transform, rig.Definition, out var binding, out _), Is.True);
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(binding));
            body = baked.Body;
            var obstacle = TestObstacle();
            obstacle.Height = VaultCycle.HurdleHeightLimit(body, settings);
            Assert.That(VaultCycle.IsHurdle(obstacle, body, settings), Is.True);
            obstacle.Height += .001f * L;
            Assert.That(VaultCycle.IsHurdle(obstacle, body, settings), Is.False);
            obstacle.Height = 0f;
            Assert.That(VaultCycle.IsHurdle(obstacle, body, settings), Is.False);
        }

        [Test]
        public void LandingClearanceAddsOnlyTheLiftNeededToReachTheBackFloor()
        {
            const float gravity = 9.81f, time = .7f;
            float speed = VaultCycle.LandingClearingSpeed(1f, .9f, 1f, gravity, time);
            Assert.That(1f + speed * time - .5f * gravity * time * time, Is.EqualTo(.9f).Within(1e-5f));
            Assert.That(VaultCycle.LandingClearingSpeed(1f, .9f, speed + 1f, gravity, time), Is.EqualTo(speed + 1f));
            Assert.That(VaultCycle.LandingClearingSpeed(2f, 0f, 0f, gravity, .1f), Is.Zero,
                "an existing gravity-only fall already lasts longer than a short requested clearance");
            Assert.That(VaultCycle.LandingClearingSpeed(1f, 1f, 2f, gravity, 0f), Is.EqualTo(2f));
        }

        [Test]
        public void HurdleSeedDoesNotRejectAnUnfinishedLeadSwingAlreadyPastTheFoldedFront()
        {
            var obstacle = TestObstacle(.12f * H);
            obstacle.Height = .55f * VaultCycle.StandingLegHeight(body);
            obstacle.EdgePoint.y = obstacle.Height;
            float launchDepth = -2f * settings.VaultPelvisRadiusFraction * H;
            float speed = VaultCycle.PosedClearingSpeed(obstacle, body, settings, launchDepth,
                VaultCycle.StandingLegHeight(body), RunSpeed(1.25f));
            Assert.That(math.isfinite(speed), Is.True, "a later dynamic lead swing needs exact pose validation, not an infinite folded-box seed");
        }

        [Test]
        public void HurdleApproachFootTargetMovesCloserAtLowerSpeedWithoutChangingOtherActions()
        {
            var obstacle = TestObstacle(.12f * H);
            obstacle.Height = .55f * VaultCycle.StandingLegHeight(body);
            obstacle.EdgePoint.y = obstacle.Height;
            var input = new UHPAGaitInput
            {
                RootPosition = new float3(0, 0, -3f * L), RootRotation = quaternion.identity,
                Vault = new UHPAVaultCommand { Armed = 1, Obstacle = obstacle },
                ActualVelocity = new float3(0, 0, RunSpeed(1.25f))
            };
            float3 requested = new float3(0, 0, -.1f * L);
            var fast = VaultCycle.HurdleApproachLanding(requested, body.LeftLeg, body, settings, input);
            input.ActualVelocity *= .8f;
            var slow = VaultCycle.HurdleApproachLanding(requested, body.LeftLeg, body, settings, input);
            Assert.That(slow.z, Is.GreaterThan(fast.z));
            Assert.That(slow.z, Is.LessThan(requested.z));
            Assert.That(slow.y, Is.EqualTo(requested.y));
            input.Vault.Armed = 0;
            Assert.That(VaultCycle.HurdleApproachLanding(requested, body.LeftLeg, body, settings, input), Is.EqualTo(requested));
        }

        [Test]
        public void HurdleAdaptationKeepsTheSharedSpanAndRaisesTheTrailingKnee()
        {
            foreach (var leg in new[] { body.LeftLeg, body.RightLeg })
            {
                foreach (bool lead in new[] { false, true })
                {
                    float3 ankle = VaultCycle.HurdleAnkleOffset(leg, body, settings, lead, .55f * VaultCycle.StandingLegHeight(body));
                    Assert.That(math.length(ankle), Is.InRange(.3f * L - 1e-5f * L, .95f * math.min(L, leg.Reach) + 1e-5f * L));
                }
                var state = new UHPAVaultState { Hurdle = 1, TrailLeft = (byte)(leg.UpperRole == body.LeftLeg.UpperRole ? 1 : 0),
                    HurdleAbduction = VaultCycle.HurdleAbduction(leg, body, settings), ToeOff = .1f, CrossStart = .3f, CrossEnd = .5f, End = .8f };
                float3 folded = VaultCycle.HurdleAnkleOffset(leg, body, settings, false, .55f * VaultCycle.StandingLegHeight(body));
                quaternion plane = VaultCycle.HurdleLegRotation(state, body, leg, quaternion.identity, state.CrossStart);
                float3 knee = MantleCycle.KneePoint(leg, float3.zero, folded, MantleCycle.KneeBend(leg, folded, plane));
                float3 baseAnkle = GaitCycle.RunningJumpAnkleOffset(leg, settings, false);
                float3 baseKnee = MantleCycle.KneePoint(leg, float3.zero, baseAnkle, MantleCycle.KneeBend(leg, baseAnkle, quaternion.identity));
                Assert.That(knee.y, Is.GreaterThan(baseKnee.y), "trail abduction must lift the knee, not only the ankle");
            }
        }

        [Test]
        public void HurdleLegPlaneEntersContinuouslyAndReturnsWithoutAffectingTheLead()
        {
            var state = new UHPAVaultState { Hurdle = 1, TrailLeft = 1, HurdleAbduction = VaultCycle.HurdleAbduction(body.LeftLeg, body, settings),
                ToeOff = .1f, CrossStart = .3f, CrossEnd = .5f, End = .8f };
            quaternion previous = quaternion.identity;
            for (int k = 0; k <= 100; k++)
            {
                float time = k / 100f;
                quaternion left = VaultCycle.HurdleLegRotation(state, body, body.LeftLeg, quaternion.identity, time);
                quaternion right = VaultCycle.HurdleLegRotation(state, body, body.RightLeg, quaternion.identity, time);
                Assert.That(math.all(math.isfinite(left.value)), Is.True);
                Assert.That(math.abs(math.dot(previous.value, left.value)), Is.GreaterThan(math.cos(math.radians(15f))));
                Assert.That(math.abs(right.value.w), Is.EqualTo(1f).Within(1e-6f));
                if (time <= state.ToeOff || time >= state.End) Assert.That(math.abs(left.value.w), Is.EqualTo(1f).Within(1e-6f));
                previous = left;
            }
        }

        [Test]
        public void OccupiedHandsPermitLowHurdleButRejectHandVault()
        {
            float near = Capsule + L, run = RunSpeed(1.25f);
            Assert.That(Query(new[] { Wall(.55f * L, near, .12f * H, 2f * H) }, run, held: true).Allowed, Is.EqualTo(1));
            Assert.That(Query(new[] { Wall(.53f * H, near, .12f * H, 2f * H) }, run, held: true).Reason, Is.EqualTo(UHPAVaultReason.HandsOccupied));
        }

        [Test]
        public void ApproachSpeedPolicyPreservesHipVaultAndMonotonicallySlowsHighWalls()
        {
            var obstacle = TestObstacle();
            obstacle.Height = body.HipsReference.y - .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            Assert.That(VaultCycle.ApproachSpeedFraction(obstacle, body, settings), Is.EqualTo(1f));
            float previous = 1f;
            for (int k = 0; k <= 100; k++)
            {
                obstacle.Height = H * k / 100f;
                float speed = VaultCycle.ApproachSpeedFraction(obstacle, body, settings);
                Assert.That(speed, Is.InRange(settings.VaultSlowSpeedFraction, previous + 1e-6f));
                previous = speed;
            }
            Assert.That(previous, Is.EqualTo(settings.VaultSlowSpeedFraction));
        }

        [Test]
        public void ProfileCapturesNewTraversalSettings()
        {
            var profile = ScriptableObject.CreateInstance<UHPAGaitProfile>();
            try
            {
                var captured = profile.Capture();
                Assert.That(captured.HurdleJumpFraction, Is.EqualTo(settings.HurdleJumpFraction));
                Assert.That(captured.HurdleTakeoffLegFraction, Is.EqualTo(settings.HurdleTakeoffLegFraction));
                Assert.That(captured.HurdleReferenceSpeed, Is.EqualTo(settings.HurdleReferenceSpeed));
                Assert.That(captured.HurdleMaximumLegFraction, Is.EqualTo(settings.HurdleMaximumLegFraction));
                Assert.That(captured.VaultSlowHeightFraction, Is.EqualTo(settings.VaultSlowHeightFraction));
                Assert.That(captured.VaultSlowSpeedFraction, Is.EqualTo(settings.VaultSlowSpeedFraction));
                Assert.That(captured.VaultSlowApproachSteps, Is.EqualTo(settings.VaultSlowApproachSteps));
            }
            finally { UnityEngine.Object.DestroyImmediate(profile); }
        }

        private static UHPAVaultObstacle TestObstacle(float depth = .3f) => new UHPAVaultObstacle
        {
            Valid = 1, EdgePoint = new float3(0f, 1f, 0f), Into = new float3(0f, 0f, 1f),
            Right = new float3(1f, 0f, 0f), TopNormal = new float3(0f, 1f, 0f),
            Depth = depth, Height = 1f, FloorHeight = 0f, BackFloorHeight = 0f
        };

        [Test]
        public void CapsuleClearanceFindsAThinWallBetweenFormerSamplePoints()
        {
            var obstacle = TestObstacle(.01f);
            var a = new float3(0f, .5f, -.4f);
            var b = new float3(0f, .5f, .6f);
            // The former nine samples miss this wall. At the centre of the wall, the axis is 0.005 m inside.
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .002f), Is.EqualTo(.007f).Within(1e-6f));
            Assert.That(VaultCycle.Penetration(obstacle, b, a, .002f), Is.EqualTo(.007f).Within(1e-6f));
        }

        [Test]
        public void CapsuleClearanceHandlesTangencyAndClosestCornerInsideSegment()
        {
            var obstacle = TestObstacle();
            Assert.That(VaultCycle.Penetration(obstacle, new float3(0, 1.1f, -.2f),
                new float3(0, 1.1f, .5f), .1f), Is.EqualTo(0f).Within(1e-6f));
            // The closest point to the front/top corner is the segment midpoint, sqrt(0.4² + 0.4²) away.
            var a = new float3(0, 1.2f, -.6f);
            var b = new float3(0, 1.6f, -.2f);
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .6f),
                Is.EqualTo(.6f - math.sqrt(.32f)).Within(1e-6f));
            Assert.That(VaultCycle.Penetration(obstacle, new float3(0, 1.4f, -.3f),
                new float3(0, 1.4f, -.3f), .6f), Is.EqualTo(.1f).Within(1e-6f));
        }

        [Test]
        public void TaperedForearmCanMeetATangentPalmWithoutHidingPenetration()
        {
            var obstacle = TestObstacle();
            // Digitless fixture: the fallback palm is shallower than the proximal forearm envelope.
            float forearm = .02f * H, palm = CrawlContact.PalmDepth(body.LeftArm, body, settings);
            Assert.That(palm, Is.LessThan(forearm), "fixture must exercise the distal taper");
            var elbow = new float3(0f, 1f + forearm, .05f);
            var wrist = new float3(0f, 1f + palm, .25f);
            Assert.That(VaultCycle.Penetration(obstacle, elbow, wrist, forearm, palm), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(VaultCycle.Penetration(obstacle, wrist, elbow, palm, forearm), Is.EqualTo(0f).Within(1e-6f));
            Assert.That(VaultCycle.Penetration(obstacle, elbow, wrist, forearm),
                Is.EqualTo(forearm - palm).Within(1e-6f), "a constant-radius wrist cap is incompatible with this tangent palm");
            var intrusion = new float3(0f, .01f, 0f);
            Assert.That(VaultCycle.Penetration(obstacle, elbow - intrusion, wrist - intrusion, forearm, palm),
                Is.EqualTo(.01f).Within(1e-6f), "the tapered envelope must still detect material inside the wall");
        }

        [Test]
        public void TaperedCapsuleKeepsEqualRadiusAndInteriorClosestPointResults()
        {
            var obstacle = TestObstacle(.01f);
            var a = new float3(0f, .5f, -.4f);
            var b = new float3(0f, .5f, .6f);
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .002f, .002f),
                Is.EqualTo(VaultCycle.Penetration(obstacle, a, b, .002f)).Within(1e-6f));
            obstacle = TestObstacle();
            a = new float3(0f, 1.2f, -.6f);
            b = new float3(0f, 1.6f, -.2f);
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .6f, .6f),
                Is.EqualTo(.6f - math.sqrt(.32f)).Within(1e-6f));
            // Corner distance is sqrt(.32 + (.4 sqrt(2) t - .2 sqrt(2))²).
            // Minimize that distance minus the varying radius (.65 - .1 t) analytically.
            float along = -.1f * math.sqrt(.32f / (.32f - .01f));
            float t = (along + .2f * math.sqrt(2f)) / (.4f * math.sqrt(2f));
            float expected = .65f - .1f * t - math.sqrt(.32f + along * along);
            Assert.That(VaultCycle.Penetration(obstacle, a, b, .65f, .55f), Is.EqualTo(expected).Within(1e-6f));
            Assert.That(VaultCycle.Penetration(obstacle, b, a, .55f, .65f), Is.EqualTo(expected).Within(1e-6f));
        }

        [Test]
        public void VaultArmPlaneStaysContinuousWhenUnequalHintsNearlyCancel()
        {
            var axis = new float3(0f, 1f, 0f);
            var from = new float3(1f, .7f, 0f);
            var to = new float3(-1f / 3f, -.2f, .0001f);
            // A raw linear hint cancels near weight .75 and turns the elbow almost 180 degrees.
            // Plane interpolation must instead traverse at most a semicircle at a constant angular rate.
            float reference = VaultCycle.ArmBendReference(from, to, axis, 1f);
            var previous = VaultCycle.ArmBend(from, to, axis, 0f, 1f, reference);
            const int steps = 120;
            for (int k = 1; k <= steps; k++)
            {
                var bend = VaultCycle.ArmBend(from, to, axis, k / (float)steps, 1f, reference);
                Assert.That(math.all(math.isfinite(bend)), Is.True);
                Assert.That(math.length(bend), Is.EqualTo(1f).Within(1e-5f));
                Assert.That(math.dot(bend, axis), Is.EqualTo(0f).Within(1e-5f));
                Assert.That(math.dot(previous, bend), Is.GreaterThanOrEqualTo(math.cos(math.PI / steps) - 1e-5f));
                previous = bend;
            }
            Assert.That(math.distance(previous, math.normalize(new float3(to.x, 0f, to.z))), Is.LessThan(1e-5f));
        }

        [Test]
        public void VaultArmPlaneUsesProjectedEndpointsAndStableDegenerateFallbacks()
        {
            var axis = new float3(0f, 1f, 0f);
            var from = new float3(1f, 0f, 0f);
            var to = new float3(0f, 0f, -1f);
            float reference = VaultCycle.ArmBendReference(from, to, axis, 1f);
            Assert.That(math.distance(VaultCycle.ArmBend(from, to, axis, 0f, 1f, reference), from), Is.LessThan(1e-6f));
            Assert.That(math.distance(VaultCycle.ArmBend(from, to, axis, 1f, 1f, reference), to), Is.LessThan(1e-6f));
            Assert.That(math.distance(VaultCycle.ArmBend(from, to, axis, .4f, 1f, reference),
                VaultCycle.ArmBend(from + axis * 10f, to - axis * 5f, axis, .4f, 1f, reference)), Is.LessThan(1e-5f));
            foreach (float side in new[] { -1f, 1f })
            {
                float oppositeReference = VaultCycle.ArmBendReference(from, -from, axis, side);
                float axialReference = VaultCycle.ArmBendReference(axis, -axis, axis, side);
                var previous = VaultCycle.ArmBend(from, -from, axis, 0f, side, oppositeReference);
                for (int k = 1; k <= 60; k++)
                {
                    float weight = k / 60f;
                    var opposite = VaultCycle.ArmBend(from, -from, axis, weight, side, oppositeReference);
                    var axial = VaultCycle.ArmBend(axis, -axis, axis, weight, side, axialReference);
                    Assert.That(math.all(math.isfinite(axial)), Is.True);
                    Assert.That(math.length(axial), Is.EqualTo(1f).Within(1e-6f));
                    Assert.That(math.dot(axial, axis), Is.EqualTo(0f).Within(1e-6f));
                    Assert.That(math.dot(previous, opposite), Is.GreaterThanOrEqualTo(math.cos(math.PI / 60f) - 1e-5f));
                    previous = opposite;
                }
            }
        }

        [Test]
        public void VaultArmPlaneKeepsItsCapturedBranchAsInputCrossesOpposition()
        {
            var axis = new float3(0f, 1f, 0f);
            var contact = new float3(-1f, 0f, 0f);
            // Regression: raw atan2 changes from +pi to -pi for a tiny change in baseline z.
            // At half weight that changed the elbow plane by 180 degrees despite smooth input.
            const float reference = math.PI;
            foreach (float weight in new[] { .25f, .5f, .75f })
            {
                var previous = VaultCycle.ArmBend(new float3(1f, 0f, -.0001f), contact, axis, weight, 1f, reference);
                for (int k = 1; k <= 100; k++)
                {
                    var baseline = new float3(1f, 0f, math.lerp(-.0001f, .0001f, k / 100f));
                    var bend = VaultCycle.ArmBend(baseline, contact, axis, weight, 1f, reference);
                    Assert.That(math.distance(previous, bend), Is.LessThan(1e-5f), $"elbow-plane branch changed at {k}/100, weight {weight}");
                    previous = bend;
                }
            }
            var from = new float3(1f, 0f, .0001f);
            Assert.That(math.distance(VaultCycle.ArmBend(from, contact, axis, 1f, 1f, math.PI),
                VaultCycle.ArmBend(from, contact, axis, 1f, 1f, -math.PI)), Is.LessThan(1e-5f),
                "approach/return reference changes must preserve the full-contact pose");
        }

        [Test]
        public void ArmedCommandRequiresFinitePositiveGeometryAndHorizontalUnitAxes()
        {
            var command = new UHPAVaultCommand { Armed = 1, Obstacle = TestObstacle() };
            Assert.That(VaultCycle.ValidCommand(command), Is.True);
            command.Obstacle.Depth = float.NaN;
            Assert.That(VaultCycle.ValidCommand(command), Is.False);
            command.Obstacle = TestObstacle();
            command.Obstacle.Into *= 2f;
            Assert.That(VaultCycle.ValidCommand(command), Is.False);
            command.Obstacle = TestObstacle();
            command.Obstacle.Right = command.Obstacle.Into;
            Assert.That(VaultCycle.ValidCommand(command), Is.False);
            command.Obstacle = TestObstacle();
            command.Obstacle.BackFloorHeight = float.PositiveInfinity;
            Assert.That(VaultCycle.ValidCommand(command), Is.False);
            command.Armed = 0;
            Assert.That(VaultCycle.ValidCommand(command), Is.True, "unarmed geometry is ignored");
        }

        [Test]
        public void BallisticTakeoffUsesGravityAndRejectsRiseAboveItsSpeedBudget()
        {
            var obstacle = TestObstacle(.12f * H);
            obstacle.EdgePoint.y = .53f * H;
            obstacle.Height = obstacle.EdgePoint.y;
            float speed = RunSpeed(1.25f);
            Assert.That(VaultCycle.TryTakeoff(obstacle, body, settings, -2f * L, .55f * H,
                speed, .2f, out _, out float vertical, out float gravity), Is.True);
            Assert.That(gravity, Is.EqualTo(settings.Gravity));
            Assert.That(vertical, Is.LessThanOrEqualTo(VaultCycle.MaximumVerticalSpeed(body, settings)));
            obstacle.EdgePoint.y = 10f * H;
            obstacle.Height = obstacle.EdgePoint.y;
            Assert.That(VaultCycle.TryTakeoff(obstacle, body, settings, -2f * L, .55f * H,
                speed, .2f, out _, out _, out _), Is.False, "hand contact cannot lower airborne gravity");
        }

        public struct RunMetrics
        {
            public int Resets, NonFinite, Completed, Missed, Engaged;
            public int PlantFrames, InvalidPlantTimingFrames, PlantedFeetDuringPalmFlight;
            public byte HandUsed;
            public float Duration, ToeOff, HandPlant, HandRelease, Touchdown, ApexClearance, DeltaTime;
            /// <summary>Deepest capsule penetration into the wall (metres): pelvis, thighs, shins, soles, trunk.</summary>
            public float Pelvis, Thigh, Shin, Sole, Trunk;
            public string Where, HipsWhere, KneeWhere, AnkleWhere, TurnWhere;
            public float HipsPeak, KneeStep, KneeTurn, AnkleStep, FeetCrossing, LegRatio, ArmRatio, HipStep, PalmError;
            public float SpeedAfter, HipFlexion;
        }

        private static float SegmentDistanceSq(float3 p, float3 a, float3 b)
        {
            float3 ab = b - a;
            float u = math.saturate(math.dot(p - a, ab) / math.max(math.lengthsq(ab), 1e-10f));
            return math.lengthsq(p - (a + ab * u));
        }

        /// <summary>Run at the given Froude number toward a wall heightFraction H high, thin, on flat floor; arm the
        /// vault once the wall is within the query reach, as the host does.</summary>
        public RunMetrics Run(float heightFraction, float froude = 1.25f, float startFraction = 0f,
            float depthFraction = .12f, float dt = 1f / 60f, bool nativeTraversal = false)
        {
            Assert.That(dt, Is.GreaterThan(0f));
            float speed = RunSpeed(froude), height = heightFraction * H, depth = depthFraction * H;
            float face = 8f * L + startFraction * L;
            var wall = Wall(height, face, depth, 4f * H);
            var obstacle = new UHPAVaultObstacle
            {
                Valid = 1, EdgePoint = new float3(0, height, face), Into = new float3(0, 0, 1), Right = new float3(1, 0, 0),
                TopNormal = new float3(0, 1, 0), Depth = depth, Height = height, FloorHeight = 0f, BackFloorHeight = 0f
            };
            var state = new UHPAGaitState();
            var input = new UHPAGaitInput
            {
                RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0), HasGroundedSample = 1, Grounded = 1,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity, DeltaTime = dt
            };
            GaitCycle.Initialize(ref state, body, settings, input);
            var m = new RunMetrics { FeetCrossing = float.MinValue, Where = "", DeltaTime = dt };
            float z = 0f, v = 0f;
            float3 previousHip = default, hipVelocity = default;
            var previousKnee = new float3[2]; var previousBend = new float3[2]; var previousAnkle = new float3[2];
            bool tracked = false, armed = false;
            float footLength = settings.FootLengthHeightFraction * H;
            int frames = Mathf.CeilToInt(((face + 6f * L) / speed + 2f) / dt);
            for (int frame = 0; frame < frames; frame++)
            {
                // Speed up over 1 s, then run at constant speed (the host keeps its momentum through the vault).
                v = math.min(speed, v + speed * dt);
                z += v * dt;
                input.RootPosition = new float3(0, 0, z);
                input.GroundPoint = input.RootPosition;
                input.ActualVelocity = new float3(0, 0, v);
                float distance = face - z;
                if (!armed && m.Completed == 0 && distance < Capsule + VaultCycle.Lookahead(body, settings, v)) armed = true;
                input.Vault = new UHPAVaultCommand { Armed = (byte)(armed ? 1 : 0), Obstacle = obstacle };
                GaitCycle.Step(ref state, body, settings, input, out var output, nativeTraversal);
                if (output.Vault.Completed > m.Completed) { m.Completed = output.Vault.Completed; armed = false; }
                m.Missed = output.Vault.Missed;
                bool active = output.Vault.Phase == UHPAVaultPhase.Takeoff || output.Vault.Phase == UHPAVaultPhase.Flight
                    || output.Vault.Phase == UHPAVaultPhase.Landing;
                if (active && m.Engaged == 0)
                {
                    m.Engaged = 1;
                    m.Duration = output.Vault.Duration;
                    m.ToeOff = output.Vault.ToeOff;
                    m.HandPlant = output.Vault.HandPlant;
                    m.HandRelease = output.Vault.HandRelease;
                    m.Touchdown = output.Vault.Touchdown;
                    m.HandUsed = output.Vault.HandUsed;
                    Debug.Log($"[Plan] L {L} H {H} hips {body.HipsReference.y} p {state.Vault.StartDepth} toe {state.Vault.ToeOff} cross {state.Vault.CrossStart}..{state.Vault.CrossEnd} apex {state.Vault.Apex} plant {state.Vault.HandPlant}..{state.Vault.HandRelease}");
                }
                bool palmPlanted = output.Mantle.LeftPalmPlanted != 0 || output.Mantle.RightPalmPlanted != 0;
                if (palmPlanted)
                {
                    m.PlantFrames++;
                    if (!active || output.Vault.Seconds <= output.Vault.ToeOff || output.Vault.Seconds >= output.Vault.Touchdown)
                        m.InvalidPlantTimingFrames++;
                    if (output.Vault.Phase == UHPAVaultPhase.Flight && (output.LeftFoot.Planted != 0 || output.RightFoot.Planted != 0))
                        m.PlantedFeetDuringPalmFlight++;
                }
                quaternion pelvisWorld = math.mul(input.RootRotation, output.PelvisRotation);
                float3 hips = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot);
                bool watched = active || output.Vault.Blend > 0f;
                if (tracked && watched)
                {
                    float3 velocity = (hips - previousHip) / dt;
                    float accel = math.length(velocity - hipVelocity) / dt / settings.Gravity;
                    if (accel > m.HipsPeak) { m.HipsPeak = accel; m.HipsWhere = $"t {output.Vault.Seconds:F3} {output.Vault.Phase} blend {output.Vault.Blend:F2} dv {velocity - hipVelocity}"; }
                    m.HipStep = math.max(m.HipStep, math.distance(hips, previousHip) / L);
                    hipVelocity = velocity;
                }
                else if (tracked) hipVelocity = (hips - previousHip) / dt;
                previousHip = hips;
                if (active)
                {
                    float d = hips.z - face;
                    if (d >= 0f && d <= depth) m.ApexClearance = math.max(m.ApexClearance, hips.y - height);
                }
                string where = $"t {output.Vault.Seconds:F3} {output.Vault.Phase} blend {output.Vault.Blend:F2}";
                void Track(ref float worst, float value, string part)
                {
                    if (value > worst) { worst = value; if (value > 0f) m.Where = part + " " + where; }
                }
                // Capsules against the wall (the test rig has no IK: the knee as the leg IK places it).
                Track(ref m.Pelvis, VaultCycle.Penetration(obstacle, hips, hips, settings.VaultPelvisRadiusFraction * H), "pelvis");
                quaternion torso = math.mul(quaternion.RotateY(output.TorsoCounterYawRadians), quaternion.RotateX(output.TorsoLeanRadians));
                float3 spine = input.RootPosition + math.mul(input.RootRotation, body.HipsReference + output.PelvisOffsetInRoot
                    + math.rotate(output.PelvisRotation, body.SpineReference - body.HipsReference));
                float3 shoulder = input.RootPosition + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, body.LeftArm,
                    body.HipsReference + output.PelvisOffsetInRoot, output.PelvisRotation, torso));
                Track(ref m.Trunk, math.max(VaultCycle.Penetration(obstacle, hips, spine, .07f * H), VaultCycle.Penetration(obstacle, spine, shoulder, .07f * H)), "trunk");
                for (int side = 0; side < 2; side++)
                {
                    bool left = side == 0;
                    var foot = left ? output.LeftFoot : output.RightFoot;
                    var leg = left ? body.LeftLeg : body.RightLeg;
                    float3 hip = hips + math.mul(pelvisWorld, leg.UpperReference - body.HipsReference);
                    float3 forward = math.rotate(input.RootRotation, new float3(0, 0, 1));
                    quaternion legPlane = output.Vault.Blend > 0f
                        ? VaultCycle.HurdleLegRotation(state.Vault, body, leg, pelvisWorld, state.Vault.Seconds) : pelvisWorld;
                    float3 bend = math.normalizesafe(math.lerp(forward, MantleCycle.KneeBend(leg, foot.Position - hip, legPlane),
                        math.saturate(output.Mantle.KneeHingeWeight)), forward);
                    float3 knee = MantleCycle.KneePoint(leg, hip, foot.Position, bend);
                    Track(ref m.Thigh, VaultCycle.Penetration(obstacle, hip, knee, settings.VaultThighRadiusFraction * H), left ? "L thigh" : "R thigh");
                    Track(ref m.Shin, VaultCycle.Penetration(obstacle, knee, foot.Position, settings.VaultShinRadiusFraction * H), left ? "L shin" : "R shin");
                    quaternion sole = math.mul(foot.Rotation, math.inverse(leg.EndRotationInRoot));
                    for (int point = 0; point < 4; point++)
                    {
                        float3 p = foot.Position + math.mul(sole, FootClearance.SoleOffset(leg, footLength, point));
                        Track(ref m.Sole, VaultCycle.Penetration(obstacle, p, p, 0f), left ? "L sole" : "R sole");
                    }
                    {
                        float3 reach = math.normalizesafe(foot.Position - hip);
                        float3 plane = math.normalizesafe(knee - hip - reach * math.dot(knee - hip, reach));
                        if (tracked && watched)
                        {
                            string at = (left ? "L " : "R ") + where;
                            float ks = math.distance(knee, previousKnee[side]) / L, ast = math.distance(foot.Position, previousAnkle[side]) / L;
                            float kt = math.degrees(math.acos(math.clamp(math.dot(plane, previousBend[side]), -1f, 1f)));
                            if (ks > m.KneeStep) { m.KneeStep = ks; m.KneeWhere = at; }
                            if (ast > m.AnkleStep) { m.AnkleStep = ast; m.AnkleWhere = at + $" from {previousAnkle[side]} to {foot.Position}"; }
                            if (kt > m.KneeTurn) { m.KneeTurn = kt; m.TurnWhere = at; }
                        }
                        previousKnee[side] = knee; previousAnkle[side] = foot.Position; previousBend[side] = plane;
                        if (active)
                        {
                            m.LegRatio = math.max(m.LegRatio, math.distance(hip, foot.Position) / leg.Reach);
                            m.HipFlexion = math.max(m.HipFlexion, MantleCycle.HipFlexion(leg, knee - hip, pelvisWorld));
                        }
                    }
                    var arm = left ? body.LeftArm : body.RightArm;
                    float weight = left ? output.Mantle.LeftPalmWeight : output.Mantle.RightPalmWeight;
                    if (active && weight > .999f)
                    {
                        float3 palm = left ? output.Mantle.LeftPalm : output.Mantle.RightPalm;
                        float3 wrist = palm + output.Mantle.PalmNormal * CrawlContact.PalmDepth(arm, body, settings);
                        float3 armShoulder = input.RootPosition + math.mul(input.RootRotation, MantleCycle.ShoulderInRoot(body, arm,
                            body.HipsReference + output.PelvisOffsetInRoot, output.PelvisRotation, torso));
                        m.ArmRatio = math.max(m.ArmRatio, math.distance(armShoulder, wrist) / CrawlBodySolver.MaximumArmDistance(arm));
                        // Full IK weight also covers the approach arc; only a declared contact must be on top.
                        bool planted = left ? output.Mantle.LeftPalmPlanted != 0 : output.Mantle.RightPalmPlanted != 0;
                        if (planted) m.PalmError = math.max(m.PalmError, math.abs(palm.y - height));
                    }
                }
                if (watched)
                {
                    float3 right = math.rotate(input.RootRotation, new float3(1, 0, 0));
                    m.FeetCrossing = math.max(m.FeetCrossing, math.dot(output.LeftFoot.Position - output.RightFoot.Position, right) / L);
                }
                tracked = true;
            }
            m.Resets = state.ResetCount;
            m.NonFinite = state.NonFiniteInputCount;
            m.SpeedAfter = math.length(state.SmoothedVelocity);
            Debug.Log($"[Vault] wall {heightFraction:F3} H, Fr {froude}, dt {dt:F5} s, L {L:F3}: engaged {m.Engaged} done {m.Completed} missed {m.Missed} hand {m.HandUsed}, planted frames {m.PlantFrames}, invalid plant timing {m.InvalidPlantTimingFrames}, grounded feet during palm flight {m.PlantedFeetDuringPalmFlight}, T {m.Duration:F2} s (toe-off {m.ToeOff:F3}, plant {m.HandPlant:F3}..{m.HandRelease:F3}, touchdown {m.Touchdown:F2}), hips over top {m.ApexClearance / L:F2} L; penetration pelvis {m.Pelvis / L:F3} thigh {m.Thigh / L:F3} shin {m.Shin / L:F3} sole {m.Sole / L:F3} trunk {m.Trunk / L:F3} L ({m.Where}); hips peak {m.HipsPeak:F1} g, hip step {m.HipStep:F3} L, knee step {m.KneeStep:F3} L, ankle step {m.AnkleStep:F3} L, knee turn {m.KneeTurn:F0} deg, hip flexion {m.HipFlexion:F1} deg, feet crossing {m.FeetCrossing:F2} L, leg {m.LegRatio:F3}, arm {m.ArmRatio:F3}, palm err {m.PalmError / L:F4} L, resets {m.Resets}\n hips@ {m.HipsWhere}\n knee@ {m.KneeWhere}\n ankle@ {m.AnkleWhere}\n turn@ {m.TurnWhere}");
            return m;
        }

        private static void AssertHandContact(in RunMetrics m)
        {
            Assert.That(m.HandUsed, Is.EqualTo(1), "speed vault must use its plant hand");
            Assert.That(m.PlantFrames, Is.GreaterThan(0), "planned hand contact never became planted");
            Assert.That(m.HandPlant, Is.GreaterThan(m.ToeOff), "palm must plant after takeoff");
            Assert.That(m.HandPlant, Is.LessThan(m.Touchdown), "palm plants after landing");
            Assert.That(m.HandRelease, Is.GreaterThan(m.HandPlant), "empty hand support interval");
            Assert.That(m.HandRelease, Is.LessThan(m.Touchdown), "palm remains planted through landing");
            Assert.That(m.InvalidPlantTimingFrames, Is.Zero, "declared palm contact outside unsupported flight");
            Assert.That(m.PlantedFeetDuringPalmFlight, Is.Zero, "a foot remains planted during the palm-supported flight");
        }

        [TestCase(.285f)]
        [TestCase(.53f)]
        [TestCase(.65f)]
        public void RunningBodyVaultsAThinWallCleanly(float heightFraction)
        {
            var m = Run(heightFraction);
            Assert.That(m.Engaged, Is.EqualTo(1), "no takeoff");
            Assert.That(m.Completed, Is.EqualTo(1), "vault not finished");
            Assert.That(m.Missed, Is.Zero, "missed");
            Assert.That(m.Resets, Is.Zero, "gait reset");
            Assert.That(m.NonFinite, Is.Zero, "non-finite output");
            if (heightFraction * H <= VaultCycle.HurdleHeightLimit(body, settings))
            {
                Assert.That(m.HandUsed, Is.Zero, "low hurdle must not use a palm");
                Assert.That(m.PlantFrames, Is.Zero, "low hurdle must not plant a palm");
            }
            else AssertHandContact(m);
            float tolerance = .005f * L;
            Assert.That(m.Pelvis, Is.LessThanOrEqualTo(tolerance), "pelvis in the wall " + m.Where);
            Assert.That(m.Thigh, Is.LessThanOrEqualTo(tolerance), "thigh in the wall " + m.Where);
            Assert.That(m.Shin, Is.LessThanOrEqualTo(tolerance), "shin in the wall " + m.Where);
            Assert.That(m.Sole, Is.LessThanOrEqualTo(tolerance), "sole in the wall " + m.Where);
            Assert.That(m.Trunk, Is.LessThanOrEqualTo(tolerance), "trunk in the wall " + m.Where);
            // Smooth: no pops of the knee, its bend direction or the ankle target (the mantle's bounds), the feet
            // never cross, hips acceleration well under the jump's (23-35 g at its takeoff and landing).
            Assert.That(m.KneeStep, Is.LessThan(.3f), "knee pops");
            Assert.That(m.AnkleStep, Is.LessThan(.3f), "ankle target jumps");
            Assert.That(m.KneeTurn, Is.LessThan(30f), "knee flips");
            Assert.That(m.FeetCrossing, Is.LessThan(0f), "feet cross");
            Assert.That(m.HipsPeak, Is.LessThan(23f), "hips acceleration peak");
            Assert.That(m.LegRatio, Is.LessThanOrEqualTo(1f), "leg overstretched");
            Assert.That(m.HipFlexion, Is.LessThanOrEqualTo(120f), "hip flexion exceeds the task limit");
            Assert.That(m.ArmRatio, Is.LessThanOrEqualTo(1f), "planted arm overstretched");
            Assert.That(m.PalmError, Is.LessThan(.01f * L), "palm off the top while planted");
            // Momentum kept: the gait runs on at the controller's speed.
            Assert.That(m.SpeedAfter, Is.GreaterThan(.95f * RunSpeed(1.25f)), "speed lost");
        }

        [Test]
        public void NativeHurdleKeepsHandFreeClearanceAndContinuousKnees()
        {
            UHPATraversalPlanner.Warmup();
            var m = Run(.285f, nativeTraversal: true);
            Assert.That(m.Completed, Is.EqualTo(1));
            Assert.That(m.HandUsed, Is.Zero);
            Assert.That(m.PlantFrames, Is.Zero);
            Assert.That(m.Resets, Is.Zero);
            Assert.That(m.NonFinite, Is.Zero);
            Assert.That(m.KneeTurn, Is.LessThan(30f));
            Assert.That(math.max(m.Shin, math.max(m.Thigh, m.Sole)), Is.LessThanOrEqualTo(.005f * L));
        }

        [Test]
        public void EveryApproachPhaseFindsATakeoff()
        {
            // The wall a quarter, half and three quarters of a step further: the gait picks another touchdown.
            for (int k = 1; k <= 3; k++)
            {
                var m = Run(.53f, 1.25f, k * .25f);
                Assert.That(m.Completed, Is.EqualTo(1), $"offset {k}: vault not finished");
                Assert.That(m.Resets, Is.Zero, $"offset {k}: gait reset");
                AssertHandContact(m);
                Assert.That(math.max(m.Thigh, math.max(m.Shin, m.Pelvis)), Is.LessThanOrEqualTo(.005f * L), $"offset {k}: in the wall {m.Where}");
                Assert.That(m.KneeTurn, Is.LessThan(30f), $"offset {k}: knee flips {m.TurnWhere}");
                Assert.That(m.HipsPeak, Is.LessThan(23f), $"offset {k}: hips acceleration peak {m.HipsWhere}");
                Assert.That(m.FeetCrossing, Is.LessThan(0f), $"offset {k}: feet cross");
                Assert.That(m.HipFlexion, Is.LessThanOrEqualTo(120f), $"offset {k}: hip flexion exceeds the task limit");
            }
        }

        [TestCase(.75f, 1f / 60f)]
        [TestCase(1.5f, 1f / 60f)]
        [TestCase(1f, 1f / 30f)]
        [TestCase(1f, 1f / 120f)]
        public void HipWallVaultPreservesContactAndClearanceAcrossBodyScaleAndRate(float scale, float dt)
        {
            float referenceHeight = H, referenceLeg = L;
            // HumanoidTestRig(scale) varies imported scale while retaining world dimensions. Scale the
            // completed skeleton instead, then rebind so the binding's cached Height is measured again.
            baked.Dispose();
            baked = null;
            rig.Root.transform.localScale *= scale;
            Assert.That(RigBinder.TryBind(rig.Root.transform, rig.Definition, out var binding, out _), Is.True);
            baked = UHPARigData.Bake(HumanoidMeasurements.Capture(binding));
            body = baked.Body;
            Assert.That(H, Is.EqualTo(referenceHeight * scale).Within(1e-4f), "body height did not scale");
            Assert.That(L, Is.EqualTo(referenceLeg * scale).Within(1e-4f), "leg reach did not scale");

            var m = Run(.53f, dt: dt);
            Assert.That(m.Engaged, Is.EqualTo(1), "no takeoff");
            Assert.That(m.Completed, Is.EqualTo(1), "vault not finished");
            Assert.That(m.Missed, Is.Zero, "missed");
            Assert.That(m.Resets, Is.Zero, "gait reset");
            Assert.That(m.NonFinite, Is.Zero, "non-finite output");
            AssertHandContact(m);
            float penetration = math.max(math.max(m.Pelvis, m.Thigh), math.max(m.Shin, math.max(m.Sole, m.Trunk)));
            Assert.That(penetration, Is.LessThanOrEqualTo(.005f * L), "body penetrates wall " + m.Where);
            Assert.That(m.HipFlexion, Is.LessThanOrEqualTo(120f), "hip flexion exceeds the task limit");
            Assert.That(m.PalmError, Is.LessThan(.01f * L), "palm off the top while planted");
        }
    }
}
