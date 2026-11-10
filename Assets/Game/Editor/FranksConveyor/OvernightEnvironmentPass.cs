using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using DarkFantasy.FranksConveyor;
namespace DarkFantasy.EditorTools
{
 public static class OvernightEnvironmentPass
 {
  public const string RootName="Overnight | relief and meadow r1";
  const string Art="Assets/Game/Art/OvernightEnvironment";
  static readonly string[] Scopes={"01 | Cliff and forest approach","04 | Spacious surface farm","House approach | studio dressing","14 | Worn earth vegetation and wind","Portal arrival | art pass",ForestCliffReveal.RootName,ForestApproachPass.RootName,EnvironmentReferenceOnePass.RootName};
  public static float HeightOffset(float x,float z)
  {
   if(x>45||x< -60||z< -165||z>98)return 0;
   if(z< -8){float rise=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-92,-8,z));float clear=Mathf.Min(Mathf.Abs(x-ForestApproachPass.RoadCentre(z))-3.6f,Mathf.Abs(x-ForestApproachPass.FootRouteCentre(z))-1.6f);float shoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,5,clear));float env=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-91,-78,z))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-27,-8,z)));return -6*(1-rise)+shoulder*env*(.65f*Mathf.Sin(z*.12f+x*.1f)+.32f*Mathf.Cos(z*.23f-x*.16f));}
   return -Mathf.SmoothStep(0,1,Mathf.InverseLerp(20,32,z))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(78,85,z)));
  }
  public static Vector3 Warp(Vector3 p){p.y+=HeightOffset(p.x,p.z)*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-22,-5,p.y));return p;}
  public static bool GrassAllowed(float x,float z)
  {
   if(z< -145||z>95||x< -31||x>31)return false;
   if(z< -89)return Mathf.Abs(x)>6.4f&&x<EnvironmentReferenceOnePass.Coast(z)-1.2f;
   if(z< -34)return Mathf.Abs(x-ForestApproachPass.RoadCentre(z))>3.6f&&Mathf.Abs(x-ForestApproachPass.FootRouteCentre(z))>1.5f&&x<ForestCliffReveal.EdgeX(z)-1.2f;
   if(z< -7)return Mathf.Abs(x-ForecourtCentre(z))>3.6f;
   if(z<20)return Mathf.Abs(x)>15;
   if(x>9&&x<31&&z>29&&z<80||x< -5&&z>40&&z<88)return false;
   return Mathf.Abs(x)>9;
  }
  [MenuItem("Dark Fantasy/Franks Conveyor/Apply Overnight Relief and Meadow")]
  public static void Apply()
  {
   var scene=SceneManager.GetActiveScene();if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Saved idle FranksConveyor required");
   var shader=Shader.Find("DarkFantasy/Meadow Shared Wind");if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Meadow shader must compile first");
   var roots=scene.GetRootGameObjects();if(!roots.Any(r=>r.name==EnvironmentReferenceOnePass.RootName))throw new InvalidOperationException("Reference-one environment missing");
   string run=Art+"/Pass_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(run);AssetDatabase.Refresh();if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed");
   foreach(var old in roots.Where(r=>r.name==RootName)){old.GetComponent<OvernightEnvironmentState>()?.Restore();old.SetActive(false);old.name=RootName+" | prepass fallback "+DateTime.UtcNow.Ticks;}
   var root=new GameObject(RootName);Undo.RegisterCreatedObjectUndo(root,"Overnight terrain");var poses=new List<OvernightEnvironmentState.Pose>();var renderers=new List<OvernightEnvironmentState.Visibility>();var colliders=new List<OvernightEnvironmentState.Collision>();var processed=new HashSet<Transform>();int count=0;
   foreach(var source in roots.Where(r=>Scopes.Contains(r.name)))
   {
    foreach(var mf in source.GetComponentsInChildren<MeshFilter>(false))
    {
     if(!mf.sharedMesh)continue;var rr=mf.GetComponent<MeshRenderer>();var cc=mf.GetComponent<Collider>();if((!rr||!rr.enabled)&&(!cc||!cc.enabled))continue;
     var bounds=SourceBounds(mf);string n=mf.name.ToLowerInvariant();bool namedGround=n.Contains("plateau")||n.Contains("soil")||n.Contains("ground")||n.Contains("road")||n.Contains("winding trail")||n.StartsWith("yard ")||n.Contains("coast partition")||n.Contains("partitioned visual")||n.Contains("margin")||n.Contains("earth");bool terrain=namedGround&&bounds.min.y> -5||n.Contains("cliff layered rock face")||n=="exposed cliff face"||mf.transform.parent&&mf.transform.parent.name=="Exposed cliff face";
     if(!terrain||n.Contains("river")||n.Contains("water")||n.Contains("ridge"))continue;
     var mesh=WarpMesh(mf.sharedMesh,mf.transform);AssetDatabase.CreateAsset(mesh,run+"/Ground_"+(count++)+".asset");var go=new GameObject("Relief | "+mf.name);go.transform.SetParent(root.transform,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;
     if(rr&&rr.enabled){var r=go.AddComponent<MeshRenderer>();r.sharedMaterials=rr.sharedMaterials;r.shadowCastingMode=rr.shadowCastingMode;r.receiveShadows=rr.receiveShadows;renderers.Add(new OvernightEnvironmentState.Visibility{target=rr,enabled=true});rr.enabled=false;}
     if(cc&&cc.enabled&&!cc.isTrigger){go.AddComponent<MeshCollider>().sharedMesh=mesh;colliders.Add(new OvernightEnvironmentState.Collision{target=cc,enabled=true});cc.enabled=false;}
     processed.Add(mf.transform);
    }
    MoveChildren(source.transform,processed,poses);
   }
   var portal=roots.First(r=>r.name=="Portal arrival | art pass");var pivot=new Vector3(0,-6,-100.8f);
   foreach(Transform t in portal.transform)if(t.gameObject.activeSelf&&(t.name=="Portal R4 volume"||t.name=="Stone portal | continuous R6"||t.name=="Curtain stone spill")){Record(t,poses);t.RotateAround(pivot,Vector3.up,90);}
   var seal=roots.SelectMany(r=>r.GetComponentsInChildren<Transform>(false)).FirstOrDefault(t=>t.name=="Portal return seal");if(seal){Record(seal,poses);seal.RotateAround(pivot,Vector3.up,90);}
   var player=roots.FirstOrDefault(r=>r.name=="Player");if(player){Record(player.transform,poses);player.transform.SetPositionAndRotation(new Vector3(4.5f,-5.85f,-100.8f),Quaternion.Euler(0,90,0));}
   BuildStoneParapet(root.transform,roots,renderers,colliders);
   root.AddComponent<OvernightEnvironmentState>().Configure(poses.ToArray(),renderers.ToArray(),colliders.ToArray());Physics.SyncTransforms();int blades=OvernightMeadowBuilder.Build(root.transform,run,shader);foreach(var scope in roots.Where(r=>Scopes.Contains(r.name)))VegetationWindPass.Apply(scope.transform);VegetationWindPass.EnsureController(scene);AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log($"[DarkFantasy] Overnight: {count} terrain meshes, {poses.Count} props, {blades} grass blades. Native traversal validation required.");
  }
  public static float ForecourtCentre(float z)
  {
   float[] zs={-34,-30,-23,-16,-9,-2};float[] xs={-5.64f,-5.64f,-1.85f,2.49f,6.10f,7.91f};
   for(int i=0;i<zs.Length-1;i++)if(z<=zs[i+1])return Mathf.Lerp(xs[i],xs[i+1],Mathf.SmoothStep(0,1,Mathf.InverseLerp(zs[i],zs[i+1],z)));return xs[xs.Length-1];
  }
  static void BuildStoneParapet(Transform parent,GameObject[] roots,List<OvernightEnvironmentState.Visibility> renderers,List<OvernightEnvironmentState.Collision> colliders)
  {
   var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Prop_Rocks.mat");if(!material)throw new InvalidOperationException("Existing stone material missing");
   foreach(var t in roots.Where(r=>r.name==EnvironmentReferenceOnePass.RootName).SelectMany(r=>r.GetComponentsInChildren<Transform>(false)))
   {
    if(!(t.name=="Weathered cliff rail"||t.name=="Cliff post"||t.name.Contains("Cliff guard")))continue;
    var p=t.position;if(p.z< -108||p.z> -94||p.x<6||p.x>9)continue;
    foreach(var r in t.GetComponents<Renderer>())if(r.enabled){renderers.Add(new OvernightEnvironmentState.Visibility{target=r,enabled=true});r.enabled=false;}
    foreach(var c in t.GetComponents<Collider>())if(c.enabled){colliders.Add(new OvernightEnvironmentState.Collision{target=c,enabled=true});c.enabled=false;}
   }
   for(int i=0;i<8;i++)
   {
    float z=-106.5f+i*1.5f;float x=EnvironmentReferenceOnePass.Coast(z)-.68f;float y=HeightOffset(x,z);
    StoneBlock(parent,"Bridge parapet masonry",new Vector3(x,y+.48f,z),new Vector3(.68f,.96f,1.5f),material,true);
    StoneBlock(parent,"Weathered stone coping",new Vector3(x,y+1.025f,z),new Vector3(.88f,.17f,1.48f),material,false);
    if(i==0||i==7||i==3)StoneBlock(parent,"Stone bridge pier",new Vector3(x,y+.59f,z),new Vector3(.93f,1.18f,.65f),material,true);
   }
  }
  static void StoneBlock(Transform parent,string name,Vector3 position,Vector3 scale,Material material,bool collision)
  {
   var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.position=position;go.transform.localScale=scale;go.GetComponent<MeshRenderer>().sharedMaterial=material;if(!collision)UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
  }
  public static bool IsPlantRoot(string name)=>name.Contains("Pine_")||name.Contains("Bush_")||name.Contains("Grass_")||name.Contains("CommonTree_");
  static Bounds SourceBounds(MeshFilter mf)
  {
   var b=mf.sharedMesh.bounds;var result=new Bounds(mf.transform.TransformPoint(b.center),Vector3.zero);
   for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)result.Encapsulate(mf.transform.TransformPoint(b.center+Vector3.Scale(b.extents,new Vector3(x,y,z))));return result;
  }
  static void Record(Transform t,List<OvernightEnvironmentState.Pose> list){if(!list.Any(p=>p.target==t))list.Add(new OvernightEnvironmentState.Pose{target=t,position=t.position,rotation=t.rotation});}
  static void MoveChildren(Transform group,HashSet<Transform> terrain,List<OvernightEnvironmentState.Pose> poses)
  {
   foreach(Transform t in group){if(!t.gameObject.activeSelf)continue;if(terrain.Contains(t)){MoveChildren(t,terrain,poses);continue;}bool rigid=IsPlantRoot(t.name)||t.name.Contains("sign mount")||t.GetComponent<MagicalWayfindingSign>()||t.GetComponent<SheepFlockHabitat>();if(t.GetComponentsInChildren<Transform>().Any(terrain.Contains)||!rigid&&!t.GetComponent<Renderer>()&&!t.GetComponent<Collider>()&&t.name!="Stone portal | continuous R6"&&t.name!="Portal R4 volume"&&t.childCount>0){MoveChildren(t,terrain,poses);continue;}var p=t.position;if(p.x< -60||p.x>45||p.z< -165||p.z>98||p.y< -5)continue;Record(t,poses);t.position=Warp(p);}
  }
  struct V{public Vector3 p;public Vector2 uv,uv2;public static V Mid(V a,V b)=>new V{p=(a.p+b.p)*.5f,uv=(a.uv+b.uv)*.5f,uv2=(a.uv2+b.uv2)*.5f};}
  static Mesh WarpMesh(Mesh source,Transform t)
  {
   var ps=source.vertices;var uv=source.uv;var uv2=source.uv2;var vs=new List<Vector3>();var us=new List<Vector2>();var u2=new List<Vector2>();var groups=new List<int[]>();V At(int i)=>new V{p=t.TransformPoint(ps[i]),uv=uv.Length==ps.Length?uv[i]:Vector2.zero,uv2=uv2.Length==ps.Length?uv2[i]:Vector2.zero};
   for(int s=0;s<source.subMeshCount;s++){var tris=new List<int>();var src=source.GetTriangles(s);for(int i=0;i<src.Length;i+=3)Split(At(src[i]),At(src[i+1]),At(src[i+2]),0,vs,us,u2,tris);groups.Add(tris.ToArray());}var m=new Mesh{name="Overnight terrain aligned collision",indexFormat=IndexFormat.UInt32};m.SetVertices(vs);m.SetUVs(0,us);m.SetUVs(1,u2);m.subMeshCount=groups.Count;for(int s=0;s<groups.Count;s++)m.SetTriangles(groups[s],s);m.RecalculateNormals();m.RecalculateBounds();return m;
  }
  static void Split(V a,V b,V c,int depth,List<Vector3> v,List<Vector2> uv,List<Vector2> uv2,List<int> tris)
  {
   float ab=(a.p-b.p).sqrMagnitude,bc=(b.p-c.p).sqrMagnitude,ca=(c.p-a.p).sqrMagnitude;if(depth<15&&Mathf.Max(ab,bc,ca)>9){if(ab>=bc&&ab>=ca){var m=V.Mid(a,b);Split(a,m,c,depth+1,v,uv,uv2,tris);Split(m,b,c,depth+1,v,uv,uv2,tris);}else if(bc>=ca){var m=V.Mid(b,c);Split(a,b,m,depth+1,v,uv,uv2,tris);Split(a,m,c,depth+1,v,uv,uv2,tris);}else{var m=V.Mid(c,a);Split(a,b,m,depth+1,v,uv,uv2,tris);Split(m,b,c,depth+1,v,uv,uv2,tris);}return;}foreach(var p in new[]{a,b,c}){tris.Add(v.Count);v.Add(Warp(p.p));uv.Add(p.uv);uv2.Add(p.uv2);}
  }
 }
}
