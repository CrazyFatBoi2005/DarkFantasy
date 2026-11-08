using System;
using System.Collections;
using System.Linq;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using DarkFantasy.Noise;

namespace DarkFantasy
{
    /// <summary>Opt-in real host/client acceptance probe for the isolated artifact laboratory.</summary>
    public sealed class ArtifactNetworkProbe : NetworkBehaviour
    {
        private readonly NetworkVariable<int> phase = new NetworkVariable<int>();
        private NetworkManager manager;
        private SkeletonWorld world;
        private SkeletonBody a, b;
        private NetworkArtifact artifact;
        private NetworkArtifactCarry carry;
        private bool host, running, clientVerified;
        private float deadline;
        private int partCount;
        private string step = "startup";
        private string scenario = "self";
        private NetworkArtifact blockedArtifact;
        private readonly NetworkVariable<int> effectCount = new NetworkVariable<int>();
        private readonly NetworkVariable<float> effectIntensity = new NetworkVariable<float>();
        private readonly NetworkVariable<Vector3> effectPoint = new NetworkVariable<Vector3>();
        private readonly NetworkVariable<Vector3> expectedSelfPoint = new NetworkVariable<Vector3>();
        private const string SampleName = "Artifact sample 3 - Split self";

        private IEnumerator Start()
        {
            var arguments = Environment.GetCommandLineArgs();
            host = arguments.Contains("-artifactHostTest");
            if (!host && !arguments.Contains("-artifactClientTest")) yield break;
            Application.runInBackground = true;
            int scenarioIndex = Array.IndexOf(arguments, "-artifactScenario");
            if (scenarioIndex >= 0 && scenarioIndex + 1 < arguments.Length) scenario = arguments[scenarioIndex + 1];
            Require(scenario == "self" || scenario == "ally" || scenario == "enemy" || scenario == "infinite" || scenario == "ally-disassemble" || scenario == "enemy-disassemble", "Unknown scenario");
            running = true; deadline = Time.realtimeSinceStartup + 120;
            // Other laboratory Start callbacks install connection ownership before networking starts.
            yield return null;
            manager = NetworkManager.Singleton;
            world = GetComponent<SkeletonWorld>();
            a = GameObject.Find("Skeleton A")?.GetComponent<SkeletonBody>();
            b = GameObject.Find("Skeleton B")?.GetComponent<SkeletonBody>();
            artifact = GameObject.Find(SampleName)?.GetComponent<NetworkArtifact>();
            Require(manager && world && a && b && artifact, "Laboratory components are missing");
            carry = artifact.GetComponent<NetworkArtifactCarry>();
            Require(carry && artifact.Definition.AllowSelfUse && artifact.Definition.SeparateCharges && artifact.Definition.SeparateCooldown, "Split-self fixture is not configured");
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7797, "0.0.0.0");
            if (scenario.EndsWith("-disassemble")) ConfigurePrimaryDisassembly();
            else if (scenario != "self") ConfigureMatrix();
            if (host) PositionFixture();
            Require(host ? manager.StartHost() : manager.StartClient(), "Transport failed to start");
            yield return Wait(() => IsSpawned && world.IsSpawned && a.IsSpawned && b.IsSpawned && artifact.IsSpawned && world.Parts.Count() == 9, "scene spawn and nine parts");
            partCount = world.Parts.Count();
            if (scenario == "self") { if (host) yield return Host(); else yield return Client(); }
            else if (scenario.EndsWith("-disassemble")) { if (host) yield return PrimaryHost(); else yield return PrimaryClient(); }
            else { if (host) yield return MatrixHost(); else yield return MatrixClient(); }
        }
        private void ConfigurePrimaryDisassembly()
        {
            bool enemy = scenario == "enemy-disassemble";
            JsonUtility.FromJsonOverwrite("{\"team\":" + (enemy ? "2" : "1") + "}", a.GetComponent<ArtifactTarget>());
            JsonUtility.FromJsonOverwrite("{\"team\":1}", b.GetComponent<ArtifactTarget>());
            var relation = enemy ? ArtifactRelationship.Enemy : ArtifactRelationship.Ally;
            JsonUtility.FromJsonOverwrite("{\"targeting\":{\"relationships\":" + (int)relation + "}}", artifact.GetComponent<ArtifactDeliverySettings>());
        }
        private IEnumerator PrimaryHost()
        {
            b.DropOrdinaryItem(); PositionFixture(); phase.Value = 1;
            Debug.Log("ARTIFACT_HOST_READY: " + scenario + "; port 7797");
            yield return Wait(() => manager.ConnectedClientsIds.Count >= 2 && b.OwnerClientId != manager.LocalClientId, "remote player ownership");
            yield return Wait(() => !a.HasHead && a.ArmCount == 0 && artifact.State.Charges(ArtifactUseMode.Primary) == 4, "primary disassembles other player");
            Require(b.HasHead && b.ArmCount == 2, "Primary damaged its user");
            Require(artifact.State.Charges(ArtifactUseMode.Self) == 5 && artifact.State.ReadyAt(ArtifactUseMode.Self) == 0, "Primary changed self resources");
            Require(artifact.State.ReadyAt(ArtifactUseMode.Primary) > 0, "Primary cooldown missing");
            Require(carry.Snapshot.Carrier == b.NetworkObjectId, "Primary unexpectedly released held item");
            AssertUniqueParts(a); phase.Value = 2;
            yield return Wait(() => clientVerified, "client primary verification");
            Debug.Log("ARTIFACT_HOST_PASS: " + scenario + "; primary disassembly, single cost, independent cooldown, actor intact");
            yield return new WaitForSecondsRealtime(1); running = false; Application.Quit(0);
        }
        private IEnumerator PrimaryClient()
        {
            yield return Wait(() => phase.Value >= 1 && b.IsOwner && b.Local, "primary ownership");
            yield return Claim(artifact);
            artifact.BeginUse(ArtifactUseMode.Primary, TargetAim());
            yield return Wait(() => !a.HasHead && a.ArmCount == 0 && artifact.State.Charges(ArtifactUseMode.Primary) == 4 && phase.Value >= 2, "replicated other-player disassembly");
            artifact.EndUse();
            Require(b.HasHead && b.ArmCount == 2, "Client actor changed");
            Require(artifact.State.Charges(ArtifactUseMode.Self) == 5 && artifact.State.ReadyAt(ArtifactUseMode.Self) == 0, "Client primary changed self resources");
            Require(carry.Snapshot.Carrier == b.NetworkObjectId && b.GetComponent<ItemHands>().Held == carry.Item, "Client lost held item");
            AssertUniqueParts(a); VerifiedRpc();
            Debug.Log("ARTIFACT_CLIENT_PASS: " + scenario + "; other body disassembled and correct replicated resources");
            yield return new WaitForSecondsRealtime(2); running = false; Application.Quit(0);
        }
        private void ConfigureMatrix()
        {
            bool split = scenario == "enemy", unlimited = scenario == "infinite";
            JsonUtility.FromJsonOverwrite("{\"team\":" + (split ? "2" : "1") + "}", a.GetComponent<ArtifactTarget>());
            JsonUtility.FromJsonOverwrite("{\"team\":1}", b.GetComponent<ArtifactTarget>());
            var relation = split ? ArtifactRelationship.Enemy : ArtifactRelationship.Ally;
            ConfigureNoiseArtifact(artifact, relation | ArtifactRelationship.Self, split, unlimited);
            blockedArtifact = GameObject.Find("Artifact sample 2 - Rechargeable").GetComponent<NetworkArtifact>();
            ConfigureNoiseArtifact(blockedArtifact, split ? ArtifactRelationship.Ally : ArtifactRelationship.Enemy, false, false);
            var channel = gameObject.AddComponent<NoiseChannel>();
            channel.Submitted += value =>
            {
                if (!host || !value.Source.StartsWith("artifact:")) return;
                effectCount.Value++;
                effectIntensity.Value = value.Intensity;
                effectPoint.Value = value.Position;
                bool selfEffect = effectCount.Value == 2 || scenario == "enemy" && effectCount.Value == 4;
                if (selfEffect)
                {
                    expectedSelfPoint.Value = b.GetComponent<ArtifactTarget>().Position;
                    Require(Vector3.Distance(value.Position, expectedSelfPoint.Value) < 1e-4f, "Authoritative self effect used another point");
                }
                Debug.Log("ARTIFACT_EFFECT: " + scenario + " #" + effectCount.Value + " intensity=" + value.Intensity + " point=" + value.Position);
            };
            if (host)
            {
                var position = b.transform.position + b.transform.forward * .7f + Vector3.up * .75f + Vector3.right * .3f;
                blockedArtifact.transform.position = position;
                blockedArtifact.GetComponent<Rigidbody>().position = position;
            }
        }
        [Serializable] private sealed class EffectReferences { public ScriptableObject[] effects; }
        private static void ConfigureNoiseArtifact(NetworkArtifact item, ArtifactRelationship relations, bool split, bool unlimited)
        {
            var definition = Instantiate(item.Definition);
            definition.name = item.Definition.name + " acceptance";
            var primaryEffect = ScriptableObject.CreateInstance<ArtifactNoiseEffect>();
            primaryEffect.name = "Acceptance primary noise";
            JsonUtility.FromJsonOverwrite("{\"intensity\":0.25}", primaryEffect);
            var selfEffect = ScriptableObject.CreateInstance<ArtifactNoiseEffect>();
            selfEffect.name = "Acceptance self noise";
            JsonUtility.FromJsonOverwrite("{\"intensity\":0.75}", selfEffect);
            var primary = new ArtifactUseProfile(unlimited, 5, 1, 1.5);
            var self = new ArtifactUseProfile(unlimited, 5, 2, 2.5);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new EffectReferences { effects = new ScriptableObject[] { primaryEffect } }), primary);
            JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new EffectReferences { effects = new ScriptableObject[] { selfEffect } }), self);
            definition.Configure("acceptance." + item.name, primary, self, split, split);
            if (!split) JsonUtility.FromJsonOverwrite("{\"overrideSelfProfile\":false,\"overrideSelfCost\":false,\"overrideSelfEffects\":false}", definition);
            item.Configure(definition);
            JsonUtility.FromJsonOverwrite("{\"targeting\":{\"mode\":1,\"relationships\":" + (int)relations + ",\"range\":8,\"requiresTarget\":true,\"capability\":\"\"},\"overrideSelfTargeting\":false,\"delivery\":0,\"delaySeconds\":0,\"repetitions\":1}", item.GetComponent<ArtifactDeliverySettings>());
        }
        private IEnumerator MatrixHost()
        {
            b.DropOrdinaryItem();
            PositionFixture();
            phase.Value = 1;
            Debug.Log("ARTIFACT_HOST_READY: " + scenario + " matrix; port 7797");
            yield return Wait(() => manager.ConnectedClientsIds.Count >= 2 && b.OwnerClientId != manager.LocalClientId, "remote player ownership");
            phase.Value = 2;
            yield return Wait(() => clientVerified, "client matrix verification");
            int expectedEffects = scenario == "enemy" ? 4 : scenario == "infinite" ? 3 : 5;
            Require(effectCount.Value == expectedEffects, "Authoritative effect count mismatch: " + effectCount.Value);
            Require(a.HasHead && a.ArmCount == 2 && b.HasHead && b.ArmCount == 2, "Noise-only matrix damaged a skeleton");
            Require(blockedArtifact.State.Charges(ArtifactUseMode.Primary) == 5 && blockedArtifact.State.ReadyAt(ArtifactUseMode.Primary) == 0, "Rejected relationship spent resources");
            if (scenario == "enemy")
                Require(artifact.State.Charges(ArtifactUseMode.Primary) == 3 && artifact.State.Charges(ArtifactUseMode.Self) == 1, "Server split final pools differ");
            else Require(artifact.State.Charges(ArtifactUseMode.Primary) == (scenario == "infinite" ? 5 : 0), "Server shared final pool differs");
            Debug.Log("ARTIFACT_HOST_PASS: " + scenario + " real effects=" + effectCount.Value + "; target filtering, costs, cooldown rejection/expiry, replicated final resources");
            yield return new WaitForSecondsRealtime(1);
            running = false; Application.Quit(0);
        }
        private IEnumerator Claim(NetworkArtifact item)
        {
            var hands = b.GetComponent<ItemHands>();
            var itemCarry = item.GetComponent<NetworkArtifactCarry>();
            if (hands.Held && hands.Held != itemCarry.Item)
            {
                hands.Held.GetComponent<NetworkArtifactCarry>().RequestRelease(hands, Vector3.zero);
                yield return Wait(() => !hands.Held, "release previous artifact");
                yield return new WaitForSecondsRealtime(.1f);
            }
            while (hands.Held != itemCarry.Item)
            {
                Require(Time.realtimeSinceStartup <= deadline, "Claim timeout");
                itemCarry.RequestTake(hands);
                yield return new WaitForSecondsRealtime(.2f);
            }
            yield return Wait(() => item.Snapshot.DefinitionHash.Length > 0 && item.State != null, "artifact state replication");
        }
        private Ray TargetAim()
        {
            Vector3 origin = b.Socket(SkeletonSlot.Skull).position;
            Vector3 point = a.transform.position + Vector3.up * .8f;
            return new Ray(origin, (point - origin).normalized);
        }
        private IEnumerator Accepted(ArtifactUseMode use, int count, int primary, int self)
        {
            // Separate presses must respect the server's 25 ms ingress rate limit, even on localhost.
            yield return new WaitForSecondsRealtime(.05f);
            artifact.BeginUse(use, TargetAim());
            yield return Wait(() => effectCount.Value == count && artifact.State.Charges(ArtifactUseMode.Primary) == primary && artifact.State.Charges(ArtifactUseMode.Self) == self, "accepted " + use + " #" + count);
            artifact.EndUse();
            float expected = use == ArtifactUseMode.Self && scenario == "enemy" ? .75f : .25f;
            Require(Mathf.Abs(effectIntensity.Value - expected) < .0001f, "Wrong inherited/overridden effect");
            if (use == ArtifactUseMode.Self)
            {
                Require(Vector3.Distance(effectPoint.Value, expectedSelfPoint.Value) < 1e-4f, "Replicated self point differs from authoritative target");
                Require(Vector3.Distance(effectPoint.Value, b.transform.position) < Vector3.Distance(effectPoint.Value, a.transform.position), "Self effect used another body");
            }
            else Require(Vector3.Distance(effectPoint.Value, a.transform.position) < 2f, "Primary effect used another target");
            Debug.Log("ARTIFACT_CLIENT_CASE_PASS: " + scenario + " " + use + " count=" + count + " pools=" + primary + "/" + self);
        }
        private IEnumerator Rejected(NetworkArtifact item, ArtifactUseMode use, Ray ray, string label)
        {
            int count = effectCount.Value;
            var before = item.Snapshot;
            bool rejected = false;
            Action<string> observe = reason => { rejected = true; Debug.Log("ARTIFACT_EXPECTED_REJECTION: " + label + " " + reason); };
            item.UseRejected += observe;
            yield return new WaitForSecondsRealtime(.05f);
            item.BeginUse(use, ray);
            yield return Wait(() => rejected, label + " rejection receipt");
            item.EndUse();
            item.UseRejected -= observe;
            yield return new WaitForSecondsRealtime(.1f);
            var after = item.Snapshot;
            Require(effectCount.Value == count && before.PrimaryCharges == after.PrimaryCharges && before.SelfCharges == after.SelfCharges
                && before.PrimaryReadyAt == after.PrimaryReadyAt && before.SelfReadyAt == after.SelfReadyAt, label + " changed effect/resources");
        }
        private IEnumerator Ready(ArtifactUseMode use)
        {
            yield return Wait(() => manager.ServerTime.Time > artifact.State.ReadyAt(use) + .1, "cooldown expires " + use);
        }
        private IEnumerator MatrixClient()
        {
            yield return Wait(() => phase.Value >= 2 && b.IsOwner && b.Local, "matrix ownership");
            yield return Claim(blockedArtifact);
            Require(ArtifactTarget.Relation(b.GetComponent<ArtifactTarget>(), a.GetComponent<ArtifactTarget>()) == (scenario == "enemy" ? ArtifactRelationship.Enemy : ArtifactRelationship.Ally), "Fixture relationship differs");
            yield return Rejected(blockedArtifact, ArtifactUseMode.Primary, TargetAim(), "disallowed relationship");
            yield return Claim(artifact);
            yield return Rejected(artifact, ArtifactUseMode.Primary, new Ray(b.Socket(SkeletonSlot.Skull).position, Vector3.up), "empty aim");
            bool split = scenario == "enemy", infinite = scenario == "infinite";
            yield return Accepted(ArtifactUseMode.Primary, 1, infinite ? 5 : 4, split ? 5 : infinite ? 5 : 4);
            if (split)
            {
                Require(artifact.State.ReadyAt(ArtifactUseMode.Self) == 0, "Primary started self cooldown");
                yield return Accepted(ArtifactUseMode.Self, 2, 4, 3);
                yield return Rejected(artifact, ArtifactUseMode.Self, TargetAim(), "self cooldown");
                yield return Rejected(artifact, ArtifactUseMode.Primary, TargetAim(), "primary cooldown");
                yield return Ready(ArtifactUseMode.Primary);
                yield return Accepted(ArtifactUseMode.Primary, 3, 3, 3);
                yield return Ready(ArtifactUseMode.Self);
                yield return Accepted(ArtifactUseMode.Self, 4, 3, 1);
                yield return Ready(ArtifactUseMode.Self);
                yield return Rejected(artifact, ArtifactUseMode.Self, TargetAim(), "insufficient self charges");
            }
            else
            {
                Require(artifact.State.ReadyAt(ArtifactUseMode.Primary) == artifact.State.ReadyAt(ArtifactUseMode.Self), "Shared cooldown differs");
                yield return Rejected(artifact, ArtifactUseMode.Self, TargetAim(), "shared self cooldown");
                yield return Ready(ArtifactUseMode.Self);
                yield return Accepted(ArtifactUseMode.Self, 2, infinite ? 5 : 3, infinite ? 5 : 3);
                int maximum = infinite ? 3 : 5;
                for (int count = 3; count <= maximum; count++)
                {
                    yield return Ready(ArtifactUseMode.Primary);
                    yield return Accepted(ArtifactUseMode.Primary, count, infinite ? 5 : 5 - count, infinite ? 5 : 5 - count);
                }
                if (!infinite)
                {
                    yield return Ready(ArtifactUseMode.Primary);
                    yield return Rejected(artifact, ArtifactUseMode.Primary, TargetAim(), "exhausted charges");
                }
            }
            VerifiedRpc();
            Debug.Log("ARTIFACT_CLIENT_PASS: " + scenario + " complete matrix, authoritative effects and synchronized state");
            yield return new WaitForSecondsRealtime(2);
            running = false; Application.Quit(0);
        }
        private void PositionFixture()
        {
            // Test setup changes only the loose item's starting position, never charges or assembly state.
            var position = b.transform.position + b.transform.forward * .75f + Vector3.up * .75f;
            artifact.transform.position = position;
            var body = artifact.GetComponent<Rigidbody>();
            if (body) { body.position = position; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
        }
        private IEnumerator Host()
        {
            b.DropOrdinaryItem();
            PositionFixture();
            Require(a.HasHead && a.ArmCount == 2 && b.HasHead && b.ArmCount == 2, "Players must start intact");
            Require(artifact.State.Charges(ArtifactUseMode.Primary) == 5 && artifact.State.Charges(ArtifactUseMode.Self) == 5, "Initial charges must be 5/5");
            phase.Value = 1;
            Debug.Log("ARTIFACT_HOST_READY: authoritative initial snapshot 5/5; port 7797");
            yield return Wait(() => manager.ConnectedClientsIds.Count >= 2 && b.OwnerClientId != manager.LocalClientId, "remote player ownership");
            yield return Wait(() => !b.HasHead && b.ArmCount == 0, "server observes client self-disassembly");
            yield return Wait(() => carry.Snapshot.Carrier == ArtifactCarryRegistry.Nobody && !b.GetComponent<ItemHands>().Held, "server carrier and hands released");
            Require(artifact.State.Charges(ArtifactUseMode.Primary) == 5, "Primary pool changed during self use");
            Require(artifact.State.Charges(ArtifactUseMode.Self) == 3, "Self use was not charged exactly once");
            Require(artifact.State.ReadyAt(ArtifactUseMode.Primary) == 0, "Primary cooldown changed during self use");
            Require(artifact.State.ReadyAt(ArtifactUseMode.Self) > 0, "Self cooldown did not start");
            Require(a.HasHead && a.ArmCount == 2, "Other player was incorrectly disassembled");
            AssertUniqueParts();
            phase.Value = 2;
            yield return Wait(() => clientVerified, "client confirms replicated resources and parts");
            Debug.Log("ARTIFACT_HOST_PASS: client-owned claim, self-disassembly, split pools 5/3, carrier release, unique parts and replicated client receipt");
            yield return new WaitForSecondsRealtime(2);
            running = false; Application.Quit(0);
        }
        private IEnumerator Client()
        {
            yield return Wait(() => phase.Value >= 1 && b.IsOwner && b.Local, "host readiness and local control");
            yield return Wait(() => artifact.Snapshot.DefinitionHash.Length > 0 && artifact.State != null, "initial authoritative artifact snapshot");
            Require(artifact.State.Charges(ArtifactUseMode.Primary) == 5 && artifact.State.Charges(ArtifactUseMode.Self) == 5, "Client initial snapshot differs from host");
            var hands = b.GetComponent<ItemHands>();
            Require(hands && hands.isActiveAndEnabled, "Client hands are not enabled");
            if (hands.Held && hands.Held != carry.Item) hands.DropForAssembly();
            yield return new WaitForSecondsRealtime(.25f);
            step = "client claims split artifact";
            while (hands.Held != carry.Item)
            {
                Require(Time.realtimeSinceStartup <= deadline, "Claim timeout");
                carry.RequestTake(hands);
                yield return new WaitForSecondsRealtime(.3f);
            }
            Require(carry.Snapshot.Carrier == b.NetworkObjectId, "Claim carrier snapshot is not client body");
            var camera = hands.OwnerViewCamera;
            Require(camera, "Client action camera missing");
            var ray = new Ray(camera.transform.position, camera.transform.forward);
            artifact.BeginUse(ArtifactUseMode.Self, ray);
            yield return Wait(() => !b.HasHead && b.ArmCount == 0 && artifact.State.Charges(ArtifactUseMode.Self) == 3, "client receives self result and cost");
            artifact.EndUse();
            yield return Wait(() => phase.Value >= 2 && carry.Snapshot.Carrier == ArtifactCarryRegistry.Nobody && !hands.Held, "client receives released ownership");
            Require(artifact.State.Charges(ArtifactUseMode.Primary) == 5, "Client primary pool changed");
            Require(artifact.State.ReadyAt(ArtifactUseMode.Primary) == 0 && artifact.State.ReadyAt(ArtifactUseMode.Self) > 0, "Client cooldown pools diverged");
            Require(a.HasHead && a.ArmCount == 2, "Client sees wrong actor affected");
            AssertUniqueParts();
            VerifiedRpc();
            Debug.Log("ARTIFACT_CLIENT_PASS: actual remote claim and application; synchronized split resource/cooldown state, released item and disassembled own body");
            yield return new WaitForSecondsRealtime(1);
            running = false; Application.Quit(0);
        }
        [Rpc(SendTo.Server, RequireOwnership = false)]
        private void VerifiedRpc(RpcParams rpc = default)
        {
            if (running && host && b && phase.Value == 2 && rpc.Receive.SenderClientId == b.OwnerClientId) clientVerified = true;
        }
        private void AssertUniqueParts(SkeletonBody detached = null)
        {
            if (!detached) detached = b;
            Require(world.Parts.Count() == partCount && world.Parts.Select(p => p.Id).Distinct().Count() == partCount, "Duplicate or lost skeleton part");
            foreach (var slot in new[] { SkeletonSlot.Skull, SkeletonSlot.LeftArm, SkeletonSlot.RightArm })
                Require(!world.Installed(detached.BodyId, slot), "Detached slot still occupied");
        }
        private IEnumerator Wait(Func<bool> condition, string label)
        {
            step = label;
            while (!condition())
            {
                Require(Time.realtimeSinceStartup <= deadline, "Timeout: " + label);
                yield return null;
            }
        }
        private void Update()
        {
            if (running && Time.realtimeSinceStartup > deadline) Fail("Watchdog at " + step);
        }
        private void Require(bool condition, string label) { if (!condition) Fail(label); }
        private void Fail(string label)
        {
            running = false;
            if (b && artifact && carry) Debug.LogError("ARTIFACT_DIAGNOSTIC: b=" + b.transform.position + " item=" + artifact.transform.position + " interact=" + b.CanInteract + " held=" + b.GetComponent<ItemHands>().Held + " carrier=" + carry.Snapshot.Carrier + " owner=" + b.OwnerClientId + " take=" + carry.LastTakeRejection);
            Debug.LogError("ARTIFACT_" + (host ? "HOST" : "CLIENT") + "_FAIL: " + label + "; step=" + step + "; status=" + (artifact ? artifact.Status : "no artifact"));
            Application.Quit(3);
            throw new InvalidOperationException(label);
        }
    }
}
