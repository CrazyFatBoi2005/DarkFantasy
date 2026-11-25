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
        public string ItemId => itemId;
        public string DocumentText => documentText;
        public bool IsDocument => !string.IsNullOrWhiteSpace(documentText) || itemId == "quest-drawing";
        public string Title
        {
            get
            {
                var held = GetComponent<DarkFantasy.Items.HeldItem>();
                return held != null ? held.DisplayName : title;
            }
        }
        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        public string Thought(int intelligence) => intelligence <= 0 ? simpleThought : intelligence < 3 ? attentiveThought : insightfulThought;
        public void Configure(string id, string label, string low, string medium, string high)
        { itemId = id; title = label; simpleThought = low; attentiveThought = medium; insightfulThought = high; }
    }
}
