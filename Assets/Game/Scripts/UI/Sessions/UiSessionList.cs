using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>
    /// View half of the shared Sessions/SessionList prefab: column header, a scrolling column of
    /// SessionRow instances and a message line for loading, empty and failure states. Holds no
    /// networking; <see cref="SessionBrowser"/> feeds it.
    /// </summary>
    public sealed class UiSessionList : MonoBehaviour
    {
        [SerializeField] private Text roomHeader;
        [SerializeField] private Text hostHeader;
        [SerializeField] private Text playersHeader;
        [SerializeField] private Text placeHeader;
        [SerializeField] private ScrollRect scroll;
        [SerializeField] private RectTransform content;
        [SerializeField] private Text message;

        private readonly List<UiSessionRow> rows = new List<UiSessionRow>();

        public IReadOnlyList<UiSessionRow> Rows => rows;

        public void SetHeader(string room, string hostName, string playerCount, string location)
        {
            roomHeader.text = room;
            hostHeader.text = hostName;
            playersHeader.text = playerCount;
            placeHeader.text = location;
        }

        public void SetMessage(string value)
        {
            message.text = value ?? "";
            message.gameObject.SetActive(!string.IsNullOrEmpty(value));
        }

        /// <summary>Reuses existing row instances and creates more from the shared prefab when needed.</summary>
        public UiSessionRow Row(int index)
        {
            while (rows.Count <= index)
            {
                var row = UiPrefabLibrary.Instantiate("Sessions/SessionRow", content).GetComponent<UiSessionRow>();
                row.name = "Room " + rows.Count;
                rows.Add(row);
            }
            var result = rows[index];
            result.gameObject.SetActive(true);
            return result;
        }

        public void HideFrom(int count)
        {
            for (int i = count; i < rows.Count; i++) rows[i].gameObject.SetActive(false);
        }

        /// <summary>Keyboard navigation moves selection, not the viewport: follow the selected row.</summary>
        private void LateUpdate()
        {
            var events = EventSystem.current;
            var selected = events != null ? events.currentSelectedGameObject : null;
            if (selected == null || scroll == null || !selected.transform.IsChildOf(content)) return;
            var row = (RectTransform)selected.transform;
            var viewport = scroll.viewport;
            float overflow = content.rect.height - viewport.rect.height;
            if (overflow <= 0f) return;
            float top = -row.anchoredPosition.y - row.rect.height * (1f - row.pivot.y);
            float bottom = top + row.rect.height;
            float shown = content.anchoredPosition.y;
            if (top < shown) shown = top;
            else if (bottom > shown + viewport.rect.height) shown = bottom - viewport.rect.height;
            else return;
            scroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(shown / overflow);
        }
    }
}
