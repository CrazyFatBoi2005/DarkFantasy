using Bindings = DarkFantasy.UI.ControlBindings;
using System;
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
                var run = new HintClientRun(this, message, ravenPrefab, visualsRoot);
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
            var run = VotableRun();
            if (run == null || run.LocalVoted) return;
            run.LocalVoted = true;
            RequestSkip(run.RunId);
        }

        /// <summary>Votes to skip the current speech of this machine's player (what the key does). False when nothing can be skipped.</summary>
        public bool RequestSkipCurrent()
        {
            var run = VotableRun();
            if (run == null || run.LocalVoted) return false;
            run.LocalVoted = true;
            RequestSkip(run.RunId);
            return true;
        }

        // ------------------------------------------------------------------ small skip line (not a window)

        /// <summary>
        /// A key cap and one word at the bottom of the screen, in the dialogue font, scaled with the screen height. It sits below the subtitle strip
        /// (the strip starts about 14% above the bottom), so the two never overlap. Team speech adds the vote count N/M.
        /// </summary>
        private void OnGUI()
        {
            if (!clientReady || clientRuns.Count == 0) return;
            var run = VotableRun();
            if (run == null) return;
            var font = HintSpeechPresenter.Font;
            int size = Mathf.Max(14, Mathf.RoundToInt(Screen.height * .03f));
            if (skipStyle == null || skipFont != font)
            {
                skipFont = font;
                skipStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, font = font, richText = false, wordWrap = false, clipping = TextClipping.Overflow };
            }
            skipStyle.fontSize = size;
            string label = run.LocalVoted ? "your vote: skip" : "skip";
            if (run.IsTeam) label += "  " + run.Votes + "/" + run.Listeners;
            string key = Bindings.Name(SkipKey);
            float cap = size * 1.7f, gap = size * .5f;
            float labelWidth = skipStyle.CalcSize(new GUIContent(label)).x;
            float total = cap + gap + labelWidth;
            float x = (Screen.width - total) * .5f, y = Screen.height - size * 3.1f;
            var capRect = new Rect(x, y, cap, cap);
            var old = GUI.color;
            // dark plate with a thin warm rim: readable on any background, no bright fill
            GUI.color = new Color(.46f, .43f, .38f, run.LocalVoted ? .5f : .9f); GUI.DrawTexture(capRect, Texture2D.whiteTexture);
            var inner = new Rect(capRect.x + 2f, capRect.y + 2f, capRect.width - 4f, capRect.height - 4f);
            GUI.color = new Color(.035f, .032f, .030f, .96f); GUI.DrawTexture(inner, Texture2D.whiteTexture);
            GUI.color = old;
            skipStyle.alignment = TextAnchor.MiddleCenter; skipStyle.normal.textColor = new Color(.92f, .72f, .42f, 1f);
            GUI.Label(capRect, key, skipStyle);
            var labelRect = new Rect(x + cap + gap, y, labelWidth + 4f, cap);
            skipStyle.alignment = TextAnchor.MiddleLeft;
            skipStyle.normal.textColor = new Color(0f, 0f, 0f, .85f); GUI.Label(new Rect(labelRect.x + 2f, labelRect.y + 2f, labelRect.width, labelRect.height), label, skipStyle);
            skipStyle.normal.textColor = new Color(.82f, .79f, .70f, 1f); GUI.Label(labelRect, label, skipStyle);
        }
    }
}
