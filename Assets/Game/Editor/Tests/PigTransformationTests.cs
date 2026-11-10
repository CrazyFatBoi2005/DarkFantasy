using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using DarkFantasy.Locomotion;
using DarkFantasy.Stealth;
namespace DarkFantasy.EditorTests
{
    public sealed class PigTransformationTests
    {
        GameObject actor,target;PigTransformation form;PigTransformationEffect effect;
        [SetUp] public void Setup(){actor=new GameObject("Actor");target=new GameObject("Target");var cc=target.AddComponent<CharacterController>();cc.height=1.8f;cc.center=Vector3.up*.9f;cc.radius=.3f;target.AddComponent<PlayerZombieMover>();target.AddComponent<ArtifactTarget>();form=target.AddComponent<PigTransformation>();effect=ScriptableObject.CreateInstance<PigTransformationEffect>();}
        [TearDown] public void Cleanup(){Object.DestroyImmediate(effect);Object.DestroyImmediate(target);Object.DestroyImmediate(actor);}
        [Test] public void SelfUseRejected(){Assert.IsFalse(effect.CanApply(new ArtifactEffectContext(target.transform,target.GetComponent<ArtifactTarget>(),Vector3.zero),out _));}
        [Test] public void OtherPlayerAccepted(){Assert.IsTrue(effect.CanApply(new ArtifactEffectContext(actor.transform,target.GetComponent<ArtifactTarget>(),Vector3.zero),out _));}
        [Test] public void NonPlayerRejected(){Object.DestroyImmediate(target.GetComponent<PlayerZombieMover>());Assert.IsFalse(effect.CanApply(new ArtifactEffectContext(actor.transform,target.GetComponent<ArtifactTarget>(),Vector3.zero),out _));}
        [Test] public void CapsuleAndStealthRestoreAfterExpiry(){var cc=target.GetComponent<CharacterController>();var center=cc.center;Assert.IsTrue(form.TryTransform(5));Assert.That(cc.height,Is.EqualTo(.55f).Within(.001));Assert.That(form.StealthBonus,Is.EqualTo(3));Assert.IsFalse(form.TryTransform(5));form.Sync(double.MaxValue);Assert.IsFalse(form.Active);Assert.That(cc.height,Is.EqualTo(1.8f));Assert.That(cc.center,Is.EqualTo(center));Assert.That(form.StealthBonus,Is.Zero);}
        [Test] public void DisableCleanupPreservesHiddenRenderer(){var r=GameObject.CreatePrimitive(PrimitiveType.Cube);r.transform.SetParent(target.transform);var rr=r.GetComponent<Renderer>();rr.forceRenderingOff=true;form.TryTransform(5);form.Restore();Assert.IsTrue(rr.forceRenderingOff);}
        [Test] public void InvalidDurationDoesNotTransform(){Assert.IsFalse(form.TryTransform(float.NaN));Assert.IsFalse(form.TryTransform(0));Assert.IsFalse(form.Active);}
        [Test] public void DurationBoundary(){Assert.IsFalse(PigTransformation.Expired(4.999,5));Assert.IsTrue(PigTransformation.Expired(5,5));}
        [Test] public void LowCeilingReturnsToSafePositionWithoutExtendingForm()
        {
            form.TryTransform(5);var ceiling=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try{ceiling.transform.position=new Vector3(0,1,3);ceiling.transform.localScale=new Vector3(3,.2f,3);target.transform.position=new Vector3(0,0,3);Physics.SyncTransforms();form.Sync(double.MaxValue);Assert.IsFalse(form.Active);Assert.That(target.transform.position,Is.EqualTo(Vector3.zero));}
            finally{Object.DestroyImmediate(ceiling);}
        }
        [Test] public void StealthUsesSmallSamplesAndTemporaryBonus()
        {
            var stealth=target.AddComponent<StealthTarget>();typeof(StealthTarget).GetMethod("Awake",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(stealth,null);int before=stealth.Modifier;
            form.TryTransform(5);Assert.AreEqual(before+3,stealth.Modifier);Assert.Less(stealth.Sample(0).y,.6f);
            form.Restore();Assert.AreEqual(before,stealth.Modifier);
        }
        [Test] public void AimedArtifactUsesExistingServiceAndKeepsCharges()
        {
            var def=AssetDatabase.LoadAssetAtPath<ArtifactDefinition>("Assets/Game/Art/PigArtifact/PigArtifact.asset");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/Artifacts/PigArtifact.prefab");
            actor.AddComponent<ArtifactTarget>();target.transform.position=Vector3.forward*3;Physics.SyncTransforms();
            var state=new ArtifactInstanceState(42,def);var service=new ArtifactUseService();int charges=state.Charges(ArtifactUseMode.Primary);
            var execution=ArtifactExecutionBuilder.Build(def,ArtifactUseMode.Primary,actor.transform,new Ray(Vector3.up*.9f,Vector3.forward),true,prefab.GetComponent<ArtifactDeliverySettings>());
            var result=service.TryUse(state,new ArtifactUseRequest(1,1,ArtifactUseMode.Primary),0,execution);
            Assert.AreEqual(ArtifactUseStatus.Applied,result.Status,result.Reason);Assert.IsTrue(form.Active);Assert.AreEqual(charges,state.Charges(ArtifactUseMode.Primary));Assert.AreEqual(15,state.ReadyAt(ArtifactUseMode.Primary));
            Assert.IsFalse(service.CanUse(state,ArtifactUseMode.Primary,14.999,out _));Assert.IsTrue(service.CanUse(state,ArtifactUseMode.Primary,15,out _));Assert.IsFalse(service.CanUse(state,ArtifactUseMode.Self,15,out _));
        }
        [Test] public void DefinitionHasApprovedSettings(){var def=AssetDatabase.LoadAssetAtPath<ArtifactDefinition>("Assets/Game/Art/PigArtifact/PigArtifact.asset");Assert.NotNull(def);Assert.IsFalse(def.AllowSelfUse);var so=new SerializedObject(def);Assert.IsTrue(so.FindProperty("primary.unlimited").boolValue);Assert.That(so.FindProperty("primary.cooldownSeconds").floatValue,Is.EqualTo(15));Assert.That(effect.Duration,Is.EqualTo(5));}
    }
}
