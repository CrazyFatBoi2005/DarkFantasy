using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactCoreTests
    {
        private sealed class Effect : IArtifactExecution
        {
            public int Count; public bool Valid = true; public bool Throw;
            public bool Validate(out string reason) { reason = "Invalid target"; return Valid; }
            public void Commit(ulong id) { Count++; if (Throw) throw new System.InvalidOperationException("fault"); }
        }
        [Test] public void ConfiguredInheritedProfileDoesNotAliasSerializedSelfStorage()
        {
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            var marker = ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                definition.Configure("serialization", new ArtifactUseProfile());
                var serialized = new SerializedObject(definition);
                var effects = serialized.FindProperty("primary.effects");
                effects.arraySize = 1;
                effects.GetArrayElementAtIndex(0).objectReferenceValue = marker;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                serialized.Update();
                Assert.That(definition.Effects(ArtifactUseMode.Primary).Count, Is.EqualTo(1));
                Assert.That(definition.Effects(ArtifactUseMode.Primary)[0], Is.SameAs(marker));
                Assert.That(definition.Effects(ArtifactUseMode.Self)[0], Is.SameAs(marker));
                Assert.That(serialized.FindProperty("self.effects").arraySize, Is.Zero);
            }
            finally { Object.DestroyImmediate(definition); Object.DestroyImmediate(marker); }
        }
        [TestCase(false,false)] [TestCase(false,true)] [TestCase(true,false)] [TestCase(true,true)]
        public void ResourcePoolsAreIndependentlyShared(bool charges, bool cooldown)
        {
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                definition.Configure("test", new ArtifactUseProfile(false, 5, 1, 3), new ArtifactUseProfile(false, 5, 2, 5), charges, cooldown);
                var state = new ArtifactInstanceState(10, definition); var service = new ArtifactUseService();
                Assert.That(service.TryUse(state, new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),10,new Effect()).Committed);
                Assert.That(state.Charges(ArtifactUseMode.Self), Is.EqualTo(charges ? 5 : 4));
                Assert.That(state.ReadyAt(ArtifactUseMode.Self), Is.EqualTo(cooldown ? 0 : 13));
                Assert.That(state.Charges(ArtifactUseMode.Primary), Is.EqualTo(4));
            }
            finally { Object.DestroyImmediate(definition); }
        }
        [Test] public void ReplaysAndInvalidTargetsNeverSpendTwice()
        {
            var d = ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                d.Configure("test",new ArtifactUseProfile(false,5,1,0)); var s = new ArtifactInstanceState(1,d); var e = new Effect(); var service = new ArtifactUseService();
                var req = new ArtifactUseRequest(1,2,ArtifactUseMode.Primary);
                service.TryUse(s,req,0,e); service.TryUse(s,req,0,e); service.TryUse(s,new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),0,e);
                Assert.That(e.Count,Is.EqualTo(1)); Assert.That(s.Charges(ArtifactUseMode.Primary),Is.EqualTo(4));
                e.Valid=false; Assert.That(service.TryUse(s,new ArtifactUseRequest(1,3,ArtifactUseMode.Primary),0,e).Committed,Is.False);
                Assert.That(s.Charges(ArtifactUseMode.Primary),Is.EqualTo(4));
            }
            finally { Object.DestroyImmediate(d); }
        }
        [Test] public void SharedGroupBlocksOtherInstanceForSameActorAcrossServices()
        {
            var d=ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                d.Configure("test",new ArtifactUseProfile(false,5,1,5),new ArtifactUseProfile(false,5,1,5),true,true);
                typeof(ArtifactDefinition).GetField("cooldownGroup",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(d,"tools");
                var groups=new ArtifactCooldownGroups(); var a=new ArtifactUseService(groups); var b=new ArtifactUseService(groups);
                var first=new ArtifactInstanceState(1,d); var second=new ArtifactInstanceState(2,d);
                Assert.That(a.TryUse(first,new ArtifactUseRequest(10,1,ArtifactUseMode.Primary),0,new Effect()).Committed);
                Assert.That(b.TryUse(second,new ArtifactUseRequest(10,1,ArtifactUseMode.Self),1,new Effect()).Committed,Is.False);
                Assert.That(second.Charges(ArtifactUseMode.Self),Is.EqualTo(5));
                Assert.That(b.TryUse(second,new ArtifactUseRequest(11,1,ArtifactUseMode.Self),1,new Effect()).Committed);
                Assert.That(b.CanUse(new ArtifactInstanceState(3,d),ArtifactUseMode.Self,10,5,out _));
                Assert.That(new ArtifactUseService().CanUse(new ArtifactInstanceState(4,d),ArtifactUseMode.Self,10,1,out _));
            }
            finally { Object.DestroyImmediate(d); }
        }
        [Test] public void AutomaticRechargeCatchesUpAndClampsToCapacity()
        {
            var d=ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                var profile=new ArtifactUseProfile(false,5,3,0,true);
                typeof(ArtifactUseProfile).GetField("rechargeSeconds",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(profile,2f);
                d.Configure("test",profile); var state=new ArtifactInstanceState(1,d); var service=new ArtifactUseService();
                service.TryUse(state,new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),0,new Effect());
                service.UpdateRecharge(state,3); Assert.That(state.Charges(ArtifactUseMode.Primary),Is.EqualTo(3));
                service.UpdateRecharge(state,100); Assert.That(state.Charges(ArtifactUseMode.Primary),Is.EqualTo(5));
                service.UpdateRecharge(state,200); Assert.That(state.Charges(ArtifactUseMode.Primary),Is.EqualTo(5));
            }
            finally { Object.DestroyImmediate(d); }
        }
        [Test] public void PartialFailureIsChargedAndSnapshotPreservesRemainingTime()
        {
            var d = ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                d.Configure("test",new ArtifactUseProfile(false,5,1,10,true)); var s = new ArtifactInstanceState(1,d); var e = new Effect { Throw=true };
                var result = new ArtifactUseService().TryUse(s,new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),100,e);
                Assert.That(result.Status,Is.EqualTo(ArtifactUseStatus.EffectFailed));
                var restored=ArtifactSnapshotCodec.Restore(ArtifactSnapshotCodec.Capture(s,103),d,5);
                Assert.That(restored.Charges(ArtifactUseMode.Primary),Is.EqualTo(4)); Assert.That(restored.ReadyAt(ArtifactUseMode.Primary),Is.EqualTo(12));
                Assert.Throws<System.ArgumentException>(()=>ArtifactSnapshotCodec.Restore("{\"version\":2}",d,0));
            }
            finally { Object.DestroyImmediate(d); }
        }
    }
}
