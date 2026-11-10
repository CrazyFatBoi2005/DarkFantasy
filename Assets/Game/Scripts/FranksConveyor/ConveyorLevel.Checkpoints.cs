using DarkFantasy.EventFocus;
using DarkFantasy.Locomotion;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        private readonly FarmPartyCheckpoint<CheckpointWorld> partyCheckpoint = new();
        private RuneFreightLift checkpointLift;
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
                checkpointLift = root.GetComponentInChildren<RuneFreightLift>(true);
                if (checkpointLift) break;
            }
            SaveCheckpoint(FarmCheckpoint.Arrival, true);
        }

        void CheckCheckpointProgress()
        {
            if (!player) return;
            var p = player.position;
            if (phase == ConveyorPhase.Arrival)
            {
                if (p.y > houseFloorOffset-.6f && Mathf.Abs(p.x) < 5 && p.z > 1 && p.z < 17)
                    SaveCheckpoint(FarmCheckpoint.HouseEntered);
                if (fed && pumped && brushed) SaveCheckpoint(FarmCheckpoint.YardDone);
                if (fed && pumped && brushed && checkpointLift && checkpointLift.Cabin && !checkpointLift.AtUpper &&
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
            partyCheckpoint.Capture(id, CaptureCheckpointWorld);
        }

        CheckpointWorld CaptureCheckpointWorld()
        {
            return new CheckpointWorld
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
            };
        }

        bool ResetCaughtParty(Transform defeated)
        {
            if (!partyCheckpoint.Restore(defeated, RestoreCheckpointWorld, PlaceCheckpointMember)) return false;
            Physics.SyncTransforms();
            Say("Фрэнк поймал вас. Команда вернулась к чекпоинту.");
            return true;
        }

        void RestoreCheckpointWorld(CheckpointWorld state)
        {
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
