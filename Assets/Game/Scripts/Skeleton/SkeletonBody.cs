using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Feedback;
using DarkFantasy.Interaction;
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
        [SerializeField, Tooltip("Extra size of the interaction box around a dropped bone, in metres per axis.")]
        private Vector3 detachedInteractionPadding = new Vector3(.08f, .08f, .08f);
        internal Vector3 DetachedInteractionPadding => Vector3.Max(Vector3.zero, detachedInteractionPadding);
        private Camera actionCamera;
        private SkeletonWorld world;
        private PlayerBodyMover mover;
        private ItemHands hands;
        private PlayerHeadCamera headCamera;
        private bool alternateView;
        private bool savedHeadCamera;
        private int savedCullingMask;
        private float yaw, pitch;
        private bool cameraFocus;
        private float nextPullInput;
        private Vector3 lastPullInput;
        private bool InputBlocked => cameraFocus || DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this);
        public void SetEventFocusLook(Quaternion rotation)
        {
            yaw = rotation.eulerAngles.y;
            pitch = Mathf.DeltaAngle(0f, rotation.eulerAngles.x);
        }
        public void SetCameraFocus(bool value) => cameraFocus = value;
        public SkeletonWorld World => world;
        public bool AshDead { get; private set; }
        public float Health { get; internal set; } = 100f;
        internal Vector3 LastRevivePosition { get; private set; }
        internal Quaternion LastReviveRotation { get; private set; } = Quaternion.identity;
        private readonly List<Renderer> hiddenByDeath = new();
        internal IEnumerable<Renderer> DeathVisuals => hiddenByDeath;
        private readonly List<Collider> disabledByDeath = new();
        private SkeletonRevivePose revivePose;
        private bool reviveInput, previewInput, previewLook;
        public void AllowPreviewInput() => previewInput = true;
        public void SetRevivePreviewLook(bool value)
        {
            previewLook = value;
            if (value) { yaw = transform.eulerAngles.y; pitch = 0f; }
        }
        public bool IsReviving => revivePose && revivePose.Channeling;
        public float ReviveProgress => revivePose ? revivePose.Progress : 0f;
        internal Vector3 DeathVelocity { get; private set; }
        private bool deathCaptured;
        private float deathCameraBlend;
        public float DeathCameraBlend => deathCameraBlend;
        public bool TryDie() => world && world.TryKill(BodyId, mover ? mover.WorldVelocity : Vector3.zero);
        internal void ReportDamageTaken()
        {
            if (!IsSpawned) ShowDamageFeedback();
            else if (IsServer) DamageTakenRpc();
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void DamageTakenRpc() => ShowDamageFeedback();

        private void ShowDamageFeedback()
        {
            if (Local) DamageFeedback.Play(viewCamera);
        }

        internal IEnumerable<Renderer> InstalledArms()
        {
            for (int i = 1; i < 3; i++)
            {
                var part = world.Installed(BodyId, (SkeletonSlot)i);
                if (part && part.ArmVisual) yield return part.ArmVisual;
            }
        }
        internal void CaptureDeathAsh(Vector3 velocity)
        {
            if (deathCaptured) return;
            deathCaptured = true; DeathVelocity = velocity;
            if (Application.isBatchMode && SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var ash = GetComponent<AshDestruction>();
            if (!ash) ash = gameObject.AddComponent<AshDestruction>();
            ash.TrySpawnEffect(velocity, out _, excludedPart: Socket(SkeletonSlot.Skull), additionalRenderers: InstalledArms());
        }
        internal void ApplyDeath()
        {
            if (AshDead) return;
            AshDead = true;
            if (Model)
                foreach (var renderer in Model.GetComponentsInChildren<Renderer>()) HideForDeath(renderer);
            foreach (var renderer in InstalledArms()) HideForDeath(renderer);
            foreach (var shape in GetComponentsInChildren<Collider>())
                if (shape.enabled) { disabledByDeath.Add(shape); shape.enabled = false; }
        }

        private void HideForDeath(Renderer renderer)
        {
            if (!renderer || !renderer.enabled) return;
            hiddenByDeath.Add(renderer);
            renderer.enabled = false;
        }

        internal void SampleReviveStanding(Vector3 floor, bool holdUntilGrounded = false)
        {
            var uhpa = GetComponent<WatcherUhpaLocomotion>();
            if (uhpa && uhpa.SampleReviveStanding(floor, holdUntilGrounded)) return;
            var rig = GetComponent<ProceduralRig>();
            if (rig) rig.SampleRecoveryIdle(Array.Empty<Transform>(), Array.Empty<Vector3>(),
                Array.Empty<Quaternion>(), floor);
        }

        internal void RestoreCheckpointPose(Vector3 position, Quaternion rotation)
        {
            LastRevivePosition = position;
            LastReviveRotation = rotation;
            if (AshDead)
            {
                FinishRevive(position, rotation);
                return;
            }
            // The final death and the rewind can occur in the same server frame.
            // A replica that never saw the ash state still needs the checkpoint pose.
            var controller = GetComponent<CharacterController>();
            bool wasEnabled = controller && controller.enabled;
            if (wasEnabled) controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            var sync = GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (sync && sync.IsSpawned && sync.CanCommitToTransform)
                sync.Teleport(position, rotation, transform.localScale);
            if (wasEnabled) controller.enabled = true;
            if (mover) mover.ResetMotionAfterRecovery();
        }

        internal void FinishRevive(Vector3 position, Quaternion rotation)
        {
            if (!AshDead) return;
            LastRevivePosition = position; LastReviveRotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            var sync = GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (sync && sync.IsSpawned && sync.CanCommitToTransform)
                sync.Teleport(position, rotation, transform.localScale);
            SampleReviveStanding(position - Vector3.up * SkeletonWorld.ReviveFloorClearance, holdUntilGrounded: true);
            GetComponentInChildren<WatcherFloatingSkull>(true)?.SnapToLivingPose();
            AshDead = deathCaptured = false;
            deathCameraBlend = 0f;
            DeathVelocity = Vector3.zero;
            foreach (var renderer in hiddenByDeath) if (renderer) renderer.enabled = true;
            foreach (var renderer in InstalledArms()) if (renderer) renderer.enabled = true;
            foreach (var collider in disabledByDeath) if (collider) collider.enabled = true;
            hiddenByDeath.Clear(); disabledByDeath.Clear();
            if (mover) mover.ResetMotionAfterRecovery();
        }
        public SkeletonControlRouter Controls => world && world.Controls && world.Controls.isActiveAndEnabled ? world.Controls : null;
        public Quaternion SkullLook => Quaternion.Euler(pitch, yaw, 0f);
        public Camera PlayerView => viewCamera;
        public static bool AllowsBodyInput(Component actor)
        {
            var body = actor.GetComponentInParent<SkeletonBody>();
            return !body || (!body.AshDead && (!body.Controls || body.Controls.InputEnabled(body)));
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
        internal void AssignOfflineId(ulong id) => offlineId = id;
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
                var ragdoll = GetComponent<PlayerRagdoll>(); var net = GetComponent<DarkFantasy.Net.NetPlayer>();
                return AshDead || (ragdoll && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) || (net && (net.Caught || net.Escaped));
            }
        }
        public SkeletonSlot CarrySlot => world && world.Installed(BodyId, SkeletonSlot.RightArm) ? SkeletonSlot.RightArm : SkeletonSlot.LeftArm;
        public Transform Grip => CarrySlot == SkeletonSlot.RightArm ? rightGrip : leftGrip;
        public Transform Socket(SkeletonSlot slot) => parts[(int)slot].Socket;
        private void Awake()
        {
            mover = GetComponent<PlayerBodyMover>(); hands = GetComponent<ItemHands>();
            if (!viewCamera) viewCamera = GetComponentInChildren<Camera>(true);
            if (viewCamera) headCamera = viewCamera.GetComponent<PlayerHeadCamera>();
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
            if (!revivePose) revivePose = gameObject.GetComponent<SkeletonRevivePose>() ?? gameObject.AddComponent<SkeletonRevivePose>();
            if (viewCamera) { yaw = viewCamera.transform.eulerAngles.y; pitch = Mathf.DeltaAngle(0f, viewCamera.transform.eulerAngles.x); }
        }
        public void Unbind()
        {
            world = null;
            if (viewCamera && viewCamera.TryGetComponent<DamageFeedback>(out var damageFeedback))
                damageFeedback.enabled = false;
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
            var ragdoll = GetComponent<PlayerRagdoll>();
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
            if (InputBlocked || !world || !Local || !viewCamera || !DarkFantasy.UI.GameplayCursor.Locked) return false;
            var skull = world.Part(BodyId * 3);
            var carried = world.Carried(BodyId);
            bool self = !AshDead && skull && skull.Location == PartLocation.World;
            if (!self && (!CanInteract || (Controls && !Controls.InputEnabled(this)))) return false;
            var lens = self ? viewCamera : ActionView;
            var ray = new Ray(lens.transform.position, lens.transform.forward);
            if (!TryInteractionHit(ray, carried, self, out var hit)) return self || carried;
            var surface = InteractionAim.PhysicalSurface(hit.collider);
            var target = surface.GetComponentInParent<SkeletonBody>();
            if (target && (carried || self))
            {
                var part = self ? skull : carried;
                world.Request(BodyId, part.Id, part.Revision, target.BodyId, self ? (byte)3 : (byte)2); return true;
            }
            if (carried) return true;
            var pickup = surface.GetComponentInParent<SkeletonPartView>();
            if (pickup && !self && HandsFree)
            { world.Request(BodyId, pickup.Id, pickup.Revision, 0, 0); return true; }
            return self;
        }
        private bool TryInteractionHit(Ray ray, SkeletonPartView carried, bool freeSkull, out RaycastHit nearest)
        {
            bool attaching = freeSkull || carried;
            return InteractionAim.TryHit(ray, 4f, freeSkull ? null : transform,
                collider => attaching ? collider.GetComponentInParent<SkeletonBody>() != null
                    : collider.GetComponentInParent<SkeletonPartView>() is { Location: PartLocation.World },
                out nearest, collider =>
                {
                    var part = collider.GetComponentInParent<SkeletonPartView>();
                    return part && (part == carried || (freeSkull && part.Id == BodyId * 3));
                });
        }
        private void Update()
        {
            if (world)
            {
                if (Local)
                {
                    var pointer = Mouse.current;
                    bool pressed = !InputBlocked && Time.timeScale > 0f &&
                        (previewInput || DarkFantasy.UI.GameplayCursor.Locked) &&
                        pointer != null && pointer.leftButton.isPressed;
                    if (pressed != reviveInput)
                    {
                        reviveInput = pressed;
                        world.SetReviveHeld(BodyId, pressed);
                    }
                }
                var carried = world.Carried(BodyId);
                if (revivePose)
                {
                    bool wasReviving = revivePose.Channeling;
                    revivePose.TickPresentation(carried && carried.ReviveStart > 0d, carried ? carried.ReviveProgress : 0f, Time.deltaTime);
                    if (Local && !wasReviving && IsReviving && !Controls && viewCamera && !previewInput)
                        SetEventFocusLook(viewCamera.transform.rotation);
                }
            }
            if (InputBlocked || !world || !Local || !viewCamera || Time.timeScale <= 0 ||
                (!DarkFantasy.UI.GameplayCursor.Locked && !previewLook)) return;
            var skull = world.Part(BodyId * 3); if (!skull) return;
            var keys = Keyboard.current;
            var carriedPart = world.Carried(BodyId);
            if (keys != null && carriedPart && CanInteract && (!Controls || Controls.InputEnabled(this)) &&
                keys[hands ? hands.ThrowKey : Key.Q].wasReleasedThisFrame)
                world.Request(BodyId, carriedPart.Id, carriedPart.Revision, 0, 1);
            if (Controls || IsReviving || skull.Location != PartLocation.Installed || skull.Target != BodyId)
            {
                var mouse = Mouse.current;
                if (mouse != null) { var d = mouse.delta.ReadValue() * mouseSensitivity; yaw += d.x; pitch = Mathf.Clamp(pitch - d.y, -70, 75); }
                if (keys != null && skull.Location == PartLocation.World)
                {
                    var axis = new Vector3((keys[Bindings.KeyFor(Bindings.Action.Right, Key.D)].isPressed ? 1 : 0) - (keys[Bindings.KeyFor(Bindings.Action.Left, Key.A)].isPressed ? 1 : 0), 0,
                        (keys[Bindings.KeyFor(Bindings.Action.Forward, Key.W)].isPressed ? 1 : 0) - (keys[Bindings.KeyFor(Bindings.Action.Backward, Key.S)].isPressed ? 1 : 0));
                    var heading = Quaternion.Euler(0, yaw, 0);
                    var direction = heading * axis;
                    if (Time.unscaledTime >= nextPullInput && (direction != Vector3.zero || lastPullInput != Vector3.zero))
                    {
                        world.PullSkull(BodyId, direction);
                        lastPullInput = direction;
                        nextPullInput = Time.unscaledTime + .06f;
                    }
                    if (keys[Bindings.KeyFor(Bindings.Action.Jump, Key.Space)].wasPressedThisFrame)
                        world.Hop(BodyId, direction == Vector3.zero ? heading * Vector3.forward : direction);
                    if (keys[Bindings.KeyFor(Bindings.Action.AttachSkull, Key.E)].wasReleasedThisFrame) ConsumeInteraction();
                }
            }
        }
        private void LateUpdate()
        {
            if (!world || !Local || !viewCamera) return;
            var skull = world.Part(BodyId * 3); if (!skull) return;
            bool detached = Controls || IsReviving || skull.Location != PartLocation.Installed || skull.Target != BodyId;
            if (detached && !alternateView)
            {
                if (!Controls && !IsReviving) { yaw = viewCamera.transform.eulerAngles.y; pitch = 15; }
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
            if ((Controls || IsReviving) && skull.Location == PartLocation.Installed)
            {
                viewCamera.cullingMask = savedCullingMask;
                viewCamera.transform.SetPositionAndRotation(skull.transform.position + rotation * skullEyeOffset, rotation);
                GetComponent<DarkFantasy.ArtifactInput>()?.ProcessRoutedLateUpdate();
                hands?.ProcessRoutedLateUpdate();
                return;
            }
            if (AshDead)
            {
                if (skull.DeathLanded)
                    deathCameraBlend = Mathf.MoveTowards(deathCameraBlend, 1f, Time.deltaTime / .45f);
                if (deathCameraBlend <= 0f)
                {
                    viewCamera.cullingMask = savedCullingMask;
                    viewCamera.transform.SetPositionAndRotation(skull.transform.position + rotation * skullEyeOffset, rotation);
                    return;
                }
            }
            viewCamera.cullingMask = AshDead && deathCameraBlend < .2f ? savedCullingMask : ~0;
            var origin = skull.transform.position + Vector3.up * .25f;
            var delta = rotation * Vector3.back * cameraDistance;
            float distance = cameraDistance;
            foreach (var hit in Physics.SphereCastAll(origin, .08f, delta.normalized, cameraDistance, cameraObstacles, QueryTriggerInteraction.Ignore))
                if (!hit.collider.GetComponentInParent<SkeletonPartView>()) distance = Mathf.Min(distance, Mathf.Max(.05f, hit.distance - .05f));
            var far = origin + delta.normalized * distance;
            var near = skull.transform.position + rotation * skullEyeOffset;
            var position = AshDead ? Vector3.Lerp(near, far, Mathf.SmoothStep(0, 1, deathCameraBlend)) : far;
            viewCamera.transform.SetPositionAndRotation(position, rotation);
            GetComponent<DarkFantasy.ArtifactInput>()?.ProcessRoutedLateUpdate();
            hands?.ProcessRoutedLateUpdate();
        }
        private DarkFantasy.UI.UiOverlaySurface status;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(!Local||!world){status?.Hide();return;}
            status??=new DarkFantasy.UI.UiOverlaySurface("Skull status",1000);
            status.Begin(1);
            try
            {
                var skull=world.Part(BodyId*3);
                if(skull&&skull.ReturnBlackout>0)
                {status.Graphic("Return fade",new Rect(0,0,Screen.width,Screen.height),new Color(0,0,0,skull.ReturnBlackout));return;}
                if(InputBlocked)return;
                string message=null;
                string jump=Bindings.Name(Bindings.KeyFor(Bindings.Action.Jump,Key.Space));
                string attach=Bindings.Name(Bindings.KeyFor(Bindings.Action.AttachSkull,Key.E));
                string detach=Bindings.Name(Bindings.KeyFor(Bindings.Action.DetachSkull,Key.R));
                string move=Bindings.Name(Bindings.KeyFor(Bindings.Action.Forward,Key.W))+Bindings.Name(Bindings.KeyFor(Bindings.Action.Left,Key.A))+Bindings.Name(Bindings.KeyFor(Bindings.Action.Backward,Key.S))+Bindings.Name(Bindings.KeyFor(Bindings.Action.Right,Key.D));
                if(skull&&skull.Location!=PartLocation.Installed)
                    message=skull.Location==PartLocation.Carried
                        ? DarkFantasy.UI.UiLanguage.Text("Вас несут. Можно осматриваться; присоединяет напарник.","You are being carried. Look around; your partner attaches you.")
                        : DarkFantasy.UI.UiLanguage.Text("Череп: ","Skull: ")+move+DarkFantasy.UI.UiLanguage.Text(" — тяга, "," — pull, ")+jump+DarkFantasy.UI.UiLanguage.Text(" — рывок."," — hop.")
                            +(AshDead?string.Empty:" "+attach+DarkFantasy.UI.UiLanguage.Text(" на тело — присоединиться."," on a body — attach."));
                else if(skull&&skull.Target!=BodyId)
                    message=DarkFantasy.UI.UiLanguage.Text("Чужое тело: ","Foreign body: ")+detach+DarkFantasy.UI.UiLanguage.Text(" — отсоединить свою голову."," — detach your skull.");
                else if(world.Carried(BodyId))
                    message=Bindings.Name(hands ? hands.ThrowKey : Key.Q)+DarkFantasy.UI.UiLanguage.Text(" — положить кость."," — put down bone.");
                if(message!=null)status.Label("Controls",new Rect(20,70,650,64),message,"Body18");
            }
            finally{status.End();}
        }
        private void OnDisable(){status?.Dispose();status=null;}
    }
}
