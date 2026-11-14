using UnityEngine;

namespace DarkFantasy.Items
{
    [DisallowMultipleComponent, AddComponentMenu("Dark Fantasy/Items/Inventory presentation")]
    public sealed class ItemInventoryPresentation : MonoBehaviour
    {
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite inventoryIcon;
        [SerializeField, Tooltip("Optional item-only model for a future portrait renderer. Not a gameplay spawn prefab.")]
        private GameObject previewModel;
        public string Description => description;
        public Sprite InventoryIcon => inventoryIcon;
        public GameObject PreviewModel => previewModel;
    }
}
