using System;
using System.Collections.Generic;
using DarkFantasy.EventFocus;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using Bindings = DarkFantasy.UI.ControlBindings;

namespace DarkFantasy.Map
{
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerActionLocks))]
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
        private WatcherMapPose mapPose;
        private PlayerActionLocks actionLocks;
        private IDisposable mapLock;
        private SkeletonBody skeleton;
        private PlayerRagdoll ragdoll;
        private NetPlayer net;
        private bool openedAsNetworkPlayer;
        private Camera view, worldPingCamera;
        private Camera RenderCamera => worldPingCamera ? worldPingCamera : view;
        public void SetWorldPingCamera(Camera camera) => worldPingCamera = camera;
        private ItemHands hands;
        private Texture2D fog;
        private MapFogRaster fogRaster;
        private MapExploration fogExploration;
        private int revision = -1, fogFloor = -1, floor;
        private const float OpeningZoom = 1.7f;
        private float zoom = OpeningZoom;
        private bool centerOnOpen;
        private int pingStyle = 1;
        private MapScreenArt screenArt;
        private readonly List<Rect> markerSpace = new();
        private readonly List<(Vector2 Center, float Radius, string Text)> markerLabels = new();
        private static readonly Vector2[] BadgeOffsets =
        {
            Vector2.up, Vector2.right, Vector2.left, Vector2.down,
            new Vector2(1, 1).normalized, new Vector2(-1, 1).normalized,
            new Vector2(1, -1).normalized, new Vector2(-1, -1).normalized
        };
        [Header("World ping")]
        [SerializeField, Min(.1f)] private float pingPillarHeight = 2.8f;
        [SerializeField, Min(.1f)] private float pingWaveRadius = 2.6f;
        [SerializeField, Min(.1f)] private float pingWaveTime = 1.25f;
        [SerializeField, Min(.1f)] private float pingFadeTime = .8f;
        [SerializeField, Min(0)] private float pingSurfaceOffset = 1f;
        private Material worldPingMaterial;
        private Material pingOutlineMaterial;
        private readonly List<MeshFilter> outlineMeshes = new List<MeshFilter>();
        private static readonly int PingOutlineCenterId = Shader.PropertyToID("_Center");
        private Mesh worldPingQuad;
        private MaterialPropertyBlock worldPingProperties;
        private static readonly int PingTintId = Shader.PropertyToID("_Tint");
        private static readonly int PingEffectId = Shader.PropertyToID("_Effect");
        private static readonly string[] PingStyles = { "Ring", "Focus", "Stamp" };
        private Vector2 mapCenterUv;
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
        private bool HasMapPose => mapPose && mapPose.isActiveAndEnabled && mapPose.IsBound;
        public bool IsMapVisible => IsOpen && (!HasMapPose || mapPose.MapReady);
        public MapSession Session => session;
        public Key ToggleKey => Bindings.KeyFor(Bindings.Action.Map, toggleKey);
        private static Key BackKey => Bindings.KeyFor(Bindings.Action.Back, Key.Escape);
        private static int PanButton => Bindings.MouseFor(Bindings.Action.MapPan, 1);
        private static int PingButton => Bindings.MouseFor(Bindings.Action.MapPing, 0);
        public bool CanShowHint => isActiveAndEnabled && IsLocal && !IsOpen && ActorCanRead
            && session != null && session.Exploration != null && !actionLocks.IsBlocked;
        public static bool ConsumesLocalEscape => NetPlayer.Local && ConsumesEscape(NetPlayer.Local);
        public static bool Blocks(Component component)
        {
            if (!component) return false;
            var map = component.GetComponentInParent<PlayerMapView>();
            return map != null && map.IsOpen;
        }
        public static bool ConsumesEscape(Component component)
        {
            if (!component) return false;
            var map = component.GetComponentInParent<PlayerMapView>();
            return map != null && (map.IsOpen || map.closedFrame == Time.frameCount);
        }
        public void Configure(MapSession value)
        {
            if (session == value) return;
            Close(false);
            Unsubscribe();
            session = value;
            if (fog) Destroy(fog); fog = null; fogRaster = null; fogExploration = null; revision = -1; fogFloor = -1;
            Subscribe();
        }
        public void ConfigureToggleKey(Key key) => toggleKey = key;

        private void Awake()
        {
            hands = GetComponent<ItemHands>();
            view = GetComponentInChildren<Camera>(true);
            actionLocks = GetComponent<PlayerActionLocks>();
            skeleton = GetComponent<SkeletonBody>();
            ragdoll = GetComponent<PlayerRagdoll>();
            net = GetComponent<NetPlayer>();
        }
        private void Start()
        {
            if (session == null) session = FindAnyObjectByType<MapSession>();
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
        private bool IsLocal => net && net.IsSpawned ? net.IsOwner : !skeleton || skeleton.Local;
        // CanInteract also sees the action lease owned by this view, so use the underlying body state.
        private bool ActorCanRead =>
            (!net || !net.IsSpawned || (!net.Caught && !net.Escaped))
            && (!ragdoll || (!ragdoll.Dead && !ragdoll.KnockedDown && !ragdoll.Rising))
            && (!skeleton || (!skeleton.Blocked && !skeleton.IsReviving && skeleton.HasHead && skeleton.ArmCount >= 2 &&
                (!skeleton.Controls || skeleton.Controls.Route(skeleton).CanAct)));

        private void Update()
        {
            if (!IsLocal || (openedAsNetworkPlayer && (!net || !net.IsSpawned))
                || session == null || session.Exploration == null || !ActorCanRead)
            {
                if (IsOpen || openedAsNetworkPlayer || hidden.Count != 0 || (mapPose && mapPose.Playing)) Close(false);
                return;
            }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[ToggleKey].wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else if (Cursor.lockState == CursorLockMode.Locked) Open();
            }
            if (IsOpen && keyboard != null && keyboard[BackKey].wasPressedThisFrame
                && !DarkFantasy.UI.WindowRouter.BackConsumedThisFrame) Close();
            if (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame)
                TryPingFromView();
            if (IsOpen)
            {
                // Suppression is visual only: ownership, physics and light emission stay intact.
                if (hands != null && hands.Held != hiddenItem) { RestoreItem(); HideItem(); }
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
            else if (mapPose && mapPose.Playing && hands && hands.ArtifactCarryInputPending)
            {
                Close(false);
            }
            else if (!mapPose || !mapPose.Playing)
            {
                openedAsNetworkPlayer = false;
                if (hidden.Count != 0) RestoreItem();
            }
            else if (hidden.Count != 0 && (!hands || !hiddenItem || hands.Held != hiddenItem))
            {
                RestoreItem();
            }
        }
        public void TryPingFromView()
        {
            if (IsOpen || !IsLocal || !ActorCanRead || session == null || session.Exploration == null ||
                !DarkFantasy.UI.GameplayCursor.Locked || !view) return;
            if (mapPose && mapPose.Playing) Close(false);
            session.RequestWorldPing(view.transform.position,view.transform.forward);
        }

        public void Open()
        {
            if (IsOpen || !isActiveAndEnabled || !IsLocal || !ActorCanRead
                || session == null || session.Exploration == null || actionLocks.IsBlocked) return;
            if (!mapPose) mapPose = GetComponent<WatcherMapPose>();
            if (!hands) hands = GetComponent<ItemHands>();
            floor = Mathf.Max(0, session.Definition.FloorAt(transform.position.y));
            zoom = OpeningZoom; centerOnOpen = true;
            previousLock = Cursor.lockState; previousVisible = Cursor.visible;
            IsOpen = true;
            openedAsNetworkPlayer = net && net.IsSpawned;
            mapLock = actionLocks.Acquire();
            hands?.CancelForEventFocus();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (hands && hands.Held != hiddenItem) { RestoreItem(); HideItem(); }
            if (HasMapPose)
            {
                mapPose.SetOpen(true);
                session.SetReading(true);
            }
            if (mapAnimator) mapAnimator.SetBool(animatorBool, true);
            opened.Invoke();
        }
        public void Close() => Close(true);

        private void Close(bool playStow)
        {
            if (!IsOpen)
            {
                if (!playStow)
                {
                    if (mapPose && mapPose.Playing)
                    {
                        mapPose.Cancel();
                        if (session) session.SetReading(false, true);
                    }
                    RestoreItem();
                    openedAsNetworkPlayer = false;
                }
                return;
            }
            IsOpen = false; closedFrame = Time.frameCount;
            mapLock?.Dispose(); mapLock = null;
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
            if (session && mapPose) session.SetReading(false, !playStow);
            if (HasMapPose && playStow)
                mapPose.SetOpen(false);
            else if (mapPose)
                mapPose.Cancel();
            // Release input immediately. The old item stays visually hidden while its hand is occupied by the map.
            if (!playStow || !mapPose || !mapPose.Playing)
            {
                RestoreItem();
                openedAsNetworkPlayer = false;
            }
            if (mapAnimator) mapAnimator.SetBool(animatorBool, false);
            closed.Invoke();
        }
        public void NotifyDamage() => Close(false);
        private void OnDisable() { screenArt?.HideOverlay(); Close(false); Unsubscribe(); }
        private void OnDestroy()
        {
            Close(false); Unsubscribe();
            if (fog) Destroy(fog);
            if (generatedSound) Destroy(generatedSound);
            if (worldPingMaterial) Destroy(worldPingMaterial);
            if (pingOutlineMaterial) Destroy(pingOutlineMaterial);
            if (worldPingQuad) Destroy(worldPingQuad);
            screenArt?.Dispose();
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
        public static Vector2 OpeningMapSize(Vector2 screenSize, Vector2 worldSize, Vector2 overviewSize)
        {
            const float openingOverscan = 1.10f;
            var fit = Vector2.Min(worldSize, overviewSize);
            float pixelsPerMetre = Mathf.Max(screenSize.x / fit.x, screenSize.y / fit.y) * openingOverscan;
            return worldSize * pixelsPerMetre;
        }

        public static Rect CenteredMapRect(Vector2 screenCenter, Vector2 size, Vector2 centerUv)
            => new Rect(screenCenter - Vector2.Scale(new Vector2(centerUv.x, 1f - centerUv.y), size), size);

        private static Vector2 ClampMapCenter(Vector2 uv)
            => new Vector2(Mathf.Clamp01(uv.x), Mathf.Clamp01(uv.y));

        private void OnGUI()
        {
            if (!IsLocal || session == null || session.Exploration == null) return;
            int oldDepth = GUI.depth;
            if (!IsMapVisible) { screenArt?.HideOverlay(); return; }
            var oldMatrix = GUI.matrix;
            try
            {
                GUI.depth = -100;
                GUI.matrix = oldMatrix * Matrix4x4.Scale(Vector3.one * MapScreenArt.HudScale);
                DrawMap();
            }
            finally
            {
                GUI.matrix = oldMatrix;
                GUI.depth = oldDepth;
            }
        }
        private void DrawMap()
        {
            if (screenArt == null) screenArt = new MapScreenArt();
            var d = session.Definition;
            screenArt.DrawBackdrop();MapMarkerArt.BeginFrame();
            var viewport = MapScreenArt.Viewport;
            var planFloor = d.Floors[floor];
            var illustration = planFloor.Illustration;
            screenArt.DrawPage(viewport, illustration != null);
            EnsureFog();
            var source = illustration ? illustration : planFloor.Plan;
            var planTexture = source
                ? screenArt.NightPlan(source, fog, revision, floor, !illustration && planFloor.Terrain, illustration != null)
                : null;

            Rect overview = planFloor.OverviewBounds;
            if (overview.width <= 0f || overview.height <= 0f) overview = d.WorldBounds;
            var initialSize = OpeningMapSize(viewport.size, d.WorldBounds.size, overview.size);
            var viewportCenter = viewport.size * .5f;
            if (centerOnOpen)
            {
                var position = transform.position;
                var playerFloor = Mathf.Max(0, d.FloorAt(position.y));
                var anchor = floor == playerFloor ? new Vector2(position.x, position.z) : overview.center;
                mapCenterUv = d.WorldToUv(anchor);
                centerOnOpen = false;
            }
            var size = initialSize * zoom;
            var rect = CenteredMapRect(viewportCenter, size, mapCenterUv);
            Event e = Event.current;
            if (new Rect(Vector2.zero, viewport.size).Contains(e.mousePosition) &&
                !MapScreenArt.OverControls(new Rect(e.mousePosition, Vector2.one)))
            {
                if (e.type == EventType.ScrollWheel)
                {
                    float nextZoom = Mathf.Clamp(zoom * Mathf.Exp(-e.delta.y * .08f), 1f, 8f);
                    if (!Mathf.Approximately(nextZoom, zoom))
                    {
                        Vector2 anchor = ScreenToUv(e.mousePosition, rect);
                        zoom = nextZoom;
                        var zoomRect = CenteredMapRect(e.mousePosition, initialSize * zoom, anchor);
                        mapCenterUv = ClampMapCenter(ScreenToUv(viewportCenter, zoomRect));
                    }
                    e.Use();
                }
                if (e.type == EventType.MouseDrag && e.button == PanButton)
                {
                    mapCenterUv = ClampMapCenter(ScreenToUv(viewportCenter - e.delta, rect));
                    e.Use();
                }
                if (e.type == EventType.MouseDown && e.button == PingButton && rect.Contains(e.mousePosition))
                { session.RequestPing(floor, d.UvToWorld(ScreenToUv(e.mousePosition, rect))); e.Use(); }
            }
            rect = CenteredMapRect(viewportCenter, initialSize * zoom, mapCenterUv);
            if (!illustration && planFloor.Terrain) screenArt.Texture(rect,screenArt.Terrain(planFloor.Terrain));
            if (planTexture) screenArt.Texture(rect,planTexture);
            var markerViewport = new Rect(Vector2.zero, viewport.size);
            screenArt.DrawPageEdges(markerViewport);
            {
                markerSpace.Clear();
                markerLabels.Clear();
                if (session.IsSpawned)
                {
                    foreach (var player in NetPlayer.All)
                        if (player && player.IsSpawned && player.gameObject.scene == session.gameObject.scene)
                            DrawPlayer(player.transform.position, player.OwnerClientId, player.IsOwner, rect);
                }
                else DrawPlayer(transform.position, 0, true, rect);
                foreach (var marker in MapMarker.Active)
                {
                    if (!marker || marker.gameObject.scene != session.gameObject.scene) continue;
                    Vector3 world = marker.transform.position;
                    var point = new Vector2(world.x, world.z);
                    if (d.FloorAt(world.y) != floor || !d.WorldBounds.Contains(point) ||
                        !session.Exploration.IsRevealed(floor, point)) continue;
                    bool npc = marker.Category == MapMarker.Kind.Npc;
                    DrawActorMarker(UvToScreen(d.WorldToUv(point), rect),
                        npc ? MapMarkerArt.Symbol.Npc : MapMarkerArt.Symbol.Interaction,
                        npc ? new Color(.74f,.73f,.66f) : new Color(.94f,.90f,.80f), marker.Label);
                }
                foreach (var landmark in planFloor.Landmarks)
                    DrawLandmark(landmark, d, rect, markerViewport);
                foreach (var ping in session.Pings)
                    DrawPing(UvToScreen(d.WorldToUv(ping.Point), rect), ping, floor);
                DrawLabels(markerViewport);
            }

            int previousFloor = floor;
            screenArt.DrawOverlay(viewport, d, ref floor, PingStyles, ref pingStyle, Bindings.Name(ToggleKey),
                Bindings.Name(BackKey), Bindings.MouseName(PanButton), Bindings.MouseName(PingButton), out bool close);
            if (floor != previousFloor) { centerOnOpen = true; zoom = OpeningZoom; }
            if (close) Close();
        }
        private void DrawLandmark(MapDefinition.Landmark landmark, MapDefinition definition, Rect mapRect, Rect viewport)
        {
            Vector2 anchor = UvToScreen(definition.WorldToUv(landmark.Position), mapRect);
            if (!viewport.Contains(anchor)) return;

            bool revealed = landmark.Kind == MapDefinition.LandmarkKind.Legacy
                ? session.Exploration.IsRevealed(floor, landmark.Position)
                : fogRaster.IsRevealed(landmark.Position);
            if (!revealed) return;

            const float radius = MapMarkerArt.LandmarkDiameter * .5f;
            Vector2 center = FindBadgeCenter(anchor, viewport, radius);
            MapMarkerArt.DrawLandmarkLeader(anchor, center,screenArt.Surface);
            MapMarkerArt.DrawLandmark(landmark.Kind, center,screenArt.Surface);
            ReserveMarker(center, radius, landmark.Label);
        }

        private Vector2 FindBadgeCenter(Vector2 anchor, Rect viewport, float radius)
        {
            float margin = radius + 2f;
            var center = new Vector2(Mathf.Clamp(anchor.x, margin, viewport.width - margin),
                Mathf.Clamp(anchor.y, margin, viewport.height - margin));
            var badgeSize = Vector2.one * (2f * margin);
            if (MarkerFits(CenteredMarkerRect(center, badgeSize), viewport)) return center;

            for (int ring = 1; ring <= 2; ring++)
                foreach (var offset in BadgeOffsets)
                {
                    Vector2 candidate = center + offset * (ring * badgeSize.x);
                    if (MarkerFits(CenteredMarkerRect(candidate, badgeSize), viewport)) return candidate;
                }

            return center;
        }

        private void ReserveMarker(Vector2 center, float radius, string label)
        {
            markerSpace.Add(CenteredMarkerRect(center, Vector2.one * (2f * radius)));
            if (!string.IsNullOrEmpty(label)) markerLabels.Add((center, radius, label));
        }

        private void DrawLabels(Rect viewport)
        {
            const float margin = 2f;
            const float height = MapScreenArt.MarkerLabelHeight;
            foreach (var (center, radius, text) in markerLabels)
            {
                var content = new GUIContent(text);
                float width = Mathf.Min(viewport.width - 2f * margin, screenArt.MarkerWidth(content.text));
                float x = Mathf.Clamp(center.x - width * .5f, margin, viewport.width - width - margin);
                float y = Mathf.Clamp(center.y - height * .5f, margin, viewport.height - height - margin);
                float gap = radius + 5f;
                if (!TryDrawLabel(new Rect(center.x + gap, y, width, height), viewport, content)
                    && !TryDrawLabel(new Rect(center.x - gap - width, y, width, height), viewport, content)
                    && !TryDrawLabel(new Rect(x, center.y + gap, width, height), viewport, content))
                    TryDrawLabel(new Rect(x, center.y - gap - height, width, height), viewport, content);
            }
        }

        private bool TryDrawLabel(Rect label, Rect viewport, GUIContent content)
        {
            if (!MarkerFits(label, viewport)) return false;
            screenArt.DrawMarkerLabel(label, content);
            markerSpace.Add(label);
            return true;
        }

        private bool MarkerFits(Rect rect, Rect viewport)
        {
            if (rect.xMin < viewport.xMin || rect.yMin < viewport.yMin ||
                rect.xMax > viewport.xMax || rect.yMax > viewport.yMax) return false;
            if (MapScreenArt.OverControls(rect)) return false;
            foreach (var occupied in markerSpace)
                if (rect.Overlaps(occupied)) return false;
            return true;
        }

        private static Rect CenteredMarkerRect(Vector2 point, Vector2 size) => new Rect(point - size * .5f, size);

        private void DrawActorMarker(Vector2 position, MapMarkerArt.Symbol symbol, Color tint, string label)
        {
            if (!new Rect(Vector2.zero, MapScreenArt.Viewport.size).Contains(position)) return;
            MapMarkerArt.DrawActor(symbol, position, tint,screenArt.Surface);
            ReserveMarker(position, MapMarkerArt.ActorDiameter * .5f, label);
        }

        private void DrawPlayer(Vector3 position, ulong author, bool local, Rect rect)
        {
            int otherFloor = session.Definition.FloorAt(position.y);
            DrawActorMarker(UvToScreen(session.Definition.WorldToUv(new Vector2(position.x, position.z)), rect),
                MapMarkerArt.Symbol.Player, MapMarkerArt.PlayerColor(author),
                (local ? "You" : "P" + author) + FloorRelation(otherFloor, floor));
        }
        private void DrawPing(Vector2 position, MapSession.Ping ping, int currentFloor)
        {
            float left = (float)(ping.Expires - Time.unscaledTimeAsDouble);
            if (left <= 0) return;
            float motion = Mathf.Clamp01((session.PingLifetime - left) / .65f);
            var color = MapMarkerArt.PlayerColor(ping.Author);
            color.a = Mathf.Clamp01(left / .5f);
            float size = pingStyle == 1 ? Mathf.Lerp(62,27,motion) : Mathf.Lerp(21,59,motion);
            var symbol = pingStyle == 1 ? MapMarkerArt.Symbol.Brackets :
                pingStyle == 2 ? MapMarkerArt.Symbol.Stamp : MapMarkerArt.Symbol.Ring;
            if (motion < 1 && pingStyle != 2)
            {
                var pulse = color; pulse.a *= 1-motion;
                MapMarkerArt.Draw(symbol, position, size, pulse,screenArt.Surface);
            }
            MapMarkerArt.Draw(symbol, position, pingStyle == 2 ? Mathf.Lerp(32,24,motion) : 23, color,screenArt.Surface);
            MapMarkerArt.Draw(MapMarkerArt.Symbol.Dot, position, 17, color,screenArt.Surface);
            string relation = FloorRelation(ping.Floor,currentFloor);
            if (new Rect(Vector2.zero, MapScreenArt.Viewport.size).Contains(position))
                ReserveMarker(position, 13f, relation);
        }
        private string FloorRelation(int other, int current)
        {
            if (other < 0 || current < 0 || other == current) return "";
            return session.Definition.Floors[other].MarkerHeight > session.Definition.Floors[current].MarkerHeight ? " ↑" : " ↓";
        }
        private void LateUpdate()
        {
            if (!IsLocal || IsOpen || session == null || RenderCamera == null || !RenderCamera.isActiveAndEnabled ||
                session.Pings.Count == 0 || !EnsureWorldPingArt()) return;
            foreach (var ping in session.Pings)
            {
                float left = (float)(ping.Expires - Time.unscaledTimeAsDouble);
                if (left <= 0) continue;
                float age = Mathf.Max(0,session.PingLifetime-left);
                float fade = Mathf.SmoothStep(0,1,Mathf.Clamp01(left/pingFadeTime));
                float onset = Mathf.SmoothStep(0,1,Mathf.Clamp01(age/.18f));
                var tint = MapMarkerArt.PlayerColor(ping.Author);
                if (ping.IsObject)
                {
                    if (ping.Target) DrawObjectOutline(ping.Target,tint,fade*onset);
                    continue;
                }
                Vector3 normal = ping.IsWorld ? ping.Normal : Vector3.up;
                var origin = (ping.IsWorld ? ping.WorldPoint : new Vector3(ping.Point.x,
                    session.Definition.Floors[ping.Floor].MarkerHeight-pingSurfaceOffset,ping.Point.y)) + normal*.025f;
                DrawPillar(origin,normal,tint,new Vector4(fade*onset,age,0,0));
                float phase = age/pingWaveTime;
                if (phase >= 1) continue;
                // Fixed world-space bounds let the shader move the front equally in every direction.
                float diameter = pingWaveRadius*2/.85f;
                DrawWorldPingQuad(origin,Quaternion.FromToRotation(Vector3.forward,normal),
                    new Vector3(diameter,diameter,1),tint,new Vector4(fade,age,phase,1));
            }
        }

        private void DrawPillar(Vector3 origin, Vector3 normal, Color tint, Vector4 effect)
        {
            const float width = .74f;
            Quaternion facing;
            if (Mathf.Abs(normal.y) < .65f)
            {
                // A camera-facing plane cuts into a wall at oblique viewing angles.
                facing = Quaternion.LookRotation(normal,Vector3.ProjectOnPlane(Vector3.up,normal));
            }
            else
            {
                Vector3 axis = normal.y >= 0 ? Vector3.up : Vector3.down;
                Vector3 toward = Vector3.ProjectOnPlane(RenderCamera.transform.position-origin,axis);
                if (toward.sqrMagnitude < .001f) toward = Vector3.forward;
                facing = Quaternion.LookRotation(toward,axis);
                float lateralDepth = Mathf.Abs(Vector3.Dot(facing*Vector3.right,normal))*width*.5f;
                origin += normal*lateralDepth;
            }
            DrawWorldPingQuad(origin+(facing*Vector3.up)*(pingPillarHeight*.5f),facing,
                new Vector3(width,pingPillarHeight,1),tint,effect);
        }

        private void DrawObjectOutline(Transform target,Color tint,float opacity)
        {
            if (!pingOutlineMaterial)
            {
                var shader = Resources.Load<Shader>("Map/PingOutline");
                if (!shader) return;
                pingOutlineMaterial = new Material(shader) { name = "Map ping object outline" };
            }
            tint.a = opacity;
            worldPingProperties.SetColor(PingTintId,tint);
            target.GetComponentsInChildren(false,outlineMeshes);
            foreach (var filter in outlineMeshes)
            {
                if (!filter || !filter.sharedMesh || !filter.TryGetComponent<MeshRenderer>(out var renderer) ||
                    !renderer.enabled || renderer.forceRenderingOff) continue;
                var mesh = filter.sharedMesh;
                worldPingProperties.SetVector(PingOutlineCenterId,mesh.bounds.center);
                for (int submesh=0;submesh<mesh.subMeshCount;submesh++)
                    Graphics.DrawMesh(mesh,filter.transform.localToWorldMatrix,pingOutlineMaterial,filter.gameObject.layer,
                        RenderCamera,submesh,worldPingProperties,UnityEngine.Rendering.ShadowCastingMode.Off,false);
            }
            outlineMeshes.Clear();
        }

        private bool EnsureWorldPingArt()
        {
            if (worldPingMaterial) return true;
            var shader = Resources.Load<Shader>("Map/ArcanePing");
            if (!shader) return false;
            worldPingMaterial = new Material(shader) { name = "Arcane map ping" };
            worldPingProperties = new MaterialPropertyBlock();
            worldPingQuad = new Mesh { name = "Map ping quad" };
            worldPingQuad.vertices = new[] { new Vector3(-.5f,-.5f),new Vector3(.5f,-.5f),
                new Vector3(.5f,.5f),new Vector3(-.5f,.5f) };
            worldPingQuad.uv = new[] { Vector2.zero,Vector2.right,Vector2.one,Vector2.up };
            worldPingQuad.triangles = new[] { 0,1,2,0,2,3 };
            worldPingQuad.UploadMeshData(true);
            return true;
        }

        private void DrawWorldPingQuad(Vector3 position, Quaternion rotation, Vector3 scale, Color tint, Vector4 effect)
        {
            worldPingProperties.SetColor(PingTintId,tint);
            worldPingProperties.SetVector(PingEffectId,effect);
            Graphics.DrawMesh(worldPingQuad,Matrix4x4.TRS(position,rotation,scale),worldPingMaterial,
                gameObject.layer,RenderCamera,0,worldPingProperties,UnityEngine.Rendering.ShadowCastingMode.Off,false);
        }
    }
}
