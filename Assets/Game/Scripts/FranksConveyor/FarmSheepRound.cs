using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.Interaction;
using DarkFantasy.Locomotion;
using DarkFantasy.Map;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.FranksConveyor
{
    [RequireComponent(typeof(NetworkObject))]
    [DefaultExecutionOrder(-210)]
    public sealed partial class FarmSheepRound : NetworkBehaviour
    {
        public const string FrankId = "farm-frank-intake";
        public const ulong Nobody = ulong.MaxValue;
        public enum Step : byte { Waiting, Inspecting, Leading, Delivered }
        public enum Command : byte { Inspect, Normal, Anomaly, Release, Cage, Tie }

        [SerializeField] private DialogueSource frank;
        [SerializeField] private Transform frankActor;
        [SerializeField] private Transform doorway;
        [SerializeField] private GameObject entrance;
        [SerializeField] private FarmSheepActor[] animals;
        [SerializeField] private Collider ground;
        [SerializeField] private BoxCollider healthyPen;
        [SerializeField] private Transform cage;
        [SerializeField] private Transform cageDoor;
        [SerializeField] private Transform cageSeat;
        [SerializeField, Min(1)] private float reach = 2.25f;
        private readonly NetworkVariable<byte> stage = new();
        private readonly NetworkList<SheepState> flock = new();
        private readonly NetworkList<int> cageOccupants = new();
        private readonly NetworkVariable<byte> savedCheckpoint = new(byte.MaxValue);
        private readonly HashSet<CharacterController> knownControllers = new();
        private readonly HashSet<ulong> throughDoor = new();
        private ulong[] party = Array.Empty<ulong>();
        private Camera localCamera;
        private IDisposable inspectionLock;
        private int localSheep = -1;
        private Vector2 angle;
        private float nextLook, hintUntil;
        private readonly HashSet<FarmSheepInspectionPose> presented = new();
        private string hint;
        private Vector3 frankStart;
        private Vector3[] sheepStarts;
        private Quaternion[] sheepRotations;
        private bool focusedSheep;
        private bool focusedLead;
        private bool focusedCage;
        private DoorInteract entranceDoor;
        internal ConveyorLevel CheckpointLevel { get; set; }
        public static FarmSheepRound Active { get; private set; }
        public Component AimedYardTarget { get; private set; }

        internal sealed class Checkpoint
        {
            internal byte Stage;
            internal float PastureGateAngle, HealthyGateAngle;
            internal int[] CageOccupants;
            internal ulong[] CoachedHealthy, CoachedAnomalous;
            internal Pose Frank;
            internal ulong[] Party;
            internal ulong[] ThroughDoor;
            internal SheepState[] Flock;
            internal Pose[] Animals;
        }

        internal Checkpoint CaptureCheckpoint()
        {
            if (!IsSpawned || !IsServer) return null;
            var state = new Checkpoint
            {
                Stage = stage.Value, PastureGateAngle = pastureGate ? pastureGate.CheckpointAngle : 0f,
                HealthyGateAngle = healthyGate ? healthyGate.CheckpointAngle : 0f, CageOccupants = new int[cageOccupants.Count],
                CoachedHealthy = new List<ulong>(coachedHealthy).ToArray(),
                CoachedAnomalous = new List<ulong>(coachedAnomalous).ToArray(),
                Party = (ulong[])party.Clone(),
                ThroughDoor = new List<ulong>(throughDoor).ToArray(),
                Frank = new Pose(frankActor.position, frankActor.rotation),
                Flock = new SheepState[flock.Count], Animals = new Pose[flock.Count]
            };
            for (int i = 0; i < flock.Count; i++)
            {
                state.Flock[i] = flock[i];
                var animal = animals[i].transform;
                state.Animals[i] = new Pose(animal.position, animal.rotation);
            }
            for (int i = 0; i < cageOccupants.Count; i++) state.CageOccupants[i] = cageOccupants[i];
            return state;
        }

        internal void RestoreCheckpoint(Checkpoint state)
        {
            if (!IsSpawned || !IsServer || state == null) return;
            stage.Value = state.Stage;
            if (pastureGate) pastureGate.RestoreAngle(state.PastureGateAngle);
            if (healthyGate) healthyGate.RestoreAngle(state.HealthyGateAngle);
            ResetCoaching(state.CoachedHealthy, state.CoachedAnomalous);
            for (int i = 0; i < state.CageOccupants.Length; i++) cageOccupants[i] = state.CageOccupants[i];
            party = (ulong[])state.Party.Clone();
            throughDoor.Clear();
            throughDoor.UnionWith(state.ThroughDoor);
            frankActor.SetPositionAndRotation(state.Frank.position, state.Frank.rotation);
            for (int i = 0; i < state.Flock.Length; i++)
            {
                var restored = state.Flock[i];
                restored.Coaching = false;
                restored.AwaitingCoaching = restored.Status == Step.Inspecting && BeginInspectionClock(restored.Owner, i);
                flock[i] = restored;
                if (restored.Status == Step.Leading) ShowDestinationHint(restored.Owner, animals[i].IsAnomalous);
                roam[i] = default;
                animals[i].StopFollowing();
                var pose = state.Animals[i];
                var sync = animals[i].GetComponent<Unity.Netcode.Components.NetworkTransform>();
                if (sync && sync.IsSpawned) sync.Teleport(pose.position, pose.rotation, animals[i].transform.localScale);
                else animals[i].transform.SetPositionAndRotation(pose.position, pose.rotation);
            }
        }

        internal void SendPartyFailure(double at)
        {
            if (IsSpawned && IsServer) PartyFailureRpc(at);
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void PartyFailureRpc(double at)
        {
            if (!CheckpointLevel) CheckpointLevel = FindFirstObjectByType<ConveyorLevel>();
            if (CheckpointLevel) CheckpointLevel.PlayPartyFailure(at, true);
        }

        internal void SendCheckpoint(FarmCheckpoint id, bool restore)
        {
            if (!IsSpawned || !IsServer) return;
            if (!restore) savedCheckpoint.Value = (byte)id;
            CheckpointRpc((byte)id, restore);
        }

        internal void BindCheckpointLevel(ConveyorLevel level)
        {
            CheckpointLevel = level;
            SyncShift(level, true);
            if (IsSpawned && !IsServer && savedCheckpoint.Value != byte.MaxValue)
                level.ReceiveCheckpoint((FarmCheckpoint)savedCheckpoint.Value, false);
        }

        [Rpc(SendTo.NotServer)]
        private void CheckpointRpc(byte id, bool restore)
        {
            if (!CheckpointLevel) CheckpointLevel = FindFirstObjectByType<ConveyorLevel>();
            if (CheckpointLevel) CheckpointLevel.ReceiveCheckpoint((FarmCheckpoint)id, restore);
        }

        public bool Briefed => stage.Value >= 1;
        public bool HouseClosed => stage.Value >= 3;
        private bool EntranceLocked => !Briefed || HouseClosed;
        public bool Ready => flock.Count > 0 && DeliveredCount == flock.Count && TethersSettled &&
            (!healthyGate || !healthyGate.Open && healthyGate.IsClosed);
        private int DeliveredCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < flock.Count; i++) if (flock[i].Status == Step.Delivered) count++;
                return count;
            }
        }
        public bool CanInspect => HouseClosed;
        public SheepState Sheep(int index) => flock[index];
        public IReadOnlyList<FarmSheepActor> Animals => animals;

        public struct SheepState : INetworkSerializable, IEquatable<SheepState>
        {
            public ulong Owner;
            public Step Status;
            public int TiePost;
            public Vector2 Angles;
            public bool Coaching, AwaitingCoaching;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Owner); s.SerializeValue(ref Status); s.SerializeValue(ref TiePost); s.SerializeValue(ref Angles); s.SerializeValue(ref Coaching); s.SerializeValue(ref AwaitingCoaching);
            }
            public bool Equals(SheepState other) => Owner == other.Owner && Status == other.Status && TiePost == other.TiePost && Angles == other.Angles && Coaching == other.Coaching && AwaitingCoaching == other.AwaitingCoaching;
        }

        public void Configure(DialogueSource source, Transform actor, Transform threshold, GameObject door,
            FarmSheepActor[] sheep, Collider terrain, BoxCollider pen, Transform cageRoot, Transform gate, Transform seat)
        {
            frank = source; frankActor = actor; doorway = threshold; entrance = door;
            animals = sheep; ground = terrain; healthyPen = pen; cage = cageRoot; cageDoor = gate; cageSeat = seat;
        }

        internal static Vector3 FrankActorPosition(Vector3 groundPoint) => groundPoint + Vector3.up * FrankHunt.FootOffset;

        private Vector3 FrankAtDoor(float depth) => FrankActorPosition(doorway.TransformPoint(new Vector3(.65f, 0f, depth)));

        private void Awake()
        {
            // The initial porch pose is already authored at actor-origin height.
            frankStart = frankActor.position;
            entranceDoor = entrance ? entrance.GetComponentInParent<DoorInteract>(true) : null;
            sheepStarts = new Vector3[animals.Length];
            sheepRotations = new Quaternion[animals.Length];
            InitializeYard();
            for (int i = 0; i < animals.Length; i++)
            {
                sheepStarts[i] = animals[i].transform.position;
                sheepRotations[i] = animals[i].transform.rotation;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsClient) Active = this;
            if (IsServer)
            {
                flock.Clear();
                cageOccupants.Clear();
                foreach (var slot in quarantine) cageOccupants.Add(-1);
                coachedHealthy.Clear();
                coachedAnomalous.Clear();
                inspectionClocks.Clear();
                foreach (var animal in animals) flock.Add(new SheepState { Owner = Nobody });
                frank.Completed += OnBriefing;
            }
        }

        public override void OnNetworkDespawn()
        {
            ClearYardTarget();
            frank.Completed -= OnBriefing;
            ClearInspectionPoses();
            ReleaseLocal();
            EndLocalCoaching();
        }

        public override void OnDestroy()
        {
            ClearYardTarget();
            prefabUi?.Dispose();
            ClearInspectionPoses();
            ReleaseLocal();
            EndLocalCoaching();
            base.OnDestroy();
        }

        internal void AllowSoloPlaytest(bool value) => frank.AllowSoloFallback = value;

        private void OnBriefing(DialogueCompletion result)
        {
            bool solo = frank.AllowSoloFallback && result.RanAsSoloFallback && result.Participants.Count == 1;
            if (Briefed || result.Mode != DialogueMode.Group || result.Reason != DialogueEndReason.Completed
                || !solo && (result.Participants.Count < 2 || result.RanAsSoloFallback)) return;
            party = new ulong[result.Participants.Count];
            for (int i = 0; i < party.Length; i++) party[i] = result.Participants[i];
            stage.Value = 1;
        }

        private bool HasSheep(ulong id)
        {
            for (int i = 0; i < flock.Count; i++) if (flock[i].Owner == id) return true;
            return false;
        }

        private Transform Player(ulong id)
        {
            if (id == Nobody) return null;
            if (IsServer)
                return NetworkManager.ConnectedClients.TryGetValue(id, out var c) && c.PlayerObject ? c.PlayerObject.transform : null;
            foreach (var player in DarkFantasy.Net.NetPlayer.All)
                if (player && player.OwnerClientId == id) return player.transform;
            return null;
        }

        private void Update()
        {
            if (!IsSpawned || CheckpointLevel && CheckpointLevel.LowerPreviewActive) return;
            foreach (var peer in DarkFantasy.Net.NetPlayer.All)
                if (peer && peer.TryGetComponent<CharacterController>(out var controller) && knownControllers.Add(controller))
                    foreach (var sheep in animals) sheep.AllowPlayerPassage(controller);
            if (IsServer)
            {
                Advance();
                for (int i = 0; i < flock.Count; i++)
                    if (flock[i].TiePost > 0) AdvanceTetheredSheep(i, flock[i].TiePost);
                AdvanceCageDoors();
            }
            if (IsClient) { UpdateLocalCoaching(); LocalInput(); }
        }

        private void Advance()
        {
            if (stage.Value == 1)
            {
                int present = 0;
                foreach (var id in party)
                {
                    var member = Player(id);
                    if (!member) continue;
                    present++;
                    var p = doorway.InverseTransformPoint(member.position);
                    if (p.z > .85f && p.z < 18f && Mathf.Abs(p.x) < 4f && Mathf.Abs(p.y) < 2f) throughDoor.Add(id);
                    else if (p.z < .65f) throughDoor.Remove(id);
                }
                int inside = 0;
                foreach (var id in party) if (Player(id) && throughDoor.Contains(id)) inside++;
                if (present == party.Length && inside == present) stage.Value = 2;
            }
            if (stage.Value == 2)
            {
                var point = FrankAtDoor(1.28f);
                var first = FrankAtDoor(-.5f);
                var target = doorway.InverseTransformPoint(frankActor.position).x > 1f ? first : point;
                var delta = target - frankActor.position; delta.y = 0f;
                if (delta.sqrMagnitude > .003f) frankActor.rotation = Quaternion.LookRotation(delta);
                frankActor.position = Vector3.MoveTowards(frankActor.position, target, 2.0f * Time.deltaTime);
                if ((frankActor.position - point).sqrMagnitude < .003f) stage.Value = 3;
            }
            if (!HouseClosed || CheckpointLevel && CheckpointLevel.Phase != ConveyorPhase.Arrival) return;
            if (stage.Value == 3 && frankYard)
                foreach (var id in party)
                {
                    var member = Player(id);
                    if (!member || Vector3.Distance(member.position, frankYard.position) > 32f) continue;
                    stage.Value = 4;
                    break;
                }
            if (stage.Value >= 4 && frankYard)
                frankActor.SetPositionAndRotation(FrankActorPosition(frankYard.position), frankYard.rotation);
            AdvancePastureTraffic();
            for (int i = 0; i < flock.Count; i++)
            {
                animals[i].CanAcceptShove = flock[i].Status is Step.Waiting or Step.Leading;
                animals[i].AdvanceShove(ground, Time.deltaTime);
            }
            for (int i = 0; i < flock.Count; i++)
            {
                var state = flock[i];
                if (state.Status != Step.Leading) animals[i].StopFollowing();
                if (state.Status is Step.Waiting or Step.Delivered)
                {
                    if (state.TiePost == 0) AdvanceRoaming(i, state);
                    continue;
                }
                var leader = Player(state.Owner);
                if (!leader || !SkeletonBody.AllowsBodyInput(leader) ||
                    Vector3.Distance(leader.position, animals[i].transform.position) > (state.Status == Step.Inspecting ? reach + .6f : 8f))
                {
                    if (!leader || !SkeletonBody.AllowsBodyInput(leader))
                        animals[i].GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(sheepStarts[i], sheepRotations[i], animals[i].transform.localScale);
                    ReleaseSheep(i, state, audible: leader && SkeletonBody.AllowsBodyInput(leader));
                    continue;
                }
                if (state.Status == Step.Inspecting) { AdvanceCoaching(i, state); continue; }
                animals[i].Follow(leader, ground, Time.deltaTime);
            }
        }

        public static bool CageHasOccupant(Transform opening, Vector3 player)
            => CageOverlapsPlayer(opening, new Bounds(player, Vector3.zero), includeDoorway: true);

        public static bool InsidePen(BoxCollider pen, Vector3 point)
        {
            var local = pen.transform.InverseTransformPoint(point) - pen.center;
            var half = pen.size * .5f;
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y && Mathf.Abs(local.z) < half.z;
        }

        private void Deliver(int i, int tiePost = 0)
        {
            ReleaseDestinationHint(flock[i].Owner);
            roam[i] = default;
            animals[i].StopFollowing();
            flock[i] = new SheepState { Owner = Nobody, Status = Step.Delivered, TiePost = tiePost };
        }

        private void ReleaseSheep(int i, SheepState state, bool audible = true)
        {
            StopCoaching(state.Owner);
            ReleaseDestinationHint(state.Owner);
            roam[i] = default;
            flock[i] = new SheepState { Owner = Nobody };
            if (audible && state.Status == Step.Leading)
            {
                Vector3 position = animals[i].HeadPosition;
                FarmAudio.World("RopeRelease", position);
                SendWorldFarmCue(FarmCue.RopeRelease, position);
            }
        }

        public void Act(Command command, int index, int cageIndex = -1)
        {
            if (IsSpawned) ActRpc(command, index, cageIndex);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ActRpc(Command command, int index, int cageIndex, RpcParams rpc = default)
        {
            if (!CanInspect || index < 0 || index >= flock.Count ||
                CheckpointLevel && (CheckpointLevel.LowerPreviewActive || CheckpointLevel.Phase != ConveyorPhase.Arrival)) return;
            var id = rpc.Receive.SenderClientId;
            var player = Player(id);
            if (!player || Array.IndexOf(party, id) < 0 || !SkeletonBody.AllowsBodyInput(player)) return;
            var state = flock[index];
            var sheep = animals[index];
            if (command == Command.Inspect && state.Status == Step.Waiting)
            {
                if (!CanReach(player, sheep.HeadPosition, sheep.transform) || HasSheep(id)) return;
                sheep.FaceInspector(player.position);
                flock[index] = new SheepState
                {
                    Owner = id, Status = Step.Inspecting, AwaitingCoaching = BeginInspectionClock(id, index)
                };
                return;
            }
            if (state.Owner != id || state.Coaching) return;
            if (command == Command.Release)
            {
                if (state.Status == Step.Leading && !CanReach(player, sheep.HeadPosition, sheep.transform)) return;
                if (state.Status is Step.Inspecting or Step.Leading) ReleaseSheep(index, state);
            }
            else if (state.Status == Step.Inspecting && command is Command.Normal or Command.Anomaly)
            {
                if (!CanReach(player, sheep.HeadPosition, sheep.transform) || state.AwaitingCoaching) return;
                if ((command == Command.Anomaly) != sheep.IsAnomalous)
                {
                    HintRpc("Frank: check the eyes again.", RpcTarget.Single(id, RpcTargetUse.Temp));
                    return;
                }
                flock[index] = new SheepState { Owner = id, Status = Step.Leading };
                PlayRopeContact(sheep.HeadPosition);
                ShowDestinationHint(id, sheep.IsAnomalous);
            }
            else if (state.Status == Step.Leading && sheep.IsAnomalous && command == Command.Cage)
                TryCageSheep(index, cageIndex, player);
            else if (state.Status == Step.Leading && !sheep.IsAnomalous && command == Command.Tie)
                TryTieSheep(index, cageIndex, player);
        }

        public static bool CanUseCageFromOutside(Transform opening, Vector3 player)
            => opening.InverseTransformPoint(player).z >= .24f;

        private bool CanReach(Transform player, Vector3 target, Transform root)
        {
            var origin = player.position + Vector3.up * 1.28f;
            var delta = target - origin;
            if (delta.sqrMagnitude > reach * reach) return false;
            foreach (var hit in Physics.RaycastAll(origin, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore))
                if (!hit.transform.IsChildOf(player) && !hit.transform.IsChildOf(root)) return false;
            return true;
        }

        public void Aim(int index, Vector2 headAngles)
        {
            if (IsSpawned) AimRpc(index, headAngles);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone, Delivery = RpcDelivery.Unreliable)]
        private void AimRpc(int index, Vector2 headAngles, RpcParams rpc = default)
        {
            if (index < 0 || index >= flock.Count || !float.IsFinite(headAngles.x) || !float.IsFinite(headAngles.y)) return;
            var state = flock[index];
            if (state.Owner != rpc.Receive.SenderClientId || state.Status != Step.Inspecting || state.Coaching) return;
            state.Angles = new Vector2(Mathf.Clamp(headAngles.x, -42f, 42f), Mathf.Clamp(headAngles.y, -18f, 18f));
            flock[index] = state;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HintRpc(string line, RpcParams rpc = default)
        {
            hint = line; hintUntil = Time.unscaledTime + 5f;
        }

        private void LocalInput()
        {
            AimedYardTarget = null;
            focusedTie = focusedCage = focusedSheep = focusedLead = false;
            var body = NetworkManager.LocalClient?.PlayerObject;
            if (!body) return;
            if (!localCamera) localCamera = body.GetComponentInChildren<Camera>();
            var id = NetworkManager.LocalClientId;
            int inspecting = -1, leading = -1;
            for (int i = 0; i < flock.Count; i++)
            {
                if (flock[i].Owner != id) continue;
                if (flock[i].Status == Step.Inspecting) inspecting = i;
                if (flock[i].Status == Step.Leading) leading = i;
            }
            if (inspecting != localSheep)
            {
                ReleaseLocal();
                if (inspecting >= 0)
                {
                    var locks = body.GetComponent<PlayerActionLocks>() ?? body.gameObject.AddComponent<PlayerActionLocks>();
                    inspectionLock = locks.Acquire();
                    localSheep = inspecting;
                    angle = flock[inspecting].Angles;
                }
            }
            var kb = Keyboard.current;
            if (kb == null || !localCamera || !CanInspect || CheckpointLevel && CheckpointLevel.Phase != ConveyorPhase.Arrival ||
                !SkeletonBody.AllowsBodyInput(body)
                || DarkFantasy.UI.WindowRouter.HasOpenWindows || DarkFantasy.UI.AdaptiveMainMenu.IsOpen) return;
            if (inspecting >= 0)
            {
                if (flock[inspecting].Coaching || localCoachingIndex >= 0) return;
                if (Mouse.current != null) angle += Mouse.current.delta.ReadValue() * new Vector2(.18f, -.12f);
                angle = new Vector2(Mathf.Clamp(angle.x, -42f, 42f), Mathf.Clamp(angle.y, -18f, 18f));
                if (Time.unscaledTime >= nextLook)
                {
                    nextLook = Time.unscaledTime + .06f;
                    Aim(inspecting, angle);
                }
                bool mayDecide = !flock[inspecting].AwaitingCoaching;
                if (mayDecide && kb.digit1Key.wasPressedThisFrame) Act(Command.Normal, inspecting);
                else if (mayDecide && kb.digit2Key.wasPressedThisFrame) Act(Command.Anomaly, inspecting);
                else if (kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
                {
                    body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                    Act(Command.Release, inspecting);
                }
                return;
            }
            if (DarkFantasy.UI.GameplayInputGate.Blocks(body)) return;
            var cameraRay = new Ray(localCamera.transform.position, localCamera.transform.forward);
            bool hitSolid = Physics.Raycast(cameraRay, out var hit, reach, ~0, QueryTriggerInteraction.Ignore);
            if (leading >= 0 && animals[leading].IsAnomalous)
            {
                int slot = FocusedCage(cameraRay, hitSolid ? hit.distance : reach, body.transform, leading);
                if (slot >= 0)
                {
                    focusedCage = true;
                    AimedYardTarget = quarantine[slot].opening;
                    if (kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
                    {
                        body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                        Act(Command.Cage, leading, slot);
                    }
                    return;
                }
            }
            if (leading >= 0 && !animals[leading].IsAnomalous &&
                InteractionAim.TryHit(cameraRay, reach, body.transform, c => TiePostIndex(c) >= 0, out var postHit))
            {
                int post = TiePostIndex(InteractionAim.PhysicalSurface(postHit.collider));
                if (CanUseTiePost(post, body.transform))
                {
                    focusedTie = true;
                    AimedYardTarget = healthyTiePosts[post];
                    if (kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
                    {
                        body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                        Act(Command.Tie, leading, post);
                    }
                    return;
                }
            }
            if (!InteractionAim.TryHit(cameraRay, reach, body.transform,
                c => c.GetComponentInParent<FarmSheepActor>(), out var sheepHit)) return;
            var target = sheepHit.collider.GetComponentInParent<FarmSheepActor>();
            int focusIndex = Array.IndexOf(animals, target);
            if (focusIndex < 0 || focusIndex >= flock.Count || !CanReach(body.transform, target.HeadPosition, target.transform)) return;
            focusedLead = focusIndex == leading;
            focusedSheep = leading < 0 && flock[focusIndex].Status == Step.Waiting;
            if (focusedLead || focusedSheep) AimedYardTarget = target;
            if ((focusedLead || focusedSheep) && kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
            {
                body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                Act(focusedLead ? Command.Release : Command.Inspect, focusIndex);
            }
        }

        private void ClearYardTarget()
        {
            AimedYardTarget = null;
            if (Active == this) Active = null;
        }

        private void ClearInspectionPoses()
        {
            foreach (var pose in presented) if (pose) pose.Sheep = null;
            presented.Clear();
        }

        private void ReleaseLocal() { inspectionLock?.Dispose(); inspectionLock = null; localSheep = -1; }

        private void LateUpdate()
        {
            if (!IsSpawned || CheckpointLevel && CheckpointLevel.LowerPreviewActive) return;
            if (!Ready)
            {
                // The briefing stage is already replicated. Both peers present its door state directly,
                // without depending on whether the hinge spawned as a separate network object.
                if (entranceDoor) entranceDoor.ApplyStoryState(!EntranceLocked);
                else if (entrance && entrance.activeSelf != EntranceLocked) entrance.SetActive(EntranceLocked);
            }
            if (!IsServer && (!CheckpointLevel || CheckpointLevel.Phase < ConveyorPhase.NightDelivery))
            {
                if (stage.Value == 2) frankActor.position = Vector3.MoveTowards(frankActor.position, FrankAtDoor(1.28f), 2f * Time.deltaTime);
                else if (stage.Value >= 4 && frankYard) frankActor.SetPositionAndRotation(FrankActorPosition(frankYard.position), frankYard.rotation);
                else if (stage.Value == 3) frankActor.position = FrankAtDoor(1.28f);
                else frankActor.position = frankStart;
            }
            if (frank.enabled == Briefed) frank.enabled = !Briefed;
            ClearInspectionPoses();
            for (int i = 0; i < flock.Count; i++)
            {
                var state = flock[i];
                var owner = Player(state.Owner);
                animals[i].Present(state.Status == Step.Inspecting, state.Angles,
                    state.Status == Step.Leading ? owner : null, TiePoint(state.TiePost));
                if (state.Status == Step.Inspecting && !state.Coaching &&
                    (i != localCoachingIndex || !IsClient || state.Owner != NetworkManager.LocalClientId) && owner && owner.TryGetComponent<FarmSheepInspectionPose>(out var pose))
                {
                    pose.Sheep = animals[i]; pose.Local = IsClient && state.Owner == NetworkManager.LocalClientId;
                    presented.Add(pose);
                }
            }
            PresentCageDoors();
        }

        private DarkFantasy.UI.UiOverlaySurface prefabUi;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            if ((CheckpointLevel && (CheckpointLevel.LowerPreviewActive || CheckpointLevel.PartyFailurePlaying || CheckpointLevel.LocalNightCaptureMiniScene)) || DarkFantasy.UI.WindowRouter.HasOpenWindows
                || !IsSpawned || !IsClient || flock.Count == 0 || Ready
                || RavenArrivalLook.VisibleRaven && RavenArrivalLook.VisibleRaven.ShowingIntro)
            {
                prefabUi?.Hide();
                return;
            }
            var localPlayer = NetworkManager.LocalClient?.PlayerObject;
            bool coaching = localCoachingIndex >= 0 || localSheep >= 0 && flock[localSheep].Coaching;
            if (coaching || (localPlayer && PlayerMapView.Blocks(localPlayer))
                || (!Briefed && DialogueDirector.Instance != null && DialogueDirector.Instance.GetComponent<DialoguePresenter>().IsBusy))
            {
                prefabUi?.Hide();
                return;
            }

            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("FarmSheepRound", 45);
            float scale = DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            prefabUi.Begin(scale);
            int count = DeliveredCount;
            string task = !Briefed ? "Gather your whole party by Frank on the porch."
                : !HouseClosed ? "Enter the house with your whole party. The yard exit is straight ahead."
                : count == flock.Count && !TethersSettled ? "Wait for the tethered sheep to enter the pen."
                : count == flock.Count ? "Step clear of the gate while it closes."
                : $"Flock inspection · {count}/{flock.Count} delivered";
            prefabUi.Label("Task", new Rect(18, 18, 435, 50), task, "Body18");

            string key = Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E));
            string verdict = localSheep >= 0 && !flock[localSheep].AwaitingCoaching ? "    1 — Healthy    2 — Quarantine" : "";
            string action = localSheep >= 0 ? $"Mouse — turn head{verdict}    {key} — release"
                : focusedTie ? $"{key} — tie sheep to post" : focusedCage ? $"{key} — place in cage" : focusedLead ? $"{key} — release sheep"
                : focusedSheep ? $"{key} — inspect sheep" : null;
            if (action == null)
                for (int i = 0; i < flock.Count; i++)
                    if (flock[i].Owner == NetworkManager.LocalClientId && flock[i].Status == Step.Leading)
                        action = animals[i].IsAnomalous ? "Lead it to an open quarantine cage" : "Lead it into the healthy pen and tie it to a fence post";
            if (action != null)
                prefabUi.Label("Action", new Rect(Screen.width / scale / 2f - 365, Screen.height / scale - 90, 730, 55), action, "Body18");
            if (Time.unscaledTime < hintUntil)
                prefabUi.Label("Hint", new Rect(18, 70, 440, 50), hint, "Body18");
            prefabUi.End();
        }

        private void OnDisable() => prefabUi?.Hide();

    }
}
