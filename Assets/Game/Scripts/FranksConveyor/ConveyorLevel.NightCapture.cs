using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Frank;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class ConveyorLevel
    {
        [Header("Night capture")]
        [SerializeField] private HouseWindowLadder nightCaptureLadder;
        [SerializeField] private EventFocusSource nightCaptureFocus;
        [Tooltip("Frank root poses. Threshold is the first waypoint beyond the window.")]
        [SerializeField] private Transform nightGrabPosition, nightThreshold;
        [SerializeField] private Transform[] nightEscortRoute = Array.Empty<Transform>();
        [SerializeField] private DoorInteract[] nightEscortDoors = Array.Empty<DoorInteract>();
        [Tooltip("Watcher foot position and initial gaze after landing in the cage.")]
        [SerializeField] private Transform nightCageArrival;
        [SerializeField] private DoorInteract nightCageDoor;
        [SerializeField] private ConveyorInteraction nightCellKey;
        [Tooltip("The first clip is captive-only ambience. Remaining clips are optional creaks.")]
        [SerializeField] private AudioClip[] nightCaptiveSounds = Array.Empty<AudioClip>();
        [SerializeField, Min(.1f)] private float nightEscortSpeed = 2.75f;
        [SerializeField, Min(.1f)] private float nightGrabHold = .48f;
        [SerializeField, Min(.1f)] private float nightCageThrow = .38f;
        [SerializeField, Min(0f)] private float nightCageThrowHeight = .28f;
        [SerializeField, Min(.5f)] private float nightEscortDoorReach = 2.25f;
        [SerializeField, Range(0f, 1f)] private float nightCaptiveVolume = .65f;

        private FarmSheepRound.NightCaptureState nightCapture;
        private Transform nightCaptive;
        private Transform nightLockedCaptive;
        private IDisposable nightEscortLock;
        private FrankGrabPose nightGrabPose;
        private AudioSource nightCaptiveAudio;
        private float nextCreakTime;
        private bool nightCaptureBound;
        private bool nightCompletedArrival;

        internal bool NightCaptureConfigured => nightCaptureLadder && nightCaptureFocus && nightGrabPosition &&
            nightThreshold && nightCageArrival && nightCageDoor && nightCellKey && frank;
        internal bool NightCaptureStarted => nightCapture.Stage != NightCaptureStage.Ready;
        internal bool NightLadderNeedsRaising => nightCaptureLadder && nightCaptureLadder.NeedsRaising;
        private bool NightCapturePending => NightCaptureConfigured && nightCapture.Stage < NightCaptureStage.Confined;
        internal bool ShouldCaptureAtLadder => NightCaptureConfigured && Escaping && sheep && !NightCaptureStarted;
        internal bool LocalCanReachCellLatch => player && IsNightCaptive(player) && IsNightSolo(player);
        private static double NightCaptureClock => EventFocusPlayer.Clock(useSimulationClock: true);

        public void ConfigureNightCapture(HouseWindowLadder ladder, EventFocusSource focus, Transform grabPosition,
            Transform threshold, Transform[] escortRoute, Transform cageArrival, DoorInteract cageDoor,
            ConveyorInteraction cageKey, AudioClip[] captiveSounds, DoorInteract[] escortDoors = null)
        {
            nightCaptureLadder = ladder;
            nightCaptureFocus = focus;
            nightGrabPosition = grabPosition;
            nightThreshold = threshold;
            nightEscortRoute = escortRoute ?? Array.Empty<Transform>();
            nightEscortDoors = escortDoors ?? Array.Empty<DoorInteract>();
            nightCageArrival = cageArrival;
            nightCageDoor = cageDoor;
            nightCellKey = cageKey;
            nightCaptiveSounds = captiveSounds ?? Array.Empty<AudioClip>();
        }

        internal bool IsNightCaptive(Transform member) => member && member == nightCaptive &&
            nightCapture.Stage is NightCaptureStage.Grabbed or NightCaptureStage.Escorting or NightCaptureStage.Confined;

        internal void RequestNightLadderCapture(ConveyorPlayerInteraction actor) =>
            RequestNightCapture(NightCaptureCommand.Climb, actor);

        internal void RequestNightLadderRaise(ConveyorPlayerInteraction actor) =>
            RequestNightCapture(NightCaptureCommand.RaiseLadder, actor);

        private void RequestNightCapture(NightCaptureCommand command, ConveyorPlayerInteraction actor)
        {
            if (!actor) return;
            if (HuntAuthority) UseNightCapture(command, actor);
            else if (sheepRound) sheepRound.RequestNightCapture(command);
        }

        internal bool CanUseNightCell(FarmAction action, ConveyorPlayerInteraction actor)
        {
            if (!NightCaptureConfigured || !actor || nightCapture.Stage != NightCaptureStage.Confined
                || PlayerActionLocks.Blocks(actor) || !SkeletonBody.AllowsBodyInput(actor)
                || !Escaping) return false;

            bool captive = IsNightCaptive(actor.transform);
            if (action == FarmAction.CellKey && (nightCapture.CellKeyTaken || captive)) return false;
            if (action == FarmAction.CellDoor && !(captive ? IsNightSolo(actor.transform) : nightCapture.CellKeyTaken))
                return false;

            var target = action == FarmAction.CellKey ? nightCellKey.transform : nightCageDoor.transform;
            var surface = target.GetComponent<Collider>();
            if (!surface) surface = target.GetComponentInChildren<Collider>();
            return surface && actor.CanReach(target, surface);
        }

        private bool IsNightSolo(Transform member)
        {
            if (!member) return false;
            foreach (var peer in NetPlayer.All)
                if (peer && peer.IsSpawned && peer.transform != member &&
                    peer.gameObject.scene == gameObject.scene && (!HuntAuthority || IsConnectedCarrier(peer.transform)))
                    return false;
            foreach (var other in partyCheckpoint.Members)
                if (other && other != member && (!HuntAuthority || IsConnectedCarrier(other))) return false;
            return true;
        }

        internal void UseNightCell(FarmAction action, ConveyorPlayerInteraction actor) =>
            RequestNightCapture(action == FarmAction.CellKey ? NightCaptureCommand.TakeKey : NightCaptureCommand.OpenCell, actor);

        internal void UseNightCapture(NightCaptureCommand command, ConveyorPlayerInteraction actor)
        {
            if (!NightCaptureConfigured || !HuntAuthority || rollbackPending || PartyFailurePlaying
                || !Escaping || !actor || actor.gameObject.scene != gameObject.scene
                || !IsHuntVictimAvailable(actor.transform)) return;
            switch (command)
            {
                case NightCaptureCommand.Climb:
                    if (ShouldCaptureAtLadder && nightCaptureLadder.CanStartNightCapture(actor))
                        BeginNightCapture(actor.transform);
                    break;
                case NightCaptureCommand.RaiseLadder:
                    if (nightCapture.Stage >= NightCaptureStage.Escorting && !IsNightCaptive(actor.transform)
                        && nightCaptureLadder.CanRaiseForNightCapture(actor))
                    {
                        var next = nightCapture;
                        next.LadderFallen = false;
                        SetNightCapture(next, nightCaptive);
                    }
                    break;
                case NightCaptureCommand.TakeKey:
                    if (CanUseNightCell(FarmAction.CellKey, actor))
                    {
                        var next = nightCapture;
                        next.CellKeyTaken = true;
                        SetNightCapture(next, nightCaptive);
                    }
                    break;
                case NightCaptureCommand.OpenCell:
                    if (CanUseNightCell(FarmAction.CellDoor, actor)) ReleaseNightCaptiveForExtraction();
                    break;
            }
        }

        private void BeginNightCapture(Transform victim)
        {
            if (skeletonWorld && victim.TryGetComponent<SkeletonBody>(out var body))
                skeletonWorld.DropHeldItems(body.BodyId);
            if (sheepCarrier == victim) DropRescuedSheep(nightCaptureLadder.NightSheepDropPoint);
            frank.transform.SetPositionAndRotation(nightGrabPosition.position, nightGrabPosition.rotation);
            frank.SetActive(true);
            // Acquire the staged hold before any focus time-out can restore movement to the captive.
            SetNightCapture(new FarmSheepRound.NightCaptureState
            {
                Stage = NightCaptureStage.Grabbed,
                Captive = victim.TryGetComponent<NetPlayer>(out var net) ? net.OwnerClientId : 0,
                GrabbedPosition = victim.position,
                Started = NightCaptureClock,
                LadderFallen = true,
            }, victim);
            // The shared focus follows escort time when a slow frame stalls traversal.
            nightCaptureFocus.Begin(nightCapture.Captive, useSimulationClock: true);
        }

        private void TickNightCapture()
        {
            if (!NightCaptureConfigured) return;
            if (!nightCaptureBound)
            {
                nightCaptureLadder.BindNightCapture(this);
                nightGrabPose = frank.GetComponentInChildren<FrankGrabPose>(true);
                nightCaptureBound = true;
            }
            if (!HuntAuthority && sheepRound)
            {
                var state = sheepRound.NightCapture;
                ApplyNightCapture(state, sheepRound.NightCapturePlayer(state.Captive));
            }

            if (nightCapture.Stage is NightCaptureStage.Grabbed or NightCaptureStage.Escorting)
            {
                if (!nightCaptive || HuntAuthority && !IsConnectedCarrier(nightCaptive))
                {
                    if (HuntAuthority)
                    {
                        ReleaseNightCaptiveForExtraction();
                        Pose patrolStart = SampleNightEscort(float.PositiveInfinity, out _);
                        frank.transform.SetPositionAndRotation(patrolStart.position, patrolStart.rotation);
                        BeginNightHousePatrol();
                    }
                    return;
                }
                TickNightEscort();
            }
            else if (nightCapture.Stage == NightCaptureStage.Confined)
            {
                if (HuntAuthority && !IsConnectedCarrier(nightCaptive))
                    ReleaseNightCaptiveForExtraction();
                else
                    TickCaptiveSound();
            }
        }

        private void TickNightEscort()
        {
            float elapsed = Mathf.Max(0f, (float)(NightCaptureClock - nightCapture.Started));
            float distance = Mathf.Max(0f, elapsed - nightGrabHold) * nightEscortSpeed;
            Pose escort = SampleNightEscort(distance, out float routeLength);
            if (HuntAuthority)
            {
                frank.transform.SetPositionAndRotation(escort.position, escort.rotation);
                float doorReachSquared = nightEscortDoorReach * nightEscortDoorReach;
                foreach (var door in nightEscortDoors)
                    if (door && !door.Open && (door.transform.position - escort.position).sqrMagnitude <= doorReachSquared)
                        door.SetOpen(true);
                if (nightCapture.Stage == NightCaptureStage.Grabbed &&
                    distance >= Vector3.Distance(nightGrabPosition.position, nightThreshold.position))
                {
                    var next = nightCapture;
                    next.Stage = NightCaptureStage.Escorting;
                    SetNightCapture(next, nightCaptive);
                    nightCaptureFocus.Complete();
                }
            }

            Vector3 grip = escort.position + escort.rotation * new Vector3(-.48f, -.46f, -.32f);
            float throwTime = elapsed - nightGrabHold - routeLength / nightEscortSpeed;
            if (throwTime > 0f)
            {
                if (nightGrabPose) nightGrabPose.ReleaseNightEscort();
                float progress = Mathf.Clamp01(throwTime / nightCageThrow);
                Vector3 toss = Vector3.Lerp(grip, nightCageArrival.position, progress);
                toss.y += Mathf.Sin(progress * Mathf.PI) * nightCageThrowHeight;
                PlaceNightCaptive(new Pose(toss, Quaternion.Slerp(escort.rotation, nightCageArrival.rotation, progress)));
                if (HuntAuthority && progress >= 1f) ConfineNightCaptive();
                return;
            }
            Vector3 position = Vector3.Lerp(nightCapture.GrabbedPosition, grip, Mathf.Clamp01(elapsed / nightGrabHold));
            PlaceNightCaptive(new Pose(position, escort.rotation));
            if (nightGrabPose) nightGrabPose.PresentNightEscort(nightCaptive, frank.transform, elapsed / nightGrabHold);
        }

        private Pose SampleNightEscort(float distance, out float length)
        {
            Vector3 previous = nightGrabPosition.position;
            Quaternion facing = nightGrabPosition.rotation;
            var pose = new Pose(previous, facing);
            float covered = 0f;
            for (int i = -1; i < nightEscortRoute.Length; i++)
            {
                Transform waypoint = i < 0 ? nightThreshold : nightEscortRoute[i];
                if (!waypoint) continue;
                Vector3 delta = waypoint.position - previous;
                float segment = delta.magnitude;
                if (segment <= .001f) continue;
                Vector3 heading = Vector3.ProjectOnPlane(delta, Vector3.up);
                Quaternion rotation = heading.sqrMagnitude > .001f ? Quaternion.LookRotation(heading) : facing;
                if (distance >= covered)
                {
                    float fraction = Mathf.Clamp01((distance - covered) / segment);
                    pose = new Pose(Vector3.Lerp(previous, waypoint.position, fraction),
                        Quaternion.Slerp(facing, rotation, Mathf.Clamp01(fraction * 4f)));
                }
                covered += segment;
                previous = waypoint.position;
                facing = rotation;
            }
            length = covered;
            return pose;
        }

        private void PlaceNightCaptive(Pose pose)
        {
            if (!nightCaptive) return;
            var controller = nightCaptive.GetComponent<CharacterController>();
            bool active = controller && controller.enabled;
            if (active) controller.enabled = false;
            nightCaptive.SetPositionAndRotation(pose.position, pose.rotation);
            if (active) controller.enabled = true;
        }

        private void ConfineNightCaptive()
        {
            if (nightCaptive && nightCaptive.TryGetComponent<NetPlayer>(out var net) && net.IsSpawned)
                net.Teleport(nightCageArrival.position, nightCageArrival.rotation);
            var next = nightCapture;
            next.Stage = NightCaptureStage.Confined;
            SetNightCapture(next, nightCaptive);
            nightCaptureFocus.Complete();
            BeginNightHousePatrol();
        }

        internal Transform ReleaseNightCaptiveForExtraction()
        {
            if (!NightCaptureStarted || nightCapture.Stage == NightCaptureStage.Resolved) return null;
            var released = nightCaptive;
            var next = nightCapture;
            next.Stage = NightCaptureStage.Resolved;
            next.Captive = FarmSheepRound.Nobody;
            SetNightCapture(next, null);
            nightCaptureFocus.Complete();
            return released;
        }

        internal void ResetNightCapture()
        {
            if (nightCaptureFocus) nightCaptureFocus.Complete();
            ReleaseNightEscort();
            if (nightCaptiveAudio) nightCaptiveAudio.Stop();
            if (!NightCaptureConfigured) return;
            SetNightCapture(default, null);
            nightCaptureLadder.SetNightFallen(false, snap: true);
        }

        private void SetNightCapture(FarmSheepRound.NightCaptureState next, Transform victim)
        {
            ApplyNightCapture(next, victim);
            if (HuntAuthority && sheepRound) sheepRound.PublishNightCapture(next);
        }

        private void ApplyNightCapture(FarmSheepRound.NightCaptureState next, Transform victim)
        {
            nightCapture = next;
            nightCaptive = next.Stage >= NightCaptureStage.Grabbed && next.Stage <= NightCaptureStage.Confined ? victim : null;
            nightCaptureLadder.SetNightFallen(next.LadderFallen);
            bool open = next.Stage is NightCaptureStage.Escorting or NightCaptureStage.Resolved;
            // The captive gets movement on arrival, so the gate must provide collision on that same frame.
            if (nightCageDoor.Open != open) nightCageDoor.SetOpen(open, snap: next.Stage == NightCaptureStage.Confined);
            if (nightCellKey.gameObject.activeSelf == next.CellKeyTaken)
                nightCellKey.gameObject.SetActive(!next.CellKeyTaken);

            bool escorting = next.Stage is NightCaptureStage.Grabbed or NightCaptureStage.Escorting;
            if (escorting && nightCaptive && nightLockedCaptive != nightCaptive)
            {
                ReleaseNightEscort();
                nightLockedCaptive = nightCaptive;
                var locks = nightCaptive.GetComponent<PlayerActionLocks>() ??
                    nightCaptive.gameObject.AddComponent<PlayerActionLocks>();
                nightEscortLock = locks.Acquire();
            }
            if (escorting) return;

            ReleaseNightEscort();
            if (next.Stage == NightCaptureStage.Confined && nightCaptive && !nightCompletedArrival)
            {
                nightCompletedArrival = true;
                PlaceNightCaptive(new Pose(nightCageArrival.position, nightCageArrival.rotation));
                if (nightCaptive.TryGetComponent<PlayerBodyMover>(out var mover))
                {
                    mover.ResetMotionAfterRecovery();
                    mover.SetEventFocusLook(nightCageArrival.rotation);
                }
                if (nightCaptive.TryGetComponent<SkeletonBody>(out var skeleton))
                    skeleton.SetEventFocusLook(nightCageArrival.rotation);
            }
            if (next.Stage == NightCaptureStage.Confined) return;
            nightCompletedArrival = false;
            if (nightCaptiveAudio && nightCaptiveAudio.isPlaying) nightCaptiveAudio.Stop();
        }

        private void ReleaseNightEscort()
        {
            if (nightGrabPose) nightGrabPose.ReleaseNightEscort();
            nightEscortLock?.Dispose();
            nightEscortLock = null;
            nightLockedCaptive = null;
        }

        private void TickCaptiveSound()
        {
            if (nightCaptive != player || !nightCaptive || nightCaptiveSounds.Length == 0 || !nightCaptiveSounds[0]) return;
            if (!nightCaptiveAudio)
            {
                nightCaptiveAudio = gameObject.AddComponent<AudioSource>();
                nightCaptiveAudio.spatialBlend = 0f;
                nightCaptiveAudio.playOnAwake = false;
                nightCaptiveAudio.loop = true;
                nightCaptiveAudio.volume = nightCaptiveVolume;
                nightCaptiveAudio.clip = nightCaptiveSounds[0];
            }
            if (!nightCaptiveAudio.isPlaying)
            {
                nightCaptiveAudio.Play();
                nextCreakTime = Time.time + 6f;
            }
            if (nightCaptiveSounds.Length < 2 || Time.time < nextCreakTime) return;
            var creak = nightCaptiveSounds[UnityEngine.Random.Range(1, nightCaptiveSounds.Length)];
            if (creak) nightCaptiveAudio.PlayOneShot(creak, .28f);
            nextCreakTime = Time.time + UnityEngine.Random.Range(6f, 10f);
        }
    }
}
