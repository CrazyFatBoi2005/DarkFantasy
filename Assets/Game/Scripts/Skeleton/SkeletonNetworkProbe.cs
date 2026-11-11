using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DarkFantasy.Skeleton
{
    /// <summary>Opt-in two-process verification used only by the isolated lab.</summary>
    public sealed class SkeletonNetworkProbe : NetworkBehaviour
    {
        private bool host;
        private bool clientVerified;
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void VerifiedRpc(RpcParams rpc = default)
        {
            if (running && host && b && rpc.Receive.SenderClientId == b.OwnerClientId) clientVerified = true;
        }
        private float deadline;
        private SkeletonWorld world;
        private SkeletonBody a, b;
        private bool running;
        private void Update()
        {
            if (running && Time.realtimeSinceStartup > deadline) { Debug.LogError("SKELETON_WATCHDOG_TIMEOUT " + (world ? world.LastRejection : "no world")); Application.Quit(2); running = false; }
        }
        private IEnumerator Start()
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Contains("-skeletonLabTest"))
            {
                yield return VerifyLab();
                yield break;
            }
            if (args.Contains("-ashDeathHost") || args.Contains("-ashDeathClient"))
            {
                yield return VerifyAshDeath(args.Contains("-ashDeathHost"));
                yield break;
            }
            host = args.Contains("-skeletonHostTest");
            if (!host && !args.Contains("-skeletonClientTest")) yield break;
            running = true; deadline = Time.realtimeSinceStartup + 90f;
            var manager = NetworkManager.Singleton;
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7795, "0.0.0.0");
            if (host) manager.StartHost(); else manager.StartClient();
            world = FindFirstObjectByType<SkeletonWorld>();
            a = GameObject.Find("Skeleton A").GetComponent<SkeletonBody>();
            b = GameObject.Find("Skeleton B").GetComponent<SkeletonBody>();
            yield return Wait(() => world.IsSpawned && a.IsSpawned && b.IsSpawned && world.Parts.Count() == 9);
            if (host)
            {
                Require(world.Disassemble(a.BodyId), "disassembly before remote join");
                Debug.Log("SKELETON_LATE_SNAPSHOT_READY");
                yield return Wait(() => manager.ConnectedClientsIds.Count == 2);
            }
            if (host) yield return Host(); else yield return Client();
        }
        private IEnumerator VerifyAshDeath(bool isHost)
        {
            host = isHost;
            running = true;
            deadline = Time.realtimeSinceStartup + 45f;
            var manager = NetworkManager.Singleton;
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7796, "0.0.0.0");
            Require(host ? manager.StartHost() : manager.StartClient(), "start ash death network session");
            world = GetComponent<SkeletonWorld>();
            b = GameObject.Find("Skeleton B").GetComponent<SkeletonBody>();
            a = GameObject.Find("Skeleton A").GetComponent<SkeletonBody>();
            if (host) Debug.Log("ASH_NETWORK_HOST_READY");
            yield return Wait(() => world.IsSpawned && b.IsSpawned && world.Part(b.BodyId * 3) &&
                (host ? manager.ConnectedClientsIds.Count == 2 && b.OwnerClientId != manager.LocalClientId : b.IsOwner));
            var skull = world.Part(b.BodyId * 3);
            if (host)
            {
                yield return new WaitForSecondsRealtime(.75f);
                Vector3 velocity = b.transform.forward * 3f;
                Require(world.TryKill(b.BodyId, velocity), "server kills remote player");
                Require(!skull.PhysicsBody.isKinematic && (skull.PhysicsBody.linearVelocity - velocity).sqrMagnitude < .001f,
                    "server skull inherits launch velocity");
                Require(!world.TryKill(b.BodyId, velocity), "repeat death rejected");
                Require(!world.Disassemble(b.BodyId) && !world.Detach(b.BodyId, SkeletonSlot.LeftArm),
                    "ash body cannot produce detachable limbs");
                yield return Wait(() => skull.DeathLanded && clientVerified);
                Debug.Log("ASH_NETWORK_HOST_PASS");

                clientVerified = false;
                a.DropOrdinaryItem();
                var controller = a.GetComponent<CharacterController>();
                controller.enabled = false;
                Vector3 near = skull.transform.position - Vector3.right * 1.05f;
                near.y = a.transform.position.y;
                a.transform.SetPositionAndRotation(near, Quaternion.LookRotation(Vector3.forward));
                controller.enabled = true;
                Physics.SyncTransforms();
                world.Request(a.BodyId, skull.Id, skull.Revision, 0, 0);
                Require(world.Carried(a.BodyId) == skull, "host picks up dead skull: " + world.LastRejection);
                world.SetReviveHeld(a.BodyId, true);
                Require(skull.ReviveStart > 0d, "host begins revival");
                yield return Wait(() => !b.AshDead && clientVerified);
                Require(a.Health == 50f && b.Health == 50f && skull.Target == b.BodyId, "authoritative revival state");
                Debug.Log("REVIVE_NETWORK_HOST_PASS");
            }
            else
            {
                Require(!world.TryKill(b.BodyId, Vector3.zero), "client cannot author death");
                yield return Wait(() => b.AshDead);
                Require(skull.DeathFlightPending && skull.PhysicsBody.isKinematic, "remote skull starts airborne and follows server");
                Require(b.DeathCameraBlend == 0f, "owner camera stays close before contact");
                Require(!b.Model.GetComponentsInChildren<Renderer>().Any(r => r.enabled), "body hidden on owner");
                Require(GameObject.Find("Ash Destruction Effect"), "owner rendered local ash");
                while (!skull.DeathLanded && running)
                {
                    Require(b.DeathCameraBlend == 0f, "owner camera pulled back before replicated landing");
                    yield return null;
                }
                yield return Wait(() => b.DeathCameraBlend >= .99f);
                Require(Vector3.Distance(b.PlayerView.transform.position, skull.transform.position) > .75f,
                    "owner camera pulls back after replicated contact");
                VerifiedRpc();
                Debug.Log("ASH_NETWORK_CLIENT_PASS");
                yield return Wait(() => skull.ReviveStart > 0d);
                Require(GameObject.Find("Body rising from ground"), "client rendered the rising body");
                yield return Wait(() => !b.AshDead && a.Health == 50f && b.Health == 50f);
                Require(b.HasHead && skull.Target == b.BodyId && b.GetComponent<CharacterController>().enabled,
                    "client regained its body and controller");
                VerifiedRpc();
                Debug.Log("REVIVE_NETWORK_CLIENT_PASS");
                yield return new WaitForSecondsRealtime(.3f);
            }
            running = false;
            Application.Quit(0);
        }

        private IEnumerator VerifyLab()
        {
            running = true; deadline = Time.realtimeSinceStartup + 45f;
            NetworkManager.Singleton.StartHost();
            world = GetComponent<SkeletonWorld>();
            a = GameObject.Find("Skeleton A").GetComponent<SkeletonBody>();
            b = GameObject.Find("Skeleton B").GetComponent<SkeletonBody>();
            var target = GameObject.Find("Assembly target").GetComponent<SkeletonBody>();
            yield return Wait(() => world.Parts.Count() == 9 && !target.HasHead && target.ArmCount == 0);
            Require(a.HasHead && a.ArmCount == 2 && b.HasHead && b.ArmCount == 2, "players start whole");
            Require(Vector3.Dot(a.transform.forward, target.transform.position - a.transform.position) > 2f, "assembly target ahead");
            yield return new WaitForSecondsRealtime(1);
            Capture("lab-start");
            var keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.R));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return Wait(() => !a.HasHead && a.ArmCount == 0);
            Require(b.HasHead && b.ArmCount == 2, "R only disassembles local player");
            yield return new WaitForSecondsRealtime(1);
            Capture("lab-r");
            InputSystem.RemoveDevice(keyboard);
            Debug.Log("SKELETON_LAB_PASS: intact player, detached target ahead, R disassembles only local player.");
            Application.Quit(0);
        }
        private IEnumerator Host()
        {
            Require(!world.Disassemble(a.BodyId), "repeat disassembly no-op");
            b.DropOrdinaryItem();
            yield return new WaitForSecondsRealtime(1);
            Capture("disassembled");
            var skull = world.Part(a.BodyId * 3);
            yield return Wait(() => a.CanInstall(SkeletonSlot.Skull));
            world.Request(a.BodyId, skull.Id, skull.Revision, a.BodyId, 3);
            Require(skull.Location == PartLocation.Installed, "self assembly without arms: " + world.LastRejection);
            yield return Wait(() => world.Installed(a.BodyId, SkeletonSlot.LeftArm) && world.Installed(a.BodyId, SkeletonSlot.RightArm));
            world.Detach(a.BodyId, SkeletonSlot.Skull);
            yield return Wait(() => skull.Location == PartLocation.Carried);
            world.Request(a.BodyId, skull.Id, skull.Revision, a.BodyId, 3);
            Require(skull.Location == PartLocation.Carried, "carried skull self assembly rejected");
            yield return Wait(() => skull.Location == PartLocation.World);
            world.Request(a.BodyId, skull.Id, skull.Revision, a.BodyId, 3);
            Require(skull.Location == PartLocation.Installed, "released skull self assembly");
            Require(world.Parts.Count() == 9 && a.ArmCount == 2 && a.HasHead, "nine unique parts after reassembly");
            Capture("assembled");
            yield return Wait(() => clientVerified);
            world.Detach(a.BodyId, SkeletonSlot.LeftArm);
            world.Detach(b.BodyId, SkeletonSlot.LeftArm);
            yield return Wait(() => world.Installed(a.BodyId, SkeletonSlot.LeftArm)
                && world.Installed(a.BodyId, SkeletonSlot.LeftArm).Id == b.BodyId * 3 + 1);
            var lost = world.Part(a.BodyId * 3 + 1);
            lost.transform.position = new Vector3(0, -100, 0); lost.PhysicsBody.position = lost.transform.position;
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Require(lost.transform.position.y > 1, "out of bounds returns from sky");
            Debug.Log("SKELETON_HOST_PASS: disassembly, repeat rejection, handless self assembly, remote arms, carried skull rejection, reassembly.");
            yield return new WaitForSecondsRealtime(3);
            Application.Quit(0);
        }
        private IEnumerator Client()
        {
            b.DropOrdinaryItem();
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Wait(() => world.Part(a.BodyId * 3 + 1) && world.Part(a.BodyId * 3 + 1).Location == PartLocation.World);
            for (int slot = 1; slot <= 2; slot++)
            {
                var part = world.Part(a.BodyId * 3 + (ulong)slot);
                yield return Approach(part);
                uint revision = part.Revision;
                world.Request(b.BodyId, part.Id, revision, 0, 0);
                world.Request(b.BodyId, part.Id, revision, 0, 0);
                yield return Wait(() => part.Location == PartLocation.Carried);
                Require(part.Target == b.BodyId, "carrier replication");
                world.Request(b.BodyId, part.Id, part.Revision, a.BodyId, 2);
                yield return Wait(() => part.Location == PartLocation.Installed && part.Target == a.BodyId);
            }
            var skull = world.Part(a.BodyId * 3);
            yield return Wait(() => skull.Location == PartLocation.World);
            yield return Approach(skull);
            world.Request(b.BodyId, skull.Id, skull.Revision, 0, 0);
            yield return Wait(() => skull.Location == PartLocation.Carried);
            yield return new WaitForSecondsRealtime(1);
            world.Request(b.BodyId, skull.Id, skull.Revision, 0, 1);
            yield return Wait(() => skull.Location == PartLocation.Installed);
            Require(a.ArmCount == 2 && world.Parts.Count() == 9, "client complete snapshot");
            VerifiedRpc();
            Debug.Log("SKELETON_CLIENT_PASS: take duplicate RPC, install both arms, carry/drop skull, final authoritative snapshot.");
            yield return Wait(() => world.Part(b.BodyId * 3 + 1).Location == PartLocation.World);
            var foreign = world.Part(b.BodyId * 3 + 1);
            yield return Approach(foreign);
            world.Request(b.BodyId, foreign.Id, foreign.Revision, 0, 0);
            yield return Wait(() => foreign.Location == PartLocation.Carried);
            world.Request(b.BodyId, foreign.Id, foreign.Revision, a.BodyId, 2);
            yield return Wait(() => foreign.Location == PartLocation.Installed && foreign.Target == a.BodyId);
            Debug.Log("SKELETON_FOREIGN_ARM_PASS: foreign skin binding and identity.");
            yield return new WaitForSecondsRealtime(1);
            Application.Quit(0);
        }
        private IEnumerator Approach(SkeletonPartView part)
        {
            var source = world.Body(part.Id / 3);
            Vector3 away = Vector3.ProjectOnPlane(part.transform.position - source.transform.position, Vector3.up);
            if (away.sqrMagnitude < .01f) away = Vector3.back;
            Vector3 position = part.transform.position + away.normalized * .8f; position.y = source.transform.position.y;
            var capsule = b.GetComponent<CharacterController>(); bool enabled = capsule && capsule.enabled;
            if (enabled) capsule.enabled = false;
            b.transform.position = position;
            if (enabled) capsule.enabled = true;
            // The helper approaches from the visible side; the server must still reject grabbing through a body.
            yield return new WaitForSecondsRealtime(.6f);
        }
        private IEnumerator Wait(Func<bool> condition)
        {
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Debug.LogError("SKELETON_TEST_TIMEOUT " + (host ? "host" : "client") + " "
                        + string.Join(";", world.Parts.Select(p => p.Id + ":" + p.Location + ":" + p.Target)));
                    Application.Quit(2); yield break;
                }
                yield return null;
            }
        }
        private void Capture(string label)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            var go = new GameObject("Probe camera"); var camera = go.AddComponent<Camera>(); camera.enabled = false;
            camera.transform.position = new Vector3(4, 3, -5); camera.transform.LookAt(new Vector3(0, 1, 1));
            camera.nearClipPlane = .05f; camera.farClipPlane = 50; camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.12f, .14f, .18f); camera.cullingMask = ~0;
            var target = new RenderTexture(1000, 750, 24); var pixels = new Texture2D(1000, 750, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                target.Create(); camera.targetTexture = target;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera,
                    new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, 1000, 750), 0, 0); pixels.Apply();
                System.IO.File.WriteAllBytes("/tmp/skeleton-" + label + ".png", pixels.EncodeToPNG());
            }
            finally { RenderTexture.active = previous; target.Release(); Destroy(target); Destroy(pixels); Destroy(go); }
        }
        private void Require(bool value, string label)
        {
            if (value) return;
            Debug.LogError("SKELETON_TEST_FAILED: " + label); Application.Quit(3); throw new InvalidOperationException(label);
        }
    }
}
