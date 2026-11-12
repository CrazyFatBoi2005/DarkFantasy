using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// A pedestal in the equip area, one per corridor, showing the item the corridor's player bought in the orb. It is a plain
    /// scene object on every peer, driven only by replicated state; the real <see cref="InspectableItem"/> on it opens the real
    /// inspection screen. The shape is a stand-in for the item's art (equipment definitions carry no world model); the name and
    /// the description come from the item's real stats and effects.
    /// </summary>
    public sealed class TutorialItemDisplay : MonoBehaviour
    {
        [SerializeField, Min(0)] private int corridor;
        [SerializeField] private InspectableItem inspectable;
        [SerializeField] private GameObject visual;
        [SerializeField] private Collider pick;

        private ushort shown;

        public int Corridor => corridor;
        public InspectableItem Inspectable => inspectable;

        private void Update()
        {
            var controller = CastleTutorialController.Instance;
            ushort item = 0;
            if (controller != null && controller.IsSpawned && controller.TryOwnerEntry(corridor, out var entry)) item = entry.FirstItem;
            if (visual != null && visual.activeSelf != (item != 0)) visual.SetActive(item != 0);
            if (pick != null && pick.enabled != (item != 0)) pick.enabled = item != 0;
            if (item == shown || item == 0) { if (item == 0) shown = 0; return; }
            var catalog = controller != null ? controller.Catalog : null;
            var definition = catalog != null ? catalog.Item(item) : null;
            if (definition == null || inspectable == null) return;
            shown = item;
            string effects = CastleItemText.Effects(definition);
            string low = definition.DisplayName + ". Что-то необычное.";
            string medium = definition.DisplayName + ".\n" + effects;
            inspectable.Configure("castle.item." + item, definition.DisplayName, low, medium, medium + "\n\nНадень её: Tab.");
        }
    }
}
