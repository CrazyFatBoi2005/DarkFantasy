using System;
using System.Linq;
using UHPA.Anatomy;
using UHPA.Body;
using UHPA.Locomotion;
using UHPA.Physics;
using UHPA.Poses;
using UHPA.Recovery;
using UHPA.Transitions;
using UHPA.Contacts;
using UHPA.Diagnostics;
using UnityEngine;
namespace UHPA.Playground
{
    public enum LabRootOwner
    {
        None, Controller, Physics, Recovery
    }
    public sealed class LabBodyCoordinator : MonoBehaviour
    {
        [SerializeField] private bool automatic = true;
        [SerializeField, Tooltip("Game-side permission; failure injection for recovery tests.")] private bool recoveryAllowed = true;
        [SerializeField, Tooltip("Failure injection for blocked recovery.")] private bool spaceClear = true;
        [SerializeField, Min(.1f)] private float recoverySeconds = 1.2f;
        [SerializeField, Tooltip("Maximum crawl speed as fraction of body height per second.")] private float crawlSpeedFraction = .15f;
        [SerializeField, Tooltip("Settled pelvis speed threshold relative to body height.")] private float settledSpeedFraction = .25f;
        [SerializeField, Tooltip("Continuous stable interval before handing a physical body to recovery.")] private float settledHoldSeconds = .2f;
        private LabCharacterMotor motor; private CharacterController capsule; private LabHandInventory inventory; private PhysicsPoseBridge physical; private DamageTransitionController transition; private RecoveryPoseDriver recovery; private RecoveryPlan plan; private CrawlProbeDriver crawl;
        private RigQualitySnapshot quality;
        private LabPhysicsClock physicsClock;
        private bool ownsCapsule, ownsMotor, ownsInventory;
        private int ownedCleanupFrame = -1;
        private RigBinding rig; private bool initialized, previousMotorEnabled, previousCapsuleEnabled; private float originalHeight, originalRadius, originalStep, originalSkin, originalMinMove; private Vector3 originalCenter; private Pose initialActor; private BodyPose initialBody;
        private Animator[] animators; private bool[] animatorEnabled; private HandReleaseAck? pendingAck; private float fallTime, settledTime; private Vector3 previousPhysicalHips; private ulong recoveryAction;
        public bool Automatic
        {
            get => automatic; set => automatic = value;
        }
        public bool RecoveryAllowed
        {
            get => recoveryAllowed; set => recoveryAllowed = value;
        }
        public bool SpaceClear
        {
            get => spaceClear; set => spaceClear = value;
        }
        public Vector3 DesiredVelocity
        {
            get; set;
        }
        public LabRootOwner Owner
        {
            get; private set;
        }
        public RigBinding Rig => rig;
        public RigQualitySnapshot Quality => quality;
        public BodyState State => transition != null ? transition.State : default;
        public TransitionMode Mode => transition != null ? transition.Mode : TransitionMode.Normal;
        public string LastFailure
        {
            get; private set;
        }
        public float ContactError
        {
            get; private set;
        }
        public float StandingViewForward
        {
            get; private set;
        }
        public float LowViewForward
        {
            get; private set;
        }
        public PhysicsPoseBridge Physical => physical;
        public int ActiveWriterCount => (motor != null && motor.enabled && capsule != null && capsule.enabled ? 1 : 0) + (physical != null && physical.WritingPhysicsPose ? 1 : 0) + (Owner == LabRootOwner.Recovery ? 1 : 0);
        public void Initialize(Transform modelRoot, RigDefinition profile, in BodyState initial, RigQualityLimits limits = null)
        {
            if (!Application.isPlaying || !isActiveAndEnabled)
                throw new InvalidOperationException("Initialize an active coordinator in Play mode.");
            if (ownedCleanupFrame == Time.frameCount)
                throw new InvalidOperationException("Wait until the next frame before reinitializing this same actor; owned helpers are being removed.");
            if (initial.Available == LimbAvailability.None)
                throw new InvalidOperationException("A body without any available limbs is outside the supported game states.");
            if (initialized)
                throw new InvalidOperationException("Coordinator already initialized.");
            if (Vector3.Distance(transform.lossyScale, Vector3.one) > .001f)
                throw new InvalidOperationException("Use a metric scale-one actor parent around the visual model.");
            if (!RigBinder.TryBind(modelRoot, profile, out rig, out var validation))
                throw new InvalidOperationException(string.Join("; ", validation.Issues.Select(i => i.Message)));
            quality = limits != null ? limits.Capture() : RigQualitySnapshot.Default;
            initialActor = new Pose(transform.position, transform.rotation);
            initialBody = new BodyPose(rig);
            animators = modelRoot.GetComponentsInChildren<Animator>(true);
            animatorEnabled = animators.Select(a => a.enabled).ToArray();
            physical = PhysicsRigBuilder.Build(rig, null);
            capsule = GetComponent<CharacterController>();
            ownsCapsule = capsule == null;
            if (ownsCapsule)
                capsule = gameObject.AddComponent<CharacterController>();
            motor = GetComponent<LabCharacterMotor>();
            ownsMotor = motor == null;
            if (ownsMotor)
                motor = gameObject.AddComponent<LabCharacterMotor>();
            inventory = GetComponent<LabHandInventory>();
            ownsInventory = inventory == null;
            if (ownsInventory)
                inventory = gameObject.AddComponent<LabHandInventory>();
            previousMotorEnabled = motor.enabled;
            previousCapsuleEnabled = capsule.enabled;
            originalHeight = capsule.height;
            originalRadius = capsule.radius;
            originalCenter = capsule.center;
            originalStep = capsule.stepOffset;
            originalSkin = capsule.skinWidth;
            originalMinMove = capsule.minMoveDistance;
            transition = new DamageTransitionController(initial, new TransitionPolicy());
            physicsClock = LabPhysicsClock.Acquire();
            foreach (var a in animators)
                a.enabled = false;
            recovery = new RecoveryPoseDriver(rig);
            Owner = LabRootOwner.Controller;
            motor.enabled = true;
            capsule.enabled = false;
            capsule.height = rig.Height * 1.1f;
            capsule.radius = rig.Height * .15f;
            capsule.center = Vector3.up * capsule.height * .5f;
            capsule.skinWidth = rig.Height * .005f;
            capsule.minMoveDistance = 0;
            capsule.stepOffset = rig.Height * .1f;
            capsule.enabled = true;
            motor.ResetMotion();
            var headVolume = physical.ContactColliders(BoneRole.Head).OfType<SphereCollider>().First();
            var head = rig[BoneRole.Head].position;
            float clearance = Mathf.Max(.02f * rig.Height, Vector3.Dot(headVolume.transform.TransformPoint(headVolume.center) - head, transform.forward) + headVolume.radius);
            StandingViewForward = Vector3.Dot(head - transform.position, transform.forward) + clearance + rig.Height * .02f;
            LowViewForward = Vector3.Distance(head, rig[BoneRole.Hips].position) * .99f + clearance + rig.Height * .02f;
            LastFailure = null;
            ContactError = 0;
            DesiredVelocity = Vector3.zero;
            pendingAck = null;
            fallTime = settledTime = 0;
            previousPhysicalHips = rig[BoneRole.Hips].position;
            recoveryAction = 0;
            plan = null;
            crawl = null;
            ownedCleanupFrame = -1;
            initialized = true;
        }
        public TransitionEffects Damage(in DamageEvent damage)
        {
            if (!initialized)
                throw new InvalidOperationException("Initialize first.");
            var effects = transition.ApplyDamage(damage);
            Apply(effects);
            return effects;
        }
        public void Apply(TransitionEffects effects)
        {
            if (!initialized)
                return;
            if (effects.CancelIncompatibleAction)
                inventory.CancelIncompatibleAction();
            if (effects.ReleaseHands.HasValue)
            {
                inventory.InheritedVelocity = Owner == LabRootOwner.Physics ? physical.HipsVelocity : DesiredVelocity;
                pendingAck = inventory.ReleaseRequiredHands(effects.ReleaseHands.Value);
            }
            physical.UpdateAvailability(effects.State);
            if (effects.Mode == TransitionMode.Unsupported && Owner != LabRootOwner.Physics)
            {
                motor.enabled = false;
                capsule.enabled = false;
                physical.Enter(effects.State, Vector3.zero);
                Owner = LabRootOwner.Physics;
            }
            if (effects.EnterPhysics)
            {
                motor.enabled = false;
                capsule.enabled = false;
                physical.Enter(effects.State, DesiredVelocity);
                Owner = LabRootOwner.Physics;
                fallTime = 0;
                settledTime = 0;
                previousPhysicalHips = rig[BoneRole.Hips].position;
                crawl = null;
                plan = null;
            }
            if (effects.BeginRecovery)
            {
                var context = BuildRecoveryContext();
                if (!RecoveryPlanner.TryPlan(rig, effects.State, physical.CapturePose(), context, out plan))
                {
                    LastFailure = "Recovery has no reachable clear support plan.";
                    transition.Tick(0, new BodyFeedback { SupportValid = true, RecoveryFailed = true, RecoveryActionId = effects.ActionId, BodyRevision = effects.State.Revision });
                    return;
                }
                physical.Stop();
                motor.enabled = false;
                capsule.enabled = false;
                Owner = LabRootOwner.Recovery;
                recoveryAction = effects.ActionId;
            }
        }
        public void Tick(float dt)
        {
            if (!initialized)
                return;
            if (dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt))
                return;
            if (Owner == LabRootOwner.Physics)
            {
                fallTime += dt;
                physical.SyncVisualPose();
                var currentHips = rig[BoneRole.Hips].position;
                bool stable = physical.HipsVelocity.magnitude < rig.Height * settledSpeedFraction && Vector3.Distance(currentHips, previousPhysicalHips) < rig.Height * quality.RelativeRootJump * .5f;
                settledTime = stable ? settledTime + dt : 0;
                previousPhysicalHips = currentHips;
                // Follow the physical pelvis while preserving the visual root world pose, so the later controller handoff cannot teleport.
                if (rig.Root != transform)
                {
                    var modelPose = new Pose(rig.Root.position, rig.Root.rotation);
                    var hips = rig[BoneRole.Hips].position;
                    transform.position = new Vector3(hips.x, transform.position.y, hips.z);
                    rig.Root.SetPositionAndRotation(modelPose.position, modelPose.rotation);
                }
            }
            var feedback = new BodyFeedback { HandAck = pendingAck, PhysicsSettled = Owner == LabRootOwner.Physics && fallTime > .35f && settledTime >= settledHoldSeconds, RecoveryAllowed = recoveryAllowed, SupportValid = true };
            pendingAck = null;
            Apply(transition.Tick(dt, feedback));
            if (Owner == LabRootOwner.Recovery)
            {
                var progress = recovery.Step(plan, dt, State);
                var result = transition.Tick(0, new BodyFeedback { SupportValid = !progress.Failed, RecoveryCompleted = progress.Completed, RecoveryFailed = progress.Failed, RecoveryActionId = recoveryAction, BodyRevision = State.Revision });
                if (progress.Failed)
                {
                    LastFailure = progress.Reason;
                    physical.Enter(State, Vector3.zero);
                    Owner = LabRootOwner.Physics;
                }
                else if (result.Mode == TransitionMode.Crawling && progress.Completed)
                    AcquireCrawlController();
            }
            if (Owner == LabRootOwner.Controller)
            {
                var velocity = Mode == TransitionMode.Crawling ? Vector3.ClampMagnitude(DesiredVelocity, rig.Height * crawlSpeedFraction) : DesiredVelocity;
                var sample = motor.Step(new LabMotionCommand(velocity, 0), dt);
                if (Mode == TransitionMode.Crawling && crawl != null)
                {
                    var result = crawl.Step(new CrawlProbeInput(new Pose(rig.Root.position, rig.Root.rotation), sample.Velocity, State), dt);
                    ContactError = result.ContactError;
                    if (result.Failed)
                    {
                        LastFailure = result.Reason;
                        DesiredVelocity = Vector3.zero;
                        motor.enabled = false;
                        capsule.enabled = false;
                        physical.Enter(State, Vector3.zero);
                        Owner = LabRootOwner.Physics;
                    }
                }
            }
            if (ActiveWriterCount != 1)
                throw new InvalidOperationException("UHPA body must have exactly one active pose/root owner.");
        }
        private void AcquireCrawlController()
        {
            var modelPose = new Pose(rig.Root.position, rig.Root.rotation);
            transform.SetPositionAndRotation(plan.TargetPose.Root.position, plan.TargetPose.Root.rotation);
            rig.Root.SetPositionAndRotation(modelPose.position, modelPose.rotation);
            capsule.enabled = false;
            capsule.height = plan.CapsuleHeight;
            capsule.radius = plan.CapsuleRadius;
            capsule.center = plan.CapsuleCenter;
            capsule.stepOffset = Mathf.Min(rig.Height * .04f, capsule.height * .25f);
            capsule.skinWidth = rig.Height * .005f;
            capsule.minMoveDistance = 0;
            capsule.enabled = true;
            motor.ResetMotion();
            motor.enabled = true;
            crawl = new CrawlProbeDriver(rig, plan);
            Owner = LabRootOwner.Controller;
        }
        private RecoveryContext BuildRecoveryContext()
        {
            var hips = rig[BoneRole.Hips].position;
            float h = rig.Height;
            var forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            var rotation = Quaternion.LookRotation(forward, Vector3.up);
            var context = new RecoveryContext { GroundPose = new Pose(new Vector3(hips.x, 0, hips.z), rotation), GameAllowed = recoveryAllowed, SpaceClear = spaceClear, Duration = recoverySeconds, FrozenQuality = quality };
            bool Ground(Vector3 point, out RaycastHit result)
            {
                var hits = UnityEngine.Physics.RaycastAll(point + Vector3.up * h * 2, Vector3.down, h * 4, ~0, QueryTriggerInteraction.Ignore).Where(hit => !physical.OwnsCollider(hit.collider) && !hit.collider.transform.IsChildOf(transform)).OrderBy(hit => hit.distance).ToArray();
                result = hits.Length > 0 ? hits[0] : default;
                return hits.Length > 0;
            }
            if (!Ground(hips, out var ground))
            {
                context.SpaceClear = false;
                return context;
            }
            context.GroundPose = new Pose(new Vector3(hips.x, ground.point.y, hips.z), rotation);
            var points = new[] { new { Role = BoneRole.LeftHand, Offset = new Vector3(-.2f, 0, .45f) }, new { Role = BoneRole.RightHand, Offset = new Vector3(.2f, 0, .45f) }, new { Role = BoneRole.LeftFoot, Offset = new Vector3(-.15f, 0, -.3f) }, new { Role = BoneRole.RightFoot, Offset = new Vector3(.15f, 0, -.3f) } };
            foreach (var p in points)
                if (Ground(context.GroundPose.position + rotation * (p.Offset * h), out var hit))
                    context.Supports.Add(new SupportContact(p.Role, hit.point + Vector3.up * h * .001f, hit.normal, hit.collider));
            var center = context.GroundPose.position + rotation * new Vector3(0, h * .22f, h * .18f);
            var a = center + Vector3.up * h * .02f;
            var b = center - Vector3.up * h * .02f;
            var overlaps = UnityEngine.Physics.OverlapCapsule(a, b, h * .18f, ~0, QueryTriggerInteraction.Ignore);
            if (overlaps.Any(c => !physical.OwnsCollider(c) && !c.transform.IsChildOf(transform)))
                context.SpaceClear = false;
            return context;
        }
        private void FixedUpdate()
        {
            if (automatic)
                Tick(Time.fixedDeltaTime);
        }
        private void OnDisable() => Restore();
        private void OnDestroy() => Restore();
        private void Restore()
        {
            if (!initialized)
                return;
            initialized = false;
            try
            {
                physical?.Dispose();
            }
            finally { physicsClock?.Dispose(); physicsClock = null; }
            capsule.enabled = false;
            transform.SetPositionAndRotation(initialActor.position, initialActor.rotation);
            rig.Root.SetPositionAndRotation(initialBody.Root.position, initialBody.Root.rotation);
            foreach (var pair in initialBody.LocalBones)
            {
                var t = rig[pair.Key];
                if (t != null)
                {
                    t.localPosition = pair.Value.position;
                    t.localRotation = pair.Value.rotation;
                }
            }
            capsule.height = originalHeight;
            capsule.radius = originalRadius;
            capsule.center = originalCenter;
            capsule.stepOffset = originalStep;
            capsule.skinWidth = originalSkin;
            capsule.minMoveDistance = originalMinMove;
            capsule.enabled = !ownsCapsule && previousCapsuleEnabled;
            motor.enabled = !ownsMotor && previousMotorEnabled;
            motor.ResetMotion();
            for (int i = 0; i < animators.Length; i++)
                if (animators[i] != null)
                    animators[i].enabled = animatorEnabled[i];
            Owner = LabRootOwner.None;
            // Unity forbids immediate component destruction during GameObject deactivation.
            // Owned helpers stay disabled until frame-end removal; borrowed helpers were restored above.
            if (Application.isPlaying)
            {
                if (ownsMotor || ownsCapsule || ownsInventory)
                    ownedCleanupFrame = Time.frameCount;
                if (ownsMotor && motor != null)
                    Destroy(motor);
                if (ownsCapsule && capsule != null)
                    Destroy(capsule);
                if (ownsInventory && inventory != null)
                {
                    inventory.enabled = false;
                    Destroy(inventory);
                }
            }
        }
    }
}
