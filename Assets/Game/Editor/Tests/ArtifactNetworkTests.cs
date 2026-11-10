using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public class ArtifactNetworkTests
    {
        [Test] public void RespawnClearsActivationWatermarksAndExhaustion()
        {
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            definition.Configure("respawn-test", new ArtifactUseProfile(false,3,1,0,true));
            var obj = new GameObject("Respawn test");
            obj.AddComponent<Unity.Netcode.NetworkObject>(); obj.AddComponent<Rigidbody>(); obj.AddComponent<DarkFantasy.Items.HeldItem>(); obj.AddComponent<DarkFantasy.Items.NetworkArtifactCarry>();
            var artifact = obj.AddComponent<NetworkArtifact>(); artifact.Configure(definition);
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            foreach (string field in new[] { "sequence", "observedActivation", "lastPresented", "activeSequence" }) typeof(NetworkArtifact).GetField(field,flags).SetValue(artifact,99UL);
            typeof(NetworkArtifact).GetField("exhaustedHandled",flags).SetValue(artifact,true);
            try
            {
                artifact.OnNetworkSpawn();
                foreach (string field in new[] { "sequence", "observedActivation", "lastPresented", "activeSequence" }) Assert.AreEqual(0UL,typeof(NetworkArtifact).GetField(field,flags).GetValue(artifact),field);
                Assert.IsFalse((bool)typeof(NetworkArtifact).GetField("exhaustedHandled",flags).GetValue(artifact));
                Assert.AreEqual(3,artifact.State.Charges(ArtifactUseMode.Primary));
                artifact.ServerRecharge(ArtifactUseMode.Primary,1);
                Assert.AreEqual(3,artifact.Snapshot.PrimaryCharges,"Offline snapshot exposes real resource state");
                artifact.OnNetworkDespawn();
            }
            finally { Object.DestroyImmediate(obj); Object.DestroyImmediate(definition); }
        }
        [Test] public void AimRejectsNonfiniteAndZeroDirection()
        {
            Assert.IsFalse(NetworkArtifact.ValidAim(new Ray(new Vector3(float.NaN,0,0),Vector3.forward)));
            Assert.IsFalse(NetworkArtifact.ValidAim(new Ray(Vector3.zero,Vector3.zero)));
            Assert.IsTrue(NetworkArtifact.ValidAim(new Ray(Vector3.one,Vector3.forward)));
        }
        [Test] public void SnapshotEqualityIncludesBothIndependentResourcesAndActiveState()
        {
            var a = new ArtifactNetworkSnapshot { PrimaryCharges=2,SelfCharges=3,PrimaryReadyAt=4,SelfReadyAt=5,Revision=6 };
            var b=a; Assert.IsTrue(a.Equals(b)); b.SelfCharges--; Assert.IsFalse(a.Equals(b)); b=a; b.SelfReadyAt++; Assert.IsFalse(a.Equals(b)); b=a; b.Active=true; Assert.IsFalse(a.Equals(b));
        }
    }
}
