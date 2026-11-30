using Bindings = DarkFantasy.UI.ControlBindings;
using DarkFantasy.Characters;
using DarkFantasy.Teeth;
using DarkFantasy.Locomotion;
using DarkFantasy.Interaction;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Items
{
    /// <summary>
    /// Tracks what the player can reach and carry, with separate controls for interaction and release.
    ///
    /// Design B4 slice 1 (2026-08-01): right hand only. The left socket, two-handed props and the
    /// two-player carry are slice 2 and N1 — a two-handed item is recognised here and refused,
    /// rather than silently going into one fist.
    ///
    /// Input is polled off <c>Keyboard.current</c> to match <see cref="PlayerBodyMover"/>: this
    /// project has no InputActions asset, and introducing one for these controls would mean an asset,
    /// a generated wrapper and a binding to keep in sync with the movement that is polled anyway.
    /// </summary>
    [DefaultExecutionOrder(175)]
    [DisallowMultipleComponent]
    public sealed class ItemHands : MonoBehaviour, IArtifactCarryReceiver
    {
        [Header("Wiring")]
        [Tooltip("ItemSocket_R on the right hand bone. Built by Dark Fantasy/Labs/Apply Imported Humanoid Body.")]
        [SerializeField] private Transform rightSocket;

        [Tooltip("Rig whose shoulder spring carries the pose. Found on this object if empty.")]
        [SerializeField] private ProceduralRig rig;

        [Tooltip("The eye the reach is cast from. Found in children if empty.")]
        [SerializeField] private Camera lens;

        [Tooltip("Item the scene starts with already in the hand. The test scene's only light "
               + "source lives on one, so starting empty-handed means starting blind.")]
        [SerializeField] private HeldItem startingItem;

        [Header("Reach")]
        [Tooltip("Reach as a fraction of the rig's MEASURED height. One body height reaches the "
               + "floor you are standing on, which is the case that actually binds.")]
        [SerializeField] private float reachHeightFactor = 1f;

        [Tooltip("Fallback reach in metres, used only until the rig has measured itself.")]
        [SerializeField] private float reachFallback = 1.8f;

        [Tooltip("Base pickup aim radius in metres.")]
        [SerializeField] private float castRadius = 0.15f;

        [SerializeField, Min(1f), Tooltip("Extends both measured and fallback pickup reach.")]
        private float pickupReachMultiplier = 1.25f;

        [SerializeField, Min(0f), Tooltip("Extra metres of aim tolerance around item colliders.")]
        private float pickupAimPadding = .10f;

        [Header("Empty-hand stance")]
        [Tooltip("Where the right arm parks with NOTHING in it, degrees on the shoulder spring's "
               + "swing axis, on top of the scene's tuned rest. Non-zero on purpose: the scene's "
               + "rest pose was tuned with a torch welded into the hand, so 'resting' already IS "
               + "the carrying pose. This is what pulls the arm back out of it.")]
        [SerializeField] private float emptyShoulderShiftDegrees = 30f;

        [SerializeField] private float emptyForearmShiftDegrees;

        [Header("Reaching for it")]
        [Tooltip("How far the arm swings OUT toward the thing before the hand closes on it, "
               + "degrees on the shoulder spring's swing axis. Negative reaches forward.")]
        [SerializeField] private float reachShoulderShiftDegrees = -40f;

        [SerializeField] private float reachForearmShiftDegrees;

        [Tooltip("Seconds the arm spends reaching before the item lands in the hand. Zero takes "
               + "instantly — the old behaviour, and what a scripted test wants.")]
        [SerializeField] private float reachSeconds = 0.25f;

        [Header("Verb")]
        [SerializeField] private Key takeKey = Key.E;
        [SerializeField, Tooltip("Releases a held item. An unassigned or conflicting binding falls back to Q.")] private Key throwKey = Key.Q;

        [Tooltip("Held longer than this and letting go throws instead of placing.")]
        [SerializeField] private float throwHoldSeconds = 0.35f;

        [Tooltip("Launch speed of a thrown item, m/s.")]
        [Min(0f)] [SerializeField] private float throwSpeed = 12f;

        [Tooltip("Time for a full low-high-low throw power cycle.")]
        [Min(.05f)] [SerializeField] private float throwPeriod = 1.6f;

        [Tooltip("Per-hero strength. Defaults to a HeroStats component on this player.")]
        [SerializeField] private HeroStats heroStats;

        [Tooltip("Prediction horizon in seconds; at most 64 swept segments.")]
        [Range(.1f, 3.8f)] [SerializeField] private float trajectorySeconds = 3f;

        [Tooltip("Throw origin in camera axes: right, up, forward. Shared by preview and release.")]
        [SerializeField] private Vector3 throwCameraOffset = new Vector3(.18f, -.12f, .45f);

        [Tooltip("Upward pitch added to the camera look for both prediction and launch.")]
        [Range(0f, 45f)] [SerializeField] private float throwElevationDegrees = 15f;

        private readonly ThrowTrajectory throwTrajectory = new ThrowTrajectory();
        private RaycastHit[] hitBuffer = new RaycastHit[32];
        private RaycastHit[] sightHits = new RaycastHit[16];
        private HeldItem focusedItem;
        private ItemHandCursor handCursor;

        private Transform carryShoulder;
        private Transform carryForearm;
        private HeldItem held;
        private HandItemLoadout handLoadout;
        private float pressedAt = -1f;
        private HeldItem pressedItem;
        private bool pickupPending;
        private ThrowPreview throwPreview;
        private float nextPreviewAt;
        private bool releasePending;
        private float releaseHoldSeconds;
        private HeldItem releaseItem;
        private TwoHandCarry twoHandCarry;
        private HeavyPlacement heavyPlacement;
        [Header("Heavy item placement")]
        [Tooltip("Reach along the view ray. Independent of the former fixed floor-placement offset.")]
        [SerializeField, Min(.5f)] private float placementReach = 2.5f;
        [Tooltip("Degrees per raw wheel unit; trackpad scrolling remains continuous.")]
        [SerializeField] private float placementWheelSensitivity = .15f;
        [SerializeField] private float placementTiltSensitivity = .18f;
        [SerializeField, Min(.001f)] private float placementRotationResponse = .07f;
        private Vector3 placementAngles, visiblePlacementAngles;
        private bool snapPlacement;
        public Vector3 PlacementRotationDegrees => snapPlacement ? HeavyPlacement.ResolveAngles(placementAngles, true) : visiblePlacementAngles;
        private bool SkullReleaseUsesR => GetComponent<DarkFantasy.Skeleton.SkeletonBody>()?.Controls != null;
        public bool IsRotatingHeavyPlacement => !SkullReleaseUsesR && isActiveAndEnabled && held != null && held.UsesHeavyPlacement
            && Keyboard.current != null && Keyboard.current[Bindings.KeyFor(Bindings.Action.PlacementTilt, Key.R)].isPressed && CanShowCursor() && Time.timeScale > 0f;
        private float nextPlacementAt;
        private string interactionMessage;
        private float messageUntil;
        private ItemThrowMotion throwMotion;

        public float MaximumThrowSpeed => Mathf.Max(0f, throwSpeed)
            * (heroStats != null ? heroStats.StrengthMultiplier : 1f);

        public float CurrentThrowPower => pressedAt >= 0f
            ? ThrowMath.PowerFraction(Time.time - pressedAt, throwPeriod) : 0f;

        public bool IsChargingThrow => pressedAt >= 0f && pressedItem != null && pressedItem == held && held.CanThrow
            && (!held.IsBulkyThrowable || Time.time - pressedAt >= throwHoldSeconds);

        /// <summary>What the arm is currently reaching for, and when the hand closes on it.</summary>
        private HeldItem reachingFor;
        private Collider reachSurface;
        private Vector3 reachContact;

        private float reachEndsAt;

        // A presenter lease only affects legacy drawing, never gameplay input or physics.
        public Object HudPresentationOwner { get; set; }
        public Key InteractionKey => Bindings.KeyFor(Bindings.Action.Take, takeKey);
        public Key ThrowKey
        {
            get
            {
                Key configured = Bindings.KeyFor(Bindings.Action.Throw, throwKey);
                return configured == Key.None || configured == Key.E || configured == InteractionKey ? Key.Q : configured;
            }
        }
        public string HeldReleaseHint
        {
            get
            {
                if (!held) return string.Empty;
                if (!held.CanThrow) return "put down";
                if (IsChargingThrow && Time.time - pressedAt >= throwHoldSeconds) return "release to throw";
                return held.IsBulkyThrowable ? "release / throw" : "place / throw";
            }
        }
        public bool IsRemotePresentation => TryGetComponent<Unity.Netcode.NetworkObject>(out var network) && network.IsSpawned && !network.IsOwner;
        public HeldItem HudPickupTarget => isActiveAndEnabled && CanShowCursor() && Time.timeScale > 0f
            && held == null && reachingFor == null && focusedItem != null && !focusedItem.IsHeld ? focusedItem : null;
        public string HudMessage => Time.time < messageUntil ? interactionMessage : string.Empty;
        public HeldItem Held => held;
        private bool applyingNetworkCarry, interactionPressConsumed;
        public void ConsumeInteractionPress() => interactionPressConsumed = true;
        private int consumedClickFrame = -1;
        public void ConsumeWorldClick() => consumedClickFrame = Time.frameCount;
        public void ApplyNetworkHeldItem(HeldItem item, bool carrying)
        {
            applyingNetworkCarry = true;
            try
            {
                if (carrying) { if (held != item) Adopt(item); }
                else if (held == item) { reachingFor = null; throwMotion?.Cancel(); CancelCharge(); held = null; StanceEmpty(); }
            }
            finally { applyingNetworkCarry = false; }
        }

        public bool ArtifactCarryInputPending => consumedClickFrame == Time.frameCount || pressedAt >= 0f || pickupPending || reachingFor != null
            || (throwMotion != null && throwMotion.IsThrowing)
            || (Keyboard.current != null && (Keyboard.current[InteractionKey].isPressed || Keyboard.current[InteractionKey].wasReleasedThisFrame
                || Keyboard.current[ThrowKey].isPressed || Keyboard.current[ThrowKey].wasReleasedThisFrame));
        public void SuppressCarryForArtifact() { CancelCharge(); throwMotion?.Cancel(); }

        public Transform RightSocket => UsesLeftHand && skeletonGrip != null ? skeletonGrip : (held != null && held.UsePalmContact && palmSocket != null ? palmSocket : rightSocket);
        private Transform palmSocket;
        public Camera OwnerViewCamera => ViewCamera;

        public bool HasFreeHand
        {
            get
            {
                if (held != null || skeletonArms == 0) return false;
                var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
                return skeleton == null || skeleton.World == null || !skeleton.World.Carried(skeleton.BodyId);
            }
        }

        // A scene/prefab can retain an older camera reference after possession switches.
        // Read the active rendered view first; the explicit lens remains the fallback for
        // untagged cameras and scripted tests. NetPlayer disables remote players' cameras.
        private Camera ViewCamera
        {
            get
            {
                var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
                if (skeleton && skeleton.Controls) return skeleton.ActionView;
                Camera view = Camera.main;
                return !DarkFantasy.UI.GameplayInputGate.Blocks(this) && DarkFantasy.Rendering.GameplayView.IsGameplayView(view)
                    && view.transform.IsChildOf(transform) ? view : lens;
            }
        }

        private void Awake()
        {
            if (GetComponent<ItemCarryPose>() == null) gameObject.AddComponent<ItemCarryPose>();
            twoHandCarry = GetComponent<TwoHandCarry>();
            if (twoHandCarry == null) twoHandCarry = gameObject.AddComponent<TwoHandCarry>();
            throwMotion = GetComponent<ItemThrowMotion>();
            if (throwMotion == null) throwMotion = gameObject.AddComponent<ItemThrowMotion>();
            if (GetComponent<HeldItemGrasp>() == null) gameObject.AddComponent<HeldItemGrasp>();
            if (GetComponent<HeldItemPresentation>() == null) gameObject.AddComponent<HeldItemPresentation>();
            if (heroStats == null) heroStats = GetComponent<HeroStats>();
            if (heroStats == null) heroStats = gameObject.AddComponent<HeroStats>();

            if (rig == null)
            {
                rig = GetComponentInChildren<ProceduralRig>();
            }

            if (lens == null)
            {
                lens = GetComponentInChildren<Camera>();
            }

            var animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                carryShoulder = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightUpperArm);
                carryForearm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightLowerArm);
            }

            if (rightSocket == null)
            {
                Transform hand = animator != null && animator.isHuman
                    ? DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightHand)
                    : null;
                rightSocket = hand != null ? hand.Find("ItemSocket_R") : null;
            }

            if (rightSocket == null)
            {
                Debug.LogWarning("ItemHands: no ItemSocket_R — nothing can be picked up.", this);
            }
            handLoadout = GetComponent<HandItemLoadout>();
            if (handLoadout == null) handLoadout = gameObject.AddComponent<HandItemLoadout>();
        }

        private void Start()
        {
            // Start, not Awake: the rig measures itself in Awake and the spring array it reads
            // for the carry pose is only meaningful afterwards.
            if (startingItem != null && held == null && rightSocket != null && CanCarryItem(startingItem))
            {
                Adopt(startingItem);
            }
            else
            {
                StanceEmpty();
            }
        }

        public bool UsesLeftHand { get; private set; }
        private int skeletonArms = 2;
        private Transform skeletonGrip;
        public void SetSkeletonCapacity(int arms, Transform grip)
        {
            skeletonArms = Mathf.Clamp(arms, 0, 2);
            if (skeletonGrip != grip)
            {
                if (skeletonGrip != null && held != null) DropForAssembly();
                StanceEmpty(); skeletonGrip = grip;
                var animator = GetComponentInChildren<Animator>();
                if (animator && animator.isHuman)
                {
                    var leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    bool left = grip && (grip == leftHand || (leftHand && grip.IsChildOf(leftHand)));
                    UsesLeftHand = left;
                    carryShoulder = animator.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                    carryForearm = animator.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                }
            }
            if (!grip) UsesLeftHand = false;
            if (held && held.HandCount > skeletonArms) DropForAssembly();
        }
        public void DropForAssembly()
        {
            reachingFor = null; throwMotion?.Cancel(); Drop(Vector3.zero); CancelCharge();
        }
        /// <summary>Release whatever is held this frame, handing it a velocity (the body's, for a fall).</summary>
        public bool DropWithVelocity(Vector3 velocity)
        {
            reachingFor = null; throwMotion?.Cancel();
            bool dropped = Drop(velocity); CancelCharge();
            return dropped;
        }

        private void Update()
        {
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this)) { CancelForEventFocus(); return; }
            if (!ReferenceEquals(held, null) && (held == null || !held.IsHeld))
            {
                held = null;
                CancelCharge();
                StanceEmpty();
                handLoadout?.RefreshFromHands();
            }
            if (throwMotion != null && throwMotion.IsThrowing) return;
            TickReach();
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !CanShowCursor() || Time.timeScale <= 0f)
            {
                CancelCharge();
                return;
            }

            if (held != null && held.UsesHeavyPlacement)
            {
                Mouse mouse = Mouse.current;
                bool snap = keyboard[Bindings.KeyFor(Bindings.Action.PlacementSnap, Key.LeftShift)].isPressed || (Bindings.KeyFor(Bindings.Action.PlacementSnap, Key.LeftShift)==Key.LeftShift && keyboard.rightShiftKey.isPressed);
                Vector3 delta = Vector3.zero;
                if (mouse != null)
                {
                    delta.y = mouse.scroll.ReadValue().y * placementWheelSensitivity;
                    if (!SkullReleaseUsesR && keyboard[Bindings.KeyFor(Bindings.Action.PlacementTilt, Key.R)].isPressed)
                    {
                        Vector2 drag = mouse.delta.ReadValue() * placementTiltSensitivity;
                        delta.x = -drag.y; delta.z = -drag.x;
                    }
                }
                AdjustHeavyPlacement(delta, snap);
                visiblePlacementAngles = snap ? HeavyPlacement.ResolveAngles(placementAngles, true)
                    : HeavyPlacement.ApproachAngles(visiblePlacementAngles, placementAngles, Time.deltaTime, placementRotationResponse);
            }
            var interaction = keyboard[InteractionKey];
            if (!interaction.isPressed && interactionPressConsumed)
            {
                interactionPressConsumed = false;
            }
            else if (interaction.wasReleasedThisFrame && InteractionKey != ThrowKey)
            {
                var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
                if ((!skeleton || !skeleton.ConsumeInteraction()) && !held) pickupPending = true;
            }
            var key = keyboard[ThrowKey];
            if (pressedAt >= 0f && pressedItem != held) CancelCharge();
            if (key.wasPressedThisFrame && held) BeginPress();
            if (key.wasReleasedThisFrame && pressedAt >= 0f)
            {
                // Resolve after the rig and head camera have updated, using this frame's pose.
                releaseHoldSeconds = Time.time - pressedAt;
                releaseItem = pressedItem;
                releasePending = true;
            }
            else if (!key.isPressed && pressedAt >= 0f) CancelCharge();
        }

        private void BeginPress()
        {
            CancelCharge();
            pressedAt = Time.time;
            pressedItem = held;
            nextPreviewAt = 0f;
        }

        private void ResolveRelease()
        {
            HeldItem itemAtPress = releaseItem;
            float seconds = releaseHoldSeconds;
            bool sameItem = itemAtPress != null && itemAtPress == held;
            CancelCharge();
            if (!sameItem) return;
            if (!held.CanThrow) { Place(); return; }
            if (HeldItemMath.VerbForHold(seconds, throwHoldSeconds) == HeldItemMath.Verb.Place)
            {
                if (held.IsBulkyThrowable) { Place(); return; }
                if (TryFindPlacement(out Vector3 position, out Quaternion rotation))
                {
                    PlaceAt(position, rotation);
                    return;
                }
            }
            float power = Mathf.Max(.32f, ThrowMath.PowerFraction(seconds, throwPeriod));
            if (throwMotion == null || !throwMotion.BeginThrow(power)) ThrowWithPower(power);
        }

        public void CancelForEventFocus()
        {
            CancelCharge();
            throwMotion?.Cancel();
            if (reachingFor != null && held == null) StanceEmpty();
            reachingFor = null;
            heavyPlacement?.Hide();
        }

        private void CancelCharge()
        {
            pressedAt = -1f;
            pressedItem = null;
            pickupPending = false;
            releasePending = false;
            releaseItem = null;
            throwPreview?.Hide();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) { CancelCharge(); throwMotion?.Cancel(); }
        }

        /// <summary>
        /// Take the nearest thing in front of the eye. Public so an autopilot can drive it without
        /// a keyboard, the way <c>DebugMover</c> drives locomotion.
        /// </summary>
        public bool TryTake()
        {
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this)) return false;
            if (held != null || reachingFor != null || rightSocket == null || ViewCamera == null)
            {
                return false;
            }

            HeldItem target = GetPickupTarget(false, out var contact);
            if (target == null)
            {
                return false;
            }

            if (target.HandCount == 2 && handLoadout != null && handLoadout.HasReserve)
            {
                Feedback("First free the reserve slot to take an item with two hands.");
                return false;
            }

            if (!CanCarryItem(target))
            {
                var posture = GetComponent<DarkFantasy.Stealth.CrawlCapsule>();
                Feedback(posture != null && posture.Posture == DarkFantasy.Stealth.LowPosture.Crawl
                    ? "First stand up to take an item with two hands."
                    : "Heavy item: you need room to lift it with two hands.");
                return false;
            }

            // Teeth share the ordinary E target and cursor, but install directly into the mouth.
            var tooth = target.GetComponent<ToothPickup>();
            if (tooth != null) return tooth.Collect(GetComponent<ToothMouth>());

            if (reachSeconds <= 0f)
            {
                Adopt(target);
                return true;
            }

            // The arm goes out FIRST and the item lands in it after. Snapping the prop into a hand
            // that never moved was the whole complaint: nothing on the body acknowledged the pick-up.
            reachingFor = target;
            reachSurface = InteractionAim.PhysicalSurface(contact.collider);
            reachContact = reachSurface.transform.InverseTransformPoint(InteractionAim.ContactPoint(contact));
            reachEndsAt = Time.time + reachSeconds;
            Stance(reachShoulderShiftDegrees, reachForearmShiftDegrees);
            return true;
        }

        /// <summary>
        /// Close the hand once the arm has had its moment, or give up if the thing stopped being
        /// takeable while we were reaching — somebody else's hand, or a prop that despawned.
        /// </summary>
        private void TickReach()
        {
            if (reachingFor == null)
            {
                return;
            }

            if (reachingFor.IsHeld || held != null || !CanCarryItem(reachingFor))
            {
                reachingFor = null;
                StanceEmpty();
                return;
            }

            if (Time.time < reachEndsAt)
            {
                return;
            }

            HeldItem target = reachingFor;
            reachingFor = null;

            // Re-checked at the end, not only at the start: a quarter of a second is long enough to
            // walk away from what you reached for, and the arm should come back empty rather than
            // yank a prop across the room.
            if (StillWithinReach(target))
            {
                Adopt(target);
            }
            else
            {
                StanceEmpty();
            }
        }

        private bool StillWithinReach(HeldItem item)
        {
            Camera view = ViewCamera;
            if (item == null || view == null || !reachSurface || !reachSurface.enabled) return false;
            return CanReachPickupContact(view.transform.position, reachSurface.transform.TransformPoint(reachContact), item.transform, Reach());
        }

        /// <summary>
        /// Place a one-hand item on a surface under the crosshair, or release it at the hand if none is in reach.
        /// Heavy items need a supported spot; bulky throwables can be released directly.
        /// </summary>
        public bool Place()
        {
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this)) return false;
            if (held == null) return false;
            if (held.HandCount == 1)
                return TryFindPlacement(out Vector3 spot, out Quaternion turn) ? PlaceAt(spot, turn) : Drop(Vector3.zero);
            if (!held.UsesHeavyPlacement) return Drop(Vector3.zero);
            if (!TryGetHeavyPlacement(out Vector3 position, out Quaternion rotation, out _, out _))
            { Feedback("You cannot put the item down here: it needs free space and a surface."); return false; }
            return PlaceAt(position, rotation);
        }

        /// <summary>The free, supported spot under the crosshair where the held item would rest, for any item.</summary>
        private bool TryFindPlacement(out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero; rotation = Quaternion.identity;
            if (held == null) return false;
            if (heavyPlacement == null) heavyPlacement = new HeavyPlacement(transform, gameObject.layer);
            return heavyPlacement.Find(held, ViewCamera, placementReach, out position, out rotation, out _, out _, PlacementRotationDegrees);
        }

        /// <summary>Releases the held item at a pose. Over the network the server checks the reach and moves the item there.</summary>
        private bool PlaceAt(Vector3 position, Quaternion rotation)
        {
            var networkCarry = held.GetComponent<NetworkArtifactCarry>();
            if (!applyingNetworkCarry && networkCarry && networkCarry.NetworkActive)
            {
                CancelCharge();
                return networkCarry.IsServer ? networkCarry.ServerPlace(position, rotation) : networkCarry.RequestPlace(this, position, rotation);
            }
            held.transform.SetPositionAndRotation(position, rotation);
            return Drop(Vector3.zero);
        }

        public static bool CanCarry(int handsRequired, bool heavyPermission, bool pairedGrips)
            => handsRequired == 1 || (handsRequired == 2 && heavyPermission && pairedGrips);
        public bool CanCarryItem(HeldItem item)
        {
            if(item == null || item.HandCount > skeletonArms || (item.HandCount == 2 && handLoadout != null && handLoadout.HasReserve)) return false;
            var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton != null && (!skeleton.CanInteract || (skeleton.World && skeleton.World.Carried(skeleton.BodyId)))) return false;
            var posture = GetComponent<DarkFantasy.Stealth.CrawlCapsule>();
            if (item.HandCount == 2 && posture != null && posture.Posture == DarkFantasy.Stealth.LowPosture.Crawl) return false;
            return CanCarry(item.HandCount, item.IsBulkyThrowable || (heroStats != null && heroStats.CanLiftHeavyObjects), item.HasTwoHandGrips);
        }
        public void AdjustHeavyPlacement(Vector3 deltaDegrees, bool snap)
        {
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this)) return;
            if (held == null || !held.UsesHeavyPlacement) return;
            placementAngles = new Vector3(Mathf.Repeat(placementAngles.x + deltaDegrees.x + 180f, 360f) - 180f,
                Mathf.Repeat(placementAngles.y + deltaDegrees.y + 180f, 360f) - 180f,
                Mathf.Repeat(placementAngles.z + deltaDegrees.z + 180f, 360f) - 180f);
            snapPlacement = snap;
        }
        private void Feedback(string text)
        {
            interactionMessage = text;
            messageUntil = Time.time + 2f;
            if (!IsRemotePresentation) DarkFantasy.UI.UiAudio.Play(DarkFantasy.UI.UiCue.Denied, .18f);
        }

        public bool TryGetHeavyPlacement(out Vector3 position, out Quaternion rotation,
            out Vector3 centre, out Vector3 half)
        {
            position = centre = half = Vector3.zero; rotation = Quaternion.identity;
            if (held == null || !held.UsesHeavyPlacement) return false;
            if (heavyPlacement == null) heavyPlacement = new HeavyPlacement(transform, gameObject.layer);
            return heavyPlacement.Find(held, ViewCamera, placementReach, out position, out rotation, out centre, out half,
                PlacementRotationDegrees);
        }

        /// <summary>Launch the held item along the eye's aim.</summary>
        public bool Throw() => ThrowWithPower(IsChargingThrow ? CurrentThrowPower : 1f);

        internal bool EquipForPreview(HeldItem item)
        {
            if (item == null || item.IsHeld || held != null || rightSocket == null || !CanCarryItem(item)) return false;
            Adopt(item);
            return true;
        }

        internal bool CanSwitchLoadout => isActiveAndEnabled && rightSocket != null
            && reachingFor == null && (throwMotion == null || !throwMotion.IsThrowing);

        internal bool StoreForLoadout(Transform storage, out HeldItem item)
        {
            item = held;
            if (!CanSwitchLoadout || (item != null && item.HandCount != 1)) return false;
            CancelCharge();
            if (item != null)
            {
                // Keep the held physics state until this exact object is re-adopted or dropped.
                item.transform.SetParent(storage, true);
                item.gameObject.SetActive(false);
            }
            held = null;
            StanceEmpty();
            return true;
        }

        internal bool RestoreFromLoadout(HeldItem item)
        {
            if (!CanSwitchLoadout || held != null || item == null || item.HandCount != 1
                || !CanCarryItem(item)) return false;
            item.gameObject.SetActive(true);
            Adopt(item);
            return held == item;
        }

        public bool TryGetThrowLaunch(float powerFraction, out ThrowLaunch launch)
        {
            Camera view = ViewCamera;
            if (held == null || !held.CanThrow || view == null)
            {
                launch = default;
                return false;
            }
            // The viewport ray follows the actual view/projection, including custom camera
            // matrices and lens shift; a stored Transform.forward can describe an old view.
            Vector3 direction = view.ViewportPointToRay(new Vector3(.5f, .5f)).direction;
            Vector3 cameraRight = view.cameraToWorldMatrix.MultiplyVector(Vector3.right).normalized;
            Vector3 launchDirection = Quaternion.AngleAxis(-throwElevationDegrees, cameraRight) * direction;
            if (!held.TryGetThrowLaunch(launchDirection * (Mathf.Clamp01(powerFraction) * MaximumThrowSpeed),
                out ThrowLaunch physical))
            {
                launch = default;
                return false;
            }
            Matrix4x4 cameraToWorld = view.cameraToWorldMatrix;
            Vector3 eye = cameraToWorld.MultiplyPoint(Vector3.zero);
            Vector3 right = cameraToWorld.MultiplyVector(Vector3.right).normalized;
            Vector3 up = cameraToWorld.MultiplyVector(Vector3.up).normalized;
            float forward = Mathf.Max(throwCameraOffset.z, physical.Radius + view.nearClipPlane + .03f);
            Vector3 desired = eye + right * throwCameraOffset.x + up * throwCameraOffset.y + direction * forward;
            if (!throwTrajectory.TryFindOrigin(eye, desired, physical.Radius, transform,
                held.transform, out Vector3 origin))
            {
                launch = default;
                return false;
            }
            launch = new ThrowLaunch(origin, physical.Velocity, physical.Gravity, physical.Damping, physical.Radius);
            return true;
        }

        internal bool ReleaseAnimatedThrow(float powerFraction) => ThrowWithPower(powerFraction);

        private bool ThrowWithPower(float powerFraction)
        {
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this)) return false;
            if (held == null || !held.CanThrow || !TryGetThrowLaunch(powerFraction, out ThrowLaunch launch)) return false;
            var networkCarry = held.GetComponent<NetworkArtifactCarry>();
            if (!applyingNetworkCarry && networkCarry && networkCarry.NetworkActive)
            { CancelCharge(); return networkCarry.RequestRelease(this, launch); }
            CancelCharge();
            held.Release(launch);
            held = null;
            StanceEmpty();
            handLoadout?.RefreshFromHands();
            return true;
        }

        private bool Drop(Vector3 launchVelocity)
        {
            if (held == null)
            {
                return false;
            }

            var networkCarry = held.GetComponent<NetworkArtifactCarry>();
            if (!applyingNetworkCarry && networkCarry && networkCarry.NetworkActive)
            {
                CancelCharge();
                if (networkCarry.IsServer) { networkCarry.ServerRelease(); return true; }
                return networkCarry.RequestRelease(this, launchVelocity);
            }
            CancelCharge();
            held.Release(launchVelocity);
            held = null;
            StanceEmpty();
            handLoadout?.RefreshFromHands();
            return true;
        }

        /// <summary>The same eligible target used by the pickup action and hand cursor.</summary>
        public HeldItem GetPickupTarget(bool requireEligibility = true) => GetPickupTarget(requireEligibility, out _);

        private HeldItem GetPickupTarget(bool requireEligibility, out RaycastHit contact)
        {
            contact = default;
            Camera view = ViewCamera;
            if (held != null || reachingFor != null || rightSocket == null || !view) return null;

            var ray = new Ray(view.transform.position, view.transform.forward);
            float reach = Reach();
            HeldItem item = null;
            if (InteractionAim.TryHit(ray, reach, transform, IsPickupSurface, out contact))
            {
                var physical = InteractionAim.PhysicalSurface(contact.collider);
                if (physical && CanReachPickupContact(ray.origin, InteractionAim.ContactPoint(contact),
                        physical.GetComponentInParent<HeldItem>().transform, reach))
                    item = physical.GetComponentInParent<HeldItem>();
            }
            if (!item)
                item = FindPaddedPickup(ray, reach, out contact);

            if (item == null || item.IsHeld || (requireEligibility && !CanCarryItem(item))) return null;
            var tooth = item.GetComponent<ToothPickup>();
            return tooth == null || tooth.CanCollect(GetComponent<ToothMouth>()) ? item : null;
        }

        private static bool IsPickupSurface(Collider collider) =>
            !collider.isTrigger && collider.GetComponentInParent<HeldItem>();

        private HeldItem FindPaddedPickup(Ray ray, float reach, out RaycastHit contact)
        {
            int count;
            do
            {
                count = Physics.SphereCastNonAlloc(ray, castRadius + pickupAimPadding, hitBuffer, reach, ~0, QueryTriggerInteraction.Ignore);
                if (count < hitBuffer.Length) break;
                System.Array.Resize(ref hitBuffer, hitBuffer.Length * 2);
            }
            while (true);

            contact = default;
            HeldItem nearestItem = null;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = hitBuffer[i];
                if (hit.distance >= nearest || hit.transform.IsChildOf(transform)) continue;
                var item = hit.collider.GetComponentInParent<HeldItem>();
                // Test the actual contact line. A nearby table or wall should only block an item it conceals.
                if (!item || InteractionVolume.ForPhysical(hit.collider) ||
                    !CanReachPickupContact(ray.origin, hit.point, item.transform, reach)) continue;
                nearest = hit.distance;
                nearestItem = item;
                contact = hit;
            }
            return nearestItem;
        }

        private bool CanReachPickupContact(Vector3 origin, Vector3 point, Transform item, float reach)
        {
            Vector3 offset = point - origin;
            float distance = offset.magnitude;
            if (distance > reach) return false;
            if (distance <= .001f) return true;
            int count = ReadSightHits(new Ray(origin, offset / distance), distance);
            for (int i = 0; i < count; i++)
            {
                Transform obstacle = sightHits[i].transform;
                if (!obstacle.IsChildOf(transform) && !obstacle.IsChildOf(item)) return false;
            }
            return true;
        }

        private int ReadSightHits(Ray ray, float distance)
        {
            while (true)
            {
                int count = Physics.RaycastNonAlloc(ray, sightHits, distance, ~0, QueryTriggerInteraction.Ignore);
                if (count < sightHits.Length) return count;
                System.Array.Resize(ref sightHits, sightHits.Length * 2);
            }
        }

        private void LateUpdate()
        {
            if (SkullReleaseUsesR) return;
            ResolveLateInteraction();
        }
        // SkeletonBody calls after the resident skull pose and owned camera are current.
        public void ProcessRoutedLateUpdate()
        {
            if (isActiveAndEnabled && SkullReleaseUsesR) ResolveLateInteraction();
        }
        private void ResolveLateInteraction()
        {
            if (!CanShowCursor() || Time.timeScale <= 0f
                || (pressedAt >= 0f && pressedItem != held)) CancelCharge();
            if (releasePending) ResolveRelease();
            if (pickupPending)
            {
                pickupPending = false;
                TryTake();
            }
            focusedItem = CanShowCursor() ? GetPickupTarget() : null;
            if (held != null && held.UsesHeavyPlacement && CanShowCursor() && Time.timeScale > 0f)
            {
                throwPreview?.Hide();
                if (Time.time >= nextPlacementAt)
                {
                    nextPlacementAt = Time.time + 1f / 30f;
                    bool valid = TryGetHeavyPlacement(out _, out Quaternion rotation, out Vector3 centre, out Vector3 half);
                    heavyPlacement.Show(centre, half, rotation, valid);
                }
                return;
            }
            heavyPlacement?.Hide();
            if (!IsChargingThrow)
            {
                throwPreview?.Hide();
                return;
            }
            if (Time.time < nextPreviewAt) return;
            nextPreviewAt = Time.time + 1f / 30f;
            if (!TryGetThrowLaunch(CurrentThrowPower, out ThrowLaunch launch))
            {
                throwPreview?.Hide();
                return;
            }
            if (throwPreview == null) throwPreview = new ThrowPreview(transform, ViewCamera.gameObject.layer, throwTrajectory);
            ThrowImpact impact = throwPreview.Trajectory.Trace(launch, transform, held.transform,
                Time.fixedDeltaTime, trajectorySeconds);
            throwPreview.Show(impact);
        }

        private bool CanShowCursor()
        {
            var skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            if (skeleton && skeleton.Controls) return skeleton.Controls.InputEnabled(skeleton);
            Camera view = ViewCamera;
            return !DarkFantasy.UI.GameplayInputGate.Blocks(this) && DarkFantasy.Rendering.GameplayView.IsGameplayView(view)
                && DarkFantasy.UI.GameplayCursor.Locked;
        }

        private DarkFantasy.UI.UiOverlaySurface legacyHud;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            handCursor?.Hide();
            if(HudPresentationOwner!=null){legacyHud?.Hide();return;}
            legacyHud??=new DarkFantasy.UI.UiOverlaySurface("Legacy hand feedback",35);
            legacyHud.Begin(1);
            try
            {
                if(held!=null&&held.UsesHeavyPlacement&&CanShowCursor())
                    legacyHud.Label("Placement",new Rect(12,Screen.height-88,650,64),
                        "Aim at a surface · "+Bindings.Name(ThrowKey)+" — put down\nWheel — rotate · "+Bindings.Name(Bindings.KeyFor(Bindings.Action.PlacementTilt,Key.R))+" + mouse — tilt · "+Bindings.Name(Bindings.KeyFor(Bindings.Action.PlacementSnap,Key.LeftShift))+" — 15° step","Body18");
                if(held&&held.CanThrow&&CanShowCursor())
                    legacyHud.Label("Throw",new Rect(16,Screen.height-42,650,30),
                        Bindings.Name(ThrowKey)+" — "+HeldReleaseHint,"Body18",false);
                if(Time.time<messageUntil&&CanShowCursor())
                    legacyHud.Label("Message",new Rect((Screen.width-520)*.5f,Screen.height-120,520,40),interactionMessage,"Body18");
                if(focusedItem!=null&&!focusedItem.IsHeld&&held==null&&reachingFor==null&&CanShowCursor())
                {handCursor??=new ItemHandCursor();handCursor.Draw(ViewCamera.pixelRect);}
            }
            finally{legacyHud.End();}
        }

        private void OnDisable()
        {
            legacyHud?.Hide();handCursor?.Hide();
            handLoadout?.ReleaseReserve();
            throwMotion?.Cancel();
            focusedItem = null;
            heavyPlacement?.Hide();
            CancelCharge();
        }

        private void OnDestroy()
        {
            legacyHud?.Dispose();
            heavyPlacement?.Dispose();
            handCursor?.Dispose();
            throwPreview?.Dispose();
        }

        /// <summary>
        /// How far the cast goes. Sized on HEIGHT, not on the arm, because the case that binds is
        /// the floor: the eye rides at 1.67 m and a thing lying at this corpse's own feet is about
        /// 1.5 m away down the look direction. The 0.50 m arm — even with a generous multiplier
        /// for the bend — could not touch the ground it was staring at, which is the one pick-up
        /// every player tries first. One body height clears it with room to lean. Still a feel
        /// number; the derivation only keeps it proportional to the rig.
        /// </summary>
        private float Reach()
        {
            float height = rig != null ? rig.Metrics.Height : 0f;
            return (height > 1e-3f ? height * reachHeightFactor : reachFallback) * pickupReachMultiplier;
        }

        private Transform SocketFor(HeldItem item)
        {
            if (UsesLeftHand && skeletonGrip != null) return skeletonGrip;
            if (!item.UsePalmContact || rightSocket == null) return rightSocket;
            var animator = GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return rightSocket;
            Transform hand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightHand);
            Transform index = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightIndexProximal);
            Transform middle = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightMiddleProximal);
            Transform little = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightLittleProximal);
            if (hand == null || index == null || middle == null || little == null) return rightSocket;
            if (palmSocket == null)
            {
                palmSocket = new GameObject("PalmGripSocket_R").transform;
                palmSocket.SetParent(hand, false);
            }
            palmSocket.localPosition = ResolvePalmContact(hand.InverseTransformPoint(index.position),
                hand.InverseTransformPoint(middle.position), hand.InverseTransformPoint(little.position),
                item.PalmContactAlong, item.PalmSurfaceOffset);
            palmSocket.localRotation = Quaternion.Inverse(hand.rotation) * rightSocket.rotation;
            return palmSocket;
        }

        public static Vector3 ResolvePalmContact(Vector3 index, Vector3 middle, Vector3 little, float along, float surfaceOffset)
        {
            Vector3 normal = Vector3.Cross(index, little).normalized;
            return (index + middle + little) / 3f * Mathf.Clamp01(along) + normal * Mathf.Max(0f, surfaceOffset);
        }

        /// <summary>Put an item straight into the hand, skipping the reach. Used for the item the
        /// scene starts with and by <see cref="TryTake"/> once it has chosen a target.</summary>
        private void Adopt(HeldItem item)
        {
            // Authority already accepted the pickup; a dialogue/input lease may have started while it was in flight.
            if (applyingNetworkCarry ? item == null || item.HandCount > skeletonArms : !CanCarryItem(item)) return;
            var networkCarry = item.GetComponent<NetworkArtifactCarry>();
            if (!applyingNetworkCarry && networkCarry && networkCarry.NetworkActive)
            { networkCarry.RequestTake(this); return; }
            placementAngles = visiblePlacementAngles = Vector3.zero; snapPlacement = false;
            if (item.HandCount == 2)
            {
                if (twoHandCarry == null || !twoHandCarry.Attach(item)) return;
            }
            else item.AttachTo(SocketFor(item));
            held = item;
            if (rig != null && item.HandCount == 1 && item.TryGetCarryBounds(out Vector3 centre, out float radius))
                rig.SetCarriedObject(item.transform, centre, radius);
            Stance(item.ShoulderShiftDegrees, item.ForearmShiftDegrees);
            handLoadout?.RefreshFromHands();
        }

        /// <summary>
        /// Aim the arm's stance at what the current grip asks for. The spring drives it there over
        /// a few tenths of a second, so a pick-up reads as the corpse settling the thing into its
        /// hand rather than the arm teleporting.
        ///
        /// No previous value is remembered and none is restored: the shift rides ON TOP of the
        /// scene's tuned rest offset, so letting go is simply asking for zero. The earlier version
        /// of this wrote the tuned number itself and had to hand it back afterwards — one dropped
        /// restore and the hand-tuned pose was gone for the session.
        /// </summary>
        private void StanceEmpty()
        {
            if (rig != null) rig.SetCarriedObject(null, Vector3.zero, 0f);
            Stance(emptyShoulderShiftDegrees, emptyForearmShiftDegrees);
        }

        private void Stance(float shoulderDegrees, float forearmDegrees)
        {
            if (rig == null)
            {
                return;
            }

            if (carryShoulder != null)
            {
                rig.SetPoseShift(carryShoulder, shoulderDegrees);
            }

            if (carryForearm != null)
            {
                rig.SetPoseShift(carryForearm, forearmDegrees);
            }
        }
    }
}
