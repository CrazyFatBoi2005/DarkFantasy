using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools {
 [InitializeOnLoad] public static class PortalRestorationR4 {
  const string Out="output/portal-restoration-r4";const string Art="Assets/Game/Art/PortalArrival";
  static PortalRestorationR4(){EditorApplication.update+=Poll;}
  static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Out+"/apply.request"))return;File.Delete(Out+"/apply.request");try{Apply();if(File.Exists(Out+"/error.txt"))File.Move(Out+"/error.txt",Out+"/historical-preflight-error-"+DateTime.Now.ToString("HHmmss")+".txt");}catch(Exception e){File.WriteAllText(Out+"/error.txt",e.ToString());}}
  public static Material StoneMaterial(){
   var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/PortalStoneSurfaceR4.png");if(texture==null)throw new Exception("Authored ash stone texture missing");
   var importer=(TextureImporter)AssetImporter.GetAtPath(Art+"/PortalStoneSurfaceR4.png");if(importer.wrapMode!=TextureWrapMode.Repeat||importer.anisoLevel!=8){importer.wrapMode=TextureWrapMode.Repeat;importer.anisoLevel=8;importer.mipmapEnabled=true;importer.SaveAndReimport();}
   var mat=AssetDatabase.LoadAssetAtPath<Material>(Art+"/PortalStoneR4.mat");if(mat==null){mat=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(mat,Art+"/PortalStoneR4.mat");}
   mat.SetTexture("_BaseMap",texture);mat.SetTextureScale("_BaseMap",Vector2.one*3.5f);mat.SetColor("_BaseColor",new Color(.9f,.9f,.88f));mat.SetFloat("_Smoothness",.12f);mat.SetFloat("_Metallic",0);EditorUtility.SetDirty(mat);return mat;
  }
  static void TrimEmbeddedFloor(Transform arch){
   var report=new System.Collections.Generic.List<string>();foreach(var filter in arch.GetComponentsInChildren<MeshFilter>()){
    var collider=filter.GetComponent<MeshCollider>();var source=collider!=null?collider.sharedMesh:filter.sharedMesh;var vertices=source.vertices;var triangles=source.triangles;var kept=new System.Collections.Generic.List<int>();int removed=0;var floorIndices=new System.Collections.Generic.List<int>();
    for(int i=0;i<triangles.Length;i+=3){var a=filter.transform.TransformPoint(vertices[triangles[i]]);var b=filter.transform.TransformPoint(vertices[triangles[i+1]]);var c=filter.transform.TransformPoint(vertices[triangles[i+2]]);var centre=(a+b+c)/3;var normal=Vector3.Cross(b-a,c-a).normalized;
     bool floor=Mathf.Max(a.y,Mathf.Max(b.y,c.y))<.15f&&centre.y<.09f&&Mathf.Abs(normal.y)>.7f;
     if(floor){removed++;floorIndices.Add(triangles[i]);floorIndices.Add(triangles[i+1]);floorIndices.Add(triangles[i+2]);}else{kept.Add(triangles[i]);kept.Add(triangles[i+1]);kept.Add(triangles[i+2]);}}
    var clone=UnityEngine.Object.Instantiate(source);clone.name="Portal stone render without embedded floor";clone.triangles=kept.ToArray();
    var floors=UnityEngine.Object.Instantiate(source);floors.triangles=floorIndices.ToArray();var clipped=GroundSurfacePartition.SubtractXZ(floors,filter.transform.localToWorldMatrix,new[]{new Rect(-2.8f,-103,5.6f,4)});var combined=new Mesh();combined.CombineMeshes(new[]{new CombineInstance{mesh=clone,transform=Matrix4x4.identity},new CombineInstance{mesh=clipped,transform=Matrix4x4.identity}},true,true);UnityEngine.Object.DestroyImmediate(clone);UnityEngine.Object.DestroyImmediate(floors);UnityEngine.Object.DestroyImmediate(clipped);clone=combined;clone.RecalculateBounds();string path=Art+"/PortalStoneRenderR4.asset";var asset=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(asset==null){AssetDatabase.CreateAsset(clone,path);asset=clone;}else{asset.Clear();asset.vertices=clone.vertices;asset.normals=clone.normals;asset.uv=clone.uv;asset.triangles=clone.triangles;asset.RecalculateBounds();EditorUtility.SetDirty(asset);UnityEngine.Object.DestroyImmediate(clone);}
    Undo.RecordObject(filter,"Remove embedded floor from render mesh");filter.sharedMesh=asset;PrefabUtility.RecordPrefabInstancePropertyModifications(filter);report.Add("Original="+(triangles.Length/3)+" removed="+removed+" final="+(asset.triangles.Length/3)+" colliderSame="+(collider!=null&&collider.sharedMesh==source)+" selection horizontal maxY<.15, centroidY<.09, absnormalY>.7 then exact XZ rectangle subtraction x[-2.8,2.8],z[-103,-99]");
   }File.WriteAllLines(Out+"/floor-trim.txt",report);
  }
  static void BuildReturn(Transform parent){
   var old=parent.Find("Stone aperture return | R4");if(old!=null)Undo.DestroyObjectImmediate(old.gameObject);
   var inner=new System.Collections.Generic.List<Vector2>{new Vector2(-2.75f,0),new Vector2(-2.75f,3.1f)};
   var outer=new System.Collections.Generic.List<Vector2>{new Vector2(-4.4f,0),new Vector2(-4.4f,4.704f)};
   for(int i=1;i<=24;i++){float angle=Mathf.PI*(1-i/24f);inner.Add(new Vector2(Mathf.Cos(angle)*2.75f,3.1f+Mathf.Sin(angle)*2));float ox=Mathf.Cos(angle)*4.4f;outer.Add(new Vector2(ox,6.2f-.34f*Mathf.Abs(ox)));}
   inner.Add(new Vector2(2.75f,0));outer.Add(new Vector2(4.4f,0));
   var v=new System.Collections.Generic.List<Vector3>();var uv=new System.Collections.Generic.List<Vector2>();var t=new System.Collections.Generic.List<int>();
   Action<Vector3,Vector3,Vector3,Vector3,Vector3> quad=(a,b,c,d,n)=>{int k=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{new Vector2(a.x,a.y)*.14f,new Vector2(b.x,b.y)*.14f,new Vector2(c.x,c.y)*.14f,new Vector2(d.x,d.y)*.14f});if(Mathf.Abs(n.z)<.5f){float u=Vector3.Distance(a,b)*.14f,w=Vector3.Distance(b,c)*.14f;uv[k]=Vector2.zero;uv[k+1]=new Vector2(u,0);uv[k+2]=new Vector2(u,w);uv[k+3]=new Vector2(0,w);}bool flip=Vector3.Dot(Vector3.Cross(b-a,c-a),n)<0;t.AddRange(flip?new[]{k,k+2,k+1,k,k+3,k+2}:new[]{k,k+1,k+2,k,k+2,k+3});};
   for(int i=0;i<inner.Count-1;i++){var a=inner[i];var b=inner[i+1];var c=outer[i+1];var d=outer[i];
    Vector3 af=new Vector3(a.x,a.y,.45f),bf=new Vector3(b.x,b.y,.45f),cf=new Vector3(c.x,c.y,.45f),df=new Vector3(d.x,d.y,.45f);var off=Vector3.forward*.9f;
    quad(af,bf,cf,df,Vector3.forward);quad(af-off,df-off,cf-off,bf-off,Vector3.back);
    var tangent=b-a;var inward=new Vector3(tangent.y,-tangent.x,0);quad(af,af-off,bf-off,bf,inward);quad(df,cf,cf-off,df-off,-inward);
   }
   var mesh=new Mesh{name="Conforming stone arch return"};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();string path=Art+"/PortalReturnR4.asset";var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(existing==null){AssetDatabase.CreateAsset(mesh,path);existing=mesh;}else{existing.Clear();existing.vertices=mesh.vertices;existing.normals=mesh.normals;existing.uv=mesh.uv;existing.triangles=mesh.triangles;existing.RecalculateBounds();EditorUtility.SetDirty(existing);UnityEngine.Object.DestroyImmediate(mesh);}
   var go=new GameObject("Stone aperture return | R4",typeof(MeshFilter),typeof(MeshRenderer));go.transform.SetParent(parent,false);go.transform.position=new Vector3(0,0,-100.8f);go.GetComponent<MeshFilter>().sharedMesh=existing;go.GetComponent<MeshRenderer>().sharedMaterial=StoneMaterial();Undo.RegisterCreatedObjectUndo(go,"Close asymmetric portal return");
  }
  static void CaptureDepth(){
   var go=new GameObject("Portal depth verification camera");var blocker=GameObject.CreatePrimitive(PrimitiveType.Cube);var material=new Material(Shader.Find("Universal Render Pipeline/Lit"));try{
    blocker.GetComponent<Renderer>().sharedMaterial=material;blocker.transform.localScale=new Vector3(.7f,1.6f,.4f);var camera=go.AddComponent<Camera>();camera.fieldOfView=58;camera.nearClipPlane=.05f;camera.farClipPlane=250;camera.transform.position=new Vector3(0,2.2f,-92);camera.transform.LookAt(new Vector3(0,2.7f,-101));
    blocker.transform.position=new Vector3(1.2f,2,-97);MagicalSignR4Review.Render(camera,Out+"/depth-foreground.png",1280,800,false);blocker.transform.position=new Vector3(1.2f,2,-100.7f);MagicalSignR4Review.Render(camera,Out+"/depth-intersection.png",1280,800,false);
    File.WriteAllLines(Out+"/actor-materials.txt",UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.GetComponentInParent<DarkFantasy.Locomotion.PlayerZombieMover>()!=null).SelectMany(r=>r.sharedMaterials.Where(m=>m!=null).Select(m=>r.name+" shader="+m.shader.name+" queue="+m.renderQueue+" ZWrite="+(m.HasProperty("_ZWrite")?m.GetFloat("_ZWrite"):-1))));
   }finally{UnityEngine.Object.DestroyImmediate(go);UnityEngine.Object.DestroyImmediate(blocker);UnityEngine.Object.DestroyImmediate(material);}
  }
  public static void Apply(){
   Directory.CreateDirectory(Out);var scene=SceneManager.GetActiveScene();if(scene.path!="Assets/Game/Scenes/FranksConveyor.unity"||scene.isDirty)throw new Exception("Need saved FranksConveyor");
   var root=scene.GetRootGameObjects().Single(g=>g.name=="Portal arrival | art pass");var arch=root.transform.Find("Stone portal | Meshy R3 corrected");var old=root.transform.Find("Public portal membrane");if(arch==null||old==null)throw new Exception("Portal contracts missing");
   var prior=root.transform.Find("Portal R4 volume");var volume=PortalVolumeR4Builder.Build(root.transform,5.6f,5.1f,3.1f,.7f);volume.name="Portal R4 volume";volume.transform.position=new Vector3(0,0,-100.8f);BuildReturn(root.transform);
   if(prior!=null)Undo.DestroyObjectImmediate(prior.gameObject);Undo.RegisterCreatedObjectUndo(volume,"Restore portal volume");
   TrimEmbeddedFloor(arch);
   foreach(var spill in root.GetComponentsInChildren<Light>())if(spill.name=="Curtain stone spill"){Undo.RecordObject(spill,"Localized portal spill");Undo.RecordObject(spill.transform,"Localized portal spill position");spill.transform.position=new Vector3(Mathf.Sign(spill.transform.position.x)*2.1f,3,-99.5f);spill.intensity=6;spill.range=5.2f;}
   foreach(var r in arch.GetComponentsInChildren<Renderer>()){Undo.RecordObject(r,"Restore ash stone material");r.sharedMaterial=StoneMaterial();PrefabUtility.RecordPrefabInstancePropertyModifications(r);}
   foreach(Transform t in root.transform)if(t.name.StartsWith("Stone roof coping")){Undo.RecordObject(t.gameObject,"Remove added roof silhouette");t.gameObject.SetActive(false);}
   Undo.RecordObject(old.gameObject,"Replace flat portal membrane");old.gameObject.SetActive(false);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
   GroundSurfaceAudit.Run();CaptureDepth();foreach(var name in new[]{"portal-front.png","portal-front-224.png","portal-gameview-224.png"})File.Copy("output/ground-overlap-audit/"+name,Out+"/"+name,true);
   var reports=volume.GetComponentsInChildren<Renderer>().Select(r=>r.name+" shader="+r.sharedMaterial.shader.name+" errors="+ShaderUtil.ShaderHasError(r.sharedMaterial.shader));File.WriteAllLines(Out+"/validation.txt",reports.Concat(new[]{"Portal render floor triangles trimmed (see floor-trim.txt); original MeshCollider retained; two added roof coping objects disabled; local ashstone/spill only, no palette/global changes."}));
  }
 }
}
