using UnityEngine;

namespace DarkFantasy.Inspection
{
    /// <summary>Inspection is a capability, independent of HeldItem pickup/throw physics.</summary>
    [DisallowMultipleComponent]
    public sealed class InspectableItem : MonoBehaviour
    {
        [SerializeField] private string itemId = "item";
        [SerializeField] private string title = "Предмет";
        [SerializeField] private Transform visualRoot;
        [SerializeField, TextArea] private string simpleThought = "Что это?..";
        [SerializeField, TextArea] private string attentiveThought = "Стоит рассмотреть внимательнее.";
        [SerializeField, TextArea] private string insightfulThought = "Теперь понятнее.";
        public string ItemId => itemId;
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
