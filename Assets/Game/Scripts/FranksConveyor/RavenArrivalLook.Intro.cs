using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.FranksConveyor
{
    public sealed partial class RavenArrivalLook
    {
        [Serializable]
        private sealed class IntroLine
        {
            public string text;
            public bool lookAtHouse;
        }

        [Serializable]
        private sealed class IntroScript
        {
            public IntroLine[] lines;
        }

        private const string IntroFocusId = "farm.arrival.raven";
        private const string IntroSpeaker = "Ворон";
        private const float ScheduleLeadSeconds = .25f;

        [Header("Portal introduction")]
        [SerializeField] private ConveyorLevel arrivalLevel;
        [SerializeField] private TextAsset arrivalDialogue;
        [SerializeField] private Transform arrivalHouseTarget;
        [SerializeField, Min(1f)] private float arrivalTurnSpeed = 220f;
        [SerializeField, Min(1f)] private float arrivalCharsPerSecond = 15f;
        [SerializeField, Min(1f)] private float arrivalMinimumLineSeconds = 2f;

        private readonly HashSet<ulong> pendingArrivals = new();
        private IntroLine[] introLines;
        private float[] lineEnds;
        private int minimumArrivalPlayers = 1;
        private bool introScheduled;
        private double localStart = -1;
        private int localLineIndex = -1;
        private EventFocusPlayer localIntroFocus;
        private IDisposable localSubtitle;

        internal bool ShowingIntro => localIntroFocus && localIntroFocus.ActiveEventId == IntroFocusId;

        private bool IntroConfigured => arrivalLevel && arrivalHouseTarget && swivel && lineEnds != null;

        internal void ExpectArrivalParty(bool solo) => minimumArrivalPlayers = solo ? 1 : 2;

        internal void RecordArrival(ulong client)
        {
            if (IsServer) pendingArrivals.Add(client);
        }

        private void PrepareIntro()
        {
            introScheduled = false;
            if (!arrivalDialogue) return;
            introLines = JsonUtility.FromJson<IntroScript>(arrivalDialogue.text)?.lines;
            if (introLines == null || introLines.Length == 0) return;
            lineEnds = new float[introLines.Length];
            float end = 0f;
            for (int i = 0; i < introLines.Length; i++)
            {
                end += DialogueTiming.ReadingSeconds(introLines[i].text, arrivalMinimumLineSeconds, arrivalCharsPerSecond);
                lineEnds[i] = end;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IntroConfigured) return;
            if (!arrivalLevel.CanPlayArrivalIntro)
            {
                if (IsServer) pendingArrivals.Clear();
                EndLocalIntro();
                return;
            }

            if (IsServer) ScheduleArrivals();
            if (IsClient && localStart >= 0) AdvanceLocalIntro();
        }

        private void ScheduleArrivals()
        {
            if (pendingArrivals.Count == 0) return;
            pendingArrivals.RemoveWhere(id => !NetworkManager.ConnectedClients.ContainsKey(id));
            if (pendingArrivals.Count == 0 || (!introScheduled && pendingArrivals.Count < minimumArrivalPlayers)) return;

            // The spawn callback is delivered after each client has synchronized the authored scene.
            // Give the whole arriving group the same clock so camera cues and sentences stay together.
            double start = NetworkManager.ServerTime.Time + ScheduleLeadSeconds;
            foreach (ulong id in pendingArrivals)
                StartIntroRpc(start, RpcTarget.Single(id, RpcTargetUse.Temp));
            pendingArrivals.Clear();
            introScheduled = true;
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void StartIntroRpc(double start, RpcParams rpc = default)
        {
            if (localStart >= 0) return;
            localStart = start;
        }

        private void AdvanceLocalIntro()
        {
            double elapsed = NetworkManager.ServerTime.Time - localStart;
            if (elapsed < 0) return;
            int line = Array.FindIndex(lineEnds, end => elapsed < end);
            if (line < 0 || (localLineIndex >= 0 && !ShowingIntro))
            {
                EndLocalIntro();
                return;
            }

            if (localLineIndex < 0)
            {
                var owner = NetworkManager.LocalClient?.PlayerObject;
                if (!owner || !owner.TryGetComponent(out localIntroFocus) ||
                    !localIntroFocus.Begin(IntroFocusId, swivel, swivel.position, arrivalTurnSpeed,
                        lineEnds[^1] + 1f, useSimulationClock: true, playCue: false))
                    return;
            }

            var current = introLines[line];
            localIntroFocus.AimAtDuring(swivel, current.lookAtHouse ? arrivalHouseTarget.position : swivel.position);
            if (line == localLineIndex) return;
            localLineIndex = line;
            localSubtitle?.Dispose();
            // The shared clock, rather than the local overlay timer, ends each line.
            localSubtitle = DialogueSpeech.ShowSubtitle(IntroSpeaker, current.text, (float)(lineEnds[line] - elapsed) + 1f);
        }

        private void EndLocalIntro()
        {
            localSubtitle?.Dispose();
            if (localIntroFocus) localIntroFocus.Complete(IntroFocusId);
            localSubtitle = null;
            localIntroFocus = null;
            localLineIndex = -1;
            localStart = -1;
        }

        public override void OnNetworkDespawn()
        {
            pendingArrivals.Clear();
            EndLocalIntro();
        }
    }
}
