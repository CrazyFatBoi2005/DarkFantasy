using System;
using DarkFantasy.Feedback;
using DarkFantasy.Cadence;
using DarkFantasy.FranksConveyor;
using UnityEngine;

namespace DarkFantasy.Frank
{
    public enum FrankAttack : byte { None, Strike = 2 }

    /// <summary>In-place locomotion, foot contacts and attack presentation for the shared Frank rig.</summary>
    [DefaultExecutionOrder(105), DisallowMultipleComponent, RequireComponent(typeof(Animator))]
    public sealed class FrankCharacter : MonoBehaviour
    {
        public const string IdleState = "Idle", WalkState = "Walk", RunState = "Run";
        public const string StrikeState = "Strike";
        public const int GrabFrame = 2, FaceHitFrame = 7, FinalStrikeFrame = 16;
        public const int RaisedGripTick = 7, ImpactTick = 11, FinalStrikeTick = 24;

        public static int StrikeTick(double seconds) =>
            Mathf.Clamp((int)Math.Floor(Math.Max(0d, seconds) * CharacterPoseCadence.Fps), 0, FinalStrikeTick);

        public static int StrikePoseFrame(int tick)
        {
            // Hold the raised poses before the fist starts forward. Keep the contact and follow-through sharp.
            if (tick <= 3) return tick;
            if (tick <= 6) return 4;
            if (tick <= 9) return 5;
            if (tick <= 14) return tick - 4;
            return Mathf.Min(FinalStrikeFrame, 10 + (tick - 14) * 3 / 5);
        }

        [Header("Clips")]
        [SerializeField] private FrankStrikePoses plantedStrike;
        [Tooltip("Ground speed of the walk clip at playback rate 1, metres per second, for a body of human scale 1. Written by the builder.")]
        [SerializeField, Min(.1f)] private float walkClipSpeed = 1.4f;
        [SerializeField, Min(.01f)] private float movingSpeed = .15f;
        [SerializeField, Min(.01f)] private float crossFadeSeconds = .25f;
        [SerializeField, Min(.1f)] private float runClipSpeed = 3.4f;
        [SerializeField, Min(.1f)] private float runThreshold = 2.65f;
        [SerializeField] private Vector2 playbackRange = new Vector2(.45f, 1.8f);

        [Header("Hunt")]
        [Tooltip("Hunt strides are this many times longer than calm ones, so the same speed shows fewer, heavier steps.")]
        [SerializeField, Range(1f, 2f)] private float huntStride = 1.45f;
        [SerializeField, Range(0f, 45f)] private float huntSpineLean = 16f;
        [SerializeField, Range(0f, 45f)] private float huntChestLean = 12f;
        [SerializeField, Range(0f, 45f)] private float huntNeckForward = 18f;
        [SerializeField, Range(-30f, 30f)] private float huntHeadPitch = -8f;
        [Tooltip("Extra forward swing of the hanging arms while hunting. 0 lets them hang straight down from the bent body.")]
        [SerializeField, Range(0f, 40f)] private float huntArmHang = 0f;
        [Header("Body shape")]
        [Tooltip("Library clips are recorded on a slim body; Frank's coat is wide. The upper arms are turned out by this much so the hands stay outside the coat.")]
        [SerializeField, Range(0f, 45f)] private float armSpread = 30f;
        [SerializeField, Range(0f, 30f)] private float huntExtraSpread = 10f;
        [SerializeField, Range(0f, 60f)] private float huntScanDegrees = 32f;
        [SerializeField, Min(.1f)] private float huntScanPeriod = 3.4f;
        [SerializeField, Min(.05f)] private float huntBlendSeconds = .5f;
        [SerializeField] private bool forceHunt;

        [Header("Swagger (calm walk)")]
        [Tooltip("A heavy, rolling, Popeye-like walk over the plain clip: fewer longer strides, chest out, shoulders rolling against the legs, big arm swing and a dip of the upper body on every footfall.")]
        [SerializeField, Range(1f, 2f)] private float calmStride = 1.3f;
        [SerializeField, Range(0f, 30f)] private float shoulderTwist = 14f;
        [SerializeField, Range(0f, 20f)] private float shoulderRoll = 7f;
        [SerializeField, Range(0f, 40f)] private float armSwing = 18f;
        [SerializeField, Range(0f, 20f)] private float chestOut = 6f;
        [SerializeField, Range(0f, 20f)] private float stepDip = 7f;
        [SerializeField, Min(.02f)] private float stepDipSeconds = .22f;
        [Tooltip("Foot spread (metres of a human-scale body) that counts as a full stride for the swagger phase.")]
        [SerializeField, Min(.05f)] private float strideReference = .35f;

        [Header("Steps")]
        [SerializeField, Range(0f, 1f)] private float calmStepShake = .50f;
        [SerializeField, Range(0f, 1f)] private float huntStepShake = .8f;

        public float WalkClipSpeed => walkClipSpeed;
        public float HuntStride => huntStride;

        /// <summary>Raised when a foot lands: where, and whether Frank is hunting.</summary>
        public event Action<Vector3, bool> Stepped;

        public bool UseExternalHunt { get; set; }
        public FrankAttack Attack { get; set; }
        public int AttackFrame { get; set; }
        private bool recoveringAttack;

        public bool ForceHunt { get => forceHunt; set => forceHunt = value; }
        public bool Hunting { get; private set; }
        public float Speed { get; private set; }
        public string CurrentState { get; private set; } = IdleState;
        public float HuntWeight { get; private set; }
        public int Steps { get; private set; }

        private Animator animator;
        private PoseCadenceHold cadence;
        private Transform[] strikeJoints;
        private FrankPunchFist punchFist;
        private ConveyorLevel level;
        private Transform spine, chest, neck, head, leftArm, rightArm, leftFoot, rightFoot;
        private Transform leftElbow, rightElbow, leftWrist, rightWrist;
        private float walkWeight, dipTimer = 99f;
        private readonly FootPlantDetector leftPlant = new FootPlantDetector(), rightPlant = new FootPlantDetector();
        private Vector3 lastPosition;
        private bool hasLast;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            cadence = GetComponentInParent<PoseCadenceHold>();
            animator.applyRootMotion = false;
            if (animator.isHuman)
            {
                if (plantedStrike) strikeJoints = plantedStrike.Bind(animator);
                spine = animator.GetBoneTransform(HumanBodyBones.Spine);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                neck = animator.GetBoneTransform(HumanBodyBones.Neck);
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                leftElbow = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                rightElbow = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                leftWrist = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                rightWrist = animator.GetBoneTransform(HumanBodyBones.RightHand);
                if (plantedStrike && Application.isPlaying) punchFist = FrankPunchFist.Create(GetComponentInChildren<SkinnedMeshRenderer>(), rightWrist, rightElbow, leftWrist, leftElbow, leftArm);
                leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            }
        }

        private void Start() => level = FindFirstObjectByType<ConveyorLevel>();

        private void OnDisable()
        {
            if (cadence) cadence.PoseAlreadyStepped = false;
            punchFist?.Set(0f);
            punchFist?.SetGrip(0f);
        }

        private void OnDestroy() => punchFist?.Dispose();

        private void OnEnable()
        {
            hasLast = false;
            Speed = 0f;
            CurrentState = string.Empty;
            leftPlant.Reset();
            rightPlant.Reset();
        }

        private float HumanScale => animator != null && animator.isHuman ? Mathf.Max(.1f, animator.humanScale) : 1f;

        private void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 p = transform.position;
            Vector3 v = hasLast ? (p - lastPosition) / dt : Vector3.zero;
            v.y = 0f;
            lastPosition = p; hasLast = true;
            // Smooth the measured speed: the farm moves Frank with MoveTowards, which is exact, but teleports and frame spikes are not.
            float measured = v.magnitude > 12f ? 0f : v.magnitude;
            Speed = Mathf.Lerp(Speed, measured, 1f - Mathf.Exp(-8f * dt));

            Hunting = forceHunt || (!UseExternalHunt && level != null && level.Phase == ConveyorPhase.Chase);
            HuntWeight = Mathf.MoveTowards(HuntWeight, Hunting ? 1f : 0f, dt / huntBlendSeconds);

            bool attacking = Attack != FrankAttack.None;
            if (cadence) cadence.PoseAlreadyStepped = attacking && strikeJoints != null;
            bool moving = !attacking && Speed > movingSpeed;
            bool running = moving && UseExternalHunt && Speed >= runThreshold;
            string want = attacking ? StrikeState
                : running ? RunState : moving ? WalkState : IdleState;
            if (want != CurrentState)
            {
                float blend = CurrentState.Length == 0 || attacking ? 0f : crossFadeSeconds;
                animator.CrossFadeInFixedTime(want, blend);
                CurrentState = want;
            }
            walkWeight = Mathf.MoveTowards(walkWeight, moving && !running ? 1f : 0f, dt / .3f);
            dipTimer += dt;
            float clipSpeed = HumanScale * (running ? runClipSpeed : walkClipSpeed * Mathf.Lerp(calmStride, huntStride, HuntWeight));
            animator.speed = moving ? Mathf.Clamp(Speed / clipSpeed, playbackRange.x, playbackRange.y) : 1f;
            if (!attacking && recoveringAttack) { leftPlant.Reset(); rightPlant.Reset(); }
            recoveringAttack = attacking;
        }

        internal void CloseHoldingHand() => punchFist?.SetGrip(78f);
        internal void SetHoldingArmVisible(bool visible) => punchFist?.SetGripVisible(visible);

        private void LateUpdate()
        {
            punchFist?.SetGrip(0f);
            if (Attack != FrankAttack.None)
            {
                if (ApplyStrikePose(AttackFrame))
                {
                    float closing = Mathf.InverseLerp(GrabFrame - 1, GrabFrame + 2, AttackFrame);
                    float release = Mathf.InverseLerp(FaceHitFrame + 7, FaceHitFrame + 3, AttackFrame);
                    punchFist?.Set(100f * closing * release);
                }
                return;
            }
            punchFist?.Set(0f);
            SpreadArms(armSpread + huntExtraSpread * HuntWeight);
            ApplySwagger(walkWeight * (1f - .6f * HuntWeight), Mathf.Exp(-dipTimer / stepDipSeconds));
            ApplyHuntPose();
            DetectSteps();
        }

        internal bool ApplyStrikePose(int frame)
        {
            if (strikeJoints == null) return false;
            plantedStrike.Apply(strikeJoints, frame);
            Transform torso = chest ? chest : spine;
            FrankCoatClearance.Aim(torso, leftArm, leftElbow, leftWrist, leftWrist.position);
            FrankCoatClearance.Aim(torso, rightArm, rightElbow, rightWrist, rightWrist.position);
            return true;
        }

        /// <summary>Editor captures: binds the bones and applies the hunt layer at a given weight and time, without Play Mode.</summary>
        public void PreviewHuntPose(float weight, float time)
        {
            if (animator == null) Awake();
            ApplyHuntPose(weight, time);
        }

        private void ApplyHuntPose() => ApplyHuntPose(HuntWeight, Time.time);

        /// <summary>Editor captures: the arm spread at a given hunt weight, without Play Mode.</summary>
        public void PreviewArmSpread(float huntWeight)
        {
            if (animator == null) Awake();
            SpreadArms(armSpread + huntExtraSpread * huntWeight);
        }

        /// <summary>Editor captures: the swagger layer at full weight on the current pose, with a footfall dip of 0..1.</summary>
        public void PreviewSwagger(float dip)
        {
            if (animator == null) Awake();
            ApplySwagger(1f, dip);
        }

        // The swagger is driven by where the feet are, not by clip time: left foot ahead means the right shoulder and right arm go forward.
        // Every sign is checked against the result, as in SpreadArms, so the layer does not depend on the rig's axis conventions.
        private void ApplySwagger(float w, float dip)
        {
            if (w <= 0f || animator == null || !animator.isHuman || leftFoot == null || rightFoot == null || leftArm == null || rightArm == null) return;
            Vector3 fwd = transform.forward, right = transform.right, up = transform.up;
            float s = Mathf.Clamp(Vector3.Dot(leftFoot.position - rightFoot.position, fwd) / (strideReference * HumanScale), -1f, 1f) * w;
            Transform torso = chest != null ? chest : spine;
            // Shoulders turn against the legs.
            CheckedTurn(torso, up, shoulderTwist * Mathf.Abs(s), () => Vector3.Dot((s >= 0f ? rightArm : leftArm).position, fwd));
            // The shoulder over the leading arm drops: the rolling sailor's gait.
            CheckedTurn(torso, fwd, shoulderRoll * Mathf.Abs(s), () => -(s >= 0f ? rightArm : leftArm).position.y);
            // Chest out, and a short forward slump on each footfall.
            Bend(spine, right, -chestOut * w);
            Bend(spine != null ? spine : torso, right, stepDip * dip * w);
            // Big arm swing, opposite to the legs.
            SwingArm(rightArm, armSwing * s, fwd);
            SwingArm(leftArm, -armSwing * s, fwd);
        }

        private void SwingArm(Transform arm, float degrees, Vector3 fwd)
        {
            Transform lower = arm == leftArm ? animator.GetBoneTransform(HumanBodyBones.LeftLowerArm) : animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (lower == null || Mathf.Abs(degrees) < .01f) return;
            // Positive degrees = the hand goes forward. Limbs are paired by rig name (left foot ahead, right arm forward):
            // even if the rig's sides are mirrored, the opposite-limb pairing stays true.
            CheckedTurn(arm, transform.right, Mathf.Abs(degrees), () => Mathf.Sign(degrees) * Vector3.Dot(lower.position - arm.position, fwd));
        }

        // Rotates the bone about the axis by degrees in whichever direction increases the measured value.
        private static void CheckedTurn(Transform bone, Vector3 axis, float degrees, Func<float> measure)
        {
            if (bone == null || degrees < .01f) return;
            Quaternion before = bone.rotation;
            float m0 = measure();
            bone.rotation = Quaternion.AngleAxis(degrees, axis) * before;
            if (measure() < m0) bone.rotation = Quaternion.AngleAxis(-degrees, axis) * before;
        }

        // Turns each upper arm away from the body's middle, whatever pose the clip gave it.
        private void SpreadArms(float degrees)
        {
            if (degrees <= 0f || animator == null || !animator.isHuman) return;
            // "Outward" is taken from where each shoulder really is: the rig's left/right names do not say which side faces +X here.
            Vector3 centre = spine != null ? spine.position : transform.position;
            Turn(leftArm, animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), Side(leftArm, centre), degrees);
            Turn(rightArm, animator.GetBoneTransform(HumanBodyBones.RightLowerArm), Side(rightArm, centre), degrees);
        }

        private Vector3 Side(Transform shoulder, Vector3 centre)
        {
            if (shoulder == null) return transform.right;
            return Vector3.Dot(shoulder.position - centre, transform.right) >= 0f ? transform.right : -transform.right;
        }

        private static void Turn(Transform upper, Transform lower, Vector3 outward, float degrees)
        {
            if (upper == null || lower == null) return;
            Vector3 arm = (lower.position - upper.position).normalized;
            Vector3 axis = Vector3.Cross(arm, outward);
            if (axis.sqrMagnitude < 1e-6f) return;
            // Rotating the arm direction toward "outward" about this axis: Unity's AngleAxis turns a vector toward Cross(axis, vector),
            // so the sign is checked rather than assumed.
            var q = Quaternion.AngleAxis(degrees, axis.normalized);
            if (Vector3.Dot(q * arm, outward) < Vector3.Dot(arm, outward)) q = Quaternion.Inverse(q);
            upper.rotation = q * upper.rotation;
        }

        // A thin layer over the clip: a few degrees on the spine, the neck and the arms, in the body's own frame.
        private void ApplyHuntPose(float w, float time)
        {
            if (w <= 0f || animator == null || !animator.isHuman) return;
            Vector3 right = transform.right, up = transform.up;
            Bend(spine, right, huntSpineLean * w);
            Bend(chest, right, huntChestLean * w);
            Bend(neck, right, huntNeckForward * w);
            Bend(head, right, -huntNeckForward * .6f * w + huntHeadPitch * w);
            float scan = Mathf.Sin(time * Mathf.PI * 2f / huntScanPeriod) * huntScanDegrees * w;
            Bend(neck, up, scan * .4f);
            Bend(head, up, scan * .6f);
            // The arms hang straight down from the bent body and a little forward, instead of swinging back with the lean.
            float hang = -((huntSpineLean + huntChestLean) * .9f + huntArmHang) * w;
            Bend(leftArm, right, hang);
            Bend(rightArm, right, hang);
        }

        private static void Bend(Transform bone, Vector3 axis, float degrees)
        {
            if (bone != null && Mathf.Abs(degrees) > .01f) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        private void DetectSteps()
        {
            float dt = Time.deltaTime;
            float rootY = transform.position.y;
            Foot(leftFoot, leftPlant, rootY, dt);
            Foot(rightFoot, rightPlant, rootY, dt);
        }

        private void Foot(Transform foot, FootPlantDetector detector, float rootY, float dt)
        {
            if (foot == null) return;
            // Heights are measured in metres of THIS body: the detector's thresholds assume a human-sized foot lift.
            float height = (foot.position.y - rootY) / HumanScale;
            if (!detector.Tick(height, dt, Speed / HumanScale)) return;
            Steps++;
            dipTimer = 0f;
            bool heavyStep = Hunting || CurrentState == RunState;
            Stepped?.Invoke(foot.position, heavyStep);
            CameraShake.Impulse(foot.position, heavyStep ? huntStepShake : calmStepShake);
        }
    }
}
