using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class FarmSheepRound
    {
        [Header("Frank's private inspection tutorial")]
        [SerializeField] private Transform frankYard, frankCoachingLook;
        [SerializeField, Range(4f, 5f)] private float coachingDelay = 4.5f;
        [SerializeField, Min(.1f)] private float lookSeconds = .65f;
        [SerializeField, Min(.1f)] private float instructionSeconds = 3.4f;
        [SerializeField, Min(.1f)] private float directionSeconds = 1.65f;
        [SerializeField, Min(1f)] private float coachingTurnSpeed = 540f;

        private struct InspectionClock
        {
            public int Index, Cue;
            public double Due, Ends;
            public bool Pointing;
        }

        [Serializable]
        private sealed class CoachingDialogue
        {
            public string healthy, anomalous, direction;
        }

        private CoachingDialogue coachingDialogue;
        private readonly Dictionary<ulong, InspectionClock> inspectionClocks = new();
        private readonly HashSet<ulong> coachedHealthy = new();
        private readonly HashSet<ulong> coachedAnomalous = new();
        private int nextCue;
        private int localCoachingIndex = -1, localCue, localCoachingPhase;
        private double localCoachingStart;
        private Vector3 localDestination;
        private EventFocusPlayer localFocus;
        private string localFocusId;
        private IDisposable localLine;

        private float CoachingDuration => 2f * lookSeconds + instructionSeconds + directionSeconds;

        private bool BeginInspectionClock(ulong client, int index)
        {
            if (!frankYard || CoachedFor(index).Contains(client)) return false;
            inspectionClocks[client] = new InspectionClock { Index = index, Due = NetworkManager.ServerTime.Time + coachingDelay };
            return true;
        }

        private void AdvanceCoaching(int index, SheepState state)
        {
            if (!inspectionClocks.TryGetValue(state.Owner, out var clock) || clock.Index != index) return;
            double now = NetworkManager.ServerTime.Time;
            if (!state.Coaching)
            {
                if (now < clock.Due) return;
                bool anomaly = animals[index].IsAnomalous;
                var destination = DestinationHint(anomaly);
                if (!destination)
                {
                    inspectionClocks.Remove(state.Owner);
                    state.AwaitingCoaching = false;
                    flock[index] = state;
                    return;
                }

                state.Coaching = true;
                flock[index] = state;
                clock.Cue = ++nextCue;
                clock.Ends = now + CoachingDuration;
                inspectionClocks[state.Owner] = clock;
                BeginCoachingRpc(index, clock.Cue, now, destination.Anchor + Vector3.up * 1.2f,
                    RpcTarget.Single(state.Owner, RpcTargetUse.Temp));
            }
            else if (now >= clock.Ends)
            {
                state.Coaching = false;
                state.AwaitingCoaching = false;
                flock[index] = state;
                CoachedFor(index).Add(state.Owner);
                if (!clock.Pointing) ShowDestinationHint(state.Owner, animals[index].IsAnomalous);
                StopCoaching(state.Owner);
            }
            else if (!clock.Pointing && now >= clock.Ends - lookSeconds - directionSeconds)
            {
                clock.Pointing = true;
                inspectionClocks[state.Owner] = clock;
                ShowDestinationHint(state.Owner, animals[index].IsAnomalous);
            }
        }

        private void StopCoaching(ulong client)
        {
            if (inspectionClocks.Remove(client, out var clock) && clock.Cue != 0 && Player(client))
                StopCoachingRpc(clock.Cue, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        private HashSet<ulong> CoachedFor(int index)
            => animals[index].IsAnomalous ? coachedAnomalous : coachedHealthy;

        private void ResetCoaching(ulong[] healthy, ulong[] anomalous)
        {
            foreach (var client in new List<ulong>(inspectionClocks.Keys)) StopCoaching(client);
            foreach (var client in new List<ulong>(destinationHints.Keys)) ReleaseDestinationHint(client);
            coachedHealthy.Clear();
            coachedAnomalous.Clear();
            coachedHealthy.UnionWith(healthy);
            coachedAnomalous.UnionWith(anomalous);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void BeginCoachingRpc(int index, int cue, double start, Vector3 destination, RpcParams rpc = default)
        {
            EndLocalCoaching();
            if (coachingDialogue == null)
            {
                var asset = frank.NpcDialogue("coaching");
                if (!asset) asset = Resources.Load<TextAsset>("FarmFrankCoaching");
                if (asset) coachingDialogue = JsonUtility.FromJson<CoachingDialogue>(asset.text);
            }
            localCoachingIndex = index;
            localCue = cue;
            localCoachingStart = start;
            localDestination = destination;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void StopCoachingRpc(int cue, RpcParams rpc = default)
        {
            if (cue == localCue) EndLocalCoaching();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void SkipCoachingLineRpc(int cue, int phase, RpcParams rpc = default)
        {
            ulong client = rpc.Receive.SenderClientId;
            double now = NetworkManager.ServerTime.Time;
            if (!inspectionClocks.TryGetValue(client, out var clock) || clock.Cue != cue || now >= clock.Ends)
                return;

            if (phase == 2 && now >= clock.Ends - CoachingDuration + lookSeconds && now < clock.Ends - directionSeconds)
            {
                clock.Ends = now + directionSeconds;
                if (!clock.Pointing) ShowDestinationHint(client, animals[clock.Index].IsAnomalous);
                clock.Pointing = true;
                inspectionClocks[client] = clock;
                MoveCoachingClockRpc(cue, clock.Ends - CoachingDuration, RpcTarget.Single(client, RpcTargetUse.Temp));
            }
            else if (phase == 4 && now >= clock.Ends - directionSeconds)
            {
                clock.Ends = now;
                inspectionClocks[client] = clock;
            }
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void MoveCoachingClockRpc(int cue, double start, RpcParams rpc = default)
        {
            if (localCoachingIndex >= 0 && localCue == cue) localCoachingStart = start;
        }

        private void UpdateLocalCoaching()
        {
            if (localCoachingIndex < 0) return;
            var body = NetworkManager.LocalClient?.PlayerObject;
            double elapsed = NetworkManager.ServerTime.Time - localCoachingStart;
            if (!body || !SkeletonBody.AllowsBodyInput(body) || elapsed >= CoachingDuration ||
                CheckpointLevel && CheckpointLevel.PartyFailurePlaying)
            {
                EndLocalCoaching();
                return;
            }

            int phase = CoachingPhase(elapsed, lookSeconds, instructionSeconds);
            if (phase == localCoachingPhase) return;
            int previous = localCoachingPhase;
            localCoachingPhase = phase;
            int cue = localCue;
            var voice = frank.VoiceFor(frank.SpeakerName);
            switch (phase)
            {
                case 1:
                    var anchor = frankCoachingLook ? frankCoachingLook : frankActor;
                    FocusCoaching(body, anchor, anchor.position, "frank");
                    break;
                case 2:
                    var instruction = animals[localCoachingIndex].IsAnomalous ? coachingDialogue?.anomalous : coachingDialogue?.healthy;
                    localLine = DialogueSpeech.ShowVoicedSubtitle(frank.SpeakerName, instruction, instructionSeconds,
                        onAdvance: () => SkipCoachingLineRpc(cue, 2), profile: voice);
                    break;
                case 3:
                    localLine?.Dispose();
                    localLine = null;
                    FocusCoaching(body, null, localDestination, "destination");
                    break;
                case 4:
                    if (previous != 3)
                    {
                        localLine?.Dispose();
                        FocusCoaching(body, null, localDestination, "destination");
                    }
                    localLine = DialogueSpeech.ShowVoicedSubtitle(frank.SpeakerName, coachingDialogue?.direction, directionSeconds,
                        onAdvance: () => SkipCoachingLineRpc(cue, 4), profile: voice);
                    break;
            }
        }

        public static int CoachingPhase(double elapsed, float turn, float instruction)
            => elapsed < turn ? 1 : elapsed < turn + instruction ? 2 : elapsed < 2f * turn + instruction ? 3 : 4;

        private void FocusCoaching(NetworkObject body, Transform target, Vector3 point, string step)
        {
            if (localFocus && localFocusId != null) localFocus.Complete(localFocusId);
            localFocus = body.GetComponent<EventFocusPlayer>();
            if (!localFocus) localFocus = body.gameObject.AddComponent<EventFocusPlayer>();
            var skeleton = body.GetComponent<SkeletonBody>();
            var camera = skeleton && skeleton.PlayerView ? skeleton.PlayerView : body.GetComponentInChildren<Camera>();
            localFocus.SetView(camera);
            localFocusId = $"farm-sheep-coaching-{localCue}-{step}";
            localFocus.Begin(localFocusId, target, point, coachingTurnSpeed, CoachingDuration);
        }

        private void EndLocalCoaching()
        {
            localLine?.Dispose();
            if (localFocus && localFocusId != null) localFocus.Complete(localFocusId);
            localLine = null;
            localFocus = null;
            localFocusId = null;
            localCoachingIndex = -1;
            localCoachingPhase = 0;
        }
    }
}
