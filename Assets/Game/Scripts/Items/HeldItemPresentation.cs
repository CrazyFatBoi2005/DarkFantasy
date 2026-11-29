using UnityEngine;

namespace DarkFantasy.Items
{
    /// <summary>Item caption only. The real body and item render identically for every camera.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(ItemHands))]
    public sealed class HeldItemPresentation : MonoBehaviour
    {
        [SerializeField] private bool showLabel = true;
        private ItemHands hands;
        private GUIStyle labelStyle;
        private void Awake() { hands = GetComponent<ItemHands>(); }

        public static string CaptionFor(HeldItem held)
        {
            if (held == null) return string.Empty;
            var identity = held.GetComponent<Knowledge.ItemIdentity>();
            if (identity != null && !identity.IsKnown) return "Unknown item";
            return held.DisplayName;
        }
        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("HeldItemPresentation",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            Camera view = hands != null ? hands.OwnerViewCamera : null;
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this) || !showLabel || DarkFantasy.UI.AdaptiveMainMenu.IsOpen || !DarkFantasy.UI.GameplayCursor.Locked
                || hands == null || hands.HudPresentationOwner != null || !hands.isActiveAndEnabled || hands.Held == null
                || view == null || !view.isActiveAndEnabled || !view.transform.IsChildOf(transform)
                || false) return;
            if (labelStyle == null)
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft,
                    normal = { textColor = new Color(.95f, .94f, .88f) }, padding = new RectOffset(12, 12, 8, 8) };
            Rect rawSafe=Screen.safeArea;Rect safe=new Rect(rawSafe.position/uiScale,rawSafe.size/uiScale);
            float width = Mathf.Min(360f, Mathf.Max(180f, safe.width - 24f));
            Rect box = new Rect(safe.xMax - width - 12f, uiHeight - safe.yMin - 86f, width, 62f);
            prefabUi.Label("line-1",box,string.Empty,"Body14",true);
            string interact = hands.InteractionKey.ToString();
            var release = hands.ThrowKey == UnityEngine.InputSystem.Key.None ? interact : hands.ThrowKey.ToString();
            string action = hands.Held.IsBulkyThrowable ? release + " — release · hold " + release + " — throw"
                : hands.Held.UsesHeavyPlacement ? interact + " — put down"
                : hands.ThrowKey != UnityEngine.InputSystem.Key.None
                    ? interact + " — put down · " + hands.ThrowKey + " — throw"
                    : interact + " — put down · hold " + interact + " — throw";
            prefabUi.Label("line-2",box,"In hand: " + CaptionFor(hands.Held) + "\n" + action,"Body14",false);

            }
            finally{prefabUi.End();}
        }
        private void OnDisable(){prefabUi?.Hide();}

        private void OnDestroy(){prefabUi?.Dispose();}

    }
}
