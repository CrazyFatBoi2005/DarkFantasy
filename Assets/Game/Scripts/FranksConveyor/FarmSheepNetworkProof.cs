#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using DarkFantasy.Dialogue;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.UI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DarkFantasy.FranksConveyor
{
    // An opt-in two-process regression probe; ordinary players never run it.
    public sealed partial class FarmSheepNetworkProof : MonoBehaviour
    {
        private const string Switch = "-farm-sheep-proof";
        private static readonly Vector2[] YardRoute =
        {
            new(0,19.55f),new(0,24.2f),new(-4,27.5f),new(-13,31),new(-18,38),new(-8,44),new(0,46),
            new(9,48),new(17,55),new(13,62),new(8,65),new(3,68),new(-5,74),new(-14,74),new(-18.5f,74)
        };
        private bool host, solo;
        private string log;
        private FarmSheepRound round;
        private NetworkManager manager;
        private NetPlayer player;
        private PlayerBodyMover mover;
        private Collider ground;
        private DialogueDirector dialogue;
        private GroupSnapshot snapshot;
        private bool voting, done;
        private string refusal;
        private float nextMarker;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, Switch);
            if (at < 0 || at + 2 >= args.Length) return;
            var lobby = FindAnyObjectByType<FarmSheepPlaytest>();
            if (!lobby) return;
            var run = lobby.gameObject.AddComponent<FarmSheepNetworkProof>();
            run.solo = args[at + 1] == "solo";
            run.host = run.solo || args[at + 1] == "host";
            run.log = args[at + 2];
            Application.runInBackground = true;
        }

        private void Start() { StartCoroutine(Proof()); }

        private IEnumerator Proof()
        {
            var voice = FindAnyObjectByType<DarkFantasy.Voice.VoiceRuntime>();
            if (voice) voice.enabled = false;
            if (Environment.GetCommandLineArgs().Contains("-farm-dialogue-skip-proof"))
            {
                var arrival = FindAnyObjectByType<RavenArrivalLook>();
                if (arrival) arrival.enabled = false;
            }
            if (!GetComponent<FarmSheepPlaytest>().Launch(host, solo)) { Fail("could not start NGO transport"); yield break; }
            manager = GetComponent<NetworkManager>();
            yield return Until(() => manager.IsConnectedClient && manager.LocalClient?.PlayerObject != null, "client player");
            if (done) yield break;
            player = manager.LocalClient.PlayerObject.GetComponent<NetPlayer>();
            mover = player.GetComponent<PlayerBodyMover>();
            round = FindAnyObjectByType<FarmSheepRound>();
            dialogue = FindAnyObjectByType<DialogueDirector>();
            ground = GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<Collider>();
            yield return Until(() => dialogue && dialogue.IsSpawned && round && round.IsSpawned, "scene authorities");
            if (done) yield break;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-farm-yard-coaching-proof") >= 0)
            {
                yield return VerifyYardCoaching();
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-farm-party-failure-proof") >= 0)
            {
                yield return VerifyPartyFailure();
                yield break;
            }
            var hands = player.GetComponent<ItemHands>();
            if (hands.InteractionKey != UnityEngine.InputSystem.Key.E || hands.ThrowKey != UnityEngine.InputSystem.Key.Q)
            { Fail("incorrect farm controls"); yield break; }
            yield return Until(() => hands.Held && hands.Held.GetComponent<NetworkArtifactCarry>() is { IsSpawned: true }, "network starting lantern");
            if (done) yield break;
            if (solo)
            {
                yield return VerifySolo(hands);
                if (done) yield break;
                done = true;
                Application.Quit(0);
                yield break;
            }
            var args = Environment.GetCommandLineArgs();
            int keyboardProbe = Array.IndexOf(args, "-farm-keyboard-only");
            if (keyboardProbe >= 0 && keyboardProbe + 1 < args.Length)
            {
                bool controls = args[keyboardProbe + 1] == (host ? "host" : "client");
                yield return Until(() => OtherHands()?.Held != null, "both players hold their starting lanterns");
                if (done) yield break;
                if (controls) yield return VerifyKeyboard(hands);
                else
                {
                    yield return Until(() => OtherHands() is { Held: null }, "other player threw lantern with Q");
                    if (!done) Note("PASS: observed other player's lantern leave its hand");
                }
                if (done) yield break;
                if (host) yield return new WaitForSeconds(3f);
                done = true;
                Application.Quit(0);
                yield break;
            }
            var lantern = hands.Held;
            dialogue.StartRefused += reason => refusal = reason;
            dialogue.GroupSnapshotReceived += value => { snapshot = value; voting = value.Kind == GroupPhase.Voting; };
            mover.Autopilot = true;
            if (host)
            {
                player.Teleport(new Vector3(1.3f,6.06f,-3f),Quaternion.identity);
                yield return new WaitForSeconds(.25f);
                dialogue.RequestStart(FarmSheepRound.FrankId);
                yield return Until(() => !string.IsNullOrEmpty(refusal), "group refuses absent partner");
                if (done) yield break;
                Note("PASS: group refused while partner absent: " + refusal);
                dialogue.UseTimings(.12f,.12f,.05f,.08f,.12f,.2f,.4f);
            }
            else
            {
                yield return new WaitForSeconds(1.0f);
                // The owner sets its start position. Subsequent travel uses the stock character mover.
                PlaceOwner(new Vector3(-.65f,6.06f,-3.2f));
            }
            yield return Until(() => NetPlayer.All.Count >= 2, "two actual network players");
            if (done) yield break;
            if (host)
            {
                yield return Until(() => FarPeerNearFrank(), "partner physically at porch");
                if (done) yield break;
                dialogue.RequestStart(FarmSheepRound.FrankId);
            }
            yield return Until(() => voting, "both peers receive the shared vote");
            if (done) yield break;
            if (snapshot.Voters.Length != 2) { Fail("incorrect dialogue roster"); yield break; }
            if (hands.Held != lantern) { Fail("lantern dropped during group dialogue"); yield break; }
            dialogue.SendVote(snapshot.SessionId,snapshot.NodeId,snapshot.Revision,snapshot.Choices[0].Id);
            yield return Until(() => round.Briefed, "both votes complete group conversation");
            if (done) yield break;
            if (hands.Held != lantern) { Fail("lantern dropped at dialogue end"); yield break; }
            yield return Until(() =>
            {
                foreach (var peer in NetPlayer.All)
                    if (peer && !peer.IsOwner && peer.GetComponent<ItemHands>().Held) return true;
                return false;
            }, "remote lantern attached");
            if (done) yield break;
            Note("PASS: shared dialogue with 2 distinct NGO clients; held lantern retained and replicated");
            float lane = host ? .58f : -.58f;
            foreach (var z in new[]{-1.7f, .2f, 2.1f, 8.9f})
            {
                yield return Walk(new Vector2(lane,z));
                if (done) yield break;
            }
            var yardDoor = FindObjectsByType<DoorInteract>(FindObjectsSortMode.None).Single(door => door.name == "Yard wall | door");
            if (host)
            {
                var interaction = player.GetComponent<ConveyorPlayerInteraction>();
                yield return Until(() => NetPlayer.All.All(peer => peer && peer.transform.position.z > 8.3f) &&
                    (yardDoor.Open || yardDoor.CanToggle(interaction)), "both players reach the yard door");
                if (done) yield break;
                if (!yardDoor.Open) yardDoor.Toggle(interaction);
            }
            yield return Until(() => yardDoor.Open && FindObjectsByType<AudioSource>(FindObjectsSortMode.None)
                .Any(s => s.clip && s.clip.name == "PorchDoor" && (s.transform.position - yardDoor.transform.position).sqrMagnitude < .01f),
                "yard door replicated the opening creak");
            if (done) yield break;
            Note("PASS: opening the yard door replicated its spatial creak");
            foreach (var z in new[]{13f, 19.55f})
            {
                yield return Walk(new Vector2(lane,z));
                if (done) yield break;
            }
            yield return Until(() => round.HouseClosed, "Frank enters last and door closes");
            if (done) yield break;
            Note("PASS: player walked through house; shared front door closed");
            var pastureGate = GameObject.Find("Pasture | timber gate")?.GetComponent<FarmPushGate>();
            var healthyGate = GameObject.Find("Healthy sheep | timber gate")?.GetComponent<FarmPushGate>();
            foreach (var p in YardRoute)
            {
                yield return Walk(p + (host ? Vector2.zero : new Vector2(.24f,.15f)));
                if (done) yield break;
            }
            if (pastureGate)
            {
                yield return Until(() => NetPlayer.All.Count(p => p && p.transform.position.x < -17.8f) == 2, "both players enter the pasture");
                if (done) yield break;
            }
            bool healthy = host != (!solo && Environment.GetCommandLineArgs().Contains("-farm-yard-guest-healthy"));
            int index = healthy ? 0 : 1;
            var verdict = healthy ? FarmSheepRound.Command.Normal : FarmSheepRound.Command.Anomaly;
            var actor = round.Animals[index];
            yield return ClaimYardSheep(index, healthy ? Vector3.forward : Vector3.right);
            if (done) yield break;
            round.Aim(index,new Vector2(24,8));
            yield return Until(() => round.Sheep(index).Angles.x > 16f, "head turn replicated");
            if (done) yield break;
            Note("PASS: inspection and head turn replicated");
            yield return Until(() => !round.Sheep(index).AwaitingCoaching, "Frank finishes the personal tutorial");
            if (done) yield break;
            if (!healthy)
            {
                round.Act(FarmSheepRound.Command.Normal,index);
                yield return new WaitForSeconds(.25f);
                if (round.Sheep(index).Status != FarmSheepRound.Step.Inspecting) { Fail("abnormal sheep accepted as normal"); yield break; }
                Note("PASS: wrong diagnosis rejected");
            }
            round.Act(verdict,index);
            yield return Until(() => round.Sheep(index).Status == FarmSheepRound.Step.Leading, "correct verdict creates rope lead");
            if (done) yield break;
            Note("PASS: rope attached");
            if (!host)
            {
                var keyboard = InputSystem.AddDevice<Keyboard>();
                var sheepCollider = actor.GetComponentInChildren<Collider>();
                yield return AimAt(sheepCollider, sheepCollider.bounds.center + Vector3.up * 3f);
                if (done) yield break;
                yield return Tap(keyboard, Key.E);
                if (round.Sheep(index).Status != FarmSheepRound.Step.Leading) { Fail("E released the sheep without aiming at it"); yield break; }
                yield return AimAt(sheepCollider, sheepCollider.bounds.center, true);
                if (done) yield break;
                yield return Tap(keyboard, Key.X);
                if (round.Sheep(index).Status != FarmSheepRound.Step.Leading) { Fail("X still releases the sheep"); yield break; }
                yield return Tap(keyboard, Key.E);
                yield return Until(() => round.Sheep(index).Status == FarmSheepRound.Step.Waiting, "E releases the aimed-at sheep", 4f);
                if (done) yield break;
                yield return Until(() => GameObject.Find("Farm sound: RopeRelease") != null, "guest receives the rope-release cue", 3f);
                if (done) yield break;
                if (hands.Held != lantern) { Fail("sheep interaction dropped the lantern"); yield break; }
                yield return Tap(keyboard, Key.E);
                yield return Until(() => round.Sheep(index).Status == FarmSheepRound.Step.Inspecting, "released sheep can be inspected again", 4f);
                if (done) yield break;
                round.Act(verdict,index);
                yield return Until(() => round.Sheep(index).Status == FarmSheepRound.Step.Leading, "lead can be attached again", 4f);
                if (done) yield break;
                InputSystem.RemoveDevice(keyboard);
                mover.SetEventFocusLook(player.transform.rotation);
                Note("PASS: E only releases an aimed-at sheep; X has no effect; the sheep can be led again");
            }
            if (healthy)
            {
                foreach (var p in new[]{new Vector2(-22.8f,76.3f),new Vector2(-22.8f,78.6f),new Vector2(-22.8f,84.95f),new Vector2(-23.15f,88.0f)})
                {
                    yield return Walk(p,.4f,.32f);
                    if (done) yield break;
                    Note("Sheep at " + actor.transform.position + " step=" + round.Sheep(index).Status + " obstacle=" + actor.LastObstruction);
                    yield return new WaitForSeconds(.7f);
                }
            }
            else
            {
                foreach (var p in new[]{new Vector2(-23.2f,67.5f),new Vector2(-22.7f,65.62f)})
                {
                    yield return Walk(p,.44f,.54f);
                    if (done) yield break;
                }
                Note("Before cage action: sheep=" + actor.transform.position + " feet=" + player.transform.position);
                yield return Until(() => Vector3.Distance(actor.transform.position,new Vector3(-22.7f,-6f,64.7f)) < 2.8f,"sheep reaches cage");
                if (done) yield break;
                var gate = GameObject.Find("Quarantine | open iron cage").transform;
                var floor = gate.Find("Iron floor").GetComponent<Collider>();
                yield return AimAt(floor, gate.TransformPoint(0f, .11f, -.23f), true);
                if (done) yield break;
                var keyboard = InputSystem.AddDevice<Keyboard>();
                yield return Tap(keyboard, Key.E);
                InputSystem.RemoveDevice(keyboard);
            }
            if (healthy)
            {
                int post = NorthTiePost(-23.15f);
                if (post < 0) { Fail("healthy-pen tie post missing"); yield break; }
                var target = round.TiePosts[post].bounds.center;
                yield return Until(() => Vector3.ProjectOnPlane(target-actor.transform.position,Vector3.up).magnitude <= 2.6f,
                    "healthy sheep reaches the tie post");
                if (done) yield break;
                round.Act(FarmSheepRound.Command.Tie, index, post);
            }
            yield return Until(() => round.Sheep(index).Status == FarmSheepRound.Step.Delivered, "local sheep delivered");
            if (done) yield break;
            Note("PASS: local sheep delivered");
            if (host && healthyGate)
            {
                yield return FinishAdditionalYardSheep(healthyGate);
                if (done) yield break;
            }
            yield return Until(() => round.Ready, "whole flock delivered and pen secured", 60f);
            if (done) yield break;
            Note("PASS: whole flock delivered; ready=" + round.Ready + "; normal=" + round.Animals[0].transform.position + "; quarantine=" + round.Animals[1].transform.position);
            var shared = FarmLiftNetwork.Active;
            if (!shared || !shared.IsSpawned) { Fail("shared lift missing"); yield break; }
            var lift = shared.Lift;
            var board = lift.Cabin.position;
            foreach (var c in lift.Cabin.GetComponentsInChildren<Collider>(true))
                if (c.name == "Cabin floor") { board = new Vector3(c.bounds.center.x,c.bounds.max.y,c.bounds.center.z); break; }
            Note("Lift upper floor " + board + ", lower " + lift.Landing(false));
            PlaceOwner(board + new Vector3(host ? -.6f : .55f,.055f,-.3f));
            yield return new WaitForSeconds(.45f);
            var lever = lift.GetComponentInChildren<ConveyorInteraction>();
            foreach (var c in FindObjectsByType<ConveyorInteraction>())
                if (c.Lift == lift && c.Action == FarmAction.LiftToggle) { lever = c; break; }
            if (!lever) { Fail("cabin button missing"); yield break; }
            if (host)
            {
                yield return Until(() =>
                {
                    foreach (var peer in NetPlayer.All)
                        if (peer && !peer.IsOwner && Vector3.Distance(peer.transform.position,board)<2f) return true;
                    return false;
                }, "partner boarded lift",10f);
                if (done) yield break;
                Note("Using " + lever.name + " at " + lever.transform.position + " from " + player.transform.position);
                shared.Request(lever);
                yield return null;
                if (!shared.Moving) { Fail("lift refused: " + shared.LastRefusal); yield break; }
            }
            yield return Until(() => shared.Moving, "one request starts lift on both peers");
            if (done) yield break;
            yield return Until(() => !lift.IsMoving && !lift.AtUpper && Mathf.Abs(lift.Cabin.position.y-lift.Landing(false).y)<.05f,
                "common lower landing");
            if (done) yield break;
            if (Mathf.Abs(player.transform.position.y - (board.y + lift.Landing(false).y - lift.Landing(true).y)) > 1.4f) { Fail("local passenger left behind: "+player.transform.position); yield break; }
            Note("PASS: one request brought cabin and local passenger to same lower landing");
            if (host)
            {
                yield return new WaitForSeconds(.4f);
                shared.Request(lever);
            }
            yield return Until(() => shared.Moving, "return trip starts on both peers");
            if (done) yield break;
            yield return Until(() => !lift.IsMoving && lift.AtUpper, "common upper landing");
            if (done) yield break;
            if (Mathf.Abs(player.transform.position.y - board.y) > 1.4f)
            { Fail("local passenger left behind on return: " + player.transform.position); yield break; }
            Note("PASS: cabin and local passenger returned to the upper landing");
            if (host) yield return new WaitForSeconds(1f);
            done = true;
            Application.Quit(0);
        }

        private IEnumerator VerifySolo(ItemHands hands)
        {
            if (Environment.GetCommandLineArgs().Contains("-farm-dialogue-skip-proof"))
            {
                yield return VerifySoloDialogueKeys();
                yield break;
            }
            var front = FindObjectsByType<ConveyorInteraction>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single(c => c.name == "Front door | locked at night").gameObject;
            var hinge = front.GetComponentInParent<DoorInteract>();
            if (!front.activeInHierarchy || !hinge || !hinge.IsClosed) { Fail("house door is not closed before briefing"); yield break; }
            var startingItem = hands.Held;
            mover.Autopilot = true;
            PlaceOwner(new Vector3(1.3f, 6.06f, -3f));
            yield return new WaitForSeconds(.3f);
            dialogue.UseTimings(.12f,.12f,.05f,.08f,.12f,.2f,.4f);
            dialogue.SoloNodeReceived += node =>
            {
                if (!node.Waiting && node.Choices is { Length: > 0 })
                    dialogue.SendSoloChoice(node.RunId, node.Revision, node.Choices[0].Id);
            };
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try { yield return Tap(keyboard, Key.E); }
            finally { InputSystem.RemoveDevice(keyboard); }
            yield return Until(() => round.Briefed && !hinge.IsClosed && front.activeInHierarchy, "E starts solo briefing with held lantern and swings door open");
            if (done) yield break;
            if (hands.Held != startingItem) { Fail("solo conversation dropped held item"); yield break; }
            foreach (float z in new[] { -1.7f, .2f, 2.1f, 8f, 13f, 19.55f })
            {
                yield return Walk(new Vector2(.58f, z));
                if (done) yield break;
            }
            yield return Until(() => round.HouseClosed && hinge.IsClosed && front.activeInHierarchy, "Frank swings door shut after solo player enters");
            if (!done) Note("PASS: solo briefing with held lantern, locked front door, walk through house and Frank closes it");
        }

        private IEnumerator VerifySoloDialogueKeys()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            mover.Autopilot = true;
            PlaceOwner(new Vector3(1.3f, 6.06f, -3f));
            yield return new WaitForSeconds(.3f);
            dialogue.UseTimings(.2f, .2f, .15f, .2f, .5f, 3f, 15f);
            SoloNodeMsg current = default;
            int received = 0;
            dialogue.SoloNodeReceived += node => { current = node; received++; };
            dialogue.RequestStart(FarmSheepRound.FrankId);
            yield return Until(() => received > 0 && current.Choices is { Length: > 0 }, "starting Frank line");
            if (done) yield break;

            var presenter = dialogue.GetComponent<DialoguePresenter>();
            var field = typeof(DialoguePresenter).GetField("lineVoice",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var voice = (DialogueVoicePlayer)field.GetValue(presenter);
            var directory = Path.GetDirectoryName(log);
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                yield return Until(() => voice.IsPresenting && voice.VisibleLength > 0, "Frank voice and gradual text");
                if (done) yield break;
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "dialogue-1-speaking.png"));
                yield return null;
                int line = received;
                yield return Tap(keyboard, Key.E);
                if (received != line || voice.IsPresenting || voice.VisibleLength != current.Text.Length)
                { Fail("E must stop Frank's voice and reveal the same line"); yield break; }
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "dialogue-2-revealed.png"));
                yield return null;
                yield return Tap(keyboard, Key.Enter);
                yield return Until(() => current.Waiting && !current.Closing, "Enter advanced to the voiced reply", 1f);
                if (done) yield break;
                Note("PASS: E revealed Frank's line; Enter continued through the single reply");
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "dialogue-3-advanced.png"));
                yield return Until(() => voice.IsPresenting && voice.VisibleLength > 0, "reply voice and gradual text");
                if (done) yield break;
                line = received;
                yield return Tap(keyboard, Key.Space);
                if (received != line || voice.IsPresenting || voice.VisibleLength != current.Text.Length)
                { Fail("Space must stop the Watcher's voice and reveal the same reply"); yield break; }
                double start = Time.realtimeSinceStartupAsDouble;
                yield return Tap(keyboard, Key.Escape);
                yield return Until(() => received > line, "second key advances the voiced line", 1.0f);
                if (done) yield break;
                Note("PASS: Space revealed without advancing; Escape continued in " +
                    (Time.realtimeSinceStartupAsDouble - start).ToString("F3") + " s");
                ScreenCapture.CaptureScreenshot(Path.Combine(directory, "dialogue-4-frank-closing.png"));
                yield return new WaitForSeconds(.5f);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            done = true;
            Application.Quit(0);
        }

        private IEnumerator VerifyKeyboard(ItemHands hands)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Cursor.lockState = CursorLockMode.Locked;
            var posture = player.GetComponent<DarkFantasy.Stealth.CrawlCapsule>();
            if (!posture) { Fail("crawl capsule missing"); yield break; }
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var lantern = hands.Held;
            dialogue.StartRefused += reason => refusal = reason;
            PlaceOwner(new Vector3(1.3f,6.06f,-3f));
            yield return new WaitForSeconds(.3f);
            KeyboardInput(keyboard, Key.E);
            yield return Until(() => !string.IsNullOrEmpty(refusal), "E requested a group talk with Frank", 4f);
            if (done) yield break;
            KeyboardInput(keyboard);
            yield return new WaitForSeconds(.7f);
            if (hands.Held != lantern) { Fail("E dropped the lantern"); yield break; }
            KeyboardInput(keyboard, Key.LeftCtrl);
            yield return Until(() => posture.IsLowered, "Ctrl lowers player capsule", 4f);
            if (done) yield break;
            KeyboardInput(keyboard);
            yield return Until(() => !posture.IsLowered, "releasing Ctrl restores player capsule", 4f);
            if (done) yield break;
            // Leave enough open space in the aim so a quick Q throws instead of placing on nearby support.
            mover.SetEventFocusLook(Quaternion.LookRotation(Vector3.up * .55f + player.transform.forward));
            yield return null;
            KeyboardInput(keyboard, Key.Q);
            yield return Until(() => hands.IsChargingThrow, "Q charges throw", 4f);
            if (done) yield break;
            KeyboardInput(keyboard);
            yield return Until(() => !hands.Held, "releasing Q throws lantern", 5f);
            if (done) yield break;
            InputSystem.RemoveDevice(keyboard);
            Note("PASS: E starts the dialogue request without dropping the lantern; Ctrl lowers and restores capsule; Q throws");
            if (!host) yield return new WaitForSeconds(1f);
        }

        private IEnumerator AimAt(Collider expectation, Vector3 point, bool mustHit = false)
        {
            var view = player.GetComponentInChildren<Camera>();
            for (int i = 0; i < 3; i++)
            {
                mover.SetEventFocusLook(Quaternion.LookRotation(point - view.transform.position));
                yield return null;
            }
            bool hitExpected = Physics.Raycast(view.transform.position,view.transform.forward,out var hit,2.25f,~0,QueryTriggerInteraction.Ignore)
                && hit.collider == expectation;
            if (mustHit && !hitExpected) Fail("camera aimed at " + (hit.collider ? hit.collider.name : "nothing")
                + " instead of " + expectation.name + "; ray from " + view.transform.position + " towards " + point);
        }

        private static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            KeyboardInput(keyboard, key);
            yield return null;
            KeyboardInput(keyboard);
            yield return new WaitForSeconds(.25f);
        }

        private IEnumerator VerifyPartyFailure()
        {
            var level = FindAnyObjectByType<ConveyorLevel>();
            var montage = level.GetComponent<PartyFailureCutscene>();
            var own = player.GetComponent<SkeletonBody>();
            yield return Until(() => NetPlayer.All.Count == 2 && own.World &&
                NetPlayer.All.First(peer => peer != player).GetComponent<SkeletonBody>().World,
                "ready party and arrival snapshot");
            if (done) yield break;
            var other = NetPlayer.All.First(peer => peer != player).GetComponent<SkeletonBody>();
            Note("READY: two network players");
            if (host)
            {
                yield return new WaitForSecondsRealtime(1.25f);
                if (!other.TryDie()) { Fail("first ash death rejected"); yield break; }
            }
            var first = host ? other : own;
            var survivor = host ? own : other;
            yield return Until(() => first.AshDead, "first ash death received");
            if (done) yield break;
            float partialUntil = Time.realtimeSinceStartup + 1.4f;
            while (Time.realtimeSinceStartup < partialUntil)
            {
                if (montage.Playing || !first.AshDead || survivor.AshDead)
                { Fail("one survivor must not start a cutscene or reset"); yield break; }
                yield return null;
            }
            Note("PASS: one survivor; no cutscene or rollback");

            if (host)
            {
                yield return new WaitForSecondsRealtime(.8f);
                if (!own.TryDie()) { Fail("last ash death rejected"); yield break; }
            }
            yield return Until(() => montage.Playing && GameplayInputGate.HasLocks, "shared cutscene and input lock");
            if (done) yield break;
            Note("PASS: one cutscene started");
            bool interrupt = !host && Array.IndexOf(Environment.GetCommandLineArgs(), "-farm-interrupt-party-failure") >= 0;
            if (interrupt)
            {
                montage.enabled = false;
                if (GameplayInputGate.HasLocks) { Fail("interruption left input locked"); yield break; }
            }
            yield return Until(() => !first.AshDead && !survivor.AshDead, "both bodies restored", 3);
            if (done) yield break;
            Note("PASS: both restored before gameplay reveal");
            if (!interrupt && !GameplayInputGate.HasLocks) { Fail("input returned before reveal"); yield break; }
            yield return Until(() => !montage.Playing && !GameplayInputGate.HasLocks, "end of cutscene and input release");
            if (done) yield break;
            float finalUntil = Time.realtimeSinceStartup + 1;
            while (Time.realtimeSinceStartup < finalUntil)
            {
                if (montage.Playing || first.AshDead || survivor.AshDead)
                { Fail("unexpected repeat or death after rollback"); yield break; }
                yield return null;
            }
            Note(interrupt ? "PASS: rollback completed after interruption" : "PASS: input released; no repeated cutscene");
            if (host) yield return new WaitForSecondsRealtime(2);
            done = true;
            Application.Quit(0);
        }

        private static ItemHands OtherHands()
        {
            foreach (var peer in NetPlayer.All)
                if (peer && !peer.IsOwner) return peer.GetComponent<ItemHands>();
            return null;
        }

        private static void KeyboardInput(Keyboard keyboard, params Key[] keys)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        }

        private bool FarPeerNearFrank()
        {
            foreach (var p in NetPlayer.All)
                if (p && !p.IsOwner && Vector3.Distance(p.transform.position,new Vector3(0f,6f,-3f)) < 3f) return true;
            return false;
        }

        private void PlaceOwner(Vector3 point)
        {
            var cc = player.GetComponent<CharacterController>();
            cc.enabled = false; player.transform.position = point; cc.enabled = true;
            mover.ResetMotionAfterRecovery();
        }

        private IEnumerator Walk(Vector2 goal, float radius = .5f, float speed = .95f)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            Vector3 p = new Vector3(goal.x,player.transform.position.y,goal.y);
            while ((new Vector2(player.transform.position.x,player.transform.position.z) - goal).magnitude > radius)
            {
                var delta = p - player.transform.position; delta.y = 0f;
                if (Time.realtimeSinceStartup >= deadline)
                {
                    Fail("walk blocked goal=" + goal + " feet=" + player.transform.position + " near=" +
                        string.Join(", ", Array.ConvertAll(Physics.OverlapSphere(player.transform.position + Vector3.up*.7f,.58f), c => c.name)));
                    yield break;
                }
                float turn = Mathf.DeltaAngle(player.transform.eulerAngles.y,Quaternion.LookRotation(delta).eulerAngles.y);
                mover.AutoTurn = Mathf.Clamp(turn * 4f / 220f,-1f,1f);
                mover.AutoMove = Mathf.Abs(turn) < 20f ? Vector2.up * speed : Vector2.zero;
                if (Time.realtimeSinceStartup >= nextMarker)
                {
                    nextMarker = Time.realtimeSinceStartup + 4f;
                    Note("Walk " + goal + " from " + player.transform.position +
                        (host && round.CanInspect ? " sheep=" + round.Animals[0].transform.position + "/" + round.Animals[0].LastObstruction +
                            " abnormal=" + round.Animals[1].transform.position + "/" + round.Animals[1].LastObstruction : ""));
                }
                yield return null;
            }
            mover.AutoTurn = 0f;
            mover.AutoMove = Vector2.zero;
            Note("Reached " + goal);
        }

        private IEnumerator Until(Func<bool> predicate, string stage, float seconds = 18f)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!predicate() && Time.realtimeSinceStartup < deadline) yield return null;
            if (!predicate()) Fail("timeout: " + stage);
        }

        private void Note(string value) { File.AppendAllText(log, value + "\n"); Debug.Log("[FarmSheepProof] " + value); }
        private void Fail(string value) { if (done) return; done = true; Note("FAIL: " + value); Application.Quit(1); }
    }
}
#endif
