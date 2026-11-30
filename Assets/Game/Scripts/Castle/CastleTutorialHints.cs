using System;
using System.Collections.Generic;
using DarkFantasy.Hints;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Castle
{
    /// <summary>
    /// Server-side glue between the castle tutorial and the necromancer hints. It is a separate scene component: remove it (or leave the
    /// hint objects out) and the tutorial still runs with its plain collider gates. All teaching logic is in <see cref="CastleHintBridge"/>;
    /// this class only connects it to the controller's three events, the director and the clock, and hands the plain gates over on every
    /// peer once their hint barrier exists.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CastleTutorialHints : MonoBehaviour
    {
        [SerializeField] private TutorialVolume meetingHall;
        [SerializeField] private TutorialVolume orbRoom;
        [SerializeField, Min(.05f)] private float tickSeconds = .2f;

        private CastleTutorialController controller;
        private CastleHintBridge bridge;
        private CastleSessionRuntime runtime;
        private HintDirector wiredDirector;
        private bool wired;
        private float nextTick, nextHandover;
        private int resyncFrames = -1;

        public CastleHintBridge Bridge => bridge;

        private void Update()
        {
            var c = CastleTutorialController.Instance;
            if (c == null || !c.IsSpawned) return;
            if (Time.unscaledTime >= nextHandover) { nextHandover = Time.unscaledTime + .5f; HandOverGates(c); }
            var director = HintDirector.Instance;
            if (!c.IsServer || director == null || !director.IsServerActive) return;
            if (!wired) Wire(c, director);
            if (resyncFrames > 0 && --resyncFrames == 0) { resyncFrames = -1; bridge.Resync(); bridge.CatchUp(); }
            if (Time.unscaledTime >= nextTick) { nextTick = Time.unscaledTime + tickSeconds; bridge.Tick(Time.unscaledTimeAsDouble); }
        }

        private void Wire(CastleTutorialController c, HintDirector director)
        {
            controller = c;
            runtime = CastleSessionRuntime.Find(c.NetworkManager);
            var progress = new ControllerProgress(c, runtime, meetingHall, orbRoom);
            bridge = new CastleHintBridge(new DirectorPort(director), progress, () => Time.unscaledTimeAsDouble);
            c.ServerObstacleEntered += bridge.OnObstacleEntered;
            c.ServerStepCompleted += bridge.OnStepCompleted;
            c.ServerMistake += OnMistake;
            c.ServerStageChanged += bridge.OnStageChanged;
            c.ServerStepSkipped += bridge.OnStepSkipped;
            c.GroupDialogueStageReached += bridge.OnHallGathered;
            if (runtime != null) runtime.EconomyRestored += OnRestored;
            wiredDirector = director;
            director.BarrierCorrected += OnBarrierCorrected;
            wired = true;
            resyncFrames = 3;   // from real progress: a hub reloaded after a sortie must not replay anything
        }

        private static void OnBarrierCorrected(string barrierId, ulong client) =>
            Debug.LogWarning($"[CastleHints] The director put client {client} back at barrier '{barrierId}': the body crossed a closed barrier (walking cannot do that; a server teleport across it can).");

        private void OnMistake(ulong client, TutorialStep step) => bridge.OnMistake(client, step, Time.unscaledTimeAsDouble);
        private void OnRestored(RestoreCause cause) => bridge?.Resync();

        private void OnDestroy()
        {
            if (!wired) return;
            if (controller != null)
            {
                controller.ServerObstacleEntered -= bridge.OnObstacleEntered;
                controller.ServerStepCompleted -= bridge.OnStepCompleted;
                controller.ServerMistake -= OnMistake;
                controller.ServerStageChanged -= bridge.OnStageChanged;
                controller.ServerStepSkipped -= bridge.OnStepSkipped;
                controller.GroupDialogueStageReached -= bridge.OnHallGathered;
            }
            if (runtime != null) runtime.EconomyRestored -= OnRestored;
            if (wiredDirector != null) wiredDirector.BarrierCorrected -= OnBarrierCorrected;
        }

        /// <summary>Every peer: once a hint barrier exists, the plain collider of that gate stays off (no double gating).</summary>
        private static void HandOverGates(CastleTutorialController c)
        {
            for (int corridor = 0; corridor < CastleLayout.MaxCorridors; corridor++)
                foreach (var step in CastleLayout.CorridorOrder)
                    if (HintBarrier.Find(CastleHintIds.Gate(corridor, step)) != null) c.UseExternalGate(step, corridor);
            if (HintBarrier.Find(CastleHintIds.HallGate) != null) c.UseExternalHallGate();
            if (HintBarrier.Find(CastleHintIds.ExitGate) != null) c.UseExternalExitGate();
        }

        // ---------------------------------------------------------------- adapters

        private sealed class DirectorPort : IHintPort
        {
            private readonly HintDirector d;
            public DirectorPort(HintDirector director) { d = director; }

            public bool TriggerFor(string id, ulong client)
            {
                Register(id);
                bool ok = d.ServerTriggerFor(id, client);
                if (!ok) Debug.LogWarning($"[CastleHints] The director refused hint '{id}' for client {client} (unknown id, already running or done, or not connected).");
                return ok;
            }
            public bool TriggerTeam(string id)
            {
                Register(id);
                bool ok = d.ServerTrigger(id);
                if (!ok) Debug.LogWarning($"[CastleHints] The director refused team hint '{id}' (unknown id, already running or done, or nobody connected).");
                return ok;
            }
            public void ReportTaskDone(string id, ulong client) => d.ServerReportTaskDone(id, client);
            public void ShowText(string id, ulong client) => HintWorldText.Find(id)?.ServerShowFor(client);
            public void HideText(string id, ulong client) => HintWorldText.Find(id)?.ServerHideFor(client);
            public void HideTextAll(string id) => HintWorldText.Find(id)?.ServerHideAll();
            public void ShowTextAll(string id) => HintWorldText.Find(id)?.ServerShowAll();
            public void SetText(string id, string text) => HintWorldText.Find(id)?.ServerSetText(text);
            public void SetSignal(string id, ulong client, bool active) => HintSignal.Find(id)?.ServerSetActiveFor(client, active);
            public void SetSignalAll(string id, bool active) => HintSignal.Find(id)?.ServerSetActiveAll(active);
            public void Admit(string id, ulong client) => HintBarrier.Find(id)?.ServerAdmit(client);
            public void Revoke(string id, ulong client) => HintBarrier.Find(id)?.ServerRevoke(client);
            public void AdmitTeam(string id) => HintBarrier.Find(id)?.ServerAdmitTeam();
            public void ResetBarrier(string id) => HintBarrier.Find(id)?.ServerResetAll();
            public void ApplyProgress(Func<string, ulong, bool> admitted, Func<string, ulong, bool> done) => d.ServerApplyProgress(admitted, done);

            private readonly HashSet<string> spoken = new HashSet<string>();

            /// <summary>The scene encounter carries route, barrier link and audience; the lines always come from the lines table, with today's key names.</summary>
            private void Register(string id)
            {
                var component = HintEncounter.Find(id);
                if (component == null) return;
                var def = component.ToDef();
                def.Speaker = CastleLocale.Text("speaker.necromancer");
                var manager = NetworkManager.Singleton;
                bool solo = manager != null && manager.ConnectedClientsIds.Count <= 1;   // a one-player session: the dialogue runs as Solo
                bool first = spoken.Add(id);                                           // the opening line of the tutorial is said once, not again when a lesson repeats
                var lines = CastleHintLines.RavenLinesFor(id, CastleControls.Current(), solo, first);
                if (lines.Length > 0)
                {
                    def.Lines = new HintLineDef[lines.Length];
                    for (int i = 0; i < lines.Length; i++) def.Lines[i] = new HintLineDef { Text = lines[i] };
                }
                if (def.Audience == HintAudience.Personal) def.EndOnTaskDone = true;
                d.ServerRegisterDefinition(def);
            }
        }

        private sealed class ControllerProgress : ICastleHintProgress
        {
            private readonly CastleTutorialController c;
            private readonly CastleSessionRuntime runtime;
            private readonly TutorialVolume hall, orb;
            private readonly List<ulong> players = new List<ulong>();
            public ControllerProgress(CastleTutorialController controller, CastleSessionRuntime runtime, TutorialVolume hall, TutorialVolume orb)
            { c = controller; this.runtime = runtime; this.hall = hall; this.orb = orb; }

            public IReadOnlyList<ulong> Players
            {
                get
                {
                    players.Clear();
                    var ids = c.NetworkManager.ConnectedClientsIds;
                    for (int i = 0; i < ids.Count; i++) players.Add(ids[i]);
                    return players;
                }
            }
            public int CorridorOf(ulong client) => c.CorridorOf(client);
            public bool TryOwner(int corridor, out ulong client)
            {
                var ids = c.NetworkManager.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++) if (c.CorridorOf(ids[i]) == corridor) { client = ids[i]; return true; }
                client = default; return false;
            }
            public bool StepDone(ulong client, TutorialStep step) => c.ServerHasStep(client, step);
            public bool PassOpen(int corridor, TutorialStep step) => c.PassOpen(corridor, step) || (TryOwner(corridor, out var o) && c.ServerHasStep(o, step));
            public bool HasEntered(ulong client, TutorialStep step) => runtime != null && runtime.State != null && runtime.State.HasEntered(client, step);
            public bool HasFirstPick(ulong client) => runtime != null && runtime.State != null && runtime.State.Progress.HasFirstPick(client);
            public int Mistakes(ulong client, TutorialStep step) => c.ServerMistakes(client, step);
            public bool GroupDialogueDone => c.GroupDialogueDone;
            public bool HallGateOpen => c.HallGateOpen;
            public bool GateOpen => c.GateOpen;
            public bool InOrbRoom(ulong client) => Inside(orb, client);
            public bool InOrb(ulong client) => c.OrbContains(client);
            public int Stage(ulong client, TutorialStep step) => c.ServerStage(client, step);
            public bool MistakeTimedOut(ulong client, TutorialStep step) => c.ServerMistakeTimedOut(client, step);
            /// <summary>Training players within the meeting circle (the same radius the dialogue needs to start), and who is still awaited.</summary>
            public void HallCount(out int gathered, out int total, List<ulong> awaited)
            {
                gathered = total = 0;
                awaited.Clear();
                var ids = c.NetworkManager.ConnectedClientsIds;
                for (int i = 0; i < ids.Count; i++)
                {
                    if (c.CorridorOf(ids[i]) < 0) continue;
                    total++;
                    var player = CastleBody.PlayerOf(c.NetworkManager, ids[i]);
                    if (player != null && c.InDialogueRange(player.transform.position)) gathered++; else awaited.Add(ids[i]);
                }
            }
            public string PlayerLabel(ulong client) => CastleText.PlayerLabel(client);
            public CastleKeyNames Keys => CastleControls.Current();

            private bool Inside(TutorialVolume volume, ulong client)
            {
                var player = CastleBody.PlayerOf(c.NetworkManager, client);
                return volume != null && player != null && volume.Contains(player.transform.position);
            }
        }
    }
}
