using System;
using System.Collections.Generic;
using DarkFantasy.Dialogue;
using DarkFantasy.EventFocus;
using DarkFantasy.Rendering;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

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
        private const float ScheduleLeadSeconds = .4f;
        private const float ViewWarmupSeconds = .6f;
        private const float WarmupFrameGap = .20f;

        [Header("Portal introduction")]
        [SerializeField] private ConveyorLevel arrivalLevel;
        [SerializeField] private Transform arrivalHouseTarget;
        [SerializeField] private Transform arrivalHouseView;
        [SerializeField, Min(1f)] private float arrivalTurnSpeed = 220f;
        [SerializeField, Min(1f)] private float arrivalCharsPerSecond = 15f;
        [SerializeField, Min(1f)] private float arrivalMinimumLineSeconds = 2f;

        private readonly HashSet<ulong> pendingArrivals = new();
        private readonly HashSet<ulong> introduced = new();
        private IntroLine[] introLines;
        private float[] lineEnds;
        private int minimumArrivalPlayers = 1;
        private bool readinessSent;
        private double ownerViewReadyAt;
        private double ownerFrameAt;
        private double localStart = -1;
        private double departureAt = double.NaN;
        private double lastPresentationTime;
        private float skippedReadingSeconds;
        private bool introFocusStarted, arrivalEffectFinished;
        private RavenPortalTransition portalTransition;
        private int localLineIndex = -1;
        private EventFocusPlayer localIntroFocus;
        private IDisposable localSubtitle;
        private Camera framedCamera;
        private Vector3 previousEyePosition;
        private Quaternion previousEyeRotation;

        internal bool ShowingIntro => localIntroFocus && localIntroFocus.ActiveEventId == IntroFocusId;

        private bool IntroConfigured => arrivalLevel && arrivalHouseTarget && arrivalHouseView && swivel && lineEnds != null;

        internal void ExpectArrivalParty(bool solo) => minimumArrivalPlayers = solo ? 1 : 2;

        private void PrepareIntro()
        {
            readinessSent = false;
            ownerViewReadyAt = double.PositiveInfinity;
            ownerFrameAt = double.NegativeInfinity;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (FarmSheepPlaytest.SkipRavenWarmup || arrivalLevel && arrivalLevel.LowerPreviewActive) return;
#endif
            var arrivalDialogue = npc ? npc.Dialogue("arrival") : null;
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

            if (IsClient && IntroConfigured && VisualRoot)
            {
                var (center, _) = RavenAuraFeature.GetEnvelope(VisualRoot, swivel);
                portalTransition = new RavenPortalTransition(transform, center);
                SetRavenVisible(false);
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IntroConfigured) return;
            if (arrivalLevel.CanPlayArrivalIntro)
            {
                double viewTime = Time.unscaledTimeAsDouble;
                if (IsClient && !readinessSent && NetworkManager.IsConnectedClient &&
                    viewTime >= ownerViewReadyAt && viewTime - ownerFrameAt <= WarmupFrameGap)
                {
                    portalTransition?.FinishWarmup();
                    readinessSent = true;
                    ArrivalReadyRpc();
                }
                if (IsServer) ScheduleArrivals();
            }
            else
            {
                if (IsServer) pendingArrivals.Clear();
                portalTransition?.FinishWarmup();
                if (localStart >= 0) CancelLocalIntro();
            }

            if (!IsClient) return;
            // Clock correction must not back up the subtitle or replay a transition already seen.
            double now = Math.Max(lastPresentationTime, NetworkManager.ServerTime.Time);
            lastPresentationTime = now;
            if (localStart >= 0) AdvanceLocalIntro(now);
            if (!double.IsNaN(departureAt)) SampleDeparture(now);
        }

        private void ScheduleArrivals()
        {
            if (pendingArrivals.Count == 0) return;
            pendingArrivals.RemoveWhere(id => !NetworkManager.ConnectedClients.ContainsKey(id));
            int required = Mathf.Max(minimumArrivalPlayers, NetworkManager.ConnectedClients.Count);
            if (pendingArrivals.Count == 0 || (introduced.Count == 0 && pendingArrivals.Count < required)) return;

            // Schedule after each arriving owner has rendered a world frame, including cold-loading peers.
            double start = NetworkManager.ServerTime.Time + ScheduleLeadSeconds;
            foreach (ulong id in pendingArrivals)
            {
                StartIntroRpc(start, RpcTarget.Single(id, RpcTargetUse.Temp));
                introduced.Add(id);
            }
            pendingArrivals.Clear();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        private void ArrivalReadyRpc(RpcParams rpc = default)
        {
            ulong id = rpc.Receive.SenderClientId;
            if (arrivalLevel && arrivalLevel.CanPlayArrivalIntro && !introduced.Contains(id)
                && NetworkManager.ConnectedClients.TryGetValue(id, out var client)
                && client.PlayerObject && client.PlayerObject.IsSpawned)
                pendingArrivals.Add(id);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void StartIntroRpc(double start, RpcParams rpc = default)
        {
            if (localStart >= 0) return;
            localStart = start;
            lastPresentationTime = double.NegativeInfinity;
        }

        private void AdvanceLocalIntro(double now)
        {
            float elapsed = (float)(now - localStart);
            if (elapsed < -RavenPortalTransition.Preparation) return;
            if (introFocusStarted && !ShowingIntro)
            {
                CancelLocalIntro();
                return;
            }

            // If this client stalled before drawing the reveal, give it the complete opening beat.
            if (!arrivalEffectFinished && VisualRoot && !VisualRoot.gameObject.activeSelf &&
                elapsed >= RavenPortalTransition.FirstLineDelay)
            {
                localStart = now;
                elapsed = 0;
            }

            if (!introFocusStarted)
            {
                var owner = NetworkManager.LocalClient?.PlayerObject;
                if (!owner || !owner.TryGetComponent(out localIntroFocus) ||
                    !localIntroFocus.Begin(IntroFocusId, transform, swivel.position, arrivalTurnSpeed,
                        lineEnds[^1] + RavenPortalTransition.FirstLineDelay + RavenPortalTransition.Preparation * 2 + 3f,
                        useSimulationClock: true, playCue: false))
                    return;
                introFocusStarted = true;
            }

            if (!arrivalEffectFinished)
            {
                SetRavenVisible(elapsed >= 0);
                portalTransition?.Sample(elapsed, departing: false);
                arrivalEffectFinished = elapsed >= RavenPortalTransition.Lifetime;
            }

            // The focus target stays alive while the model is hidden. Aim at the head position on that target.
            localIntroFocus.AimAtDuring(transform, swivel.position);
            float reading = elapsed - RavenPortalTransition.FirstLineDelay + skippedReadingSeconds;
            if (reading < 0) return;
            int line = Array.FindIndex(lineEnds, end => reading < end);
            if (line < 0)
            {
                if (double.IsNaN(departureAt))
                {
                    double speechEnd = localStart + RavenPortalTransition.FirstLineDelay + lineEnds[^1] - skippedReadingSeconds;
                    departureAt = Math.Max(speechEnd, localStart + RavenPortalTransition.Lifetime) +
                        RavenPortalTransition.Preparation;
                    localSubtitle?.Dispose();
                    localSubtitle = null;
                }
                return;
            }

            var current = introLines[line];
            localIntroFocus.AimAtDuring(transform, current.lookAtHouse ? arrivalHouseTarget.position : swivel.position);
            if (line == localLineIndex) return;
            localLineIndex = line;
            localSubtitle?.Dispose();
            // Use the shared clock for pacing and keep each player's line advances local.
            localSubtitle = DialogueSpeech.ShowVoicedSubtitle(npc.SpeakerName, current.text, lineEnds[line] - reading + 1f,
                onAdvance: () => SkipIntroLine(line), profile: npc.Voice);
        }

        private void SkipIntroLine(int line)
        {
            if (localStart < 0 || localLineIndex != line) return;
            double now = Math.Max(lastPresentationTime, NetworkManager.ServerTime.Time);
            const float nextLineOffset = .001f;
            skippedReadingSeconds = Mathf.Max(skippedReadingSeconds,
                lineEnds[line] + nextLineOffset - ((float)(now - localStart) - RavenPortalTransition.FirstLineDelay));
            AdvanceLocalIntro(now);
        }

        private void SampleDeparture(double now)
        {
            float age = (float)(now - departureAt);
            portalTransition?.Sample(age, departing: true);
            if (age >= 0 && localStart >= 0)
            {
                SetRavenVisible(false);
                EndLocalIntro();
            }
            if (age >= RavenPortalTransition.Lifetime)
                departureAt = double.NaN;
        }

        private void SetRavenVisible(bool visible)
        {
            if (!VisualRoot || VisualRoot.gameObject.activeSelf == visible) return;
            VisualRoot.gameObject.SetActive(visible);
            if (visible && VisualRoot.GetComponentInChildren<ParticleSystem>() is { } cuff)
                cuff.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void CancelLocalIntro()
        {
            SetRavenVisible(false);
            portalTransition?.Sample(RavenPortalTransition.Lifetime, departing: false);
            departureAt = double.NaN;
            EndLocalIntro();
        }

        private void ReleasePortalTransition()
        {
            CancelLocalIntro();
            portalTransition?.Dispose();
            portalTransition = null;
        }

        private void EndLocalIntro()
        {
            localSubtitle?.Dispose();
            if (localIntroFocus) localIntroFocus.Complete(IntroFocusId);
            localSubtitle = null;
            localIntroFocus = null;
            localLineIndex = -1;
            localStart = -1;
            skippedReadingSeconds = 0f;
            introFocusStarted = arrivalEffectFinished = false;
        }

        private void FrameArrivalHouse(ScriptableRenderContext _, Camera camera)
        {
            if (!ShowingIntro || camera != localIntroFocus.View || localLineIndex < 0
                || !introLines[localLineIndex].lookAtHouse) return;
            // From the portal the trees hide the facade. Show it with the owner's existing world camera.
            framedCamera = camera;
            camera.transform.GetPositionAndRotation(out previousEyePosition, out previousEyeRotation);
            camera.transform.SetPositionAndRotation(arrivalHouseView.position, arrivalHouseView.rotation);
        }

        private void FinishArrivalFrame(ScriptableRenderContext _, Camera camera)
        {
            if (framedCamera == camera) StopArrivalFraming();
            if (readinessSent || !IsSpawned || !IsClient || !IntroConfigured) return;
            var owner = NetworkManager.LocalClient?.PlayerObject;
            if (!owner || !owner.TryGetComponent<EventFocusPlayer>(out var focus) || camera != focus.View) return;
            double now = Time.unscaledTimeAsDouble;
            if (now - ownerFrameAt > WarmupFrameGap)
                ownerViewReadyAt = now + ViewWarmupSeconds;
            ownerFrameAt = now;
        }

        private void StopArrivalFraming()
        {
            if (framedCamera)
                framedCamera.transform.SetPositionAndRotation(previousEyePosition, previousEyeRotation);
            framedCamera = null;
        }

        public override void OnNetworkDespawn()
        {
            pendingArrivals.Clear();
            introduced.Clear();
            if (IntroConfigured) ReleasePortalTransition();
            StopArrivalFraming();
        }
    }
}
