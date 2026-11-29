using DarkFantasy.Castle;
using DarkFantasy.Interaction;
using DarkFantasy.Items;
using UnityEngine;

namespace DarkFantasy.Inspection
{
    /// <summary>Inspection is a capability, independent of HeldItem pickup/throw physics.</summary>
    [DisallowMultipleComponent]
    public sealed class InspectableItem : MonoBehaviour
    {
        [SerializeField] private string itemId = "item";
        [SerializeField] private string title = "Item";
        [SerializeField] private Transform visualRoot;
        [SerializeField, TextArea(3, 9)] private string documentText;
        [SerializeField, TextArea] private string simpleThought = "What is this?..";
        [SerializeField, TextArea] private string attentiveThought = "Worth a closer look.";
        [SerializeField, TextArea] private string insightfulThought = "Clearer now.";
        private Collider interactionSurface;

        public string ItemId => itemId;
        public string DocumentText => documentText;
        public bool IsDocument => !string.IsNullOrWhiteSpace(documentText) || itemId == "quest-drawing";
        public string Title
        {
            get
            {
                var held = GetComponent<HeldItem>();
                return held != null ? held.DisplayName : title;
            }
        }
        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        public Collider InteractionSurface => interactionSurface ? interactionSurface : FindInteractionSurface();

        private Collider FindInteractionSurface()
        {
            // The castle display lives on the same group as the pedestal and other room geometry.
            var display = GetComponent<TutorialItemDisplay>();
            return display && display.InteractionSurface ? display.InteractionSurface : InteractionVolume.FindPhysical(this);
        }

        private void Start()
        {
            interactionSurface = FindInteractionSurface();
            if (TryGetComponent<HeldItem>(out var held) && held.EnsureInteractionVolume()) return;
            InteractionVolume.Ensure(this, interactionSurface);
        }

        public string Thought(int intelligence) => intelligence <= 0 ? simpleThought : intelligence < 3 ? attentiveThought : insightfulThought;
        public void Configure(string id, string label, string low, string medium, string high)
        { itemId = id; title = label; simpleThought = low; attentiveThought = medium; insightfulThought = high; }
    }
}
