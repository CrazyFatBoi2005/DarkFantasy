using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace DarkFantasy.EditorTools
{
 public static class OvernightMeadowBuilder
 {
  public static int Build(Transform parent,string run,Shader shader,string authoritativeGround=null)
  {
   var mat=new Material(shader);mat.SetColor("_BaseColor",new Color(.32f,.345f,.255f));AssetDatabase.CreateAsset(mat,run+"/Meadow.mat");var rng=new System.Random(91381);int total=0,chunk=0;
   for(float z=-145;z<96;z+=8)for(float x=-31;x<32;x+=8)
   {
    var vertices=new List<Vector3>();var uv=new List<Vector2>();var normals=new List<Vector3>();var colors=new List<Color>();var tris=new List<int>();
    float clusterX=0,clusterZ=0;
    for(int n=0;n<1440;n++)
    {
     if(n%8==0){clusterX=x+(float)rng.NextDouble()*8;clusterZ=z+(float)rng.NextDouble()*8;}float px=clusterX+((float)rng.NextDouble()-.5f)*.9f,pz=clusterZ+((float)rng.NextDouble()-.5f)*.9f;if(!OvernightEnvironmentPass.GrassAllowed(px,pz))continue;
     var hits=Physics.RaycastAll(new Vector3(px,12,pz),Vector3.down,25,~0,QueryTriggerInteraction.Ignore);var hit=hits.Where(h=>authoritativeGround==null?h.collider.name.StartsWith("Relief |"):h.collider.name==authoritativeGround).OrderBy(h=>h.distance).FirstOrDefault();if(!hit.collider||hit.normal.y<.87f||hit.point.y< -8)continue;
     // High foliage must not erase the meadow below its crown; low props still reserve their footprint.
     if(hits.Any(h=>h.collider!=hit.collider&&!h.collider.name.StartsWith("Relief |")&&h.point.y>hit.point.y&&h.point.y-hit.point.y<1.2f))continue;
     float h=.10f+(float)rng.NextDouble()*.25f,w=.015f+(float)rng.NextDouble()*.023f,angle=(float)rng.NextDouble()*Mathf.PI*2;var side=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*w;var p=hit.point+Vector3.up*.006f;int k=vertices.Count;
     var lean=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*h*(.12f+(float)rng.NextDouble()*.36f);vertices.Add(p-side);vertices.Add(p+side);vertices.Add(p+Vector3.up*h*.52f+side*.55f+lean*.45f);vertices.Add(p+Vector3.up*h*.52f-side*.55f+lean*.45f);vertices.Add(p+Vector3.up*h+lean);
     var color=Color.Lerp(new Color(.73f,.66f,.50f),new Color(.84f,.93f,.73f),(float)rng.NextDouble());for(int j=0;j<5;j++){uv.Add(new Vector2(p.y,h));normals.Add(new Vector3(Mathf.Sin(angle)*.35f,.65f,Mathf.Cos(angle)*.35f).normalized);colors.Add(color);}tris.AddRange(new[]{k,k+3,k+1,k+1,k+3,k+2,k+3,k+4,k+2});total++;
    }
    if(vertices.Count==0)continue;var mesh=new Mesh{name="Meadow chunk"};mesh.SetVertices(vertices);mesh.SetNormals(normals);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(.6f);mesh.bounds=bounds;AssetDatabase.CreateAsset(mesh,run+"/Grass_"+(chunk++)+".asset");var go=new GameObject("Meadow chunk "+chunk);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
   }
   return total;
  }
 }
}
