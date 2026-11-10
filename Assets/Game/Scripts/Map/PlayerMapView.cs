using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace DarkFantasy.Map
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerMapView : MonoBehaviour
    {
        [SerializeField] private MapSession session;
        [SerializeField] private Key toggleKey = Key.M;
        [SerializeField] private UnityEvent opened = new UnityEvent();
        [SerializeField] private UnityEvent closed = new UnityEvent();
        [SerializeField] private AudioClip pingSound;
        [Min(.05f)] [SerializeField] private float soundInterval = .2f;
        [SerializeField] private Animator mapAnimator;
        [SerializeField] private string animatorBool = "MapOpen";
        private Camera view;
        private ItemHands hands;
        private Texture2D fog;
        private MapFogRaster fogRaster;
        private MapExploration fogExploration;
        private int revision = -1, fogFloor = -1, floor;
        private float zoom = 1f;
        private Vector2 pan;
        private int closedFrame = -1;
        private CursorLockMode previousLock;
        private bool previousVisible;
        private readonly Dictionary<Renderer, bool> hidden = new Dictionary<Renderer, bool>();
        private HeldItem hiddenItem;
        private AudioSource audioSource;
        private AudioClip generatedSound;
        private double nextSound;
        private bool subscribed;
        public bool IsOpen { get; private set; }
        public MapSession Session => session;
        public static bool Blocks(Component component)
        {
            var map = component.GetComponentInParent<PlayerMapView>();
            return map != null && map.IsOpen;
        }
        public static bool ConsumesEscape(Component component)
        {
            var map = component.GetComponentInParent<PlayerMapView>();
            return map != null && (map.IsOpen || map.closedFrame == Time.frameCount);
        }
        public void Configure(MapSession value)
        {
            Close(); Unsubscribe(); session = value;
            if (fog) Destroy(fog); fog = null; fogRaster = null; fogExploration = null; revision = -1; fogFloor = -1;
            Subscribe();
        }
        private void Start()
        {
            hands = GetComponent<ItemHands>();
            view = GetComponentInChildren<Camera>();
            if (session == null) session = FindFirstObjectByType<MapSession>();
            Subscribe();
        }
        private void OnEnable() { Subscribe(); }
        private void Subscribe()
        {
            if (session != null && !subscribed) { session.PingReceived += PlayPing; subscribed = true; }
        }
        private void Unsubscribe()
        {
            if (session != null && subscribed) session.PingReceived -= PlayPing;
            subscribed = false;
        }
        private bool IsLocal
        {
            get
            {
                var net = GetComponent<NetPlayer>();
                return net == null || !net.IsSpawned || net.IsOwner;
            }
        }
        private void Update()
        {
            if (!IsLocal || session == null || session.Exploration == null) { Close(); return; }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else if (Cursor.lockState == CursorLockMode.Locked) Open();
            }
            if (IsOpen && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
            if (IsOpen)
            {
                // Suppression is visual only: ownership, physics and light emission stay intact.
                if (hands != null && hands.Held != hiddenItem) { RestoreItem(); HideItem(); }
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
        }
        public void Open()
        {
            if (IsOpen || !IsLocal || session == null || session.Exploration == null) return;
            var ragdoll = GetComponent<DarkFantasy.Locomotion.ZombieRagdoll>();
            var net = GetComponent<NetPlayer>();
            if ((ragdoll != null && ragdoll.Dead) || (net != null && net.IsSpawned && net.Caught)) return;
            floor = Mathf.Max(0, session.Definition.FloorAt(transform.position.y));
            zoom = 1f; pan = Vector2.zero;
            previousLock = Cursor.lockState; previousVisible = Cursor.visible;
            IsOpen = true;
            hands?.SuspendForMap();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            HideItem();
            if (mapAnimator) mapAnimator.SetBool(animatorBool, true);
            opened.Invoke();
        }
        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false; closedFrame = Time.frameCount;
            RestoreItem();
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
            if (mapAnimator) mapAnimator.SetBool(animatorBool, false);
            closed.Invoke();
        }
        public void NotifyDamage() => Close();
        private void OnDisable() { Close(); Unsubscribe(); }
        private void OnDestroy()
        {
            Close(); Unsubscribe();
            if (fog) Destroy(fog);
            if (generatedSound) Destroy(generatedSound);
        }
        private void HideItem()
        {
            if (hands == null || hands.Held == null) return;
            hiddenItem = hands.Held;
            foreach (var renderer in hiddenItem.GetComponentsInChildren<Renderer>(true))
            { hidden[renderer] = renderer.forceRenderingOff; renderer.forceRenderingOff = true; }
        }
        private void RestoreItem()
        {
            foreach (var pair in hidden) if (pair.Key) pair.Key.forceRenderingOff = pair.Value;
            hidden.Clear(); hiddenItem = null;
        }
        private void PlayPing(MapSession.Ping ping)
        {
            if (!IsLocal || Time.unscaledTimeAsDouble < nextSound) return;
            nextSound = Time.unscaledTimeAsDouble + soundInterval;
            if (audioSource == null) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.spatialBlend = 0; audioSource.playOnAwake = false; }
            if (pingSound == null && generatedSound == null)
            {
                // Temporary functional cue; designer supplies the final clip without touching logic.
                generatedSound = AudioClip.Create("Map ping placeholder", 4800, 1, 48000, false);
                var samples = new float[4800];
                for (int i = 0; i < samples.Length; i++) samples[i] = Mathf.Sin(i * 2f * Mathf.PI * 880f / 48000f) * .15f * (1f - i / 4800f);
                generatedSound.SetData(samples, 0);
            }
            audioSource.PlayOneShot(pingSound != null ? pingSound : generatedSound);
        }
        private void EnsureFog()
        {
            var d = session.Definition;
            if (fog == null)
            {
                fogRaster = new MapFogRaster(d.WorldBounds);
                fog = new Texture2D(fogRaster.Width, fogRaster.Height, TextureFormat.RGBA32, false);
                fog.filterMode = FilterMode.Bilinear; fog.wrapMode = TextureWrapMode.Clamp;
            }
            if (fogExploration == session.Exploration && revision == session.Exploration.Revision && fogFloor == floor) return;
            if (fogExploration != session.Exploration || fogFloor != floor) fogRaster.Reset();
            fogRaster.Apply(session.Exploration, floor);
            fog.SetPixels32(fogRaster.Pixels); fog.Apply(false);
            fogExploration = session.Exploration;
            revision = session.Exploration.Revision; fogFloor = floor;
        }
        public static Vector2 UvToScreen(Vector2 uv, Rect rect)
            => new Vector2(rect.x + uv.x * rect.width, rect.y + (1f - uv.y) * rect.height);
        public static Vector2 ScreenToUv(Vector2 point, Rect rect)
            => new Vector2((point.x - rect.x) / rect.width, 1f - (point.y - rect.y) / rect.height);
        private void OnGUI()
        {
            if (!IsLocal || session == null || session.Exploration == null) return;
            int oldDepth = GUI.depth;
            GUI.depth = -100;
            if (IsOpen) DrawMap(); else DrawWorldPings();
            GUI.depth = oldDepth;
        }
        private void DrawMap()
        {
            Color previousColor = GUI.color;
            GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = previousColor;
            var d = session.Definition;
            GUI.Label(new Rect(20, 10, Screen.width - 110, 25), "MAP  |  M / Esc close  |  wheel zoom  |  right drag  |  click ping  |  N ↑");
            if (GUI.Button(new Rect(Screen.width - 80, 8, 65, 26), "Close")) { Close(); return; }
            for (int i = 0; i < d.Floors.Length; i++)
                if (GUI.Button(new Rect(20 + i * 112, 42, 108, 27), (floor == i ? "• " : "") + d.Floors[i].Label)) floor = i;
            var viewport = new Rect(20, 80, Screen.width - 40, Screen.height - 100);
            GUI.BeginGroup(viewport);
            float fit = Mathf.Min(viewport.width / d.WorldBounds.width, viewport.height / d.WorldBounds.height);
            var size = d.WorldBounds.size * fit * zoom;
            var rect = new Rect((viewport.size - size) * .5f + pan, size);
            Event e = Event.current;
            if (new Rect(Vector2.zero, viewport.size).Contains(e.mousePosition))
            {
                if (e.type == EventType.ScrollWheel)
                {
                    Vector2 anchor = ScreenToUv(e.mousePosition, rect);
                    zoom = Mathf.Clamp(zoom * Mathf.Exp(-e.delta.y * .08f), 1f, 8f);
                    size = d.WorldBounds.size * fit * zoom;
                    pan = e.mousePosition - new Vector2(anchor.x * size.x, (1f - anchor.y) * size.y) - (viewport.size - size) * .5f;
                    e.Use();
                }
                if (e.type == EventType.MouseDrag && e.button == 1) { pan += e.delta; e.Use(); }
                if (e.type == EventType.MouseDown && e.button == 0 && rect.Contains(e.mousePosition))
                { session.RequestPing(floor, d.UvToWorld(ScreenToUv(e.mousePosition, rect))); e.Use(); }
            }
            pan = Vector2.Min(Vector2.Max(pan, -size * .5f), size * .5f);
            if (d.Floors[floor].Plan) GUI.DrawTexture(rect, d.Floors[floor].Plan, ScaleMode.StretchToFill);
            EnsureFog(); GUI.DrawTexture(rect, fog, ScaleMode.StretchToFill);
            foreach (var landmark in d.Floors[floor].Landmarks)
                if (session.Exploration.IsRevealed(floor, landmark.Position))
                    LabelAt(UvToScreen(d.WorldToUv(landmark.Position), rect), landmark.Label);
            if (session.IsSpawned)
            {
                foreach (var player in NetPlayer.All)
                    if (player && player.IsSpawned && player.gameObject.scene == session.gameObject.scene)
                        DrawPlayer(player.transform.position, (player.IsOwner ? "You " : "P") + player.OwnerClientId, rect);
            }
            else DrawPlayer(transform.position, "You", rect);
            foreach (var ping in session.Pings)
            {
                string relation = FloorRelation(ping.Floor, floor);
                LabelAt(UvToScreen(d.WorldToUv(ping.Point), rect), "◎ P" + ping.Author + relation);
            }
            GUI.EndGroup();
        }
        private static void LabelAt(Vector2 position, string label) => GUI.Label(new Rect(position.x - 6, position.y - 10, 180, 24), label);
        private void DrawPlayer(Vector3 position, string label, Rect rect)
        {
            int otherFloor = session.Definition.FloorAt(position.y);
            LabelAt(UvToScreen(session.Definition.WorldToUv(new Vector2(position.x, position.z)), rect),
                "● " + label + FloorRelation(otherFloor, floor));
        }
        private string FloorRelation(int other, int current)
        {
            if (other < 0 || current < 0 || other == current) return "";
            return session.Definition.Floors[other].MarkerHeight > session.Definition.Floors[current].MarkerHeight ? " ↑" : " ↓";
        }
        private void DrawWorldPings()
        {
            if (view == null || !view.isActiveAndEnabled) return;
            int current = session.Definition.FloorAt(transform.position.y);
            foreach (var ping in session.Pings)
            {
                var world = new Vector3(ping.Point.x, session.Definition.Floors[ping.Floor].MarkerHeight, ping.Point.y);
                Vector3 point = view.WorldToScreenPoint(world);
                if (point.z <= 0f) continue;
                LabelAt(new Vector2(Mathf.Clamp(point.x, 20, Screen.width - 100), Mathf.Clamp(Screen.height - point.y, 20, Screen.height - 30)),
                    "◎ P" + ping.Author + FloorRelation(ping.Floor, current));
            }
        }
    }
}
