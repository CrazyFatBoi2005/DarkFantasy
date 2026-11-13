using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DarkFantasy.Dialogue;
using DarkFantasy.EditorTools;
using DarkFantasy.EventFocus;
using DarkFantasy.Hints;
using DarkFantasy.Net;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// In-process host + clients. Several NetworkManagers share one scene and one set of statics, so the assertions look at what each
    /// machine's own director knows and shows (its replicated model, its client runs, its shield counters), never at shared scene objects
    /// that exist once for everyone.
    /// </summary>
    public class NecromancerHintsNetworkTests
    {
        private readonly List<NetworkManager> managers = new List<NetworkManager>();
        private readonly List<GameObject> created = new List<GameObject>();
        private NetworkManager host;
        private readonly List<NetworkManager> clients = new List<NetworkManager>();
        private readonly List<HintDirector> directors = new List<HintDirector>(); // [0] host, then clients in order
        private readonly List<HintRunEnded> ended = new List<HintRunEnded>();
        private HintDirector HostDirector => directors[0];
        /// <summary>Editor-side preparation before Play Mode. Not a coroutine: the test yields RecompileScripts and EnterPlayMode itself.</summary>
        private static void PrepareEditor()
        {
            NecromancerHintsTestAssets.Ensure();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private NetworkManager MakeManager(string name, ushort port)
        {
            var go = new GameObject(name); var manager = go.AddComponent<NetworkManager>(); managers.Add(manager);
            manager.NetworkConfig = new NetworkConfig();
            var transport = go.AddComponent<UnityTransport>(); transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport; manager.NetworkConfig.EnableSceneManagement = false;
            var player = AssetDatabase.LoadAssetAtPath<GameObject>(NecromancerHintsTestAssets.PlayerPath);
            manager.NetworkConfig.PlayerPrefab = player; manager.NetworkConfig.ConnectionApproval = false;
            manager.AddNetworkPrefab(player);
            manager.AddNetworkPrefab(AssetDatabase.LoadAssetAtPath<GameObject>(NecromancerHintsTestAssets.DirectorPath));
            return manager;
        }

        private static IEnumerator Until(Func<bool> predicate, string description, float timeout = 40f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!predicate() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(predicate(), description);
        }

        /// <summary>Enters Play Mode, starts a host with the hint director and <paramref name="clientCount"/> clients.</summary>
        private IEnumerator Setup(int clientCount, ushort port)
        {
            // Edit-mode instructions (RecompileScripts, EnterPlayMode) are only honoured when yielded directly by the [UnityTest]
            // method, so every test does that itself (see EnterPlay) before it calls this helper.
            Assert.IsTrue(Application.isPlaying, "The fixture must run in Play Mode.");
            DialogueSpeech.ClearSubtitles();
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None)) voice.enabled = false;
            foreach (var flow in Object.FindObjectsByType<PortalSessionFlow>(FindObjectsSortMode.None)) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<LobbyState>(FindObjectsSortMode.None)) lobby.enabled = false;
            var scene = SceneManager.CreateScene("NecromancerHintsTest"); SceneManager.SetActiveScene(scene);

            host = MakeManager("Hints Test Host", port);
            Assert.IsTrue(host.StartHost());
            // Away from the spawn point, so bodies never stand in the way of what the tests throw at the raven.
            var directorGo = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(NecromancerHintsTestAssets.DirectorPath), new Vector3(30, 0, 30), Quaternion.identity);
            var directorObject = directorGo.GetComponent<NetworkObject>(); directorObject.Spawn();
            ulong directorId = directorObject.NetworkObjectId;
            directors.Add(directorGo.GetComponent<HintDirector>());
            HostDirector.RunEnded += e => ended.Add(e);
            for (int i = 0; i < clientCount; i++)
            {
                var client = MakeManager("Hints Test Client " + i, port); clients.Add(client);
                Assert.IsTrue(client.StartClient());
            }
            foreach (var client in clients)
            {
                var c = client;
                yield return Until(() => c.IsConnectedClient && c.LocalClient.PlayerObject != null && c.SpawnManager.SpawnedObjects.ContainsKey(directorId), "Client connected and sees the director");
                directors.Add(c.SpawnManager.SpawnedObjects[directorId].GetComponent<HintDirector>());
            }
            yield return Until(() => host.ConnectedClientsIds.Count == clientCount + 1, "All clients known to the host");
        }

        private ulong Id(int clientIndex) => clients[clientIndex].LocalClientId;

        private static HintEncounterDef Def(string id, HintAudience audience, float lineSeconds, string text = "Слушай внимательно.", bool staged = false, bool endOnTask = false)
            => new HintEncounterDef
            {
                Id = id, Audience = audience, Focus = staged ? HintFocusMode.Staged : HintFocusMode.Free, EndOnTaskDone = endOnTask,
                Lines = new[] { new HintLineDef { Text = text, Seconds = lineSeconds } }, MaxQueueSeconds = 60f,
            };

        private T Track<T>(T component) where T : Component { created.Add(component.gameObject); return component; }

        // ------------------------------------------------------------------ visibility

        [UnityTest]
        public IEnumerator PersonalHintExistsOnlyOnItsRecipientMachine()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(2, 18041);
            HostDirector.ServerRegisterDefinition(Def("t.personal", HintAudience.Personal, 1.5f, "Только для тебя."));
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.personal", Id(0)));
            Assert.IsFalse(HostDirector.ServerTriggerFor("t.personal", Id(0)), "a duplicate trigger creates no second raven");
            yield return Until(() => directors[1].ClientRunCount == 1, "recipient shows the run");
            Assert.AreEqual(0, directors[0].ClientRunCount, "the host is not a recipient");
            Assert.AreEqual(0, directors[2].ClientRunCount, "the second client is not a recipient");
            Assert.AreEqual(1, Object.FindObjectsByType<HintRavenView>(FindObjectsSortMode.None).Length, "exactly one raven body exists in the whole session");
            uint runId = HostDirector.Runs.Runs[0].RunId;
            Assert.IsTrue(directors[1].TryGetClientRun(runId, out var run));
            yield return Until(() => run.Phase == HintRunState.Speaking, "raven arrives, lands and speaks");
            Assert.AreEqual("Только для тебя.", DialogueSpeech.ActiveSubtitleText, "the recipient's subtitle is on screen");
            Assert.AreEqual(0, DialogueSpeech.PendingSubtitleCount, "no second subtitle was started by another machine");
            yield return Until(() => directors[1].ClientRunCount == 0, "raven leaves and is removed");
            Assert.AreEqual(0, Object.FindObjectsByType<HintRavenView>(FindObjectsSortMode.None).Length, "nothing is left behind");
            Assert.AreEqual(1, ended.Count); Assert.AreEqual(HintEndReason.Completed, ended[0].Reason);
            CollectionAssert.AreEqual(new[] { Id(0) }, ended[0].Recipients);
        }

        [UnityTest]
        public IEnumerator DuplicateStartPacketNeverCreatesASecondRaven()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(1, 18042);
            var director = directors[1];
            var start = typeof(HintDirector).GetMethod("ClientOnRunStart", BindingFlags.NonPublic | BindingFlags.Instance);
            var phase = typeof(HintDirector).GetMethod("ClientOnPhase", BindingFlags.NonPublic | BindingFlags.Instance);
            var message = new HintRunStartMsg { RunId = 9001, EncounterId = "t.dup", RouteId = "", Speaker = "Некромант", Arrive = 5, Perch = 1, Speak = 5, Leave = 2, Listeners = 1, Texts = "Привет", AudioKeys = "", LineSeconds = new[] { 2f } };
            start.Invoke(director, new object[] { message });
            start.Invoke(director, new object[] { message });
            Assert.AreEqual(1, director.ClientRunCount);
            Assert.AreEqual(1, Object.FindObjectsByType<HintRavenView>(FindObjectsSortMode.None).Length);
            phase.Invoke(director, new object[] { 9001u, HintRunState.Done, (HintEndReason?)HintEndReason.Cancelled });
            Assert.AreEqual(0, director.ClientRunCount);
            yield return null;
            Assert.AreEqual(0, Object.FindObjectsByType<HintRavenView>(FindObjectsSortMode.None).Length);
        }

        // ------------------------------------------------------------------ skip

        [UnityTest]
        public IEnumerator TeamSkipNeedsEveryListenerWithThreePlayers()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return TeamSkipBody(2, 18043);
        }

        [UnityTest]
        public IEnumerator TeamSkipNeedsEveryListenerWithFourPlayers()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return TeamSkipBody(3, 18044);
        }

        private IEnumerator TeamSkipBody(int clientCount, int port)
        {
            yield return Setup(clientCount, (ushort)port);
            HostDirector.ServerRegisterDefinition(Def("t.team", HintAudience.Team, 30f));
            Assert.IsTrue(HostDirector.ServerTrigger("t.team"));
            int listeners = clientCount + 1;
            yield return Until(() => directors.All(d => d.ClientRunCount == 1), "every listener shows the run");
            Assert.AreEqual(1, HostDirector.Runs.Runs.Count, "one team run, not one per listener");
            var serverRun = HostDirector.Runs.Runs[0]; uint runId = serverRun.RunId;
            Assert.AreEqual(listeners, serverRun.ListenerCount);
            yield return Until(() => serverRun.State == HintRunState.Speaking, "speaking");
            for (int i = 0; i < listeners - 1; i++)
            {
                directors[i].RequestSkip(runId);
                int expected = i + 1;
                yield return Until(() => serverRun.VoteCount == expected, "vote " + expected + " of " + listeners + " counted");
                Assert.AreEqual(HintRunState.Speaking, serverRun.State, "no skip before everybody agrees");
                Assert.AreEqual(0, ended.Count);
            }
            yield return Until(() => directors[listeners - 1].TryGetClientRun(runId, out var r) && r.Votes == listeners - 1 && r.Listeners == listeners, "the last listener sees N-1/N");
            directors[listeners - 1].RequestSkip(runId);
            yield return Until(() => ended.Count == 1, "unanimity ends exactly one run");
            Assert.AreEqual(HintEndReason.Skipped, ended[0].Reason);
            Assert.IsFalse(HostDirector.IsTaskDone("t.team", HostDirector.LocalClientId), "a skip is not the taught action");
            yield return Until(() => directors.All(d => d.ClientRunCount == 0), "every raven left");
            Assert.AreEqual(1, ended.Count);
            // an old vote must not skip a new run
            Assert.IsTrue(HostDirector.ServerTrigger("t.team"));
            var next = HostDirector.Runs.Runs[0];
            yield return Until(() => next.State == HintRunState.Speaking, "second run speaks");
            directors[1].RequestSkip(runId);
            yield return new WaitForSeconds(.4f);
            Assert.AreEqual(0, next.VoteCount, "a stale vote for the previous run is refused");
            HostDirector.ServerCancel("t.team");
        }

        // ------------------------------------------------------------------ barriers

        [UnityTest]
        public IEnumerator PersonalAdmissionDoesNotLeakToTheSecondClientAndTeamAdmissionOpensAll()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(2, 18045);
            var barrier = Track(HintBarrier.Create("t.barrier", HintBarrierKind.Physical, HintAdmissionMode.Personal, new Vector3(0, 0, 80), Quaternion.identity, new Vector3(3, 3, .3f)));
            ulong a = Id(0), b = Id(1);
            Assert.IsTrue(barrier.ServerAdmit(a)); Assert.IsFalse(barrier.ServerAdmit(a), "idempotent");
            yield return Until(() => directors[1].Model.Barrier("t.barrier").Has(a), "A is admitted on A's machine");
            yield return Until(() => directors[2].Model.Barrier("t.barrier").Has(a), "B's machine knows that A passes");
            Assert.IsFalse(directors[2].Model.Barrier("t.barrier").Has(b), "B is NOT admitted by A's progress");
            Assert.IsFalse(directors[0].Model.Barrier("t.barrier").Has(b));
            Assert.IsFalse(directors[0].Model.Barrier("t.barrier").Has(0), "the host is not admitted either");
            Assert.IsTrue(barrier.ServerAdmitTeam());
            yield return Until(() => directors[2].Model.Barrier("t.barrier").Has(b) && directors[0].Model.Barrier("t.barrier").Has(0), "team admission opens for all");
            Assert.IsTrue(barrier.ServerRevoke(b));
            yield return Until(() => !directors[2].Model.Barrier("t.barrier").Has(b), "revoke takes one player's passage back");
            Assert.IsTrue(directors[1].Model.Barrier("t.barrier").Has(a), "others keep theirs");
            barrier.ServerResetAll();
            yield return Until(() => !directors[1].Model.Barrier("t.barrier").Has(a), "reset closes it for everybody");
        }

        [UnityTest]
        public IEnumerator ServerPutsAHeldPlayerBackAndLetsAnAdmittedOneThrough()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(0, 18046);
            Track(HintBarrier.Create("t.wall", HintBarrierKind.Physical, HintAdmissionMode.Personal, new Vector3(0, 0, 10), Quaternion.identity, new Vector3(6, 3, .3f)));
            var body = host.LocalClient.PlayerObject; var net = body.GetComponent<NetPlayer>();
            net.Teleport(new Vector3(0, 0, 5), Quaternion.identity);
            yield return new WaitForSeconds(.4f);
            net.Teleport(new Vector3(0, 0, 15), Quaternion.identity);
            yield return Until(() => HostDirector.CorrectionCount >= 1, "the server noticed the crossing");
            Assert.Less(body.transform.position.z, 9.5f, "put back on the near side");
            int corrections = HostDirector.CorrectionCount;
            Assert.IsTrue(HostDirector.ServerAdmitBarrier("t.wall", HostDirector.LocalClientId));
            yield return new WaitForSeconds(.3f);
            net.Teleport(new Vector3(0, 0, 15), Quaternion.identity);
            yield return new WaitForSeconds(.6f);
            Assert.Greater(body.transform.position.z, 14f, "an admitted player walks through");
            Assert.AreEqual(corrections, HostDirector.CorrectionCount, "no correction for an admitted player");
        }

        [UnityTest]
        public IEnumerator LateJoinerReceivesCurrentBarriersTextsAndSignals()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(1, 18047);
            Track(HintBarrier.Create("t.late", HintBarrierKind.Physical, HintAdmissionMode.Personal, new Vector3(0, 0, 80), Quaternion.identity, new Vector3(3, 3, .3f)));
            Track(HintSignal.Create("t.late.signal", "target.late", new Vector3(5, 0, 5), HintSignalCondition.BarrierAdmitted("t.late")));
            ulong a = Id(0);
            HostDirector.ServerAdmitBarrier("t.late", a);
            HostDirector.ServerShowText("t.late.text", a);
            HostDirector.ServerSetTextOverride("t.late.text", "Новые слова");
            HostDirector.ServerSetSignalActiveAll("t.late.signal", true);
            HostDirector.ServerSetSignalIntensity("t.late.signal", .5f);
            yield return Until(() => directors[1].Model.Barrier("t.late").Has(a), "first client has the state");

            var late = MakeManager("Hints Late Client", 18047);
            Assert.IsTrue(late.StartClient());
            ulong directorId = HostDirector.NetworkObjectId;
            yield return Until(() => late.IsConnectedClient && late.SpawnManager.SpawnedObjects.ContainsKey(directorId), "late client connected");
            var lateDirector = late.SpawnManager.SpawnedObjects[directorId].GetComponent<HintDirector>();
            var sink = new HintSignalRecordingSink(); lateDirector.AddLocalSignalSink(sink);
            yield return Until(() => lateDirector.Model.Barrier("t.late").Has(a), "late joiner sees the existing admission");
            Assert.IsFalse(lateDirector.Model.Barrier("t.late").Has(late.LocalClientId), "and is not admitted itself");
            Assert.IsTrue(lateDirector.Model.Text("t.late.text").Has(a));
            Assert.IsTrue(lateDirector.Model.TryGetTextOverride("t.late.text", out var words)); Assert.AreEqual("Новые слова", words);
            Assert.AreEqual(HintSignalState.Active, sink.StateOf("t.late.signal"), "the map sink got the signal that was active before it joined");
            Assert.AreEqual(.5f, lateDirector.Model.Signals.GetIntensity("t.late.signal"), 1e-4f);
            // and then it follows changes
            HostDirector.ServerAdmitBarrier("t.late", late.LocalClientId);
            yield return Until(() => sink.StateOf("t.late.signal") == HintSignalState.Removed, "the signal completes for the late joiner when its barrier opens");
        }

        // ------------------------------------------------------------------ task, progress, focus, hits

        [UnityTest]
        public IEnumerator EarlyTaskOpensTheBarrierOnceAndTimeReturnResyncsEverything()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(1, 18048);
            var barrier = Track(HintBarrier.Create("t.task.barrier", HintBarrierKind.Physical, HintAdmissionMode.Personal, new Vector3(0, 0, 80), Quaternion.identity, new Vector3(3, 3, .3f)));
            var encounter = Track(HintEncounter.Create("t.task", HintAudience.Personal, new[] { "Встань на плиту." }));
            encounter.Link(null, new[] { barrier }, null);
            ulong a = Id(0); var tasks = new List<(string, ulong)>(); HostDirector.TaskDone += (e, c) => tasks.Add((e, c));
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.task", a));
            var run = HostDirector.Runs.Runs[0];
            yield return Until(() => run.State == HintRunState.Perched || run.State == HintRunState.Speaking, "the speech has begun");
            HostDirector.ServerReportTaskDone("t.task", a);
            HostDirector.ServerReportTaskDone("t.task", a);
            Assert.AreEqual(1, tasks.Count, "a repeated report produces no second opening");
            Assert.IsTrue(HostDirector.Model.Barrier("t.task.barrier").Has(a), "the barrier followed real progress, not the end of the speech");
            Assert.AreNotEqual(HintRunState.Leaving, run.State, "the speech finishes in the usual order");
            yield return Until(() => directors[1].Model.Barrier("t.task.barrier").Has(a), "replicated to the player");
            yield return Until(() => ended.Count == 1, "run ends");
            CollectionAssert.AreEqual(new[] { a }, ended[0].TaskDoneBy);
            Assert.IsFalse(HostDirector.ServerTriggerFor("t.task", a), "a stale repeat of the done lesson is suppressed");
            // time return: progress says nothing was done
            HostDirector.ServerApplyProgress((b, c) => false, (e, c) => false);
            Assert.IsFalse(HostDirector.Model.Barrier("t.task.barrier").Has(a));
            yield return Until(() => !directors[1].Model.Barrier("t.task.barrier").Has(a), "the client follows the restored progress");
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.task", a), "the lesson can be taught again after the return");
            HostDirector.ServerCancel("t.task");
        }

        [UnityTest]
        public IEnumerator CleanupReleasesOnlyItsOwnFocusAndKeepsForeignLocks()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(1, 18049);
            HostDirector.ServerRegisterDefinition(Def("t.focus", HintAudience.Personal, 30f, staged: true));
            var body = clients[0].LocalClient.PlayerObject;
            var locks = body.GetComponent<PlayerActionLocks>(); var focus = body.GetComponent<EventFocusPlayer>();
            var foreign = locks.Acquire();
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.focus", Id(0)));
            yield return Until(() => directors[1].ClientRunCount == 1, "run shown");
            var run = directors[1].ClientRuns.First();
            yield return Until(() => run.HasFocus, "staged focus began on the recipient");
            Assert.IsTrue(focus.IsFocusing);
            HostDirector.ServerCancel("t.focus");
            yield return Until(() => directors[1].ClientRunCount == 0, "run torn down");
            Assert.IsFalse(focus.IsFocusing, "own focus released");
            Assert.IsTrue(locks.IsBlocked, "the foreign lease is still held: only own leases are released");
            foreign.Dispose();
            Assert.IsFalse(locks.IsBlocked);

            // a focus that another source took over from us must not be released by our cleanup
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.focus", Id(0)));
            yield return Until(() => directors[1].ClientRunCount == 1 && directors[1].ClientRuns.First().HasFocus, "focus again");
            Assert.IsTrue(focus.Begin("foreign-event", body.transform, body.transform.position + Vector3.forward * 5f, 540f, 20f));
            HostDirector.ServerCancel("t.focus");
            yield return Until(() => directors[1].ClientRunCount == 0, "run torn down again");
            Assert.IsTrue(focus.IsFocusing); Assert.AreEqual("foreign-event", focus.ActiveEventId, "the foreign focus survived our cleanup");
            focus.Cancel();
        }

        [UnityTest]
        public IEnumerator HitOnAPersonalRavenShowsAShieldOnlyThereAndTheSpeechContinues()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(2, 18050);
            HostDirector.ServerRegisterDefinition(Def("t.hit", HintAudience.Personal, 30f));
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.hit", Id(0)));
            var run = HostDirector.Runs.Runs[0];
            yield return Until(() => run.State == HintRunState.Speaking && directors[1].ClientRuns.Any(r => r.Phase == HintRunState.Speaking), "perched and speaking");
            var view = Object.FindObjectsByType<HintRavenView>(FindObjectsSortMode.None).Single();
            Vector3 target = view.HitCollider.bounds.center;
            // a fast, free body, like a thrown stone, flies straight through the raven
            var stone = GameObject.CreatePrimitive(PrimitiveType.Sphere); created.Add(stone);
            stone.transform.localScale = Vector3.one * .2f; stone.transform.position = target + Vector3.left * 3f;
            var body = stone.AddComponent<Rigidbody>(); body.useGravity = false; body.linearVelocity = Vector3.right * 10f;
            yield return Until(() => directors[1].LocalHitCount >= 1 && directors[1].ShieldsShown >= 1, "the hit produced a shield on the recipient's machine");
            Assert.AreEqual(0, directors[0].ShieldsShown, "the host sees no shield of a hint that is not its own");
            Assert.AreEqual(0, directors[2].ShieldsShown, "neither does the other client");
            Assert.AreEqual(HintRunState.Speaking, run.State, "the hit does not interrupt the speech");
            Assert.AreEqual(0, ended.Count);
            Assert.Greater(body.linearVelocity.x, 8f, "the shield neither reflects nor pushes the body");
            HostDirector.ServerCancel("t.hit");
        }

        [UnityTest]
        public IEnumerator EncounterBuiltLikeTheCastleBuilderDoesIsShownOnTheClient()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(0, 18051);
            // exactly the calls CastleTutorialBuilder.BuildHints makes: perch about 2.3 m up and 5 m ahead, the raven comes from ahead and leaves the same way
            var perch = new Vector3(-15f, 2.3f, 7.9f); float fly = 5f;
            var group = new GameObject("Castle-like hints"); created.Add(group);
            var route = HintRavenRoute.Create("castle.test.route", new[] { perch + new Vector3(.3f, .7f, fly), perch + new Vector3(.1f, .25f, fly * .4f) }, perch, 180f,
                new[] { perch + new Vector3(0f, .6f, fly * .5f), perch + new Vector3(-.2f, 1.1f, fly * 1.3f) }, group.transform);
            Assert.AreSame(route, HintRavenRoute.Find("castle.test.route"), "a route made by Create is registered under its own id at once");
            var encounter = HintEncounter.Create("castle.test.jump", HintAudience.Personal, new[] { "Прыгни через препятствие." }, route, HintArrivalMode.Flight, HintFocusMode.Free, group.transform);
            var def = encounter.ToDef();
            def.Lines = new[] { new HintLineDef { Text = "Нажми пробел, чтобы прыгнуть." } };
            def.EndOnTaskDone = true;
            HostDirector.ServerRegisterDefinition(def);
            ulong me = host.LocalClientId;
            Assert.IsTrue(HostDirector.ServerTriggerFor("castle.test.jump", me));
            var serverRun = HostDirector.Runs.Runs[0];
            yield return Until(() => HostDirector.ClientRunCount == 1, "the host machine shows the run");
            var clientRun = HostDirector.ClientRuns.First();
            Assert.IsNull(clientRun.Problem, "nothing is wrong with a route built this way");
            Assert.IsTrue(HostDirector.ServerPresentationConfirmed(serverRun.RunId, me), "the client confirmed the presentation");
            yield return Until(() => clientRun.Phase == HintRunState.Speaking, "speaking");
            Assert.AreEqual("Нажми пробел, чтобы прыгнуть.", DialogueSpeech.ActiveSubtitleText);
            var view = Object.FindObjectsByType<HintRavenView>(FindObjectsSortMode.None).Single();
            Assert.Less(Vector3.Distance(view.transform.position, perch), .3f, "the raven stands on the perch");
            Assert.IsTrue(view.GetComponentsInChildren<Renderer>().All(r => r.enabled), "and is visible");
            HostDirector.ServerCancel("castle.test.jump");
        }

        [UnityTest]
        public IEnumerator AnEncounterThatCannotBePresentedSaysSoLoudly()
        {
            yield return new RecompileScripts(false); PrepareEditor(); yield return new EnterPlayMode();
            yield return Setup(0, 18052);
            HostDirector.ServerRegisterDefinition(new HintEncounterDef
            {
                Id = "t.noroute", Audience = HintAudience.Personal, RouteId = "route.that.does.not.exist", Lines = new[] { new HintLineDef { Text = "Слышно?", Seconds = 1f } },
            });
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("no raven route on the server"));
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("cannot be presented properly.*no raven route with id"));
            Assert.IsTrue(HostDirector.ServerTriggerFor("t.noroute", host.LocalClientId));
            yield return Until(() => HostDirector.ClientRunCount == 1, "shown at the director as a fallback");
            Assert.IsNotNull(HostDirector.ClientRuns.First().Problem);
            HostDirector.ServerCancel("t.noroute");
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            DialogueSpeech.ClearSubtitles();
            foreach (var manager in managers) if (manager != null) manager.Shutdown();
            yield return null; yield return null;
            foreach (var go in created) if (go != null) Object.Destroy(go);
            created.Clear();
            for (int i = managers.Count - 1; i >= 0; i--) if (managers[i] != null) Object.Destroy(managers[i].gameObject);
            managers.Clear(); clients.Clear(); directors.Clear(); ended.Clear(); host = null;
            yield return null;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
