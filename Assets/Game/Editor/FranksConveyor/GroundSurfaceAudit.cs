using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools {
 [InitializeOnLoad] public static class GroundSurfaceAudit {
  const string Dir="output/ground-overlap-audit";
  static GroundSurfaceAudit(){EditorApplication.update+=Poll;}
  static void Poll(){if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode||!File.Exists(Dir+"/audit.request"))return;File.Delete(Dir+"/audit.request");try{Run();}catch(Exception e){File.WriteAllText(Dir+"/error.txt",e.ToString());}}
  public static void Run(){Directory.CreateDirectory(Dir);var lines=new List<string>();var surfaces=new List<(MeshFilter f,Vector3[] v,int[] t)>();
   foreach(var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None)){
    var r=f.GetComponent<Renderer>();if(r==null||!r.enabled||!r.gameObject.activeInHierarchy||(r.bounds.max.y>1.5f&&!PathOf(f.transform).Contains("Undulating")&&!PathOf(f.transform).Contains("Meshy R3"))||((r.bounds.size.x<2||r.bounds.size.z<2)&&!f.name.StartsWith("Damp hollow")&&!PathOf(f.transform).Contains("Meshy R3"))||f.sharedMesh==null)continue;
    try{var v=f.sharedMesh.vertices.Select(p=>f.transform.TransformPoint(p)).ToArray();surfaces.Add((f,v,f.sharedMesh.triangles));lines.Add("SURFACE "+PathOf(f.transform)+" bounds="+r.bounds+" mesh="+AssetDatabase.GetAssetPath(f.sharedMesh));}catch(Exception e){lines.Add("UNREADABLE "+f.name+" "+e.Message);}
   }
   int close=0;foreach(float z in new[]{-106f,-101,-98,-94,-91,-89.4f,-89.36f,-89.3f,-85,-80,-70,-60,-52,-42,-38,-35,-34,-33,-30,-20,-15,-10,-7})foreach(float x in new[]{-25.13f,-15.13f,-8.13f,-7.87f,-3.87f,-2.8f,-1.8f,-1.42f,.13f,1.68f,2.7f,4.13f,7.87f,8.13f,12.13f,20.13f}){
    var hits=new List<(string n,float y)>();foreach(var surface in surfaces){float y=float.NegativeInfinity;for(int i=0;i<surface.t.Length;i+=3){var a=surface.v[surface.t[i]];var b=surface.v[surface.t[i+1]];var c=surface.v[surface.t[i+2]];if(Mathf.Min(a.y,Mathf.Min(b.y,c.y))>1.5f)continue;float den=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);if(Mathf.Abs(den)<1e-7f)continue;float u=((b.z-c.z)*(x-c.x)+(c.x-b.x)*(z-c.z))/den;float v=((c.z-a.z)*(x-c.x)+(a.x-c.x)*(z-c.z))/den;if(u<-.0001f||v<-.0001f||u+v>1.0001f)continue;y=Mathf.Max(y,u*a.y+v*b.y+(1-u-v)*c.y);}if(!float.IsNegativeInfinity(y))hits.Add((PathOf(surface.f.transform),y));}
    hits.Sort((a,b)=>b.y.CompareTo(a.y));if(hits.Count>1){float gap=hits[0].y-hits[1].y;if(gap<.012f)close++;lines.Add("POINT "+x+","+z+" topGap="+gap+" "+string.Join(" | ",hits.Select(h=>h.n+" y="+h.y)));}
   }
   lines.Add("Near-top pairs gap<.012m: "+close);File.WriteAllLines(Dir+"/surfaces.txt",lines);
   var go=new GameObject("Portal audit camera");try{var camera=go.AddComponent<Camera>();camera.fieldOfView=58;camera.nearClipPlane=.05f;camera.farClipPlane=250;camera.transform.position=new Vector3(0,2.2f,-92);camera.transform.LookAt(new Vector3(0,2.7f,-101));MagicalSignR4Review.Render(camera,Dir+"/portal-front.png",1280,800,false);MagicalSignR4Review.Render(camera,Dir+"/portal-front-224.png",358,224,true);
   camera.transform.position=new Vector3(3,2.4f,-108);camera.transform.LookAt(new Vector3(0,2.8f,-101));MagicalSignR4Review.Render(camera,Dir+"/portal-rear.png",1280,800,false);
   camera.transform.position=new Vector3(7,3,-101);camera.transform.LookAt(new Vector3(0,2.8f,-101));MagicalSignR4Review.Render(camera,Dir+"/portal-side.png",1280,800,false);
   camera.transform.position=new Vector3(0,2.2f,-92);camera.transform.LookAt(new Vector3(0,2.7f,-101));
   var copings=UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.name.StartsWith("Stone roof coping")&&r.enabled).ToArray();try{foreach(var r in copings)r.enabled=false;MagicalSignR4Review.Render(camera,Dir+"/portal-without-coping-preview.png",1280,800,false);}finally{foreach(var r in copings)r.enabled=true;}
   camera.transform.position=new Vector3(0,1.7f,-94);camera.transform.LookAt(new Vector3(0,2.5f,-101));MagicalSignR4Review.Render(camera,Dir+"/portal-gameview-224.png",398,224,true);camera.transform.position=new Vector3(-2,1.7f,-18);camera.transform.LookAt(new Vector3(0,0,-10));MagicalSignR4Review.Render(camera,Dir+"/forecourt-overlays.png",1280,720,false);
   camera.transform.position=new Vector3(1.2f,.32f,-97);camera.transform.LookAt(new Vector3(0,.02f,-101));MagicalSignR4Review.Render(camera,Dir+"/portal-ground-low.png",1280,720,false);
   camera.transform.position=new Vector3(9,1.75f,-52);camera.transform.LookAt(new Vector3(40,-8,-52));MagicalSignR4Review.Render(camera,Dir+"/cliff-edge-224.png",398,224,true);
   camera.transform.position=new Vector3(36,9,-18);camera.transform.LookAt(new Vector3(30,0,-18));MagicalSignR4Review.Render(camera,Dir+"/ground-ownership-edge.png",1280,720,false);}finally{UnityEngine.Object.DestroyImmediate(go);}
  }
  static string PathOf(Transform t){return t.parent==null?t.name:PathOf(t.parent)+"/"+t.name;}
 }
}
