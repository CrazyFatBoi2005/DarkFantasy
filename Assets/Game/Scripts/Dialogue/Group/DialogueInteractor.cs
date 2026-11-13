using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Items;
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
    [DefaultExecutionOrder(-200), DisallowMultipleComponent, RequireComponent(typeof(DialogueDirector))] // before ItemHands (175): the key press is ours first
    public sealed class DialogueInteractor : MonoBehaviour
    {
        [SerializeField] private Key interactKey = Key.F;
        [SerializeField] private int sortingOrder = 140;
        private DialogueDirector director;
        private DialoguePresenter presenter;
        private Canvas canvas;
        private Text prompt;
        private RectTransform box;
        // The same key may also take, place or throw an item (ItemHands). While talking is possible the press belongs to the
        // dialogue: a short local lease holds the hands until the key is released, so nothing is dropped or picked up by it.
        private IDisposable pressGuard;
        private double guardStart; private int guardReleasedFrame = -1;

        private void Awake() { director = GetComponent<DialogueDirector>(); presenter = GetComponent<DialoguePresenter>(); }
        private void OnDestroy() { pressGuard?.Dispose(); pressGuard = null; if (canvas != null) Destroy(canvas.gameObject); }

        private void Update()
        {
            var nm = director != null ? director.NetworkManager : null;
            var keyboard = Keyboard.current;
            UpdateGuard(keyboard);
            DialogueSource target = null; string prompt = null; NetworkObject body = null; ItemHands hands = null;
            if (nm != null && nm.IsClient && director.IsSpawned && nm.LocalClient != null && nm.LocalClient.PlayerObject != null
                && (presenter == null || !presenter.IsBusy) && !DarkFantasy.UI.AdaptiveMainMenu.IsOpen)
            {
                body = nm.LocalClient.PlayerObject;
                if (!PlayerActionLocks.Blocks(body)) target = Nearest(body.transform.position);
                hands = body.GetComponentInChildren<ItemHands>();
            }
            if (target != null)
            {
                // With an item in hand the same key would put or throw it, so it must not be offered for talking.
                if (hands != null && hands.Held != null)
                { prompt = "Руки заняты: положите предмет (" + hands.InteractionKey + "), чтобы говорить"; target = null; }
                else prompt = target.Prompt;
            }
            SetPrompt(prompt);
            if (target != null && keyboard != null && keyboard[interactKey].wasPressedThisFrame)
            {
                BeginGuard(body);
                director.RequestStart(target.SourceId);
            }
        }

        private void BeginGuard(NetworkObject body)
        {
            if (pressGuard != null || body == null) return;
            var locks = body.GetComponent<PlayerActionLocks>();
            if (locks == null) locks = body.gameObject.AddComponent<PlayerActionLocks>();
            pressGuard = locks.Acquire(); guardStart = Time.unscaledTimeAsDouble; guardReleasedFrame = -1;
        }

        private void UpdateGuard(Keyboard keyboard)
        {
            if (pressGuard == null) return;
            bool pressed = keyboard != null && keyboard[interactKey].isPressed;
            if (!pressed && guardReleasedFrame < 0) guardReleasedFrame = Time.frameCount;
            // Keep it through the frame after the release (ItemHands resolves a release one frame later), and until the answer came.
            if (guardReleasedFrame >= 0 && Time.frameCount > guardReleasedFrame
                && ((presenter != null && presenter.IsBusy) || Time.unscaledTimeAsDouble - guardStart > .6))
            { pressGuard.Dispose(); pressGuard = null; }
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
