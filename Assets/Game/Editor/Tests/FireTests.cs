using DarkFantasy.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
 public sealed class FireTests
 {
  [Test] public void LoopWrapsAndNonLoopHoldsFinalFrame()
  {
   Assert.That(AnimatedBillboard.ResolveFrame(2,8,16,true),Is.EqualTo(0));
   Assert.That(AnimatedBillboard.ResolveFrame(2,8,16,false),Is.EqualTo(15));
   Assert.That(AnimatedBillboard.ResolveFrame(-1,8,16,true),Is.EqualTo(0));
  }
  [Test] public void CandleImpactRuleDoesNotExtinguishHeldOrStableSources()
  {
   Assert.That(LightSourceFuel.ShouldExtinguish(true,false,1,.35f),Is.True);
   Assert.That(LightSourceFuel.ShouldExtinguish(true,true,1,.35f),Is.False);
   Assert.That(LightSourceFuel.ShouldExtinguish(false,false,9,.35f),Is.False);
   Assert.That(LightSourceFuel.ShouldExtinguish(true,false,.1f,.35f),Is.False);
  }
  [Test] public void FuelCannotBecomeNegativeOrIncreaseWithNegativeTime()
  {
   Assert.That(LightSourceFuel.Consume(.1f,.2f),Is.Zero);
   Assert.That(LightSourceFuel.Consume(10,-1),Is.EqualTo(10));
  }
  [Test] public void FireIsTheBillboardNotASecondRendererComponent()
  {
   Assert.That(typeof(Fire).IsSubclassOf(typeof(AnimatedBillboard)),Is.True);
   var go=new GameObject("fire lifecycle test");
   try
   {
    var fire=go.AddComponent<Fire>();fire.Extinguish();Assert.That(fire.IsLit,Is.False);
    fire.Ignite();Assert.That(fire.IsLit,Is.True);
    Assert.That(go.GetComponents<AnimatedBillboard>().Length,Is.EqualTo(1));
   }
   finally {Object.DestroyImmediate(go);}
  }
  [Test] public void ProfileRemovalAndDisabledRefreshRestoreRenderer()
  {
   var go=new GameObject("billboard restoration");var p=ScriptableObject.CreateInstance<AnimatedBillboardProfile>();
   var renderer=go.AddComponent<MeshRenderer>();renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;renderer.receiveShadows=true;
   try
   {
    var b=go.AddComponent<AnimatedBillboard>();SetField(b,"profile",p);b.RefreshVisual();Assert.That(b.HasMaterial,Is.True);
    SetField(b,"profile",null);b.RefreshVisual();Assert.That(b.HasMaterial,Is.False);Assert.That(renderer.sharedMaterial,Is.Null);
    Assert.That(renderer.shadowCastingMode,Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.TwoSided));Assert.That(renderer.receiveShadows,Is.True);
    SetField(b,"profile",p);b.RefreshVisual();b.enabled=false;b.RefreshVisual();Assert.That(b.HasMaterial,Is.False);Assert.That(go.GetComponent<MeshFilter>().sharedMesh,Is.Null);
   } finally {Object.DestroyImmediate(go);Object.DestroyImmediate(p);}
  }
  [Test] public void ProfileEditsRefreshShaderAndCullingBounds()
  {
   var go=new GameObject("billboard profile edits");var p=ScriptableObject.CreateInstance<AnimatedBillboardProfile>();
   try
   {
    var b=go.AddComponent<AnimatedBillboard>();SetField(b,"profile",p);b.RefreshVisual();
    SetField(p,"size",new Vector2(2,4));b.SendMessage("Update");Assert.That(go.GetComponent<MeshFilter>().sharedMesh.bounds.size.x,Is.EqualTo(8));
    var shader=Shader.Find("Universal Render Pipeline/Unlit");Assert.That(shader,Is.Not.Null);SetField(p,"billboardShader",shader);b.RefreshVisual();Assert.That(go.GetComponent<MeshRenderer>().sharedMaterial.shader,Is.EqualTo(shader));
   }finally {Object.DestroyImmediate(go);Object.DestroyImmediate(p);}
  }
  [Test] public void EditorRestartUsesRenderingClock()
  {
   var go=new GameObject("billboard clock");var p=ScriptableObject.CreateInstance<AnimatedBillboardProfile>();
   try{var b=go.AddComponent<AnimatedBillboard>();SetField(b,"profile",p);b.RefreshVisual();b.RestartAnimation();float start=go.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_StartedAt");Assert.That(Mathf.Abs(Time.realtimeSinceStartup-start),Is.LessThan(.1f));}
   finally {Object.DestroyImmediate(go);Object.DestroyImmediate(p);}
  }
  [Test] public void PostProcessSwitchRestoresWorldRendererAndRegistry()
  {
   var go=new GameObject("billboard AB switch");var p=ScriptableObject.CreateInstance<AnimatedBillboardProfile>();
   try
   {
    var b=go.AddComponent<AnimatedBillboard>();SetField(b,"profile",p);b.RefreshVisual();var r=go.GetComponent<MeshRenderer>();Assert.That(r.forceRenderingOff,Is.False);
    SetField(p,"renderingMode",BillboardRenderingMode.AfterPostProcessing);b.RefreshVisual();Assert.That(r.forceRenderingOff,Is.True);
    SetField(p,"renderingMode",BillboardRenderingMode.WorldIntegrated);b.RefreshVisual();Assert.That(r.forceRenderingOff,Is.False);
    SetField(p,"renderingMode",BillboardRenderingMode.AfterPostProcessing);b.RefreshVisual();b.enabled=false;Assert.That(r.forceRenderingOff,Is.False);
    Assert.That(new System.Collections.Generic.List<AnimatedBillboard>(AnimatedBillboard.ActiveBillboards).Contains(b),Is.False);
   }finally {Object.DestroyImmediate(go);Object.DestroyImmediate(p);}
  }
  [Test] public void InspectionBillboardSnapshotSurvivesSourceCleanup()
  {
   var go=new GameObject("snapshot source");var p=ScriptableObject.CreateInstance<AnimatedBillboardProfile>();var owner=new GameObject("viewer");var parent=new GameObject("snapshot parent");
   try
   {
    var b=go.AddComponent<AnimatedBillboard>();SetField(b,"profile",p);b.RefreshVisual();
    var viewer=owner.AddComponent<DarkFantasy.Inspection.QuestSheetViewer>();
    typeof(DarkFantasy.Inspection.QuestSheetViewer).GetMethod("CopyVisual",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(viewer,new object[]{go.transform,parent.transform,true});
    var mesh=parent.GetComponentInChildren<MeshFilter>();var renderer=parent.GetComponentInChildren<MeshRenderer>();
    Assert.That(mesh.sharedMesh,Is.Not.SameAs(b.DrawMesh));Assert.That(renderer.sharedMaterial,Is.Not.SameAs(b.DrawMaterial));
    b.enabled=false;Assert.That(mesh.sharedMesh!=null,Is.True);Assert.That(renderer.sharedMaterial!=null,Is.True);
    viewer.CloseNow();Assert.That(mesh.sharedMesh==null,Is.True);Assert.That(renderer.sharedMaterial==null,Is.True);
   }finally {Object.DestroyImmediate(owner);Object.DestroyImmediate(parent);Object.DestroyImmediate(go);Object.DestroyImmediate(p);}
  }
  private static void SetField(object obj,string name,object value)
  { obj.GetType().GetField(name,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).SetValue(obj,value); }
 }
}
