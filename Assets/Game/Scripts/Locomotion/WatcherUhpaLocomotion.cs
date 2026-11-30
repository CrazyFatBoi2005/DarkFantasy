using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Stealth;
using UHPA.Animation;
using UHPA.Anatomy;
using UHPA.Baked;
using UHPA.Contacts.Batched;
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
        [Tooltip("UHPA owns healthy grounded locomotion, including crouching and injury crawl. Carry and throw layers own occupied arms; ragdoll, air and other states use the legacy rig.")]
        [SerializeField] private bool useUhpa = true;
        private PlayerBodyMover mover;
        private DarkFantasy.Net.RemoteLocomotionSource remote;
        private DarkFantasy.Net.NetPlayer net;
        internal bool RemoteMantling { get; private set; }
        private ProceduralRig legacy;
        private PlayerRagdoll ragdoll;
        private StealthTarget stealth;
        private ItemHands hands;
        private ItemThrowMotion throwing;
        private WatcherLegLoss legLoss;
        private UHPACharacter character;
        private WatcherStyleMotionSource gait;
        [SerializeField] private WatcherGaitProfile characterStyle;
        private int styleRevision = -1;
        public void SetStyleProfile(WatcherGaitProfile profile) { characterStyle=profile; styleRevision=-1; }
        /// <summary>The character profile of this Watcher (posture, arms), shared with the clip animation's character layer.</summary>
        public WatcherGaitProfile StyleProfile => characterStyle;
        private bool failed;
        private UHPASurfaceQueryBatch batch;
        private UHPATerrainProbes terrainProbes;
        private WatcherTraversal traversal;
        private UHPAWallProbes wallProbes;
        private CharacterController controller;
        private CrawlCapsule capsulePosture;
        private Transform hips;
        private RigBinding rigBinding;
        private float bodyHeight;
        public bool UhpaOwnsPose => character != null && character.enabled && character.Graph != null;
        public float CarryGaitPhase => gait != null ? gait.Phase : 0f;
        /// <summary>Mantle, vault and jump on the context key (null while UHPA does not own the pose).</summary>
        public WatcherTraversal Traversal => traversal;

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
        // Read-only views for diagnostics and tests of what the runtime currently produces.
        public UHPAGaitOutput GaitOutput => gait != null ? gait.GaitOutput : default;
        public UHPAGaitState GaitState => gait != null ? gait.GaitState : default;
        public UHPABodyData Body => gait != null ? gait.Body : default;
        public UHPAGaitSettings GaitSettings => gait != null ? gait.Settings : default;
        public Transform RigBone(BoneRole role) => rigBinding != null ? rigBinding[role] : null;
        public float CrouchWeight => UhpaOwnsPose && gait != null ? gait.CrouchWeight : 0f;
        public float CrawlWeight => UhpaOwnsPose && gait != null ? gait.GaitOutput.CrawlBlend : 0f;
        public UHPACrawlRejectedReason CrawlRejected => UhpaOwnsPose && gait != null ? gait.GaitOutput.CrawlRejected : UHPACrawlRejectedReason.None;
        public float CrawlSpeedCap => UhpaOwnsPose && gait != null ? gait.GaitOutput.CrawlSpeedCap : float.PositiveInfinity;
        // UHPA asks the host to face uphill when a flight is descended feet first; it never turns the root itself.
        public bool CrawlTurnAroundRequested => UhpaOwnsPose && gait != null && gait.GaitOutput.CrawlDescendBackward != 0;
        public Vector3 CrawlFacing => UhpaOwnsPose && gait != null ? (Vector3)gait.GaitOutput.CrawlFacing : Vector3.zero;
        // Crawling is a UHPA state now; only a missing floor or a physics pose releases the rig.
        public static bool CanUseUhpa(bool grounded, bool physics) => grounded && !physics;
        // Per-hand occupancy: a one-handed item is in the right hand, a two-handed one in both. Throw/carry
        // arm layers own both arms.
        public static void HandFlags(int heldHandCount, bool actionArms, out byte rightHeld, out byte leftHeld)
        {
            rightHeld = (byte)(heldHandCount > 0 || actionArms ? 1 : 0);
            leftHeld = (byte)(heldHandCount > 1 || actionArms ? 1 : 0);
        }
        // The raw Ctrl request passes through so UHPA, not the game, reports a refusal (hands full); a lowered
        // capsule that cannot stand up keeps requesting it.
        public static byte CrawlRequest(bool sneakRequested, bool crawlIntent) => (byte)(sneakRequested || crawlIntent ? 1 : 0);
        public static float ClampSpeed(float speed, float cap) => Mathf.Min(speed, Mathf.Max(0f, cap));

        private void Start()
        {
            mover = GetComponent<PlayerBodyMover>();
            remote = GetComponent<DarkFantasy.Net.RemoteLocomotionSource>();
            net = GetComponent<DarkFantasy.Net.NetPlayer>();
            legacy = GetComponent<ProceduralRig>();
            ragdoll = GetComponent<PlayerRagdoll>();
            stealth = GetComponent<StealthTarget>();
            hands = GetComponent<ItemHands>();
            throwing = GetComponent<ItemThrowMotion>();
            // Leg loss is part of the Watcher body: every scene that has the adapter gets its API and debug keys.
            legLoss = GetComponent<WatcherLegLoss>();
            if (legLoss == null) legLoss = gameObject.AddComponent<WatcherLegLoss>();
            controller = GetComponent<CharacterController>();
            capsulePosture = GetComponent<CrawlCapsule>();
            CaptureContainers();
        }

        // Transforms between the model root and the anatomy bones that the anatomy does not name (the armature node of
        // the imported model). UHPA writes its pose assuming they sit at their authored pose; the ragdoll hand-over
        // leaves them wherever the lying body had them, which put the whole crawl a metre away from the capsule (the
        // body measured from that pose too) until the pose is restored here and faded back in with the other bones.
        private Transform[] containers;
        private Vector3[] containerPositions;
        private Quaternion[] containerRotations;

        private void CaptureContainers()
        {
            if (containers != null || anatomy == null || model == null) return;
            var named = new System.Collections.Generic.HashSet<Transform>();
            var found = new System.Collections.Generic.List<Transform>();
            foreach (var bone in anatomy.Bones)
            {
                var joint = model.transform.Find(bone.Path);
                if (joint != null) named.Add(joint);
            }
            foreach (var joint in named)
                for (var parent = joint.parent; parent != null && parent != model.transform; parent = parent.parent)
                    if (!named.Contains(parent) && !found.Contains(parent)) found.Add(parent);
            containers = found.ToArray();
            containerPositions = new Vector3[containers.Length];
            containerRotations = new Quaternion[containers.Length];
            for (int i = 0; i < containers.Length; i++)
            {
                containerPositions[i] = containers[i].localPosition;
                containerRotations[i] = containers[i].localRotation;
            }
        }

        private bool PhysicsOwnsPose => ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising);

        private bool holdingRevivedStance;
        private float revivedStanceUntil;
        private Vector3 revivedAt;
        private Vector3 supportDelta;
        private Transform support;
        internal Vector3 PendingSupportDelta => supportDelta;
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
            var remoteMantle = isRemote ? remote.Mantle : default;
            RemoteMantling = remoteMantle.Active != 0;
            bool traversing = RemoteMantling || !isRemote && traversal != null && traversal.KeepsPose;
            bool eligible = useUhpa && !failed && !legacy.SeatedHipHeight.HasValue &&
                (isRemote || mover.enabled) && CanUseUhpa(source.IsGrounded || traversing, PhysicsOwnsPose);
            if (!eligible)
            {
                net?.PublishMantle(default);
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
            HandFlags(held != null ? held.HandCount : 0, actionArms, out byte rightHeld, out byte leftHeld);
            if (held != null && held.HandCount == 1 && !actionArms && hands.UsesLeftHand) (leftHeld, rightHeld) = (rightHeld, leftHeld);
            LowPosture posture = isRemote ? remote.Posture : stealth != null ? stealth.Posture : LowPosture.Standing;
            gait.CrouchRequested = posture == LowPosture.Crouch;
            var input = new UHPAGaitInput
            {
                RootPosition = model.transform.position, RootRotation = model.transform.rotation,
                ActualVelocity = source.WorldVelocity, YawRate = source.YawRate,
                GroundPoint = source.GroundPoint, GroundNormal = source.GroundNormal,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                SupportDeltaPosition = carried, HasSupportTransport = (byte)(platform ? 1 : 0),
                SupportId = platform ? (ulong)(uint)platform.GetEntityId().GetHashCode() : 0,
                SupportPosition = platform ? platform.position : Vector3.zero,
                HasGroundedSample = 1, Grounded = (byte)(source.IsGrounded ? 1 : 0),
                RightHandHeld = rightHeld, LeftHandHeld = leftHeld,
                LeftLegMissing = (byte)(legLoss != null && legLoss.LeftMissing ? 1 : 0),
                RightLegMissing = (byte)(legLoss != null && legLoss.RightMissing ? 1 : 0),
                CrawlImmediate = (byte)(Time.time < immediateUntil ? 1 : 0),
                CrawlRequested = CrawlRequest(posture == LowPosture.Crawl, !isRemote && stealth != null && stealth.CrawlIntent),
                Running = (byte)(Vector3.ProjectOnPlane(source.WorldVelocity, Vector3.up).magnitude > mover.WalkSpeed * 1.15f ? 1 : 0)
            };
            if (!isRemote && traversal != null)
            {
                traversal.SetHands(rightHeld, leftHeld);
                traversal.PreFrame(Time.deltaTime, CanStartTraversal(input));
            }
            if (!isRemote)
            {
                if (traversal == null || !traversal.OwnsBody) UpdateFeetFirst(Time.deltaTime);
                else { feetFirst = false; mover.FeetFirst = false; }
            }
            // The root may have moved in PreFrame: the input describes the body where it stands now.
            input.RootPosition = model.transform.position; input.RootRotation = model.transform.rotation;
            if (RemoteMantling)
            {
                input.Mantle = remoteMantle;
                input.Grounded = 1;
                input.GroundNormal = Vector3.up;
            }
            FeedTerrain(ref input);
            if (!isRemote) net?.PublishMantle(input.Mantle);
            gait.PoseFps = legacy.PoseFps;
            gait.SetInput(input);
            character.Tick(Time.deltaTime);
            character.Graph.Evaluate(Time.deltaTime);
            ApplyPoseFade(Time.deltaTime);
            if (legLoss != null) legLoss.ApplyLegVisual();
            // The mover reads this next frame; UHPA never moves the root, it only says how fast the limbs can carry it.
            mover.ExternalSpeedCap = gait.GaitOutput.CrawlBlend > 0f || input.CrawlRequested != 0
                ? gait.GaitOutput.CrawlSpeedCap : float.PositiveInfinity;
        }

        // Feet-first descent (UHPA CrawlDescendBackward): the body turns itself to face uphill while the gaze and the
        // player's intent stay put (the mover inverts the move input into the body frame), then turns back at the bottom.
        private const float TurnDegreesPerSecond = 270f;
        private bool feetFirst;
        private float lastRequested;
        private Vector3 lastFacing;
        private void UpdateFeetFirst(float dt)
        {
            bool requested = gait != null && gait.GaitOutput.CrawlDescendBackward != 0;
            // Hysteresis: the request can drop for a moment while the body is half turned on the landing.
            if (requested) { feetFirst = true; lastRequested = Time.time; lastFacing = gait.GaitOutput.CrawlFacing; }
            if (!requested && Time.time - lastRequested < .75f) requested = feetFirst;
            if (feetFirst && dt > 0f)
            {
                float current = transform.eulerAngles.y;
                float target = requested
                    ? Mathf.Atan2(lastFacing.x, lastFacing.z) * Mathf.Rad2Deg
                    : current + mover.LookYaw;
                float next = Mathf.MoveTowardsAngle(current, target, TurnDegreesPerSecond * dt);
                mover.TurnBody(Mathf.DeltaAngle(current, next));
                if (!requested && Mathf.Abs(mover.LookYaw) < 15f) feetFirst = false;
            }
            mover.FeetFirst = feetFirst;
        }
        public bool FeetFirstDescent => feetFirst;

        // Pose-difference fade: the lying ragdoll pose is captured on hand-over and faded into the crawl pose the graph
        // produces (per-bone local rotations, hips position), so the body never passes through a standing pose.
        private Transform[] fadeBones;
        private Vector3[] fadePositions;
        private Quaternion[] fadeRotations;
        private float fadeElapsed, fadeSeconds, immediateUntil;
        private int fadeContainerCount;
        public bool PoseFading => fadeBones != null;
        public void BeginPoseFade(float seconds)
        {
            immediateUntil = Time.time + .5f;
            var list = new System.Collections.Generic.List<Transform>();
            CaptureContainers();
            fadeContainerCount = containers != null ? containers.Length : 0;
            if (containers != null) list.AddRange(containers);
            if (rigBinding != null)
            {
                foreach (var pair in rigBinding.Bones) if (pair.Value != null) list.Add(pair.Value);
            }
            else if (anatomy != null && model != null)
            {
                // Lost before UHPA ever took the rig (no binding yet): the same bones, found by their anatomy paths.
                foreach (var bone in anatomy.Bones)
                {
                    var joint = model.transform.Find(bone.Path);
                    if (joint != null) list.Add(joint);
                }
            }
            if (list.Count == 0) return;
            fadeBones = list.ToArray();
            fadePositions = new Vector3[fadeBones.Length];
            fadeRotations = new Quaternion[fadeBones.Length];
            for (int i = 0; i < fadeBones.Length; i++)
            {
                fadePositions[i] = fadeBones[i].localPosition;
                fadeRotations[i] = fadeBones[i].localRotation;
            }
            fadeElapsed = 0f;
            fadeSeconds = Mathf.Max(.05f, seconds);
        }

        public void CancelPoseFade() { if (fadeBones != null) SnapContainers(); fadeBones = null; }

        private void ApplyPoseFade(float dt)
        {
            if (fadeBones == null) return;
            fadeElapsed += dt;
            float t = Mathf.Clamp01(fadeElapsed / fadeSeconds);
            float w = t * t * t * (t * (t * 6f - 15f) + 10f);
            for (int i = 0; i < fadeBones.Length; i++)
            {
                var bone = fadeBones[i];
                // The graph rewrites the anatomy bones every frame; a container is only moved here, so it fades to its
                // authored pose rather than to whatever the previous frame left.
                Quaternion toRotation = i < fadeContainerCount ? containerRotations[i] : bone.localRotation;
                Vector3 toPosition = i < fadeContainerCount ? containerPositions[i] : bone.localPosition;
                bone.localRotation = Quaternion.Slerp(fadeRotations[i], toRotation, w);
                bone.localPosition = Vector3.Lerp(fadePositions[i], toPosition, w);
            }
            if (t >= 1f) fadeBones = null;
        }

        // A cancelled or aborted fade must not leave a container at a half-way pose.
        private void SnapContainers()
        {
            if (containers == null) return;
            for (int i = 0; i < containers.Length; i++)
                containers[i].SetLocalPositionAndRotation(containerPositions[i], containerRotations[i]);
        }

        // The context key starts something only for a healthy, grounded, standing body that is not already busy.
        private bool CanStartTraversal(in UHPAGaitInput input)
            => mover.IsGrounded && !mover.ExternalMotion && input.CrawlRequested == 0 && !gait.CrouchRequested && !(legLoss != null && legLoss.AnyMissing)
               && gait.CrouchWeight <= 0f && gait.GaitOutput.CrawlBlend <= 0f && !feetFirst && !PoseFading;

        // Frame order of the reference host: Clear -> Collect -> Schedule/Complete -> Fill -> SetInput.
        private void FeedTerrain(ref UHPAGaitInput input)
        {
            if (batch == null || hips == null) return;
            terrainProbes ??= new UHPATerrainProbes(GetComponentsInChildren<Collider>(true));
            batch.Clear();
            terrainProbes.Collect(batch, gait.GaitState, gait.Body, gait.Settings, hips.position,
                model.transform.position, model.transform.rotation, bodyHeight, in gait.MantlePlan);
            // The shortened capsule can enter below a slab that the normal overhead terrain rays would
            // mistake for a step. Keep the feet looking for reachable support underneath it.
            float groundCeiling = gait.CrouchRequested || gait.CrouchWeight > 0f
                ? input.GroundPoint.y + .8f * (capsulePosture != null
                    ? capsulePosture.TopFor(LowPosture.Crouch) * transform.lossyScale.y
                    : bodyHeight * CrawlCapsule.DefaultCrouchHeightRatio)
                : float.PositiveInfinity;
            if (!float.IsPositiveInfinity(groundCeiling)) batch.LimitDownwardOrigins(groundCeiling);
            gait.GroundProbe.MaximumOriginHeight = groundCeiling;
            traversal?.Collect(batch);
            // Wall avoidance (arms and legs keep clear of a close wall); a mantle or vault owns the wall it climbs.
            bool wallsAllowed = input.Mantle.Active == 0 && (traversal == null || !traversal.OwnsBody);
            wallProbes ??= new UHPAWallProbes(GetComponentsInChildren<Collider>(true));
            if (wallsAllowed)
                wallProbes.Collect(batch, gait.Body, gait.Settings, model.transform.position, model.transform.rotation, mover.GroundPoint);
            batch.Schedule();
            batch.Complete();
            // Once a vault owns the wall its top must not become an ordinary gait landing (the showcase does the same).
            if (traversal == null || !traversal.SuppressTerrainFeet) terrainProbes.Fill(batch, ref input);
            if (wallsAllowed) wallProbes.Fill(batch, ref input);
            traversal?.PostFill(batch, Time.deltaTime, ref input);
        }

        private bool Acquire()
        {
            legacy.enabled = false;
            // Calibration must not capture the crouch/recovery pose at a handoff.
            if (containers != null)
                for (int i = 0; i < containers.Length; i++)
                    containers[i].SetLocalPositionAndRotation(containerPositions[i], containerRotations[i]);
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
            if (RigBinder.TryBind(model.transform, anatomy, out var binding, out _))
            {
                rigBinding = binding;
                hips = binding[BoneRole.Hips];
                bodyHeight = binding.Height;
                batch ??= WatcherSurfaceBatch.Acquire();
            }
            terrainProbes = null;
            wallProbes = null;
            styleRevision=-1;
            character.SetMotionSource(gait);
            if (batch != null && controller != null && (remote == null || !remote.isActiveAndEnabled))
            {
                traversal = new WatcherTraversal(mover, controller, model.transform, gait, groundMask);
                mover.JumpRouted = true;
            }
            return true;
        }

        private void Release()
        {
            if (character && character.enabled) character.enabled = false;
            traversal?.Abort();
            traversal = null;
            if (mover) mover.JumpRouted = false;
            gait = null;
            terrainProbes = null;
            wallProbes = null;
            if (mover) mover.FeetFirst = false;
            feetFirst = false;
            // The captured lying pose survives a frame without a floor; a new physics pose makes it obsolete.
            if (PhysicsOwnsPose) fadeBones = null;
            if (legLoss != null) legLoss.ShowLegVisual();
            if (mover) mover.ExternalSpeedCap = float.PositiveInfinity;
            if (batch != null) { WatcherSurfaceBatch.Release(); batch = null; }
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

    // One shared surface-query batch for every Watcher body in the scene (no per-body physics reads).
    internal static class WatcherSurfaceBatch
    {
        private static UHPASurfaceQueryBatch shared;
        private static int users;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { shared = null; users = 0; }
        // Other players may overlap a replica during interpolation. Their capsules are not terrain.
        internal static bool IgnorePlayerCapsule(Collider collider)
            => collider is CharacterController && collider.TryGetComponent<DarkFantasy.Net.NetPlayer>(out _);

        public static UHPASurfaceQueryBatch Acquire()
        {
            if (shared == null || shared.IsDisposed)
                shared = new UHPASurfaceQueryBatch(Physics.defaultPhysicsScene,
                    UHPATerrainProbes.MaximumProbes + UHPAWallProbes.MaximumProbes + WatcherTraversal.MaximumProbes,
                    ignoreCollider: IgnorePlayerCapsule);
            users++;
            return shared;
        }
        public static void Release()
        {
            if (--users > 0) return;
            users = 0;
            shared?.Dispose();
            shared = null;
        }
    }
}
