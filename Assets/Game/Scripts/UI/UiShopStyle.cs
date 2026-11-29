using UnityEngine;

namespace DarkFantasy.UI
{
    public sealed class UiShopStyle : MonoBehaviour
    {
        [SerializeField] private Color common = new Color32(189,186,169,255);
        [SerializeField] private Color uncommon = new Color32(197,218,163,255);
        [SerializeField] private Color rare = new Color32(219,194,253,255);
        [SerializeField] private Color exceptional = new Color32(246,201,132,255);
        [SerializeField,Range(1,1.5f)] private float selectedScale=1.24f;
        [SerializeField,Range(0,.2f)] private float selectedLift=.08f;
        public float SelectedScale=>selectedScale;
        public float SelectedLift=>selectedLift;
        public Color Rarity(ushort itemId) => itemId == 2 || itemId == 6 ? uncommon
            : itemId == 5 ? rare : itemId == DarkFantasy.Equipment.CharismaRule.ItemId ? exceptional : common;
    }
}
