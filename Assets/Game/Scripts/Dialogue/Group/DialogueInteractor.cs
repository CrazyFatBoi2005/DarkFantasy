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

        private void Awake() { director = GetComponent<DialogueDirector>(); presenter = GetComponent<DialoguePresenter>(); }
        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

        private void Update()
        {
            var nm = NetworkManager.Singleton;
            DialogueSource target = null;
            if (nm != null && nm.IsClient && director != null && director.IsSpawned && nm.LocalClient != null && nm.LocalClient.PlayerObject != null
                && (presenter == null || !presenter.IsBusy))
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
            if (string.IsNullOrEmpty(text)) { if (prompt != null) prompt.transform.parent.gameObject.SetActive(false); return; }
            if (canvas == null)
            {
                canvas = DialogueUi.MakeCanvas(null, "Dialogue prompt", sortingOrder);
                var box = DialogueUi.Rect("Prompt box", canvas.transform);
                box.anchorMin = box.anchorMax = box.pivot = new Vector2(.5f, 0f);
                box.sizeDelta = new Vector2(360f, 48f); box.anchoredPosition = new Vector2(0f, 120f);
                DialogueUi.Box(box, DialogueUi.Backdrop);
                prompt = DialogueUi.Label(DialogueUi.At("Text", box, 10, 6, 340, 36), 24, DialogueUi.Ink, TextAnchor.MiddleCenter, false);
            }
            prompt.text = text; prompt.transform.parent.gameObject.SetActive(true);
        }
    }
}
