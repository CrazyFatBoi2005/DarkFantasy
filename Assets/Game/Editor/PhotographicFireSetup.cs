using DarkFantasy.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
 public static class PhotographicFireSetup
 {
  private const string Folder="Assets/Game/Art/LightSources/";
  private static void Set(Object target,string name,Object value){var so=new SerializedObject(target);so.FindProperty(name).objectReferenceValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
  private static void Float(Object target,string name,float value){var so=new SerializedObject(target);so.FindProperty(name).floatValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
  private static void Bool(Object target,string name,bool value){var so=new SerializedObject(target);so.FindProperty(name).boolValue=value;so.ApplyModifiedPropertiesWithoutUndo();}
  private static AnimatedBillboardProfile Profile(string id)
  {
   string path=Folder+"Fire/"+id+"FireProfile.asset";
   var p=AssetDatabase.LoadAssetAtPath<AnimatedBillboardProfile>(path);if(p!=null){Set(p,"billboardShader",Shader.Find("DarkFantasy/Animated Photographic Billboard"));return p;}
   p=ScriptableObject.CreateInstance<AnimatedBillboardProfile>();AssetDatabase.CreateAsset(p,path);
   Set(p,"billboardShader",Shader.Find("DarkFantasy/Animated Photographic Billboard"));
   var so=new SerializedObject(p);so.FindProperty("atlas").objectReferenceValue=AssetDatabase.LoadAssetAtPath<Texture2D>(Folder+"Fire/"+(id=="Torch"?"Torch":"Candle")+"Flipbook.png");
   so.FindProperty("size").vector2Value=id=="Torch"?new Vector2(.14f,.20f):id=="RingLantern"?new Vector2(.065f,.09f):new Vector2(.035f,.055f);
   so.FindProperty("framesPerSecond").floatValue=id=="Torch"?14:10;
   so.FindProperty("fogStart").floatValue=id=="Torch"?3:2;so.FindProperty("fogEnd").floatValue=id=="Torch"?8:6;
   so.ApplyModifiedPropertiesWithoutUndo();return p;
  }
  private static void Configure(GameObject root,string id,AnimatedBillboardProfile p)
  {
   Transform body=id=="RingLantern"?root.transform.Find("Visual/BodySuspension"):root.transform;
   if(body==null)throw new System.InvalidOperationException("Lantern BodySuspension missing; preserve imported parts.");
   Transform flame=body.Find("PhotographicFire");bool fresh=flame==null;
   if(fresh){flame=new GameObject("PhotographicFire").transform;flame.SetParent(body,false);}
   // Positions are fitted to the existing meshes. The lantern wick sits inside the open body.
   if(fresh)
   {
    flame.localPosition=id=="RingLantern"?new Vector3(0,-.45f,0):id=="Candle"?new Vector3(.025f,.217f,0):new Vector3(0,.442f,0);
    flame.localScale=id=="RingLantern"?Vector3.one/.34f:Vector3.one;
   }
   Fire fire=flame.GetComponent<Fire>();bool newFire=fire==null;if(newFire)fire=flame.gameObject.AddComponent<Fire>();
   Set(fire,"profile",p);
   Light light=root.GetComponentInChildren<Light>(true);
   if(light==null){var go=new GameObject("FireLight");light=go.AddComponent<Light>();}
   light.transform.SetParent(flame,false);light.transform.localPosition=Vector3.zero;light.transform.localScale=Vector3.one;light.type=LightType.Point;light.shadows=LightShadows.None;light.name="FireLight";
   Set(fire,"sourceLight",light);
   if(newFire){Float(fire,"lightIntensity",id=="Candle"?1.2f:id=="RingLantern"?4:6);Float(fire,"lightRange",id=="Candle"?1.8f:id=="RingLantern"?3:3.5f);}
   var fuel=root.GetComponent<LightSourceFuel>();bool newFuel=fuel==null;if(newFuel)fuel=root.AddComponent<LightSourceFuel>();Set(fuel,"fire",fire);
   if(newFuel){Bool(fuel,"extinguishOnImpact",id=="Candle");Bool(fuel,"consumeFuel",id=="Torch");Float(fuel,"fuelSeconds",180);}
   fire.RefreshVisual();EditorUtility.SetDirty(root);
  }
  [MenuItem("Dark Fantasy/Light Sources/Configure Photographic Fire")]
  public static void ConfigureAll()
  {
   if(EditorApplication.isPlayingOrWillChangePlaymode)throw new System.InvalidOperationException("Do not change authored fire during Play.");
   if(SceneManager.GetActiveScene().isDirty)throw new System.InvalidOperationException("Scene has unsaved changes; preserve them before configuration.");
   foreach(string texture in new[]{"CandleFlipbook","TorchFlipbook"})
   {
    var importer=(TextureImporter)AssetImporter.GetAtPath(Folder+"Fire/"+texture+".png");
    importer.textureType=TextureImporterType.Default;importer.alphaSource=TextureImporterAlphaSource.FromInput;importer.alphaIsTransparency=true;
    importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.npotScale=TextureImporterNPOTScale.None;importer.maxTextureSize=2048;importer.SaveAndReimport();
   }
   foreach(string id in new[]{"Candle","RingLantern","Torch"})
   {
    var profile=Profile(id);AssetDatabase.SaveAssetIfDirty(profile);string path=Folder+id+"/"+id+"_Fitting.prefab";var prefab=PrefabUtility.LoadPrefabContents(path);
    try{Configure(prefab,id,profile);foreach(var f in prefab.GetComponentsInChildren<Fire>(true))f.SuspendGeneratedVisual();PrefabUtility.SaveAsPrefabAsset(prefab,path);}
    finally{PrefabUtility.UnloadPrefabContents(prefab);}
    foreach(var item in Object.FindObjectsByType<DarkFantasy.Items.HeldItem>(FindObjectsInactive.Include,FindObjectsSortMode.None))
    {
     if(item.gameObject.scene==SceneManager.GetActiveScene() && item.name==id+"_Fitting")Configure(item.gameObject,id,profile);
    }
   }
   var active=SceneManager.GetActiveScene();
   foreach(var f in Object.FindObjectsByType<Fire>(FindObjectsInactive.Include,FindObjectsSortMode.None))f.SuspendGeneratedVisual();
   EditorSceneManager.MarkSceneDirty(active);EditorSceneManager.SaveScene(active);
   foreach(var f in Object.FindObjectsByType<Fire>(FindObjectsInactive.Include,FindObjectsSortMode.None))f.RefreshVisual();
   Debug.Log("[DarkFantasy] Three existing light sources configured with photographic fire. Torch fuel 180s is provisional Inspector tuning.");
  }
 }
}
