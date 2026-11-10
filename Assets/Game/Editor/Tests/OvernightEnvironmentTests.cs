using NUnit.Framework;
using UnityEngine;
using DarkFantasy.EditorTools;
namespace DarkFantasy.EditorTests
{
 public class OvernightEnvironmentTests
 {
  [Test] public void AggregatePinesAreTraversedNotTreatedAsOnePlant(){Assert.IsFalse(OvernightEnvironmentPass.IsPlantRoot("Pines"));Assert.IsTrue(OvernightEnvironmentPass.IsPlantRoot("Pine_1"));Assert.IsTrue(OvernightEnvironmentPass.IsPlantRoot("Forest Pine_2"));}
  [Test] public void HouseCrestAndRiverArePreserved(){Assert.AreEqual(0,OvernightEnvironmentPass.HeightOffset(0,0));Assert.AreEqual(-6,OvernightEnvironmentPass.HeightOffset(0,-100));Assert.AreEqual(-1,OvernightEnvironmentPass.HeightOffset(20,60));Assert.AreEqual(new Vector3(20,-30,-100),OvernightEnvironmentPass.Warp(new Vector3(20,-30,-100)));}
  [Test] public void BothRoutesStayClearAndGentle(){foreach(bool foot in new[]{false,true})for(float z=-89;z< -34;z+=.25f){float x=foot?ForestApproachPass.FootRouteCentre(z):ForestApproachPass.RoadCentre(z);Assert.IsFalse(OvernightEnvironmentPass.GrassAllowed(x,z));float a=OvernightEnvironmentPass.HeightOffset(x,z),b=OvernightEnvironmentPass.HeightOffset(x,z+.1f);Assert.Less(Mathf.Abs(b-a)/.1f,.13f);}}
  [Test] public void RestoreReturnsOriginalPoseAndCollision()
  {
   var original=new GameObject("original");var pass=new GameObject("pass");
   try { var collider=original.AddComponent<BoxCollider>();original.transform.position=new Vector3(2,0,-100);var state=pass.AddComponent<DarkFantasy.FranksConveyor.OvernightEnvironmentState>();state.Configure(new[]{new DarkFantasy.FranksConveyor.OvernightEnvironmentState.Pose{target=original.transform,position=original.transform.position,rotation=Quaternion.identity}},new DarkFantasy.FranksConveyor.OvernightEnvironmentState.Visibility[0],new[]{new DarkFantasy.FranksConveyor.OvernightEnvironmentState.Collision{target=collider,enabled=true}});original.transform.position=Vector3.down*6;collider.enabled=false;state.Restore();Assert.AreEqual(new Vector3(2,0,-100),original.transform.position);Assert.IsTrue(collider.enabled); }
   finally { Object.DestroyImmediate(original);Object.DestroyImmediate(pass); }
  }
  [Test] public void ForecourtGrassCoversSidesButKeepsCurvingRoad(){Assert.IsTrue(OvernightEnvironmentPass.GrassAllowed(-10,-25));Assert.IsTrue(OvernightEnvironmentPass.GrassAllowed(10,-25));Assert.IsFalse(OvernightEnvironmentPass.GrassAllowed(OvernightEnvironmentPass.ForecourtCentre(-25),-25));}
  [Test] public void WorkspacesAndExitStayUnplanted(){Assert.IsFalse(OvernightEnvironmentPass.GrassAllowed(20,65));Assert.IsFalse(OvernightEnvironmentPass.GrassAllowed(-20,55));Assert.IsFalse(OvernightEnvironmentPass.GrassAllowed(4.5f,-100.8f));}
 }
}
