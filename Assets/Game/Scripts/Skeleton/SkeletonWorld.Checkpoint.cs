using System.Collections.Generic;
using UnityEngine;

namespace DarkFantasy.Skeleton
{
    public sealed partial class SkeletonWorld
    {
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
                if (body.AshDead) body.FinishRevive(body.transform.position, body.transform.rotation);
                Part(pair.Key * 3)?.ResetDeathFlight();
            }
            foreach (var part in checkpoint.Parts) state.RestoreCheckpointPart(part.Id, part.Location, part.Target);
            Publish();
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
            Publish();
        }
    }
}
