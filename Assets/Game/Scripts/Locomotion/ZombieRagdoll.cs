using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// The death switch: procedural locomotion off, bone physics on.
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
    /// K is the test kill switch, alive only while the possessed mover is. Reviving is a scene
    /// reload; corpses do not get better.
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

        public bool Dead { get; private set; }

        private Rigidbody physicsHead;
        private Vector3 cameraLocalPosition;
        private Quaternion cameraLocalRotation;

        public void Enter()
        {
            if (Dead || physicsRoot == null)
            {
                return;
            }

            Dead = true;

            Vector3 inherited = mover is ILocomotionSource source ? source.WorldVelocity : Vector3.zero;

            if (rig != null) rig.enabled = false;
            if (mover != null) mover.enabled = false;
            if (eye != null) eye.enabled = false;
            if (capsule != null) capsule.enabled = false;

            // Wake the physics skeleton exactly where the body died: pose it from the visual
            // bones while still kinematic, then release everything with the body's momentum.
            physicsRoot.SetActive(true);
            for (int i = 0; i < physicsBones.Count && i < visualBones.Count; i++)
            {
                if (physicsBones[i] == null || visualBones[i] == null)
                {
                    continue;
                }

                physicsBones[i].transform.SetPositionAndRotation(
                    visualBones[i].position, visualBones[i].rotation);
            }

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

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (Dead || mover == null || !mover.isActiveAndEnabled)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && keyboard.kKey.wasPressedThisFrame)
            {
                Enter();
            }
        }

        private void LateUpdate()
        {
            if (!Dead)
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
