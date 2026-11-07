using DarkFantasy.Items;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public sealed class GripDisplayAnchorTests
    {
        [Test]
        public void InverseChainMatchesDisplayWithRotatedScaledItemAndOffsetSocket()
        {
            var target = new Vector3(.4f, 1.6f, .3f);
            var socketRotation = Quaternion.Euler(35, 70, -20);
            var wristRotation = Quaternion.Euler(-15, 45, 80);
            var socketOffset = new Vector3(.015f, .02f, -.01f);
            var itemPoint = new Vector3(.02f, .35f, -.05f);
            var displayInSocket = Vector3.Scale(new Vector3(1.2f, .8f, 1.1f),
                new Vector3(-.1f, .05f, .08f) + Quaternion.Euler(60, -30, 15) * Vector3.Scale(itemPoint, new Vector3(.7f, 1.3f, .9f)));
            var wrist = ItemCarryPose.SolveDisplayWrist(target, socketRotation, displayInSocket, wristRotation, socketOffset);
            Assert.That(Vector3.Distance(wrist + wristRotation * socketOffset + socketRotation * displayInSocket, target), Is.LessThan(.000001f));
        }
        [Test]
        public void CaptureAndSaveDisplayLeavesAuthoredGripUntouched()
        {
            var p = ScriptableObject.CreateInstance<GripPoseProfile>();
            var copy = ScriptableObject.CreateInstance<GripPoseProfile>();
            try
            {
                p.SetItemPose(new Vector3(.1f,.2f,.3f), new Vector3(15,30,40));
                p.SetFinger(12,new Vector3(-30,25,60));
                var position = p.ItemPosition; var rotation = p.ItemRotation; var finger = p.GetFinger(12);
                p.CaptureDisplay(new Vector3(.02f,.3f,-.04f),Quaternion.Euler(25,-80,50));
                p.SetDisplayTrim(new Vector3(-.02f,.03f,.01f));
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(p),copy);
                Assert.That(copy.DisplayAnchorEnabled,Is.True);
                Assert.That(copy.DisplayPoint,Is.EqualTo(p.DisplayPoint));
                Assert.That(copy.DisplayTrim,Is.EqualTo(p.DisplayTrim));
                Assert.That(Quaternion.Angle(copy.DisplaySocketRotation,p.DisplaySocketRotation),Is.LessThan(.01f));
                Assert.That(copy.ItemPosition,Is.EqualTo(position));
                Assert.That(copy.ItemRotation,Is.EqualTo(rotation));
                Assert.That(copy.GetFinger(12),Is.EqualTo(finger));
            }
            finally {Object.DestroyImmediate(p);Object.DestroyImmediate(copy);}
        }
    }
}
