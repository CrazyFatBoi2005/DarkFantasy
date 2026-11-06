using System;
using UHPA.Anatomy;
using UHPA.Animation;
using UHPA.Body;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using UHPA.Gait;
using UHPA.Locomotion;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace UHPA.Playground.Performance
{
    public enum PerformancePipeline { New, Legacy }
    public enum PerformanceSpeedMode { Comparison, Target }

    public sealed class PerformanceBenchBody : MonoBehaviour
    {
        private static readonly ProfilerMarker LegacyStep = new ProfilerMarker("UHPA.Legacy.Step");
        private RigBinding rig;
        private LabCharacterMotor motor;
        private CharacterController capsule;
        private HumanoidLocomotionDriver legacy;
        private LabPhysicsSupportQuery legacyQuery;
        private UHPAGaitMotionSource source;
        private Vector3 center;
        private Quaternion plane;
        private float radius, speed, phase;
        private double elapsed;
        private bool running;
        private LabMotionSample motion;
        public UHPACharacter Character { get; private set; }
        public int StepsEvaluated { get; private set; }
        public int LegacyFailureCount { get; private set; }
        public string LastLegacyFailure { get; private set; }
        public int QueryOwner { get; private set; }
        public int LeftSlot { get; private set; }
        public int RightSlot { get; private set; }
        public int EvaluationCount => Character != null ? Character.Diagnostics.EvaluationCount : StepsEvaluated;

        public void Initialize(LabRigFixture fixture, UHPAGaitProfile gait, HumanoidGaitProfile oldGait,
            DamageRiskMatrix matrix, PerformancePipeline pipeline, Vector3 origin, Quaternion surface,
            int mode, float startPhase, UHPASurfaceQueryBatch batch, PerformanceSpeedMode speedMode)
        {
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            foreach (var collider in GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            foreach (var rb in GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.detectCollisions = false; }
            if (!RigBinder.TryBind(transform.Find("Visual"), fixture.Profile, out rig, out _))
                throw new InvalidOperationException("Performance fixture binding failed: " + fixture.Name);
            float leg = HumanoidMeasurements.Capture(rig).MinimumLegReach;
            var settings = gait == null ? UHPAGaitSettings.Default : gait.Capture();
            running = mode == 1;
            speed = ResolveSpeed(mode, speedMode, settings.Gravity, leg);
            radius = 6 * leg; center = origin; plane = surface; phase = startPhase;
            transform.SetPositionAndRotation(Target(0), Facing(0));
            capsule = gameObject.AddComponent<CharacterController>();
            capsule.enabled = false;
            capsule.height = rig.Height * 1.1f; capsule.radius = rig.Height * .15f;
            capsule.center = Vector3.up * capsule.height * .5f;
            capsule.skinWidth = rig.Height * .005f; capsule.minMoveDistance = 0;
            capsule.stepOffset = rig.Height * .1f; capsule.enabled = true;
            motor = gameObject.AddComponent<LabCharacterMotor>();
            motor.ResetMotion();
            motion = new LabMotionSample(transform.position, Vector3.zero, Vector3.zero, true, null,
                transform.position - Vector3.up * .01f, plane * Vector3.up);
            if (pipeline == PerformancePipeline.New)
            {
                var visual = rig.Root.gameObject;
                visual.SetActive(false);
                Character = visual.AddComponent<UHPACharacter>();
                Character.Initialize(fixture.Profile); Character.AutomaticUpdate = false;
                visual.SetActive(true);
                if (Character.Graph == null) throw new InvalidOperationException("Performance graph binding failed: " + fixture.Name);
                source = new UHPAGaitMotionSource(Character.RigData, settings);
                Character.SetMotionSource(source);
                // Keep GameTime: manual Evaluate would move animation work into this call site.
                QueryOwner = batch.RegisterOwner(GetComponentsInChildren<Collider>(true));
            }
            else
            {
                UnityEngine.Physics.SyncTransforms();
                legacyQuery = new LabPhysicsSupportQuery(transform);
                legacy = new HumanoidLocomotionDriver(rig, oldGait == null ? GaitSettings.Neutral : oldGait.Capture(),
                    LegacyInput(), matrix.Limits == null ? (UHPA.Diagnostics.RigQualitySnapshot?)null : matrix.Limits.Capture(),
                    legacyQuery, null, new SurfaceContactPolicy(10, .5f));
            }
        }

        public static float ResolveSpeed(int mode, PerformanceSpeedMode speedMode, float gravity, float legReach)
        {
            if (mode == 2) return 0;
            return speedMode == PerformanceSpeedMode.Comparison
                ? legReach * (mode == 1 ? 1.4f : .6f)
                : Mathf.Sqrt((mode == 1 ? .8f : .2f) * gravity * legReach);
        }

        private float Angle(double seconds) => phase + (float)((seconds * speed / radius) % (2 * Math.PI));
        private Vector3 Target(double seconds)
        {
            float a = Angle(seconds);
            return center + plane * new Vector3(radius * Mathf.Cos(a), 0, radius * Mathf.Sin(a));
        }
        private Quaternion Facing(double seconds)
        {
            float a = Angle(seconds);
            var tangent = plane * new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
            return Quaternion.LookRotation(Vector3.ProjectOnPlane(tangent, Vector3.up), Vector3.up);
        }
        public void Move(float dt)
        {
            elapsed += dt;
            var target = Target(elapsed);
            motion = motor.Step(new LabMotionCommand((target - transform.position) / dt,
                Mathf.DeltaAngle(transform.eulerAngles.y, Facing(elapsed).eulerAngles.y) / dt), dt);
        }
        public void IgnoreCollisionWith(PerformanceBenchBody other) => UnityEngine.Physics.IgnoreCollision(capsule, other.capsule);

        public void Collect(UHPASurfaceQueryBatch batch)
        {
            // The last planned landing plane is enough on these static planar surfaces.
            var left = source.State.Initialized != 0 ? (Vector3)source.Output.LeftFoot.ContactPosition : rig[BoneRole.LeftFoot].position;
            var right = source.State.Initialized != 0 ? (Vector3)source.Output.RightFoot.ContactPosition : rig[BoneRole.RightFoot].position;
            LeftSlot = batch.Add(QueryOwner, Probe(left));
            RightSlot = batch.Add(QueryOwner, Probe(right));
        }
        private SupportProbeRequest Probe(Vector3 candidate) => new SupportProbeRequest(
            rig[BoneRole.Hips].position, candidate, rig.Root.rotation, Vector3.zero, Vector3.up,
            rig.Height, rig.Height, 0, rig.Height * 3, 10);

        public void Feed(UHPASurfaceQueryBatch batch, float dt)
        {
            if (Character != null)
            {
                var left = batch.GetResult(LeftSlot); var right = batch.GetResult(RightSlot);
                if (!left.Succeeded || !right.Succeeded) throw new InvalidOperationException("Bench support query failed: " + left.Failure + "/" + right.Failure);
                source.SetInput(new UHPAGaitInput
                {
                    RootPosition = rig.Root.position, RootRotation = rig.Root.rotation,
                    ActualVelocity = motion.Velocity, YawRate = math.radians(motion.YawRate),
                    GroundPoint = motion.GroundPoint, GroundNormal = plane * Vector3.up,
                    HasGroundedSample = 1, Grounded = (byte)(motion.Grounded ? 1 : 0), Running = (byte)(running ? 1 : 0),
                    SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                    LeftGroundHit = new UHPAGroundHit { Point = left.Hit.Point, Normal = left.Hit.Normal, Valid = 1 },
                    RightGroundHit = new UHPAGroundHit { Point = right.Hit.Point, Normal = right.Hit.Normal, Valid = 1 }
                });
                Character.Tick(dt);
                if (source.Output.NonFiniteInputCount != 0) throw new InvalidOperationException("Bench non-finite gait input.");
            }
            else
            {
                using (LegacyStep.Auto())
                {
                    var result = legacy.Step(LegacyInput(), dt);
                    if (result.Failed)
                    {
                        LegacyFailureCount++;
                        LastLegacyFailure = result.Reason;
                    }
                }
            }
            StepsEvaluated++;
        }
        private HumanoidMotionInput LegacyInput() => new HumanoidMotionInput(new Pose(rig.Root.position, rig.Root.rotation),
            motion.Velocity, motion.YawRate, new Pose(motion.GroundPoint, Quaternion.FromToRotation(Vector3.up, plane * Vector3.up)),
            plane * Vector3.up, new BodyState(LimbAvailability.All, HandMask.None, 0), running);
        private void OnDestroy() { legacy?.Dispose(); legacyQuery?.Dispose(); }
    }
}
