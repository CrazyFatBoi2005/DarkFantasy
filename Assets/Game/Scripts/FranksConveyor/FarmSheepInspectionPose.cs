using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(500)]
    public sealed class FarmSheepInspectionPose : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float leanDegrees = 34f;
        [SerializeField, Min(.01f)] private float enterSeconds = .26f;
        [SerializeField, Min(.01f)] private float releaseSeconds = .22f;
        [SerializeField] private Vector3 inspectionEye = new(.18f, 1.16f, .12f);

        private Camera view;
        private Animator model;
        private Transform chest;
        private (Transform Upper, Transform Lower, Transform Hand) right, left;
        private SkeletonBody skeleton;
        private PlayerRagdoll ragdoll;
        private ItemHands hands;
        private CharacterController capsule;
        private readonly CameraWallClamp wallClamp = new();
        private readonly List<Renderer> hidden = new();
        private readonly List<Renderer> candidates = new();
        private readonly List<(Transform Bone, Quaternion Clean, Quaternion Written)> applied = new();
        private FarmSheepActor lastSheep;
        private float weight;

        public FarmSheepActor Sheep { get; set; }
        public bool Local { get; set; }

        private void Awake()
        {
            view = GetComponentInChildren<Camera>(true);
            skeleton = GetComponent<SkeletonBody>();
            ragdoll = GetComponent<PlayerRagdoll>();
            hands = GetComponent<ItemHands>();
            capsule = GetComponent<CharacterController>();
            model = GetComponent<WatcherUhpaLocomotion>()?.Model;
            if (!model) model = GetComponentInChildren<Animator>(true);
            chest = CharacterBones.Resolve(model, HumanBodyBones.Chest) ?? CharacterBones.Resolve(model, HumanBodyBones.Spine);
            right = (CharacterBones.Resolve(model, HumanBodyBones.RightUpperArm),
                CharacterBones.Resolve(model, HumanBodyBones.RightLowerArm),
                CharacterBones.Resolve(model, HumanBodyBones.RightHand));
            left = (CharacterBones.Resolve(model, HumanBodyBones.LeftUpperArm),
                CharacterBones.Resolve(model, HumanBodyBones.LeftLowerArm),
                CharacterBones.Resolve(model, HumanBodyBones.LeftHand));
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += HideForInspectionCamera;
            RenderPipelineManager.endCameraRendering += RestoreAfterInspectionCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HideForInspectionCamera;
            RenderPipelineManager.endCameraRendering -= RestoreAfterInspectionCamera;
            RestoreRenderers();
            RestoreBones();
            Sheep = lastSheep = null;
            weight = 0f;
        }

        private void Update() => RestoreBones();

        private bool CanPose => SkeletonBody.AllowsBodyInput(this)
            && (!ragdoll || !(ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising));

        private void LateUpdate()
        {
            if (!CanPose)
            {
                lastSheep = null;
                weight = 0f;
                return;
            }
            if (Sheep) lastSheep = Sheep;
            weight = Mathf.MoveTowards(weight, Sheep ? 1f : 0f,
                Time.deltaTime / (Sheep ? enterSeconds : releaseSeconds));
            if (!lastSheep || weight <= 0f) { lastSheep = null; return; }

            var pivot = lastSheep.HeadPosition;
            var forward = Vector3.ProjectOnPlane(pivot - transform.position, Vector3.up);
            if (forward.sqrMagnitude <= .0001f) return;
            forward.Normalize();
            var side = Vector3.Cross(Vector3.up, forward);
            float blend = Mathf.SmoothStep(0f, 1f, weight);
            if (chest)
            {
                Quaternion clean = chest.localRotation;
                chest.rotation = Quaternion.AngleAxis(leanDegrees * blend, side) * chest.rotation;
                applied.Add((chest, clean, chest.localRotation));
            }

            var held = hands ? hands.Held : null;
            bool useLeft = held && !hands.UsesLeftHand;
            var arm = useLeft ? left : right;
            bool hasArm = !skeleton || !skeleton.World ||
                skeleton.World.Installed(skeleton.BodyId, useLeft ? SkeletonSlot.LeftArm : SkeletonSlot.RightArm);
            if (hasArm && arm.Upper && arm.Lower && arm.Hand && (!held || held.HandCount < 2))
            {
                var grip = lastSheep.InspectionGrip(arm.Upper.position);
                Quaternion cleanUpper = arm.Upper.localRotation, cleanLower = arm.Lower.localRotation;
                ItemCarryPose.SolveArm(arm.Upper, arm.Lower, arm.Hand, Vector3.Lerp(arm.Hand.position, grip, blend),
                    (useLeft ? -side : side) + Vector3.down);
                applied.Add((arm.Upper, cleanUpper, arm.Upper.localRotation));
                applied.Add((arm.Lower, cleanLower, arm.Lower.localRotation));
            }
            if (!Sheep || !Local || !view || !view.isActiveAndEnabled) return;

            var eye = transform.position + side * inspectionEye.x + Vector3.up * inspectionEye.y + forward * inspectionEye.z;
            var anchor = CameraWallClamp.BodyAnchor(transform, capsule, eye);
            eye = wallClamp.Resolve(transform, anchor, eye, CameraWallClamp.NearPlaneRadius(view), Physics.DefaultRaycastLayers);
            if ((pivot - eye).sqrMagnitude > .02f)
                view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(pivot - eye));
        }

        private void RestoreBones()
        {
            foreach (var (bone, clean, written) in applied)
                if (bone && Quaternion.Angle(bone.localRotation, written) < .01f)
                    bone.localRotation = clean;
            applied.Clear();
        }

        private void HideForInspectionCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera != view || !Local || !Sheep || !CanPose) return;
            // Hide meshes for the inspecting eye only; lamps and the network replicas still work.
            if (model) model.GetComponentsInChildren(false, candidates);
            if (hands && hands.Held)
            {
                foreach (var renderer in hands.Held.GetComponentsInChildren<Renderer>())
                    HideRenderer(renderer);
            }
            foreach (var renderer in candidates) HideRenderer(renderer);
            candidates.Clear();
            if (skeleton && skeleton.World)
                foreach (var renderer in skeleton.InstalledArms()) HideRenderer(renderer);
        }

        private void HideRenderer(Renderer renderer)
        {
            if (!renderer || !renderer.enabled) return;
            hidden.Add(renderer);
            renderer.enabled = false;
        }

        private void RestoreAfterInspectionCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == view) RestoreRenderers();
        }

        private void RestoreRenderers()
        {
            foreach (var renderer in hidden)
                if (renderer) renderer.enabled = true;
            hidden.Clear();
        }
    }
}
