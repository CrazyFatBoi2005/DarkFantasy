using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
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
        public enum Command : byte { Inspect, Normal, Anomaly, Release, Cage }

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
        private readonly NetworkVariable<bool> closeCage = new();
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
        private GUIStyle style;
        private Vector3 frankStart;
        private readonly Vector3[] sheepStarts = new Vector3[2];
        private readonly Quaternion[] sheepRotations = new Quaternion[2];
        private Quaternion cageOpen;
        private bool bodyNearCage;
        private bool focusedSheep;
        private bool focusedLead;
        private bool focusedCage;
        private DoorInteract entranceDoor;
        internal ConveyorLevel CheckpointLevel { get; set; }

        internal sealed class Checkpoint
        {
            internal byte Stage;
            internal bool CageClosed;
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
                Stage = stage.Value, CageClosed = closeCage.Value, Party = (ulong[])party.Clone(),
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
            return state;
        }

        internal void RestoreCheckpoint(Checkpoint state)
        {
            if (!IsSpawned || !IsServer || state == null) return;
            stage.Value = state.Stage;
            closeCage.Value = state.CageClosed;
            party = (ulong[])state.Party.Clone();
            throughDoor.Clear();
            throughDoor.UnionWith(state.ThroughDoor);
            frankActor.SetPositionAndRotation(state.Frank.position, state.Frank.rotation);
            for (int i = 0; i < state.Flock.Length; i++)
            {
                flock[i] = state.Flock[i];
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
        public bool Ready => flock.Count == 2 && flock[0].Status == Step.Delivered && flock[1].Status == Step.Delivered;
        public bool CanInspect => HouseClosed;
        public SheepState Sheep(int index) => flock[index];
        public IReadOnlyList<FarmSheepActor> Animals => animals;

        public struct SheepState : INetworkSerializable, IEquatable<SheepState>
        {
            public ulong Owner;
            public Step Status;
            public Vector2 Angles;
            public void NetworkSerialize<T>(BufferSerializer<T> s) where T : IReaderWriter
            {
                s.SerializeValue(ref Owner); s.SerializeValue(ref Status); s.SerializeValue(ref Angles);
            }
            public bool Equals(SheepState other) => Owner == other.Owner && Status == other.Status && Angles == other.Angles;
        }

        public void Configure(DialogueSource source, Transform actor, Transform threshold, GameObject door,
            FarmSheepActor[] sheep, Collider terrain, BoxCollider pen, Transform cageRoot, Transform gate, Transform seat)
        {
            frank = source; frankActor = actor; doorway = threshold; entrance = door;
            animals = sheep; ground = terrain; healthyPen = pen; cage = cageRoot; cageDoor = gate; cageSeat = seat;
        }

        private void Awake()
        {
            frankStart = frankActor.position;
            entranceDoor = entrance.GetComponentInParent<DoorInteract>();
            cageOpen = cageDoor.localRotation;
            for (int i = 0; i < animals.Length; i++)
            {
                sheepStarts[i] = animals[i].transform.position;
                sheepRotations[i] = animals[i].transform.rotation;
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                flock.Clear();
                foreach (var animal in animals) flock.Add(new SheepState { Owner = Nobody });
                frank.Completed += OnBriefing;
            }
        }

        public override void OnNetworkDespawn()
        {
            frank.Completed -= OnBriefing;
            ClearInspectionPoses();
            ReleaseLocal();
        }

        public override void OnDestroy()
        {prefabUi?.Dispose();
            ClearInspectionPoses();
            ReleaseLocal();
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
            if (!IsSpawned) return;
            foreach (var peer in DarkFantasy.Net.NetPlayer.All)
                if (peer && peer.TryGetComponent<CharacterController>(out var controller) && knownControllers.Add(controller))
                    foreach (var sheep in animals) sheep.AllowPlayerPassage(controller);
            if (IsServer) Advance();
            if (IsClient) LocalInput();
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
                var point = doorway.TransformPoint(new Vector3(.65f, 0f, 1.28f));
                var first = doorway.TransformPoint(new Vector3(.65f, 0f, -.5f));
                var target = doorway.InverseTransformPoint(frankActor.position).x > 1f ? first : point;
                var delta = target - frankActor.position; delta.y = 0f;
                if (delta.sqrMagnitude > .003f) frankActor.rotation = Quaternion.LookRotation(delta);
                frankActor.position = Vector3.MoveTowards(frankActor.position, target, 2.0f * Time.deltaTime);
                if ((frankActor.position - point).sqrMagnitude < .003f) stage.Value = 3;
            }
            for (int i = 0; i < flock.Count; i++)
            {
                var state = flock[i];
                if (state.Status != Step.Leading) animals[i].StopFollowing();
                if (state.Status != Step.Leading && state.Status != Step.Inspecting) continue;
                var leader = Player(state.Owner);
                if (!leader || !SkeletonBody.AllowsBodyInput(leader) ||
                    Vector3.Distance(leader.position, animals[i].transform.position) > (state.Status == Step.Inspecting ? reach + .6f : 8f))
                {
                    if (!leader || !SkeletonBody.AllowsBodyInput(leader))
                        animals[i].GetComponent<Unity.Netcode.Components.NetworkTransform>().Teleport(sheepStarts[i], sheepRotations[i], animals[i].transform.localScale);
                    flock[i] = new SheepState { Owner = Nobody };
                    continue;
                }
                if (state.Status != Step.Leading) continue;
                animals[i].Follow(leader, ground, Time.deltaTime);
                if (i == 0 && InsidePen(healthyPen, animals[i].transform.position)) Deliver(i);
            }
            if (!closeCage.Value && flock[1].Status == Step.Delivered)
            {
                bool occupied = false;
                foreach (var c in NetworkManager.ConnectedClientsList)
                    if (c.PlayerObject && CageHasOccupant(cage,c.PlayerObject.transform.position)) { occupied = true; break; }
                closeCage.Value = !occupied;
            }
        }

        public static bool CageHasOccupant(Transform opening, Vector3 player)
        {
            var p = opening.InverseTransformPoint(player);
            return Mathf.Abs(p.x) < 1.4f && p.z > -2.45f && p.z < .36f && p.y > -.35f && p.y < 2.2f;
        }

        public static bool InsidePen(BoxCollider pen, Vector3 point)
        {
            var local = pen.transform.InverseTransformPoint(point) - pen.center;
            var half = pen.size * .5f;
            return Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y && Mathf.Abs(local.z) < half.z;
        }

        private void Deliver(int i)
        {
            if (i == 1)
            {
                var networkTransform = animals[i].GetComponent<Unity.Netcode.Components.NetworkTransform>();
                networkTransform.Teleport(cageSeat.position, cageSeat.rotation, animals[i].transform.localScale);
            }
            flock[i] = new SheepState { Owner = Nobody, Status = Step.Delivered };
        }

        public void Act(Command command, int index) { if (IsSpawned) ActRpc(command, index); }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ActRpc(Command command, int index, RpcParams rpc = default)
        {
            if (!CanInspect || index < 0 || index >= flock.Count) return;
            var id = rpc.Receive.SenderClientId;
            var player = Player(id);
            if (!player || Array.IndexOf(party, id) < 0 || !SkeletonBody.AllowsBodyInput(player)) return;
            var state = flock[index];
            if (command == Command.Inspect && state.Status == Step.Waiting)
            {
                if (!CanReach(player, animals[index].HeadPosition, animals[index].transform)) return;
                if (HasSheep(id)) return;
                flock[index] = new SheepState { Owner = id, Status = Step.Inspecting };
                return;
            }
            if (state.Owner != id) return;
            if (command == Command.Release)
            {
                if (state.Status == Step.Leading && !CanReach(player, animals[index].HeadPosition, animals[index].transform)) return;
                if (state.Status == Step.Inspecting || state.Status == Step.Leading)
                    flock[index] = new SheepState { Owner = Nobody };
            }
            else if (state.Status == Step.Inspecting && (command == Command.Normal || command == Command.Anomaly))
            {
                if (!CanReach(player, animals[index].HeadPosition, animals[index].transform)) return;
                if ((command == Command.Anomaly) != (index == 1))
                {
                    HintRpc("Frank: check the eyes again.", RpcTarget.Single(id, RpcTargetUse.Temp));
                    return;
                }
                flock[index] = new SheepState { Owner = id, Status = Step.Leading };
                HintRpc(index == 0 ? "Frank: lead it through the next gate." : "Frank: quarantine. Lead it to the open cage.",
                    RpcTarget.Single(id, RpcTargetUse.Temp));
            }
            else if (state.Status == Step.Leading && index == 1 && command == Command.Cage
                && Vector3.Distance(animals[index].transform.position, cage.position) < 2.8f
                && CanUseCageFromOutside(cage, player.position)
                && CanReach(player, cage.position + Vector3.up * .65f, cage))
                Deliver(index);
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
            if (state.Owner != rpc.Receive.SenderClientId || state.Status != Step.Inspecting) return;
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
                    angle = Vector2.zero;
                }
            }
            focusedCage = focusedSheep = focusedLead = false;
            bodyNearCage = leading == 1 && Vector3.Distance(body.transform.position, cage.position) <= reach
                && CanUseCageFromOutside(cage, body.transform.position);
            var kb = Keyboard.current;
            if (kb == null || !localCamera || !CanInspect || !SkeletonBody.AllowsBodyInput(body)
                || DarkFantasy.UI.WindowRouter.HasOpenWindows || DarkFantasy.UI.AdaptiveMainMenu.IsOpen) return;
            if (inspecting >= 0)
            {
                if (Mouse.current != null) angle += Mouse.current.delta.ReadValue() * new Vector2(.18f, -.12f);
                angle = new Vector2(Mathf.Clamp(angle.x, -42f, 42f), Mathf.Clamp(angle.y, -18f, 18f));
                if (Time.unscaledTime >= nextLook)
                {
                    nextLook = Time.unscaledTime + .06f;
                    Aim(inspecting, angle);
                }
                if (kb.digit1Key.wasPressedThisFrame) Act(Command.Normal, inspecting);
                else if (kb.digit2Key.wasPressedThisFrame) Act(Command.Anomaly, inspecting);
                else if (kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
                {
                    body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                    Act(Command.Release, inspecting);
                }
                return;
            }
            if (DarkFantasy.UI.GameplayInputGate.Blocks(body)) return;
            var cameraRay = new Ray(localCamera.transform.position, localCamera.transform.forward);
            if (!Physics.Raycast(cameraRay, out var hit, reach, ~0, QueryTriggerInteraction.Ignore)) return;
            if (bodyNearCage && hit.transform.IsChildOf(cage))
            {
                focusedCage = true;
                if (kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
                {
                    body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                    Act(Command.Cage, leading);
                }
                return;
            }
            var target = hit.collider.GetComponentInParent<FarmSheepActor>();
            if (!target) return;
            int focusIndex = Array.IndexOf(animals, target);
            if (focusIndex < 0 || focusIndex >= flock.Count) return;
            focusedLead = focusIndex == leading;
            focusedSheep = leading < 0 && flock[focusIndex].Status == Step.Waiting;
            if ((focusedLead || focusedSheep) && kb[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
            {
                body.GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                Act(focusedLead ? Command.Release : Command.Inspect, focusIndex);
            }
        }

        private void ClearInspectionPoses()
        {
            foreach (var pose in presented) if (pose) pose.Sheep = null;
            presented.Clear();
        }

        private void ReleaseLocal() { inspectionLock?.Dispose(); inspectionLock = null; localSheep = -1; }

        private void LateUpdate()
        {
            if (!IsSpawned) return;
            if (!Ready)
            {
                if (entranceDoor) entranceDoor.SetOpen(!EntranceLocked);
                else if (entrance.activeSelf != EntranceLocked) entrance.SetActive(EntranceLocked);
            }
            if (!IsServer && (!CheckpointLevel || CheckpointLevel.Phase < ConveyorPhase.NightDelivery))
            {
                if (stage.Value == 2) frankActor.position = Vector3.MoveTowards(frankActor.position, doorway.TransformPoint(new Vector3(.65f, 0, 1.28f)), 2f * Time.deltaTime);
                else if (stage.Value == 3) frankActor.position = doorway.TransformPoint(new Vector3(.65f, 0, 1.28f));
                else frankActor.position = frankStart;
            }
            if (frank.enabled == Briefed) frank.enabled = !Briefed;
            ClearInspectionPoses();
            for (int i = 0; i < flock.Count; i++)
            {
                var state = flock[i];
                var owner = Player(state.Owner);
                animals[i].Present(state.Status == Step.Inspecting, state.Angles, state.Status == Step.Leading ? owner : null);
                if (state.Status == Step.Inspecting && owner && owner.TryGetComponent<FarmSheepInspectionPose>(out var pose))
                {
                    pose.Sheep = animals[i]; pose.Local = IsClient && state.Owner == NetworkManager.LocalClientId;
                    presented.Add(pose);
                }
            }
            if (flock.Count == 2)
            {
                var target = closeCage.Value ? Quaternion.identity : cageOpen;
                cageDoor.localRotation = Quaternion.RotateTowards(cageDoor.localRotation, target, 170f * Time.deltaTime);
            }

        }

        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("FarmSheepRound",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            if ((CheckpointLevel && CheckpointLevel.PartyFailurePlaying) || DarkFantasy.UI.WindowRouter.HasOpenWindows) return;
            if (!IsSpawned || !IsClient || flock.Count != 2 || Ready) return;
            var localPlayer = NetworkManager.LocalClient?.PlayerObject;
            if (localPlayer && PlayerMapView.Blocks(localPlayer)) return;
            if (!Briefed && DialogueDirector.Instance != null && DialogueDirector.Instance.GetComponent<DialoguePresenter>().IsBusy) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { font = DialogueSpeech.Font, fontSize = 17, wordWrap = true };
            int count = (flock[0].Status == Step.Delivered ? 1 : 0) + (flock[1].Status == Step.Delivered ? 1 : 0);
            string task = !Briefed ? "Gather your whole party by Frank on the porch." : HouseClosed ? $"Flock inspection · {count}/2 delivered" : "Enter the house with your whole party. The yard exit is straight ahead.";
            prefabUi.Label("line-1",new Rect(18, 18, 435, 50),task,"Body18",true);
            string action = localSheep >= 0 ? $"Mouse — turn head    1 — Healthy    2 — Quarantine    {Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))} — release"
                : focusedCage ? $"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))} — place in cage" : focusedLead ? $"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))} — release sheep"
                : focusedSheep ? $"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))} — inspect sheep" : null;
            if (action == null)
                for (int i = 0; i < flock.Count; i++)
                    if (flock[i].Owner == NetworkManager.LocalClientId && flock[i].Status == Step.Leading)
                        action = i == 0 ? "Lead it to the next pen" : "Lead it to the open cage";
            if (action != null) prefabUi.Label("line-2",new Rect(uiWidth / 2f - 365, uiHeight - 90, 730, 55),action,"Body18",true);
            if (Time.unscaledTime < hintUntil) prefabUi.Label("line-3",new Rect(18, 70, 440, 50),hint,"Body18",true);

            }
            finally{prefabUi.End();}
        }
        private void OnDisable(){prefabUi?.Hide();}

    }
}
