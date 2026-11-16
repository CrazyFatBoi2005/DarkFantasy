using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    public sealed partial class SkeletonWorld
    {
        private readonly Dictionary<ulong, uint> appliedCheckpointRevision = new();
        private uint checkpointSequence;

        public sealed class Checkpoint
        {
            internal readonly Dictionary<ulong, float> Health = new();
            internal readonly List<SkeletonPartSnapshot> Parts = new();
        }

        public Checkpoint CaptureCheckpoint()
        {
            if (!Authority) return null;
            var snapshot = new Checkpoint();
            foreach (var body in bodies.Values)
                if (body) snapshot.Health.Add(body.BodyId, body.Health);
            foreach (var part in state.Parts)
            {
                var view = Part(part.Id);
                if (!view) continue;
                snapshot.Parts.Add(new SkeletonPartSnapshot
                {
                    Id = part.Id, Location = part.Location, Target = part.Target,
                    Position = view.transform.position, Rotation = view.transform.rotation
                });
            }
            return snapshot;
        }

        public void CaptureJoiningBody(Checkpoint checkpoint, SkeletonBody body)
        {
            if (!Authority || checkpoint == null || !body || !checkpoint.Health.TryAdd(body.BodyId, body.Health)) return;
            for (int slot = 0; slot < 3; slot++)
            {
                var part = Part(body.BodyId * 3 + (ulong)slot);
                if (!part) continue;
                checkpoint.Parts.Add(new SkeletonPartSnapshot
                {
                    Id = part.Id, Location = part.Location, Target = part.Target,
                    Position = part.transform.position, Rotation = part.transform.rotation
                });
            }
        }

        public void RestoreCheckpoint(Checkpoint checkpoint)
        {
            if (!Authority || checkpoint == null) return;
            revives.Clear();
            foreach (var pair in checkpoint.Health)
            {
                var body = Body(pair.Key);
                if (!body) continue;
                body.Health = pair.Value;
                body.RestoreCheckpointPose(body.transform.position, body.transform.rotation);
                Part(pair.Key * 3)?.ResetDeathFlight();
            }
            foreach (var part in checkpoint.Parts) state.RestoreCheckpointPart(part.Id, part.Location, part.Target);
            Publish(replicate: false);
            foreach (var part in checkpoint.Parts)
            {
                if (part.Location != PartLocation.World || !views.TryGetValue(part.Id, out var view) || !view) continue;
                view.transform.SetPositionAndRotation(part.Position, part.Rotation);
                var rigid = view.PhysicsBody;
                if (rigid && !rigid.isKinematic)
                {
                    rigid.position = part.Position;
                    rigid.rotation = part.Rotation;
                    rigid.linearVelocity = rigid.angularVelocity = Vector3.zero;
                }
            }
            var frame = IsSpawned && IsServer ? new Dictionary<ulong, SkeletonPartSnapshot>() : null;
            Publish(checkpointFrame: frame);
            if (frame == null) return;
            StartCoroutine(ReplicateCheckpointBodies(frame, checkpoint.Health.Keys, ++checkpointSequence));
        }

        private IEnumerator ReplicateCheckpointBodies(Dictionary<ulong, SkeletonPartSnapshot> frame,
            IEnumerable<ulong> bodyIds, uint sequence)
        {
            // Large snapshots and owner teleports share the outgoing queue on a wipe.
            // Send body receipts over separate network ticks so the whole party converges.
            var tick = new WaitForSecondsRealtime(1f / NetworkManager.NetworkConfig.TickRate);
            for (int pass = 0; pass < 2; pass++)
                foreach (var bodyId in bodyIds)
                {
                    yield return tick;
                    if (!IsSpawned || !IsServer || checkpointSequence != sequence) yield break;
                    if (frame.TryGetValue(bodyId * 3, out var skull) &&
                        frame.TryGetValue(bodyId * 3 + 1, out var left) &&
                        frame.TryGetValue(bodyId * 3 + 2, out var right))
                        RestoreCheckpointBodyRpc(skull, left, right);
                }
        }

        [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
        private void RestoreCheckpointBodyRpc(SkeletonPartSnapshot skull, SkeletonPartSnapshot left, SkeletonPartSnapshot right)
        {
            if (Authority || (appliedCheckpointRevision.TryGetValue(skull.OriginalBody, out uint previous) &&
                previous >= skull.Revision)) return;
            appliedCheckpointRevision[skull.OriginalBody] = skull.Revision;
            ApplyRemoteSnapshot(skull, checkpoint: true);
            ApplyRemoteSnapshot(left);
            ApplyRemoteSnapshot(right);
            foreach (var body in bodies.Values) if (body) body.ApplyAssembly();
        }
    }
}
