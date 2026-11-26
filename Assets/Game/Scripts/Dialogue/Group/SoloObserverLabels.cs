using System.Collections.Generic;
using DarkFantasy.Rendering;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.Dialogue
{
    /// <summary>
    /// World-anchored speech labels in the common dialogue look. Two users:
    /// R3 — other players see the line being spoken in a Solo dialogue over its speaker (name on the label, so the
    /// speaker is never told by colour alone; hidden behind walls and beyond a distance; late viewers get only the
    /// remaining time); and the winning line of a Group dialogue, which every participant sees over the player who
    /// speaks it, with a docked fallback at the bottom of the screen when that player is out of view. Created by the director.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(DialogueDirector))]
    public sealed class SoloObserverLabels : MonoBehaviour
    {
        [SerializeField, Min(1f), Tooltip("Labels farther than this from the camera are hidden.")] private float maxDistance = 18f;
        [SerializeField, Min(0f), Tooltip("Height above a player's root where their answer appears.")] private float playerHeadHeight = 2.15f;
        [SerializeField, Tooltip("Geometry that hides a label.")] private LayerMask occluders = ~0;
        [SerializeField, Min(200f)] private float labelWidth = 420f;
        [SerializeField] private int sortingOrder = 150;
        [SerializeField, Min(0f), Tooltip("Distance in canvas pixels from the bottom edge of the screen of a docked label.")] private float dockHeight = 200f;

        private sealed class Entry
        {
            public int Key;
            public string SourceId, Name, Text;
            public bool PlayerSpeaker, Dock;
            public ulong PlayerId;
            public double EndTime;
            public RectTransform Rect;
            public Text Body;
            public int VisibleLength = int.MaxValue;
        }

        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private readonly List<int> expired = new List<int>();
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private DialogueDirector director;
        private Canvas canvas;

        /// <summary>Number of labels currently alive (visible or hidden by distance/occlusion). Test and diagnostics only.</summary>
        public int ActiveCount => entries.Count;
        /// <summary>Text of the label with this key, or null. Keys: Solo run id, or the negated Group session id.</summary>
        public string TextOf(int key) => entries.TryGetValue(key, out var e) ? e.Text : null;
        public string NameOf(int key) => entries.TryGetValue(key, out var e) ? e.Name : null;
        public bool IsShown(int key) => entries.TryGetValue(key, out var e) && e.Rect != null && e.Rect.gameObject.activeSelf;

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

        private ulong LocalId
        {
            get { var nm = director != null ? director.NetworkManager : null; return nm != null ? nm.LocalClientId : ulong.MaxValue; }
        }

        private void OnLine(SoloLineMsg msg)
        {
            if (msg.Clear) { Remove(msg.RunId); return; }
            // A participant has its own panel; showing its own words over its head would duplicate them.
            if (msg.PlayerClientId == LocalId) return;
            Add(new Entry
            {
                Key = msg.RunId, SourceId = msg.SourceId, Name = msg.SpeakerName, Text = msg.Text, PlayerSpeaker = msg.PlayerSpeaker,
                PlayerId = msg.PlayerClientId, EndTime = Time.unscaledTimeAsDouble + Mathf.Max(0f, msg.RemainingSeconds)
            });
        }

        /// <summary>
        /// The winning line of a Group dialogue over the player that speaks it. <paramref name="speakerId"/> may be a
        /// simulated voter without a body; then the label is docked at the bottom of the screen with the name.
        /// </summary>
        internal void ShowGroupLine(int sessionId, ulong speakerId, string name, string text, float remainingSeconds, int visibleLength = int.MaxValue)
        {
            Add(new Entry
            {
                Key = -sessionId, Name = name, Text = text, PlayerSpeaker = true, PlayerId = speakerId, Dock = true,
                VisibleLength = visibleLength,
                EndTime = Time.unscaledTimeAsDouble + Mathf.Max(.5f, remainingSeconds)
            });
        }

        internal void SetGroupVisibleLength(int sessionId, int length)
        {
            if (!entries.TryGetValue(-sessionId, out var entry) || entry.VisibleLength == length) return;
            entry.VisibleLength = length;
            DialogueVoicePlayer.SetVisibleText(entry.Body, entry.Text, length);
        }

        internal void HideGroupLine(int sessionId) => Remove(-sessionId);

        private void Add(Entry entry)
        {
            Remove(entry.Key); // one line per run at a time: a new line replaces the previous one
            EnsureCanvas();
            BuildView(entry);
            entries[entry.Key] = entry;
        }

        private void BuildView(Entry entry)
        {
            var rect=DarkFantasy.UI.UiPrefabLibrary.Instantiate("Dialogue/ObserverCaption",canvas.transform);
            rect.name="Label "+entry.Key;
            rect.anchorMin=rect.anchorMax=Vector2.zero;rect.pivot=new Vector2(.5f,0);
            rect.sizeDelta=new Vector2(labelWidth,40);
            var name=DarkFantasy.UI.UiPrefabLibrary.Require<Text>(rect,"Content/Speaker");
            name.text=(entry.Name??string.Empty).ToUpperInvariant();
            var text=DarkFantasy.UI.UiPrefabLibrary.Require<Text>(rect,"Content/Text");
            entry.Body = text;
            DialogueVoicePlayer.SetVisibleText(text, entry.Text, entry.VisibleLength);
            text.verticalOverflow = VerticalWrapMode.Overflow;
            entry.Rect = rect;
            // Measure while active (layout does not run on inactive objects), then stay hidden until the first placement.
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            rect.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (entries.Count == 0) return;
            var cam = FindCamera();
            double now = Time.unscaledTimeAsDouble;
            expired.Clear();
            foreach (var pair in entries)
            {
                var e = pair.Value;
                if (now >= e.EndTime) { expired.Add(pair.Key); continue; }
                bool placed = cam != null && TryPlace(e, cam);
                if (!placed && e.Dock) { PlaceDocked(e); placed = true; }
                e.Rect.gameObject.SetActive(placed);
            }
            foreach (var id in expired) Remove(id);
        }

        /// <summary>The gameplay view camera: the main camera when it is one, otherwise the first active gameplay camera.</summary>
        private static Camera FindCamera()
        {
            var main = Camera.main;
            if (main != null && GameplayView.IsGameplayView(main)) return main;
            foreach (var cam in Camera.allCameras) if (GameplayView.IsGameplayView(cam)) return cam;
            return main;
        }

        private bool TryPlace(Entry e, Camera cam)
        {
            Vector3 anchor; Transform speakerRoot;
            if (e.PlayerSpeaker)
            {
                var nm = director != null ? director.NetworkManager : null;
                // GetPlayerNetworkObject only permits remote-player lookup on the server.
                // Observers also run on clients, where the replicated player objects are already available.
                NetworkObject body = null;
                if (nm != null && nm.SpawnManager != null)
                    foreach (var candidate in nm.SpawnManager.SpawnedObjectsList)
                        if (candidate != null && candidate.IsPlayerObject && candidate.OwnerClientId == e.PlayerId)
                        { body = candidate; break; }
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
            var viewport = cam.WorldToViewportPoint(anchor);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) return false;
            if (Blocked(origin, delta / distance, distance, speakerRoot, cam.transform)) return false;
            Place(e, ScreenFromViewport(cam, viewport));
            return true;
        }

        /// <summary>Viewport point of a camera to a screen pixel, honouring the readable renderer's letterboxed image.</summary>
        private static Vector2 ScreenFromViewport(Camera cam, Vector3 viewport)
        {
            var display = cam.targetTexture ? new Rect(0, 0, Screen.width, Screen.height) : cam.pixelRect;
            if (cam.TryGetComponent<ReadablePixelCanvas>(out var pixel) && pixel.TryGetDisplayRect(out var presented)) display = presented;
            return display.min + new Vector2(viewport.x * display.width, viewport.y * display.height);
        }

        private void PlaceDocked(Entry e) => Place(e, new Vector2(Screen.width * .5f, dockHeight * canvas.scaleFactor));

        // Keeps the whole label on the screen, whatever the anchor point.
        private void Place(Entry e, Vector2 screen)
        {
            float scale = Mathf.Max(.01f, canvas.scaleFactor);
            Vector2 size = e.Rect.rect.size * scale;
            float x = Mathf.Clamp(screen.x, size.x * .5f + 8f, Mathf.Max(size.x * .5f + 8f, Screen.width - size.x * .5f - 8f));
            float y = Mathf.Clamp(screen.y, 8f, Mathf.Max(8f, Screen.height - size.y - 8f));
            e.Rect.position = new Vector3(x, y, 0f);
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

        private void Remove(int key)
        {
            if (!entries.TryGetValue(key, out var e)) return;
            if (e.Rect != null) Destroy(e.Rect.gameObject);
            entries.Remove(key);
        }

        private void Clear()
        {
            foreach (var e in entries.Values) if (e.Rect != null) Destroy(e.Rect.gameObject);
            entries.Clear();
        }

        private void EnsureCanvas() { if (canvas == null) canvas = DialogueUi.MakeCanvas(null, "Dialogue world labels", sortingOrder); }
    }
}
