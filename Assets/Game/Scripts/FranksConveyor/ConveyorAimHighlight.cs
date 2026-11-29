using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.Equipment;
using DarkFantasy.Inspection;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(710), DisallowMultipleComponent]
    public sealed class ConveyorAimHighlight : MonoBehaviour
    {
        [SerializeField] private Material outlineMaterial;
        [SerializeField] private Color outlineColor = new Color32(241, 230, 204, 255);
        [SerializeField, Range(.5f, 2f)] private float outlinePixels = 1f;
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly Dictionary<SkinnedMeshRenderer, Mesh> baked = new Dictionary<SkinnedMeshRenderer, Mesh>();
        private MaterialPropertyBlock properties;
        private ConveyorPlayerInteraction farm;
        private WorkerDialogueInteractor dialogue;
        private ItemHands hands;
        private PlayerEquipmentPanel equipment;
        private ItemInspectionInput inspection;
        private Component target;
        public Component HighlightedTarget => target;
#if UNITY_EDITOR
        // Lets the Game View comparison hold one target under the same camera for each pass.
        public Component EditorPreviewTarget { get; set; }
#endif

        public void Configure(Material material) => outlineMaterial = material;

        private void Awake()
        {
            properties = new MaterialPropertyBlock();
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
            bool available = outlineMaterial && DarkFantasy.Rendering.GameplayView.IsGameplayView(view)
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
#if UNITY_EDITOR
            if (EditorPreviewTarget && DarkFantasy.Rendering.GameplayView.IsGameplayView(view))
                next = EditorPreviewTarget;
#endif
            SetTarget(next);
            if (!target || properties == null) return;
            properties.SetColor("_Color", outlineColor);
            properties.SetFloat("_Width", outlinePixels);
            foreach (var renderer in renderers)
            {
                if (!renderer || !renderer.enabled || renderer.forceRenderingOff || !renderer.gameObject.activeInHierarchy
                    || (view.cullingMask & (1 << renderer.gameObject.layer)) == 0) continue;
                Mesh mesh = null;
                var matrix = renderer.localToWorldMatrix;
                if (renderer is SkinnedMeshRenderer skin)
                {
                    if (!baked.TryGetValue(skin, out mesh))
                    {
                        mesh = new Mesh { name = "Interaction outline skin", hideFlags = HideFlags.HideAndDontSave };
                        baked.Add(skin, mesh);
                    }
                    skin.BakeMesh(mesh, false);
                    // Unity's baked vertices already contain the skin's scale. Applying it again
                    // draws a giant detached outline for rigs imported at centimetre scale.
                    matrix = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                }
                else if (renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter))
                    mesh = filter.sharedMesh;
                if (!mesh) continue;
                for (int i = 0; i < mesh.subMeshCount; i++)
                    Graphics.DrawMesh(mesh, matrix, outlineMaterial, renderer.gameObject.layer, view,
                        i, properties, ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            }
        }

        private void SetTarget(Component next)
        {
            // Destroyed Unity objects compare equal to null, but their cached meshes still need disposal.
            if (ReferenceEquals(target, next)) return;
            ClearTarget();
            target = next;
            if (!target) return;
            var root = target switch
            {
                ConveyorInteraction interaction => interaction.OutlineRoot,
                InspectableItem item => item.VisualRoot,
                _ => target.transform
            };
            root.GetComponentsInChildren(false, renderers);
        }

        private void ClearTarget()
        {
            target = null;
            renderers.Clear();
            foreach (var mesh in baked.Values)
            {
                if (!mesh) continue;
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
            baked.Clear();
        }

        private void OnDisable() => ClearTarget();
    }
}
