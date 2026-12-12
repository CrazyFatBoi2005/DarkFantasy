using System;
using DarkFantasy.Net;
using UnityEngine;

namespace DarkFantasy.UI
{
    /// <summary>
    /// Controller for one instance of the shared room list. Shared by the main menu and the farm:
    /// it asks <see cref="SessionLauncher"/> for the rooms of its entry point, refreshes them while
    /// visible and reports the row a player picks. Appearance comes entirely from the prefab.
    /// </summary>
    public sealed class SessionBrowser : MonoBehaviour
    {
        public const float AutoRefreshSeconds = 10f;

        private UiSessionList view;
        private SessionEntryPoint entry;
        private Func<bool> russian;
        private Action<SessionEntry> pick;
        private int drawnRevision = -1;
        private bool drawnRussian;
        private bool interactable = true;
        private float nextRefresh;

        public UiSessionList View => view;

        public static SessionBrowser Create(Transform parent, string name, Vector2 size, Vector2 position,
            SessionEntryPoint entry, Func<bool> russian, Action<SessionEntry> pick)
        {
            var view = UiLayout.At<UiSessionList>("Sessions/SessionList", parent, name, size, position);
            var browser = view.gameObject.AddComponent<SessionBrowser>();
            browser.view = view;
            browser.entry = entry;
            browser.russian = russian ?? (() => false);
            browser.pick = pick;
            SessionLauncher.UseEntry(entry);
            browser.Redraw();
            return browser;
        }

        /// <summary>False while a connection is starting, so a second room cannot be picked.</summary>
        public bool Interactable
        {
            get => interactable;
            set
            {
                if (interactable == value) return;
                interactable = value;
                Redraw();
            }
        }

        public void Refresh()
        {
            nextRefresh = Time.unscaledTime + AutoRefreshSeconds;
            SessionLauncher.Refresh(entry);
        }

        private void OnEnable() => nextRefresh = 0f;

        private void Update()
        {
            if (view == null) return;
            if (Time.unscaledTime >= nextRefresh && !SessionLauncher.Busy) Refresh();
            bool ru = russian();
            if (drawnRevision != SessionLauncher.BrowseRevision || drawnRussian != ru) Redraw();
        }

        private void Redraw()
        {
            if (view == null) return;
            bool ru = russian();
            drawnRussian = ru;
            drawnRevision = SessionLauncher.BrowseRevision;
            view.SetHeader(ru ? "КОМНАТА" : "ROOM", ru ? "ХОСТ" : "HOST", ru ? "ИГРОКИ" : "PLAYERS", ru ? "МЕСТО" : "PLACE");

            var rooms = SessionLauncher.Rooms;
            for (int i = 0; i < rooms.Count; i++)
            {
                var entry = rooms[i];
                var row = view.Row(i);
                row.Bind(entry, ru);
                row.Button.interactable = interactable && entry.Joinable;
                row.Button.onClick.RemoveAllListeners();
                row.Button.onClick.AddListener(() =>
                {
                    if (!interactable || !entry.Joinable) return;
                    UiAudio.Play(UiCue.Confirm, .24f);
                    pick?.Invoke(entry);
                });
            }
            view.HideFrom(rooms.Count);
            view.SetMessage(Message(SessionLauncher.Browse, rooms.Count, ru));
        }

        public static string Message(SessionLauncher.BrowseState state, int count, bool russian)
        {
            if (count > 0) return "";
            switch (state)
            {
                case SessionLauncher.BrowseState.Failed:
                    return russian ? "Список комнат недоступен. Проверьте сеть и обновите." : "Room list unavailable. Check the network and refresh.";
                case SessionLauncher.BrowseState.Ready:
                    return russian ? "Открытых комнат нет. Создайте свою или войдите по коду." : "No open rooms. Host one or join with a code.";
                default:
                    return russian ? "Поиск комнат..." : "Looking for rooms...";
            }
        }
    }
}
