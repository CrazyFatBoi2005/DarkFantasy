using System.Collections.Generic;
using DarkFantasy.Wardrobe;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class WardrobeTests
    {
        private readonly List<Object> cleanup = new();
        private GameObject Make(string name) { var o = new GameObject(name); cleanup.Add(o); return o; }
        private WardrobeItem Item(string slot)
        {
            var item = ScriptableObject.CreateInstance<WardrobeItem>(); cleanup.Add(item);
            item.SlotId = slot; item.Prefab = Make("Test accessory"); item.LocalScale = Vector3.one;
            return item;
        }
        private Transform Model(string slot)
        {
            var root = Make("Base").transform;
            var anchor = new GameObject("Anchor"); anchor.transform.SetParent(root,false);
            anchor.AddComponent<WardrobeSocket>().SlotId = slot;
            return root;
        }
        private CharacterWardrobe Wardrobe(Transform model)
        {
            var w = Make("Wardrobe").AddComponent<CharacterWardrobe>(); w.ModelRoot = model; return w;
        }
        [TearDown] public void Clear()
        {
            for (int i=cleanup.Count-1;i>=0;i--) if (cleanup[i] != null) Object.DestroyImmediate(cleanup[i]);
            cleanup.Clear();
        }
        [Test] public void SameSlotReplacementKeepsExactlyOneItem()
        {
            var model = Model("head"); var w=Wardrobe(model);
            Assert.That(w.Equip(Item("head")),Is.True);
            var old=w.GetEquippedInstance("head"); Assert.That(w.Equip(Item("head")),Is.True);
            Assert.That(old == null || !old.activeSelf,Is.True);
            var socket=model.GetComponentInChildren<WardrobeSocket>();
            Assert.That(socket.GetComponentsInChildren<Transform>().Length,Is.EqualTo(2));
        }
        [Test] public void MissingSlotDoesNotRemoveExistingOutfit()
        {
            var w=Wardrobe(Model("head")); w.Equip(Item("head")); var old=w.GetEquippedInstance("head");
            Assert.That(w.Equip(Item("foot")),Is.False); Assert.That(w.GetEquippedInstance("head"),Is.SameAs(old));
        }
        [Test] public void MissingPrefabDoesNotReplaceWorkingItem()
        {
            var w=Wardrobe(Model("head")); w.Equip(Item("head")); var old=w.GetEquippedInstance("head");
            var invalid=Item("head"); invalid.Prefab=null;
            Assert.That(w.Equip(invalid),Is.False); Assert.That(w.GetEquippedInstance("head"),Is.SameAs(old));
        }
        [Test] public void RebindMovesItemToCompletelyDifferentHierarchy()
        {
            var first=Model("head"); var w=Wardrobe(first); var item=Item("head"); w.Equip(item);
            var second=Model("head"); second.position=new Vector3(4,2,1);
            Assert.That(w.Rebind(second),Is.True); Assert.That(w.GetEquippedInstance("head").transform.IsChildOf(second),Is.True);
            Assert.That(first.GetComponentInChildren<WardrobeSocket>().transform.childCount,Is.Zero);
        }
        [Test] public void FailedRebindLeavesOldModelAndItemIntact()
        {
            var first=Model("head"); var w=Wardrobe(first); w.Equip(Item("head")); var old=w.GetEquippedInstance("head");
            Assert.That(w.Rebind(Model("foot")),Is.False);
            Assert.That(w.ModelRoot,Is.SameAs(first)); Assert.That(w.GetEquippedInstance("head"),Is.SameAs(old));
        }
        [Test] public void DuplicateSlotRejectsAmbiguousAttachment()
        {
            var model=Model("head"); var duplicate=new GameObject("Duplicate"); duplicate.transform.SetParent(model,false);
            duplicate.AddComponent<WardrobeSocket>().SlotId="head";
            Assert.That(Wardrobe(model).Equip(Item("head")),Is.False);
        }
        [Test] public void UnequipAndClearCleanUpAllAttachments()
        {
            var w=Wardrobe(Model("head")); w.Equip(Item("head")); Assert.That(w.Unequip("head"),Is.True);
            Assert.That(w.GetEquippedInstance("head"),Is.Null); w.Equip(Item("head")); w.UnequipAll();
            Assert.That(w.GetEquippedInstance("head"),Is.Null);
        }
        [Test] public void SceneReloadedWardrobeReplacesSavedItemWithoutDuplicates()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(DarkFantasy.EditorTools.WardrobeDemoSetup.ScenePath);
            try
            {
                var panel=Object.FindAnyObjectByType<DarkFantasy.WardrobeDemo.WardrobeDemoController>();
                var w=panel.ZombieWardrobe; var old=w.GetEquippedInstance("head");
                Assert.That(old,Is.Not.Null);
                var socket=old.transform.parent;
                Assert.That(w.Equip(panel.AlternateHat),Is.True);
                Assert.That(old == null || !old.activeSelf,Is.True);
                Assert.That(socket.childCount,Is.EqualTo(1));
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene); }
        }
        [Test] public void IntentionallyClearedOutfitDoesNotReappearAfterLoading()
        {
            var w=Wardrobe(Model("head")); w.InitialItems=new[]{Item("head")};
            w.Equip(w.InitialItems[0]); w.UnequipAll();
            string json=UnityEditor.EditorJsonUtility.ToJson(w);
            var restored=Make("Reloaded empty wardrobe").AddComponent<CharacterWardrobe>();
            UnityEditor.EditorJsonUtility.FromJsonOverwrite(json,restored);
            ((ISerializationCallbackReceiver)restored).OnAfterDeserialize();
            typeof(CharacterWardrobe).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(restored,null);
            Assert.That(restored.GetEquippedInstance("head"),Is.Null);
        }
        [Test] public void DestroyedOldModelCanBeReplacedWhileRetainingDefinitions()
        {
            var model=Model("head"); var w=Wardrobe(model); w.Equip(Item("head"));
            Object.DestroyImmediate(model.gameObject);
            var replacement=Model("head"); Assert.That(w.Rebind(replacement),Is.True);
            Assert.That(w.GetEquippedInstance("head"),Is.Not.Null);
        }
        [UnityEngine.TestTools.UnityTest]
        public System.Collections.IEnumerator SavedDemoCanSwapClearAndTransferInPlayMode()
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(DarkFantasy.EditorTools.WardrobeDemoSetup.ScenePath);
            yield return new UnityEngine.TestTools.EnterPlayMode();
            if (!Application.isPlaying) yield return new UnityEngine.TestTools.EnterPlayMode();
            yield return null;
            var panel=Object.FindAnyObjectByType<DarkFantasy.WardrobeDemo.WardrobeDemoController>();
            bool valid=panel!=null && panel.ZombieWardrobe.GetEquippedInstance("head")!=null;
            panel.ToggleHat(); yield return null;
            valid &= panel.ZombieWardrobe.GetEquippedInstance("head").name.Contains("Crown");
            panel.Transfer(); yield return null;
            valid &= panel.ZombieWardrobe.ModelRoot==panel.GenericWardrobe.ModelRoot;
            valid &= panel.ZombieWardrobe.GetEquippedInstance("left-foot")!=null;
            panel.Clear(); yield return null;
            valid &= panel.ZombieWardrobe.GetEquippedInstance("head")==null;
            panel.Restore(); yield return null;
            valid &= panel.ZombieWardrobe.ModelRoot!=panel.GenericWardrobe.ModelRoot;
            valid &= panel.ZombieWardrobe.GetEquippedInstance("waist")!=null;
            yield return new UnityEngine.TestTools.ExitPlayMode();
            UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
            Assert.That(valid,Is.True,"Demo controls must work after saving/loading and entering Play.");
        }
        [Test] public void HeadAccessoryInheritsShrinkingWithoutTouchingOtherSlots()
        {
            var model=Model("head"); var head=model.GetComponentInChildren<WardrobeSocket>().transform;
            var foot=new GameObject("Foot"); foot.transform.SetParent(model,false); foot.AddComponent<WardrobeSocket>().SlotId="left-foot";
            var w=Wardrobe(model); w.Equip(Item("head")); w.Equip(Item("left-foot"));
            head.localScale=Vector3.one*.0001f;
            Assert.That(w.GetEquippedInstance("head").transform.lossyScale.x,Is.LessThan(.001f));
            Assert.That(w.GetEquippedInstance("left-foot").transform.lossyScale.x,Is.EqualTo(1).Within(.001f));
        }
    }
}
