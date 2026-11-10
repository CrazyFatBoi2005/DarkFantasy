using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
 public static class GroundRoadR1
 {
  public const string Art="Assets/Game/Art/GroundRoadR1";
  public const string PortalRoot="Portal ground | approved r1";
  public static Material Material(bool stone=false)
  {
   foreach(string name in new[]{"CompactedSoil","ForestLitter"})
   {
    string texturePath=Art+"/"+name+".png";
    if(AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath)==null)throw new InvalidOperationException("Missing authored texture: "+texturePath);
    var importer=(TextureImporter)AssetImporter.GetAtPath(texturePath);
    if(importer.wrapMode!=TextureWrapMode.Repeat||!importer.mipmapEnabled||importer.anisoLevel!=8||importer.maxTextureSize!=1024||importer.filterMode!=FilterMode.Trilinear)
    {importer.wrapMode=TextureWrapMode.Repeat;importer.mipmapEnabled=true;importer.anisoLevel=8;importer.maxTextureSize=1024;importer.filterMode=FilterMode.Trilinear;importer.SaveAndReimport();}
   }
   var shader=Shader.Find("DarkFantasy/Ground Road R1");if(shader==null)throw new InvalidOperationException("Ground shader not imported");
   string path=Art+(stone?"/LandingStone.mat":"/TravelledGround.mat");var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(mat==null){mat=new Material(shader);AssetDatabase.CreateAsset(mat,path);}mat.shader=shader;
   mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/CompactedSoil.png"));mat.SetTexture("_LitterMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/ForestLitter.png"));
   mat.SetTexture("_LegacyGroundMap",AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Game/Art/FranksConveyor/SoilVariation.asset"));
   mat.SetColor("_LegacyRoadColor",new Color(.34f,.29f,.21f));mat.SetColor("_LegacySoilColor",new Color(.22f,.25f,.17f));
   mat.SetColor("_Tint",Color.white);mat.SetFloat("_MetersPerTile",3.2f);mat.SetFloat("_LitterMeters",2);mat.SetFloat("_StoneMode",stone?1:0);EditorUtility.SetDirty(mat);return mat;
  }
  public static float RutDepth(float lateral,float z)
  {
   float wobble=.055f*Mathf.Sin(z*.72f)+.03f*Mathf.Sin(z*1.71f);
   float width=.84f+.25f*Mathf.PerlinNoise(z*.7f+3,lateral+17);
   float distance=Mathf.Abs(Mathf.Abs(lateral-wobble)-1.55f)/width;
   float shape=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.34f,distance));
   float bank=(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.03f,.15f,Mathf.Abs(distance-.34f))))*.020f;
   return .025f*shape*(.65f+.35f*Mathf.PerlinNoise(z*.37f+12,lateral+9))-bank;
  }
  [MenuItem("Dark Fantasy/Franks Conveyor/Apply Approved Ground Road R1")]
  public static void Apply()
  {
   var scene=SceneManager.GetActiveScene();
   if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)throw new InvalidOperationException("Ground requires saved idle FranksConveyor");
   var arrival=scene.GetRootGameObjects().Single(g=>g.name=="Portal arrival | art pass");
   if(!scene.GetRootGameObjects().Any(g=>g.name=="01 | Cliff and forest approach"))throw new InvalidOperationException("Missing forest landscape");
   var landscapeCheck=scene.GetRootGameObjects().Single(g=>g.name=="01 | Cliff and forest approach");
   if(!landscapeCheck.transform.Cast<Transform>().Any(t=>t.name=="Winding trail"&&t.position.z>=-34&&t.position.z<0))throw new InvalidOperationException("Missing retained forecourt route");
   foreach(var filter in scene.GetRootGameObjects().Where(g=>g.name=="14 | Worn earth vegetation and wind"||g.name==ForestCliffReveal.RootName).SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true)).Where(f=>f.name=="Undulating forecourt margins"||f.name=="Retained plateau floor"))
    if(filter.GetComponent<Renderer>().bounds.max.z>.05f)throw new InvalidOperationException("Ground ownership exceeds front approach: "+filter.name);
   Material();Folder(Art+"/Backups");
   string backup=AssetDatabase.GenerateUniqueAssetPath(Art+"/Backups/Before_ground.unity");if(!EditorSceneManager.SaveScene(scene,backup,true))throw new IOException("Backup failed");
   ForestApproachPass.Apply();EditorSceneManager.SaveScene(scene);
   string run=NewRun();Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
   try
   {
    var previous=arrival.transform.Cast<Transform>().SingleOrDefault(t=>t.name==PortalRoot);
    var child=new GameObject(PortalRoot+" (building)");child.transform.SetParent(arrival.transform,false);Undo.RegisterCreatedObjectUndo(child,"Ground surface");BuildPortalSurface(child.transform,run);
    foreach(Transform t in arrival.transform)
    {
     bool surface=t.name=="Continuous carriage road"||t.name.StartsWith("Landing stone ")||t.name.StartsWith("Damp wheel pocket ")||t.name.StartsWith("Embedded verge stone ");
     if(!surface)continue;
     // Preserve the old physics surfaces; only obsolete visual skins are suppressed.
     foreach(var r in t.GetComponentsInChildren<Renderer>(true)){Undo.RecordObject(r,"Superseded ground skin");r.enabled=false;}
    }
    if(previous!=null)Undo.DestroyObjectImmediate(previous.gameObject);child.name=PortalRoot;
    HarmonizeForecourt(scene,run);
    Undo.CollapseUndoOperations(undo);AssetDatabase.SaveAssets();Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
    File.WriteAllText(run+"/handoff.txt","Approved portal-to-forest ground. Backup "+backup+"\nAuthored soil/litter, world metre UV, curve-coordinate masks, <=.025m visual ruts. Existing collisions retained. Validate forest lanes and compare native camera. Sign/house/global lighting unchanged.");
    Debug.Log("[DarkFantasy] Ground road r1 applied; portal surface/landing and forest skin updated, existing collisions preserved.");
   }catch{Undo.RevertAllDownToGroup(undo);throw;}
  }
  public static string NewRun(){string run=Art+"/Pass_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");Folder(run);return run;}
  public static void BuildPortalSurface(Transform parent,string run)
  {
   var vertices=new List<Vector3>();var roadUV=new List<Vector2>();var footUV=new List<Vector2>();var indices=new List<int>();
   float[] xs={-8,-5,-3.6f,-2.8f,-1.95f,-1.75f,-1.55f,-1.35f,-1.15f,0,1.15f,1.35f,1.55f,1.75f,1.95f,2.8f,3.6f,5,8};
   const int rows=76;
   for(int row=0;row<rows;row++)
   {
    float z=Mathf.Lerp(-108,-89.36f,row/(float)(rows-1));
    for(int col=0;col<xs.Length;col++)
    {
     float x=xs[col];float y=Mathf.Lerp(.0475f,.012f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.4f,7,Mathf.Abs(x))));
     y=Mathf.Lerp(y,.0475f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-91,-89.36f,z)));
     vertices.Add(new Vector3(x,y-RutDepth(x,z),z));roadUV.Add(new Vector2(x,z));footUV.Add(new Vector2(999,Mathf.Lerp(3.3f,2.8f,Mathf.InverseLerp(-96,-89.36f,z))));
     if(row==rows-1||col==xs.Length-1)continue;int a=row*xs.Length+col;indices.AddRange(new[]{a,a+xs.Length,a+1,a+1,a+xs.Length,a+xs.Length+1});
    }
   }
   MeshObject(parent,run,"Continuous textured portal ground",vertices,indices,roadUV,footUV,Material());
   var stone=Material(true);var rng=new System.Random(7301);
   for(int row=0;row<7;row++)for(int col=0;col<6;col++)
   {
    if(row>2&&rng.NextDouble()<.28+(row-2)*.15)continue;
    float x=(col-2.5f)*.92f+(row%2)*.3f+(float)rng.NextDouble()*.17f;
    float z=-101+1.1f+row*.85f+(float)rng.NextDouble()*.16f;
    LandingStone(parent,run,new Vector3(x,.066f,z),.66f+(float)rng.NextDouble()*.2f,.58f+(float)rng.NextDouble()*.21f,rng.NextDouble()*18-9,stone,row+"_"+col);
   }
  }
  static void HarmonizeForecourt(Scene scene,string run)
  {
   var roots=scene.GetRootGameObjects();var landscape=roots.Single(g=>g.name=="01 | Cliff and forest approach");
   var oldTrails=landscape.transform.Cast<Transform>().Where(t=>t.name=="Winding trail"&&t.position.z>=-34&&t.position.z<0).OrderBy(t=>t.position.z).ToArray();
   var points=new List<Vector2>{new Vector2(-5.64f,-34)};points.AddRange(oldTrails.Select(t=>new Vector2(t.position.x,t.position.z)));
   if(points.Count==1)throw new InvalidOperationException("No existing forecourt route samples");
   Func<float,float> centre=z=>{
    if(z<=-34)return ForestApproachPass.RoadCentre(z);
    for(int i=0;i<points.Count-1;i++)if(z<=points[i+1].y){float t=Mathf.InverseLerp(points[i].y,points[i+1].y,z);return Mathf.Lerp(points[i].x,points[i+1].x,t*t*(3-2*t));}
    return points[points.Count-1].x;
   };
   var targets=roots.Where(g=>g.name=="14 | Worn earth vegetation and wind"||g.name==ForestCliffReveal.RootName)
    .SelectMany(g=>g.GetComponentsInChildren<MeshFilter>(true))
    .Where(f=>f.name=="Undulating forecourt margins"||f.name=="Retained plateau floor").ToArray();
   foreach(var filter in targets)
   {
    // Clone the current collider's original surface, so repeated passes never accumulate sculpting.
    var collider=filter.GetComponent<MeshCollider>();var original=collider!=null?collider.sharedMesh:filter.sharedMesh;
    if(original==null)continue;var mesh=UnityEngine.Object.Instantiate(original);mesh.name=filter.name+" ground skin";
    var vertices=mesh.vertices;var road=new Vector2[vertices.Length];var foot=new Vector2[vertices.Length];
    for(int i=0;i<vertices.Length;i++){
     Vector3 world=filter.transform.TransformPoint(vertices[i]);float lateral=world.x-centre(world.z);
     road[i]=new Vector2(lateral,world.z);foot[i]=new Vector2(world.z>=-89.36f&&world.z<=-34?world.x-ForestApproachPass.FootRouteCentre(world.z):999,2.8f);
     if(filter.name=="Undulating forecourt margins"){world.y=Mathf.Max(.008f,world.y-RutDepth(lateral,world.z));vertices[i]=filter.transform.InverseTransformPoint(world);}
    }
    mesh.vertices=vertices;mesh.uv=road;mesh.uv2=foot;mesh.RecalculateNormals();mesh.RecalculateBounds();
    if(filter.name=="Retained plateau floor")
    {
     // The original complete floor remains in MeshCollider; its renderer must not compete under close skins.
     var partition=GroundSurfacePartition.SubtractXZ(mesh,filter.transform.localToWorldMatrix,GroundSurfacePartition.OwnedFootprints);
     UnityEngine.Object.DestroyImmediate(mesh);mesh=partition;
    }
    AssetDatabase.CreateAsset(mesh,run+"/"+mesh.name.Replace(' ','_')+".asset");
    // ProBuilder can restore its MeshFilter on reload. Keep its source/collision intact and own a plain visual child.
    const string visualName="Ground R1 | partitioned visual";
    var previousVisual=filter.transform.Cast<Transform>().SingleOrDefault(t=>t.name==visualName);
    if(previousVisual!=null)Undo.DestroyObjectImmediate(previousVisual.gameObject);
    var visual=new GameObject(visualName);visual.transform.SetParent(filter.transform,false);
    Undo.RegisterCreatedObjectUndo(visual,"Partitioned ground visual");
    visual.AddComponent<MeshFilter>().sharedMesh=mesh;
    var newRenderer=visual.AddComponent<MeshRenderer>();var renderer=filter.GetComponent<Renderer>();
    newRenderer.sharedMaterial=Material();newRenderer.shadowCastingMode=renderer.shadowCastingMode;
    newRenderer.receiveShadows=renderer.receiveShadows;newRenderer.lightProbeUsage=renderer.lightProbeUsage;
    visual.layer=filter.gameObject.layer;
    Undo.RecordObject(renderer,"Suppress superseded source ground renderer");renderer.enabled=false;
   }
   foreach(var t in oldTrails)foreach(var renderer in t.GetComponentsInChildren<Renderer>(true)){Undo.RecordObject(renderer,"Hide obsolete flat path skin");renderer.enabled=false;}
  }
  static void LandingStone(Transform parent,string run,Vector3 p,float width,float depth,double yaw,Material material,string id)
  {
   Vector2[] outline={new Vector2(-.36f,-.5f),new Vector2(.34f,-.5f),new Vector2(.5f,-.34f),new Vector2(.5f,.33f),new Vector2(.35f,.5f),new Vector2(-.34f,.5f),new Vector2(-.5f,.32f),new Vector2(-.5f,-.35f)};
   var vertices=new List<Vector3>{p};var rotation=Quaternion.Euler(0,(float)yaw,0);
   foreach(float factor in new[]{.91f,1f})foreach(var v in outline)vertices.Add(p+rotation*new Vector3(v.x*width*factor,factor<1?0:-.022f,v.y*depth*factor));
   var tris=new List<int>();for(int i=0;i<8;i++){int a=1+i,b=1+(i+1)%8;tris.AddRange(new[]{0,b,a,a,b,a+8,b,b+8,a+8});}
   var uv=vertices.Select(v=>new Vector2(999,v.z)).ToList();var foot=vertices.Select(v=>new Vector2(999,3)).ToList();MeshObject(parent,run,"Worn landing fragment "+id,vertices,tris,uv,foot,material);
  }
  static void MeshObject(Transform parent,string run,string name,List<Vector3> vertices,List<int> tris,List<Vector2> uv,List<Vector2> foot,Material mat)
  {
   var mesh=new Mesh{name=name};mesh.SetVertices(vertices);mesh.SetTriangles(tris,0);mesh.SetUVs(0,uv);mesh.SetUVs(1,foot);mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,run+"/"+name.Replace(' ','_')+".asset");
   var go=new GameObject(name);go.transform.SetParent(parent,false);go.AddComponent<MeshFilter>().sharedMesh=mesh;go.AddComponent<MeshRenderer>().sharedMaterial=mat;
  }
  static void Folder(string path){if(AssetDatabase.IsValidFolder(path))return;string p=Path.GetDirectoryName(path).Replace('\\','/');Folder(p);AssetDatabase.CreateFolder(p,Path.GetFileName(path));}
 }
}
