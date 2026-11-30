using DarkFantasy.Items;
using DarkFantasy.Stealth;
using UHPA.Anatomy;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Locomotion
{
    public enum LegSide { Left, Right }

    /// <summary>
    /// Leg loss for the Watcher: the held item is released first (same frame, inheriting the body's velocity), the body
    /// falls as the game ragdoll at the project's normal physics rate, and once it has settled the lying pose is
    /// handed to the UHPA crawl (no standing pose in between). Standing up is impossible while a leg is missing.
    /// Future damage systems call <see cref="LoseLeg"/> / <see cref="RestoreLegs"/>; K, L and F9 are debug keys.
    /// Authored values are unvalidated hypotheses.
    /// </summary>
    [DefaultExecutionOrder(-100), DisallowMultipleComponent]
    public sealed class WatcherLegLoss : MonoBehaviour
    {
        public enum Phase { Healthy, Falling, Crawling }

        [SerializeField] private bool debugKeys = true;
        [Header("Fall and settle (hypotheses)")]
        [SerializeField, Min(.1f)] private float minimumFallSeconds = .8f;
        [SerializeField, Min(1f)] private float maximumFallSeconds = 5f;
        [SerializeField, Min(.01f)] private float settleLinearSpeed = .2f;
        [SerializeField, Min(.01f)] private float settleAngularSpeed = 1.5f;
        [SerializeField, Min(.05f)] private float settleHoldSeconds = .4f;
        [Header("Recovery into the crawl")]
        [SerializeField, Min(.05f)] private float poseFadeSeconds = .7f;
        [SerializeField, Min(.05f)] private float cameraBlendSeconds = .6f;

        private PlayerBodyMover mover;
        private PlayerRagdoll ragdoll;
        private StealthTarget stealth;
        private ItemHands hands;
        private WatcherUhpaLocomotion uhpa;
        private float lostAt, settledFor, handedOverAt;
        private Transform leftShin, rightShin;
        private Vector3 leftShinScale = Vector3.one, rightShinScale = Vector3.one;

        public bool LeftMissing { get; private set; }
        public bool RightMissing { get; private set; }
        public bool AnyMissing => LeftMissing || RightMissing;
        public Phase Stage { get; private set; }
        /// <summary>Seconds from the loss to the ragdoll coming to rest (hand-over), for measurement.</summary>
        public float SecondsToSettle { get; private set; }
        /// <summary>Seconds from the loss to the UHPA crawl being fully blended.</summary>
        public float SecondsToCrawl { get; private set; }
        private bool crawlTimed;

        private void Awake()
        {
            mover = GetComponent<PlayerBodyMover>();
            ragdoll = GetComponent<PlayerRagdoll>();
            stealth = GetComponent<StealthTarget>();
            hands = GetComponent<ItemHands>();
            uhpa = GetComponent<WatcherUhpaLocomotion>();
        }

        /// <summary>Debug keys exist only in the editor and development builds; the serialized toggle is an extra switch.</summary>
        public static bool DebugKeysAllowed(bool toggle, bool editor, bool developmentBuild) => toggle && (editor || developmentBuild);

        // Disabling or destroying the component mid-loss must not leave the body forced into the crawl with the get-up
        // blocked, or a collapsed shin: the loss state is dropped, an active ragdoll stays down and R stands it up.
        private void OnDisable()
        {
            if (stealth != null) stealth.ForcedCrawl = false;
            if (ragdoll != null) ragdoll.BlockManualRise = false;
            LeftMissing = RightMissing = false;
            Stage = Phase.Healthy;
            ShowLegs();
        }

        public bool IsMissing(bool left) => left ? LeftMissing : RightMissing;

        public void LoseLeg(LegSide side)
        {
            if (side == LegSide.Left) LeftMissing = true; else RightMissing = true;
            if (stealth != null) stealth.ForcedCrawl = true;
            if (ragdoll != null) ragdoll.BlockManualRise = true;
            // 1. The item is released first, this frame, carrying the body's velocity.
            if (hands != null && hands.Held != null) hands.DropWithVelocity(mover != null ? mover.WorldVelocity : Vector3.zero);
            // 2. The body falls: the game ragdoll inherits the controller's velocity.
            if (Stage == Phase.Healthy)
            {
                lostAt = Time.time; settledFor = 0f; crawlTimed = false; SecondsToSettle = SecondsToCrawl = 0f;
                if (ragdoll != null && ragdoll.CanRagdoll)
                {
                    ragdoll.Enter();
                    Stage = Phase.Falling;
                }
                else Stage = Phase.Crawling;
            }
        }

        public void RestoreLegs()
        {
            bool wasLost = Stage != Phase.Healthy || AnyMissing;
            LeftMissing = RightMissing = false;
            if (stealth != null) stealth.ForcedCrawl = false;
            if (ragdoll != null) ragdoll.BlockManualRise = false;
            ShowLegs();
            // The lying pose fade belongs to the lost leg: it must not carry on over the healthy body.
            if (uhpa != null) uhpa.CancelPoseFade();
            // A dead ragdoll gets up the ordinary way whatever the stage says (a knock-down while crawling can leave
            // the stage on Crawling for a frame). Crawling with a live body: the crawl blends out and the capsule stands.
            if (wasLost && ragdoll != null && ragdoll.Dead) ragdoll.StandUp();
            Stage = Phase.Healthy;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (DebugKeysAllowed(debugKeys, Application.isEditor, Debug.isDebugBuild) && keyboard != null && Cursor.lockState == CursorLockMode.Locked)
            {
                if (DarkFantasy.UI.ControlBindings.UnboundShortcutPressed(keyboard.kKey)) LoseLeg(LegSide.Left);
                else if (DarkFantasy.UI.ControlBindings.UnboundShortcutPressed(keyboard.lKey)) LoseLeg(LegSide.Right);
                else if (DarkFantasy.UI.ControlBindings.UnboundShortcutPressed(keyboard.f9Key)) RestoreLegs();
            }
            // Another source puts the one-legged body down again while it crawls (the legacy K key, a knock-down): the
            // fall is run again, otherwise nothing would hand the settled ragdoll back (and R is blocked) - stuck.
            if (Stage == Phase.Crawling && AnyMissing && ragdoll != null && ragdoll.Dead && !ragdoll.Rising)
            {
                lostAt = Time.time; settledFor = 0f;
                Stage = Phase.Falling;
            }
            if (Stage == Phase.Falling) TickFall();
            else if (Stage == Phase.Crawling && !crawlTimed && uhpa != null && uhpa.UhpaOwnsPose && uhpa.CrawlWeight > .999f)
            {
                crawlTimed = true;
                SecondsToCrawl = Time.time - lostAt;
            }
        }

        private void TickFall()
        {
            if (ragdoll == null || !ragdoll.Dead)
            {
                // Something else ended the ragdoll (a legacy get-up): the leg is still gone.
                Stage = Phase.Crawling;
                return;
            }
            if (ragdoll.Rising) return;
            float elapsed = Time.time - lostAt;
            settledFor = elapsed >= minimumFallSeconds && ragdoll.IsSettled(settleLinearSpeed, settleAngularSpeed)
                ? settledFor + Time.deltaTime : 0f;
            if (settledFor < settleHoldSeconds && elapsed < maximumFallSeconds) return;
            Vector3 toHead = ragdoll.HeadPosition - ragdoll.PelvisPosition;
            toHead.y = 0f;
            // The lying body crawls the way its head points; a body whose head is over the pelvis keeps its heading.
            Quaternion heading = toHead.sqrMagnitude > .0225f ? Quaternion.LookRotation(toHead.normalized, Vector3.up)
                : Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            if (!ragdoll.HandOverToLocomotion(heading, cameraBlendSeconds)) return;
            if (uhpa != null) uhpa.BeginPoseFade(poseFadeSeconds);
            SecondsToSettle = Time.time - lostAt;
            handedOverAt = Time.time;
            Stage = Phase.Crawling;
        }

        // Before the ragdoll copies its pose: world poses of bones below a collapsed parent cannot be restored, so a
        // falling body always shows the whole leg.
        private void LateUpdate()
        {
            if (!(Stage == Phase.Crawling && ragdoll != null && !ragdoll.Dead && uhpa != null && uhpa.UhpaOwnsPose)) ShowLegVisual();
        }

        /// <summary>Both shins at their authored scale: the state whenever UHPA does not pose the body (legacy rig, air, ragdoll).</summary>
        public void ShowLegVisual() { SetShin(true, false); SetShin(false, false); }

        /// <summary>
        /// Called by the pose owner after its graph has written the bones (the graph rewrites every bound bone, scale
        /// included, so a scale set earlier in the frame would be lost): the shin and foot of a lost leg collapse into
        /// the knee while nothing but UHPA's crawl poses the body.
        /// </summary>
        public void ApplyLegVisual()
        {
            bool hide = Stage == Phase.Crawling && ragdoll != null && !ragdoll.Dead;
            SetShin(true, hide && LeftMissing);
            SetShin(false, hide && RightMissing);
        }

        private bool leftScaleKnown, rightScaleKnown;
        public Transform ShinOf(bool left) => left ? leftShin : rightShin;
        public string ScaleInfo => $"left known={leftScaleKnown} {leftShinScale} right known={rightScaleKnown} {rightShinScale}";

        private void SetShin(bool left, bool hidden)
        {
            Transform shin = left ? leftShin : rightShin;
            if (shin == null && uhpa != null)
            {
                shin = uhpa.RigBone(left ? BoneRole.LeftLowerLeg : BoneRole.RightLowerLeg);
                if (left) leftShin = shin; else rightShin = shin;
            }
            if (shin == null) return;
            // The authored scale is read while the leg is shown (the model carries a unit-compensation scale).
            if (!hidden && !(left ? leftScaleKnown : rightScaleKnown))
            {
                if (left) { leftShinScale = shin.localScale; leftScaleKnown = true; }
                else { rightShinScale = shin.localScale; rightScaleKnown = true; }
            }
            if (hidden && !(left ? leftScaleKnown : rightScaleKnown)) return;
            Vector3 original = left ? leftShinScale : rightShinScale;
            shin.localScale = hidden ? original * .001f : original;
        }

        private void ShowLegs()
        {
            if (leftShin != null) leftShin.localScale = leftShinScale;
            if (rightShin != null) rightShin.localScale = rightShinScale;
        }
    }
}
