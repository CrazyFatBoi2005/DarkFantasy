using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
 public static class MagicalGlyphR4MaterialBuilder
 {
  public static Material Face()=>Make(false);
  public static Material Sides()=>Make(true);
  static Material Make(bool side){
   var shader=Shader.Find("DarkFantasy/Magic Glyph R4");
   if(shader==null||ShaderUtil.ShaderHasError(shader))throw new System.Exception("Glyph shader missing or invalid");
   string path="Assets/Game/Art/WayfindingGlyphsR4/"+(side?"GlyphSides":"GlyphFace")+".mat";
   var m=AssetDatabase.LoadAssetAtPath<Material>(path);if(m==null){m=new Material(shader);AssetDatabase.CreateAsset(m,path);}m.shader=shader;
   m.SetColor("_BaseColor",side?new Color(.018f,.035f,.055f):new Color(.48f,.61f,.72f));
   m.SetColor("_EmissionColor",side?new Color(.002f,.006f,.01f):new Color(.035f,.075f,.11f));
   m.SetColor("_VeinColor",new Color(.68f,.82f,.90f));m.SetFloat("_VeinStrength",side?.08f:.35f);m.SetFloat("_ShimmerStrength",side?.03f:.14f);m.SetFloat("_CaptureTime",-1);m.SetFloat("_Roughness",.8f);EditorUtility.SetDirty(m);return m;
  }
 }
}
