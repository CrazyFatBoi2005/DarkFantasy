using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using DarkFantasy.Items;
using DarkFantasy.Net;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Procedural locomotion off, bone physics on: debug death or temporary knockdown.
    ///
    /// The physics lives on a PARALLEL scale-1 skeleton (see <c>RagdollBuilder</c> — PhysX on
    /// this model's x100-scaled bones fired the first two corpses through the floor at
    /// 258-289 m/s), inactive and kinematic while alive. <see cref="Enter"/> snaps that skeleton
    /// to the visual pose, inherits the body's velocity, releases it — and from then on every
    /// visual bone copies its physics twin world-space in LateUpdate. One body, one skeleton to
    /// the outside world: other players watch the same tumble the owner feels.
    ///
    /// The owner's camera freezes its local offset from the physics skull at death and rides the
    /// tumble — the player watches the floor arrive with their own dead eyes, which is the right
    /// experience for a game about being dead.
    ///
    /// K/R remain local debug death/recovery controls. Stone knockdowns automatically start
    /// the authored recovery animation after their gameplay timer.
    /// </summary>
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "DarkFantasy.Locomotion", sourceAssembly: "Assembly-CSharp", sourceClassName: "PlayerRagdoll")]
    public partial class PlayerRagdoll : MonoBehaviour
    {
        [Tooltip("Rigidbodies of the parallel physics skeleton, same order as Visual Bones.")]
        [SerializeField] private List<Rigidbody> physicsBones = new();

        [Tooltip("The model's bones, driven from the physics skeleton after death.")]
        [SerializeField] private List<Transform> visualBones = new();

        [SerializeField] private GameObject physicsRoot;
        [SerializeField] private MonoBehaviour mover;
        [SerializeField] private ProceduralRig rig;
        [SerializeField] private CharacterController capsule;
        [SerializeField] private Transform head;
        [SerializeField] private Camera eyeCamera;
        [SerializeField] private PlayerHeadCamera eye;

        private PlayerRecovery recovery;

        public bool Dead { get; private set; }
        public bool KnockedDown { get; private set; }
        public bool Rising => rising;
        public bool CanRagdoll => physicsRoot != null && physicsBones.Count > 0;
        public Collider HeadHitCollider => livingHead;
        private float recoverAt;
        private SphereCollider livingHead;
        private SphereCollider skullShape;
        private ItemHands hands;
        private HeadYawLook headLook;
        private bool restoreMover, restoreRig, restoreEye, restoreCapsule, restoreHands, restoreHeadLook;
        private bool ownsCursor;

        private void Awake()
        {
            recovery = GetComponent<PlayerRecovery>();
            if (recovery == null) recovery = gameObject.AddComponent<PlayerRecovery>();
            hands = GetComponent<ItemHands>();
            headLook = GetComponent<HeadYawLook>();
            RefreshHeadZone();
            if (GetComponent<PlayerImpactReceiver>() == null) gameObject.AddComponent<PlayerImpactReceiver>();
        }

        public bool GetHeadSphere(out Vector3 centre, out float radius)
        {
            centre = default;
            radius = 0f;
            var assembly = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (head == null || (assembly && !assembly.HasHead)) return false;
            if (skullShape == null)
            {
                for (int i = 0; i < physicsBones.Count && i < visualBones.Count; i++)
                    if (visualBones[i] == head && physicsBones[i] != null)
                    {
                        skullShape = physicsBones[i].GetComponent<SphereCollider>();
                        physicsHead = physicsBones[i];
                        break;
                    }
            }
            if (skullShape != null)
            {
                Vector3 scale = skullShape.transform.lossyScale;
                radius = skullShape.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z)));
                centre = head.position + head.rotation * Vector3.Scale(skullShape.center, scale);
            }
            else
            {
                radius = .22f * Mathf.Abs(transform.lossyScale.y);
                centre = head.position + head.up * radius;
            }
            return true;
        }

        public void RefreshHeadZone()
        {
            if (!GetHeadSphere(out Vector3 centre, out float radius))
            { if (livingHead) livingHead.enabled = false; return; }
            if (livingHead == null)
            {
                var zone = new GameObject("Head impact zone") { layer = gameObject.layer, hideFlags = HideFlags.DontSave };
                zone.transform.SetParent(transform, false);
                livingHead = zone.AddComponent<SphereCollider>();
            }
            // Keep physics away from the model's x100 bone scale and owner-only skull hiding.
            livingHead.transform.SetPositionAndRotation(centre, head.rotation);
            Vector3 scale = livingHead.transform.lossyScale;
            livingHead.radius = radius / Mathf.Max(.001f, Mathf.Max(Mathf.Abs(scale.x), Mathf.Max(Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
            livingHead.enabled = !Dead;
            // A controller and its animated child head are separate PhysX shapes. Without
            // this exclusion the controller can block its own movement against its skull.
            // Reapply after revival because disabling either collider clears ignore state.
            if (!Dead && capsule != null && capsule.enabled && !Physics.GetIgnoreCollision(livingHead, capsule))
                Physics.IgnoreCollision(livingHead, capsule, true);
        }

        public bool KnockDown(Vector3 velocityChange, float seconds = 3f)
        {
            if (!isActiveAndEnabled || Dead || !CanRagdoll) return false;
            EnterRagdoll();
            if (!Dead) return false;
            KnockedDown = true;
            recoverAt = Time.time + Mathf.Max(.05f, seconds);
            velocityChange = Vector3.ClampMagnitude(velocityChange, 6f);
            foreach (Rigidbody bone in physicsBones)
                if (bone != null && !bone.isKinematic) bone.linearVelocity += velocityChange;
            return true;
        }

        private readonly CameraWallClamp cameraClamp = new();
        private Rigidbody physicsHead;
        private Vector3 cameraLocalPosition;
        private Quaternion cameraLocalRotation;

        /// <summary>Every transform under the model and its authored local pose, captured the
        /// moment of death — i.e. the LIVING pose. The rig only ever writes hips, legs and the
        /// sprung bones; the spine, neck, shoulders and fingers are touched by nobody, so
        /// without this snapshot a recovered character keeps its corpse-crumpled spine forever.</summary>
        private Transform[] snapshotBones;
        private Vector3[] snapshotPositions;
        private Quaternion[] snapshotRotations;
        private bool rising;

        public void Enter()
        {
            var body = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (body && body.World) { body.TryDie(); return; }
            EnterRagdoll();
        }

        private void EnterRagdoll(Vector3? entryVelocity = null)
        {
            if (Dead || physicsRoot == null)
            {
                return;
            }

            if (mover is PlayerBodyMover enteringMover) enteringMover.EndRecoveryLook();
            restoreMover = mover != null && mover.enabled;
            restoreRig = rig != null && rig.enabled;
            restoreEye = eye != null && eye.enabled;
            restoreCapsule = capsule != null && capsule.enabled;
            restoreHands = hands != null && hands.enabled;
            restoreHeadLook = headLook != null && headLook.enabled;
            ownsCursor = eyeCamera != null && eyeCamera.isActiveAndEnabled;
            Dead = true;
            KnockedDown = false;
            if (livingHead != null) livingHead.enabled = false;
            if (hands != null) hands.enabled = false;
            if (headLook != null) headLook.enabled = false;
            CaptureLivingPose();

            Vector3 inherited = entryVelocity ?? (mover is ILocomotionSource source ? source.WorldVelocity : Vector3.zero);

            if (rig != null) rig.enabled = false;
            if (mover != null) mover.enabled = false;
            if (eye != null) eye.enabled = false;
            if (capsule != null) capsule.enabled = false;

            // Pose the skeleton BEFORE waking it. Order is load-bearing: SetActive(true) is the
            // moment PhysX creates the bodies and initialises every CharacterJoint from the
            // transforms as they stand — activate first and the joints are born in whatever
            // pose the LAST death froze (or the build pose, on the first), and the teleport
            // that follows reads as a violent one-frame wrench the solver answers with a
            // 3-to-70-metre limb explosion. The twenty-first play test's "разрывает и
            // растягивает" reproduced exactly this, growing with every K/R cycle. Posing the
            // inactive transforms first, the joints wake already agreeing with the body.
            for (int i = 0; i < physicsBones.Count && i < visualBones.Count; i++)
            {
                if (physicsBones[i] == null || visualBones[i] == null)
                {
                    continue;
                }

                physicsBones[i].transform.SetPositionAndRotation(
                    visualBones[i].position, visualBones[i].rotation);
            }

            physicsRoot.SetActive(true);

            foreach (Rigidbody bone in physicsBones)
            {
                if (bone == null)
                {
                    continue;
                }

                if (bone.transform == head || physicsHead == null && bone.name.Contains("Head"))
                {
                    physicsHead = bone;
                }

                // Re-arm the colliders RiseRoutine turned off: without this the second death
                // falls as a ghost — no contacts at all — straight through the platform, which
                // is exactly how the twentieth play test found it.
                foreach (Collider collider in bone.GetComponents<Collider>())
                {
                    collider.enabled = true;
                }

                bone.isKinematic = false;
                bone.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                bone.maxDepenetrationVelocity = 3f;
                bone.linearVelocity = inherited;
            }

            if (eyeCamera != null && physicsHead != null)
            {
                Transform skull = physicsHead.transform;
                cameraLocalPosition = skull.InverseTransformPoint(eyeCamera.transform.position);
                cameraLocalRotation = Quaternion.Inverse(skull.rotation) * eyeCamera.transform.rotation;
            }

            if (ownsCursor)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        /// <summary>
        /// The corpse gets up: physics off, capsule planted on the floor under the pelvis, and
        /// an authored get-up clip carries the body from the floor into its stance before the
        /// procedural gait takes over. The planner notices its feet are stale on its own (the
        /// drift check) and replants; nothing here needs to tell it.
        /// </summary>
        public void StandUp()
        {
            if (!Dead || rising)
            {
                return;
            }

            StartCoroutine(RiseRoutine());
        }

        private System.Collections.IEnumerator RiseRoutine(Vector3? checkpointPlacement = null)
        {
            Vector3 pelvis = physicsBones.Count > 0 && physicsBones[0] != null
                ? physicsBones[0].position : transform.position;
            if (recovery == null) recovery = gameObject.AddComponent<PlayerRecovery>();
            var placement = checkpointPlacement.GetValueOrDefault();
            if (!checkpointPlacement.HasValue && !recovery.TryFindPlacement(pelvis, capsule, out placement))
            {
                // Stay physical if a ceiling or surrounding wall makes standing impossible.
                recoverAt = Time.time + .5f;
                yield break;
            }
            rising = true;
            foreach (Rigidbody bone in physicsBones)
            {
                if (bone == null) continue;
                bone.isKinematic = true;
                foreach (Collider collider in bone.GetComponents<Collider>()) collider.enabled = false;
            }
            physicsRoot.SetActive(false);
            if (snapshotBones != null && snapshotBones.Length > 0)
                yield return recovery.Play(GetComponentInChildren<Animator>(), head, eyeCamera, eye,
                    snapshotBones, snapshotPositions, snapshotRotations, placement, ownsCursor && restoreMover);
            else transform.position = placement;

            // An obstacle can move into the get-up area during the animation. Do not
            // awaken a controller penetrating that obstacle; finish when its space is clear.
            while (restoreCapsule && !recovery.CanStandAt(transform.position, capsule))
            {
                if (mover is PlayerBodyMover waitingMover && waitingMover.RecoveryLookActive && eyeCamera != null)
                    eyeCamera.transform.rotation = waitingMover.RecoveryViewRotation;
                yield return null;
            }
            RestoreControl();
        }

        // Everything RiseRoutine hands back once the body stands, in one place so a crawl hand-over shares it.
        private void RestoreControl()
        {
            FinishFallPresentation();
            if (mover is PlayerBodyMover recoveredMover) recoveredMover.EndRecoveryLook();
            if (capsule != null)
            {
                capsule.enabled = restoreCapsule;
                // Re-enabled controllers report airborne until their next Move. Establish
                // contact before the rig can seed a false landing/crouched foot stance.
                if (restoreCapsule) capsule.Move(Vector3.down * Mathf.Max(.03f, capsule.skinWidth + .01f));
            }
            if (mover is PlayerBodyMover reseededMover) reseededMover.ResetMotionAfterRecovery();
            if (rig != null) rig.enabled = restoreRig;
            NetPlayer net = GetComponent<NetPlayer>();
            bool remote = net != null && net.IsSpawned && !net.IsOwner;
            bool blocked = remote || (net != null && net.IsSpawned && net.Caught && !net.IsMonster);
            if (mover != null) mover.enabled = restoreMover && !blocked;
            if (eye != null) eye.enabled = restoreEye && !remote;
            if (hands != null) hands.enabled = restoreHands && !remote;
            if (headLook != null) headLook.enabled = restoreHeadLook && !remote;

            if (ownsCursor && !remote)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            rising = false;
            Dead = false;
            KnockedDown = false;
            RefreshHeadZone();
        }

        /// <summary>A lost leg makes standing impossible: set by the leg-loss component so the legacy R key cannot get up.</summary>
        public bool BlockManualRise { get; set; }

        /// <summary>The pelvis of the physics skeleton (the model root stays where the body fell).</summary>
        public Vector3 PelvisPosition => physicsBones.Count > 0 && physicsBones[0] != null ? physicsBones[0].position : transform.position;

        /// <summary>The head of the physics skeleton, for choosing the lying body's heading.</summary>
        public Vector3 HeadPosition => physicsHead != null ? physicsHead.position : head != null ? head.position : transform.position;

        /// <summary>The fastest physics bone (m/s linear, rad/s angular), for tuning and tests.</summary>
        public void MaxBoneSpeeds(out float linear, out float angular)
        {
            linear = angular = 0f;
            foreach (Rigidbody bone in physicsBones)
                if (bone != null && !bone.isKinematic)
                {
                    linear = Mathf.Max(linear, bone.linearVelocity.magnitude);
                    angular = Mathf.Max(angular, bone.angularVelocity.magnitude);
                }
        }

        /// <summary>True once every physics bone is slow (m/s, rad/s): the ragdoll has come to rest.</summary>
        public bool IsSettled(float linearSpeed, float angularSpeed)
        {
            if (!Dead || rising) return false;
            foreach (Rigidbody bone in physicsBones)
                if (bone != null && !bone.isKinematic
                    && (bone.linearVelocity.sqrMagnitude > linearSpeed * linearSpeed
                        || bone.angularVelocity.sqrMagnitude > angularSpeed * angularSpeed)) return false;
            return true;
        }

        /// <summary>
        /// Ends the ragdoll without any get-up clip: the player root moves under the settled pelvis, turned to
        /// rootRotation, and every model bone keeps its settled world pose, so the next owner of the pose (UHPA
        /// crawl) starts from the lying body. The eye camera is handed over with a blend from where it hung.
        /// </summary>
        public bool HandOverToLocomotion(Quaternion rootRotation, float cameraBlendSeconds)
        {
            if (!Dead || rising || physicsRoot == null) return false;
            Vector3 pelvis = PelvisPosition;
            if (!recovery.TryFindPlacement(pelvis, capsule, out Vector3 placement))
                placement = Physics.Raycast(pelvis + Vector3.up * .5f, Vector3.down, out RaycastHit floor, 3f, ~0, QueryTriggerInteraction.Ignore)
                    ? floor.point : new Vector3(pelvis.x, transform.position.y, pelvis.z);
            Vector3 cameraPosition = eyeCamera != null ? eyeCamera.transform.position : default;
            Quaternion cameraRotation = eyeCamera != null ? eyeCamera.transform.rotation : Quaternion.identity;
            Animator animator = GetComponentInChildren<Animator>();
            Transform[] bones = snapshotBones;
            var positions = new Vector3[bones.Length];
            var rotations = new Quaternion[bones.Length];
            for (int i = 0; i < bones.Length; i++) { positions[i] = bones[i].position; rotations[i] = bones[i].rotation; }
            foreach (Rigidbody bone in physicsBones)
            {
                if (bone == null) continue;
                bone.isKinematic = true;
                foreach (Collider collider in bone.GetComponents<Collider>()) collider.enabled = false;
            }
            physicsRoot.SetActive(false);
            transform.SetPositionAndRotation(placement, rootRotation);
            for (int i = 0; i < bones.Length; i++)
                if (animator == null || bones[i] != animator.transform) bones[i].SetPositionAndRotation(positions[i], rotations[i]);
            if (eyeCamera != null && mover is PlayerBodyMover look)
            {
                look.BeginRecoveryLook(cameraRotation);
                look.EndRecoveryLook();
                look.ConfineGazeAfterHandOver();
            }
            RestoreControl();
            if (eye != null && eyeCamera != null) eye.BeginHandoverBlend(cameraPosition, cameraRotation, cameraBlendSeconds);
            return true;
        }

        private void CaptureLivingPose()
        {
            Transform model = visualBones.Count > 0 && visualBones[0] != null
                ? visualBones[0].root
                : null;
            Animator animator = GetComponentInChildren<Animator>();
            Transform modelRoot = animator != null ? animator.transform : model;
            if (modelRoot == null)
            {
                snapshotBones = new Transform[0];
                return;
            }

            snapshotBones = modelRoot.GetComponentsInChildren<Transform>(true);
            snapshotPositions = new Vector3[snapshotBones.Length];
            snapshotRotations = new Quaternion[snapshotBones.Length];
            for (int i = 0; i < snapshotBones.Length; i++)
            {
                snapshotPositions[i] = snapshotBones[i].localPosition;
                snapshotRotations[i] = snapshotBones[i].localRotation;
            }
        }

        private void Update()
        {
            if (FallActive) TickFallRecovery();
            else if (KnockedDown && !rising && Time.time >= recoverAt) StandUp();
            if (rising && mover is PlayerBodyMover risingMover) risingMover.TickRecoveryLook();
            if (eyeCamera == null || !eyeCamera.isActiveAndEnabled) return;
            if (DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this)) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || DarkFantasy.UI.GameplayInputGate.Blocks(this))
            {
                return;
            }

            if (!Dead && DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this) && mover != null && mover.isActiveAndEnabled && keyboard.kKey.wasPressedThisFrame)
            {
                Enter();
            }
            else if (Dead && !BlockManualRise && !(GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.Controls) && !KnockedDown && !rising && ownsCursor && keyboard.rKey.wasPressedThisFrame)
            {
                StandUp();
            }
        }

        public void SetEventFocusLook(Quaternion worldView)
        {
            if (Dead && !rising && physicsHead != null)
                cameraLocalRotation = Quaternion.Inverse(physicsHead.rotation) * worldView;
        }

        private void LateUpdate()
        {
            TickFallWarning();
            // While rising, the gather-blend in RiseRoutine owns the bones — copying the frozen
            // physics pose over it every frame would pin the corpse mid-crumple until the timer
            // ran out and then snap it upright in one frame.
            if (!Dead) return;
            if (rising)
            {
                if (eyeCamera != null && GetHeadSphere(out Vector3 centre, out _))
                    eyeCamera.transform.position = ConstrainEye(centre, eyeCamera.transform.position);
                return;
            }

            // The visual skeleton is the physics skeleton now. World-space copies, so the
            // model's x100 unit compensation never enters the physics — Unity converts to
            // whatever local values the scaled parents need.
            for (int i = 0; i < physicsBones.Count && i < visualBones.Count; i++)
            {
                if (physicsBones[i] == null || visualBones[i] == null)
                {
                    continue;
                }

                visualBones[i].SetPositionAndRotation(
                    physicsBones[i].transform.position, physicsBones[i].transform.rotation);
            }

            if (FallActive)
            {
                UpdateFallObserverCamera();
            }
            else if (eyeCamera != null && physicsHead != null)
            {
                Transform skull = physicsHead.transform;
                Vector3 centre = skullShape ? skullShape.transform.TransformPoint(skullShape.center) : skull.position;
                eyeCamera.transform.position = ConstrainEye(centre, skull.TransformPoint(cameraLocalPosition));
                eyeCamera.transform.rotation = skull.rotation * cameraLocalRotation;
            }
        }

        private Vector3 ConstrainEye(Vector3 skull, Vector3 desired)
            => cameraClamp.ResolveFromSkull(transform, skull, desired, CameraWallClamp.NearPlaneRadius(eyeCamera), Physics.DefaultRaycastLayers);
    }
}
