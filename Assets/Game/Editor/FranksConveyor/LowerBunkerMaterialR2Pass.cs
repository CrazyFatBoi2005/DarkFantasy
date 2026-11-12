using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools {
[InitializeOnLoad] public static class LowerBunkerMaterialR2Pass {
const string D="output/franks-lower-r2", A="Assets/Game/Art/LowerBunkerR2";
static LowerBunkerMaterialR2Pass(){EditorApplication.update+=Tick;}
static void Tick(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;foreach(var cmd in new[]{"inspect","materials","architecture","dressing","rooms","lighting","lampfix"}) {var req=D+"/"+cmd+".request";if(!File.Exists(req))continue;File.Delete(req);try{if(cmd=="inspect")Inspect();else if(cmd=="materials")Apply();else if(cmd=="lighting")LightPass();else if(cmd=="lampfix")LampFix();else {var type=typeof(LowerBunkerMaterialR2Pass).Assembly.GetType("DarkFantasy.EditorTools.LowerBunker"+((cmd=="architecture"||cmd=="rooms")?"Architecture":"Dressing")+"R2Pass");if(type==null)throw new Exception("Pass not compiled");type.GetMethod(cmd=="rooms"?"FinishRooms":"Apply").Invoke(null,null);var scene=SceneManager.GetActiveScene();if(scene.isDirty)EditorSceneManager.SaveScene(scene);}File.WriteAllText(D+"/"+cmd+"-done.txt",DateTime.UtcNow.ToString("O"));}catch(Exception e){File.WriteAllText(D+"/"+cmd+"-error.txt",e.ToString());Debug.LogException(e);}return;}}

public static void LampFix(){var s=SceneManager.GetActiveScene();var root=s.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName);foreach(var t in root.GetComponentsInChildren<Transform>(true))if(t.name=="One booth work light"||t.name=="One booth work light | iron lantern"){Undo.RecordObject(t,"Clear inspection sightline");t.position+=Vector3.left*2.1f;}EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);}
public static void LightPass(){
var s=SceneManager.GetActiveScene();if(s.name!="FranksConveyor")throw new Exception("Wrong scene");
var root=s.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName);
if(root.transform.Find("11 | R2 local task lighting"))throw new Exception("Already applied");
var group=new GameObject("11 | R2 local task lighting");group.transform.SetParent(root.transform,false);
var iron=root.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).First(m=>m&&m.name.ToLower().Contains("iron"));
var glow=new Material(Shader.Find("Universal Render Pipeline/Lit"));glow.name="TaskLampR2";glow.SetColor("_BaseColor",new Color(.8f,.48f,.18f));glow.EnableKeyword("_EMISSION");glow.SetColor("_EmissionColor",new Color(1,.48f,.13f)*2);AssetDatabase.CreateAsset(glow,A+"/TaskLampR2.mat");
float[] xs={-8.9f,-1.7f,5.5f,12.7f,19.9f};
for(int i=0;i<5;i++){AddLamp(group.transform,"Lower pen task lamp "+i,new Vector3(xs[i],2.5f,27.1f),6.8f,4.2f,iron,glow);}
foreach(float x in new[]{-5.3f,9.1f,23f})AddLamp(group.transform,"Upper vault lamp",new Vector3(x,5.7f,27.1f),8,3.2f,iron,glow);
AddLamp(group.transform,"Water edge lamp",new Vector3(25f,.7f,35f),6,2.1f,iron,glow);
AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);
File.WriteAllText(D+"/lighting-audit.txt","Nine local physical task lamps; global exposure, palette and surface unchanged; no added colliders.");
}
static void AddLamp(Transform parent,string name,Vector3 pos,float range,float power,Material iron,Material glow){
var g=new GameObject(name);g.transform.SetParent(parent,false);g.transform.localPosition=pos;
var l=g.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(1,.72f,.45f);l.intensity=power;l.range=range;l.shadows=LightShadows.None;
for(int i=0;i<3;i++){var b=GameObject.CreatePrimitive(PrimitiveType.Cube);b.name=i==1?"Amber lamp glass":"Black iron hood";UnityEngine.Object.DestroyImmediate(b.GetComponent<Collider>());b.transform.SetParent(g.transform,false);b.transform.localPosition=new Vector3(0,(i-1)*.15f,0);b.transform.localScale=i==1?new Vector3(.14f,.23f,.14f):new Vector3(.27f,.07f,.27f);b.GetComponent<Renderer>().sharedMaterial=i==1?glow:iron;}
}
public static void Inspect(){var s=SceneManager.GetActiveScene();var rows=new List<string>{"dirty="+s.isDirty};foreach(var r in s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)))if(r.name.Contains("shutter")||r.name.Contains("cage |")||r.name.Contains("inspection sill")||r.name.Contains("inspection lintel"))rows.Add(r.name+" active="+r.gameObject.activeInHierarchy+" bounds="+r.bounds+" pose="+r.transform.position.ToString("F3")+" scale="+r.transform.lossyScale.ToString("F3"));File.WriteAllLines(D+"/inspect.txt",rows);}
public static void Apply(){var s=SceneManager.GetActiveScene();if(s.name!="FranksConveyor"||s.isDirty)throw new Exception("Saved FranksConveyor required");var root=s.GetRootGameObjects().Single(g=>g.name==LowerBunkerPass.RootName);Directory.CreateDirectory(D);if(!File.Exists(D+"/before-r2.unity"))File.Copy(s.path,D+"/before-r2.unity");
var imp=(TextureImporter)AssetImporter.GetAtPath(A+"/HewnStone.png");imp.textureType=TextureImporterType.Default;imp.sRGBTexture=true;imp.maxTextureSize=128;imp.filterMode=FilterMode.Point;imp.wrapMode=TextureWrapMode.Repeat;imp.mipmapEnabled=true;imp.textureCompression=TextureImporterCompression.Uncompressed;imp.SaveAndReimport();var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(A+"/HewnStone.png");
var cache=new Dictionary<Material,Material>();int count=0;
foreach(var r in root.GetComponentsInChildren<Renderer>(true)){var mats=r.sharedMaterials;bool changed=false;for(int i=0;i<mats.Length;i++){var m=mats[i];if(!m || !(m.name=="WetStone"||m.name=="DeepStone"))continue;if(!cache.TryGetValue(m,out var n)){string path=A+"/"+m.name+"R2.mat";n=AssetDatabase.LoadAssetAtPath<Material>(path);if(!n){n=new Material(m);AssetDatabase.CreateAsset(n,path);}n.name=m.name+"R2";n.SetTexture("_BaseMap",tex);n.SetTextureScale("_BaseMap",Vector2.one);n.SetColor("_BaseColor",m.name=="WetStone"?new Color(.85f,.83f,.83f):new Color(.51f,.50f,.52f));n.SetFloat("_Smoothness",.04f);n.SetFloat("_Metallic",0);n.DisableKeyword("_NORMALMAP");n.SetTexture("_BumpMap",null);EditorUtility.SetDirty(n);cache[m]=n;}mats[i]=n;changed=true;}if(changed){Undo.RecordObject(r,"Local bunker material R2");r.sharedMaterials=mats;count++;}}
AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(s);EditorSceneManager.SaveScene(s);File.WriteAllText(D+"/materials-audit.txt",$"{count} renderers assigned local stone clones. 128px point-filter hand-painted texture, no global palette/exposure or surface materials altered.");}
}}
