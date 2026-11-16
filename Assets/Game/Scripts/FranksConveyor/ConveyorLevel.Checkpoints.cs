using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using DarkFantasy.Items;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private readonly FarmPartyCheckpoint<CheckpointWorld> partyCheckpoint = new();
        private RuneFreightLift checkpointLift;
        private SkeletonWorld skeletonWorld;
        private CheckpointWorld restoringCheckpoint;
        private readonly Dictionary<ulong, int> frankCatches = new();
        private float ignoreChaseUntil;
        public FarmCheckpoint LastCheckpoint => partyCheckpoint.Current;

        private sealed class CheckpointWorld
        {
            public ConveyorPhase Phase;
            public bool Fed, Pumped, Brushed, HasKey, DoorOpen, DoorActive, KeyActive;
            public bool FrankActive, GreetingActive, WindowActive, IngredientActive, LiftUpper;
            public GameObject Sheep;
            public Pose FrankPose, KeyPose;
            public float SunIntensity;
            public Color SunColor, AmbientSky, AmbientEquator, AmbientGround;
            public Quaternion SunRotation;
            public Material Sky;
            public ConveyorSorting.Checkpoint Sorting;
            public SkeletonWorld.Checkpoint Skeleton;
            public readonly Dictionary<HeldItem, (Transform Parent, Pose Pose, bool Active)> Items = new();
            public readonly Dictionary<ItemHands, HeldItem> Held = new();
        }

        // Additional local participants are registered before Start. There is no farm network roster yet.
        public bool RegisterCheckpointMember(Transform member)
        {
            return member && member.gameObject.scene == gameObject.scene && partyCheckpoint.Register(member);
        }

        void StartCheckpoints()
        {
            RegisterCheckpointMember(player);
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                skeletonWorld = root.GetComponentInChildren<SkeletonWorld>(true);
                if (skeletonWorld) break;
            }
            if (skeletonWorld && pierSupports.Length > 0) skeletonWorld.RecoverLostSkull = TryReturnPierSkull;
            if (skeletonWorld)
                foreach (var member in partyCheckpoint.Members)
                    if (member && member.TryGetComponent<SkeletonBody>(out var body)) skeletonWorld.Register(body);
            foreach (var root in gameObject.scene.GetRootGameObjects())
            {
                checkpointLift = root.GetComponentInChildren<RuneFreightLift>(true);
                if (checkpointLift) break;
            }
            if (Application.isPlaying && skeletonWorld) StartCoroutine(CaptureArrivalAfterEquipment());
            else SaveCheckpoint(FarmCheckpoint.Arrival, true);
        }

        IEnumerator CaptureArrivalAfterEquipment()
        {
            yield return null;
            SaveCheckpoint(FarmCheckpoint.Arrival, true);
        }

        void CheckCheckpointProgress()
        {
            if (!player || !partyCheckpoint.HasCheckpoint) return;
            var p = player.position;
            if (phase == ConveyorPhase.Arrival)
            {
                if ((!sheepRound || sheepRound.HouseClosed) && p.y > houseFloorOffset-.6f && Mathf.Abs(p.x) < 5 && p.z > 1 && p.z < 17)
                    SaveCheckpoint(FarmCheckpoint.HouseEntered);
                if (YardReady) SaveCheckpoint(FarmCheckpoint.YardDone);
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
            if (partyCheckpoint.HasCheckpoint && id <= partyCheckpoint.Current) return;
            if (checkpointLift && checkpointLift.IsMoving) return;
            if (!atAuthoredSpawn)
            {
                foreach (var member in partyCheckpoint.Members)
                {
                    if (!member || (member.TryGetComponent<CharacterController>(out var controller) &&
                        (!controller.enabled || !controller.isGrounded))) return;
                }
            }
            if (partyCheckpoint.Capture(id, CaptureCheckpointWorld)) DarkFantasy.Castle.CastleHooks.CheckpointSaved(id.ToString());
        }

        CheckpointWorld CaptureCheckpointWorld()
        {
            var snapshot = new CheckpointWorld
            {
                Phase=phase, Fed=fed, Pumped=pumped, Brushed=brushed, HasKey=hasKey, DoorOpen=doorOpen,
                DoorActive=frontDoor && frontDoor.activeSelf, KeyActive=key && key.activeSelf,
                FrankActive=frank && frank.activeSelf, GreetingActive=surfaceGreeting && surfaceGreeting.activeSelf,
                WindowActive=windowLight && windowLight.enabled, IngredientActive=ingredient && ingredient.activeSelf,
                LiftUpper=checkpointLift && checkpointLift.AtUpper, Sheep=sheep,
                FrankPose=frank ? new Pose(frank.transform.position,frank.transform.rotation) : Pose.identity,
                KeyPose=key ? new Pose(key.transform.position,key.transform.rotation) : Pose.identity,
                SunIntensity=sun ? sun.intensity : 0, SunColor=sun ? sun.color : Color.black,
                SunRotation=sun ? sun.transform.rotation : Quaternion.identity,
                AmbientSky=RenderSettings.ambientSkyColor, AmbientEquator=RenderSettings.ambientEquatorColor,
                AmbientGround=RenderSettings.ambientGroundColor, Sky=RenderSettings.skybox,
                Sorting=sorting ? sorting.CaptureCheckpoint() : null,
                Skeleton=skeletonWorld ? skeletonWorld.CaptureCheckpoint() : null,
            };
            foreach (var item in SceneItems())
                snapshot.Items.Add(item, (item.transform.parent, new Pose(item.transform.position, item.transform.rotation), item.gameObject.activeSelf));
            foreach (var member in partyCheckpoint.Members)
                if (member && member.TryGetComponent<ItemHands>(out var hands) && hands.Held)
                    snapshot.Held[hands] = hands.Held;
            return snapshot;
        }

        IEnumerable<HeldItem> SceneItems()
        {
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var item in root.GetComponentsInChildren<HeldItem>(true))
                    if (item) yield return item;
        }

        Transform ClosestLivingCheckpointMember(Vector3 position)
        {
            Transform closest = null;
            float distance = float.PositiveInfinity;
            foreach (var member in partyCheckpoint.Members)
            {
                if (!member || (member.TryGetComponent<SkeletonBody>(out var body) && body.AshDead)) continue;
                float candidate = (member.position - position).sqrMagnitude;
                if (candidate < distance) { closest = member; distance = candidate; }
            }
            return closest;
        }

        bool HandleFrankCatch(Transform member)
        {
            if (!skeletonWorld) return ResetCaughtParty(member);
            if (!skeletonWorld.Authority || !member.TryGetComponent<SkeletonBody>(out var body) || body.AshDead ||
                !body.TryDie()) return false;
            frankCatches.TryGetValue(body.BodyId, out int count);
            frankCatches[body.BodyId] = count + 1;
            if (!ClosestLivingCheckpointMember(frank.transform.position)) return ResetCaughtParty(member);
            Say("Фрэнк поймал напарника. Подбери его череп и удерживай ЛКМ для восстановления.");
            return false;
        }

        public int FrankCatchCount(ulong playerId) => frankCatches.TryGetValue(playerId, out int count) ? count : 0;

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
                    failedReturn.Clear();
                    skeletonWorld.RestoreCheckpoint(restoringCheckpoint.Skeleton);
                }
                RestoreCheckpointItems(restoringCheckpoint);
                restoringCheckpoint = null;
            }
            Physics.SyncTransforms();
            Say("Команда вернулась к последней контрольной точке.");
            DarkFantasy.Castle.CastleHooks.CheckpointRestored();
            return true;
        }

        void RestoreCheckpointWorld(CheckpointWorld state)
        {
            restoringCheckpoint = state;
            if (checkpointLift)
            {
                checkpointLift.CancelTrip();
                if (checkpointLift.AtUpper != state.LiftUpper && checkpointLift.Request(state.LiftUpper))
                    checkpointLift.Tick(float.MaxValue);
            }

            phase=state.Phase; fed=state.Fed; pumped=state.Pumped; brushed=state.Brushed;
            hasKey=state.HasKey; doorOpen=state.DoorOpen; sheep=state.Sheep;
            if (sorting && state.Sorting != null) sorting.RestoreCheckpoint(state.Sorting);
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

        private void RestoreCheckpointItems(CheckpointWorld checkpoint)
        {
            foreach (var member in partyCheckpoint.Members)
                if (member && member.TryGetComponent<ItemHands>(out var hands)) hands.DropForAssembly();

            foreach (var item in new List<HeldItem>(SceneItems()))
                if (!checkpoint.Items.ContainsKey(item)) item.gameObject.SetActive(false);

            foreach (var pair in checkpoint.Items)
            {
                var item = pair.Key;
                if (!item) continue;
                var saved = pair.Value;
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
                if (pair.Key && pair.Value) pair.Key.EquipForPreview(pair.Value);
        }

        static void PlaceCheckpointMember(Transform member, Pose pose)
        {
            member.GetComponent<EventFocusPlayer>()?.Cancel();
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
    }
}
