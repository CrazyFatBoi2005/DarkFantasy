using Bindings=DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Skeleton
{
    public struct SkeletonGaze : INetworkSerializable, IEquatable<SkeletonGaze>
    {
        public ulong Player;
        public uint SkullRevision;
        public float Yaw, Pitch;
        public bool Connected;
        public bool Equals(SkeletonGaze other) => Player == other.Player && SkullRevision == other.SkullRevision
            && Yaw.Equals(other.Yaw) && Pitch.Equals(other.Pitch) && Connected == other.Connected;
        public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
        {
            s.SerializeValue(ref Player); s.SerializeValue(ref SkullRevision); s.SerializeValue(ref Yaw);
            s.SerializeValue(ref Pitch); s.SerializeValue(ref Connected);
        }
    }

    [DefaultExecutionOrder(-200)]
    public sealed class SkeletonControlRouter : NetworkBehaviour
    {
        [SerializeField, Min(.02f), Tooltip("Interval between independent world-space gaze updates.")]
        private float gazeInterval = .05f;
        private NetworkList<SkeletonGaze> gazes;
        private SkeletonWorld world;
        private readonly Dictionary<ulong, SkeletonGaze> localGazes = new();
        private readonly Dictionary<ulong, ulong> participantClients = new();
        private readonly Dictionary<ulong, SkeletonRouteStamp> previousStamps = new();
        private readonly Dictionary<ulong, bool> previousEligibility = new();
        private readonly HashSet<ulong> releaseRequired = new();
        private float nextGaze;
        private void Awake() { world = GetComponent<SkeletonWorld>(); gazes = new NetworkList<SkeletonGaze>(); }
        public override void OnNetworkSpawn()
        {
            if (IsServer) { gazes.Clear(); participantClients.Clear(); NetworkManager.OnClientDisconnectCallback += Disconnect; }
        }
        public override void OnNetworkDespawn()
        {
            if (NetworkManager) NetworkManager.OnClientDisconnectCallback -= Disconnect;
            foreach (var body in world.Bodies) ResetInput(body);
            previousStamps.Clear(); previousEligibility.Clear(); localGazes.Clear(); releaseRequired.Clear(); participantClients.Clear();
            if (IsServer) gazes.Clear();
        }
        private void Disconnect(ulong client)
        {
            for (int i = 0; i < gazes.Count; i++)
            {
                var body = world.Body(gazes[i].Player);
                if (!body || !participantClients.TryGetValue(body.BodyId, out ulong participant) || participant != client) continue;
                var gaze = gazes[i]; gaze.Connected = false; gazes[i] = gaze;
            }
        }
        // Explicit reconnect assignment; do not mistake NGO returning an orphan to the host for a new player.
        public void BindParticipant(SkeletonBody body)
        {
            if (IsServer && body && body.IsSpawned) participantClients[body.BodyId] = body.OwnerClientId;
        }
        private int Index(ulong player)
        {
            for (int i = 0; i < gazes.Count; i++) if (gazes[i].Player == player) return i;
            return -1;
        }
        private bool Connected(ulong player)
        {
            if (!world.Online) return world.Body(player);
            int index = Index(player); return index >= 0 && gazes[index].Connected;
        }
        public SkeletonControlRoute Route(SkeletonBody body)
        {
            var skull = world.Part(body.BodyId * 3);
            var resident = world.Installed(body.BodyId, SkeletonSlot.Skull);
            ulong reference = resident ? resident.Id / 3 : 0;
            return SkeletonControlRoute.Resolve(body.BodyId, skull ? skull.Location : PartLocation.World,
                skull ? skull.Target : 0, reference, Connected(body.BodyId), Connected(reference));
        }
        public SkeletonRouteStamp Stamp(ulong player)
        {
            var skull = world.Part(player * 3); var resident = world.Installed(player, SkeletonSlot.Skull);
            return new SkeletonRouteStamp { OwnSkullRevision = skull ? skull.Revision : 0,
                ResidentSkull = resident ? resident.Id : 0, ResidentSkullRevision = resident ? resident.Revision : 0 };
        }
        public static SkeletonRouteStamp CurrentStamp(Component component)
        {
            var body = component.GetComponent<SkeletonBody>();
            return body && body.Controls ? body.Controls.Stamp(body.BodyId) : default;
        }
        public static bool ValidateRequest(Component component, SkeletonRouteStamp stamp)
        {
            var body = component.GetComponent<SkeletonBody>();
            return !body || !body.Controls || (body.Controls.CanAct(body) && body.Controls.Stamp(body.BodyId).Equals(stamp));
        }
        public bool CanAct(SkeletonBody body) => body && Route(body).CanAct && !body.Blocked
            && !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(body);
        public bool InputEnabled(SkeletonBody body) => body.Local && CanAct(body) && !releaseRequired.Contains(body.BodyId)
            && DarkFantasy.UI.GameplayCursor.Locked && Time.timeScale > 0f;
        public Quaternion ReferenceRotation(SkeletonBody body)
        {
            ulong player = Route(body).ReferencePlayer;
            var reference = world.Body(player);
            if (reference && reference.Local) return reference.SkullLook;
            if (!world.Online && localGazes.TryGetValue(player, out var local)) return Quaternion.Euler(local.Pitch, local.Yaw, 0f);
            int index = Index(player);
            return index >= 0 ? Quaternion.Euler(gazes[index].Pitch, gazes[index].Yaw, 0f) : body.transform.rotation;
        }
        public void SelectionChanged()
        {
            foreach (var body in world.Bodies) { ResetInput(body); releaseRequired.Add(body.BodyId); }
        }
        private static void ResetInput(SkeletonBody body)
        {
            if (!body) return;
            body.GetComponent<PlayerBodyMover>()?.ResetMotionAfterRecovery();
            body.GetComponent<ItemHands>()?.CancelForEventFocus();
            body.GetComponent<DarkFantasy.ArtifactInput>()?.CancelForControlRoute();
            body.GetComponent<DarkFantasy.Equipment.PlayerEquipmentPanel>()?.CloseForMenu();
            body.GetComponent<DarkFantasy.Stealth.StealthTarget>()?.SetSneakIntent(false);
        }
        private static bool KeysReleased()
        {
            var k = Keyboard.current; var m = Mouse.current;
            return (k == null || !k.anyKey.isPressed) && (m == null || (!m.leftButton.isPressed && !m.rightButton.isPressed));
        }
        private void Update()
        {
            if (world.Online && !IsSpawned) return;
            if (IsServer)
                foreach (var body in world.Bodies)
                {
                    if (!participantClients.ContainsKey(body.BodyId)) participantClients.Add(body.BodyId, body.OwnerClientId);
                    bool connected = NetworkManager.ConnectedClients.ContainsKey(participantClients[body.BodyId]);
                    int index = Index(body.BodyId);
                    var gaze = index >= 0 ? gazes[index] : new SkeletonGaze { Player = body.BodyId,
                        Yaw = body.transform.eulerAngles.y };
                    if (index < 0 || gaze.Connected != connected)
                    { gaze.Connected = connected; if (index < 0) gazes.Add(gaze); else gazes[index] = gaze; }
                }
            foreach (var body in world.Bodies)
            {
                if (!body.Local) continue;
                var stamp = Stamp(body.BodyId); bool eligible = CanAct(body);
                if (!previousStamps.TryGetValue(body.BodyId, out var previous) || !previous.Equals(stamp)
                    || !previousEligibility.TryGetValue(body.BodyId, out bool oldEligibility) || oldEligibility != eligible)
                {
                    ResetInput(body); releaseRequired.Add(body.BodyId);
                    previousStamps[body.BodyId] = stamp; previousEligibility[body.BodyId] = eligible;
                }
                if (KeysReleased()) releaseRequired.Remove(body.BodyId);
                if (Keyboard.current != null && Keyboard.current[Bindings.KeyFor(Bindings.Action.DetachSkull,Key.R)].wasPressedThisFrame
                    && DarkFantasy.UI.GameplayCursor.Locked && !DarkFantasy.EventFocus.PlayerActionLocks.Blocks(body))
                    { ResetInput(body); releaseRequired.Add(body.BodyId); world.ReleaseOwnSkull(body.BodyId); }
            }
        }
        private void LateUpdate()
        {
            if ((world.Online && !IsSpawned) || Time.unscaledTime < nextGaze) return;
            nextGaze = Time.unscaledTime + gazeInterval;
            foreach (var body in world.Bodies)
            {
                if (!body.Local) continue;
                var skull = world.Part(body.BodyId * 3); if (!skull) continue;
                var angles = body.SkullLook.eulerAngles;
                var gaze = new SkeletonGaze { Player = body.BodyId, SkullRevision = skull.Revision,
                    Yaw = angles.y, Pitch = Mathf.DeltaAngle(0f, angles.x), Connected = true };
                if (world.Authority) AcceptGaze(gaze, world.Online ? NetworkManager.LocalClientId : 0);
                else GazeRpc(gaze);
            }
        }
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void GazeRpc(SkeletonGaze gaze, RpcParams rpc = default) => AcceptGaze(gaze, rpc.Receive.SenderClientId);
        private void AcceptGaze(SkeletonGaze gaze, ulong sender)
        {
            var owner = world.Body(gaze.Player); var skull = world.Part(gaze.Player * 3);
            if (!owner || !skull || (world.Online && (owner.OwnerClientId != sender || !participantClients.TryGetValue(gaze.Player, out ulong participant)
                    || participant != sender || !NetworkManager.ConnectedClients.ContainsKey(sender))) || skull.Revision != gaze.SkullRevision
                || !float.IsFinite(gaze.Yaw) || !float.IsFinite(gaze.Pitch)) return;
            gaze.Yaw = Mathf.Repeat(gaze.Yaw, 360f); gaze.Pitch = Mathf.Clamp(gaze.Pitch, -75f, 75f); gaze.Connected = true;
            if (!world.Online) { localGazes[gaze.Player] = gaze; return; }
            int index = Index(gaze.Player); if (index < 0) gazes.Add(gaze); else gazes[index] = gaze;
        }
        private DarkFantasy.UI.UiOverlaySurface status;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(world==null){status?.Hide();return;}
            status??=new DarkFantasy.UI.UiOverlaySurface("Foreign body controls",45);
            status.Begin(1);
            foreach(var body in world.Bodies)
            {
                if(!body.Local)continue;
                var route=Route(body);if(!route.IsForeign)continue;
                string viewed=world.Body(route.CameraBody)?world.Body(route.CameraBody).name:"—";
                string key=Bindings.Name(Bindings.KeyFor(Bindings.Action.DetachSkull,Key.R));
                status.Label("Route",new Rect(15,100,620,90),DarkFantasy.UI.UiLanguage.Text("Чужое тело: ","Foreign body: ")+viewed+"\n"
                    +DarkFantasy.UI.UiLanguage.Text("Ввод → ","Input → ")+body.name+DarkFantasy.UI.UiLanguage.Text("; взгляд → игрок ","; gaze → player ")+route.ReferencePlayer+"\n"
                    +key+DarkFantasy.UI.UiLanguage.Text(" — отсоединить свою голову."," — detach your skull."),"Body18");
            }
            status.End();
        }
        private void OnDisable(){status?.Dispose();status=null;}
    }
}
