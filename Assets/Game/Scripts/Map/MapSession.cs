using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using DarkFantasy.Net;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Map
{
    [RequireComponent(typeof(NetworkObject))]
    public sealed class MapSession : NetworkBehaviour
    {
        public readonly struct Ping
        {
            public readonly ulong Author;
            public readonly int Floor;
            public readonly Vector2 Point;
            public readonly double Expires;
            public readonly Vector3 WorldPoint, Normal;
            public readonly Transform Target;
            public bool IsWorld => Normal.sqrMagnitude > .5f;
            public readonly bool IsObject;
            public Ping(ulong author, int floor, Vector2 point, double expires, Vector3 world, Vector3 normal, Transform target, bool isObject)
            { Author = author; Floor = floor; Point = point; Expires = expires; WorldPoint = world; Normal = normal; Target = target; IsObject = isObject; }
        }
        [SerializeField] private MapDefinition definition;
        [Tooltip("Campaign save ID supplied by the save/session owner. Never use a joining client's personal save.")]
        [SerializeField] private string campaignId = "map-lab";
        [Min(.25f)] [SerializeField] private float revealRadius = 10f;
        [Min(.02f)] [SerializeField] private float revealInterval = .1f;
        [Min(.1f)] [SerializeField] private float pingLifetime = 4f;
        [Min(.02f)] [SerializeField] private float pingInterval = .1f;
        [Min(1)] [SerializeField] private int maximumPings = 64;
        [Min(1f)] [SerializeField] private float saveInterval = 2f;
        [SerializeField] private Transform offlinePlayer;
        private NetworkList<ulong> revealedWords;
        private NetworkList<MapRevealBatch> revealedCircles;
        private NetworkList<MapReadingState> readingPlayers;
        private readonly List<Ping> pings = new List<Ping>();
        private readonly Dictionary<ulong, double> nextPing = new Dictionary<ulong, double>();
        private double nextReveal, nextSave;
        private bool dirty;
        private bool circleNetworkDirty;
        private bool saveAuthority;
        public MapDefinition Definition => definition;
        public float PingLifetime => pingLifetime;
        public MapExploration Exploration { get; private set; }
        public IReadOnlyList<Ping> Pings => pings;
        public Transform LocalPlayer => IsSpawned ? (NetPlayer.Local ? NetPlayer.Local.transform : null) : offlinePlayer;
        public event Action<Ping> PingReceived;
        public bool Authority => IsSpawned ? IsServer : NetworkManager.Singleton == null || !NetworkManager.Singleton.IsListening;
        private string SavePath
        {
            get
            {
                using var hash = SHA256.Create();
                string key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(campaignId + "\n" + definition.LocationId))).Replace("-", "");
                return Path.Combine(Application.persistentDataPath, "maps", key + ".json");
            }
        }
        public void ConfigureCampaign(string id)
        {
            if (Exploration != null || IsSpawned) throw new InvalidOperationException("Select campaign before map initialization");
            if (string.IsNullOrWhiteSpace(id)) throw new ArgumentException("Campaign ID is required");
            campaignId = id;
        }
        private void Awake() { revealedWords = new NetworkList<ulong>(); revealedCircles = new NetworkList<MapRevealBatch>(); readingPlayers = new NetworkList<MapReadingState>(); }
        private void Start() { EnsureModel(); }
        private bool EnsureModel()
        {
            if (Exploration != null) return true;
            if (definition == null || !definition.IsValid) return false;
            Exploration = new MapExploration(definition);
            if (Authority) { Load(); saveAuthority = true; }
            return true;
        }
        public override void OnNetworkSpawn()
        {
            Exploration = null;
            EnsureModel();
            if (Exploration == null) return;
            if (IsServer)
            {
                readingPlayers.Clear();
                revealedWords.Clear();
                foreach (ulong word in Exploration.Words) revealedWords.Add(word);
                revealedCircles.Clear(); SyncCircles();
            }
            else { ReadNetworkMask(); ReadNetworkCircles(); }
            revealedWords.OnListChanged += OnMaskChanged;
            revealedCircles.OnListChanged += OnCirclesChanged;
        }
        public override void OnNetworkDespawn()
        {
            StopReadingPresentations();
            if (saveAuthority) SaveNow();
            revealedWords.OnListChanged -= OnMaskChanged;
            revealedCircles.OnListChanged -= OnCirclesChanged;
            pings.Clear(); nextPing.Clear();
            saveAuthority = false;
            Exploration = null;
        }
        private void OnMaskChanged(NetworkListEvent<ulong> change) { if (!IsServer) ReadNetworkMask(); }
        private void ReadNetworkMask()
        {
            if (Exploration == null || revealedWords.Count != Exploration.Words.Length) return;
            for (int i = 0; i < revealedWords.Count; i++) Exploration.SetWord(i, revealedWords[i]);
        }
        private void OnCirclesChanged(NetworkListEvent<MapRevealBatch> change) { if (!IsServer) circleNetworkDirty = true; }
        private void ReadNetworkCircles()
        {
            if (Exploration == null) return;
            var values = new List<Vector4>();
            for (int i = 0; i < revealedCircles.Count; i++)
                for (int j = 0; j < revealedCircles[i].Count; j++) values.Add(revealedCircles[i].Get(j));
            Exploration.SetCircles(values);
        }
        private void SyncCircles()
        {
            var values = Exploration.Circles;
            // Four stamps per entry keep the maximum map below NetworkList's ushort entry limit.
            for (int i = Mathf.Max(0, revealedCircles.Count - 1); i * 4 < values.Count; i++)
            {
                var batch = MapRevealBatch.From(values, i * 4);
                if (i == revealedCircles.Count) revealedCircles.Add(batch);
                else if (!revealedCircles[i].Equals(batch)) revealedCircles[i] = batch;
            }
        }
        private void Update()
        {
            if (!EnsureModel()) return;
            if (circleNetworkDirty) { circleNetworkDirty = false; ReadNetworkCircles(); }
            UpdateReadingPresentations();
            double now = Time.unscaledTimeAsDouble;
            pings.RemoveAll(p => p.Expires <= now);
            var player = LocalPlayer;
            if (player != null)
            {
                var map = player.GetComponent<PlayerMapView>();
                if (map == null) map = player.gameObject.AddComponent<PlayerMapView>();
                if (map.Session != this) map.Configure(this);
            }
            if (!Authority) return;
            saveAuthority = true;
            if (now >= nextReveal)
            {
                nextReveal = now + revealInterval;
                if (IsSpawned)
                {
                    foreach (var participant in NetPlayer.All)
                        if (participant && participant.IsSpawned && participant.gameObject.scene == gameObject.scene)
                            RevealAt(participant.transform.position);
                }
                else if (offlinePlayer) RevealAt(offlinePlayer.position);
                if (IsSpawned) SyncCircles();
                if (IsSpawned && revealedWords.Count == Exploration.Words.Length)
                    for (int i = 0; i < revealedWords.Count; i++)
                        if (revealedWords[i] != Exploration.Words[i]) revealedWords[i] = Exploration.Words[i];
            }
            if (dirty && now >= nextSave) { nextSave = now + saveInterval; SaveNow(); }
        }
        public void SetReading(bool value, bool immediate = false)
        {
            var player = LocalPlayer;
            int floor = 0;
            if (player)
            {
                var view = player.GetComponent<PlayerMapView>();
                floor = view ? view.SelectedFloor : Mathf.Max(0, definition.FloorAt(player.position.y));
                EnsureReadingPresentation(player).SetReading(this, value, immediate, floor);
            }
            if (IsSpawned && NetworkManager && NetworkManager.IsListening && !NetworkManager.ShutdownInProgress)
                SubmitReadingRpc(value, immediate, floor);
        }
        public static MapReadingPresentation EnsureReadingPresentation(Transform player)
        {
            var presentation = player.GetComponent<MapReadingPresentation>();
            return presentation ? presentation : player.gameObject.AddComponent<MapReadingPresentation>();
        }
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitReadingRpc(bool value, bool immediate, int floor, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!NetworkManager.ConnectedClients.TryGetValue(sender, out var client) || !client.PlayerObject ||
                client.PlayerObject.gameObject.scene != gameObject.scene) return;
            if (value && (!CanRead(client.PlayerObject.transform) || floor < 0 || floor >= definition.Floors.Length)) return;
            int index = ReadingIndex(sender);
            uint revision = index < 0 ? 1u : unchecked(readingPlayers[index].Revision + 1u);
            var state = new MapReadingState(sender, value, immediate, floor, revision);
            if (index < 0) readingPlayers.Add(state);
            else if (!readingPlayers[index].Equals(state)) readingPlayers[index] = state;
        }
        private static bool CanRead(Transform player)
        {
            var ragdoll = player.GetComponent<DarkFantasy.Locomotion.ZombieRagdoll>();
            var net = player.GetComponent<NetPlayer>();
            return !(ragdoll && (ragdoll.Dead || ragdoll.KnockedDown || ragdoll.Rising)) &&
                !(net && net.IsSpawned && net.Caught);
        }
        private int ReadingIndex(ulong author)
        {
            for (int i = 0; i < readingPlayers.Count; i++) if (readingPlayers[i].Author == author) return i;
            return -1;
        }
        private void UpdateReadingPresentations()
        {
            if (!IsSpawned) return;
            if (IsServer)
                for (int i = readingPlayers.Count - 1; i >= 0; i--)
                {
                    var state = readingPlayers[i];
                    if (!NetworkManager.ConnectedClients.TryGetValue(state.Author, out var client) ||
                        !client.PlayerObject || client.PlayerObject.gameObject.scene != gameObject.scene) readingPlayers.RemoveAt(i);
                    else if (state.IsReading && !CanRead(client.PlayerObject.transform))
                        readingPlayers[i] = new MapReadingState(state.Author, false, true, state.Floor, unchecked(state.Revision + 1u));
                }
            foreach (var player in NetPlayer.All)
            {
                if (!player || !player.IsSpawned || player.IsOwner || player.gameObject.scene != gameObject.scene) continue;
                int index = ReadingIndex(player.OwnerClientId);
                bool active = index >= 0 && readingPlayers[index].IsReading;
                var state = index < 0 ? new MapReadingState(player.OwnerClientId, false, true, -1) : readingPlayers[index];
                var presentation = player.GetComponent<MapReadingPresentation>();
                if (active && !presentation) presentation = EnsureReadingPresentation(player.transform);
                // A newer world gesture may interrupt the pose before its close-state delta arrives.
                if (presentation) presentation.ApplyNetworkState(this, state);
            }
        }
        private void StopReadingPresentations()
        {
            if (offlinePlayer) offlinePlayer.GetComponent<MapReadingPresentation>()?.SetReading(this, false, true);
            foreach (var player in NetPlayer.All)
                if (player && player.gameObject.scene == gameObject.scene)
                    player.GetComponent<MapReadingPresentation>()?.SetReading(this, false, true);
        }
        public void RevealAt(Vector3 position)
        {
            if (!Authority || !EnsureModel()) return;
            dirty |= Exploration.Reveal(definition.FloorAt(position.y), new Vector2(position.x, position.z), revealRadius);
        }
        public bool RequestPing(int floor, Vector2 point)
        {
            if (!ValidPing(floor, point)) return false;
            if (IsSpawned) SubmitPingRpc(floor, point);
            else AcceptPing(0, floor, point);
            return true;
        }
        public bool ValidPing(int floor, Vector2 point) => definition != null && floor >= 0 && floor < definition.Floors.Length
            && MapExploration.Finite(point) && definition.WorldBounds.Contains(point);
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitPingRpc(int floor, Vector2 point, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (!NetworkManager.ConnectedClients.TryGetValue(sender, out var client) || client.PlayerObject == null
                || client.PlayerObject.gameObject.scene != gameObject.scene) return;
            AcceptPing(sender, floor, point);
        }
        private const float WorldPingDistance = 35f;

        public void RequestWorldPing(Vector3 origin, Vector3 direction)
        {
            if (IsSpawned) SubmitWorldPingRpc(origin,direction);
            else if (LocalPlayer) AcceptWorldPing(0,LocalPlayer,origin,direction);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SubmitWorldPingRpc(Vector3 origin, Vector3 direction, RpcParams rpc = default)
        {
            ulong sender = rpc.Receive.SenderClientId;
            if (NetworkManager.ConnectedClients.TryGetValue(sender,out var client) && client.PlayerObject &&
                client.PlayerObject.gameObject.scene == gameObject.scene)
                AcceptWorldPing(sender,client.PlayerObject.transform,origin,direction);
        }

        private void AcceptWorldPing(ulong sender, Transform player, Vector3 origin, Vector3 direction)
        {
            if (!Authority || !Finite3(origin) || !Finite3(direction) ||
                (origin-player.position).sqrMagnitude > 9f || direction.sqrMagnitude < .9f || direction.sqrMagnitude > 1.1f) return;
            RaycastHit nearest = default;
            float distance = WorldPingDistance;
            foreach (var hit in Physics.RaycastAll(origin,direction.normalized,WorldPingDistance,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= distance || hit.collider.transform.IsChildOf(player) ||
                    hit.collider.gameObject.scene != gameObject.scene) continue;
                nearest = hit;
                distance = hit.distance;
            }
            if (!nearest.collider) return;
            Vector3 world = nearest.point;
            var point = new Vector2(world.x,world.z);
            int floor = definition.FloorAt(world.y);
            var item = nearest.collider.GetComponentInParent<DarkFantasy.Items.HeldItem>();
            var prop = nearest.collider.GetComponentInParent<MapPingTarget>();
            Transform target = item ? item.transform : prop ? prop.transform : null;
            var networkTarget = target ? target.GetComponent<NetworkObject>() : null;
            if (IsSpawned && (!networkTarget || !networkTarget.IsSpawned)) target = null;
            if (!TryAcceptPing(sender,floor,point)) return;
            if (IsSpawned)
                ReceivePingRpc(sender,floor,point,world,nearest.normal,target != null,target ? new NetworkObjectReference(networkTarget) : default);
            else AddPing(sender,floor,point,world,nearest.normal,target,target != null);
        }

        private static bool Finite3(Vector3 v) => float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        private bool TryAcceptPing(ulong sender, int floor, Vector2 point)
        {
            if (!Authority || !ValidPing(floor,point)) return false;
            double now = Time.unscaledTimeAsDouble;
            if (nextPing.TryGetValue(sender,out double next) && now < next) return false;
            nextPing[sender] = now + pingInterval;
            return true;
        }

        private void AcceptPing(ulong sender, int floor, Vector2 point)
        {
            if (!TryAcceptPing(sender,floor,point)) return;
            if (IsSpawned) ReceivePingRpc(sender,floor,point,default,default,false,default);
            else AddPing(sender,floor,point,default,default,null,false);
        }

        [Rpc(SendTo.Everyone)]
        private void ReceivePingRpc(ulong sender, int floor, Vector2 point, Vector3 world, Vector3 normal,
            bool isObject, NetworkObjectReference reference)
        {
            Transform target = isObject && reference.TryGet(out var obj,NetworkManager) ? obj.transform : null;
            AddPing(sender,floor,point,world,normal,target,isObject);
        }

        private void AddPing(ulong sender, int floor, Vector2 point, Vector3 world, Vector3 normal, Transform target, bool isObject)
        {
            if (!ValidPing(floor,point)) return;
            while (pings.Count >= Mathf.Max(1,maximumPings)) pings.RemoveAt(0);
            var ping = new Ping(sender,floor,point,Time.unscaledTimeAsDouble+pingLifetime,world,normal,target,isObject);
            pings.Add(ping);
            if (ping.IsWorld)
            {
                if (!IsSpawned) MapPingGesture.Play(LocalPlayer,world);
                else
                    foreach (var player in NetPlayer.All)
                        if (player && player.IsSpawned && player.OwnerClientId == sender && player.gameObject.scene == gameObject.scene)
                        {
                            MapPingGesture.Play(player.transform,world);
                            break;
                        }
            }
            PingReceived?.Invoke(ping);
        }
        public void SaveNow()
        {
            if (!saveAuthority || Exploration == null || !dirty) return;
            try
            {
                string path = SavePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path + ".tmp", Exploration.ToJson());
                if (File.Exists(path)) File.Replace(path + ".tmp", path, null);
                else File.Move(path + ".tmp", path);
                dirty = false;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { Debug.LogWarning("[DarkFantasy] Map save failed: " + e.Message, this); }
        }
        private void Load()
        {
            try
            {
                if (File.Exists(SavePath) && !Exploration.TryLoad(File.ReadAllText(SavePath)))
                    Debug.LogWarning("[DarkFantasy] Map save incompatible; starting an unexplored map.", this);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { Debug.LogWarning("[DarkFantasy] Map load failed: " + e.Message, this); }
        }
        private void OnApplicationPause(bool paused) { if (paused) SaveNow(); }
        private void OnApplicationQuit() { SaveNow(); }
        public override void OnDestroy() { StopReadingPresentations(); SaveNow(); base.OnDestroy(); }
    }
}
