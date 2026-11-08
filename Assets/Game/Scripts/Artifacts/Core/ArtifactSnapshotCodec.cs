using System;
using UnityEngine;

namespace DarkFantasy
{
    public static class ArtifactSnapshotCodec
    {
        [Serializable] private sealed class Snapshot
        {
            public int version = 1;
            public string definition;
            public ulong instance;
            public uint revision;
            public ulong nextActivation;
            public int[] charges;
            public double[] remaining;
            public double[] rechargeRemaining;
        }
        public static string Capture(ArtifactInstanceState state, double now)
        {
            if (!ArtifactUseProfile.FiniteNonnegative(now)) throw new ArgumentOutOfRangeException(nameof(now));
            return JsonUtility.ToJson(new Snapshot { definition = state.Definition.DefinitionId, instance = state.InstanceId,
                revision = state.Revision, nextActivation = state.nextActivation, charges = (int[])state.charges.Clone(),
                remaining = new[] { Math.Max(0, state.readyAt[0] - now), Math.Max(0, state.readyAt[1] - now) },
                rechargeRemaining = new[] { state.rechargeAt[0] == 0 ? -1 : Math.Max(0, state.rechargeAt[0] - now), state.rechargeAt[1] == 0 ? -1 : Math.Max(0, state.rechargeAt[1] - now) } });
        }
        public static ArtifactInstanceState Restore(string json, ArtifactDefinition definition, double now)
        {
            var snapshot = JsonUtility.FromJson<Snapshot>(json);
            if (snapshot == null || snapshot.version != 1 || snapshot.definition != definition.DefinitionId || snapshot.charges?.Length != 2 || snapshot.remaining?.Length != 2 || snapshot.rechargeRemaining?.Length != 2 || snapshot.nextActivation == 0 || !ArtifactUseProfile.FiniteNonnegative(now))
                throw new ArgumentException("Invalid or unsupported artifact snapshot");
            var result = new ArtifactInstanceState(snapshot.instance, definition);
            for (int i = 0; i < 2; i++)
            {
                if (snapshot.charges[i] < 0 || snapshot.charges[i] > definition.ChargeSettings(i).Capacity || !ArtifactUseProfile.FiniteNonnegative(snapshot.remaining[i]) || (snapshot.rechargeRemaining[i] != -1 && !ArtifactUseProfile.FiniteNonnegative(snapshot.rechargeRemaining[i]))) throw new ArgumentException("Invalid artifact resource snapshot");
                result.charges[i] = snapshot.charges[i]; result.readyAt[i] = now + snapshot.remaining[i];
                result.rechargeAt[i] = snapshot.rechargeRemaining[i] == -1 ? 0 : now + snapshot.rechargeRemaining[i];
            }
            result.Revision = snapshot.revision; result.nextActivation = snapshot.nextActivation;
            return result;
        }
    }
}
