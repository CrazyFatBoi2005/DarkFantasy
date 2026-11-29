using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using DarkFantasy.Dialogue;
using DarkFantasy.EditorTools;
using DarkFantasy.Equipment;
using DarkFantasy.EventFocus;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.TestTools;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// End-to-end tests of the Group/Solo dialogue over real in-process Netcode peers (one host, up to three clients).
    /// The wheel generator is fixed, phases are shortened through <see cref="DialogueDirector.UseTimings"/>, and every
    /// assertion reads what the peers actually received. Needs the equipment test player prefab
    /// (Dark Fantasy/Equipment/Install Network Equipment).
    /// </summary>
    public sealed class GroupDialogueNetworkTests
    {
        private static ushort nextPort = 19120; // unique per test; other fixtures use 17991, 18010+, 18764, 18779, 7795, 7797
        private ushort port;
        private const string SourceId = "test.group";
        private const string SoloId = "test.solo";
        private const string GroupJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"ask\"}],\"nodes\":[" +
            "{\"id\":\"ask\",\"speaker\":\"Страж\",\"text\":\"Кто вы?\",\"choices\":[" +
            "{\"id\":\"friends\",\"text\":\"Друзья\",\"next\":\"deal\",\"effect\":\"trust\"}," +
            "{\"id\":\"threat\",\"text\":\"Враги\",\"next\":\"deal\"}," +
            "{\"id\":\"silence\",\"text\":\"Не скажу\",\"next\":\"END\"}]}," +
            "{\"id\":\"deal\",\"speaker\":\"Страж\",\"text\":\"Проходите.\",\"choices\":[{\"id\":\"go\",\"text\":\"Идём\",\"next\":\"END\",\"effect\":\"gate\"}]}]}";
        private const string IntellectJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"seal\"}],\"nodes\":[" +
            "{\"id\":\"seal\",\"speaker\":\"Страж ворот\",\"intellect_lines\":[" +
            "\"Не трогайте печать: она держит дверь закрытой. Что будем делать?\"," +
            "\"Печать держит дверь закрытой. На ней свежие царапины. Что будем делать?\"," +
            "\"Печать держит дверь закрытой. Царапины идут изнутри: кто-то уже пытался её сорвать. Что будем делать?\"],\"choices\":[" +
            "{\"id\":\"inspect\",\"text\":\"Осмотрим печать.\",\"next\":\"END\"}," +
            "{\"id\":\"leave\",\"text\":\"Оставим дверь закрытой.\",\"next\":\"END\"}]}]}";
        private const string SoloJson = "{\"entry_rules_first_match\":[{\"node\":\"hello\"}],\"nodes\":[" +
            "{\"id\":\"hello\",\"speaker\":\"Привратник\",\"text\":\"Что нужно?\",\"choices\":[{\"id\":\"bye\",\"text\":\"Ничего\",\"next\":\"END\"}]}]}";

        private sealed class FixedRandom : IVoteRandom
        {
            public int Unit, Calls;
            public int Next(int maxExclusive) { Calls++; return Math.Min(Unit, maxExclusive - 1); }
        }

        private readonly List<NetworkManager> managers = new List<NetworkManager>();
        private readonly List<DialogueDirector> dirs = new List<DialogueDirector>();
        private readonly List<List<GroupSnapshot>> snaps = new List<List<GroupSnapshot>>();
        private readonly List<List<string>> refusals = new List<List<string>>();
        private readonly List<List<DialogueVoteStatus>> rejections = new List<List<DialogueVoteStatus>>();
        private readonly List<List<SoloNodeMsg>> soloNodes = new List<List<SoloNodeMsg>>();
        private readonly List<List<SoloLineMsg>> soloLines = new List<List<SoloLineMsg>>();
        private readonly Dictionary<string, int> effects = new Dictionary<string, int>();
        private readonly List<DialogueCompletion> completions = new List<DialogueCompletion>();
        private GameObject template, templateRoot, sourceObject, soloObject;
        private DialogueSource source, solo;
        private FixedRandom random;
        private uint hashSeed = 0x6D1A0001;

        private NetworkManager Host => managers[0];
        private DialogueDirector HostDir => dirs[0];

        // ------------------------------------------------------------------ fixture

        private NetworkManager MakeManager(string name)
        {
            var go = new GameObject(name); var manager = go.AddComponent<NetworkManager>(); managers.Add(manager);
            manager.NetworkConfig = new NetworkConfig();
            var transport = go.AddComponent<UnityTransport>(); transport.SetConnectionData("127.0.0.1", port, "127.0.0.1");
            manager.NetworkConfig.NetworkTransport = transport; manager.NetworkConfig.EnableSceneManagement = false;
            manager.NetworkConfig.PlayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkEquipmentSetup.TestPlayerPath);
            manager.NetworkConfig.ConnectionApproval = false;
            manager.AddNetworkPrefab(manager.NetworkConfig.PlayerPrefab);
            manager.AddNetworkPrefab(template);
            return manager;
        }

        /// <summary>
        /// A runtime network prefab with a hand-assigned prefab hash (the trick Netcode's own tests use). The template itself
        /// stays ACTIVE and sits under an inactive root: its Awake never runs, yet every clone is active. Making the template
        /// itself inactive breaks clients: <c>NetworkObject.InitializeChildNetworkBehaviours</c> finds children with
        /// <c>GetComponentInParent</c>, which skips inactive objects, so the clone registers no behaviours and the first
        /// RPC fails with "NetworkBehaviour index 0 was out of bounds".
        /// </summary>
        private GameObject MakeTemplate()
        {
            templateRoot = new GameObject("Dialogue Template Root"); templateRoot.SetActive(false);
            var go = new GameObject("Dialogue Director Template"); go.transform.SetParent(templateRoot.transform, false);
            var no = go.AddComponent<NetworkObject>();
            typeof(NetworkObject).GetField("GlobalObjectIdHash", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(no, hashSeed++);
            go.AddComponent<DialogueDirector>();
            return go;
        }

        private static IEnumerator Until(Func<bool> predicate, string description, float timeout = 10f)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!predicate() && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(predicate(), description);
        }

        /// <summary>Starts play mode, one host and <paramref name="clientCount"/> clients, the director on every peer and one Group source.</summary>
        private IEnumerator Boot(int clientCount)
        {
            Assert.IsTrue(Application.isPlaying, "The integration fixture must run in Play Mode (the test body yields EnterPlayMode first).");
            port = nextPort++;
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>(FindObjectsSortMode.None)) voice.enabled = false;
            foreach (var flow in Object.FindObjectsByType<DarkFantasy.Net.PortalSessionFlow>(FindObjectsSortMode.None)) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<DarkFantasy.Net.LobbyState>(FindObjectsSortMode.None)) lobby.enabled = false;
            SceneManager.SetActiveScene(SceneManager.CreateScene("GroupDialogueNetLab"));
            template = MakeTemplate();
            Assert.IsTrue(MakeManager("Dialogue Test Host").StartHost());
            for (int i = 0; i < clientCount; i++)
            {
                var client = MakeManager("Dialogue Test Client " + (i + 1)); Assert.IsTrue(client.StartClient());
                yield return Until(() => client.IsConnectedClient && client.LocalClient.PlayerObject != null, "Client " + (i + 1) + " connected");
            }
            yield return Until(() => Host.ConnectedClientsIds.Count == 1 + clientCount, "Host sees every client");
            var instance = Object.Instantiate(template); instance.transform.SetParent(null, false); // active: the template is, only its root is not
            var directorObject = instance.GetComponent<NetworkObject>(); directorObject.Spawn();
            ulong directorId = directorObject.NetworkObjectId;
            dirs.Add(instance.GetComponent<DialogueDirector>());
            for (int i = 1; i < managers.Count; i++)
            {
                var peer = managers[i];
                yield return Until(() => peer.SpawnManager.SpawnedObjects.ContainsKey(directorId), "Director replicated to client " + i);
                dirs.Add(peer.SpawnManager.SpawnedObjects[directorId].GetComponent<DialogueDirector>());
            }
            for (int i = 0; i < dirs.Count; i++) Watch(i);
            random = new FixedRandom(); HostDir.UseRandom(random);
            HostDir.UseTimings(.15f, .15f, .1f, .3f, .2f, .15f, .3f);
            sourceObject = new GameObject("Test Group Source");
            source = sourceObject.AddComponent<DialogueSource>(); source.Configure(SourceId, GroupJson, "Страж", 6f, false);
            soloObject = new GameObject("Test Solo Source");
            solo = soloObject.AddComponent<DialogueSource>(); solo.Configure(SoloId, SoloJson, "Привратник", 6f, false);
            source.EffectApplied += e => effects[e.EffectId] = effects.TryGetValue(e.EffectId, out var n) ? n + 1 : 1;
            source.Completed += completions.Add;
            solo.Completed += completions.Add;
            yield return new WaitForSecondsRealtime(.35f); // the spawn-time snapshot request of every client is rate limited; let it settle
        }

        private void Watch(int peer)
        {
            snaps.Add(new List<GroupSnapshot>()); refusals.Add(new List<string>()); rejections.Add(new List<DialogueVoteStatus>()); soloNodes.Add(new List<SoloNodeMsg>()); soloLines.Add(new List<SoloLineMsg>());
            var dir = dirs[peer];
            // The handlers capture the lists themselves, never an index into the fixture's outer lists: Netcode finishes a
            // shutdown a few frames after Shutdown() and then still delivers the final cancel snapshot, long after Cleanup
            // cleared the outer lists (that was the "Index was out of range" exception in teardown).
            var snapList = snaps[peer]; var refusalList = refusals[peer]; var rejectionList = rejections[peer];
            var nodeList = soloNodes[peer]; var lineList = soloLines[peer];
            dir.GroupSnapshotReceived += snapList.Add;
            dir.StartRefused += refusalList.Add;
            dir.VoteRejected += (_, status) => rejectionList.Add(status);
            dir.SoloNodeReceived += nodeList.Add;
            dir.SoloLineReceived += lineList.Add;
        }

        /// <summary>Connects one more client after the fixture started and wires its director.</summary>
        private IEnumerator AddClient()
        {
            var client = MakeManager("Dialogue Test Late Client " + managers.Count); Assert.IsTrue(client.StartClient());
            yield return Until(() => client.IsConnectedClient && client.LocalClient.PlayerObject != null, "Late client connected");
            ulong directorId = HostDir.NetworkObjectId;
            yield return Until(() => client.SpawnManager.SpawnedObjects.ContainsKey(directorId), "Director replicated to the late client");
            dirs.Add(client.SpawnManager.SpawnedObjects[directorId].GetComponent<DialogueDirector>());
            Watch(dirs.Count - 1);
        }

        private bool Has(int peer) => snaps[peer].Count > 0;
        private GroupSnapshot Last(int peer) => snaps[peer][snaps[peer].Count - 1];
        private Func<bool> AllLast(Func<GroupSnapshot, bool> condition, params int[] peers)
            => () => peers.All(p => Has(p) && condition(Last(p)));
        private Func<bool> AllSaw(Func<GroupSnapshot, bool> condition, params int[] peers)
            => () => peers.All(p => snaps[p].Any(condition)); // history, not the latest: short phases may pass between two frames
        private int[] Everyone => Enumerable.Range(0, dirs.Count).ToArray();
        private NetworkObject BodyOnServer(int peer) => Host.ConnectedClients[managers[peer].LocalClientId].PlayerObject;
        private NetworkObject OwnBody(int peer) => managers[peer].LocalClient.PlayerObject;
        private bool Blocked(int peer) => PlayerActionLocks.Blocks(OwnBody(peer));

        private void Vote(int peer, string choiceId)
        {
            var s = Last(peer);
            Assert.IsTrue(dirs[peer].SendVote(s.SessionId, s.NodeId, s.Revision, choiceId));
        }

        private IEnumerator WaitVoting(string nodeId, params int[] peers)
        {
            yield return Until(AllLast(s => s.Kind == GroupPhase.Voting && s.NodeId == nodeId, peers), "Every peer shows voting for node " + nodeId);
        }

        private IEnumerator WaitTerminal(string description, params int[] peers)
        {
            yield return Until(AllLast(s => s.IsTerminal, peers), description);
        }

        // ------------------------------------------------------------------ tests

        [Test]
        public void IntellectLinesRequireThreeCompleteVersionsAndLeaveLegacyTextAlone()
        {
            var legacy = DialogueGraph.Parse(GroupJson).Find("ask");
            Assert.AreEqual(legacy.Text, legacy.LineForIntellect(2));
            const string invalid = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"n\"}],\"nodes\":[{\"id\":\"n\",\"intellect_lines\":[\"low\",\"\",\"high\"]}]}";
            Assert.Throws<ArgumentException>(() => DialogueGraph.Parse(invalid));
        }

        [UnityTest]
        public IEnumerator IntellectSubtitlesDifferButVotesAndResultAreShared()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            source.Configure(SourceId, IntellectJson, "Страж", 6f, false);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("seal", Everyone);
            var node = DialogueGraph.Parse(IntellectJson).Find("seal");
            foreach (int peer in Everyone)
            {
                Assert.AreEqual(node.LineForIntellect(peer), Last(peer).Line);
                Assert.AreEqual(Last(0).SessionId, Last(peer).SessionId);
                CollectionAssert.AreEqual(node.Choices.Select(c => (c.Id, c.Text)), Last(peer).Choices.Select(c => (c.Id, c.Text)));
            }
            foreach (int peer in Everyone) Vote(peer, "inspect");
            yield return Until(AllSaw(s => s.Kind == GroupPhase.ChosenLine && s.ChosenIndex == 0, Everyone), "All peers receive the same result");
        }

        [UnityTest]
        public IEnumerator MouseSelectAndConfirmKeepsTheClickedAnswer()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", Everyone);
            var presenter = HostDir.GetComponent<DialoguePresenter>();
            var canvas = (Canvas)typeof(DialoguePresenter).GetField("canvas", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(presenter);
            var pointer = typeof(DialoguePresenter).GetMethod("HandleGroupPointer", BindingFlags.NonPublic | BindingFlags.Instance);
            Canvas.ForceUpdateCanvases();
            Vector2 Center(string path)
            {
                var rect = (RectTransform)canvas.transform.Find("Group vote panel/" + path);
                Assert.IsTrue(rect.gameObject.activeInHierarchy, path);
                return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            }
            void MoveOrClick(string path, bool clicked) =>
                pointer.Invoke(presenter, new object[] { Last(0), false, Center(path), clicked, clicked });

            MoveOrClick("Choices/Viewport/Content/Answer 1", true);
            Assert.IsTrue(Last(0).Voters.All(v => v.Pick < 0), "Selecting an answer does not submit it.");
            MoveOrClick("Choices/Viewport/Content/Answer 2", false);
            MoveOrClick("Controls/Buttons/Button 1", true);
            yield return Until(AllLast(snapshot => snapshot.Voters.Any(v => v.ClientId == Host.LocalClientId && v.Confirmed), Everyone),
                "Both peers see that the host voted.");
            Assert.AreEqual(0, Last(0).Voters.Single(v => v.ClientId == Host.LocalClientId).Pick);
            Assert.AreEqual(-1, Last(1).Voters.Single(v => v.ClientId == Host.LocalClientId).Pick);
        }

        [UnityTest]
        public IEnumerator StartRefusedWhenAMemberIsOutOfRadiusThenAllowedExactlyOnTheBoundary()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            ulong far = managers[2].LocalClientId;
            BodyOnServer(2).transform.position = new Vector3(100f, 0f, 0f);
            HostDir.RequestStart(SourceId);
            yield return Until(() => refusals[0].Count == 1, "The host gets a refusal");
            StringAssert.Contains("2/3 nearby", refusals[0][0]);
            StringAssert.Contains("Waiting for: Player " + (far + 1), refusals[0][0], "The missing player is named");
            // The banner stays in the upper centre and never reaches the right quarter of the screen (currency HUD).
            var notice = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.name == "Dialogue UI")
                .Select(c => c.transform.Find("Notice") as RectTransform).FirstOrDefault(r => r != null);
            Assert.IsNotNull(notice, "The refusal is shown on a banner");
            Assert.AreEqual(.5f, notice.anchorMin.x); Assert.AreEqual(0f, notice.anchoredPosition.x); Assert.LessOrEqual(notice.sizeDelta.x, 800f);
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual(0, HostDir.ActiveGroupCount, "No session exists after a refusal");
            Assert.IsTrue(Everyone.All(p => snaps[p].Count == 0), "Nobody receives a dialogue");
            Assert.IsFalse(Everyone.Any(Blocked), "A refusal locks nobody");

            BodyOnServer(2).transform.position = new Vector3(6f, 0f, 0f); // distance equals the radius: inside
            // The start cooldown runs on unscaled time; scaled WaitForSeconds can finish earlier than that clock in an unfocused editor.
            double cooldownEnd = Time.unscaledTimeAsDouble + .5;
            while (Time.unscaledTimeAsDouble < cooldownEnd) yield return null;
            // The decision is made on the server's copy of the body: prove that copy sits exactly where the test put it.
            Assert.AreEqual(6f, Vector3.Distance(source.CenterPosition, BodyOnServer(2).transform.position), 1e-4f, "Server-side position");
            int refusalsBefore = refusals[0].Count;
            HostDir.RequestStart(SourceId);
            yield return Until(() => snaps.Any(l => l.Count > 0) || refusals[0].Count > refusalsBefore, "The second request is answered at all");
            Assert.AreEqual(refusalsBefore, refusals[0].Count, "The boundary position was refused: " + string.Join(" | ", refusals[0]));
            yield return Until(AllSaw(s => s.Kind == GroupPhase.Line, 0, 1, 2), "Everybody gets one common session"); // history: the line lasts only a fraction of a second
            Assert.AreEqual(1, HostDir.ActiveGroupCount);
            Assert.AreEqual(1, Everyone.SelectMany(p => snaps[p]).Select(s => s.SessionId).Distinct().Count());
        }

        [UnityTest]
        public IEnumerator SimultaneousStartsCreateExactlyOneSession()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.RequestStart(SourceId); dirs[1].RequestStart(SourceId); dirs[2].RequestStart(SourceId);
            yield return Until(AllLast(s => s.Kind == GroupPhase.Line || s.Kind == GroupPhase.Voting, 0, 1, 2), "One session reaches every peer");
            yield return Until(() => refusals.Sum(r => r.Count) == 2, "The two losing requests are refused");
            Assert.AreEqual(1, HostDir.ActiveGroupCount);
            Assert.AreEqual(1, Everyone.SelectMany(p => snaps[p]).Select(s => s.SessionId).Distinct().Count(), "One session id everywhere");
            Assert.IsTrue(refusals.SelectMany(r => r).All(r => r == DialogueTexts.SourceBusy), "The refusal says the conversation already runs");
        }

        [UnityTest]
        public IEnumerator UnanimousFlowEffectsOnceAndOnlyOwnLeasesAreReleased()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            var foreign = BodyOnServer(0).gameObject.AddComponent<PlayerActionLocks>().Acquire(); // someone else's lease on the host body
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            yield return Until(() => Everyone.All(Blocked), "Every peer's player is locked while the dialogue runs");
            Assert.IsTrue(Enumerable.Range(1, 2).All(p => dirs[p].GetComponent<DialoguePresenter>().HoldsInputLease), "A remote client holds its own lease");
            foreach (int p in Everyone) Vote(p, "friends");
            yield return Until(AllSaw(s => s.Kind == GroupPhase.Unanimous, 0, 1, 2), "Unanimity shown to all");
            foreach (int p in Everyone)
            {
                var s = snaps[p].First(x => x.Kind == GroupPhase.Unanimous);
                Assert.AreEqual(0, s.ChosenIndex); Assert.IsTrue(s.Unanimous); Assert.AreEqual(0, s.Sectors.Length, "No wheel on unanimity");
                Assert.AreEqual(Host.LocalClientId, s.ResultSpeakerId, "The initiator speaks on unanimity");
            }
            Assert.AreEqual(0, random.Calls, "No random draw without disagreement");
            yield return WaitVoting("deal", 0, 1, 2);
            foreach (int p in Everyone) Vote(p, "go");
            yield return Until(() => completions.Count == 1, "The dialogue completes");
            Assert.AreEqual(DialogueEndReason.Completed, completions[0].Reason);
            Assert.AreEqual(1, effects["trust"]); Assert.AreEqual(1, effects["gate"]);
            yield return WaitTerminal("Everybody sees the end", 0, 1, 2);
            yield return Until(() => !Blocked(1) && !Blocked(2), "Client leases are released");
            Assert.IsTrue(Blocked(0), "The foreign lease on the host body survives the end of the dialogue");
            foreign.Dispose();
            Assert.IsFalse(Blocked(0));
            Assert.AreEqual(0, HostDir.Checkpoints.Count, "A finished passage forgets its answers");
        }

        [UnityTest]
        public IEnumerator SplitVoteGivesTheSameWinnerAndSpeakerOnEveryPeerWithoutRerolling()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            random.Unit = 2; // third voter's single unit: client 2's sector
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            Vote(0, "friends"); Vote(1, "threat"); Vote(2, "threat");
            yield return Until(() => Everyone.All(p => snaps[p].Any(s => s.Kind == GroupPhase.Wheel)), "Every peer received the wheel");
            var wheels = Everyone.Select(p => snaps[p].First(s => s.Kind == GroupPhase.Wheel)).ToArray();
            ulong winnerClient = managers[2].LocalClientId;
            foreach (var w in wheels)
            {
                Assert.AreEqual(1, w.ChosenIndex, "threat has weight 2 and unit 2 belongs to it");
                Assert.AreEqual(2, w.WinningUnit); Assert.AreEqual(2, w.WinnerSector); Assert.AreEqual(3, w.TotalWeight);
                Assert.AreEqual(winnerClient, w.ResultSpeakerId, "The owner of the winning sector speaks");
                Assert.AreEqual(3, w.Sectors.Length);
                Assert.IsTrue(w.WheelStart > 0.0 && w.SpinSeconds > 0f);
                Assert.IsFalse(w.Unanimous);
            }
            Assert.IsTrue(wheels.Skip(1).All(w => w.WinnerSector == wheels[0].WinnerSector && w.WheelStart == wheels[0].WheelStart && w.Sectors.SequenceEqual(wheels[0].Sectors)),
                "Sectors, start time and winner are identical on every peer");
            yield return Until(AllSaw(s => s.Kind == GroupPhase.ChosenLine && s.NodeId == "ask", 0, 1, 2), "The chosen line is shown");
            Assert.IsTrue(Everyone.All(p => { var c = snaps[p].First(x => x.Kind == GroupPhase.ChosenLine && x.NodeId == "ask"); return c.ResultSpeakerId == winnerClient && c.ChosenIndex == 1; }));
            Assert.AreEqual(1, random.Calls, "The result was drawn exactly once");
        }

        [UnityTest]
        public IEnumerator WheelSkipRequiresEveryPlayerAndKeepsTheCommittedResult()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.UseTimings(.15f, .15f, 1f, 7f, .2f, .15f, .3f);
            random.Unit = 2;
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", Everyone);

            Vote(0, "friends"); Vote(1, "threat"); Vote(2, "threat");
            yield return Until(AllLast(s => s.Kind == GroupPhase.Wheel, Everyone), "The wheel opens for every peer");
            var wheel = Last(0);
            Assert.That(wheel.SpinSeconds, Is.EqualTo(7f));
            Assert.That(wheel.WheelStart - wheel.WheelAssemblyStart - wheel.SectorRevealSeconds * (wheel.Sectors.Length - 1),
                Is.EqualTo(1d).Within(.001d));

            dirs[0].RequestWheelSkip(wheel.SessionId, wheel.Revision);
            dirs[0].RequestWheelSkip(wheel.SessionId, wheel.Revision);
            dirs[1].RequestWheelSkip(wheel.SessionId, wheel.Revision);
            dirs[2].RequestWheelSkip(wheel.SessionId, wheel.Revision - 1);
            yield return Until(AllLast(s => s.Voters.Count(v => v.SkipConfirmed) == 2, Everyone), "Every peer sees two distinct confirmations");
            Assert.IsTrue(Everyone.All(p => !Last(p).WheelSkipped && Last(p).ResultLineStart == wheel.ResultLineStart));

            dirs[2].RequestWheelSkip(wheel.SessionId, wheel.Revision);
            yield return Until(AllSaw(s => s.WheelSkipped, Everyone), "Every peer sees the unanimous skip");
            foreach (int peer in Everyone)
            {
                var skipped = snaps[peer].First(s => s.WheelSkipped);
                Assert.That(skipped.ResultLineStart, Is.LessThan(wheel.ResultLineStart));
                Assert.AreEqual(wheel.ChosenIndex, skipped.ChosenIndex);
                Assert.AreEqual(wheel.ResultSpeakerId, skipped.ResultSpeakerId);
            }
            Assert.AreEqual(1, random.Calls);
        }

        [UnityTest]
        public IEnumerator DuplicateStaleAndUnknownVotesAreRejectedAndCountNothing()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            var s = Last(1);
            Vote(1, "friends");
            yield return Until(() => Last(0).Voters.Count(v => v.Confirmed) == 1, "The first vote counts");
            dirs[1].SendVote(s.SessionId, s.NodeId, s.Revision, "threat"); // second vote of the same player
            dirs[2].SendVote(s.SessionId + 99, s.NodeId, s.Revision, "friends");
            dirs[2].SendVote(s.SessionId, "deal", s.Revision, "friends");
            dirs[2].SendVote(s.SessionId, s.NodeId, s.Revision - 1, "friends");
            dirs[2].SendVote(s.SessionId, s.NodeId, s.Revision, "nonsense");
            yield return Until(() => rejections[1].Count == 1 && rejections[2].Count == 4, "Every bad packet is answered with a refusal");
            CollectionAssert.AreEqual(new[] { DialogueVoteStatus.Duplicate }, rejections[1]);
            CollectionAssert.AreEquivalent(new[] { DialogueVoteStatus.StaleSession, DialogueVoteStatus.StaleNode, DialogueVoteStatus.StaleRevision, DialogueVoteStatus.UnknownChoice }, rejections[2]);
            yield return new WaitForSecondsRealtime(.2f);
            var now = Last(0);
            Assert.AreEqual(GroupPhase.Voting, now.Kind, "Nothing closed the round");
            Assert.AreEqual(1, now.Voters.Count(v => v.Confirmed), "Only the first valid vote counts");
            ulong voterId = managers[1].LocalClientId;
            Assert.AreEqual(-1, now.Voters.Single(v => v.ClientId == voterId).Pick, "Other peers never receive the vote.");
            Assert.AreEqual(0, Last(1).Voters.Single(v => v.ClientId == voterId).Pick, "The duplicate did not change the answer.");
            Vote(0, "friends"); Vote(2, "friends");
            yield return Until(AllSaw(x => x.Kind == GroupPhase.Unanimous, 0, 1, 2), "The round still completes normally");
        }

        [UnityTest]
        public IEnumerator APlayerPushedOutOfTheRadiusAfterTheStartStaysInTheConversation()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1);
            BodyOnServer(1).transform.position = new Vector3(60f, 0f, 0f); // the radius is a start condition only
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(1, HostDir.ActiveGroupCount); Assert.IsFalse(Last(0).IsTerminal);
            Vote(0, "friends"); Vote(1, "friends");
            yield return Until(AllSaw(s => s.Kind == GroupPhase.Unanimous, 0, 1), "The vote still completes for the displaced player");
        }

        [UnityTest]
        public IEnumerator DisconnectDuringVotingCancelsForAllAndRestartStartsFresh()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            Vote(2, "friends");
            yield return Until(() => Last(0).Voters.Count(v => v.Confirmed) == 1, "A vote is in");
            managers[2].Shutdown();
            yield return WaitTerminal("The remaining peers see the cancel", 0, 1);
            Assert.AreEqual(GroupPhase.Cancelled, Last(0).Kind); Assert.AreEqual(DialogueTexts.RosterChanged, Last(0).Notice);
            Assert.AreEqual(0, HostDir.ActiveGroupCount);
            Assert.AreEqual(0, HostDir.Checkpoints.Count, "Nothing was committed, so nothing is kept");
            yield return Until(() => !Blocked(0) && !Blocked(1), "Leases are released on both remaining peers");
            Assert.AreEqual(DialogueEndReason.Cancelled, completions.Last().Reason);
            // Two players are left: a restart is checked again and starts a fresh vote without the departed player's answer.
            yield return new WaitForSecondsRealtime(.4f);
            int before = snaps[0].Count;
            HostDir.RequestStart(SourceId);
            yield return Until(() => snaps[0].Skip(before).Any(s => s.Kind == GroupPhase.Voting), "A fresh vote opens");
            var fresh = snaps[0].Skip(before).First(s => s.Kind == GroupPhase.Voting);
            Assert.AreEqual(2, fresh.Voters.Length); Assert.IsTrue(fresh.Voters.All(v => v.Pick < 0));
        }

        [UnityTest]
        public IEnumerator DisconnectDuringTheWheelCancelsForAllAndARestartReplaysTheCommittedAnswerOnce()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            HostDir.UseTimings(.15f, .15f, .1f, 2f, .3f, .15f, .3f); // a long spin to disconnect inside it
            random.Unit = 0; // host's unit: "friends", which carries an effect
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1);
            Vote(0, "friends"); Vote(1, "threat");
            yield return Until(AllLast(s => s.Kind == GroupPhase.Wheel, 0, 1), "The wheel spins on both peers");
            managers[1].Shutdown();
            yield return WaitTerminal("The host sees the cancel", 0);
            Assert.AreEqual(1, HostDir.Checkpoints.Count, "The committed answer is kept");
            Assert.IsFalse(effects.ContainsKey("trust"), "The line was not spoken, so the effect has not fired");
            yield return Until(() => !Blocked(0), "The host lease is released");
            yield return AddClient(); // a new second player joins, the team is complete again
            yield return new WaitForSecondsRealtime(.4f);
            int index = dirs.Count - 1; int hostBefore = snaps[0].Count;
            HostDir.RequestStart(SourceId);
            yield return Until(() => snaps[0].Skip(hostBefore).Any(s => s.Kind == GroupPhase.ChosenLine && s.NodeId == "ask"), "The stored answer is replayed without voting");
            var replay = snaps[0].Skip(hostBefore).First(s => s.Kind == GroupPhase.ChosenLine && s.NodeId == "ask");
            Assert.IsTrue(replay.Replayed); Assert.AreEqual(0, replay.ChosenIndex, "Same answer");
            Assert.AreEqual(1, random.Calls, "No new draw");
            Assert.IsFalse(snaps[0].Skip(hostBefore).Any(s => s.Kind == GroupPhase.Wheel && s.NodeId == "ask"), "No second wheel");
            yield return Until(() => effects.ContainsKey("trust"), "The effect fires after the replayed line");
            yield return WaitVoting("deal", 0, index);
            Assert.AreEqual(1, effects["trust"], "Exactly once");
            HostDir.CancelAll("test end");
        }

        [UnityTest]
        public IEnumerator SnapshotRequestRestoresTheCurrentStateAndAJoiningClientCancelsTheSession()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            Vote(1, "threat");
            yield return Until(() => Last(2).Voters.Count(v => v.Confirmed) == 1, "Peer 2 sees that somebody voted");
            int known = snaps[2].Count; int version = Last(2).Version;
            dirs[2].RequestSnapshot(); // a desynced or reloaded client asks for the state
            yield return Until(() => snaps[2].Count > known, "A snapshot arrives");
            var restored = Last(2);
            Assert.IsTrue(restored.Version > version); Assert.AreEqual(GroupPhase.Voting, restored.Kind);
            Assert.IsTrue(restored.Voters.All(v => v.Pick == -1), "Catch-up never exposes a private vote.");
            Assert.AreEqual(1, restored.Voters.Count(v => v.Confirmed)); Assert.AreEqual(Last(0).SessionId, restored.SessionId);
            // Nobody can slip into a running vote: a new member ends the session for everybody.
            yield return AddClient();
            yield return WaitTerminal("The new member cancelled the session", 0, 1, 2);
            Assert.AreEqual(DialogueTexts.RosterChanged, Last(1).Notice);
            Assert.AreEqual(0, snaps[3].Count, "The stranger never receives the dialogue");
        }

        [UnityTest]
        public IEnumerator AnyParticipantCanCancelAndEveryPeerIsCleanedUp()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            dirs[1].RequestCancel(Last(1).SessionId);
            yield return WaitTerminal("Everybody sees the cancel", 0, 1, 2);
            StringAssert.Contains("Player " + (managers[1].LocalClientId + 1), Last(2).Notice, "The notice names who cancelled");
            yield return Until(() => Everyone.All(p => !Blocked(p)), "No lease is left");
            Assert.IsTrue(Everyone.All(p => !dirs[p].GetComponent<DialoguePresenter>().IsBusy), "No presenter still shows the dialogue");
            Assert.AreEqual(0, HostDir.ActiveGroupCount);
        }

        [UnityTest]
        public IEnumerator DeathOfAParticipantCancelsTheSessionAndBlocksTheNextStartWithTheirName()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            ulong victim = managers[1].LocalClientId;
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2);
            DialogueDirector.AliveCheck = id => id != victim; // the death hook; SkeletonBody.AshDead goes through the same check
            yield return WaitTerminal("A death ends the session for everybody", 0, 1, 2);
            StringAssert.Contains("Player " + (victim + 1), Last(0).Notice); StringAssert.Contains("left play", Last(0).Notice);
            yield return new WaitForSecondsRealtime(.4f);
            HostDir.RequestStart(SourceId);
            yield return Until(() => refusals[0].Count == 1, "The restart is refused");
            StringAssert.Contains("Player " + (victim + 1), refusals[0][0], "The refusal names the player");
            StringAssert.Contains("left play", refusals[0][0]);
            Assert.AreEqual(0, HostDir.ActiveGroupCount);
        }

        [UnityTest]
        public IEnumerator RemovedSourceDespawnedDirectorAndSystemCancelClearEverything()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1);
            Object.Destroy(sourceObject); // the NPC disappears
            yield return WaitTerminal("A missing source cancels", 0, 1);
            Assert.AreEqual(DialogueTexts.SourceLost, Last(1).Notice);
            yield return Until(() => !Blocked(0) && !Blocked(1), "Leases are released");
            sourceObject = new GameObject("Replacement Source");
            source = sourceObject.AddComponent<DialogueSource>(); source.Configure(SourceId, GroupJson, "Страж", 6f, false);
            yield return new WaitForSecondsRealtime(.4f);
            HostDir.RequestStart(SourceId);
            yield return Until(AllLast(s => s.Kind == GroupPhase.Voting && !s.IsTerminal, 0, 1), "A new session starts");
            Assert.IsTrue(Blocked(0) && Blocked(1));
            HostDir.NetworkObject.Despawn(); // scene unload / director removal
            yield return Until(() => !Blocked(0) && !Blocked(1), "Despawn releases every lease");
            Assert.IsTrue(Enumerable.Range(0, 2).All(p => !dirs[p] || !dirs[p].GetComponent<DialoguePresenter>().IsBusy), "No view survives the director");
        }

        [UnityTest]
        public IEnumerator SimulatedVotersMakeTheWheelAndTheWeightsVisibleToOneHumanAndFollowModeIsUnanimous()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(0);
            var bots = HostDir.Simulated; bots.SetCount(3); bots.Plan = SimulatedVotePlan.Fixed; bots.FixedPicks = new[] { 0, 0, 2 }; bots.MinDelay = bots.MaxDelay = 0f;
            bots.SetCharisma(2, true);
            random.Unit = 4;
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0);
            Vote(0, "threat");
            yield return Until(() => snaps[0].Any(s => s.Kind == GroupPhase.Wheel), "Bots voted and the wheel opened");
            var w = snaps[0].First(s => s.Kind == GroupPhase.Wheel);
            Assert.AreEqual(4, w.Sectors.Length); Assert.AreEqual(5, w.TotalWeight, "1 human + 2 plain bots + 1 Charisma bot (weight 2)");
            CollectionAssert.AreEqual(new[] { 1, 0, 0, 2 }, w.Sectors.Select(s => s.ChoiceIndex).ToArray());
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 2 }, w.Sectors.Select(s => s.Weight).ToArray());
            Assert.AreEqual(2, w.ChosenIndex, "unit 4 is in the last (Charisma) sector, which voted for the third answer");
            Assert.IsTrue(SimulatedParticipants.IsSimulated(w.ResultSpeakerId), "A bot speaks when its sector wins");
            HostDir.CancelAll("next");
            yield return WaitTerminal("Cancelled", 0);
            bots.Plan = SimulatedVotePlan.FollowHuman; bots.SetCharisma(2, false);
            HostDir.ResetPlaythrough(HostDir.PlaythroughId); // the first run committed an answer for this node; start from scratch
            yield return new WaitForSecondsRealtime(.4f);
            int before = snaps[0].Count;
            HostDir.RequestStart(SourceId);
            yield return Until(() => snaps[0].Skip(before).Any(s => s.Kind == GroupPhase.Voting), "Second run votes");
            Vote(0, "friends");
            yield return Until(() => snaps[0].Skip(before).Any(s => s.Kind == GroupPhase.Unanimous || s.Kind == GroupPhase.ChosenLine), "Followers copy the human: unanimity");
            Assert.IsFalse(snaps[0].Skip(before).Any(s => s.Kind == GroupPhase.Wheel && s.NodeId == "ask"));
        }

        [UnityTest]
        public IEnumerator NoSimulatedVotersExistUnlessALabAsksForThem()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            Assert.AreEqual(0, HostDir.Simulated.Count, "No bots unless a lab asks for them");
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1);
            var s = Last(1);
            Assert.AreEqual(2, s.Voters.Length);
            Assert.IsTrue(s.Voters.All(v => !SimulatedParticipants.IsSimulated(v.ClientId)));
            HostDir.CancelAll();
        }


        // ------------------------------------------------------------------ Solo observers and the one-player fallback

        private const string LongSoloJson = "{\"entry_rules_first_match\":[{\"node\":\"hello\"}],\"nodes\":[" +
            "{\"id\":\"hello\",\"speaker\":\"Привратник\",\"text\":\"Холодная ночь. Что тебе нужно в замке в такой поздний час?\",\"choices\":[" +
            "{\"id\":\"ask\",\"text\":\"Расскажи про замок.\",\"next\":\"tale\"},{\"id\":\"bye\",\"text\":\"Скрытый вариант, который никто не должен увидеть.\",\"next\":\"END\"}]}," +
            "{\"id\":\"tale\",\"speaker\":\"Привратник\",\"text\":\"Наверху давно никто не смеётся.\",\"choices\":[{\"id\":\"thanks\",\"text\":\"Спасибо.\",\"next\":\"END\"}]}]}";

        private IEnumerator Answer(int peer, string choiceId)
        {
            yield return Until(() => soloNodes[peer].Count > 0 && !soloNodes[peer][soloNodes[peer].Count - 1].Waiting && soloNodes[peer][soloNodes[peer].Count - 1].Choices.Length > 0, "A Solo node with answers reached the participant");
            var node = soloNodes[peer][soloNodes[peer].Count - 1];
            Assert.IsTrue(dirs[peer].SendSoloChoice(node.RunId, node.Revision, choiceId));
        }

        [UnityTest]
        public IEnumerator SoloObserversSeeOnlySpokenLinesOverTheirSpeakersAndALateViewerSeesTheRemainingTime()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(2);
            HostDir.UseTimings(.15f, .15f, .1f, .3f, .2f, 8f, 10f); // lines stay readable for 8 seconds
            solo.Configure(SoloId, LongSoloJson, "Привратник", 6f, false);
            dirs[1].RequestStart(SoloId);
            yield return Until(() => soloLines[0].Count > 0 && soloLines[2].Count > 0, "Both observers get the NPC line");
            Assert.AreEqual(0, soloLines[1].Count, "The participant has its own panel and gets no duplicate of the line");
            var npc = soloLines[0][0];
            Assert.AreEqual("Привратник", npc.SpeakerName); Assert.IsFalse(npc.PlayerSpeaker);
            StringAssert.Contains("Холодная ночь", npc.Text);
            Assert.AreEqual(1, HostDir.ActiveSoloCount); Assert.AreEqual(0, HostDir.ActiveGroupCount, "Observers do not become participants");
            yield return Until(() => Blocked(1), "The participant is locked");
            Assert.IsFalse(Blocked(0) || Blocked(2), "Observers keep moving and interacting");
            var labels0 = dirs[0].GetComponent<SoloObserverLabels>(); var labels1 = dirs[1].GetComponent<SoloObserverLabels>();
            Assert.AreEqual(1, labels0.ActiveCount); Assert.AreEqual(0, labels1.ActiveCount, "No label over the participant's own panel");
            StringAssert.Contains("Холодная ночь", labels0.TextOf(npc.RunId)); Assert.AreEqual("Привратник", labels0.NameOf(npc.RunId), "The speaker is named, not only coloured");

            // A viewer that arrives in the middle of the line sees only what remains of it.
            yield return AddClient();
            int late = dirs.Count - 1;
            yield return new WaitForSecondsRealtime(.35f);
            dirs[late].RequestSnapshot();
            yield return Until(() => soloLines[late].Count > 0, "The late viewer gets the current line");
            Assert.AreEqual(npc.Text, soloLines[late][0].Text);
            Assert.Less(soloLines[late][0].RemainingSeconds, soloLines[late][0].TotalSeconds, "Remaining time, not the whole line again");
            Assert.Greater(soloLines[late][0].RemainingSeconds, 0f);

            // The participant's answer is shown over the participant; options that were not chosen are never sent.
            yield return Answer(1, "ask");
            yield return Until(() => soloLines[0].Any(l => l.PlayerSpeaker), "Observers get the chosen answer");
            var answer = soloLines[0].First(l => l.PlayerSpeaker);
            Assert.AreEqual("Расскажи про замок.", answer.Text); Assert.AreEqual(managers[1].LocalClientId, answer.PlayerClientId);
            Assert.IsFalse(Everyone.Where(p => p != 1).SelectMany(p => soloLines[p]).Any(l => l.Text.Contains("Скрытый вариант")), "Unchosen answers stay private");

            // Ending clears every label and releases the participant.
            dirs[1].RequestCancel(npc.RunId);
            yield return Until(() => labels0.ActiveCount == 0 && !Blocked(1) && HostDir.ActiveSoloCount == 0, "Cancel cleans labels, lease and run");
            Assert.AreEqual(0, dirs[2].GetComponent<SoloObserverLabels>().ActiveCount);
        }

        [UnityTest]
        public IEnumerator SoloEndsWhenItsPlayerWalksAwayAndFreesTheLease()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            solo.Configure(SoloId, LongSoloJson, "Привратник", 6f, false);
            dirs[1].RequestStart(SoloId);
            yield return Until(() => HostDir.ActiveSoloCount == 1 && Blocked(1), "Solo runs");
            BodyOnServer(1).transform.position = new Vector3(60f, 0f, 0f);
            yield return Until(() => HostDir.ActiveSoloCount == 0 && !Blocked(1), "Walking out of range ends the conversation and frees the lease");
            Assert.AreEqual(DialogueEndReason.Cancelled, completions.Last().Reason);
        }

        [UnityTest]
        public IEnumerator GroupDialogueRunsAsSoloForOnePlayerWhenAllowedAndStillAppliesItsEffectsOnce()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(0);
            source.AllowSoloFallback = true;
            HostDir.RequestStart(SourceId);
            yield return Answer(0, "friends");
            yield return Until(() => soloNodes[0].Any(n => n.Waiting), "The answer is being spoken");
            yield return Until(() => effects.ContainsKey("trust"), "The effect fires after the answer was spoken");
            yield return Answer(0, "go");
            yield return Until(() => completions.Count == 1, "The fallback run completes");
            Assert.IsTrue(completions[0].RanAsSoloFallback); Assert.AreEqual(DialogueEndReason.Completed, completions[0].Reason);
            Assert.AreEqual(1, effects["trust"]); Assert.AreEqual(1, effects["gate"]);
            Assert.AreEqual(0, HostDir.ActiveGroupCount, "No vote and no wheel for one player");
        }

        // ------------------------------------------------------------------ closing lines and the Solo start node

        private const string ClosingGroupJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"ask\"}],\"nodes\":[" +
            "{\"id\":\"ask\",\"speaker\":\"Страж\",\"text\":\"Готовы?\",\"choices\":[{\"id\":\"go\",\"text\":\"Да\",\"next\":\"bye\",\"effect\":\"confirmed\"}]}," +
            "{\"id\":\"bye\",\"speaker\":\"Страж\",\"text\":\"Тогда идите.\"}]}";
        private const string ClosingSoloJson = "{\"entry_rules_first_match\":[{\"node\":\"hello\"}],\"nodes\":[" +
            "{\"id\":\"hello\",\"speaker\":\"Привратник\",\"text\":\"Что нужно?\",\"choices\":[{\"id\":\"ok\",\"text\":\"Ничего\",\"next\":\"bye\"}]}," +
            "{\"id\":\"bye\",\"speaker\":\"Привратник\",\"text\":\"Тогда прощай.\"}]}";
        private const string SoloStartJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"when\":{\"phase\":\"solo\"},\"node\":\"greet_solo\"},{\"node\":\"greet\"}],\"nodes\":[" +
            "{\"id\":\"greet\",\"speaker\":\"Страж\",\"text\":\"Спорьте и крутите колесо.\",\"choices\":[{\"id\":\"a\",\"text\":\"Ладно\",\"next\":\"END\"}]}," +
            "{\"id\":\"greet_solo\",\"speaker\":\"Страж\",\"text\":\"Ты один. Что скажешь?\",\"choices\":[{\"id\":\"b\",\"text\":\"Ладно\",\"next\":\"END\"}]}]}";

        [UnityTest]
        public IEnumerator AClosingLineEndsAGroupOfFourCompletedWithoutAnyVoteWheelOrConfirmation()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(3);
            source.Configure(SourceId, ClosingGroupJson, "Страж", 6f, false);
            HostDir.UseTimings(.15f, .15f, .1f, .3f, .2f, 1.5f, 2f); // the closing line stays 1.5 s so the subtitle can be observed
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1, 2, 3);
            foreach (int p in Everyone) Vote(p, "go");
            yield return Until(() => DialogueSpeech.ActiveSubtitleText == "Тогда идите.", "The closing line is spoken as a subtitle");
            Assert.IsFalse(snaps[0].Any(x => x.NodeId == "bye" && x.Kind == GroupPhase.Voting), "...and no vote panel opens for it");
            yield return Until(() => completions.Count == 1, "The session completes by itself after the closing line");
            Assert.AreEqual(DialogueEndReason.Completed, completions[0].Reason);
            foreach (int p in Everyone)
            {
                var closing = snaps[p].FirstOrDefault(x => x.NodeId == "bye" && x.Kind == GroupPhase.Line);
                Assert.AreEqual("Тогда идите.", closing.Line, "Peer " + p + " received the closing line");
                Assert.AreEqual(0, closing.Choices.Length);
                Assert.IsFalse(snaps[p].Any(x => x.NodeId == "bye" && (x.Kind == GroupPhase.Voting || x.Kind == GroupPhase.Wheel || x.Kind == GroupPhase.Unanimous)),
                    "No vote, no wheel and no confirmation on a closing line");
            }
            yield return WaitTerminal("Everybody sees the end", 0, 1, 2, 3);
            Assert.AreEqual(GroupPhase.Ended, Last(1).Kind);
            yield return Until(() => Everyone.All(p => !Blocked(p)), "Every lease is released");
        }

        [UnityTest]
        public IEnumerator OnlyTheSoloSpeakerCanAdvanceTheAnswerAndClosingTimers()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            HostDir.UseTimings(0, 0, 0, 1, 0, 10f, 20f);
            solo.Configure(SoloId, ClosingSoloJson, "Frank", 6f, false);
            dirs[1].RequestStart(SoloId);
            yield return Answer(1, "ok");
            yield return Until(() => soloNodes[1].Last().Waiting, "Owner received the spoken answer");
            var answer = soloNodes[1].Last();
            HostDir.RequestSoloLineSkip(answer.RunId, answer.Revision, false);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsFalse(soloNodes[1].Last().Closing, "An observer cannot advance the owner's answer");
            dirs[1].RequestSoloLineSkip(answer.RunId, answer.Revision, false);
            yield return Until(() => soloNodes[1].Last().Closing, "Answer advanced immediately", .8f);
            var closing = soloNodes[1].Last();
            dirs[1].RequestSoloLineSkip(answer.RunId, answer.Revision, false);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.IsEmpty(completions, "A delayed answer skip cannot end the closing line");
            dirs[1].RequestSoloLineSkip(closing.RunId, closing.Revision, true);
            yield return Until(() => soloNodes[1].Last().Ended && !Blocked(1), "Closing skip released the owner", 1f);
            Assert.AreEqual(DialogueEndReason.Completed, completions.Single().Reason);
        }

        [UnityTest]
        public IEnumerator MajorityAdvancesOnlyTheCurrentSharedLine()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(3);
            HostDir.UseTimings(10f, 10f, 0, 1, 0, 10f, 20f);
            source.Configure(SourceId, ClosingGroupJson, "Frank", 6f, false);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", Everyone);
            foreach (int peer in Everyone) Vote(peer, "go");
            yield return Until(AllLast(s => s.Kind == GroupPhase.Unanimous, Everyone), "All see the committed answer");
            var answer = Last(0);
            dirs[0].RequestGroupLineSkip(answer.SessionId, answer.Revision);
            dirs[0].RequestGroupLineSkip(answer.SessionId, answer.Revision);
            dirs[1].RequestGroupLineSkip(answer.SessionId, answer.Revision);
            yield return Until(AllLast(s => s.LineSkipVotes == 2, Everyone), "Everyone sees two distinct skip votes", 1f);
            Assert.AreEqual(GroupPhase.Unanimous, Last(0).Kind, "Two distinct votes out of four are insufficient");
            dirs[2].RequestGroupLineSkip(answer.SessionId, answer.Revision);
            yield return Until(AllLast(s => s.Kind == GroupPhase.Line && s.NodeId == "bye", Everyone),
                "Majority advances the spoken answer on all peers", 1f);
            var closing = Last(0);
            dirs[3].RequestGroupLineSkip(answer.SessionId, answer.Revision);
            dirs[1].RequestGroupLineSkip(closing.SessionId, closing.Revision);
            dirs[2].RequestGroupLineSkip(closing.SessionId, closing.Revision);
            yield return Until(AllLast(s => s.LineSkipVotes == 2, Everyone), "Only votes for the closing line count", 1f);
            Assert.IsEmpty(completions, "Votes from the spoken answer did not carry to the closing line");
            dirs[3].RequestGroupLineSkip(closing.SessionId, closing.Revision);
            yield return Until(AllLast(s => s.Kind == GroupPhase.Ended, Everyone), "Majority completed the closing line", 1f);
            Assert.AreEqual(DialogueEndReason.Completed, completions.Single().Reason);
            Assert.AreEqual(1, effects["confirmed"], "The committed choice still applies exactly once");
        }

        [UnityTest]
        public IEnumerator AClosingLineEndsASoloRunCompletedAndSoDoesAClosingEntryNode()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(0);
            solo.Configure(SoloId, ClosingSoloJson, "Привратник", 6f, false);
            HostDir.RequestStart(SoloId);
            yield return Answer(0, "ok");
            yield return Until(() => completions.Count == 1, "The Solo run completes after the closing line", 15f);
            Assert.AreEqual(DialogueEndReason.Completed, completions[0].Reason); Assert.AreEqual(0, HostDir.ActiveSoloCount);
            var closing = soloNodes[0].First(n => n.Closing);
            Assert.AreEqual("Тогда прощай.", closing.Text); Assert.AreEqual(0, closing.Choices.Length);

            // A graph that is nothing but a closing line is one spoken line and a normal completion.
            solo.Configure(SoloId, "{\"entry_rules_first_match\":[{\"node\":\"only\"}],\"nodes\":[{\"id\":\"only\",\"speaker\":\"Привратник\",\"text\":\"Ворота закрыты.\"}]}", "Привратник", 6f, false);
            yield return new WaitForSecondsRealtime(.4f);
            HostDir.RequestStart(SoloId);
            yield return Until(() => completions.Count == 2, "A one-line graph completes", 15f);
            Assert.AreEqual(DialogueEndReason.Completed, completions[1].Reason);
        }

        [UnityTest]
        public IEnumerator ASoloFallbackOpensAtTheSoloStartNodeAndAGroupOpensAtTheGeneralOne()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(0);
            source.Configure(SourceId, SoloStartJson, "Страж", 6f, true);
            HostDir.RequestStart(SourceId);
            yield return Until(() => soloNodes[0].Count > 0, "The fallback run starts");
            Assert.AreEqual("Ты один. Что скажешь?", soloNodes[0][0].Text, "Phase \"solo\" selects greet_solo");
            HostDir.CancelAll();
        }

        [UnityTest]
        public IEnumerator TwoPlayersOpenTheGeneralGreetingNotTheSoloOne()
        {
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            source.Configure(SourceId, SoloStartJson, "Страж", 6f, true);
            HostDir.RequestStart(SourceId);
            yield return Until(AllSaw(s => s.NodeId == "greet", 0, 1), "A real group starts at the general greeting");
            Assert.IsFalse(snaps[0].Any(s => s.NodeId == "greet_solo"));
            HostDir.CancelAll();
        }

        // ------------------------------------------------------------------ readability

        private const string LongGroupJson = "{\"mode\":\"group\",\"entry_rules_first_match\":[{\"node\":\"ask\"}],\"nodes\":[" +
            "{\"id\":\"ask\",\"speaker\":\"Страж ворот\",\"text\":\"Стойте. Кто вы такие и зачем пришли в замок в такой час, когда ворота давно пора закрывать и в округе неспокойно?\",\"choices\":[" +
            "{\"id\":\"a\",\"text\":\"Мы мирные путники, идущие издалека. Мы устали, голодны и готовы заплатить за ночлег и еду, если вы откроете нам ворота и позволите отдохнуть до рассвета.\",\"next\":\"END\"}," +
            "{\"id\":\"b\",\"text\":\"Это не твоё дело, стражник. Открой ворота немедленно, иначе мы войдём сами, и тогда вам всем придётся очень пожалеть о таком приёме на пороге вашего замка.\",\"next\":\"END\"}," +
            "{\"id\":\"c\",\"text\":\"Мы ничего не скажем.\",\"next\":\"END\"}]}]}";

        [UnityTest]
        public IEnumerator LongRussianAnswersAreShownInFullAndThePanelFitsTheScreen()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(1);
            source.Configure(SourceId, LongGroupJson, "Страж ворот", 6f, false);
            var nameLabel = new GameObject("NPC name").AddComponent<TextMesh>(); nameLabel.transform.SetParent(sourceObject.transform, false);
            var nameRenderer = nameLabel.GetComponent<Renderer>();
            Assert.IsTrue(nameRenderer.enabled);
            HostDir.RequestStart(SourceId);
            yield return WaitVoting("ask", 0, 1);
            yield return Until(() => !nameRenderer.enabled, "The NPC's world text is hidden while a dialogue panel is on screen");
            yield return null; yield return null; yield return null;
            Canvas.ForceUpdateCanvases();
            var canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Where(c => c.name == "Dialogue UI").ToArray();
            Assert.AreEqual(2, canvases.Length, "One dialogue canvas per peer");
            foreach (var canvas in canvases)
            {
                var panel = canvas.transform.Find("Group vote panel") as RectTransform;
                Assert.IsNotNull(panel); Assert.IsTrue(panel.gameObject.activeInHierarchy);
                Assert.LessOrEqual(panel.rect.height, 900f, "The panel fits the reference screen height");
                int shown = 0;
                foreach (var text in panel.GetComponentsInChildren<UnityEngine.UI.Text>(false))
                {
                    if (text.transform.parent.name.StartsWith("Answer ") && text.gameObject.name == "Text")
                    {
                        shown++;
                        Assert.GreaterOrEqual(text.rectTransform.rect.height, text.preferredHeight - 1f, "The answer is not cut off: " + text.text);
                    }
                }
                Assert.AreEqual(3, shown, "All three answers are on the panel");
                var longest = panel.GetComponentsInChildren<UnityEngine.UI.Text>(false).First(t => t.text.Contains("Мы мирные путники") && t.transform.parent.name.StartsWith("Answer "));
                StringAssert.Contains("до рассвета.", longest.text, "The full text, not a shortened version");
                Assert.Greater(longest.preferredHeight, longest.fontSize * 2f, "A long answer wraps over several lines");
            }
            HostDir.CancelAll();
            yield return Until(() => nameRenderer.enabled, "The NPC's world text comes back when the dialogue ends");
        }

        // ------------------------------------------------------------------ Event Focus adapter

        private readonly List<GameObject> extras = new List<GameObject>();

        private sealed class FocusFixture
        {
            public GameObject Host;
            public EventFocusSequence Sequence;
            public DialogueFocusStep Step;
            public int Finished, Cancelled;
        }

        private static void SetField(object target, string name, object value)
            => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

        private FocusFixture MakeFocus(DialogueSource dialogue)
        {
            var fixture = new FocusFixture { Host = new GameObject("Focus Step Fixture") }; extras.Add(fixture.Host);
            fixture.Host.SetActive(false);
            fixture.Step = fixture.Host.AddComponent<DialogueFocusStep>(); // adds the sequence and the focus source it requires
            fixture.Sequence = fixture.Host.GetComponent<EventFocusSequence>();
            var focus = fixture.Host.GetComponent<EventFocusSource>();
            SetField(focus, "lookTarget", HostDir.transform);
            var step = new FocusEventStep(); SetField(step, "wait", FocusStepWait.Signal);
            step.OnEnter.AddListener(fixture.Step.BeginDialogue);
            SetField(fixture.Sequence, "steps", new[] { step });
            ((UnityEvent)fixture.Sequence.GetType().GetField("onFinished", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fixture.Sequence)).AddListener(() => fixture.Finished++);
            ((UnityEvent)fixture.Sequence.GetType().GetField("onCancelled", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(fixture.Sequence)).AddListener(() => fixture.Cancelled++);
            fixture.Step.Source = dialogue;
            fixture.Host.SetActive(true);
            return fixture;
        }

        [UnityTest]
        public IEnumerator FocusStepCompletesByTokenWhenTheDialogueEndsAndCancelsInEveryOtherCase()
        {
            // Edit-mode yield instructions only run when yielded directly from the test body, never from a nested enumerator.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            yield return new EnterPlayMode();
            yield return Boot(0);
            var focus = MakeFocus(solo);
            // 1. A normal ending completes the captured step token.
            Assert.IsTrue(focus.Sequence.BeginFor(0));
            string token = focus.Step.ActiveToken; Assert.IsNotNull(token);
            Assert.IsFalse(focus.Sequence.CompleteStep("someone-elses-token"), "A foreign or late token cannot skip the step");
            yield return Until(() => soloNodes[0].Count > 0, "The Solo node reaches the player");
            var node = soloNodes[0][0];
            Assert.IsTrue(HostDir.SendSoloChoice(node.RunId, node.Revision, "bye"));
            yield return Until(() => focus.Finished == 1, "The sequence finishes after the dialogue", 15f);
            Assert.AreEqual(0, focus.Cancelled); Assert.IsFalse(focus.Sequence.IsRunning);
            Assert.AreEqual(0, HostDir.ActiveSoloCount);

            // 2. Cancelling the sequence (Safety Timeout, another event, Cancel) ends the dialogue; nothing is chosen.
            soloNodes[0].Clear();
            Assert.IsTrue(focus.Sequence.BeginFor(0));
            yield return Until(() => HostDir.ActiveSoloCount == 1, "A new run starts");
            focus.Sequence.Cancel();
            yield return Until(() => HostDir.ActiveSoloCount == 0, "Cancelling the sequence ends the dialogue");
            Assert.AreEqual(1, focus.Cancelled); Assert.AreEqual(1, focus.Finished);
            Assert.AreEqual(DialogueEndReason.Cancelled, completions.Last().Reason);

            // 3. The adapter's own limit cancels, never completes.
            focus.Step.MaxSeconds = .4f;
            Assert.IsTrue(focus.Sequence.BeginFor(0));
            yield return Until(() => focus.Cancelled == 2, "The time limit cancels the sequence");
            Assert.AreEqual(1, focus.Finished); Assert.AreEqual(0, HostDir.ActiveSoloCount);
            StringAssert.Contains("timed out", completions.Last().Notice);

            // 4. A higher-priority event interrupts explicitly.
            focus.Step.MaxSeconds = 0f;
            Assert.IsTrue(focus.Sequence.BeginFor(0));
            yield return Until(() => HostDir.ActiveSoloCount == 1, "Run again");
            Assert.IsTrue(focus.Step.InterruptDialogue());
            yield return Until(() => focus.Cancelled == 3 && HostDir.ActiveSoloCount == 0, "Interrupt cancels both");
            Assert.AreEqual(1, focus.Finished);

            // 5. A refusal (a Group dialogue for a team of one) cancels the step instead of hanging it.
            focus.Step.Source = source;
            string refusal = null; focus.Step.Refused += r => refusal = r;
            focus.Sequence.BeginFor(0);
            yield return Until(() => refusal != null && focus.Cancelled == 4, "Refusal cancels the sequence");
            Assert.AreEqual(DialogueTexts.NeedTeam, refusal);
            Assert.AreEqual(0, HostDir.ActiveGroupCount);
        }

        // ------------------------------------------------------------------ cleanup

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            DialogueDirector.AliveCheck = null;
            foreach (var manager in managers) if (manager != null) manager.Shutdown();
            // Shutdown() only requests; Netcode completes it on later frames. Wait for it before destroying anything.
            float until = Time.realtimeSinceStartup + 5f;
            while (managers.Any(m => m != null && (m.ShutdownInProgress || m.IsListening)) && Time.realtimeSinceStartup < until) yield return null;
            yield return null; yield return null;
            for (int i = managers.Count - 1; i >= 0; i--) if (managers[i] != null) Object.Destroy(managers[i].gameObject);
            foreach (var extra in extras) if (extra != null) Object.Destroy(extra);
            extras.Clear();
            if (templateRoot != null) Object.Destroy(templateRoot);
            if (sourceObject != null) Object.Destroy(sourceObject);
            if (soloObject != null) Object.Destroy(soloObject);
            managers.Clear(); dirs.Clear(); snaps.Clear(); refusals.Clear(); rejections.Clear(); soloNodes.Clear(); soloLines.Clear(); effects.Clear(); completions.Clear();
            template = templateRoot = sourceObject = soloObject = null; source = solo = null;
            yield return null;
            if (Application.isPlaying) yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }
}
