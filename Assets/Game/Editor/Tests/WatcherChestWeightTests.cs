using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class WatcherChestWeightTests
    {
        private readonly string[] bones={"Spine1","Spine2","RightShoulder","RightArm"};
        [Test] public void ChestKeepsSpineBlendButCannotFollowArm()
        {
            var source=new BoneWeight{boneIndex0=2,weight0=.5f,boneIndex1=3,weight1=.2f,boneIndex2=0,weight2=.2f,boneIndex3=1,weight3=.1f};
            var w=WatcherChestWeights.RemoveArmInfluence(source,bones,1);
            Assert.That(w.boneIndex0,Is.EqualTo(0));Assert.That(w.weight0,Is.EqualTo(2f/3).Within(.00001));
            Assert.That(w.boneIndex1,Is.EqualTo(1));Assert.That(w.weight1,Is.EqualTo(1f/3).Within(.00001));
            Assert.That(w.weight0+w.weight1+w.weight2+w.weight3,Is.EqualTo(1).Within(.00001));
            Assert.That(WatcherChestWeights.RemoveArmInfluence(w,bones,1),Is.EqualTo(w));
        }
        [Test] public void FullyShoulderWeightedRibFallsBackToChest()
        {
            var w=WatcherChestWeights.RemoveArmInfluence(new BoneWeight{boneIndex0=2,weight0=1},bones,1);
            Assert.That(w.boneIndex0,Is.EqualTo(1));Assert.That(w.weight0,Is.EqualTo(1));
        }
        [Test] public void UVSeamsJoinTorsoButDisconnectedArmIsExcluded()
        {
            var vertices=new[]{Vector3.zero,Vector3.right,Vector3.up,Vector3.up,Vector3.right,new Vector3(1,1,0),Vector3.one*3,Vector3.one*4,Vector3.one*5};
            var triangles=new[]{0,1,2,3,4,5,6,7,8};var weights=new BoneWeight[9];
            for(int i=0;i<9;i++) weights[i]=new BoneWeight{boneIndex0=i<3?1:2,weight0=1};
            var mask=WatcherChestWeights.FindTorsoVertices(vertices,triangles,weights,bones);
            for(int i=0;i<6;i++) Assert.That(mask[i],Is.True);
            for(int i=6;i<9;i++) Assert.That(mask[i],Is.False);
        }
    }
}
