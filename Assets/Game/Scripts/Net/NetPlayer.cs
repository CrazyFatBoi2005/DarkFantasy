using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using UHPA.Gait;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Net
{
    public enum PlayerRole : byte
    {
        Survivor = 0,
        Monster = 1,
    }

    public struct NetworkMantle : INetworkSerializeByMemcpy
    {
        public UHPAMantlePlan Plan;
        public double Started;

        // Let the final contact reach the solver before its release, even if the observer skipped a frame.
        private const double FinishWindow = .05;

        public UHPAMantleCommand Sample(double time)
        {
            double elapsed = time - Started;
            if (Plan.Valid != 1 || !(Plan.Duration > 0f && Plan.Duration < 30f) ||
                !(elapsed >= 0 && elapsed < Plan.Duration + FinishWindow) || (uint)Plan.ReferencePoses.Length > 32)
                return default;
            return new UHPAMantleCommand { Active = 1, Time = Mathf.Clamp01((float)(elapsed / Plan.Duration)), Plan = Plan };
        }
    }

    /// <summary>
    /// The one thing that turns the existing single-player player body into a networked one.
    /// It does exactly two jobs:
    ///
    /// 1. Owner gating. Every component that reads the local keyboard or renders the local view
    ///    is switched off on the copies of this body that live on other machines. What stays on is
    ///    the visual half — <see cref="ProceduralRig"/> and its springs — driven by
    ///    <see cref="RemoteLocomotionSource"/> off the replicated transform, so a remote zombie
    ///    walks with the same gait as a local one. Crawl and mantle need explicit state.
    ///
    /// 2. Role look. The monster has to be readable across a dark corridor at a glance, so it is
    ///    scaled up and carries a red lantern; survivors get a weak warm one. That is deliberately
    ///    crude — it is signage for a playtest, not art (see design/README on obvious hints).
    ///
    /// Role is a NetworkVariable written by the server only: whoever assigns roles
    /// (<see cref="MazeGame"/>) is the single authority, and a late joiner picks the value up on
    /// spawn without a handshake.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NetPlayer : NetworkBehaviour
    {
        /// <summary>The body this machine drives. Null until the local player spawns.</summary>
        public static NetPlayer Local { get; private set; }

        /// <summary>
        /// Every spawned body, on every machine. A registry rather than
        /// <c>NetworkManager.ConnectedClientsList</c> because that list is server-only — a client
        /// reading it to draw its own HUD gets an empty round forever.
        /// </summary>
        public static readonly System.Collections.Generic.List<NetPlayer> All =
            new System.Collections.Generic.List<NetPlayer>();

        [Header("Monster look")]
        [SerializeField] private float monsterScale = 1.55f;
        [SerializeField] private Color monsterLight = new Color(1f, 0.11f, 0.05f);
        [SerializeField] private float monsterLightRange = 18f;
        [SerializeField] private float monsterLightIntensity = 7f;

        [Header("Survivor look")]
        [SerializeField] private Color survivorLight = new Color(1f, 0.62f, 0.3f);
        [SerializeField] private float survivorLightRange = 6f;
        [SerializeField] private float survivorLightIntensity = 1.4f;

        /// <summary>Where the lantern hangs, in body-local metres before the monster rescale.</summary>
        [SerializeField] private Vector3 lanternOffset = new Vector3(0.35f, 1.35f, 0.25f);

        private readonly NetworkVariable<PlayerRole> role =
            new NetworkVariable<PlayerRole>(PlayerRole.Survivor,
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Survivor only: the monster reached them. Frozen bodies stay in the world as a
        /// marker so the others can see how the round is going.</summary>
        private readonly NetworkVariable<bool> caught =
            new NetworkVariable<bool>(false,
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        /// <summary>Survivor only: reached the exit.</summary>
        private readonly NetworkVariable<bool> escaped =
            new NetworkVariable<bool>(false,
                NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private readonly NetworkVariable<bool> crawling = new(false,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<NetworkMantle> mantle = new(default,
            NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString64Bytes> voiceRoom = new();
        private static FixedString64Bytes serverVoiceRoom;
        private float previousMantleTime = -1f;

        internal bool Crawling => crawling.Value;
        internal UHPAMantleCommand RemoteMantle => mantle.Value.Sample(NetworkManager.ServerTime.Time);
        internal string VoiceRoom => voiceRoom.Value.ToString();

        internal void PublishMantle(in UHPAMantleCommand command)
        {
            if (!IsSpawned || !IsOwner) return;
            if (command.Active != 0)
            {
                // Send the ledge plan once; sample its clock against the same server timeline as the root.
                if (previousMantleTime < 0 || command.Time < previousMantleTime)
                    mantle.Value = new NetworkMantle { Plan = command.Plan,
                        Started = NetworkManager.LocalTime.Time - command.Time * command.Plan.Duration };
                previousMantleTime = command.Time;
            }
            else if (previousMantleTime >= 0)
            {
                if (previousMantleTime < 1f) mantle.Value = default;
                previousMantleTime = -1f;
            }
        }

        private static void ClearVoiceRoom(bool _) => serverVoiceRoom = default;

        private void LateUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            crawling.Value = stealth != null && (stealth.SneakRequested || stealth.WantsToCrawl)
                && DarkFantasy.Stealth.StealthTarget.CanCrawl(stealth.OccupiedHands);
        }

        private DarkFantasy.Stealth.StealthTarget stealth;
        private CharacterController body;
        private PlayerBodyMover mover;
        private RemoteLocomotionSource remoteSource;
        private ProceduralRig rig;
        private Light lantern;
        private Vector3 restScale = Vector3.one;

        public PlayerRole Role => role.Value;
        public bool IsMonster => role.Value == PlayerRole.Monster;
        public bool Caught => caught.Value;
        public bool Escaped => escaped.Value;

        /// <summary>Still in the chase: a survivor who is neither caught nor out.</summary>
        public bool IsRunning => !IsMonster && !caught.Value && !escaped.Value;

        /// <summary>Fast play mode is on in this project — statics survive leaving Play. See AGENTS.md.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            All.Clear();
            Local = null;
            serverVoiceRoom = default;
        }

        private void Awake()
        {
            body = GetComponent<CharacterController>();
            mover = GetComponent<PlayerBodyMover>();
            rig = GetComponent<ProceduralRig>();
            stealth = GetComponent<DarkFantasy.Stealth.StealthTarget>();
            remoteSource = GetComponent<RemoteLocomotionSource>();
            if (remoteSource == null) remoteSource = gameObject.AddComponent<RemoteLocomotionSource>();
            remoteSource.enabled = false;
            restScale = transform.localScale;
        }

        public override void OnNetworkSpawn()
        {
            // A designer may keep a standalone preview body in PortalFloor. NGO also
            // spawns scene objects: that body must never compete with session players.
            if (NetworkObject.IsSceneObject == true && !NetworkObject.IsPlayerObject &&
                gameObject.scene.name == PortalSessionFlow.HubScene)
            {
                gameObject.SetActive(false);
                return;
            }
            if (IsOwner)
            {
                Local = this;
                // Inspector telemetry belongs to the standalone movement lab, not the player HUD.
                if (mover != null) mover.HideDebugOverlay();
            }
            if (!All.Contains(this)) All.Add(this);
            if (IsServer && NetworkObject.IsPlayerObject)
            {
                if (serverVoiceRoom.IsEmpty)
                {
                    serverVoiceRoom = new FixedString64Bytes(System.Guid.NewGuid().ToString("N"));
                    NetworkManager.OnServerStopped -= ClearVoiceRoom;
                    NetworkManager.OnServerStopped += ClearVoiceRoom;
                }
                voiceRoom.Value = serverVoiceRoom;
            }

            ApplyOwnership();

            role.OnValueChanged += OnRoleChanged;
            caught.OnValueChanged += OnCaughtChanged;
            ApplyRole(role.Value);
            ApplyCaught(caught.Value);
        }

        public override void OnNetworkDespawn()
        {
            artifactActionGate.Clear(); artifactFocusTarget = null;
            GetComponent<DarkFantasy.EventFocus.EventFocusPlayer>()?.Cancel();
            role.OnValueChanged -= OnRoleChanged;
            caught.OnValueChanged -= OnCaughtChanged;
            previousMantleTime = -1f;
            All.Remove(this);
            if (Local == this) Local = null;
        }

        private readonly DarkFantasy.ArtifactActionGate artifactActionGate = new DarkFantasy.ArtifactActionGate();
        private NetworkObject artifactFocusTarget;
        public bool ArtifactActionsBlocked => IsServer && artifactFocusTarget && artifactFocusTarget.IsSpawned
            && artifactActionGate.Blocked(Time.realtimeSinceStartupAsDouble);

        public void BeginEventFocus(string eventId, NetworkObject target, float speed, float timeout)
        {
            if (!IsServer || !IsSpawned || target == null || !target.IsSpawned) return;
            if (!artifactActionGate.Begin(eventId, Time.realtimeSinceStartupAsDouble, timeout)) return;
            artifactFocusTarget = target;
            BeginEventFocusRpc(eventId, new NetworkObjectReference(target), speed, timeout,
                RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }

        public void CompleteEventFocus(string eventId)
        {
            if (IsServer) artifactActionGate.Complete(eventId);
            if (IsServer && IsSpawned)
                CompleteEventFocusRpc(eventId, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void BeginEventFocusRpc(string eventId, NetworkObjectReference target, float speed, float timeout, RpcParams rpc)
        {
            if (!IsOwner || rpc.Receive.SenderClientId != Unity.Netcode.NetworkManager.ServerClientId
                || !target.TryGet(out var resolved)) return;
            var focus = GetComponent<DarkFantasy.EventFocus.EventFocusPlayer>();
            if (focus == null) focus = gameObject.AddComponent<DarkFantasy.EventFocus.EventFocusPlayer>();
            focus.Begin(eventId, resolved.transform, resolved.transform.position, speed, timeout);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CompleteEventFocusRpc(string eventId, RpcParams rpc)
        {
            if (IsOwner && rpc.Receive.SenderClientId == Unity.Netcode.NetworkManager.ServerClientId)
                GetComponent<DarkFantasy.EventFocus.EventFocusPlayer>()?.Complete(eventId);
        }

        // ---------------------------------------------------------------- server commands

        /// <summary>Server only.</summary>
        public void SetRole(PlayerRole value)
        {
            if (!IsServer) return;
            role.Value = value;
        }

        /// <summary>Server only.</summary>
        public void SetCaught(bool value)
        {
            if (!IsServer) return;
            caught.Value = value;
        }

        /// <summary>Server only.</summary>
        public void SetEscaped(bool value)
        {
            if (!IsServer) return;
            escaped.Value = value;
        }

        /// <summary>
        /// Server only. Puts the body somewhere and tells the owner to do the same: a
        /// CharacterController refuses to be moved by a transform write while it is enabled, and
        /// the owner's own copy is the authority over its position, so a server-side teleport
        /// alone snaps straight back on the next replication tick.
        /// </summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (!IsServer) return;
            PlaceLocally(position, rotation);
            if (!IsOwner) TeleportRpc(position, rotation, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void TeleportRpc(Vector3 position, Quaternion rotation, RpcParams _)
        {
            PlaceLocally(position, rotation);
        }

        private void PlaceLocally(Vector3 position, Quaternion rotation)
        {
            bool had = body != null && body.enabled;
            if (had) body.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            var sync = GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (sync && sync.IsSpawned && sync.CanCommitToTransform)
                sync.Teleport(position, rotation, transform.localScale);
            if (had) body.enabled = true;
        }

        internal void ReportDangerousFall(Vector3 velocity)
        {
            if (!IsSpawned || !IsOwner) return;
            if (IsServer) AcceptDangerousFall(velocity, transform.position);
            else RequestDangerousFallRpc(velocity, transform.position);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void RequestDangerousFallRpc(Vector3 velocity, Vector3 observedPosition)
            => AcceptDangerousFall(velocity, observedPosition);

        private void AcceptDangerousFall(Vector3 velocity, Vector3 observedPosition)
        {
            // Ordinary motion is owner-driven; the server accepts the hand-off only for this
            // player's current fall, near its replicated pose, never for another actor.
            float error = (transform.position - observedPosition).sqrMagnitude;
            if (!IsServer || Caught || Escaped || !float.IsFinite(error) || error > 36f ||
                !TryGetComponent<PlayerRagdoll>(out var ragdoll) || !ragdoll.CanBeginFall(velocity)) return;
            BeginDangerousFallRpc(velocity);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void BeginDangerousFallRpc(Vector3 velocity)
            => GetComponent<PlayerRagdoll>()?.BeginFall(velocity);

        internal void ConfirmFallRecovery(Vector3 placement)
        {
            if (IsSpawned && IsServer) RecoverDangerousFallRpc(placement);
        }

        [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
        private void RecoverDangerousFallRpc(Vector3 placement)
            => GetComponent<PlayerRagdoll>()?.BeginFallRecovery(placement);

        /// <summary>Projectiles are currently local props; replicate accepted target impacts.</summary>
        public void ReportStoneImpact(Vector3 velocity, Vector3 point, bool head)
        {
            if (!IsSpawned) return;
            if (IsServer) AcceptStoneImpact(velocity, point, head);
            else RequestStoneImpactRpc(velocity, point, head);
        }

        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void RequestStoneImpactRpc(Vector3 velocity, Vector3 point, bool head)
            => AcceptStoneImpact(velocity, point, head);

        private void AcceptStoneImpact(Vector3 velocity, Vector3 point, bool head)
        {
            if (!IsServer) return;
            float speedSquared = velocity.sqrMagnitude;
            float contactDistance = (point - transform.position).sqrMagnitude;
            if (float.IsNaN(speedSquared) || float.IsInfinity(speedSquared) || speedSquared < 1f
                || speedSquared > 10000f || float.IsNaN(contactDistance) || contactDistance > 25f) return;
            var receiver = GetComponent<PlayerImpactReceiver>();
            if (receiver == null || receiver.Ragdoll == null || receiver.Ragdoll.Dead) return;
            ApplyStoneImpactRpc(velocity, head && receiver.IsHeadContact(point, .12f));
        }

        [Rpc(SendTo.Everyone)]
        private void ApplyStoneImpactRpc(Vector3 velocity, bool head)
        {
            var receiver = GetComponent<PlayerImpactReceiver>();
            if (receiver != null) receiver.ApplyStoneHit(velocity, head);
        }

        // ---------------------------------------------------------------- ownership

        /// <summary>
        /// Everything that reads input or draws the local view belongs to the owner alone. The list
        /// is explicit rather than a blanket "disable all MonoBehaviours": ProceduralRig, the
        /// springs and the ragdoll must keep running on every copy or remote players stand
        /// perfectly still in their spawn pose.
        /// </summary>
        private void ApplyOwnership()
        {
            bool owner = IsOwner;

            SetEnabled(GetComponent<PlayerBodyMover>(), owner);
            // The head camera lives on the Camera child, not the root — belt and braces next to the
            // GameObject.SetActive below, so it stays off even if that child is ever re-parented.
            SetEnabled(GetComponentInChildren<PlayerHeadCamera>(true), owner);
            SetEnabled(GetComponent<HeadYawLook>(), owner);
            SetEnabled(GetComponent<ItemHands>(), owner);

            // The classic self-head-hide: shrinking the skull is correct for the eye riding inside
            // it and catastrophic for everyone else, who would watch a headless zombie. Owner only —
            // and the scale never crosses the wire, it is a local render trick on both sides.
            SetEnabled(GetComponent<HeadSelfHide>(), owner);

            foreach (var camera in GetComponentsInChildren<Camera>(true))
            {
                camera.gameObject.SetActive(owner);
            }

            var listener = GetComponentInChildren<AudioListener>(true);
            if (listener != null) listener.enabled = owner;

            if (owner)
            {
                remoteSource.enabled = false;
                if (rig != null && mover != null) rig.SetSource(mover);
                return;
            }

            // Remote: hand the rig a source it can actually read. Numbers come off the mover's own
            // serialized tuning so the gait matches what the owner sees, not a second set of
            // defaults nobody edits.
            if (mover != null) remoteSource.Configure(mover.Wrongness, mover.TakeoffSpeed, mover.TerminalSpeed);
            remoteSource.enabled = true;
            if (rig != null) rig.SetSource(remoteSource);
        }

        private static void SetEnabled(MonoBehaviour behaviour, bool value)
        {
            if (behaviour != null) behaviour.enabled = value;
        }

        // ---------------------------------------------------------------- look

        private void OnRoleChanged(PlayerRole _, PlayerRole value) => ApplyRole(value);

        private void OnCaughtChanged(bool _, bool value) => ApplyCaught(value);

        private void ApplyRole(PlayerRole value)
        {
            bool monster = value == PlayerRole.Monster;
            transform.localScale = monster ? restScale * monsterScale : restScale;

            if (lantern == null)
            {
                var go = new GameObject("Lantern");
                go.transform.SetParent(transform, false);
                lantern = go.AddComponent<Light>();
                lantern.type = LightType.Point;
                lantern.shadows = LightShadows.None;
            }

            lantern.transform.localPosition = lanternOffset;
            lantern.color = monster ? monsterLight : survivorLight;
            lantern.range = monster ? monsterLightRange : survivorLightRange;
            lantern.intensity = monster ? monsterLightIntensity : survivorLightIntensity;

            TintHeldTorch(monster);
        }

        /// <summary>
        /// The torch already in the zombie's hand goes red on the monster. It is the thing everyone
        /// actually sees coming down a corridor — the body reads as a silhouette at that distance,
        /// the light does not — so the role has to be readable off the light first and the size
        /// second. Ordinary survivors keep the warm one.
        /// </summary>
        private void TintHeldTorch(bool monster)
        {
            foreach (var light in GetComponentsInChildren<Light>(true))
            {
                if (light == lantern) continue;
                light.color = monster ? monsterLight : survivorLight;
            }
        }

        private void ApplyCaught(bool value)
        {
            // Caught survivors stop moving but stay lit and visible — a body standing in the
            // corridor is the clearest signal the others get that the round is turning.
            bool frozen = value && !IsMonster;
            if (IsOwner)
            {
                var ragdoll = GetComponent<PlayerRagdoll>();
                SetEnabled(mover, !frozen && (ragdoll == null || !ragdoll.Dead));
            }
            if (lantern != null) lantern.intensity = frozen
                ? survivorLightIntensity * 0.25f
                : (IsMonster ? monsterLightIntensity : survivorLightIntensity);
        }
    }
}
