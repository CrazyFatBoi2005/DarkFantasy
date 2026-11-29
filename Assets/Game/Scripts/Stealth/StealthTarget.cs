using Bindings = DarkFantasy.UI.ControlBindings;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Stealth
{
    [DefaultExecutionOrder(-50), DisallowMultipleComponent]
    public sealed class StealthTarget : MonoBehaviour
    {
        private static readonly List<StealthTarget> active = new List<StealthTarget>();
        public static IReadOnlyList<StealthTarget> Active => active;
        [SerializeField] private bool readLocalInput = true;
        [SerializeField, Range(.1f, 1f)] private float movementMultiplier = .45f;
        [SerializeField, Range(.1f, 1f)] private float crouchSpeedMultiplier = .75f;
        [SerializeField] private int fallbackDexterity;
        [SerializeField] private int fallbackClassModifier;
        private PlayerCharacteristics characteristics;
        private CharacterController capsule;
        private Transform head, chest, hips, leftShoulder, rightShoulder;
        private DarkFantasy.Net.NetPlayer net;
        private DarkFantasy.Skeleton.SkeletonBody skeleton;
        private Vector3 previousPosition;
        private float speed;
        private bool intent;
        private DarkFantasy.Items.ItemHands hands;
        private CrawlBlockedFeedback blockedFeedback;
        private bool warned;
        private IStealthForm form;
        private int FormBonus => form!=null&&form.FormActive?form.StealthBonus:0;
        [SerializeField, Range(.1f, 1f)] private float oneHandSpeedFactor = .65f;
        public int OccupiedHands => hands != null && hands.Held != null ? hands.Held.HandCount : 0;
        public static bool CanCrawl(int occupiedHands) => occupiedHands < 2;
        public static float CrawlSpeedFactor(int occupiedHands, float oneHandFactor) =>
            occupiedHands >= 2 ? 0f : occupiedHands == 1 ? Mathf.Clamp01(oneHandFactor) : 1f;
        private CrawlCapsule crawlCapsule;
        public LowPosture RequestedPosture => CrawlIntent
            ? (CanCrawl(OccupiedHands) ? LowPosture.Crawl : LowPosture.Standing)
            : intent ? LowPosture.Crouch : LowPosture.Standing;
        internal bool TraversalCrawl { get; set; }
        public bool CrawlIntent => ForcedCrawl || TraversalCrawl;
        /// <summary>Crawling that is not a choice (a lost leg): the body stays down whatever Ctrl does.</summary>
        public bool ForcedCrawl { get; set; }
        public LowPosture Posture => form != null && form.FormActive || crawlCapsule == null
            ? RequestedPosture : crawlCapsule.Posture;
        public bool SneakRequested => Posture != LowPosture.Standing;
        // Castle tutorial: a remote player's copy on the server has no input, no lowered capsule and no ground contact,
        // so the owner reports its own sneaking state and the server copy uses it. Null keeps the normal local rule.
        private bool? remoteSneaking;
        public void SetRemoteSneaking(bool? value) { remoteSneaking = value; }
        public bool IsSneaking => remoteSneaking ?? (speed <= SneakSpeedLimit &&
            (net && net.IsSpawned && !net.IsOwner ? net.Posture != LowPosture.Standing
                : SneakRequested && (capsule == null || capsule.isGrounded)));
        public float MovementMultiplier => SpeedMultiplierFor(Posture);
        private float SpeedMultiplierFor(LowPosture posture) => posture == LowPosture.Crawl
            ? movementMultiplier * CrawlSpeedFactor(OccupiedHands, oneHandSpeedFactor) : crouchSpeedMultiplier;
        public int ClassModifier => characteristics != null && characteristics.CharacterClass != null
            ? characteristics.CharacterClass.StealthModifier : fallbackClassModifier;
        public int Modifier => (characteristics != null ? characteristics.Get(Characteristic.Dexterity) : fallbackDexterity) + ClassModifier + FormBonus;
        public bool IsLocal => skeleton != null ? skeleton.Local : net == null || !net.IsSpawned || net.IsOwner;
        private DarkFantasy.Locomotion.PlayerBodyMover mover;
        private float SneakSpeedLimit => mover != null
            ? mover.WalkSpeed * SpeedMultiplierFor(net && net.IsSpawned && !net.IsOwner ? net.Posture : Posture) + .15f : 1.5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegistry() { active.Clear(); }
        private void Awake()
        {
            foreach(var component in GetComponents<MonoBehaviour>())if(component is IStealthForm candidate){form=candidate;break;}
            hands = GetComponent<DarkFantasy.Items.ItemHands>();
            characteristics = GetComponent<PlayerCharacteristics>();
            capsule = GetComponent<CharacterController>();
            if(capsule!=null)
            {
                crawlCapsule=GetComponent<CrawlCapsule>();
                if(crawlCapsule==null)crawlCapsule=gameObject.AddComponent<CrawlCapsule>();
            }
            net = GetComponent<DarkFantasy.Net.NetPlayer>();
            skeleton = GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            mover = GetComponent<DarkFantasy.Locomotion.PlayerBodyMover>();
            var animator = GetComponentInChildren<Animator>();
            if (animator != null && animator.isHuman)
            {
                head = animator.GetBoneTransform(HumanBodyBones.Head);
                chest = animator.GetBoneTransform(HumanBodyBones.Chest);
                hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                leftShoulder = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightShoulder = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
        }
        private void OnEnable() { if (!active.Contains(this)) active.Add(this); previousPosition = transform.position; }
        private void OnDisable() { active.Remove(this); intent = false; }
        private void Update()
        {
            if (!readLocalInput) return;
            if (!IsLocal || (skeleton != null && (!skeleton.HasHead || (skeleton.Controls && !skeleton.Controls.InputEnabled(skeleton)))))
            {
                intent = false;
                return;
            }
            var keyboard = Keyboard.current;
            intent = !DarkFantasy.UI.GameplayInputGate.Blocks(this) && keyboard != null && (keyboard[Bindings.KeyFor(Bindings.Action.Crouch, Key.LeftCtrl)].isPressed || (Bindings.KeyFor(Bindings.Action.Crouch, Key.LeftCtrl) == Key.LeftCtrl && keyboard.rightCtrlKey.isPressed))
                && DarkFantasy.UI.GameplayCursor.Locked && Time.timeScale > 0f;
        }
        private void LateUpdate()
        {
            bool blocked = IsLocal && CrawlIntent && !CanCrawl(OccupiedHands);
            if (blocked && !warned)
            {
                if (blockedFeedback == null) blockedFeedback = GetComponent<CrawlBlockedFeedback>();
                if (blockedFeedback == null) blockedFeedback = gameObject.AddComponent<CrawlBlockedFeedback>();
                blockedFeedback.Show();
            }
            warned = blocked;
            float dt = Time.deltaTime;
            if (dt > 0f) speed = Vector3.ProjectOnPlane(transform.position - previousPosition, Vector3.up).magnitude / dt;
            previousPosition = transform.position;
        }
        public void SetSneakIntent(bool value) { intent = value; }
        public DiceCheckResult Roll(int first, int second, int difficulty, bool disadvantage)
        {
            if (characteristics != null)
                return characteristics.Equipment.State.Check(Characteristic.Dexterity, CheckContext.General,
                    first, second, difficulty, ClassModifier + FormBonus, disadvantage);
            return DiceCheck.Resolve(first, second, false, disadvantage, Modifier, difficulty);
        }
        public Vector3 Sample(int index)
        {
            if(form!=null&&form.FormActive)return form.StealthSample(index);
            Transform bone = index == 0 ? head : index == 1 ? chest : index == 2 ? hips : index == 3 ? leftShoulder : rightShoulder;
            if (bone != null) return bone.position;
            Bounds bounds = capsule != null ? capsule.bounds : new Bounds(transform.position + Vector3.up * .8f, new Vector3(.5f, 1.6f, .5f));
            if (index == 0) return bounds.center + Vector3.up * bounds.extents.y * .8f;
            if (index == 2) return bounds.center - Vector3.up * bounds.extents.y * .35f;
            if (index == 3 || index == 4) return bounds.center + transform.right * bounds.extents.x * (index == 3 ? -.8f : .8f);
            return bounds.center;
        }
    }
}
