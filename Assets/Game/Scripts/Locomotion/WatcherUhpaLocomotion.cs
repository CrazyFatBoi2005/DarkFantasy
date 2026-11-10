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
        [Tooltip("UHPA owns healthy grounded locomotion, including the stealth crawl. Carry and throw layers own occupied arms; ragdoll, air and other states use the legacy rig.")]
        [SerializeField] private bool useUhpa = true;
        private PlayerZombieMover mover;
        private ProceduralRig legacy;
        private ZombieRagdoll ragdoll;
        private StealthTarget stealth;
        private ItemHands hands;
        private ItemThrowMotion throwing;
        private UHPACharacter character;
        private WatcherStyleMotionSource gait;
        [SerializeField] private WatcherGaitProfile characterStyle;
        private int styleRevision = -1;
        public void SetStyleProfile(WatcherGaitProfile profile) { characterStyle=profile; styleRevision=-1; }
        private bool failed;
        private UHPASurfaceQueryBatch batch;
        private UHPATerrainProbes terrainProbes;
        private Transform hips;
        private RigBinding rigBinding;
        private float bodyHeight;
        public bool UhpaOwnsPose => character != null && character.enabled && character.Graph != null;
        public float CarryGaitPhase => gait != null ? gait.Phase : 0f;

        public void Configure(Animator target, RigDefinition profile) { model = target; anatomy = profile; }
        // Read-only views for diagnostics and tests of what the runtime currently produces.
        public UHPAGaitOutput GaitOutput => gait != null ? gait.GaitOutput : default;
        public UHPAGaitState GaitState => gait != null ? gait.GaitState : default;
        public UHPABodyData Body => gait != null ? gait.Body : default;
        public UHPAGaitSettings GaitSettings => gait != null ? gait.Settings : default;
        public Transform RigBone(BoneRole role) => rigBinding != null ? rigBinding[role] : null;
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
            mover = GetComponent<PlayerZombieMover>();
            legacy = GetComponent<ProceduralRig>();
            ragdoll = GetComponent<ZombieRagdoll>();
            stealth = GetComponent<StealthTarget>();
            hands = GetComponent<ItemHands>();
            throwing = GetComponent<ItemThrowMotion>();
        }

        private bool PhysicsOwnsPose => ragdoll != null && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising);

        private void LateUpdate()
        {
            if (mover == null || legacy == null || model == null || anatomy == null) return;
            bool eligible = useUhpa && !failed && mover.enabled && CanUseUhpa(mover.IsGrounded, PhysicsOwnsPose);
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
            HandFlags(held != null ? held.HandCount : 0, actionArms, out byte rightHeld, out byte leftHeld);
            var input = new UHPAGaitInput
            {
                RootPosition = model.transform.position, RootRotation = model.transform.rotation,
                ActualVelocity = mover.WorldVelocity, YawRate = mover.YawRate,
                GroundPoint = mover.GroundPoint, GroundNormal = mover.GroundNormal,
                SupportRotation = quaternion.identity, SupportDeltaRotation = quaternion.identity,
                HasGroundedSample = 1, Grounded = 1,
                RightHandHeld = rightHeld, LeftHandHeld = leftHeld,
                CrawlRequested = CrawlRequest(stealth != null && stealth.SneakRequested, stealth != null && stealth.CrawlIntent),
                Running = (byte)(Vector3.ProjectOnPlane(mover.WorldVelocity, Vector3.up).magnitude > mover.WalkSpeed * 1.15f ? 1 : 0)
            };
            FeedTerrain(ref input);
            gait.SetInput(input);
            character.Tick(Time.deltaTime);
            character.Graph.Evaluate(Time.deltaTime);
            // The mover reads this next frame; UHPA never moves the root, it only says how fast the limbs can carry it.
            mover.ExternalSpeedCap = gait.GaitOutput.CrawlBlend > 0f || input.CrawlRequested != 0
                ? gait.GaitOutput.CrawlSpeedCap : float.PositiveInfinity;
        }

        // Frame order of the reference host: Clear -> Collect -> Schedule/Complete -> Fill -> SetInput.
        private void FeedTerrain(ref UHPAGaitInput input)
        {
            if (batch == null || hips == null) return;
            terrainProbes ??= new UHPATerrainProbes(GetComponentsInChildren<Collider>(true));
            batch.Clear();
            terrainProbes.Collect(batch, gait.GaitState, gait.Body, gait.Settings, hips.position,
                model.transform.position, model.transform.rotation, bodyHeight);
            batch.Schedule();
            batch.Complete();
            terrainProbes.Fill(batch, ref input);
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
            if (RigBinder.TryBind(model.transform, anatomy, out var binding, out _))
            {
                rigBinding = binding;
                hips = binding[BoneRole.Hips];
                bodyHeight = binding.Height;
                batch ??= WatcherSurfaceBatch.Acquire();
            }
            terrainProbes = null;
            styleRevision=-1;
            character.SetMotionSource(gait);
            return true;
        }

        private void Release()
        {
            if (character && character.enabled) character.enabled = false;
            gait = null;
            terrainProbes = null;
            if (mover) mover.ExternalSpeedCap = float.PositiveInfinity;
            if (batch != null) { WatcherSurfaceBatch.Release(); batch = null; }
            if (legacy && !PhysicsOwnsPose) legacy.enabled = true;
        }
        private void OnDisable() => Release();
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
        public static UHPASurfaceQueryBatch Acquire()
        {
            if (shared == null || shared.IsDisposed)
                shared = new UHPASurfaceQueryBatch(Physics.defaultPhysicsScene, UHPATerrainProbes.MaximumProbes);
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
