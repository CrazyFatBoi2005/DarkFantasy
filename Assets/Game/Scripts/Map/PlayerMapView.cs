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
        private Camera view, worldPingCamera;
        private Camera RenderCamera => worldPingCamera ? worldPingCamera : view;
        public void SetWorldPingCamera(Camera camera) => worldPingCamera = camera;
        private ItemHands hands;
        private MapReadingPresentation reading;
        private MapScreenArt screenArt;
        public int SelectedFloor => floor;
        public bool IsScreenReady => IsOpen && reading && reading.ScreenReady;
        private Texture2D fog;
        private MapFogRaster fogRaster;
        private MapExploration fogExploration;
        private int revision = -1, fogFloor = -1, floor;
        private float zoom = 1f;
        private int pingStyle = 1;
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
        private static readonly string[] PingStyles = { "A · Ring", "B · Focus", "C · Stamp" };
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
            Close(true); Unsubscribe(); session = value;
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
            if (!IsLocal || session == null || session.Exploration == null) { Close(true); return; }
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
            {
                if (IsOpen) Close();
                else if (Cursor.lockState == CursorLockMode.Locked) Open();
            }
            if (IsOpen && keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Close();
            if (IsOpen)
            {
                var ragdoll = GetComponent<DarkFantasy.Locomotion.ZombieRagdoll>();
                var net = GetComponent<NetPlayer>();
                if ((ragdoll && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) || (net && net.IsSpawned && net.Caught)) Close(true);
            }
            if (Mouse.current != null && Mouse.current.middleButton.wasPressedThisFrame)
                TryPingFromView();
            if (IsOpen)
            {
                // Suppression is visual only: ownership, physics and light emission stay intact.
                if (hands != null && hands.Held != hiddenItem) { RestoreItem(); HideItem(); }
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
        }
        public void TryPingFromView()
        {
            if (IsOpen || !IsLocal || session == null || session.Exploration == null ||
                Cursor.lockState != CursorLockMode.Locked || !view) return;
            var ragdoll = GetComponent<DarkFantasy.Locomotion.ZombieRagdoll>();
            var net = GetComponent<NetPlayer>();
            if ((ragdoll && ragdoll.Dead) || (net && net.IsSpawned && net.Caught)) return;
            session.RequestWorldPing(view.transform.position,view.transform.forward);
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
            if (!hands) hands = GetComponent<ItemHands>();
            reading = MapSession.EnsureReadingPresentation(transform);
            session.SetReading(true);
            hands?.SuspendForMap();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            HideItem();
            if (mapAnimator) mapAnimator.SetBool(animatorBool, true);
            opened.Invoke();
        }
        public void Close() => Close(false);
        private void Close(bool immediate)
        {
            if (!IsOpen)
            {
                if (immediate && reading && reading.Progress > 0f)
                {
                    if (session) session.SetReading(false, true);
                    else reading.SetReading(null, false, true);
                }
                return;
            }
            IsOpen = false; closedFrame = Time.frameCount;
            if (session) session.SetReading(false, immediate);
            else if (reading) reading.SetReading(null, false, true);
            RestoreItem();
            Cursor.lockState = previousLock; Cursor.visible = previousVisible;
            if (mapAnimator) mapAnimator.SetBool(animatorBool, false);
            closed.Invoke();
        }
        public void NotifyDamage() => Close(true);
        private void OnDisable() { Close(true); Unsubscribe(); }
        private void OnDestroy()
        {
            Close(true); Unsubscribe();
            screenArt?.Dispose();
            if (fog) Destroy(fog);
            if (generatedSound) Destroy(generatedSound);
            if (worldPingMaterial) Destroy(worldPingMaterial);
            if (pingOutlineMaterial) Destroy(pingOutlineMaterial);
            if (worldPingQuad) Destroy(worldPingQuad);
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
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        public void ConfigureLabView(int selectedFloor, float scale, int style)
        {
            if (!session || !session.Definition) return;
            floor = Mathf.Clamp(selectedFloor, 0, session.Definition.Floors.Length - 1);
            zoom = Mathf.Clamp(scale, 1f, 8f); pan = Vector2.zero; pingStyle = Mathf.Clamp(style, 0, 2);
            if (IsOpen) session.SetReading(true);
        }
#endif
        private void OnGUI()
        {
            if (!IsLocal || session == null || session.Exploration == null) return;
            int oldDepth = GUI.depth;
            GUI.depth = -100;
            if (IsScreenReady && !worldPingCamera) DrawMap();
            else if (IsOpen && worldPingCamera)
                GUI.Label(new Rect(20, 20, 720, 28), "Reading preview · F10 first person · M close · F8 interrupt");
            GUI.depth = oldDepth;
        }
        private void DrawMap()
        {
            if (screenArt == null) screenArt = new MapScreenArt();
            var d = session.Definition;
            // Prepare the offscreen plan before IMGUI starts drawing this event.
            Texture planTexture = d.Floors[floor].Plan ? screenArt.NightPlan(d.Floors[floor].Plan) : null;
            screenArt.DrawBackground();
            GUI.Label(new Rect(30, 18, Screen.width - 180, 32), "НОЧНОЙ АТЛАС", screenArt.Title);
            GUI.Label(new Rect(30, 54, Screen.width - 240, 23), "ОБЩАЯ ПАМЯТЬ ГРУППЫ    /    СЕВЕР ↑", screenArt.Caption);
            if (GUI.Button(new Rect(Screen.width - 142, 22, 112, 30), "ЗАКРЫТЬ", screenArt.Button)) { Close(); return; }
            for (int i = 0; i < d.Floors.Length; i++)
                if (GUI.Button(new Rect(30 + i * 116, 87, 110, 28), (floor == i ? "• " : "") + d.Floors[i].Label, floor == i ? screenArt.SelectedButton : screenArt.Button)) { floor = i; session.SetReading(true); }
            int style = GUI.Toolbar(new Rect(Mathf.Max(270,Screen.width-320),87,290,28), pingStyle, PingStyles, screenArt.Button);
            pingStyle = style;
            GUI.Label(new Rect(30, Screen.height - 44, Screen.width - 60, 26),
                "M / Esc · закрыть     Колесо · масштаб     ПКМ · сдвиг     ЛКМ · пинг", screenArt.Caption);
            var viewport = new Rect(30, 129, Screen.width - 60, Screen.height - 189);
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
            if (planTexture) GUI.DrawTexture(rect, planTexture, ScaleMode.StretchToFill);
            EnsureFog(); GUI.DrawTexture(rect, fog, ScaleMode.StretchToFill);
            foreach (var landmark in d.Floors[floor].Landmarks)
                if (session.Exploration.IsRevealed(floor, landmark.Position))
                    LabelAt(UvToScreen(d.WorldToUv(landmark.Position), rect), landmark.Label);
            if (Event.current.type == EventType.Repaint)
            {
                foreach (var marker in MapMarker.Active)
                {
                    if (!marker || marker.gameObject.scene != session.gameObject.scene) continue;
                    Vector3 world = marker.transform.position;
                    var point = new Vector2(world.x, world.z);
                    if (d.FloorAt(world.y) != floor || !d.WorldBounds.Contains(point) ||
                        !session.Exploration.IsRevealed(floor, point)) continue;
                    bool npc = marker.Category == MapMarker.Kind.Npc;
                    DrawMarker(UvToScreen(d.WorldToUv(point),rect),
                        npc ? MapMarkerArt.Symbol.Npc : MapMarkerArt.Symbol.Interaction,
                        npc ? new Color(.74f,.73f,.66f) : new Color(.94f,.90f,.80f), marker.Label);
                }
                if (session.IsSpawned)
                {
                    foreach (var player in NetPlayer.All)
                        if (player && player.IsSpawned && player.gameObject.scene == session.gameObject.scene)
                            DrawPlayer(player.transform.position, player.OwnerClientId, player.IsOwner, rect);
                }
                else DrawPlayer(transform.position, 0, true, rect);
                foreach (var ping in session.Pings)
                    DrawPing(UvToScreen(d.WorldToUv(ping.Point),rect), ping, floor);
            }
            GUI.EndGroup();
        }
        private void LabelAt(Vector2 position, string label) => GUI.Label(new Rect(position.x - 6, position.y - 10, 180, 24), label, screenArt.Marker);
        private void DrawMarker(Vector2 position, MapMarkerArt.Symbol symbol, Color tint, string label)
        {
            MapMarkerArt.Draw(symbol, position, 24, new Color(.025f,.027f,.037f,.95f));
            MapMarkerArt.Draw(symbol, position, 19, tint);
            LabelAt(position + new Vector2(16,0), label);
        }
        private void DrawPlayer(Vector3 position, ulong author, bool local, Rect rect)
        {
            int otherFloor = session.Definition.FloorAt(position.y);
            DrawMarker(UvToScreen(session.Definition.WorldToUv(new Vector2(position.x, position.z)), rect),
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
                MapMarkerArt.Draw(symbol, position, size, pulse);
            }
            MapMarkerArt.Draw(symbol, position, pingStyle == 2 ? Mathf.Lerp(32,24,motion) : 23, color);
            MapMarkerArt.Draw(MapMarkerArt.Symbol.Dot, position, 17, color);
            string relation = FloorRelation(ping.Floor,currentFloor);
            if (relation.Length != 0) LabelAt(position + new Vector2(10,0), relation);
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
