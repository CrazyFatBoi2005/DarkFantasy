using UnityEngine;

namespace DarkFantasy.Knowledge
{
    /// <summary>
    /// Marks a scene object as an instance of an item class and flips the rendering layer bit the
    /// unknown-mask pass filters on. Toggling a bit is the only thing knowledge does to rendering:
    /// no material swaps, no shader keywords, so batching is untouched and the state costs a uint.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemIdentity : MonoBehaviour, IKnowledgeSubscriber
    {
        [SerializeField] private ItemDefinition definition;

        [Tooltip("Renderers to mark. Empty means every renderer under this object.")]
        [SerializeField] private Renderer[] renderers;

        public string ItemId => definition != null ? definition.Id : string.Empty;

        public bool IsKnown { get; private set; }

        private void Awake()
        {
            if (renderers == null || renderers.Length == 0)
            {
                renderers = GetComponentsInChildren<Renderer>(true);
            }
        }

        private void OnEnable()
        {
            // Register pulls the current state straight away, so an object spawned mid-session
            // arrives already correct instead of flickering on the next knowledge change.
            KnowledgeRegistry.Instance.Register(this);
        }

        private void OnDisable()
        {
            KnowledgeRegistry.Instance.Unregister(this);
        }

        public void SetKnown(bool known)
        {
            IsKnown = known;
            if (renderers == null)
            {
                return;
            }

            foreach (Renderer target in renderers)
            {
                if (target == null)
                {
                    continue;
                }

                target.renderingLayerMask = known
                    ? target.renderingLayerMask & ~UnknownMaskLayer.Bit
                    : target.renderingLayerMask | UnknownMaskLayer.Bit;
            }
        }
    }

    /// <summary>Single source of truth for the bit shared by the component and the render pass.</summary>
    public static class UnknownMaskLayer
    {
        public const uint Bit = 1u << 3;
    }
}
