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
            if (identity != null && !identity.IsKnown) return "Неизвестный предмет";
            return held.DisplayName;
        }
        private void OnGUI()
        {
            Camera view = hands != null ? hands.OwnerViewCamera : null;
            if (DarkFantasy.UI.GameplayInputGate.Blocks(this) || !showLabel || DarkFantasy.UI.AdaptiveMainMenu.IsOpen || !DarkFantasy.UI.GameplayCursor.Locked
                || hands == null || hands.HudPresentationOwner != null || !hands.isActiveAndEnabled || hands.Held == null
                || view == null || !view.isActiveAndEnabled || !view.transform.IsChildOf(transform)
                || Event.current.type != EventType.Repaint) return;
            if (labelStyle == null)
                labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleLeft,
                    normal = { textColor = new Color(.95f, .94f, .88f) }, padding = new RectOffset(12, 12, 8, 8) };
            Rect safe = Screen.safeArea;
            float width = Mathf.Min(360f, Mathf.Max(180f, safe.width - 24f));
            Rect box = new Rect(safe.xMax - width - 12f, Screen.height - safe.yMin - 86f, width, 62f);
            GUI.Box(box, GUIContent.none);
            string interact = hands.InteractionKey.ToString();
            var release = hands.ThrowKey == UnityEngine.InputSystem.Key.None ? interact : hands.ThrowKey.ToString();
            string action = hands.Held.IsBulkyThrowable ? release + " — отпустить · удерживать " + release + " — бросить"
                : hands.Held.UsesHeavyPlacement ? interact + " — поставить"
                : hands.ThrowKey != UnityEngine.InputSystem.Key.None
                    ? interact + " — положить · " + hands.ThrowKey + " — бросить"
                    : interact + " — положить · удерживать " + interact + " — бросить";
            GUI.Label(box, "В руке: " + CaptionFor(hands.Held) + "\n" + action, labelStyle);
        }
    }
}
