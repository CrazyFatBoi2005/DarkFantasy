using Bindings = DarkFantasy.UI.ControlBindings;
using System;
using DarkFantasy.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Hints
{
    public sealed partial class HintDirector
    {
        private readonly Dictionary<uint, HintClientRun> clientRuns = new Dictionary<uint, HintClientRun>();
        private readonly List<HintClientRun> runScratch = new List<HintClientRun>();
        private HintShieldPool shields;
        private Transform visualsRoot;
        private GUIStyle skipStyle;
        private Font skipFont;
        private bool clientReady;

        /// <summary>Runs this machine currently shows (a personal run of another player is never here).</summary>
        public int ClientRunCount => clientRuns.Count;
        public bool TryGetClientRun(uint runId, out HintClientRun run) => clientRuns.TryGetValue(runId, out run);
        public IEnumerable<HintClientRun> ClientRuns => clientRuns.Values;
        public HintShieldPool Shields => shields;
        /// <summary>Hits reported by this machine's ravens (diagnostics for the lab and tests).</summary>
        public int LocalHitCount { get; private set; }
        /// <summary>Shield effects shown on this machine, local and relayed.</summary>
        public int ShieldsShown { get; private set; }

        private void InitializeClient()
        {
            if (clientReady) return;
            clientReady = true;
            var root = new GameObject("Hint client visuals");
            root.transform.SetParent(transform, false);
            visualsRoot = root.transform;
            shields = new HintShieldPool(visualsRoot, shieldPrefab, maxLiveShields);
        }

        /// <summary>Removes every raven, subtitle, sound and focus lease this machine holds for hints. Releases only its own leases.</summary>
        private void TeardownClient()
        {
            if (clientRuns.Count > 0)
            {
                runScratch.Clear(); runScratch.AddRange(clientRuns.Values);
                foreach (var run in runScratch) { try { run.Dispose(); } catch (Exception e) { Debug.LogException(e); } }
                clientRuns.Clear();
            }
            shields?.Dispose(); shields = null;
            if (visualsRoot != null) { if (Application.isPlaying) Destroy(visualsRoot.gameObject); else DestroyImmediate(visualsRoot.gameObject); visualsRoot = null; }
            clientReady = false;
        }

        // ------------------------------------------------------------------ messages from the server

        private void ClientOnRunStart(HintRunStartMsg message)
        {
            if (!clientReady) InitializeClient();
            // A duplicate packet must never create a second raven.
            if (clientRuns.ContainsKey(message.RunId)) return;
            try
            {
                var prefab = ravenPrefab ? ravenPrefab : Resources.Load<GameObject>("Raven_V19");
                var run = new HintClientRun(this, message, prefab, visualsRoot);
                clientRuns[message.RunId] = run;
                if (run.Problem != null)
                    Debug.LogWarning("[Hints] Run " + message.RunId + " of encounter '" + message.EncounterId + "' cannot be presented properly: " + run.Problem + ".", this);
                ReportPresentation(message.RunId, run.Problem == null ? PresentationOk : PresentationDegraded, run.Problem);
            }
            catch (Exception e)
            {
                Debug.LogError("[Hints] Run " + message.RunId + " of encounter '" + message.EncounterId + "' failed to start on this client: " + e.Message, this);
                Debug.LogException(e, this);
                ReportPresentation(message.RunId, PresentationFailed, e.Message);
            }
        }

        private void ClientOnPhase(uint runId, HintRunState phase, HintEndReason? reason)
        {
            if (!clientRuns.TryGetValue(runId, out var run)) return;
            if (phase == HintRunState.Done) { clientRuns.Remove(runId); run.Dispose(); return; }
            run.SetPhase(phase, reason);
        }

        private void ClientOnVotes(uint runId, int votes, int total)
        {
            if (clientRuns.TryGetValue(runId, out var run)) run.SetVotes(votes, total);
        }

        private void ClientOnShield(uint runId, Vector3 point, Vector3 normal)
        {
            if (clientRuns.ContainsKey(runId)) PlayShield(point, normal);
        }

        internal void PlayShield(Vector3 point, Vector3 normal)
        {
            if (shields == null) return;
            shields.Play(point, normal); ShieldsShown++;
        }

        internal void ReportRavenHit(uint runId, Vector3 point, Vector3 normal)
        {
            LocalHitCount++;
            if (!IsSpawned) return;
            if (IsServer) ServerAcceptHit(runId, point, normal, LocalClientId); else ReportHitRpc(runId, point, normal);
        }

        // ------------------------------------------------------------------ per frame

        private void ClientUpdate()
        {
            if (replicatedDirty) ApplyReplicated();
            if (!clientReady) return;
            float dt = Time.unscaledDeltaTime;
            if (clientRuns.Count > 0)
            {
                runScratch.Clear(); runScratch.AddRange(clientRuns.Values);
                foreach (var run in runScratch)
                {
                    try { run.Tick(dt); }
                    catch (Exception e)
                    {
                        // An error in one run must not leave a raven or a focus lock behind.
                        Debug.LogException(e, this);
                        clientRuns.Remove(run.RunId); run.Dispose();
                    }
                }
                PollSkipInput();
            }
            shields?.Tick();
        }

        private HintClientRun VotableRun()
        {
            foreach (var run in clientRuns.Values) if (run.CanVote) return run;
            return null;
        }

        private void PollSkipInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            var control = keyboard[SkipKey];
            if (control == null || !control.wasPressedThisFrame) return;
            RequestSkipCurrent();
        }

        /// <summary>Votes to skip the current speech of this machine's player (what the key does). False when nothing can be skipped.</summary>
        public bool RequestSkipCurrent()
        {
            var run = VotableRun();
            if (run == null || run.LocalVoted) return false;
            run.LocalVoted = true;
            RequestSkip(run.RunId);
            UiAudio.Play(UiCue.Confirm, .22f);
            return true;
        }

        // ------------------------------------------------------------------ small skip line (not a window)

        /// <summary>
        /// A key cap and one word at the bottom of the screen, in the dialogue font, scaled with the screen height. It sits below the subtitle strip
        /// (the strip starts about 14% above the bottom), so the two never overlap. Team speech adds the vote count N/M.
        /// </summary>
        private DarkFantasy.UI.UiOverlaySurface skipUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            var run=clientReady && clientRuns.Count>0?VotableRun():null;
            if(run==null || DarkFantasy.UI.WindowRouter.HasOpenWindows || DarkFantasy.UI.AdaptiveMainMenu.IsOpen || DarkFantasy.Castle.NecromancerOrb.ReservesEscape){skipUi?.Hide();return;}
            skipUi ??= new DarkFantasy.UI.UiOverlaySurface("Speech skip",230);
            float scale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            skipUi.Begin(scale);
            string label=run.LocalVoted?DarkFantasy.UI.UiLanguage.Text("ваш голос: пропустить","your vote: skip"):DarkFantasy.UI.UiLanguage.Text("пропустить","skip");
            if(run.IsTeam)label+=" · "+run.Votes+"/"+run.Listeners;
            if(skipUi.Hint("skip",new Rect(Screen.width/scale*.5f-190,Screen.height/scale-80,380,36),Bindings.Name(SkipKey),label))RequestSkipCurrent();
            skipUi.End();
        }

    }
}
