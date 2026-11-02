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
    /// the existing recovery blend after their gameplay timer.
    /// </summary>
    public class ZombieRagdoll : MonoBehaviour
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
        [SerializeField] private ZombieHeadCamera eye;

        [Tooltip("Seconds the corpse spends gathering itself from the ragdoll pose back into the stance when it rises.")]
        [SerializeField] private float standUpSeconds = 0.9f;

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
            hands = GetComponent<ItemHands>();
            headLook = GetComponent<HeadYawLook>();
            RefreshHeadZone();
            if (GetComponent<ZombieImpactReceiver>() == null) gameObject.AddComponent<ZombieImpactReceiver>();
        }

        public bool GetHeadSphere(out Vector3 centre, out float radius)
        {
            centre = default;
            radius = 0f;
            if (head == null) return false;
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
            if (!GetHeadSphere(out Vector3 centre, out float radius)) return;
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
            Enter();
            if (!Dead) return false;
            KnockedDown = true;
            recoverAt = Time.time + Mathf.Max(.05f, seconds);
            velocityChange = Vector3.ClampMagnitude(velocityChange, 6f);
            foreach (Rigidbody bone in physicsBones)
                if (bone != null && !bone.isKinematic) bone.linearVelocity += velocityChange;
            return true;
        }

        private Rigidbody physicsHead;
        private Vector3 cameraLocalPosition;
        private Quaternion cameraLocalRotation;

        /// <summary>Every transform under the model and its authored local pose, captured the
        /// moment of death — i.e. the LIVING pose. The rig only ever writes hips, legs and the
        /// sprung bones; the spine, neck, shoulders and fingers are touched by nobody, so
        /// without this snapshot a risen zombie keeps its corpse-crumpled spine forever.</summary>
        private Transform[] snapshotBones;
        private Vector3[] snapshotPositions;
        private Quaternion[] snapshotRotations;
        private bool rising;

        public void Enter()
        {
            if (Dead || physicsRoot == null)
            {
                return;
            }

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

            Vector3 inherited = mover is ILocomotionSource source ? source.WorldVelocity : Vector3.zero;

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
        /// the body BLENDS from wherever the ragdoll left it back into the living pose over
        /// <see cref="standUpSeconds"/> — a zombie gathering itself off the ground — before the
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

        private System.Collections.IEnumerator RiseRoutine()
        {
            rising = true;

            // Freeze the physics where it lies and find the floor under the pelvis: the capsule
            // teleports there, so the body rises where it fell, not where it died.
            Vector3 pelvis = physicsBones.Count > 0 && physicsBones[0] != null
                ? physicsBones[0].position
                : transform.position;
            foreach (Rigidbody bone in physicsBones)
            {
                if (bone != null)
                {
                    bone.isKinematic = true;
                    foreach (Collider collider in bone.GetComponents<Collider>())
                    {
                        collider.enabled = false;
                    }
                }
            }

            physicsRoot.SetActive(false);

            float floorY = transform.position.y;
            if (Physics.Raycast(pelvis + Vector3.up, Vector3.down, out RaycastHit floor, 4f))
            {
                floorY = floor.point.y;
            }

            transform.position = new Vector3(pelvis.x, floorY + 0.02f, pelvis.z);

            // The gather: from the corpse's current locals to the captured living pose. The
            // world already sees the body pinned to the standing capsule, so the blend reads as
            // the zombie pulling itself together and up.
            int count = snapshotBones != null ? snapshotBones.Length : 0;
            var fromPositions = new Vector3[count];
            var fromRotations = new Quaternion[count];
            for (int i = 0; i < count; i++)
            {
                if (snapshotBones[i] == null)
                {
                    continue;
                }

                fromPositions[i] = snapshotBones[i].localPosition;
                fromRotations[i] = snapshotBones[i].localRotation;
            }

            // The camera rises WITH the gathering body, from its corpse pose to exactly where
            // the live eye will mount — the twenty-second play test asked for this instead of
            // the lens waking up at the top after the body already stood. The destination is
            // asked of the camera itself each frame (same trim, same look math), so when
            // ZombieHeadCamera re-enables at the end its first frame agrees to the millimetre.
            Vector3 cameraFromPosition = eyeCamera != null
                ? eyeCamera.transform.position
                : Vector3.zero;
            Quaternion cameraFromRotation = eyeCamera != null
                ? eyeCamera.transform.rotation
                : Quaternion.identity;

            float duration = Mathf.Max(standUpSeconds, 0.05f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float eased = t * t * (3f - 2f * t);
                for (int i = 0; i < count; i++)
                {
                    if (snapshotBones[i] == null)
                    {
                        continue;
                    }

                    snapshotBones[i].localPosition =
                        Vector3.Lerp(fromPositions[i], snapshotPositions[i], eased);
                    snapshotBones[i].localRotation =
                        Quaternion.Slerp(fromRotations[i], snapshotRotations[i], eased);
                }

                if (eyeCamera != null && eye != null
                    && eye.TryGetStandingEyePose(out Vector3 eyeTo, out Quaternion eyeToRot))
                {
                    eyeCamera.transform.SetPositionAndRotation(
                        Vector3.Lerp(cameraFromPosition, eyeTo, eased),
                        Quaternion.Slerp(cameraFromRotation, eyeToRot, eased));
                }

                yield return null;
            }

            for (int i = 0; i < count; i++)
            {
                if (snapshotBones[i] == null)
                {
                    continue;
                }

                snapshotBones[i].localPosition = snapshotPositions[i];
                snapshotBones[i].localRotation = snapshotRotations[i];
            }

            if (capsule != null) capsule.enabled = restoreCapsule;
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
            if (KnockedDown && !rising && Time.time >= recoverAt) StandUp();
            if (eyeCamera == null || !eyeCamera.isActiveAndEnabled) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (!Dead && mover != null && mover.isActiveAndEnabled && keyboard.kKey.wasPressedThisFrame)
            {
                Enter();
            }
            else if (Dead && !KnockedDown && !rising && ownsCursor && keyboard.rKey.wasPressedThisFrame)
            {
                StandUp();
            }
        }

        private void LateUpdate()
        {
            // While rising, the gather-blend in RiseRoutine owns the bones — copying the frozen
            // physics pose over it every frame would pin the corpse mid-crumple until the timer
            // ran out and then snap it upright in one frame.
            if (!Dead || rising)
            {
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

            if (eyeCamera != null && physicsHead != null)
            {
                Transform skull = physicsHead.transform;
                eyeCamera.transform.position = skull.TransformPoint(cameraLocalPosition);
                eyeCamera.transform.rotation = skull.rotation * cameraLocalRotation;
            }
        }
    }
}
