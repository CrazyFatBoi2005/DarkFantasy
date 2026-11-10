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
 public static class TerrainRemodelPass
 {
  public const string RootName="Continuous terrain | remodel r1";
  public const float StartZ=-162,EndZ=98,Step=.5f,WaterY=-30;
  const string Art="Assets/Game/Art/TerrainRemodel";
  static readonly string[] ScopeNames={"01 | Cliff and forest approach","04 | Spacious surface farm","14 | Worn earth vegetation and wind","House approach | studio dressing","Portal arrival | art pass",ForestCliffReveal.RootName,ForestApproachPass.RootName,EnvironmentReferenceOnePass.RootName,OvernightEnvironmentPass.RootName};
  public static float CoastTopX(float z)=>z<=-67?EnvironmentReferenceOnePass.Coast(z):z< -4?ForestCliffReveal.EdgeX(z):Mathf.Lerp(39,38,Mathf.InverseLerp(-4,0,z));
  public static float CoastFootX(float z)=>CoastTopX(z)+3;
  public static float WestX(float z)=>z< -110?Mathf.Lerp(-55,-47,Mathf.InverseLerp(-162,-110,z)):z<0?-47:Mathf.Lerp(-47,-33,Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,20,z)));
  public static bool InShaft(float x,float z)=>x> -7&&x<8&&z>86&&z<94;
  public static bool InSurface(float x,float z)=>z>=StartZ&&z<=EndZ&&x>=WestX(z)&&x<=CoastTopX(z)&&!InShaft(x,z);
  public const float HeadlandStartZ=-187, HouseRise=6;
  const float HeadlandJoinZ=-143;
  public static float HillCoastTopX(float z)=>z>=HeadlandJoinZ?CoastTopX(z):
    Mathf.Lerp(CoastTopX(HeadlandJoinZ),-15,Mathf.SmoothStep(0,1,Mathf.InverseLerp(HeadlandJoinZ,HeadlandStartZ,z)))+
    Mathf.Sin((z-HeadlandJoinZ)*.22f)*1.3f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(HeadlandJoinZ,HeadlandStartZ,z));
  public static float HillWestX(float z)=>z>=HeadlandJoinZ?WestX(z):
    Mathf.Lerp(WestX(HeadlandJoinZ),-21,Mathf.SmoothStep(0,1,Mathf.InverseLerp(HeadlandJoinZ,HeadlandStartZ,z)))+
    Mathf.Sin((z-HeadlandJoinZ)*.31f)*1.5f*Mathf.Sin(Mathf.PI*Mathf.InverseLerp(HeadlandJoinZ,HeadlandStartZ,z));
  public static bool InHillSurface(float x,float z)=>z>=HeadlandStartZ&&z<=EndZ&&x>=HillWestX(z)&&x<=HillCoastTopX(z)&&!InShaft(x,z);
  // An eased linear ramp keeps the cart approach readable and avoids the steep middle of a long smoothstep.
  static float Ramp(float z,float from,float to,float ease)
  {
   float length=to-from,d=Mathf.Clamp(z-from,0,length),slope=1/(length-ease);
   if(d<ease)return slope*d*d/(2*ease);
   if(d>length-ease){float end=length-d;return 1-slope*end*end/(2*ease);}
   return slope*(d-ease/2);
  }
  public static float HillHeight(float x,float z)
  {
   if(z>=-7&&z<=20)return HouseRise;
   if(z>20)
   {
    float narrow=Mathf.SmoothStep(0,1,Mathf.InverseLerp(20,40,z));
    float width=Mathf.Lerp(58,4,narrow),shoulder=Mathf.Lerp(8,3,narrow);
    float apron=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(width,width+shoulder,Mathf.Abs(x)));
    return z>=67?Height(x,z):Mathf.Lerp(Height(x,z),-1+(HouseRise+1)*(1-Ramp(z,20,67,6)),apron);
   }
   if(z< -121)
   {
    // Rough, rising ground makes the sea-facing headland an end to the old track, rather than a second road.
    float profile=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-121,-180,z));
    float inland=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,14,Mathf.Min(x-HillWestX(z),HillCoastTopX(z)-x)));
    return -6+profile*(2.1f+2.8f*(1-inland)+.7f*Mathf.Sin(x*.32f+z*.28f));
   }
   float grade=-6+(6+HouseRise)*Ramp(z,-96,-7,9);
   float road=Mathf.Abs(x-HillRoadCentre(z)),foot=z>=-89.36f&&z<=-34?Mathf.Abs(x-ForestApproachPass.FootRouteCentre(z)):999;
   float shoulders=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,7,Mathf.Min(road-3.6f,foot-1.45f)));
   float rolling=shoulders*Mathf.SmoothStep(0,1,Mathf.InverseLerp(-92,-80,z))*
    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-27,-7,z)))*(.6f*Mathf.Sin(x*.13f+z*.1f)+.32f*Mathf.Cos(z*.21f-x*.12f));
   float rutEnvelope=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-94,-87,z))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-12,-7,z)));
   return grade+rolling-SmoothRutDepth(x-HillRoadCentre(z))*rutEnvelope;
  }
  public static float RoadCentre(float z)=>z< -89.36f?0:z<=-34?ForestApproachPass.RoadCentre(z):z< -7?OvernightEnvironmentPass.ForecourtCentre(z):0;
  public static float HillRoadCentre(float z)=>z< -13?RoadCentre(z):
    Mathf.Lerp(OvernightEnvironmentPass.ForecourtCentre(z),0,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-13,-4,z)));
  public static float Height(float x,float z)
  {
   if(z>=-7&&z<=20)return 0;
   if(z>20)return -Mathf.SmoothStep(0,1,Mathf.InverseLerp(20,32,z))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(78,85,z)));
   float baseline=-6*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-92,-7,z)));
   float road=Mathf.Abs(x-RoadCentre(z));float foot=z>=-89.36f&&z<=-34?Mathf.Abs(x-ForestApproachPass.FootRouteCentre(z)):999;
   float shoulder=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,5,Mathf.Min(road-3.2f,foot-1.15f)));
   float envelope=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-92,-82,z))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(-27,-7,z)));
   float rolling=shoulder*envelope*(.45f*Mathf.Sin(x*.13f+z*.1f)+.25f*Mathf.Cos(z*.21f-x*.12f));
   float rut=z> -92&&z< -7?SmoothRutDepth(x-RoadCentre(z)):0;
   return Mathf.Min(-.015f,baseline+rolling-rut);
  }
  // The painted rut has sharper edges than its collision relief. Narrow noisy banks created >29% local grades where the footpath crosses wheel tracks.
  public static float SmoothRutDepth(float lateral)
  {
   float d=(Mathf.Abs(lateral)-1.55f)/.6f;return .012f*Mathf.Exp(-d*d);
  }
  [MenuItem("Dark Fantasy/Franks Conveyor/Update Continuous Terrain Geometry Only")]
  public static void UpdateGeometryOnly()
  {
   var scene=SceneManager.GetActiveScene();if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Saved idle FranksConveyor required; save user edits first");
   var root=scene.GetRootGameObjects().Single(r=>r.name==RootName&&r.activeSelf);
   if(root.transform.Find(HouseLandscapeNightPass.Revision))throw new InvalidOperationException("Raised farmhouse requires a coordinated terrain and prop migration.");
   var filter=root.GetComponentsInChildren<MeshFilter>().Single(f=>f.name=="Relief | Continuous authoritative terrain");var collider=filter.GetComponent<MeshCollider>();
   if(!collider||collider.sharedMesh!=filter.sharedMesh)throw new InvalidOperationException("Authoritative visual/collider mismatch");
   var next=BuildGeometry();var oldVertices=filter.sharedMesh.vertices;var nextVertices=next.Mesh.vertices;
   if(oldVertices.Length!=nextVertices.Length){UnityEngine.Object.DestroyImmediate(next.Mesh);throw new InvalidOperationException("Unexpected topology change; geometry-only update aborted");}
   for(int i=0;i<oldVertices.Length;i++)if(Mathf.Abs(oldVertices[i].x-nextVertices[i].x)>.00001f||Mathf.Abs(oldVertices[i].z-nextVertices[i].z)>.00001f){UnityEngine.Object.DestroyImmediate(next.Mesh);throw new InvalidOperationException("Unexpected horizontal geometry change");}
   string run=Art+"/Grade_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(run);AssetDatabase.Refresh();if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed");
   AssetDatabase.CreateAsset(next.Mesh,run+"/ContinuousTerrain.asset");Undo.RecordObject(filter,"Terrain grade only");Undo.RecordObject(collider,"Terrain grade only");filter.sharedMesh=next.Mesh;collider.sharedMesh=null;collider.sharedMesh=next.Mesh;Physics.SyncTransforms();int grass=0;
   // Only our owned meadow vertices follow the new collider. No scene transform, waypoint, light, portal or backdrop is touched.
   foreach(var mf in root.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("Meadow chunk")))
   {
    var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var vertices=mesh.vertices;var uv=mesh.uv;bool changed=false;
    for(int first=0;first+4<vertices.Length;first+=5)
    {
     var baseWorld=mf.transform.TransformPoint((vertices[first]+vertices[first+1])*.5f);
     if(!collider.Raycast(new Ray(new Vector3(baseWorld.x,12,baseWorld.z),Vector3.down),out var hit,30))continue;
     float newRoot=hit.point.y+.006f,delta=newRoot-uv[first].x;if(Mathf.Abs(delta)<.00001f)continue;
     var offset=mf.transform.InverseTransformVector(Vector3.up*delta);
     for(int j=first;j<first+5;j++){vertices[j]+=offset;uv[j].x=newRoot;}changed=true;
    }
    if(!changed){UnityEngine.Object.DestroyImmediate(mesh);continue;}mesh.vertices=vertices;mesh.uv=uv;mesh.RecalculateBounds();var bounds=mesh.bounds;bounds.Expand(.6f);mesh.bounds=bounds;AssetDatabase.CreateAsset(mesh,run+"/Meadow_"+(grass++)+".asset");Undo.RecordObject(mf,"Meadow roots follow grade");mf.sharedMesh=mesh;
   }
   AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log($"[DarkFantasy] Geometry-only grade correction; {grass} meadow chunks realigned. No transforms restored or changed.");
  }
  public sealed class Geometry
  {
   public Mesh Mesh;public int[] TopIndices;public int[] CoastIndices;public List<Vector3> Vertices;
  }
  public static Geometry BuildGeometry(bool houseHill=false)
  {
   const int columns=189;float start=houseHill?HeadlandStartZ:StartZ;int rows=Mathf.RoundToInt((EndZ-start)/Step)+1;var map=new int[rows,columns];var v=new List<Vector3>();var uv=new List<Vector2>();var foot=new List<Vector2>();var top=new List<int>();var coast=new List<int>();
   float West(float z)=>houseHill?HillWestX(z):WestX(z);
   float East(float z)=>houseHill?HillCoastTopX(z):CoastTopX(z);
   float Grade(float x,float z)=>houseHill?HillHeight(x,z):Height(x,z);
   int Vertex(float x,float y,float z){int id=v.Count;v.Add(new Vector3(x,y,z));uv.Add(new Vector2(x-(houseHill?HillRoadCentre(z):RoadCentre(z)),z));float width=z> -7?3.5f:2.8f;if(houseHill&&z< -109)width=Mathf.Lerp(-1,2.8f,Mathf.InverseLerp(-121,-109,z));foot.Add(new Vector2(z>=-89.36f&&z<=-34?x-ForestApproachPass.FootRouteCentre(z):999,width));return id;}
   for(int r=0;r<rows;r++)
   {
    float z=start+r*Step,last=float.NaN;int previous=-1;
    for(int c=0;c<columns;c++){float x=Mathf.Clamp(-55+c*Step,West(z),East(z));if(previous<0||Mathf.Abs(last-x)>.00001f){previous=Vertex(x,Grade(x,z),z);last=x;}map[r,c]=previous;}
   }
   void Tri(List<int> target,int a,int b,int c){if(a==b||b==c||a==c||Vector3.Cross(v[b]-v[a],v[c]-v[a]).sqrMagnitude<1e-10f)return;target.Add(a);target.Add(b);target.Add(c);}
   for(int r=0;r<rows-1;r++)for(int c=0;c<columns-1;c++)
   {
    float z=start+(r+.5f)*Step,x=-55+(c+.5f)*Step;if(InShaft(x,z))continue;
    Tri(top,map[r,c],map[r+1,c],map[r,c+1]);Tri(top,map[r,c+1],map[r+1,c],map[r+1,c+1]);
   }
   // The upper cliff edge uses the same indices as the ground: no independently sampled cap or floating wall.
   var mid=new int[rows];var bottom=new int[rows];
   for(int r=0;r<rows;r++){float z=start+r*Step;mid[r]=Vertex(East(z)+.9f,-15,z);bottom[r]=Vertex(East(z)+3,WaterY,z);}
   for(int r=0;r<rows-1;r++)
   {
    int a=map[r,columns-1],b=map[r+1,columns-1];Tri(coast,a,b,mid[r]);Tri(coast,b,mid[r+1],mid[r]);Tri(coast,mid[r],mid[r+1],bottom[r]);Tri(coast,mid[r+1],bottom[r+1],bottom[r]);
   }
   var westBottom=new int[rows];for(int r=0;r<rows;r++){float z=start+r*Step;westBottom[r]=Vertex(West(z)-2,WaterY,z);}
   for(int r=0;r<rows-1;r++){Tri(coast,map[r,0],westBottom[r],map[r+1,0]);Tri(coast,map[r+1,0],westBottom[r],westBottom[r+1]);}
   foreach(int r in new[]{0,rows-1})for(int c=0;c<columns-1;c++)
   {
    int a=map[r,c],b=map[r,c+1];if(a==b)continue;int da=Vertex(v[a].x,WaterY,v[a].z),db=Vertex(v[b].x,WaterY,v[b].z);
    if(r==0){Tri(coast,a,b,da);Tri(coast,b,db,da);}else{Tri(coast,a,da,b);Tri(coast,b,da,db);}
   }
   var mesh=new Mesh{name="Continuous farm terrain and cliff",indexFormat=IndexFormat.UInt32};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetUVs(1,foot);mesh.subMeshCount=2;mesh.SetTriangles(top,0);mesh.SetTriangles(coast,1);mesh.RecalculateNormals();mesh.RecalculateBounds();
   return new Geometry{Mesh=mesh,TopIndices=top.ToArray(),CoastIndices=coast.ToArray(),Vertices=v};
  }
  static bool GroundName(string name)
  {
   string n=name.ToLowerInvariant();return n.Contains("plateau")||n.Contains("soil")||n.Contains("ground")||n.Contains("undulating")||n.Contains("margin")||n.Contains("earth")||n.Contains("winding trail")||n.Contains("carriage road")||n.Contains("forest_road")||n.Contains("forest road")||n.StartsWith("yard ")||n.Contains("coast partition")||n.Contains("partitioned visual")||n.Contains("cliff layered rock face")||n.Contains("exposed cliff face");
  }
  public static bool IsOldTerrain(Transform t)
  {
   if(t.name.StartsWith("Meadow chunk"))return true;
   for(var p=t;p&& !ScopeNames.Contains(p.name);p=p.parent)if(GroundName(p.name))return true;
   return false;
  }
  [MenuItem("Dark Fantasy/Franks Conveyor/Remodel Continuous Terrain")]
  public static void Apply()
  {
   var scene=SceneManager.GetActiveScene();if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||EditorApplication.isPlayingOrWillChangePlaymode)throw new InvalidOperationException("Saved idle FranksConveyor required");
   var ground=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/GroundRoadR1/TravelledGround.mat");var rock=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Prop_Rocks.mat");var shader=Shader.Find("DarkFantasy/Meadow Shared Wind");if(!ground||!rock||!shader||ShaderUtil.ShaderHasError(shader)||!Shader.Find("DarkFantasy/Terrain Rock Triplanar")||ShaderUtil.ShaderHasError(Shader.Find("DarkFantasy/Terrain Rock Triplanar")))throw new InvalidOperationException("Existing ground/stone/meadow assets required");
   var roots=scene.GetRootGameObjects();if(roots.Any(r=>r.name==RootName&&r.activeSelf))throw new InvalidOperationException("Continuous terrain already exists. Use UpdateGeometryOnly; never restore stale author poses over user edits.");if(!roots.Any(r=>r.name==OvernightEnvironmentPass.RootName))throw new InvalidOperationException("Apply overnight map pose before remodel");
   string run=Art+"/Pass_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");Directory.CreateDirectory(run);AssetDatabase.Refresh();if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed");
   var root=new GameObject(RootName);Undo.RegisterCreatedObjectUndo(root,"Continuous terrain remodel");var renderers=new List<OvernightEnvironmentState.Visibility>();var colliders=new List<OvernightEnvironmentState.Collision>();var poses=new List<OvernightEnvironmentState.Pose>();
   var scopes=roots.Where(r=>ScopeNames.Contains(r.name)).ToArray();
   foreach(var scope in scopes)
   {
    foreach(var r in scope.GetComponentsInChildren<Renderer>(false))if(r.enabled&&IsOldTerrain(r.transform)){renderers.Add(new OvernightEnvironmentState.Visibility{target=r,enabled=true});r.enabled=false;}
    foreach(var c in scope.GetComponentsInChildren<Collider>(false))if(c.enabled&&!c.isTrigger&&IsOldTerrain(c.transform)){colliders.Add(new OvernightEnvironmentState.Collision{target=c,enabled=true});c.enabled=false;}
   }
   var rockCopy=new Material(rock);rockCopy.shader=Shader.Find("DarkFantasy/Terrain Rock Triplanar");AssetDatabase.CreateAsset(rockCopy,run+"/CliffRock.mat");
   var geometry=BuildGeometry();AssetDatabase.CreateAsset(geometry.Mesh,run+"/ContinuousTerrain.asset");var surface=new GameObject("Relief | Continuous authoritative terrain");surface.transform.SetParent(root.transform,false);surface.AddComponent<MeshFilter>().sharedMesh=geometry.Mesh;surface.AddComponent<MeshRenderer>().sharedMaterials=new[]{ground,rockCopy};surface.AddComponent<MeshCollider>().sharedMesh=geometry.Mesh;
   Physics.SyncTransforms();int grounded=0;
   foreach(var scope in scopes)GroundChildren(scope.transform,poses,ref grounded);
   root.AddComponent<OvernightEnvironmentState>().Configure(poses.ToArray(),renderers.ToArray(),colliders.ToArray());Physics.SyncTransforms();int blades=OvernightMeadowBuilder.Build(root.transform,run,shader,"Relief | Continuous authoritative terrain");
   foreach(var scope in scopes)VegetationWindPass.Apply(scope.transform);
   AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);Debug.Log($"[DarkFantasy] Continuous terrain: {geometry.Vertices.Count} shared vertices, {(geometry.TopIndices.Length+geometry.CoastIndices.Length)/3} triangles; retired {renderers.Count} renderers/{colliders.Count} colliders; grounded {grounded} rigid props; {blades} grass blades. Native overlap/route/tree checks required.");
  }
  static void Record(Transform t,List<OvernightEnvironmentState.Pose> poses){if(!poses.Any(p=>p.target==t))poses.Add(new OvernightEnvironmentState.Pose{target=t,position=t.position,rotation=t.rotation});}
  static void GroundChildren(Transform group,List<OvernightEnvironmentState.Pose> poses,ref int count)
  {
   foreach(Transform t in group)
   {
    if(!t.gameObject.activeSelf||IsOldTerrain(t))continue;
    bool plant=OvernightEnvironmentPass.IsPlantRoot(t.name);bool rock=t.name.Contains("Rock_");
    bool rigid=plant||rock||t.name.Contains("sign mount")||t.GetComponent<SheepFlockHabitat>()||t.GetComponent<MagicalWayfindingSign>()||t.name=="Stone portal | continuous R6"||t.name=="Portal R4 volume";
    if(!rigid&&!t.GetComponent<Renderer>()&&!t.GetComponent<Collider>()&&t.childCount>0){GroundChildren(t,poses,ref count);continue;}
    var p=t.position;if(!InSurface(p.x,p.z)||p.y< -12)continue;
    float delta=Height(p.x,p.z)-OvernightEnvironmentPass.HeightOffset(p.x,p.z);
    if(plant||rock)
    {
     float low=float.PositiveInfinity;Vector3 foot=p;
     foreach(var mf in t.GetComponentsInChildren<MeshFilter>(false))if(mf.sharedMesh)foreach(var vertex in mf.sharedMesh.vertices){var world=mf.transform.TransformPoint(vertex);if(world.y<low){low=world.y;foot=world;}}
     if(float.IsInfinity(low)||!InSurface(foot.x,foot.z))continue;
     delta=Height(foot.x,foot.z)-low-.035f;
    }
    if(Mathf.Abs(delta)>.0001f){Record(t,poses);t.position+=Vector3.up*delta;count++;}
   }
  }
 }
}
