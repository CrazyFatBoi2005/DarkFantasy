using DarkFantasy.EventFocus;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// Local "press F to talk" for the nearest <see cref="DialogueSource"/>. It only sends a request; the server
    /// decides whether the dialogue may start. Created by the director.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DialogueDirector))]
    public sealed class DialogueInteractor : MonoBehaviour
    {
        [SerializeField] private Key interactKey = Key.F;
        [SerializeField] private int sortingOrder = 140;
        private DialogueDirector director;
        private DialoguePresenter presenter;
        private Canvas canvas;
        private Text prompt;
        private RectTransform box;

        private void Awake() { director = GetComponent<DialogueDirector>(); presenter = GetComponent<DialoguePresenter>(); }
        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

        private void Update()
        {
            var nm = director != null ? director.NetworkManager : null;
            DialogueSource target = null;
            if (nm != null && nm.IsClient && director.IsSpawned && nm.LocalClient != null && nm.LocalClient.PlayerObject != null
                && (presenter == null || !presenter.IsBusy) && !DarkFantasy.UI.AdaptiveMainMenu.IsOpen)
            {
                var body = nm.LocalClient.PlayerObject;
                if (!PlayerActionLocks.Blocks(body)) target = Nearest(body.transform.position);
            }
            SetPrompt(target != null ? target.Prompt : null);
            var keyboard = Keyboard.current;
            if (target != null && keyboard != null && keyboard[interactKey].wasPressedThisFrame) director.RequestStart(target.SourceId);
        }

        private static DialogueSource Nearest(Vector3 position)
        {
            DialogueSource best = null; float bestDistance = float.MaxValue;
            foreach (var source in DialogueSource.All)
            {
                if (source == null || !source.isActiveAndEnabled) continue;
                float d = Vector3.Distance(position, source.CenterPosition);
                if (d <= source.InteractRadius && d < bestDistance) { best = source; bestDistance = d; }
            }
            return best;
        }

        private void SetPrompt(string text)
        {
            if (string.IsNullOrEmpty(text)) { if (box != null) box.gameObject.SetActive(false); return; }
            if (canvas == null)
            {
                canvas = DialogueUi.MakeCanvas(null, "Dialogue prompt", sortingOrder);
                box = DialogueUi.Rect("Prompt box", canvas.transform);
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, 0f);
                box.sizeDelta = new Vector2(420f, 52f); box.anchoredPosition = new Vector2(0f, 120f);
                DialogueUi.Paper(box, DialogueLook.Controls);
                prompt = DialogueUi.Label(DialogueUi.At("Text", box, 12, 7, 396, 38), 26, DialogueLook.ControlsText, TextAnchor.MiddleCenter, false);
            }
            prompt.text = text; box.gameObject.SetActive(true);
        }
    }
}
