using System.Collections;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Net;
using DarkFantasy.Stealth;
using NUnit.Framework;
using UHPA.Anatomy;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    public sealed class WatcherCrouchTests
    {
        [UnityTest]
        public IEnumerator CrouchUsesFeetAndCanPickUpAndCarryAHeavyItem()
        {
            WatcherCrawlRun.OpenScene();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();

            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(550f, 0f, 550f);
            floor.transform.localScale = new Vector3(20f, 1f, 25f);
            run.Teleport(new Vector3(550f, .52f, 543f), 0f);
            yield return Frames(40);

            float standingHead = run.Uhpa.RigBone(BoneRole.Head).position.y;
            float standingEye = run.View.transform.position.y;
            run.Crouch(true);
            yield return Frames(40);
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Crouch));
            Assert.That(run.Uhpa.CrouchWeight, Is.EqualTo(1f));
            Assert.That(run.Uhpa.CrawlWeight, Is.Zero);
            Assert.That(run.Uhpa.RigBone(BoneRole.Head).position.y, Is.LessThan(standingHead - .25f));
            Assert.That(run.View.transform.position.y, Is.LessThan(standingEye - .25f));

            var crate = HeavyItem(run.View.transform.position + run.View.transform.forward * .9f);
            run.Player.GetComponent<DarkFantasy.Characters.HeroStats>().CanLiftHeavyObjects = true;
            Physics.SyncTransforms();
            Assert.That(run.Hands.TryTake(), Is.True, "use the normal pickup action while crouched");
            yield return Frames(55);
            Assert.That(run.Hands.Held, Is.SameAs(crate));

            run.Walk(true);
            yield return Frames(45);
            var start = run.Player.transform.position;
            var initialSteps = run.Uhpa.GaitOutput.LeftStepCount + run.Uhpa.GaitOutput.RightStepCount;
            float maximumGripError = 0f;
            float minimumHeadClearance = float.PositiveInfinity;
            float minimumExtension = 1f;
            var head = run.Player.GetComponentInChildren<WatcherFloatingSkull>().SkullRenderer.GetComponentsInChildren<Renderer>();
            var crateRender = crate.GetComponent<Renderer>();
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                maximumGripError = Mathf.Max(maximumGripError,
                    Vector3.Distance(run.Uhpa.RigBone(BoneRole.RightHand).position, crate.Grip.position),
                    Vector3.Distance(run.Uhpa.RigBone(BoneRole.LeftHand).position, crate.SecondaryGrip.position));
                foreach (var surface in head)
                    minimumHeadClearance = Mathf.Min(minimumHeadClearance, surface.bounds.min.y - crateRender.bounds.max.y);
                minimumExtension = Mathf.Min(minimumExtension, ArmExtension(run, BoneRole.LeftUpperArm, BoneRole.LeftLowerArm, BoneRole.LeftHand),
                    ArmExtension(run, BoneRole.RightUpperArm, BoneRole.RightLowerArm, BoneRole.RightHand));
                Assert.That(run.Uhpa.CrawlWeight, Is.Zero);
            }
            float distance = Vector3.ProjectOnPlane(run.Player.transform.position - start, Vector3.up).magnitude;
            Assert.That(distance, Is.EqualTo(.75f * run.Mover.WalkSpeed).Within(.12f), "a second of forward crouch movement");
            Assert.That(run.Uhpa.GaitOutput.LeftStepCount + run.Uhpa.GaitOutput.RightStepCount, Is.GreaterThan(initialSteps + 1));
            Assert.That(maximumGripError, Is.LessThan(.035f));
            Assert.That(minimumHeadClearance, Is.GreaterThan(.02f), "the crate clears the skull and moving jaw");
            Assert.That(minimumExtension, Is.GreaterThan(.68f), "both arms reach forward through the stride");
            Assert.That(run.Hands.Held, Is.SameAs(crate));

            run.Walk(false);
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var player = run.Player.transform.position;
            float underside = player.y + run.Capsule.TopFor(LowPosture.Crouch) + .08f;
            roof.transform.position = new Vector3(player.x, underside + .1f, player.z);
            roof.transform.localScale = new Vector3(3f, .2f, 3f);
            Physics.SyncTransforms();
            run.Crouch(false);
            yield return Frames(40);
            Assert.That(run.Capsule.StandBlocked, Is.True);
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Crouch));
            Assert.That(run.Uhpa.CrouchWeight, Is.EqualTo(1f));
            Assert.That(run.View.transform.position.y, Is.LessThan(underside));
            Assert.That(run.Uhpa.RigBone(BoneRole.Head).position.y, Is.LessThan(underside));
            Assert.That(crate.Grip.position.y, Is.LessThan(underside));
            Object.Destroy(roof);
            yield return Frames(40);
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Standing));
            Assert.That(run.Uhpa.CrouchWeight, Is.Zero);
            Assert.That(run.Hands.Held, Is.SameAs(crate));

            Time.captureFramerate = 0;
            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator WatcherPlacedUnderALowCeilingCrouchesAndWalksOutWithoutCtrl()
        {
            WatcherCrawlRun.OpenScene();
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();

            var run = new WatcherCrawlRun();
            yield return run.Bind(true);
            Time.captureFramerate = 60;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(560f, 0f, 560f);
            floor.transform.localScale = new Vector3(12f, 1f, 14f);
            var underRoof = new Vector3(560f, .52f, 558f);
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            float underside = underRoof.y + run.Capsule.TopFor(LowPosture.Crouch) + .13f;
            roof.transform.position = new Vector3(underRoof.x, underside + .1f, underRoof.z);
            roof.transform.localScale = new Vector3(4f, .2f, 2f);
            Physics.SyncTransforms();

            run.Teleport(new Vector3(560f, .52f, 555f), 0f);
            yield return Frames(30);
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Standing));

            run.Walk(true);
            yield return Frames(70);
            run.Walk(false);
            Assert.That(run.Player.transform.position.z, Is.LessThan(underRoof.z - .8f),
                "walking into the leading edge still requires manual crouch");
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Standing));

            run.Teleport(underRoof, 0f);
            yield return Frames(40);
            Assert.That(run.Stealth.RequestedPosture, Is.EqualTo(LowPosture.Standing));
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Crouch));
            Assert.That(run.Uhpa.CrouchWeight, Is.EqualTo(1f));
            Assert.That(run.View.transform.position.y, Is.LessThan(underside));

            run.Walk(true);
            yield return Frames(90);
            Assert.That(run.Player.transform.position.z, Is.GreaterThan(underRoof.z + 1.3f));
            Assert.That(run.Capsule.Posture, Is.EqualTo(LowPosture.Standing));
            run.Walk(false);

            Time.captureFramerate = 0;
            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }

        [UnityTest]
        public IEnumerator BothPeersSeeTheOtherPlayersCrouch()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            yield return new EnterPlayMode();
            if (!Application.isPlaying) yield return new EnterPlayMode();

            foreach (var flow in Object.FindObjectsByType<PortalSessionFlow>()) flow.enabled = false;
            foreach (var lobby in Object.FindObjectsByType<LobbyState>()) lobby.enabled = false;
            foreach (var voice in Object.FindObjectsByType<DarkFantasy.Voice.VoiceRuntime>()) voice.enabled = false;

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = -.5f * Vector3.up;
            floor.transform.localScale = new Vector3(100f, 1f, 100f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Player.prefab");
            var host = Peer("Crouch host", prefab);
            var guest = Peer("Crouch guest", prefab);
            try
            {
                Assert.That(host.StartHost(), Is.True);
                Assert.That(guest.StartClient(), Is.True);
                float deadline = Time.realtimeSinceStartup + 12f;
                while (!guest.IsConnectedClient && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(guest.IsConnectedClient, Is.True);
                var hostOwner = host.LocalClient.PlayerObject;
                var guestOwner = guest.LocalClient.PlayerObject;
                Assert.That(hostOwner, Is.Not.Null);
                Assert.That(guestOwner, Is.Not.Null);
                hostOwner.GetComponent<PlayerBodyMover>().Autopilot = true;
                guestOwner.GetComponent<PlayerBodyMover>().Autopilot = true;
                hostOwner.GetComponent<NetPlayer>().Teleport(Vector3.left * 2f, Quaternion.identity);
                host.ConnectedClients[guest.LocalClientId].PlayerObject.GetComponent<NetPlayer>()
                    .Teleport(Vector3.right * 2f, Quaternion.identity);
                yield return Frames(20);
                // Both peers share the test PhysicsScene. Prevent their visual replicas from
                // colliding with the matching network owners.
                RemoveReplicaCollisions(guest.SpawnManager.SpawnedObjects[hostOwner.NetworkObjectId]);
                RemoveReplicaCollisions(host.SpawnManager.SpawnedObjects[guestOwner.NetworkObjectId]);
                yield return VerifyPeerCrouch(hostOwner, guest);
                yield return VerifyPeerCrouch(guestOwner, host);
            }
            finally
            {
                guest.Shutdown();
                host.Shutdown();
            }

            yield return new ExitPlayMode();
            WatcherCrawlRun.CloseScene();
        }

        private static void RemoveReplicaCollisions(NetworkObject replica)
        {
            foreach (var collider in replica.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        }

        private static NetworkManager Peer(string name, GameObject player)
        {
            var obj = new GameObject(name);
            var manager = obj.AddComponent<NetworkManager>();
            var transport = obj.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 19351, "127.0.0.1");
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport, PlayerPrefab = player, EnableSceneManagement = false
            };
            manager.AddNetworkPrefab(player);
            return manager;
        }

        private static IEnumerator VerifyPeerCrouch(NetworkObject owner, NetworkManager observer)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var target = owner.GetComponent<StealthTarget>();
            typeof(StealthTarget).GetField("readLocalInput", fields).SetValue(target, false);
            target.SetSneakIntent(true);
            float deadline = Time.realtimeSinceStartup + 10f;
            WatcherUhpaLocomotion replica = null;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (observer.SpawnManager.SpawnedObjects.TryGetValue(owner.NetworkObjectId, out var observed))
                {
                    replica = observed.GetComponent<WatcherUhpaLocomotion>();
                    if (replica && replica.CrouchWeight >= .999f) break;
                }
                yield return null;
            }
            Assert.That(replica, Is.Not.Null);
            var networkPosture = typeof(NetPlayer).GetProperty("Posture", fields);
            var source = replica.GetComponent<RemoteLocomotionSource>();
            string states = $"owner {owner.OwnerClientId}: local={target.IsLocal}, posture={target.Posture}, " +
                $"net={networkPosture.GetValue(owner.GetComponent<NetPlayer>())}, position={owner.transform.position}; " +
                $"observer={observer.LocalClientId}, net={networkPosture.GetValue(replica.GetComponent<NetPlayer>())}, " +
                $"grounded={source.IsGrounded}, owns pose={replica.UhpaOwnsPose}, position={replica.transform.position}";
            Assert.That(replica.CrouchWeight, Is.EqualTo(1f).Within(.001f), states);
            Assert.That(replica.CrawlWeight, Is.Zero);

        }

        private static float ArmExtension(WatcherCrawlRun run, BoneRole upper, BoneRole lower, BoneRole hand)
        {
            Vector3 shoulder = run.Uhpa.RigBone(upper).position;
            Vector3 elbow = run.Uhpa.RigBone(lower).position;
            Vector3 wrist = run.Uhpa.RigBone(hand).position;
            return Vector3.Distance(shoulder, wrist) / (Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, wrist));
        }

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private static HeldItem HeavyItem(Vector3 position)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = "Crouch test crate";
            box.transform.SetPositionAndRotation(position, Quaternion.identity);
            box.transform.localScale = new Vector3(.38f, .28f, .31f);
            var item = box.AddComponent<HeldItem>();
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(HeldItem).GetField("handCount", fields).SetValue(item, 2);
            typeof(HeldItem).GetField("grip", fields).SetValue(item, Grip(box.transform, "Right grip", .5f));
            typeof(HeldItem).GetField("secondaryGrip", fields).SetValue(item, Grip(box.transform, "Left grip", -.5f));
            return item;
        }

        private static Transform Grip(Transform box, string name, float side)
        {
            var grip = new GameObject(name).transform;
            grip.SetParent(box, false);
            grip.localPosition = new Vector3(side, 0f, 0f);
            return grip;
        }
    }
}
