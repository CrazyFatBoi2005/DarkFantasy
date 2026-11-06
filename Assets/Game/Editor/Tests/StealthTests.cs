using NUnit.Framework;
using UnityEngine;
using DarkFantasy.Stealth;
using DarkFantasy.Equipment;
namespace DarkFantasy.EditorTests
{
    public sealed class StealthTests
    {
        [Test]
        public void NeutralFillIsFiveSecondsDecayIsTen()
        {
            float meter = 0;
            for (int i=0;i<100;i++) meter=DetectionMemory.AdvanceMeter(meter,true,.05f,5,1);
            Assert.That(meter,Is.EqualTo(1).Within(.00001));
            for (int i=0;i<100;i++) meter=DetectionMemory.AdvanceMeter(meter,false,.05f,5,1);
            Assert.That(meter,Is.EqualTo(.5f).Within(.00001));
            for (int i=0;i<100;i++) meter=DetectionMemory.AdvanceMeter(meter,false,.05f,5,1);
            Assert.That(meter,Is.EqualTo(0).Within(.00001));
        }
        [Test]
        public void DetectedCannotRerollAndLastKnownDoesNotTrackBehindCover()
        {
            var memory=new DetectionMemory();
            memory.Observe(true,false); memory.Advance(5,false,Vector3.forward,5,1);
            Assert.That(memory.Stage,Is.EqualTo(DetectionStage.Detected));
            memory.Observe(false,true); memory.Advance(5,true,Vector3.right*10,5,1);
            Assert.That(memory.LastKnown,Is.EqualTo(Vector3.forward));
            Assert.That(memory.Stage,Is.EqualTo(DetectionStage.Detected));
            Assert.IsFalse(memory.NeedsCheck(20,true,true));
            memory.Advance(5,true,Vector3.right*10,5,1);
            Assert.That(memory.Stage,Is.EqualTo(DetectionStage.Hidden));
            Assert.IsTrue(memory.NeedsCheck(20,true,true));
        }
        [Test]
        public void HiddenEntryNormalButStartingInSightLatchesDisadvantage()
        {
            var memory=new DetectionMemory();
            memory.Observe(false,true); memory.Observe(true,true);
            Assert.IsFalse(memory.Disadvantage);
            memory.Observe(true,false); memory.Observe(true,true);
            Assert.IsTrue(memory.Disadvantage);
            memory.Observe(true,false); memory.Observe(true,true);
            Assert.IsTrue(memory.Disadvantage);
            memory.Observe(false,true);
            Assert.IsFalse(memory.Disadvantage);
        }
        [Test]
        public void ChecksRepeatWithoutToggleOrPeekResetAndSuccessDecaysGradually()
        {
            var memory=new DetectionMemory();
            memory.Observe(true,true);
            Assert.IsTrue(memory.NeedsCheck(0,true,true));
            memory.RecordCheck(0,2.5f,1,1,10); memory.Advance(1,true,Vector3.zero,5,1);
            Assert.That(memory.Meter,Is.EqualTo(.2f).Within(.001));
            memory.Observe(false,true); memory.Observe(true,true);
            Assert.IsFalse(memory.NeedsCheck(1,true,true));
            Assert.IsTrue(memory.NeedsCheck(2.5f,true,true));
            memory.RecordCheck(2.5f,2.5f,20,20,10); memory.Advance(1,true,Vector3.zero,5,1);
            Assert.That(memory.Meter,Is.EqualTo(.1f).Within(.001));
            memory.Observe(true,false); memory.Advance(.5f,false,Vector3.zero,5,1);
            Assert.That(memory.Meter,Is.EqualTo(.2f).Within(.001));
        }
        [Test]
        public void IndependentObserversAndRates()
        {
            var a=new DetectionMemory(); var b=new DetectionMemory();
            a.Observe(true,false); b.Observe(false,false);
            a.Advance(2,false,Vector3.zero,5,1); b.Advance(2,false,Vector3.zero,5,1);
            Assert.That(a.Meter,Is.GreaterThan(b.Meter));
            Assert.That(DetectionMemory.DetectionRate(3,-1),Is.GreaterThan(DetectionMemory.DetectionRate(3,5)));
            Assert.That(DetectionMemory.DetectionRate(0,0),Is.EqualTo(1));
        }
        [Test]
        public void HeadRotationAndConeBoundariesAreSharedMath()
        {
            Assert.IsTrue(NpcVision.Contains(Vector3.zero,Quaternion.identity,new Vector3(0,0,5),12,90,70));
            Assert.IsFalse(NpcVision.Contains(Vector3.zero,Quaternion.identity,new Vector3(6,0,5),12,90,70));
            Assert.IsFalse(NpcVision.Contains(Vector3.zero,Quaternion.identity,new Vector3(0,6,5),12,90,70));
            Assert.IsFalse(NpcVision.Contains(Vector3.zero,Quaternion.identity,new Vector3(0,0,-5),12,90,70));
            Assert.IsTrue(NpcVision.Contains(Vector3.zero,Quaternion.Euler(0,90,0),new Vector3(5,0,0),12,90,70));
        }
        [Test]
        public void ActualWallBlocksSamplesAndTriggersDoNot()
        {
            var observer=new GameObject("observer"); var player=new GameObject("target");
            var wall=GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                observer.transform.position=new Vector3(300,20,300);
                var vision=observer.AddComponent<NpcVision>();
                player.transform.position=observer.transform.position+Vector3.forward*5;
                var target=player.AddComponent<StealthTarget>();
                wall.transform.position=observer.transform.position+new Vector3(0,1,2.5f);
                wall.transform.localScale=new Vector3(4,3,.4f);
                Physics.SyncTransforms();
                Assert.IsFalse(vision.CanSee(target));
                wall.GetComponent<Collider>().isTrigger=true; Physics.SyncTransforms();
                Assert.IsTrue(vision.CanSee(target));
                wall.GetComponent<Collider>().isTrigger=false;
                wall.transform.position+=Vector3.right*2; Physics.SyncTransforms();
                Assert.IsTrue(vision.CanSee(target),"An exposed shoulder is enough.");
                wall.transform.position=vision.Eye; wall.transform.localScale=Vector3.one;
                Physics.SyncTransforms();
                Assert.IsFalse(vision.CanSee(target),"Eyes inside a wall must not see through it.");
                Assert.That(vision.ClipRay(Vector3.forward),Is.EqualTo(vision.Eye));
            }
            finally { Object.DestroyImmediate(observer); Object.DestroyImmediate(player); Object.DestroyImmediate(wall); }
        }
        [Test]
        public void SituationalDisadvantageUsesSharedDiceAndClassData()
        {
            var state=new EquipmentState();
            var ordinary=state.Check(Characteristic.Dexterity,CheckContext.General,18,2,10,2,false);
            var exposed=state.Check(Characteristic.Dexterity,CheckContext.General,18,2,10,2,true);
            Assert.IsTrue(ordinary.Success); Assert.IsFalse(exposed.Success);
            Assert.That(exposed.Natural,Is.EqualTo(2));
            var strongman=UnityEditor.AssetDatabase.LoadAssetAtPath<ClassDefinition>("Assets/Game/Data/ItemMechanicsLab/Strongman.asset");
            var rogue=UnityEditor.AssetDatabase.LoadAssetAtPath<ClassDefinition>("Assets/Game/Data/ItemMechanicsLab/Rogue.asset");
            Assert.That(strongman.StealthModifier,Is.EqualTo(-2));
            Assert.That(rogue.StealthModifier,Is.EqualTo(2));
        }
    }
}
