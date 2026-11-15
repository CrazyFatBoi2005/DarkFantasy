using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Stealth;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Gait;
using Unity.Mathematics;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    // Decide ownership after gameplay input, before the legacy pose and floating skull.
    [DefaultExecutionOrder(50), DisallowMultipleComponent]
    public sealed class WatcherUhpaLocomotion : MonoBehaviour
    {
        [SerializeField] private RigDefinition anatomy;
        [SerializeField] private Animator model;
        [Header("Ground contact")]
        [SerializeField] private LayerMask groundMask = ~0;
        [SerializeField, Min(.1f)] private float probeHeight = .65f;
        [SerializeField, Min(.2f)] private float probeDistance = 1.8f;
        [Header("First migration slice")]
        [Tooltip("UHPA owns healthy grounded locomotion. Carry and throw layers own occupied arms; other states use the legacy rig.")]
        [SerializeField] private bool useUhpa = true;
        private PlayerBodyMover mover;
        private DarkFantasy.Net.RemoteLocomotionSource remote;
        private ProceduralRig legacy;
        private PlayerRagdoll ragdoll;
        private StealthTarget stealth;
        private ItemHands hands;
        private ItemThrowMotion throwing;
        private UHPACharacter character;
        private WatcherStyleMotionSource gait;
        [SerializeField] private WatcherGaitProfile characterStyle;
        private int styleRevision = -1;
        public void SetStyleProfile(WatcherGaitProfile profile) { characterStyle=profile; styleRevision=-1; }
        private bool failed;
        public bool UhpaOwnsPose => character != null && character.enabled && character.Graph != null;
        public float CarryGaitPhase => gait != null ? gait.Phase : 0f;

        private readonly Dictionary<HumanBodyBones, Transform> resolvedBones = new Dictionary<HumanBodyBones, Transform>();
        public Animator Model => model;
        public RigDefinition Anatomy => anatomy;
        public Transform ResolveBone(Animator target, HumanBodyBones bone)
        {
            if (target != model || anatomy == null) return null;
            if (resolvedBones.TryGetValue(bone, out var cached)) return cached;
            Transform joint = null;
            if (Enum.TryParse<BoneRole>(bone.ToString(), out var role))
                foreach (var mapping in anatomy.Bones)
                    if (mapping != null && mapping.Role == role) { joint = model.transform.Find(mapping.Path); break; }
            resolvedBones[bone] = joint;
            return joint;
        }
        public void Configure(Animator target, RigDefinition profile)
        { model = target; anatomy = profile; resolvedBones.Clear(); }
        public static bool CanUseUhpa(bool grounded, bool crawling, bool physics)
            => grounded && !crawling && !physics;

        private void Start()
        {
            mover = GetComponent<PlayerBodyMover>();
            remote = GetComponent<DarkFantasy.Net.RemoteLocomotionSource>();
            legacy = GetComponent<ProceduralRig>();
            ragdoll = GetComponent<PlayerRagdoll>();
            stealth = GetComponent<StealthTarget>();
            hands = GetComponent<ItemHands>();
            throwing = GetComponent<ItemThrowMotion>();
        }

        private bool PhysicsOwnsPose => ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising);

        private bool holdingRevivedStance;
        private float revivedStanceUntil;
        private Vector3 revivedAt;
        private Vector3 supportDelta;
        private Transform support;
        internal float AppliedSupportHeight { get; private set; }

        internal void CarryBySupport(Transform platform, Vector3 delta)
        {
            support = platform;
            supportDelta += delta;
        }

        private void LateUpdate()
        {
            var platform = support;
            var carried = supportDelta;
            AppliedSupportHeight = carried.y;
            support = null;
            supportDelta = Vector3.zero;
            if (holdingRevivedStance)
            {
                if (!mover.enabled && (transform.position - revivedAt).sqrMagnitude < .04f) return;
                if (mover.enabled && !mover.IsGrounded && Time.time < revivedStanceUntil) return;
                holdingRevivedStance = false;
            }
            if (mover == null || legacy == null || model == null || anatomy == null) return;
            bool isRemote = remote && remote.isActiveAndEnabled;
            ILocomotionSource source = isRemote ? remote : mover;
            bool eligible = useUhpa && !failed && !legacy.SeatedHipHeight.HasValue &&
                (isRemote || mover.enabled) && CanUseUhpa(source.IsGrounded,
                stealth != null && stealth.SneakRequested, PhysicsOwnsPose);
            if (!eligible)
            {
                Release();
                return;
            }
            if (!UhpaOwnsPose && !Acquire()) return;
            if (characterStyle && styleRevision!=characterStyle.Revision)
            {
                gait.SetStyle(characterStyle.Style);
                var skull=model.GetComponent<WatcherFloatingSkull>();
                if(skull) skull.SetMotion(characterStyle.Style.headLag,characterStyle.Style.headTravel);
                styleRevision=characterStyle.Revision;
            }
            var held=hands != null ? hands.Held : null;
            if (!throwing) throwing=GetComponent<ItemThrowMotion>();
            bool actionArms=throwing != null && throwing.ControlsArmPose;
            gait.SetInput(new UHPAGaitInput
            {
                RootPosition = model.transform.position, RootRotation = model.transform.rotation,
                ActualVelocity = source.WorldVelocity, YawRate = source.YawRate,
                GroundPoint = source.GroundPoint, GroundNormal = source.GroundNormal,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                SupportDeltaPosition = carried, HasSupportTransport = (byte)(platform ? 1 : 0),
                SupportId = platform ? (ulong)(uint)platform.GetEntityId().GetHashCode() : 0,
                SupportPosition = platform ? platform.position : Vector3.zero,
                HasGroundedSample = 1, Grounded = 1,
                RightHandHeld = (byte)(held != null || actionArms ? 1 : 0),
                LeftHandHeld = (byte)((held != null && held.HandCount == 2) || actionArms ? 1 : 0),
                Running = (byte)(Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up).magnitude > mover.WalkSpeed * 1.15f ? 1 : 0)
            });
            character.Tick(Time.deltaTime);
            character.Graph.Evaluate(Time.deltaTime);
        }

        private bool Acquire()
        {
            legacy.enabled = false;
            // Calibration must not capture the crouch/recovery pose at a handoff.
            foreach (var bone in anatomy.Bones)
            {
                var joint = model.transform.Find(bone.Path);
                if (!joint) continue;
                joint.localPosition = bone.RestPosition;
                joint.localRotation = bone.RestRotation;
            }
            if (!character)
            {
                // AddComponent calls OnEnable immediately on an active object.
                bool active = model.gameObject.activeSelf;
                model.gameObject.SetActive(false);
                character = model.gameObject.AddComponent<UHPACharacter>();
                character.Initialize(anatomy);
                character.AutomaticUpdate = false;
                model.gameObject.SetActive(active);
            }
            else character.enabled = true;
            if (character.Graph == null)
            {
                failed = true;
                Release();
                Debug.LogError("[DarkFantasy] Watcher UHPA binding failed; using legacy locomotion.", this);
                return false;
            }
            character.AutomaticUpdate = false;
            character.Graph.SetManualUpdate(true);
            gait = new WatcherStyleMotionSource(character.RigData, characterStyle ? characterStyle.Style : WatcherGaitStyle.Default);
            gait.GroundProbe=new WatcherGroundProbe(transform,groundMask,probeHeight,probeDistance);
            styleRevision=-1;
            character.SetMotionSource(gait);
            return true;
        }

        private void Release()
        {
            if (character && character.enabled) character.enabled = false;
            gait = null;
            if (legacy && !PhysicsOwnsPose) legacy.enabled = true;
        }
        internal bool SampleReviveStanding(Vector3 floor, bool holdUntilGrounded)
        {
            if (!useUhpa || failed || !mover || !legacy || !model || !anatomy) return false;
            Release();
            if (!Acquire()) return false;
            gait.SetInput(new UHPAGaitInput
            {
                RootPosition = model.transform.position, RootRotation = model.transform.rotation,
                ActualVelocity = Vector3.zero, YawRate = 0f,
                GroundPoint = floor, GroundNormal = Vector3.up,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                HasGroundedSample = 1, Grounded = 1
            });
            character.Tick(Time.deltaTime);
            character.Graph.Evaluate(Time.deltaTime);
            holdingRevivedStance = holdUntilGrounded;
            revivedStanceUntil = Time.time + .4f;
            revivedAt = transform.position;
            return true;
        }
        private void OnDisable()
        {
            support = null;
            supportDelta = Vector3.zero;
            AppliedSupportHeight = 0;
            Release();
        }
        private void OnDestroy()
        {
            if (character) Destroy(character);
        }
    }
}
