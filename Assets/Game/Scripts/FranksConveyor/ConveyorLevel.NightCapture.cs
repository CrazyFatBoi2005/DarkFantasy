using System;
using DarkFantasy.EventFocus;
using DarkFantasy.Frank;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Skeleton;
using DarkFantasy.UI;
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
        [Tooltip("Time for the event focus to bring the window into view before Frank appears.")]
        [SerializeField, Min(0f)] private float nightAnticipation = .24f;
        [SerializeField, Min(.01f)] private float nightLungeTime = .13f;
        [SerializeField, Min(0f)] private float nightLungeDistance = .42f;
        [SerializeField, Min(.1f)] private float nightEscortSpeed = 2.75f;
        [SerializeField, Min(.1f)] private float nightGrabHold = .48f;
        [SerializeField, Min(.05f)] private float nightStrikeTime = .27f;
        [SerializeField, Min(.01f)] private float nightBlackoutFade = .085f;
        [Tooltip("Speed along the unseen part of the route while the captive is unconscious.")]
        [SerializeField, Min(.1f)] private float nightUnconsciousEscortSpeed = 9f;
        [SerializeField, Min(.1f)] private float nightWakeFade = .68f;
        [SerializeField, Range(0f, 1f)] private float nightScareVolume = .48f;
        [SerializeField, Range(0f, 1f)] private float nightStrikeVolume = .63f;
        [SerializeField, Min(.1f)] private float nightCageThrow = .38f;
        [SerializeField, Min(0f)] private float nightCageThrowHeight = .28f;
        [SerializeField, Min(.5f)] private float nightEscortDoorReach = 2.25f;
        [SerializeField, Range(0f, 1f)] private float nightCaptiveVolume = .65f;

        private FarmSheepRound.NightCaptureState nightCapture;
        private Transform nightCaptive;
        private Transform nightLockedCaptive;
        private IDisposable nightEscortLock, nightBlackoutInput;
        private FrankGrabPose nightGrabPose;
        private AudioSource nightCaptiveAudio;
        private AudioSource nightStrikeAudio;
        private AudioClip nightScareClip, nightStrikeClip;
        private float nextCreakTime;
        private float nightBlackout;
        private double nightWakeStarted;
        private bool nightPlayedScare, nightPlayedStrike;
        private bool nightCaptureBound;
        private bool nightCompletedArrival;

        internal bool NightCaptureConfigured => nightCaptureLadder && nightCaptureFocus && nightGrabPosition &&
            nightThreshold && nightCageArrival && nightCageDoor && nightCellKey && frank;
        internal bool NightCaptureStarted => nightCapture.Stage != NightCaptureStage.Ready;
        internal bool NightLadderNeedsRaising => nightCaptureLadder && nightCaptureLadder.NeedsRaising;
        private bool NightCapturePending => NightCaptureConfigured && nightCapture.Stage < NightCaptureStage.Confined;
        internal bool ShouldCaptureAtLadder => NightCaptureConfigured && Escaping && sheep && !NightCaptureStarted;
        internal bool LocalCanReachCellLatch => player && IsNightCaptive(player) && IsNightSolo(player);
        internal bool LocalNightCaptureMiniScene => nightCaptive && nightCaptive == player &&
            (nightCapture.Stage == NightCaptureStage.Escorting || nightBlackout > 0f);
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
            // Acquire the staged hold before any focus time-out can restore movement to the captive.
            SetNightCapture(new FarmSheepRound.NightCaptureState
            {
                Stage = NightCaptureStage.Grabbed,
                Captive = victim.TryGetComponent<NetPlayer>(out var net) ? net.OwnerClientId : 0,
                GrabbedPosition = victim.position,
                Started = NightCaptureClock,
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
                nightScareClip = Resources.Load<AudioClip>("PartyFailure/FailureImpact");
                nightStrikeClip = Resources.Load<AudioClip>("Audio/StoneImpact");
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
                {
                    if (nightCaptive && nightCaptive == player)
                        nightBlackout = NightWakeOpacity((float)(NightCaptureClock - nightWakeStarted), nightWakeFade);
                    TickCaptiveSound();
                }
            }
        }

        private void TickNightEscort()
        {
            float elapsed = Mathf.Max(0f, (float)(NightCaptureClock - nightCapture.Started));
            if (elapsed < nightAnticipation) return;

            float sinceReveal = elapsed - nightAnticipation;
            float grabEnd = nightLungeTime + nightGrabHold;
            float thresholdDistance = Vector3.Distance(nightGrabPosition.position, nightThreshold.position);
            float thresholdTime = grabEnd + thresholdDistance / nightEscortSpeed;
            float strikeElapsed = sinceReveal - thresholdTime;
            float distance = Mathf.Min(thresholdDistance, Mathf.Max(0f, sinceReveal - grabEnd) * nightEscortSpeed)
                + Mathf.Max(0f, strikeElapsed - nightStrikeTime - nightBlackoutFade) * nightUnconsciousEscortSpeed;
            Pose escort = SampleNightEscort(distance, out float routeLength);
            bool striking = strikeElapsed >= 0f && strikeElapsed <= nightStrikeTime + nightBlackoutFade;
            if (striking) escort.rotation = nightGrabPosition.rotation;
            float lunge = Mathf.Clamp01(sinceReveal / nightLungeTime);
            if (lunge < 1f)
                escort.position -= nightGrabPosition.forward * (nightLungeDistance * (1f - Mathf.SmoothStep(0f, 1f, lunge)));

            frank.transform.SetPositionAndRotation(escort.position, escort.rotation);
            if (!frank.activeSelf) frank.SetActive(true);
            if (!nightPlayedScare)
            {
                nightPlayedScare = true;
                if (sinceReveal < grabEnd && nightScareClip && player &&
                    player.TryGetComponent<EventFocusPlayer>(out var focus) && focus.IsFocusing)
                    AudioSource.PlayClipAtPoint(nightScareClip, nightGrabPosition.position, nightScareVolume);
            }

            if (HuntAuthority)
            {
                float doorReachSquared = nightEscortDoorReach * nightEscortDoorReach;
                foreach (var door in nightEscortDoors)
                    if (door && !door.Open && (door.transform.position - escort.position).sqrMagnitude <= doorReachSquared)
                        door.SetOpen(true);
                if (nightCapture.Stage == NightCaptureStage.Grabbed)
                {
                    var next = nightCapture;
                    next.LadderFallen = true;
                    if (strikeElapsed >= 0f) next.Stage = NightCaptureStage.Escorting;
                    if (!next.Equals(nightCapture)) SetNightCapture(next, nightCaptive);
                    if (next.Stage == NightCaptureStage.Escorting) nightCaptureFocus.Complete();
                }
            }

            if (nightCaptive == player) PresentNightKnockout(strikeElapsed);

            Vector3 grip = escort.position + escort.rotation * (striking
                ? new Vector3(-.20f, -.46f, .54f)
                : new Vector3(-.48f, -.46f, -.32f));
            float throwTime = strikeElapsed - nightStrikeTime - nightBlackoutFade
                - Mathf.Max(0f, routeLength - thresholdDistance) / nightUnconsciousEscortSpeed;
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

            float gripProgress = Mathf.Clamp01(sinceReveal / nightLungeTime);
            Vector3 position = Vector3.Lerp(nightCapture.GrabbedPosition, grip, gripProgress);
            PlaceNightCaptive(new Pose(position, escort.rotation));
            if (nightGrabPose)
                nightGrabPose.PresentNightEscort(nightCaptive, frank.transform, gripProgress,
                    striking ? Mathf.Clamp01(strikeElapsed / nightStrikeTime) : -1f);
        }

        private void PresentNightKnockout(float strikeElapsed)
        {
            float sinceImpact = strikeElapsed - nightStrikeTime;
            nightBlackout = NightKnockoutOpacity(sinceImpact, nightBlackoutFade);
            if (strikeElapsed < 0f) return;
            // The owner already has an action lock. This lease also hides local gameplay prompts during the cut.
            nightBlackoutInput ??= GameplayInputGate.Acquire();
            if (sinceImpact < 0f) return;
            if (nightPlayedStrike) return;
            nightPlayedStrike = true;
            if (sinceImpact > .3f) return;
            if (!nightStrikeAudio)
            {
                nightStrikeAudio = gameObject.AddComponent<AudioSource>();
                nightStrikeAudio.playOnAwake = false;
                nightStrikeAudio.spatialBlend = 0f;
                nightStrikeAudio.pitch = .76f;
            }
            if (nightStrikeClip) nightStrikeAudio.PlayOneShot(nightStrikeClip, nightStrikeVolume);
        }

        public static float NightKnockoutOpacity(float sinceImpact, float fade) =>
            Mathf.Clamp01(sinceImpact / Mathf.Max(.001f, fade));

        public static float NightWakeOpacity(float sinceArrival, float fade) =>
            1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(sinceArrival / Mathf.Max(.001f, fade)));

        private void DrawNightBlackout()
        {
            if (nightBlackout <= 0f || Event.current.type != EventType.Repaint) return;
            int depth = GUI.depth;
            Color colour = GUI.color;
            try
            {
                GUI.depth = -9000;
                GUI.color = new Color(0f, 0f, 0f, nightBlackout);
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            }
            finally
            {
                GUI.color = colour;
                GUI.depth = depth;
            }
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
                if (nightCaptive == player)
                {
                    nightWakeStarted = NightCaptureClock;
                    nightBlackout = 1f;
                }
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
            nightBlackout = 0f;
            nightPlayedScare = nightPlayedStrike = false;
            if (nightStrikeAudio && nightStrikeAudio.isPlaying) nightStrikeAudio.Stop();
            if (nightCaptiveAudio && nightCaptiveAudio.isPlaying) nightCaptiveAudio.Stop();
        }

        private void ReleaseNightEscort()
        {
            if (nightGrabPose) nightGrabPose.ReleaseNightEscort();
            nightEscortLock?.Dispose();
            nightEscortLock = null;
            ReleaseNightBlackoutInput();
            nightLockedCaptive = null;
        }

        private void ReleaseNightBlackoutInput()
        {
            nightBlackoutInput?.Dispose();
            nightBlackoutInput = null;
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
