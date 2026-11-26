using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Lets legacy layout containers measure a nested shared text prefab.</summary>
    public sealed class UiPreferredTextLayout : MonoBehaviour, ILayoutElement
    {
        private Text label;
        private Text Label => label != null ? label : label = GetComponentInChildren<Text>();
        public void CalculateLayoutInputHorizontal() { }
        public void CalculateLayoutInputVertical() { }
        public float minWidth => 0;
        public float preferredWidth => Label != null ? Label.preferredWidth : 0;
        public float flexibleWidth => -1;
        public float minHeight => Label != null ? Label.minHeight : 0;
        public float preferredHeight => Label != null ? Label.preferredHeight : 0;
        public float flexibleHeight => -1;
        public int layoutPriority => 0;
    }
}
