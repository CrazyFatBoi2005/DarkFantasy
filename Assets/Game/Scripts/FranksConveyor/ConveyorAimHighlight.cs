using DarkFantasy.Dialogue;
using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using UnityEngine;
using DarkFantasy.Rendering;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(710), DisallowMultipleComponent]
    public sealed class ConveyorAimHighlight : MonoBehaviour
    {
        [Header("Interaction outline")]
        [SerializeField, Tooltip("Inner is the standard outline. Double adds a dark outer edge.")]
        private InteractionOutlineStyle outlineStyle = InteractionOutlineStyle.Inner;
        [SerializeField, Tooltip("Colour and focus animation. Bone is the standard look.")]
        private InteractionOutlineLook outlineLook = InteractionOutlineLook.Bone;
        private InteractionOutlinePass outline;
        private float focusStarted;
        private ConveyorPlayerInteraction farm;
        private WorkerDialogueInteractor dialogue;
        private ItemHands hands;
        private PlayerEquipmentPanel equipment;
        private ItemInspectionInput inspection;
        private Component target;
        public Component HighlightedTarget => target;

        public int RenderedFrames => outline?.RenderedFrames ?? 0;

        private void Awake()
        {
            farm = GetComponent<ConveyorPlayerInteraction>();
            dialogue = GetComponent<WorkerDialogueInteractor>();
            hands = GetComponent<ItemHands>();
            equipment = GetComponent<PlayerEquipmentPanel>();
            inspection = GetComponent<ItemInspectionInput>();
        }

        public static Component ResolveTarget(bool available, WorkerDialogueNpc worker, ConveyorInteraction interaction)
        {
            if (!available) return null;
            if (worker && worker.isActiveAndEnabled) return worker;
            return interaction && interaction.isActiveAndEnabled ? interaction : null;
        }

        private void LateUpdate()
        {
            var view = dialogue && dialogue.ViewCamera ? dialogue.ViewCamera : farm && farm.ViewCamera ? farm.ViewCamera : hands ? hands.OwnerViewCamera : null;
            var net = GetComponent<Unity.Netcode.NetworkObject>();
            var artifact = GetComponent<ArtifactAimFeedback>();
            bool available = GameplayView.IsGameplayView(view)
                && (!net || !net.IsSpawned || net.IsOwner)
                && DarkFantasy.UI.GameplayCursor.Locked && Time.timeScale > 0
                && !DarkFantasy.UI.GameplayInputGate.Blocks(this) && SkeletonBody.AllowsBodyInput(this)
                && !DarkFantasy.UI.AdaptiveMainMenu.IsOpen && (!artifact || !artifact.CanActivate);
            var next = ResolveTarget(available, dialogue && dialogue.isActiveAndEnabled ? dialogue.AimedNpc : null,
                farm && farm.isActiveAndEnabled ? farm.Focus : null);
            if (available && FarmSheepRound.Active && FarmSheepRound.Active.AimedYardTarget)
                next = FarmSheepRound.Active.AimedYardTarget;
            if (!next && available && equipment) next = equipment.AimedTarget;
            if (!next && available && hands) next = hands.HudPickupTarget;
            if (!next && available && inspection && (!hands || !hands.Held)) next = inspection.HudTarget;
            if (!ReferenceEquals(target, next))
            {
                target = next;
                focusStarted = Time.unscaledTime;
            }

            if (!target)
            {
                outline?.Hide();
                return;
            }

            var root = target switch
            {
                ConveyorInteraction interaction => interaction.OutlineRoot,
                InspectableItem item => item.VisualRoot,
                _ => target.transform
            };
            outline ??= new InteractionOutlinePass();
            outline.Show(view, root, outlineStyle, outlineLook, Time.unscaledTime - focusStarted);
        }

        private void OnDisable()
        {
            target = null;
            outline?.Dispose();
            outline = null;
        }
    }
}
