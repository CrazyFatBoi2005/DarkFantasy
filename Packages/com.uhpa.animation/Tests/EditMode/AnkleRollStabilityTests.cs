using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using UnityEngine;
using GaitMath = UHPA.Gait.GaitMath;

namespace UHPA.Tests
{
    public sealed class AnkleRollStabilityTests
    {
        private static readonly MethodInfo UpdateRoll = typeof(GaitCycle).GetMethod("UpdateRoll", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly MethodInfo FootOutput = typeof(GaitCycle).GetMethod("FootOutput", BindingFlags.NonPublic | BindingFlags.Static);

        // Zombie measurements in the station-10 N capture: long thigh/short shin and calibrated toe lever.
        // This fixture retains those proportions without depending on a playground asset or bone names.
        private static void ConfigureAsymmetricLegs(HumanoidTestRig rig)
        {
            rig.Root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (bool left in new[] { true, false })
            {
                var upper = rig.Binding[left ? BoneRole.LeftUpperLeg : BoneRole.RightUpperLeg];
                var lower = rig.Binding[left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg];
                var foot = rig.Binding[left ? BoneRole.LeftFoot : BoneRole.RightFoot];
                upper.SetPositionAndRotation(new Vector3(left ? -.15f : .15f, 1f, 0f), Quaternion.identity);
                lower.SetPositionAndRotation(upper.position + Vector3.down * .324180573f, Quaternion.identity);
                foot.SetPositionAndRotation(lower.position + Vector3.down * .139101475f, Quaternion.identity);
            }
            rig.Definition.Configure(rig.Definition.Bones.Select(bone =>
            {
                var copy = bone.WithAxes(bone.PrimaryAxis, rig.Binding[bone.Role].InverseTransformDirection(Vector3.forward));
                if (bone.Role != BoneRole.LeftFoot && bone.Role != BoneRole.RightFoot) return copy;
                return copy.WithSupportOffset(Vector3.down * .0604657f).WithSolePoints(new[]
                {
                    new Vector3(.04187404f, -.06046551f, -.09932467f),
                    new Vector3(-.01020393f, -.06046547f, .1853543f),
                    new Vector3(.1021966f, -.0604655f, .1853543f),
                    new Vector3(-.1250666f, -.0604655f, .1853543f)
                });
            }), "measured-asymmetric-roll-regression");
        }

        private static UHPAFootGaitState Foot(in UHPALimbData leg) => new UHPAFootGaitState
        {
            Planted = 1, Phase = .65f, Normal = new float3(0, 1, 0),
            ContactRotation = leg.EndRotationInRoot,
            Pivots = new UHPAFootPivotOverride
            {
                HasValue = 1,
                HeelOffsetInRoot = leg.SoleHeelOffsetInRoot - (leg.ContactReference - leg.EndReference),
                ToeOffsetInRoot = leg.SoleToeOffsetInRoot - (leg.ContactReference - leg.EndReference)
            }
        };

        private static UHPAGaitState State() => new UHPAGaitState
        {
            Mode = UHPAGaitMode.Walk, Transition = UHPAGaitTransition.Moving,
            DutyFactor = .7f, PelvisRotation = quaternion.identity
        };

        private static UHPAGaitInput Input(in UHPABodyData body, float3 hip, float dt) => new UHPAGaitInput
        {
            RootPosition = hip - body.LeftLeg.UpperReference,
            RootRotation = quaternion.identity, GroundNormal = new float3(0, 1, 0), DeltaTime = dt
        };

        private static void Advance(ref UHPAFootGaitState foot, in UHPABodyData body, in UHPAGaitSettings settings,
            in UHPAGaitState state, in UHPAGaitInput input)
        {
            object[] args = { foot, body.LeftLeg, state, body, settings, input, input.DeltaTime };
            UpdateRoll.Invoke(null, args);
            foot = (UHPAFootGaitState)args[0];
        }

        private static UHPAFootGaitOutput Output(in UHPAFootGaitState foot, in UHPABodyData body, in UHPAGaitSettings settings)
            => (UHPAFootGaitOutput)FootOutput.Invoke(null, new object[] { foot, body.LeftLeg, body, settings, default(UHPAGroundHit), false });

        [Test]
        public void LongToeAndShortShinKeepFeasibleFlatSupportWithoutRollFeedback()
        {
            using (var rig = new HumanoidTestRig())
            {
                ConfigureAsymmetricLegs(rig);
                using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                {
                    var body = baked.Body;
                    var settings = UHPAGaitSettings.Default;
                    var state = State();
                    var foot = Foot(body.LeftLeg);
                    float l = body.MinimumLegReach;
                    float previousRoll = foot.RollRadians;
                    int phaseViolations = 0;
                    // Measured stance depths around the old f271 pop. The pelvis remains reachable,
                    // while raising this long-footed, short-shinned leg's heel makes its ankle worse.
                    foreach (float depth in new[] { .302f, .322f, .340f, .359f })
                    {
                        float3 hip = new float3(0, 1.06f, depth) * l;
                        var input = Input(body, hip, 1f / 60f);
                        var phaseFoot = foot;
                        phaseFoot.RollRadians = GaitMath.Roll(phaseFoot.Phase, state.DutyFactor, true, 0, false, settings, out phaseFoot.Pivot);
                        var phaseOutput = Output(phaseFoot, body, settings);
                        if (math.degrees(GaitMath.AnkleDorsiflexion(body.LeftLeg, hip, phaseOutput.Position, phaseOutput.Rotation)) > settings.AnkleDorsiflexionDegrees)
                            phaseViolations++;
                        Advance(ref foot, body, settings, state, input);
                        var output = Output(foot, body, settings);
                        Assert.That(math.abs(foot.RollRadians - previousRoll), Is.LessThanOrEqualTo(math.radians(settings.RollRateDegrees) * input.DeltaTime + 1e-5f));
                        Assert.That(math.degrees(GaitMath.AnkleDorsiflexion(body.LeftLeg, hip, output.Position, output.Rotation)), Is.LessThanOrEqualTo(settings.AnkleDorsiflexionDegrees + .01f));
                        Assert.That(math.distance(hip, output.Position), Is.LessThanOrEqualTo(body.LeftLeg.Reach + 1e-5f));
                        Assert.That(FootClearance.MinimumHeight(output.Position, output.Rotation, body.LeftLeg,
                            settings.FootLengthHeightFraction * body.Height, float3.zero, new float3(0, 1, 0)), Is.GreaterThanOrEqualTo(-1e-6f));
                        previousRoll = foot.RollRadians;
                    }
                    Assert.That(phaseViolations, Is.GreaterThan(0), "fixture must exercise a phase roll that creates an anatomical violation");
                }
            }
        }

        [Test]
        public void AChangedAnkleBoundCannotBypassTheExistingCatchUpRate()
        {
            using (var rig = new HumanoidTestRig())
            {
                ConfigureAsymmetricLegs(rig);
                using (var baked = UHPARigData.Bake(HumanoidMeasurements.Capture(rig.Binding)))
                {
                    var body = baked.Body;
                    var settings = UHPAGaitSettings.Default;
                    var foot = Foot(body.LeftLeg);
                    foot.Phase = .35f;
                    foot.RollBoundValid = 1;
                    foot.RollBound = math.PI;
                    var input = Input(body, new float3(0, .8f, .4f) * body.MinimumLegReach, 1f / 240f);
                    Advance(ref foot, body, settings, State(), input);
                    Assert.That(math.abs(foot.RollRadians), Is.LessThanOrEqualTo(3f * math.radians(settings.RollRateDegrees) * input.DeltaTime + 1e-5f));
                    Assert.That(foot.RollRadians, Is.LessThan(0f), "fixture must exercise the anatomical catch-up branch");
                }
            }
        }
    }
}
