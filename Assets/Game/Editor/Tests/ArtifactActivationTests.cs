using NUnit.Framework;
using UnityEngine;
using System.Reflection;

namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactActivationTests
    {
        private sealed class Execution : IArtifactExecution
        {
            public int Count;
            public bool Validate(out string reason) { reason=null; return true; }
            public void Commit(ulong id) { Count++; }
        }
        private static void Set(object target,string name,object value) => target.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).SetValue(target,value);
        private sealed class ContextEffect : ArtifactGameplayEffect
        {
            public readonly System.Collections.Generic.List<ArtifactEffectContext> Applied = new System.Collections.Generic.List<ArtifactEffectContext>();
            public override bool CanApply(ArtifactEffectContext context, out string reason) { reason = null; return true; }
            public override void Apply(ArtifactEffectContext context) => Applied.Add(context);
        }

        [TestCase(ArtifactActivationKind.Channel, false)]
        [TestCase(ArtifactActivationKind.Channel, true)]
        [TestCase(ArtifactActivationKind.Preparation, false)]
        [TestCase(ArtifactActivationKind.Preparation, true)]
        public void RejectedSecondUseCannotRedirectAnActiveApplication(ArtifactActivationKind kind, bool serverEvent)
        {
            var actor = new GameObject("original actor");
            var item = new GameObject("artifact");
            var primaryEffect = ScriptableObject.CreateInstance<ContextEffect>();
            var selfEffect = ScriptableObject.CreateInstance<ContextEffect>();
            var definition = ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                var originalTarget = actor.AddComponent<ArtifactTarget>();
                actor.AddComponent<DarkFantasy.Items.ItemHands>();
                item.transform.SetParent(actor.transform);
                var primary = new ArtifactUseProfile(false, 5, 1, 0);
                Set(primary, "activation", kind);
                Set(primary, "preparationSeconds", .1f);
                Set(primary, "channelInterval", .1f);
                Set(primary, "effects", new ScriptableObject[] { primaryEffect });
                var self = new ArtifactUseProfile(false, 5, 2, 0);
                Set(self, "activation", serverEvent ? ArtifactActivationKind.Event : ArtifactActivationKind.Press);
                Set(self, "effects", new ScriptableObject[] { selfEffect });
                definition.Configure("active-context-regression", primary, self, true, true);
                var settings = item.AddComponent<ArtifactDeliverySettings>();
                var serialized = new UnityEditor.SerializedObject(settings);
                serialized.FindProperty("targeting.mode").enumValueIndex = (int)ArtifactTargetMode.Self;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var artifact = item.AddComponent<NetworkArtifact>();
                artifact.Configure(definition);
                var ray = new Ray(Vector3.zero, Vector3.forward);
                artifact.BeginUse(ArtifactUseMode.Primary, ray);
                var activation = (ArtifactActivation)typeof(NetworkArtifact).GetField("activation", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(artifact);
                Assert.That(activation.Active, Is.True);
                if (serverEvent)
                    Assert.That(artifact.ServerEventUse(ArtifactUseMode.Self, actor.transform, ray, 100), Is.False);
                else
                    artifact.BeginUse(ArtifactUseMode.Self, ray);
                activation.Update(Time.timeAsDouble + .15, true, true);
                int expected = kind == ArtifactActivationKind.Channel ? 2 : 1;
                Assert.That(selfEffect.Applied, Is.Empty, "A rejected request must not replace a running effect.");
                Assert.That(primaryEffect.Applied.Count, Is.EqualTo(expected));
                foreach (var context in primaryEffect.Applied)
                {
                    Assert.That(context.Actor, Is.SameAs(actor.transform));
                    Assert.That(context.Target, Is.SameAs(originalTarget));
                }
                Assert.That(artifact.State.Charges(ArtifactUseMode.Primary), Is.EqualTo(5 - expected));
                Assert.That(artifact.State.Charges(ArtifactUseMode.Self), Is.EqualTo(5));
                artifact.EndUse();
            }
            finally
            {
                Object.DestroyImmediate(item); Object.DestroyImmediate(actor);
                Object.DestroyImmediate(definition); Object.DestroyImmediate(primaryEffect); Object.DestroyImmediate(selfEffect);
            }
        }

        [Test] public void PreparationReservesWithoutSpendingAndCancellationReleases()
        {
            var definition=ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                var profile=new ArtifactUseProfile(false,3,1,5); Set(profile,"preparationSeconds",2f); Set(profile,"activation",ArtifactActivationKind.Preparation);
                definition.Configure("test",profile); var state=new ArtifactInstanceState(1,definition);
                var service=new ArtifactUseService(); var controller=new ArtifactActivation(service); var effect=new Execution();
                Assert.That(controller.Begin(state,new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),0,effect));
                controller.Update(1,true,true); Assert.That(effect.Count,Is.Zero); Assert.That(state.Charges(ArtifactUseMode.Primary),Is.EqualTo(3));
                Assert.That(service.CanUse(state,ArtifactUseMode.Primary,1,out _),Is.False);
                controller.Cancel(1); Assert.That(service.CanUse(state,ArtifactUseMode.Primary,1,out _));
            }
            finally { Object.DestroyImmediate(definition); }
        }
        [Test] public void PressCommitsImmediatelyAndIgnoresInactivePreparationDuration()
        {
            var definition=ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                var profile=new ArtifactUseProfile(false,3,1,5); Set(profile,"preparationSeconds",20f);
                definition.Configure("test",profile); var controller=new ArtifactActivation(new ArtifactUseService()); var effect=new Execution();
                controller.Begin(new ArtifactInstanceState(1,definition),new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),0,effect);
                controller.Cancel(0);
                Assert.That(effect.Count,Is.EqualTo(1)); Assert.That(controller.LastResult.Committed);
            }
            finally { Object.DestroyImmediate(definition); }
        }
        [Test] public void ChannelPaysEachTickAndStopsWhenEmpty()
        {
            var definition=ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                var profile=new ArtifactUseProfile(false,3,1,5); Set(profile,"activation",ArtifactActivationKind.Channel);
                definition.Configure("test",profile); var state=new ArtifactInstanceState(1,definition);
                var controller=new ArtifactActivation(new ArtifactUseService()); var effect=new Execution();
                controller.Begin(state,new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),0,effect);
                controller.Update(0,true,true); controller.Update(3,true,true);
                Assert.That(effect.Count,Is.EqualTo(3)); Assert.That(state.Charges(ArtifactUseMode.Primary),Is.Zero); Assert.That(controller.Active,Is.False);
            }
            finally { Object.DestroyImmediate(definition); }
        }
        [Test] public void SchedulerHonorsBudgetAndNeverReplaysTicks()
        {
            var scheduler=new ArtifactScheduler(); int ticks=0;
            scheduler.Schedule(1,1,5,(id,tick)=> { Assert.That(tick,Is.EqualTo(ticks)); ticks++; });
            scheduler.Update(10,2); Assert.That(ticks,Is.EqualTo(2));
            scheduler.Update(10,10); Assert.That(ticks,Is.EqualTo(5)); Assert.That(scheduler.Count,Is.Zero);
            scheduler.Update(10); Assert.That(ticks,Is.EqualTo(5));
        }
        [Test] public void CancelledAndFailedJobsAreRemoved()
        {
            var scheduler=new ArtifactScheduler(); int failures=0; scheduler.Failed += _=>failures++;
            var cancelled=scheduler.Schedule(0,1,3,(id,tick)=>Assert.Fail()); scheduler.Cancel(cancelled);
            scheduler.Schedule(0,1,3,(id,tick)=>throw new System.Exception()); scheduler.Update(5);
            Assert.That(failures,Is.EqualTo(1)); Assert.That(scheduler.Count,Is.Zero);
        }
    }
}
