using System;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Skeleton
{
    [DefaultExecutionOrder(400)]
    public sealed class SkeletonBody : NetworkBehaviour
    {
        [Serializable] public sealed class PartBinding
        {
            [SerializeField] private Transform socket;
            [SerializeField] private Renderer visual;
            public Transform Socket => socket;
            public Renderer Visual => visual;
        }
        [SerializeField] private ulong offlineId = 1;
        [SerializeField] private Animator model;
        [SerializeField] private PartBinding[] parts = new PartBinding[3];
        [SerializeField] private Transform leftGrip, rightGrip;
        [SerializeField] private Camera viewCamera;
        [Header("Skull camera")]
        [SerializeField, Min(.2f)] private float cameraDistance = 2f;
        [SerializeField, Min(.01f)] private float mouseSensitivity = .15f;
        [SerializeField] private LayerMask cameraObstacles = ~0;
        [SerializeField, Tooltip("First-person eye offset from the owned skull in cross-body mode, metres.")]
        private Vector3 skullEyeOffset = new Vector3(0f, .1f, .16f);
        private Camera actionCamera;
        private SkeletonWorld world;
        private PlayerZombieMover mover;
        private ItemHands hands;
        private ZombieHeadCamera headCamera;
        private bool alternateView;
        private bool savedHeadCamera;
        private int savedCullingMask;
        private float yaw, pitch;
        private bool cameraFocus;
        private bool InputBlocked => cameraFocus || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this);
        public void SetEventFocusLook(Quaternion rotation)
        {
            yaw = rotation.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, rotation.eulerAngles.x);
        }
        public void SetCameraFocus(bool value) => cameraFocus = value;
        public SkeletonWorld World => world;
        public SkeletonControlRouter Controls => world && world.Controls && world.Controls.isActiveAndEnabled ? world.Controls : null;
        public Quaternion SkullLook => Quaternion.Euler(pitch, yaw, 0f);
        public Camera PlayerView => viewCamera;
        public static bool AllowsBodyInput(Component actor)
        {
            var body = actor.GetComponentInParent<SkeletonBody>();
            return !body || !body.Controls || body.Controls.InputEnabled(body);
        }
        public Camera ActionView
        {
            get
            {
                if (!Controls) return viewCamera;
                if (!actionCamera)
                {
                    var go = new GameObject("Original body action view") { hideFlags = HideFlags.DontSave };
                    go.transform.SetParent(transform, false);
                    actionCamera = go.AddComponent<Camera>(); actionCamera.enabled = false;
                    if (viewCamera) { actionCamera.fieldOfView = viewCamera.fieldOfView; actionCamera.nearClipPlane = viewCamera.nearClipPlane; }
                }
                var skull = world.Installed(BodyId, SkeletonSlot.Skull);
                var rotation = Controls.ReferenceRotation(this);
                actionCamera.transform.SetPositionAndRotation((skull ? skull.transform.position : InteractionPosition)
                    + rotation * skullEyeOffset, rotation);
                return actionCamera;
            }
        }
        public Animator Model => model;
        public ulong BodyId => IsSpawned ? NetworkObjectId + 1 : offlineId;
        private bool? localOverride;
        public void SetLocalControl(bool value) => localOverride = value;
        public bool Local => localOverride ?? (!IsSpawned ? offlineId == 1 : IsOwner);
        public Vector3 InteractionPosition => transform.position + Vector3.up * 1.2f;
        public bool HandsFree => (!hands || hands.Held == null) && (!world || !world.Carried(BodyId));
        public int ArmCount => world ? (world.Installed(BodyId, SkeletonSlot.LeftArm) ? 1 : 0)
            + (world.Installed(BodyId, SkeletonSlot.RightArm) ? 1 : 0) : 2;
        public bool HasHead => !world || world.Installed(BodyId, SkeletonSlot.Skull);
        public bool CanInteract => HasHead && ArmCount > 0 && !Blocked && (!Controls || Controls.CanAct(this));
        public bool Blocked
        {
            get
            {
                var ragdoll = GetComponent<ZombieRagdoll>(); var net = GetComponent<DarkFantasy.Net.NetPlayer>();
                return (ragdoll && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) || (net && (net.Caught || net.Escaped));
            }
        }
        public SkeletonSlot CarrySlot => world && world.Installed(BodyId, SkeletonSlot.RightArm) ? SkeletonSlot.RightArm : SkeletonSlot.LeftArm;
        public Transform Grip => CarrySlot == SkeletonSlot.RightArm ? rightGrip : leftGrip;
        public Transform Socket(SkeletonSlot slot) => parts[(int)slot].Socket;
        private void Awake()
        {
            mover = GetComponent<PlayerZombieMover>(); hands = GetComponent<ItemHands>();
            if (!viewCamera) viewCamera = GetComponentInChildren<Camera>(true);
            if (viewCamera) headCamera = viewCamera.GetComponent<ZombieHeadCamera>();
        }
        private void Start()
        {
            if (!IsSpawned && !Unity.Netcode.NetworkManager.Singleton)
            {
                var coordinator = FindFirstObjectByType<SkeletonWorld>();
                if (coordinator && !coordinator.Online) coordinator.Register(this);
            }
        }
        public override void OnNetworkSpawn()
        {
            if (IsServer) NetworkObject.DontDestroyWithOwner = true;
            var coordinator = FindFirstObjectByType<SkeletonWorld>(); if (coordinator) coordinator.Register(this);
        }
        public void Bind(SkeletonWorld coordinator)
        {
            world = coordinator;
            if (viewCamera) { yaw = viewCamera.transform.eulerAngles.y; pitch = Mathf.DeltaAngle(0f, viewCamera.transform.eulerAngles.x); }
        }
        public void Unbind()
        {
            world = null;
            if (alternateView && viewCamera)
            {
                if (headCamera) headCamera.enabled = savedHeadCamera;
                viewCamera.cullingMask = savedCullingMask; alternateView = false;
            }
            if (hands) hands.SetSkeletonCapacity(2, null);
        }
        public SkeletonPartView CreatePart(ulong id, SkeletonSlot slot)
        {
            var go = new GameObject("Skeleton part " + id + " " + slot);
            var part = go.AddComponent<SkeletonPartView>();
            part.Initialize(world, this, id, slot, parts[(int)slot].Visual); return part;
        }
        public string InstallBlockReason { get; private set; }
        public bool CanInstall(SkeletonSlot slot)
        {
            if (Blocked || !Socket(slot)) { InstallBlockReason = "body blocked or missing socket"; return false; }
            Vector3 centre = Socket(slot).position;
            foreach (var hit in Physics.OverlapSphere(centre, .08f, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.GetComponentInParent<SkeletonBody>() && !hit.GetComponentInParent<SkeletonPartView>()) { InstallBlockReason = hit.name; return false; }
            return true;
        }
        public void ApplyAssembly()
        {
            var ragdoll = GetComponent<ZombieRagdoll>();
            if (ragdoll) ragdoll.RefreshHeadZone();
            if (hands)
            {
                // A local reach can finish while the server reserves a part; authoritative carry wins.
                if (world && world.Carried(BodyId) && hands.Held) hands.DropForAssembly();
                hands.SetSkeletonCapacity(HasHead ? ArmCount : 0, Grip);
            }
        }
        public void DropOrdinaryItem() { if (hands) hands.DropForAssembly(); }
        public void DropForRemoval(SkeletonSlot slot)
        { if (slot == SkeletonSlot.Skull || slot == CarrySlot || (hands && hands.Held && hands.Held.HandCount == 2)) DropOrdinaryItem(); }
        public bool ConsumeInteraction()
        {
            if (InputBlocked || !world || !Local || !viewCamera || Cursor.lockState != CursorLockMode.Locked) return false;
            var skull = world.Part(BodyId * 3);
            var carried = world.Carried(BodyId);
            bool self = skull && skull.Location == PartLocation.World;
            if (!self && (!CanInteract || (Controls && !Controls.InputEnabled(this)))) return false;
            var lens = self ? viewCamera : ActionView;
            var ray = new Ray(lens.transform.position, lens.transform.forward);
            if (!TryInteractionHit(ray, carried, self, out var hit))
            {
                if (carried) { world.Request(BodyId, carried.Id, carried.Revision, 0, 1); return true; }
                return self;
            }
            var target = hit.collider.GetComponentInParent<SkeletonBody>();
            if (target && (carried || self))
            {
                var part = self ? skull : carried;
                world.Request(BodyId, part.Id, part.Revision, target.BodyId, self ? (byte)3 : (byte)2); return true;
            }
            if (carried) { world.Request(BodyId, carried.Id, carried.Revision, 0, 1); return true; }
            var pickup = hit.collider.GetComponentInParent<SkeletonPartView>();
            if (pickup && !self && HandsFree)
            { world.Request(BodyId, pickup.Id, pickup.Revision, 0, 0); return true; }
            return self;
        }
        private bool TryInteractionHit(Ray ray, SkeletonPartView carried, bool freeSkull, out RaycastHit nearest)
        {
            nearest = default;
            float distance = float.PositiveInfinity;
            foreach (var hit in Physics.RaycastAll(ray, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!freeSkull && hit.collider.GetComponentInParent<SkeletonBody>() == this) continue;
                var part = hit.collider.GetComponentInParent<SkeletonPartView>();
                if (part && (part == carried || (freeSkull && part.Id == BodyId * 3))) continue;
                if (hit.distance >= distance) continue;
                nearest = hit; distance = hit.distance;
            }
            return !float.IsPositiveInfinity(distance);
        }
        private void Update()
        {
            if (InputBlocked || !world || !Local || !viewCamera || Time.timeScale <= 0 || Cursor.lockState != CursorLockMode.Locked) return;
            var skull = world.Part(BodyId * 3); if (!skull) return;
            if (Controls || skull.Location != PartLocation.Installed || skull.Target != BodyId)
            {
                var mouse = Mouse.current;
                if (mouse != null) { var d = mouse.delta.ReadValue() * mouseSensitivity; yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -70, 75); }
                var keys = Keyboard.current;
                if (keys != null && skull.Location == PartLocation.World)
                {
                    if (keys.spaceKey.wasPressedThisFrame)
                    {
                        var axis = new Vector3((keys.dKey.isPressed ? 1 : 0) - (keys.aKey.isPressed ? 1 : 0), 0,
                            (keys.wKey.isPressed ? 1 : 0) - (keys.sKey.isPressed ? 1 : 0));
                        world.Hop(BodyId, Quaternion.Euler(0, yaw, 0) * axis);
                    }
                    if (keys.eKey.wasReleasedThisFrame) ConsumeInteraction();
                }
            }
        }
        private void LateUpdate()
        {
            if (!world || !Local || !viewCamera) return;
            var skull = world.Part(BodyId * 3); if (!skull) return;
            bool detached = Controls || skull.Location != PartLocation.Installed || skull.Target != BodyId;
            if (detached && !alternateView)
            {
                if (!Controls) { yaw = viewCamera.transform.eulerAngles.y; pitch = 15; }
                savedHeadCamera = headCamera && headCamera.enabled; savedCullingMask = viewCamera.cullingMask;
                if (headCamera) headCamera.enabled = false;
                viewCamera.cullingMask = ~0; alternateView = true;
            }
            if (!detached && alternateView)
            {
                if (headCamera) headCamera.enabled = savedHeadCamera;
                viewCamera.cullingMask = savedCullingMask; alternateView = false;
            }
            if (!alternateView || cameraFocus) return;
            var rotation = Quaternion.Euler(pitch, yaw, 0);
            if (Controls && skull.Location == PartLocation.Installed)
            {
                viewCamera.cullingMask = savedCullingMask;
                viewCamera.transform.SetPositionAndRotation(skull.transform.position + rotation * skullEyeOffset, rotation);
                GetComponent<DarkFantasy.ArtifactInput>()?.ProcessRoutedLateUpdate();
                hands?.ProcessRoutedLateUpdate();
                return;
            }
            viewCamera.cullingMask = ~0;
            var origin = skull.transform.position + Vector3.up * .25f;
            var delta = rotation * Vector3.back * cameraDistance;
            float distance = cameraDistance;
            foreach (var hit in Physics.SphereCastAll(origin, .08f, delta.normalized, cameraDistance, cameraObstacles, QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<SkeletonPartView>()) distance = Mathf.Min(distance, Mathf.Max(.05f, hit.distance - .05f));
            viewCamera.transform.SetPositionAndRotation(origin + delta.normalized * distance, rotation);
            GetComponent<DarkFantasy.ArtifactInput>()?.ProcessRoutedLateUpdate();
            hands?.ProcessRoutedLateUpdate();
        }
        private void OnGUI()
        {
            if (!Local || !world) return;
            var skull = world.Part(BodyId * 3);
            if (skull && skull.Location != PartLocation.Installed)
                GUI.Label(new Rect(20, 70, 650, 25), skull.Location == PartLocation.Carried
                    ? "Вас несут. Можно осматриваться; присоединяет напарник."
                    : "Череп: WASD + пробел — прыжок; E на тело — присоединиться.");
            else if (skull && skull.Target != BodyId) GUI.Label(new Rect(20, 70, 650, 25), "Чужое тело: R — отсоединить свою голову.");
        }
    }
}
