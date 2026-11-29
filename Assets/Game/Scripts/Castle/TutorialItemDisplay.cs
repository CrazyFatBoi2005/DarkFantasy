using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using DarkFantasy.Wardrobe;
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
        [SerializeField, Tooltip("The wardrobe art of the shop items. The pedestal shows the real item art when there is some, a stand-in shape otherwise.")] private WardrobeItem[] appearances = System.Array.Empty<WardrobeItem>();
        private GameObject art;

        private ushort shown;

        public int Corridor => corridor;
        /// <summary>Where the item really is: the pick collider, else the inspectable, else this object (which may be the obstacle's root, far away).</summary>
        public Vector3 ItemPosition => pick != null ? pick.bounds.center : inspectable != null ? inspectable.transform.position : transform.position;
        public InspectableItem Inspectable => inspectable;
        public Collider InteractionSurface => pick;

        private void Update()
        {
            var controller = CastleTutorialController.Instance;
            ushort item = 0;
            if (controller != null && controller.IsSpawned && controller.TryOwnerEntry(corridor, out var entry)) item = entry.FirstItem;
            if (visual != null && visual.activeSelf != (item != 0)) visual.SetActive(item != 0);
            if (pick != null && pick.enabled != (item != 0)) pick.enabled = item != 0;
            if (item == shown || item == 0) { if (item == 0 && shown != 0) { shown = 0; ShowArt(0); } return; }
            var catalog = controller != null ? controller.Catalog : null;
            var definition = catalog != null ? catalog.Item(item) : null;
            if (definition == null || inspectable == null) return;
            shown = item;
            ShowArt(item);
            string effects = CastleItemText.Effects(definition);
            string low = CastleLocale.Format("item.inspect.simple", definition.DisplayName);
            string medium = CastleLocale.Format("item.inspect.attentive", definition.DisplayName, effects);
            inspectable.Configure("castle.item." + item, definition.DisplayName, low, medium, CastleLocale.Format("item.inspect.insightful", medium, CastleControls.Name(CastleControls.EquipmentKey)));
        }

        /// <summary>Puts the item's real art on the pedestal (children of the stand-in), hiding the stand-in shape while art is shown.</summary>
        private void ShowArt(ushort item)
        {
            if (art != null) { Destroy(art); art = null; }
            var shape = visual != null ? visual.GetComponent<Renderer>() : null;
            WardrobeItem found = null;
            if (item != 0 && appearances != null)
                foreach (var a in appearances) if (a != null && a.Definition != null && a.Definition.Id == item && a.Prefab != null) { found = a; break; }
            if (shape != null) shape.enabled = found == null;
            if (found == null || visual == null) return;
            art = Instantiate(found.Prefab, visual.transform);
            art.name = "Item art";
            art.transform.localPosition = Vector3.zero; art.transform.localRotation = Quaternion.Inverse(visual.transform.localRotation);   // upright, whatever the stand-in's tilt
            // The stand-in is scaled .38 and tilted; the art keeps its own authored scale in world terms.
            art.transform.localScale = Vector3.one * (1f / Mathf.Max(.01f, visual.transform.lossyScale.x)) * found.LocalScale.x;
            foreach (var collider in art.GetComponentsInChildren<Collider>()) collider.enabled = false;
        }
    }
}
