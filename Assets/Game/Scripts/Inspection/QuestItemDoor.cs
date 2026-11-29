using DarkFantasy.Interaction;
using DarkFantasy.Items;
using UnityEngine;
using UnityEngine.Events;

namespace DarkFantasy.Inspection
{
    public sealed class QuestItemDoor : MonoBehaviour
    {
        [SerializeField] private HeldItem issuedItem;
        [SerializeField] private Transform receivedSlot;
        [SerializeField] private string acceptedItemId = "lab-seal";
        [SerializeField] private bool canIssue = true;
        [SerializeField] private bool canReceive;
        [SerializeField, Min(.1f)] private float issueSeconds = .85f;
        [SerializeField] private UnityEvent onIssued = new UnityEvent();
        [SerializeField] private UnityEvent onReceived = new UnityEvent();
        private ItemExchangeState state;
        private Vector3 start, end;
        private float elapsed = -1;
        private bool initialized;
        private Collider[] issueColliders;
        private bool[] colliderStates;
        private Rigidbody issueBody;
        private bool bodyWasKinematic, ownsPhysics;
        private RigidbodyInterpolation bodyInterpolation;
        public ItemExchangeState State => state ?? (state = new ItemExchangeState(acceptedItemId) { CanIssue = canIssue, CanReceive = canReceive });
        public HeldItem IssuedItem => issuedItem;
        public UnityEvent OnIssued => onIssued;
        public UnityEvent OnReceived => onReceived;
        public void Configure(HeldItem item, Transform receipt, string acceptedId) { issuedItem = item; receivedSlot = receipt; acceptedItemId = acceptedId; state = null; initialized = false; if (Application.isPlaying) InitializePaper(); }
        public void SetCanIssue(bool value) { canIssue = value; State.CanIssue = value; }
        public void SetCanReceive(bool value) { canReceive = value; State.CanReceive = value; }
        private void Awake() => InitializePaper();
        private void Start() => InteractionVolume.Ensure(this, InteractionVolume.FindPhysical(this));
        private void InitializePaper()
        {
            if (initialized || issuedItem == null || issuedItem.IsHeld) return;
            start = issuedItem.transform.position; end = start - transform.forward * .65f; issuedItem.gameObject.SetActive(false); initialized = true;
        }
        public bool TryInteract(ItemHands hands)
        {
            if (hands == null) return false;
            InitializePaper();
            if (hands.Held != null)
            {
                var item = hands.Held; var inspectable = item.GetComponent<InspectableItem>();
                if (inspectable == null || receivedSlot == null || !State.Accepts(inspectable.ItemId)) return false;
                // This is a transfer into the receipt slot. It does not run free-placement targeting.
                if (DarkFantasy.UI.GameplayInputGate.Blocks(hands) || !hands.DropWithVelocity(Vector3.zero)) return false;
                // State is committed before callbacks so external events cannot duplicate acceptance.
                State.TryReceive(inspectable.ItemId);
                item.transform.position = receivedSlot.position; item.transform.rotation = receivedSlot.rotation;
                var body = item.GetComponent<Rigidbody>(); if (body != null) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; body.isKinematic = true; }
                item.gameObject.SetActive(false); onReceived.Invoke(); return true;
            }
            if (issuedItem == null || issuedItem.IsHeld || !State.TryIssue()) return false;
            issueColliders = issuedItem.GetComponentsInChildren<Collider>(true); colliderStates = new bool[issueColliders.Length];
            for (int i = 0; i < issueColliders.Length; i++) { colliderStates[i] = issueColliders[i].enabled; issueColliders[i].enabled = false; }
            issueBody = issuedItem.GetComponent<Rigidbody>();
            if (issueBody != null)
            {
                bodyWasKinematic = issueBody.isKinematic; bodyInterpolation = issueBody.interpolation;
                if (!bodyWasKinematic) { issueBody.linearVelocity = Vector3.zero; issueBody.angularVelocity = Vector3.zero; }
                issueBody.isKinematic = true; issueBody.interpolation = RigidbodyInterpolation.None;
            }
            ownsPhysics = true; issuedItem.gameObject.SetActive(true);
            elapsed = 0; onIssued.Invoke(); return true;
        }
        private void Update()
        {
            if (elapsed < 0 || issuedItem == null) return;
            elapsed = Mathf.Min(issueSeconds, elapsed + Time.deltaTime);
            issuedItem.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, elapsed / issueSeconds));
            if (elapsed >= issueSeconds) { RestoreIssuePhysics(); elapsed = -1; }
        }
        private void RestoreIssuePhysics()
        {
            if (!ownsPhysics) return; ownsPhysics = false;
            if (issueColliders != null) for (int i = 0; i < issueColliders.Length; i++) if (issueColliders[i] != null) issueColliders[i].enabled = colliderStates[i];
            if (issueBody != null) { issueBody.isKinematic = bodyWasKinematic; issueBody.interpolation = bodyInterpolation; }
        }
        private void OnDisable() { RestoreIssuePhysics(); elapsed = -1; }
    }
}
