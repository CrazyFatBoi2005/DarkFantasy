using DarkFantasy.Interaction;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace DarkFantasy.EditorTests
{
    public sealed class ArtifactDeliveryTests
    {
        private sealed class ThrowingPreflightEffect : ArtifactGameplayEffect
        {
            public int Applied;
            public override bool CanApply(ArtifactEffectContext context,out string reason)
            {reason=null;throw new System.InvalidOperationException("Expected deferred preflight failure");}
            public override void Apply(ArtifactEffectContext context){Applied++;}
        }
        private sealed class RecordingEffect : ArtifactGameplayEffect
        {
            public int Applied;
            [System.NonSerialized] public ArtifactEffectContext Last;
            public override bool CanApply(ArtifactEffectContext context,out string reason) { reason=null;return true; }
            public override void Apply(ArtifactEffectContext context) { Applied++;Last=context; }
        }
        [TestCase(false)]
        [TestCase(true)]
        public void ProjectileSurfaceImpactHonorsRequiredTarget(bool requiresTarget)
        {
            var actor=new GameObject("actor");var template=new GameObject("projectile-template");
            var effect=ScriptableObject.CreateInstance<RecordingEffect>();var definition=ScriptableObject.CreateInstance<ArtifactDefinition>();
            ArtifactProjectile launched=null;
            try
            {
                var self=actor.AddComponent<ArtifactTarget>();
                var settings=ConfigureProjectile(actor,template,definition,effect);
                var so=new SerializedObject(settings);
                // Resolve the launch against self, then simulate a later miss onto an ordinary surface.
                so.FindProperty("targeting").FindPropertyRelative("mode").enumValueIndex=(int)ArtifactTargetMode.Self;
                so.FindProperty("targeting").FindPropertyRelative("requiresTarget").boolValue=requiresTarget;
                so.ApplyModifiedPropertiesWithoutUndo();
                var execution=ArtifactExecutionBuilder.Build(definition,ArtifactUseMode.Primary,actor.transform,new Ray(Vector3.zero,Vector3.forward),true,settings);
                Assert.That(execution.Validate(out var reason),Is.True,reason);execution.Commit(71);
                foreach(var candidate in Object.FindObjectsByType<ArtifactProjectile>(FindObjectsSortMode.None))
                    if(candidate!=template.GetComponent<ArtifactProjectile>() && candidate.Flying) launched=candidate;
                Assert.That(launched,Is.Not.Null);
                var callback=(System.Action<ArtifactTarget,Vector3>)typeof(ArtifactProjectile).GetField("impact",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).GetValue(launched);
                Vector3 impact=new Vector3(3,2,1);callback(null,impact);
                Assert.That(effect.Applied,Is.EqualTo(requiresTarget?0:1));
                if(!requiresTarget){Assert.That(effect.Last.Target,Is.Null);Assert.That(effect.Last.Point,Is.EqualTo(impact));Assert.That(effect.Last.ActivationId,Is.EqualTo(71));}
            }
            finally
            {if(launched)Object.DestroyImmediate(launched.gameObject);Object.DestroyImmediate(actor);Object.DestroyImmediate(template);Object.DestroyImmediate(effect);Object.DestroyImmediate(definition);}
        }
        [Test] public void ProjectileSelfUseAppliesToActorWithoutLaunching()
        {
            var actor=new GameObject("actor");var template=new GameObject("projectile-template");
            var effect=ScriptableObject.CreateInstance<RecordingEffect>();var definition=ScriptableObject.CreateInstance<ArtifactDefinition>();
            try
            {
                var self=actor.AddComponent<ArtifactTarget>();var settings=ConfigureProjectile(actor,template,definition,effect);
                var data=new SerializedObject(definition);data.FindProperty("allowSelfUse").boolValue=true;data.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(definition.ModeEnabled(ArtifactUseMode.Self),Is.True);
                int before=Object.FindObjectsByType<ArtifactProjectile>(FindObjectsSortMode.None).Length;
                var execution=ArtifactExecutionBuilder.Build(definition,ArtifactUseMode.Self,actor.transform,new Ray(Vector3.zero,Vector3.forward),true,settings);
                Assert.That(execution.Validate(out var reason),Is.True,reason);execution.Commit(72);
                Assert.That(effect.Applied,Is.EqualTo(1));Assert.That(effect.Last.Target,Is.SameAs(self));
                Assert.That(Object.FindObjectsByType<ArtifactProjectile>(FindObjectsSortMode.None).Length,Is.EqualTo(before));
            }
            finally{Object.DestroyImmediate(actor);Object.DestroyImmediate(template);Object.DestroyImmediate(effect);Object.DestroyImmediate(definition);}
        }
        private static ArtifactDeliverySettings ConfigureProjectile(GameObject actor,GameObject template,ArtifactDefinition definition,ArtifactGameplayEffect effect)
        {
            definition.Configure("projectile-regression",new ArtifactUseProfile());
            var data=new SerializedObject(definition);var effects=data.FindProperty("primary").FindPropertyRelative("effects");
            effects.arraySize=1;effects.GetArrayElementAtIndex(0).objectReferenceValue=effect;data.ApplyModifiedPropertiesWithoutUndo();
            var settings=actor.AddComponent<ArtifactDeliverySettings>();var so=new SerializedObject(settings);
            so.FindProperty("delivery").enumValueIndex=(int)ArtifactDeliveryKind.Projectile;
            so.FindProperty("projectile").objectReferenceValue=template.AddComponent<ArtifactProjectile>();so.ApplyModifiedPropertiesWithoutUndo();return settings;
        }
        [Test] public void ThrownDeferredPreflightReturnsTerminalFailureWithoutApplying()
        {
            var effect=ScriptableObject.CreateInstance<ThrowingPreflightEffect>();
            try
            {
                bool ran=ArtifactEffectJob.TryExecuteTick(new System.Collections.Generic.List<ArtifactGameplayEffect>{effect},null,
                    new System.Collections.Generic.List<ArtifactTarget>(),Vector3.zero,7,0,out var error);
                Assert.That(ran,Is.False);Assert.That(error,Is.TypeOf<System.InvalidOperationException>());Assert.That(effect.Applied,Is.Zero);
            }
            finally{Object.DestroyImmediate(effect);}
        }
        [Test] public void AreaDeduplicatesAndUsesStableIdTieBreak()
        {
            var a = new GameObject("a"); var b = new GameObject("b");
            try
            {
                var ta=a.AddComponent<ArtifactTarget>(); var tb=b.AddComponent<ArtifactTarget>();
                var sa=new SerializedObject(ta); sa.FindProperty("offlineId").ulongValue=10;sa.ApplyModifiedPropertiesWithoutUndo();
                var sb=new SerializedObject(tb); sb.FindProperty("offlineId").ulongValue=5;sb.ApplyModifiedPropertiesWithoutUndo();
                a.transform.position=Vector3.left;b.transform.position=Vector3.right;
                var selected=ArtifactTargetResolver.SelectArea(null,Vector3.zero,new[]{ta,tb,ta},new ArtifactTargeting());
                Assert.That(selected.Count,Is.EqualTo(2)); Assert.That(selected[0],Is.SameAs(tb));
            }
            finally { Object.DestroyImmediate(a);Object.DestroyImmediate(b); }
        }
        [Test] public void NonFiniteAimRejected()
        {
            var result=ArtifactTargetResolver.Resolve(null,Vector3.zero,new Vector3(float.NaN,0,0),Vector3.zero,new ArtifactTargeting());
            Assert.That(result.Accepted,Is.False);
        }
        [Test] public void AutomaticOfflineIdsDoNotCollapseDifferentTargets()
        {
            var a=new GameObject("a");var b=new GameObject("b");
            try{Assert.That(a.AddComponent<ArtifactTarget>().Id,Is.Not.EqualTo(b.AddComponent<ArtifactTarget>().Id));}
            finally{Object.DestroyImmediate(a);Object.DestroyImmediate(b);}
        }
        [Test]
        public void AimFollowsTheEditedInteractionVolumeAndUsesThePhysicalTargetLayer()
        {
            var targetObject = new GameObject("Authored artifact target");
            var settingsObject = new GameObject("Artifact targeting settings");
            try
            {
                var origin = new Vector3(10000f, 10000f, 10000f);
                targetObject.transform.position = origin + Vector3.right + Vector3.forward * 3f;
                targetObject.layer = 9;
                var target = targetObject.AddComponent<ArtifactTarget>();
                var body = targetObject.AddComponent<BoxCollider>();
                var volume = InteractionVolume.Ensure(target, body);
                volume.Shape.center = -Vector3.right;
                var settings = settingsObject.AddComponent<ArtifactDeliverySettings>();
                var serialized = new SerializedObject(settings);
                serialized.FindProperty("targeting").FindPropertyRelative("targetMask").intValue = 1 << targetObject.layer;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var rules = settings.Targeting(ArtifactUseMode.Primary);
                Physics.SyncTransforms();

                var throughVolume = ArtifactTargetResolver.Resolve(null, origin, Vector3.forward, origin, rules);
                var throughBody = ArtifactTargetResolver.Resolve(null, origin + Vector3.right, Vector3.forward, origin, rules);

                Assert.That(throughVolume.Targets, Is.EqualTo(new[] { target }));
                Assert.That(throughVolume.Point.x, Is.EqualTo(body.bounds.min.x).Within(.001f));
                Assert.That(throughBody.Accepted, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(targetObject);
                Object.DestroyImmediate(settingsObject);
            }
        }

        [Test] public void AimHonorsTargetLayersAndOptionalOcclusion()
        {
            var config=new GameObject("config");var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);var goal=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                Vector3 origin=new Vector3(10000,10000,10000);
                wall.transform.position=origin+Vector3.forward*2;wall.layer=8;wall.AddComponent<ArtifactTarget>();
                goal.transform.position=origin+Vector3.forward*4;goal.layer=9;var expected=goal.AddComponent<ArtifactTarget>();
                var settings=config.AddComponent<ArtifactDeliverySettings>();var so=new SerializedObject(settings);var rule=so.FindProperty("targeting");
                rule.FindPropertyRelative("targetMask").intValue=1<<9;rule.FindPropertyRelative("obstacleMask").intValue=1<<8;so.ApplyModifiedPropertiesWithoutUndo();Physics.SyncTransforms();
                var blocked=ArtifactTargetResolver.Resolve(null,origin,Vector3.forward,origin+Vector3.forward*10,settings.Targeting(ArtifactUseMode.Primary));
                Assert.That(blocked.Accepted,Is.False);
                so.Update();so.FindProperty("targeting").FindPropertyRelative("lineOfSight").boolValue=false;so.ApplyModifiedPropertiesWithoutUndo();
                var clear=ArtifactTargetResolver.Resolve(null,origin,Vector3.forward,origin+Vector3.forward*10,settings.Targeting(ArtifactUseMode.Primary));
                Assert.That(clear.Accepted,Is.True);Assert.That(clear.Targets[0],Is.SameAs(expected));
            }
            finally{Object.DestroyImmediate(config);Object.DestroyImmediate(wall);Object.DestroyImmediate(goal);}
        }
    }
}
