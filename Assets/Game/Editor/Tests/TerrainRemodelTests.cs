using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DarkFantasy.EditorTools;
namespace DarkFantasy.EditorTests
{
 public sealed class TerrainRemodelTests
 {
  [Test] public void RutReliefHasBoundedTransverseGradient(){for(float x=-4;x<4;x+=.01f)Assert.Less(Mathf.Abs(TerrainRemodelPass.SmoothRutDepth(x+.001f)-TerrainRemodelPass.SmoothRutDepth(x))/.001f,.018f);Assert.AreEqual(.012f,TerrainRemodelPass.SmoothRutDepth(1.55f),.00001f);}
  [Test] public void SurfaceKeepsCriticalElevationsAndShaftOpen(){Assert.AreEqual(-6,TerrainRemodelPass.Height(0,-100));Assert.AreEqual(0,TerrainRemodelPass.Height(0,0));Assert.AreEqual(-1,TerrainRemodelPass.Height(20,60));Assert.IsFalse(TerrainRemodelPass.InSurface(0,90));Assert.IsTrue(TerrainRemodelPass.InSurface(-10,90));}
  [Test] public void BothRouteGradesRemainCartSafe(){foreach(bool foot in new[]{false,true})for(float z=-89;z< -34;z+=.25f){float x=foot?ForestApproachPass.FootRouteCentre(z):ForestApproachPass.RoadCentre(z);float a=TerrainRemodelPass.Height(x,z),b=TerrainRemodelPass.Height(x,z+.1f);Assert.Less(Mathf.Abs(a-b)/.1f,.17f);Assert.IsTrue(TerrainRemodelPass.InSurface(x,z));}}
  [Test] public void NightFarmHillGainsSixMetresAndKeepsBothPortalAndFreightLandings()
  {
   Assert.That(TerrainRemodelPass.HillHeight(0,-100.8f),Is.EqualTo(-6).Within(.001f));
   Assert.That(TerrainRemodelPass.HillHeight(0,0),Is.EqualTo(6).Within(.001f));
   Assert.That(TerrainRemodelPass.HillHeight(14,19),Is.EqualTo(6).Within(.001f));
   Assert.That(TerrainRemodelPass.HillHeight(20,60),Is.EqualTo(-1).Within(.001f));
   Assert.That(TerrainRemodelPass.HillHeight(10,89),Is.EqualTo(0).Within(.001f));
   Assert.IsFalse(TerrainRemodelPass.InHillSurface(0,90));
   Assert.IsTrue(TerrainRemodelPass.InHillSurface(-18,-185));
   Assert.IsFalse(TerrainRemodelPass.InHillSurface(5,-185));
  }
  [Test] public void NightHillApproachesRemainGradualAcrossCartTracksAndFootpath()
  {
   foreach (float lane in new[]{-1.6f,0,1.6f})
   for(float z=-99;z< -7;z+=.25f)
   {
    float x=TerrainRemodelPass.HillRoadCentre(z)+lane;
    Assert.IsTrue(TerrainRemodelPass.InHillSurface(x,z));
    Assert.Less(Mathf.Abs(TerrainRemodelPass.HillHeight(x,z+.05f)-TerrainRemodelPass.HillHeight(x,z))/.05f,.17f);
   }
   foreach(float lane in new[]{-.55f,0,.55f})
   for(float z=-89;z< -34;z+=.25f)
   {
    float x=ForestApproachPass.FootRouteCentre(z)+lane;
    Assert.IsTrue(TerrainRemodelPass.InHillSurface(x,z));
    Assert.Less(Mathf.Abs(TerrainRemodelPass.HillHeight(x,z+.05f)-TerrainRemodelPass.HillHeight(x,z))/.05f,.17f);
   }
   for(float z=20;z<67;z+=.25f)
    Assert.Less(Mathf.Abs(TerrainRemodelPass.HillHeight(0,z+.05f)-TerrainRemodelPass.HillHeight(0,z))/.05f,.18f);
  }
  [Test] public void NightTerrainColliderCoversHeadlandAndCrestWithoutCappingShaft()
  {
   var go=new GameObject("Terrain collider test");
   var geometry=TerrainRemodelPass.BuildGeometry(true);
   try
   {
    var collider=go.AddComponent<MeshCollider>();
    collider.sharedMesh=geometry.Mesh;
    Physics.SyncTransforms();
    foreach(var p in new[]{new Vector2(-18,-184),new Vector2(0,-99),new Vector2(0,-45),new Vector2(0,10),new Vector2(0,45),new Vector2(10,90)})
    {
     Assert.IsTrue(collider.Raycast(new Ray(new Vector3(p.x,20,p.y),Vector3.down),out var hit,35),p.ToString());
     Assert.That(hit.point.y,Is.EqualTo(TerrainRemodelPass.HillHeight(p.x,p.y)).Within(.1f),p.ToString());
    }
    Assert.IsFalse(collider.Raycast(new Ray(new Vector3(0,20,90),Vector3.down),out _,40));
   }
   finally { Object.DestroyImmediate(go); Object.DestroyImmediate(geometry.Mesh); }
  }
  [Test] public void TopAndCliffShareActualVertexIndicesAndFaceOutward()
  {
   var g=TerrainRemodelPass.BuildGeometry();try{var top=new HashSet<int>(g.TopIndices);int shared=0;foreach(int i in new HashSet<int>(g.CoastIndices))if(top.Contains(i))shared++;Assert.Greater(shared,1000);
    for(int i=0;i<g.TopIndices.Length;i+=3){var a=g.Vertices[g.TopIndices[i]];var b=g.Vertices[g.TopIndices[i+1]];var c=g.Vertices[g.TopIndices[i+2]];Assert.Greater(Vector3.Cross(b-a,c-a).y,0);Assert.IsFalse(TerrainRemodelPass.InShaft((a.x+b.x+c.x)/3,(a.z+b.z+c.z)/3));}
    int a0=g.CoastIndices[0],b0=g.CoastIndices[1],c0=g.CoastIndices[2];Assert.Greater(Vector3.Cross(g.Vertices[b0]-g.Vertices[a0],g.Vertices[c0]-g.Vertices[a0]).x,0);
   }finally{Object.DestroyImmediate(g.Mesh);}
  }
 }
}
