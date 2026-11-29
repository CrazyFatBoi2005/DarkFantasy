using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DarkFantasy.UI
{
    [DefaultExecutionOrder(-10000)]
    public sealed class WindowRouter : MonoBehaviour
    {
        private static WindowRouter instance;
        private readonly UiWindowStack stack = new UiWindowStack();
        private readonly Dictionary<IUiWindow, Component> owners = new Dictionary<IUiWindow, Component>();
        private readonly Dictionary<IUiWindow, GameObject> selection = new Dictionary<IUiWindow, GameObject>();
        private readonly List<IUiWindow> expired = new List<IUiWindow>();
        private IDisposable inputLease;
        private CursorLockMode previousLock;
        private bool previousVisible;
        private Transform cursorPlayer;
        private GameObject previousSelection;
        private static int backFrame = -1;

        public static bool HasOpenWindows => instance != null && instance.stack.Count != 0;
        public static bool BackConsumedThisFrame => backFrame == Time.frameCount;
        public static bool IsTop(IUiWindow window) => instance != null && ReferenceEquals(instance.stack.Top, window);

        public static bool Open(IUiWindow window, Component owner)
        {
            if (window == null || owner == null || !owner.gameObject.activeInHierarchy) return false;
            if (instance == null)
            {
                instance = new GameObject("UI Window Router").AddComponent<WindowRouter>();
                if (Application.isPlaying) DontDestroyOnLoad(instance.gameObject);
            }
            instance.Register(window, owner);
            return true;
        }

        public static void Close(IUiWindow window)
        {
            if (instance == null || !instance.stack.Contains(window)) return;
            instance.Remove(window);
            UiAudio.Play(UiCue.Close, .38f);
        }

        public static bool RouteBack()
        {
            if (!HasOpenWindows || BackConsumedThisFrame) return false;
            backFrame = Time.frameCount;
            GameplayInputGate.SuppressCurrentFrame();
            instance.stack.Top.HandleBack();
            return true;
        }

        private void Register(IUiWindow window, Component owner)
        {
            if (stack.Contains(window)) return;
            if (stack.Count == 0)
            {
                previousLock = Cursor.lockState;
                previousVisible = Cursor.visible;
                previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
                cursorPlayer = NetPlayer.Local != null ? NetPlayer.Local.transform : owner.transform;
                inputLease = GameplayInputGate.Acquire();
            }
            RememberSelection();
            owners[window] = owner;
            stack.Push(window);
            UiAudio.Play(UiCue.Open, .45f);
            RestoreSelection();
            ShowCursor();
        }

        private void Remove(IUiWindow window)
        {
            if (!stack.Contains(window)) return;
            RememberSelection();
            owners.Remove(window);
            stack.Remove(window);
            selection.Remove(window);
            if (stack.Count == 0) ReleaseInput(true);
            else RestoreSelection();
            GameplayInputGate.SuppressCurrentFrame();
        }

        private void RememberSelection()
        {
            if (stack.Top != null && EventSystem.current != null)
                selection[stack.Top] = EventSystem.current.currentSelectedGameObject;
        }

        private void RestoreSelection()
        {
            if (stack.Top != null && EventSystem.current != null && selection.TryGetValue(stack.Top, out var selected)
                && selected != null && selected.activeInHierarchy)
                EventSystem.current.SetSelectedGameObject(selected);
        }

        private static void ShowCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void ReleaseInput(bool restoreCursor)
        {
            inputLease?.Dispose();
            inputLease = null;
            // Cursor belongs to windows; independent gameplay leases remain active after restoration.
            if (restoreCursor)
            {
                var network = cursorPlayer != null ? cursorPlayer.GetComponent<NetPlayer>() : null;
                var body = cursorPlayer != null ? cursorPlayer.GetComponentInChildren<PlayerRagdoll>() : null;
                bool unavailable = (network != null && (!network.IsSpawned || !network.IsOwner || network.Caught || network.Escaped))
                    || (body != null && (body.Dead || body.KnockedDown || body.Rising));
                Cursor.lockState = unavailable ? CursorLockMode.None : previousLock;
                Cursor.visible = unavailable || previousVisible;
            }
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(previousSelection != null && previousSelection.activeInHierarchy
                    ? previousSelection : null);
            previousSelection = null;
            cursorPlayer = null;
        }

        private void Update()
        {
            expired.Clear();
            foreach (var entry in owners)
                if (entry.Value == null || !entry.Value.gameObject.activeInHierarchy ||
                    (entry.Value is Behaviour behaviour && !behaviour.isActiveAndEnabled)) expired.Add(entry.Key);
            foreach (var window in expired)
            {
                Remove(window);
                if (window is UnityEngine.Object owner && owner != null) window.CloseWindow();
            }
            if (Keyboard.current != null && Keyboard.current[Bindings.KeyFor(Bindings.Action.Back, Key.Escape)].wasPressedThisFrame) RouteBack();
        }

        private void LateUpdate()
        {
            if (stack.Count != 0) ShowCursor();
        }

        private void OnEnable() => SceneManager.activeSceneChanged += SceneChanged;
        private void SceneChanged(Scene previous, Scene next) => CloseAll(false);
        private void CloseAll(bool restoreCursor)
        {
            var windows = stack.Clear();
            owners.Clear();
            selection.Clear();
            ReleaseInput(restoreCursor);
            GameplayInputGate.SuppressCurrentFrame();
            for (int i = windows.Length - 1; i >= 0; i--)
                if (windows[i] is UnityEngine.Object owner && owner != null) windows[i].CloseWindow();
        }
        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= SceneChanged;
            CloseAll(true);
        }
        private void OnDestroy() { if (instance == this) instance = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; backFrame = -1; }
    }
}
