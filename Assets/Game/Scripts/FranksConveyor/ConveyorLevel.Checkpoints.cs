using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using DarkFantasy.Items;
using DarkFantasy.Equipment;
using DarkFantasy.Net;
using DarkFantasy.Dialogue;
using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private const string CheckpointReturnNotice = "The party returned to the last checkpoint.";
        private readonly FarmPartyCheckpoint<CheckpointWorld> partyCheckpoint = new();
        private PartyFailureCutscene partyFailure;
        private Transform pendingDefeat;
        private bool rollbackPending;
        private double rollbackAt;
        private RuneFreightLift checkpointLift;
        private SkeletonWorld skeletonWorld;
        private DialogueDirector checkpointDialogue;
        private CheckpointWorld restoringCheckpoint;
        private CheckpointWorld clientCheckpoint;
        private FarmCheckpoint clientCheckpointId;
        private readonly Dictionary<ulong, int> frankCatches = new();
        private readonly Dictionary<ulong, (Pose pose, float until)> checkpointFallGrace = new();
        private readonly RaycastHit[] checkpointFloorHits = new RaycastHit[12];
        private const float CheckpointFallGraceSeconds = .5f;
        private float ignoreChaseUntil;
        internal bool PartyFailurePlaying => partyFailure && partyFailure.Playing;
        public FarmCheckpoint LastCheckpoint => sheepRound && sheepRound.IsSpawned && !sheepRound.IsServer
            ? clientCheckpointId : partyCheckpoint.Current;

        private sealed class CheckpointWorld
        {
            public ConveyorPhase Phase;
            public bool Fed, Pumped, Brushed, HasKey, DoorOpen, DoorActive, KeyActive;
            public bool FrankActive, GreetingActive, WindowActive, IngredientActive, LiftUpper;
            public GameObject Sheep;
            public Transform SheepCarrier;
            public Vector3 SheepPosition;
            public Pose FrankPose, KeyPose;
            public float SunIntensity;
            public Color SunColor, AmbientSky, AmbientEquator, AmbientGround;
            public Quaternion SunRotation;
            public Material Sky;
            public ConveyorSorting.Checkpoint Sorting;
            public LowerShiftStory LowerStory;
            public SkeletonWorld.Checkpoint Skeleton;
            public FarmSheepRound.Checkpoint Intake;
            public DialogueDirector.LevelCheckpoint Dialogue;
            public readonly Dictionary<HeldItem, (Transform Parent, Pose Pose, bool Active)> Items = new();
            public readonly Dictionary<ItemHands, HeldItem> Held = new();
            public readonly Dictionary<NetworkEquipment, EquipmentSnapshot> Gear = new();
            public readonly Dictionary<DoorInteract, bool> Doors = new();
            public readonly Dictionary<ulong, List<int>> Visited = new();
        }

        // Additional local participants are registered before Start. There is no farm network roster yet.
        public bool RegisterCheckpointMember(Transform member)
        {
            return member && member.gameObject.scene == gameObject.scene && partyCheckpoint.Register(member);
        }

        void StartCheckpoints()
        {
            RegisterCheckpointMember(player);
            if (Application.isPlaying && !partyFailure && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                partyFailure = gameObject.AddComponent<PartyFailureCutscene>();
                partyFailure.Prepare();
            }
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                skeletonWorld = root.GetComponentInChildren<SkeletonWorld>(true);
                if (skeletonWorld) break;
            }
            if (skeletonWorld && supports.Length > 0) skeletonWorld.RecoverLostSkull = TryReturnPierSkull;
            checkpointDialogue = FindFirstObjectByType<DialogueDirector>();
            if (skeletonWorld)
                foreach (var member in partyCheckpoint.Members)
                    if (member && member.TryGetComponent<SkeletonBody>(out var body)) skeletonWorld.Register(body);
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                checkpointLift = root.GetComponentInChildren<RuneFreightLift>(true);
                if (checkpointLift) break;
            }
            if (sheepRound) sheepRound.BindCheckpointLevel(this);
            if (Application.isPlaying && skeletonWorld) StartCoroutine(CaptureArrivalAfterEquipment());
            else SaveCheckpoint(FarmCheckpoint.Arrival, true);
        }

        IEnumerator CaptureArrivalAfterEquipment()
        {
            yield return null;
            SyncCheckpointMembers();
            SaveCheckpoint(FarmCheckpoint.Arrival, true);
        }

        void SyncCheckpointMembers()
        {
            if (!skeletonWorld || !skeletonWorld.Authority || !skeletonWorld.Online) return;
            var manager = NetworkManager.Singleton;
            for (int i = partyCheckpoint.Members.Count - 1; i >= 0; i--)
            {
                var member = partyCheckpoint.Members[i];
                if (!member || member.TryGetComponent<NetworkObject>(out var net) &&
                    net.IsSpawned && !IsCurrentFarmPlayer(net)) partyCheckpoint.RemoveMemberAt(i);
            }
            foreach (var client in manager.ConnectedClientsList)
            {
                var member = client.PlayerObject;
                if (!member || !member.IsSpawned || !member.TryGetComponent<SkeletonBody>(out var body) || !body.IsSpawned) continue;
                skeletonWorld.Register(body);
                if (!partyCheckpoint.Enroll(body.transform) || !partyCheckpoint.HasCheckpoint) continue;
                var checkpoint = partyCheckpoint.World;
                skeletonWorld.CaptureJoiningBody(checkpoint.Skeleton, body);
                CaptureMemberItems(checkpoint, body.transform);
            }
        }

        // A disconnected player's persistent skeleton can become server-owned. Only the
        // current PlayerObject represents that owner in the farm party.
        private static bool IsCurrentFarmPlayer(NetworkObject net)
        {
            var manager = NetworkManager.Singleton;
            return net && net.IsSpawned && manager && manager.IsServer &&
                manager.ConnectedClients.TryGetValue(net.OwnerClientId, out var client) && client.PlayerObject == net;
        }

        private bool HasCheckpointFloor(CharacterController controller)
        {
            if (!controller.enabled) return false;
            if (!controller.TryGetComponent<NetPlayer>(out var net) || !net.IsSpawned || net.IsOwner)
                return controller.isGrounded;

            // The remote owner's controller never runs Move() on this server. Check support at
            // the replicated capsule sole without accepting another Watcher, a trigger or a wall.
            var actor = controller.transform;
            float scale = Mathf.Abs(actor.lossyScale.y);
            var sole = actor.TransformPoint(controller.center) - Vector3.up * (.5f * controller.height * scale);
            float tolerance = Mathf.Max(.06f, controller.skinWidth * scale + .035f);
            int count = Physics.RaycastNonAlloc(sole + Vector3.up * tolerance, Vector3.down,
                checkpointFloorHits, tolerance * 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float minNormal = Mathf.Cos(controller.slopeLimit * Mathf.Deg2Rad);
            for (int i = 0; i < count; i++)
            {
                var hit = checkpointFloorHits[i];
                if (hit.normal.y >= minNormal && !hit.collider.GetComponentInParent<SkeletonBody>()) return true;
            }
            return false;
        }

        internal void RecordStartingEquipment(Transform member)
        {
            SyncCheckpointMembers();
            var checkpoint = partyCheckpoint.World;
            if (checkpoint != null && member && member.TryGetComponent<ItemHands>(out var hands) &&
                hands.Held && !checkpoint.Items.ContainsKey(hands.Held))
                CaptureMemberItems(checkpoint, member);
        }

        internal void RecordArrivalSpawn(Transform member, Pose pose) => partyCheckpoint.RecordArrivalSpawn(member, pose);

        internal void RecordLowerJoiningSpawn(Transform member, Pose pose) => partyCheckpoint.RecordJoiningSpawn(member, pose);

        void CheckCheckpointProgress()
        {
            if (!player || !partyCheckpoint.HasCheckpoint) return;
            if (skeletonWorld && !skeletonWorld.Authority) return;
            var p = player.position;
            if (phase == ConveyorPhase.Arrival)
            {
                if (!LowerPreviewActive && (!sheepRound || sheepRound.HouseClosed) && (houseInterior ? InsideHouse(p) : p.y > houseFloorOffset-.6f && Mathf.Abs(p.x) < 5 && p.z > 1 && p.z < 17))
                    SaveCheckpoint(FarmCheckpoint.HouseEntered);
                if (!LowerPreviewActive && YardReady) SaveCheckpoint(FarmCheckpoint.YardDone);
                if (YardReady && checkpointLift && checkpointLift.Cabin && !checkpointLift.AtUpper &&
                    OutsideCabinOnPier(p, checkpointLift.Cabin.position))
                    SaveCheckpoint(FarmCheckpoint.LowerLanding);
            }
            else if (phase == ConveyorPhase.Rest)
                SaveCheckpoint(FarmCheckpoint.DayBatchDone);
            else if (phase == ConveyorPhase.Escape)
            {
                if (sheep) SaveCheckpoint(FarmCheckpoint.SheepFreed);
                if (checkpointLift && checkpointLift.Cabin && checkpointLift.AtUpper &&
                    OutsideCabinOnPier(p, checkpointLift.Cabin.position))
                    SaveCheckpoint(FarmCheckpoint.UpperLanding);
                if (p.y > houseFloorOffset-2 && Mathf.Abs(p.x) < 7 && p.z > 19.8f && p.z < 26)
                    SaveCheckpoint(FarmCheckpoint.BeforeEscapeHouse);
            }
        }

        static bool OutsideCabinOnPier(Vector3 position, Vector3 cabin)
        {
            // The cabin is six metres deep; safe landings have stationary floor beyond its gates.
            float forward = position.z-cabin.z;
            return Mathf.Abs(position.x-cabin.x)<2.8f && Mathf.Abs(position.y-cabin.y)<.55f &&
                   forward>3.4f && forward<8;
        }

        void SaveCheckpoint(FarmCheckpoint id, bool atAuthoredSpawn = false)
        {
            if (skeletonWorld && !skeletonWorld.Authority) return;
            // Rewind to the approach, before a capture or an early crossing can split the party.
            if (NightCaptureStarted || sheepDelivered) return;
            if (partyCheckpoint.HasCheckpoint && id <= partyCheckpoint.Current) return;
            if (checkpointLift && checkpointLift.IsMoving || FarmLiftNetwork.Active && FarmLiftNetwork.Active.Moving) return;
            if (!atAuthoredSpawn)
            {
                foreach (var member in partyCheckpoint.Members)
                {
                    if (!member) continue;
                    if ((member.TryGetComponent<SkeletonBody>(out var body) && body.AshDead) ||
                        (member.TryGetComponent<CharacterController>(out var controller) &&
                         !HasCheckpointFloor(controller))) return;
                }
            }
            if (!partyCheckpoint.Capture(id, CaptureCheckpointWorld)) return;
            DarkFantasy.Castle.CastleHooks.CheckpointSaved(id.ToString());
            if (sheepRound) sheepRound.SendCheckpoint(id, false);
        }

        CheckpointWorld CaptureCheckpointWorld()
        {
            var snapshot = new CheckpointWorld
            {
                Phase=phase, Fed=fed, Pumped=pumped, Brushed=brushed, HasKey=hasKey, DoorOpen=doorOpen,
                DoorActive=frontDoor && frontDoor.activeSelf, KeyActive=key && key.activeSelf,
                FrankActive=frank && frank.activeSelf, GreetingActive=surfaceGreeting && surfaceGreeting.activeSelf,
                WindowActive=windowLight && windowLight.enabled, IngredientActive=ingredient && ingredient.activeSelf,
                LiftUpper=checkpointLift && checkpointLift.AtUpper, Sheep=sheep, SheepCarrier=sheepCarrier, SheepPosition=droppedPosition,
                FrankPose=frank ? new Pose(frank.transform.position,frank.transform.rotation) : Pose.identity,
                KeyPose=key ? new Pose(key.transform.position,key.transform.rotation) : Pose.identity,
                SunIntensity=sun ? sun.intensity : 0, SunColor=sun ? sun.color : Color.black,
                SunRotation=sun ? sun.transform.rotation : Quaternion.identity,
                AmbientSky=RenderSettings.ambientSkyColor, AmbientEquator=RenderSettings.ambientEquatorColor,
                AmbientGround=RenderSettings.ambientGroundColor, Sky=RenderSettings.skybox,
                Sorting=sorting ? sorting.CaptureCheckpoint() : null,
                LowerStory=ShiftEvents ? ShiftEvents.State : default,
                Skeleton=skeletonWorld ? skeletonWorld.CaptureCheckpoint() : null,
                Intake=sheepRound ? sheepRound.CaptureCheckpoint() : null,
                Dialogue=checkpointDialogue ? checkpointDialogue.CaptureLevelCheckpoint() : null,
            };
            foreach (var item in SceneItems())
                snapshot.Items.Add(item, (item.transform.parent, new Pose(item.transform.position, item.transform.rotation), item.gameObject.activeSelf));
            foreach (var member in partyCheckpoint.Members)
                if (member) CaptureMemberItems(snapshot, member);
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var door in root.GetComponentsInChildren<DoorInteract>(true))
                    snapshot.Doors[door] = door.Open;
            foreach (var visit in visitedPierSupport)
                snapshot.Visited.Add(visit.Key, new List<int>(visit.Value));
            return snapshot;
        }

        static void CaptureMemberItems(CheckpointWorld checkpoint, Transform member)
        {
            if (member.TryGetComponent<ItemHands>(out var hands) && hands.Held)
            {
                var item = hands.Held;
                checkpoint.Held[hands] = item;
                checkpoint.Items.TryAdd(item, (item.transform.parent, new Pose(item.transform.position, item.transform.rotation), item.gameObject.activeSelf));
            }
            if (member.TryGetComponent<NetworkEquipment>(out var gear) && gear.HasClass)
                checkpoint.Gear[gear] = gear.Snapshot;
        }

        internal void ReceiveCheckpoint(FarmCheckpoint id, bool restore)
        {
            if (!restore)
            {
                clientCheckpointId = id;
                clientCheckpoint = CaptureCheckpointWorld();
            }
            else if (clientCheckpoint != null && clientCheckpointId == id)
            {
                RestoreCheckpointWorld(clientCheckpoint);
                RestoreCheckpointItems(clientCheckpoint, localOnly: true);
                restoringCheckpoint = null;
                if (sheepRound) sheepRound.SyncShift(this, true);
                if (!PartyFailurePlaying) Say(CheckpointReturnNotice);
            }
        }

        IEnumerable<HeldItem> SceneItems()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var item in root.GetComponentsInChildren<HeldItem>(true))
                    if (item) yield return item;
        }

        private void RecordFrankDefeat(SkeletonBody body)
        {
            frankCatches.TryGetValue(body.BodyId, out int count);
            frankCatches[body.BodyId] = count + 1;
            if (!TryResetDeadParty())
                Say("Frank caught a teammate. Pick up their skull and hold LMB to revive them.");
        }

        public int FrankCatchCount(ulong playerId) => frankCatches.TryGetValue(playerId, out int count) ? count : 0;

        bool TryResetDeadParty()
        {
            if (rollbackPending) return true;
            if (!partyCheckpoint.HasCheckpoint || !skeletonWorld || !skeletonWorld.Authority) return false;
            if (TryFinalizeNightExtraction(waitForDefeatedMembers: true)) return false;
            bool splitNightParty = NightCaptureConfigured && Escaping && (NightCaptureStarted || sheepDelivered);
            int present = 0, dead = 0;
            Transform defeated = null;
            foreach (var member in partyCheckpoint.Members)
            {
                if (!member || !member.gameObject.activeInHierarchy) continue;
                if (splitNightParty && !CanCountFarmMember(member)) continue;
                if (skeletonWorld.Online && (!member.TryGetComponent<NetworkObject>(out var net) ||
                    !IsCurrentFarmPlayer(net))) continue;
                present++;
                if (!member.TryGetComponent<SkeletonBody>(out var body) || !body.AshDead) continue;
                dead++;
                defeated = member;
            }
            if (!FarmPartyCheckpoint<CheckpointWorld>.IsWholeTeamDead(present, dead)) return false;
            bool online = skeletonWorld.Online;
            double at = PartyFailureCutscene.Clock(online) + (online ? .2 : 0);
            pendingDefeat = defeated;
            rollbackPending = true;
            rollbackAt = at + PartyFailureCutscene.Blackout;
            if (sheepRound) sheepRound.SendPartyFailure(at);
            PlayPartyFailure(at, online);
            return true;
        }

        internal void PlayPartyFailure(double at, bool online)
        {
            if (partyFailure && partyFailure.isActiveAndEnabled) partyFailure.Play(at, online, player);
        }

        private void FinishPartyRollback()
        {
            if (!rollbackPending) return;
            rollbackPending = false;
            var defeated = pendingDefeat;
            pendingDefeat = null;
            if (!defeated || skeletonWorld && skeletonWorld.Online &&
                (!defeated.TryGetComponent<NetworkObject>(out var current) || !IsCurrentFarmPlayer(current)))
                foreach (var member in partyCheckpoint.Members)
                    if (member && (!skeletonWorld || !skeletonWorld.Online ||
                        member.TryGetComponent<NetworkObject>(out var net) && IsCurrentFarmPlayer(net)))
                    { defeated = member; break; }
            if (defeated) ResetCaughtParty(defeated);
        }

        bool ResetCaughtParty(Transform defeated)
        {
            if (!partyCheckpoint.Restore(defeated, RestoreCheckpointWorld, PlaceCheckpointMember)) return false;
            if (restoringCheckpoint != null)
            {
                if (skeletonWorld)
                {
                    foreach (var id in pendingReturn.Keys) skeletonWorld.EndSkullReturn(skeletonWorld.Part(id * 3), null);
                    pendingReturn.Clear();
                    visitedPierSupport.Clear();
                    foreach (var visit in restoringCheckpoint.Visited)
                        visitedPierSupport.Add(visit.Key, new List<int>(visit.Value));
                    failedReturn.Clear();
                    skeletonWorld.RestoreCheckpoint(restoringCheckpoint.Skeleton);
                }
                RestoreCheckpointItems(restoringCheckpoint);
                foreach (var gear in restoringCheckpoint.Gear)
                    if (gear.Key && gear.Key.IsSpawned && IsCurrentFarmPlayer(gear.Key.NetworkObject)) gear.Key.ServerRestore(gear.Value);
                restoringCheckpoint = null;
            }
            Physics.SyncTransforms();
            if (!PartyFailurePlaying)
                Say(CheckpointReturnNotice);
            if (sheepRound)
            {
                sheepRound.SyncShift(this);
                sheepRound.SendCheckpoint(LastCheckpoint, true);
            }
            DarkFantasy.Castle.CastleHooks.CheckpointRestored();
            return true;
        }

        void RestoreCheckpointWorld(CheckpointWorld state)
        {
            restoringCheckpoint = state;
            ResetNightCapture();
            ResetNightExtraction();
            checkpointFallGrace.Clear();
            if (checkpointDialogue) checkpointDialogue.RestoreLevelCheckpoint(state.Dialogue);
            if (checkpointLift)
            {
                var networkLift = FarmLiftNetwork.Active;
                if (networkLift && networkLift.IsSpawned && networkLift.Lift == checkpointLift)
                    networkLift.RestoreLanding(state.LiftUpper);
                else
                {
                    checkpointLift.CancelTrip();
                    checkpointLift.SetLanding(state.LiftUpper);
                }
            }

            nightLighting = state.Phase >= ConveyorPhase.NightDelivery;
            phase=state.Phase; fed=state.Fed; pumped=state.Pumped; brushed=state.Brushed;
            hasKey=state.HasKey; doorOpen=state.DoorOpen; sheep=state.Sheep;
            foreach (var door in state.Doors)
                if (door.Key) door.Key.SetOpen(door.Value, snap: false, silent: true);
            if (sheepRound) sheepRound.RestoreCheckpoint(state.Intake);
            if (rescueCollider) rescueCollider.enabled = false;
            sheepCarrier = state.SheepCarrier;
            if (sheepCarrier && HuntAuthority && !IsConnectedCarrier(sheepCarrier)) sheepCarrier = null;
            droppedPosition = state.SheepPosition;
            if (sorting && state.Sorting != null) sorting.RestoreCheckpoint(state.Sorting);
            if (ShiftEvents) ShiftEvents.Restore(state.LowerStory);
            if (sheep && Escaping)
            {
                if (sheepCarrier) AttachRescuedSheep(sheepCarrier);
                else PlaceDroppedSheep(droppedPosition);
            }
            hunt?.ResetHunt();
            sentLoudNoise = false;
            if (frontDoor) frontDoor.SetActive(state.DoorActive);
            if (key)
            {
                key.transform.SetPositionAndRotation(state.KeyPose.position,state.KeyPose.rotation);
                key.SetActive(state.KeyActive);
            }
            if (frank)
            {
                frank.transform.SetPositionAndRotation(state.FrankPose.position,state.FrankPose.rotation);
                frank.SetActive(state.FrankActive);
            }
            if (surfaceGreeting) surfaceGreeting.SetActive(state.GreetingActive);
            if (windowFire) { if(state.WindowActive) windowFire.Ignite(); else windowFire.Extinguish(); }
            if (windowLight) windowLight.enabled=state.WindowActive;
            if (ingredient) ingredient.SetActive(state.IngredientActive);
            if (sun)
            {
                sun.intensity=state.SunIntensity; sun.color=state.SunColor; sun.transform.rotation=state.SunRotation;
            }
            RenderSettings.ambientSkyColor=state.AmbientSky;
            RenderSettings.ambientEquatorColor=state.AmbientEquator;
            RenderSettings.ambientGroundColor=state.AmbientGround;
            RenderSettings.skybox=state.Sky;

            // A stale sample or held debug input must not wake Frank on the same frame as a reset.
            loudTime=micLevel=0;
            ignoreChaseUntil=Time.time+Mathf.Max(.75f,loudSeconds);
        }

        private void RestoreCheckpointItems(CheckpointWorld checkpoint, bool localOnly = false)
        {
            var currentItems = new List<HeldItem>();
            foreach (var item in SceneItems())
                if (!localOnly || !item.TryGetComponent<NetworkObject>(out var net) || !net.IsSpawned)
                    currentItems.Add(item);
            foreach (var item in currentItems)
                if (item && item.TryGetComponent<NetworkArtifactCarry>(out var carry) && carry.IsSpawned) carry.ServerRelease();
            foreach (var member in partyCheckpoint.Members)
                if (member && member.TryGetComponent<ItemHands>(out var hands) &&
                    (!localOnly || !hands.Held || !hands.Held.TryGetComponent<NetworkArtifactCarry>(out var networkCarry) || !networkCarry.IsSpawned))
                    hands.DropForAssembly();

            foreach (var item in currentItems)
            {
                if (!item || checkpoint.Items.ContainsKey(item)) continue;
                if (item.TryGetComponent<NetworkObject>(out var net) && !localOnly && net.IsSpawned && !net.InScenePlaced)
                    net.Despawn();
                else item.gameObject.SetActive(false);
            }

            foreach (var pair in checkpoint.Items)
            {
                var item = pair.Key;
                if (!item) continue;
                var saved = pair.Value;
                if (item.TryGetComponent<NetworkArtifactCarry>(out var carry) && carry.IsSpawned)
                {
                    if (!localOnly) carry.ServerRestoreCheckpointPose(saved.Pose);
                    continue;
                }
                if (localOnly && item.TryGetComponent<NetworkObject>(out var net) && net.IsSpawned) continue;
                item.transform.SetParent(saved.Parent, true);
                item.transform.SetPositionAndRotation(saved.Pose.position, saved.Pose.rotation);
                if (item.TryGetComponent<Rigidbody>(out var rigid))
                {
                    rigid.position = saved.Pose.position; rigid.rotation = saved.Pose.rotation;
                    if (!rigid.isKinematic) rigid.linearVelocity = rigid.angularVelocity = Vector3.zero;
                }
                item.gameObject.SetActive(saved.Active);
            }
            foreach (var pair in checkpoint.Held)
            {
                if (!pair.Key || !pair.Value) continue;
                if (pair.Value.TryGetComponent<NetworkArtifactCarry>(out var carry) && carry.IsSpawned)
                {
                    var owner = pair.Key.GetComponent<NetworkObject>();
                    if (!localOnly && IsCurrentFarmPlayer(owner)) carry.ServerGive(owner);
                }
                else pair.Key.EquipForPreview(pair.Value);
            }
        }

        void PlaceCheckpointMember(Transform member, Pose pose)
        {
            if (skeletonWorld && skeletonWorld.Online &&
                (!member.TryGetComponent<NetworkObject>(out var current) || !IsCurrentFarmPlayer(current))) return;
            member.GetComponent<EventFocusPlayer>()?.Cancel();
            if (member.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned)
            {
                net.Teleport(pose.position, pose.rotation, resetMotion: true);
                if (!net.IsOwner && member.TryGetComponent<SkeletonBody>(out var skeleton))
                    checkpointFallGrace[skeleton.BodyId] = (pose, Time.unscaledTime + CheckpointFallGraceSeconds);
            }
            var controller=member.GetComponent<CharacterController>();
            bool controllerActive=controller && controller.enabled;
            if (controllerActive) controller.enabled=false;
            member.SetPositionAndRotation(pose.position,pose.rotation);
            if (controllerActive) controller.enabled=true;
            if (member.TryGetComponent<PlayerBodyMover>(out var mover))
            {
                mover.BeginRecoveryLook(pose.rotation);
                mover.EndRecoveryLook();
                mover.ResetMotionAfterRecovery();
            }
        }

        private bool GuardCheckpointFall(SkeletonBody body)
        {
            if (!checkpointFallGrace.TryGetValue(body.BodyId, out var grace)) return false;
            if (Time.unscaledTime < grace.until) return true;
            checkpointFallGrace.Remove(body.BodyId);
            // A pose sent by the owner just before the rewind can arrive after the server teleport.
            if (!FindThreadFallArea(body.transform.position)) return false;
            PlaceCheckpointMember(body.transform, grace.pose);
            return true;
        }
    }
}
