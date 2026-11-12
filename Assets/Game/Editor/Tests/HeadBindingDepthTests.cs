using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering.Universal;
namespace DarkFantasy.EditorTests
{
 public class HeadBindingDepthTests
 {
  [TestCase(false)] [TestCase(true)]
  public void StrandsInFrontOfSkullSilhouetteRemainVisibleButBehindBoneAreHidden(bool rear)
  {
   var scene=EditorSceneManager.NewPreviewScene();var root=new GameObject("Thread depth regression");SceneManager.MoveGameObjectToScene(root,scene);
   var bone=new Material(Shader.Find("Universal Render Pipeline/Unlit"));bone.SetColor("_BaseColor",Color.black);
   var threads=new Material(Shader.Find("DarkFantasy/Head Binding Threads"));
   var rt=new RenderTexture(128,128,24);var pixels=new Texture2D(128,128,TextureFormat.RGB24,false);var old=RenderTexture.active;
   float palette=Shader.GetGlobalFloat("_DFWallStudyPalette"),grain=Shader.GetGlobalFloat("_DFWorldPixelGrain");
   try{
    Shader.SetGlobalFloat("_DFWallStudyPalette",0);Shader.SetGlobalFloat("_DFWorldPixelGrain",0);
    var cameraGo=new GameObject("Camera");cameraGo.transform.SetParent(root.transform,false);var camera=cameraGo.AddComponent<Camera>();camera.enabled=false;camera.scene=scene;camera.orthographic=true;camera.orthographicSize=.6f;
    camera.transform.position=Vector3.forward*(rear?3:-3);camera.transform.LookAt(Vector3.zero);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.targetTexture=rt;camera.GetUniversalAdditionalCameraData().requiresDepthTexture=true;camera.allowMSAA=false;
    var skull=GameObject.CreatePrimitive(PrimitiveType.Cube);skull.transform.SetParent(root.transform,false);var skullRenderer=skull.GetComponent<Renderer>();skullRenderer.sharedMaterial=bone;
    var lineGo=new GameObject("Thread");lineGo.transform.SetParent(root.transform,false);var line=lineGo.AddComponent<LineRenderer>();line.sharedMaterial=threads;line.positionCount=2;line.widthMultiplier=.06f;line.useWorldSpace=true;
    var props=new MaterialPropertyBlock();props.SetColor("_Tint",Color.cyan);props.SetFloat("_Glow",2);props.SetVector("_HeadBoundsMin",skullRenderer.bounds.min);props.SetVector("_HeadBoundsMax",skullRenderer.bounds.max);line.SetPropertyBlock(props);
    int Brightness(){camera.Render();RenderTexture.active=rt;pixels.ReadPixels(new Rect(0,0,128,128),0,0);pixels.Apply();int sum=0;foreach(var p in pixels.GetPixels32())sum+=p.r+p.g+p.b;return sum;}
    line.enabled=false;int baseline=Brightness();line.enabled=true;
    float z=rear?.6f:-.6f;line.SetPosition(0,new Vector3(0,-.35f,z));line.SetPosition(1,new Vector3(0,.35f,z));
    Assert.Greater(Brightness()-baseline,1000,"Head silhouette must not erase a strand in front of the bone");
    line.SetPosition(0,new Vector3(0,-.35f,-z));line.SetPosition(1,new Vector3(0,.35f,-z));
    Assert.AreEqual(baseline,Brightness(),"Actual bone depth must still occlude threads behind it");
   }finally{RenderTexture.active=old;Object.DestroyImmediate(root);EditorSceneManager.ClosePreviewScene(scene);Object.DestroyImmediate(bone);Object.DestroyImmediate(threads);Object.DestroyImmediate(pixels);rt.Release();Object.DestroyImmediate(rt);Shader.SetGlobalFloat("_DFWallStudyPalette",palette);Shader.SetGlobalFloat("_DFWorldPixelGrain",grain);}
  }
 }
}
