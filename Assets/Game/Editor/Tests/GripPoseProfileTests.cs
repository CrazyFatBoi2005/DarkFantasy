using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;

namespace DarkFantasy.EditorTests
{
    public sealed class GripPoseProfileTests
    {
        [Test]
        public void DraftFingerAndPlacementChangesDoNotMutateSource()
        {
            var source=ScriptableObject.CreateInstance<GripPoseProfile>();
            source.SetFinger(14,new Vector3(20,30,40));
            var draft=Object.Instantiate(source);
            try
            {
                draft.SetFinger(14,new Vector3(-50,10,15)); draft.SetItemPose(Vector3.right,Vector3.up*90);
                Assert.That(source.GetFinger(14),Is.EqualTo(new Vector3(20,30,40)));
                Assert.That(source.ItemPosition,Is.EqualTo(Vector3.zero));
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(draft),source);
                Assert.That(source.GetFinger(14),Is.EqualTo(draft.GetFinger(14)));
                Assert.That(source.ItemPosition,Is.EqualTo(Vector3.right));
            }
            finally {Object.DestroyImmediate(draft);Object.DestroyImmediate(source);}
        }
        [Test]
        public void AuthoredPoseSurvivesReleaseAndReequipWithoutChangingScale()
        {
            var socket=new GameObject("socket");var prop=new GameObject("prop");var profile=ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                var item=prop.AddComponent<HeldItem>();prop.transform.localScale=Vector3.one*.75f;
                profile.SetItemPose(new Vector3(.01f,-.1f,.04f),new Vector3(15,70,-25)); item.SetGripProfile(profile);
                item.AttachTo(socket.transform); AssertPose(item,profile);
                item.Release(Vector3.zero); profile.SetItemPose(Vector3.up*.2f,Vector3.right*40);item.RefreshAuthoredGrip();
                Assert.That(prop.transform.parent,Is.Null);
                item.AttachTo(socket.transform);AssertPose(item,profile);
                Assert.That(Vector3.Distance(prop.transform.localScale,Vector3.one*.75f),Is.LessThan(.00001f));
                item.Release(Vector3.zero);item.SetGripProfile(null);item.AttachTo(socket.transform);
                Assert.That(prop.transform.localPosition.sqrMagnitude,Is.LessThan(.000001f));
            }
            finally {Object.DestroyImmediate(prop);Object.DestroyImmediate(socket);Object.DestroyImmediate(profile);}
        }
        [Test]
        public void SavedProfileReloadsAllFingerJointsAndTiming()
        {
            const string path="Assets/GripProfileTestTemporary.asset";
            var profile=ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                for(int i=0;i<15;i++)profile.SetFinger(i,new Vector3(i,-i,i*2));
                profile.SetTiming(.4f,.3f);AssetDatabase.CreateAsset(profile,path);AssetDatabase.SaveAssetIfDirty(profile);
                Resources.UnloadAsset(profile); profile=null;
                var loaded=AssetDatabase.LoadAssetAtPath<GripPoseProfile>(path);
                Assert.That(loaded.AuthoredFingers,Is.True);
                for(int i=0;i<15;i++)Assert.That(loaded.GetFinger(i),Is.EqualTo(new Vector3(i,-i,i*2)));
                Assert.That(loaded.CloseSeconds,Is.EqualTo(.4f));Assert.That(loaded.OpenSeconds,Is.EqualTo(.3f));
            }
            finally {AssetDatabase.DeleteAsset(path);if(profile)Object.DestroyImmediate(profile);}
        }
        [Test]
        public void AuthoredFingersUpdateLiveAndReleaseRestoresUnderlyingPose()
        {
            var root = new GameObject("Grip lifecycle fixture");
            var profile = ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                var model = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Watcher/WatcherPlayer.fbx"),root.transform);
                var animator = model.GetComponent<Animator>();
                var finger = animator.GetBoneTransform(HumanBodyBones.RightIndexProximal);
                var rest = finger.localRotation;
                var socket = new GameObject("ItemSocket_R").transform;
                socket.SetParent(animator.GetBoneTransform(HumanBodyBones.RightHand),false);
                var hands = root.AddComponent<ItemHands>();
                var so = new SerializedObject(hands);so.FindProperty("rightSocket").objectReferenceValue=socket;so.ApplyModifiedPropertiesWithoutUndo();
                var itemObject = new GameObject("profiled prop");itemObject.transform.SetParent(root.transform);
                var item = itemObject.AddComponent<HeldItem>();
                profile.SetFinger(0,new Vector3(10,20,30));item.SetGripProfile(profile);item.AttachTo(socket);
                var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
                typeof(ItemHands).GetField("held",flags).SetValue(hands,item);
                var grasp=root.GetComponent<HeldItemGrasp>();if (!grasp) grasp=root.AddComponent<HeldItemGrasp>();
                typeof(HeldItemGrasp).GetMethod("Awake",flags).Invoke(grasp,null);
                grasp.Tick(1);
                Assert.That(Quaternion.Angle(finger.localRotation,Quaternion.Euler(10,20,30)),Is.LessThan(.01f));
                profile.SetFinger(0,new Vector3(-15,25,5));grasp.Tick(1);
                Assert.That(Quaternion.Angle(finger.localRotation,Quaternion.Euler(-15,25,5)),Is.LessThan(.01f));
                item.Release(Vector3.zero);itemObject.transform.SetParent(root.transform);
                typeof(ItemHands).GetField("held",flags).SetValue(hands,null);grasp.Tick(1);
                Assert.That(Quaternion.Angle(finger.localRotation,rest),Is.LessThan(.01f));
                item.SetGripProfile(null);item.AttachTo(socket);
                typeof(ItemHands).GetField("held",flags).SetValue(hands,item);grasp.Tick(1);
                Assert.That(Quaternion.Angle(finger.localRotation,Quaternion.Euler(-15,25,5)),Is.GreaterThan(1));
            }
            finally {Object.DestroyImmediate(root);Object.DestroyImmediate(profile);}
        }
        private static void AssertPose(HeldItem item,GripPoseProfile profile)
        {
            Assert.That(Vector3.Distance(item.transform.localPosition,profile.ItemPosition),Is.LessThan(.000001f));
            Assert.That(Quaternion.Angle(item.transform.localRotation,profile.ItemRotation),Is.LessThan(.01f));
        }
    }
}
