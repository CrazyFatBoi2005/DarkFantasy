using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// R3: other players see the line being spoken in a Solo dialogue as a label over its speaker. The label is
    /// identified by name (not colour), lives for the reading time, is hidden behind walls and beyond a
    /// configurable distance, and shows only the time that remains for late viewers. Created by the director.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DialogueDirector))]
    public sealed class SoloObserverLabels : MonoBehaviour
    {
        [SerializeField, Min(1f), Tooltip("Labels farther than this from the camera are hidden.")] private float maxDistance = 18f;
        [SerializeField, Min(0f), Tooltip("Height above a player's root where their answer appears.")] private float playerHeadHeight = 2.15f;
        [SerializeField, Tooltip("Geometry that hides a label.")] private LayerMask occluders = ~0;
        [SerializeField, Min(200f)] private float labelWidth = 380f;
        [SerializeField] private int sortingOrder = 150;

        private sealed class Entry
        {
            public int RunId;
            public string SourceId, Name, Text;
            public bool PlayerSpeaker;
            public ulong PlayerId;
            public float EndTime;
            public RectTransform Rect;
            public Text Label;
        }

        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private readonly List<int> expired = new List<int>();
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private DialogueDirector director;
        private Canvas canvas;

        private void Awake() { director = GetComponent<DialogueDirector>(); }
        private void OnEnable()
        {
            if (director == null) director = GetComponent<DialogueDirector>();
            director.SoloLineReceived += OnLine; director.ClientReset += Clear;
        }
        private void OnDisable()
        {
            if (director != null) { director.SoloLineReceived -= OnLine; director.ClientReset -= Clear; }
            Clear();
        }
        private void OnDestroy() { if (canvas != null) Destroy(canvas.gameObject); }

        private void OnLine(SoloLineMsg msg)
        {
            var nm = NetworkManager.Singleton;
            if (msg.Clear) { Remove(msg.RunId); return; }
            // A participant has its own panel; showing its own words over its head would duplicate them.
            if (nm != null && msg.PlayerSpeaker && msg.PlayerClientId == nm.LocalClientId) return;
            if (nm != null && !msg.PlayerSpeaker && msg.PlayerClientId == nm.LocalClientId) return;
            // One speaker per run at a time: a new line replaces the previous one.
            Remove(msg.RunId);
            EnsureCanvas();
            var entry = new Entry
            {
                RunId = msg.RunId, SourceId = msg.SourceId, Name = msg.SpeakerName, Text = msg.Text, PlayerSpeaker = msg.PlayerSpeaker,
                PlayerId = msg.PlayerClientId, EndTime = Time.unscaledTime + Mathf.Max(0f, msg.RemainingSeconds)
            };
            BuildView(entry); entries[msg.RunId] = entry;
        }

        private void BuildView(Entry entry)
        {
            var rect = DialogueUi.Rect("Label " + entry.RunId, canvas.transform);
            rect.anchorMin = rect.anchorMax = Vector2.zero; rect.pivot = new Vector2(.5f, 0f);
            rect.sizeDelta = new Vector2(labelWidth, 40f);
            DialogueUi.Box(rect, new Color(.05f, .05f, .06f, .82f));
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 8, 8); layout.childControlWidth = true; layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            rect.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var text = DialogueUi.Label(DialogueUi.Rect("Text", rect), 22, DialogueUi.Ink);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.text = "<b><color=#ecb860>" + entry.Name + "</color></b>\n" + entry.Text;
            entry.Rect = rect; entry.Label = text;
        }

        private void Update()
        {
            if (entries.Count == 0) return;
            var cam = Camera.main != null ? Camera.main : Camera.current;
            expired.Clear();
            foreach (var pair in entries)
            {
                var e = pair.Value;
                if (Time.unscaledTime >= e.EndTime) { expired.Add(pair.Key); continue; }
                e.Rect.gameObject.SetActive(cam != null && TryPlace(e, cam));
            }
            foreach (var id in expired) Remove(id);
        }

        private bool TryPlace(Entry e, Camera cam)
        {
            Vector3 anchor; Transform speakerRoot;
            if (e.PlayerSpeaker)
            {
                var nm = NetworkManager.Singleton;
                var body = nm != null ? nm.SpawnManager.GetPlayerNetworkObject(e.PlayerId) : null;
                if (body == null) return false;
                speakerRoot = body.transform; anchor = speakerRoot.position + Vector3.up * playerHeadHeight;
            }
            else
            {
                var source = DialogueSource.Find(e.SourceId);
                if (source == null) return false;
                speakerRoot = source.SpeakerRoot; anchor = source.SpeakerPosition;
            }
            Vector3 origin = cam.transform.position, delta = anchor - origin;
            float distance = delta.magnitude;
            if (distance > maxDistance || distance < .01f) return false;
            var screen = cam.WorldToScreenPoint(anchor);
            if (screen.z <= 0f) return false;
            if (Blocked(origin, delta / distance, distance, speakerRoot, cam.transform)) return false;
            e.Rect.position = new Vector3(screen.x, screen.y, 0f);
            return true;
        }

        // The speaker's own colliders and the viewer's own body must not hide the label.
        private bool Blocked(Vector3 origin, Vector3 direction, float distance, Transform speaker, Transform viewer)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, hits, distance, occluders, QueryTriggerInteraction.Ignore);
            var viewerRoot = viewer.root;
            for (int i = 0; i < count; i++)
            {
                var t = hits[i].collider.transform;
                if (t.IsChildOf(speaker) || t.IsChildOf(viewerRoot)) continue;
                return true;
            }
            return false;
        }

        private void Remove(int runId)
        {
            if (!entries.TryGetValue(runId, out var e)) return;
            if (e.Rect != null) Destroy(e.Rect.gameObject);
            entries.Remove(runId);
        }

        private void Clear()
        {
            foreach (var e in entries.Values) if (e.Rect != null) Destroy(e.Rect.gameObject);
            entries.Clear();
        }

        private void EnsureCanvas() { if (canvas == null) canvas = DialogueUi.MakeCanvas(null, "Solo observer labels", sortingOrder); }
    }
}
