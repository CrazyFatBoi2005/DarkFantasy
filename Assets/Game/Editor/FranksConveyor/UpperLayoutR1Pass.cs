using DarkFantasy.FranksConveyor;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
namespace DarkFantasy.EditorTools
{
 [InitializeOnLoad] public static class UpperLayoutR1Pass
 {
  const string Out="output/upper-layout-r1";
  static UpperLayoutR1Pass(){EditorApplication.update+=Poll;}
  static void Poll(){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating||!File.Exists(Out+"/request.txt"))return;var action=File.ReadAllText(Out+"/request.txt").Trim();File.Delete(Out+"/request.txt");try{if(action=="inspect")Inspect();else if(action=="apply")Apply();else if(action=="review")Review();else if(action=="diagnose")Diagnose();else if(action=="finish")Finish();else if(action=="polish")Polish();else if(action=="junctions")Junctions();else if(action=="banks")Banks();else if(action=="shedseat")ShedSeat();else if(action=="trimjunction")TrimJunction();else if(action=="pathuv")PathUV();else if(action=="coasttaper")CoastTaper();else if(action=="standardrebuild"){foreach(var p in GameObject.Find(Marker).GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>())if(!WaypointPathEditor.BuildAndSave(p,AssetDatabase.GetAssetPath(p.GeneratedMesh),out var msg))throw new Exception(msg);EditorSceneManager.SaveScene(SceneManager.GetActiveScene());}else if(action=="surfaceprobe"){var rr=GameObject.Find(Marker).GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>().Select(p=>p.GetComponent<Renderer>()).ToArray();foreach(var r in rr)r.enabled=false;Capture("yard-terrain-only",V(0,7.65f,22),V(0,-3,72));foreach(var r in rr)r.enabled=true;}else if(action=="reopen"){EditorSceneManager.OpenScene(SceneManager.GetActiveScene().path);Review();}else throw new Exception("Unknown action");File.WriteAllText(Out+"/result.txt",DateTime.UtcNow+" "+action+" OK");}catch(Exception e){File.WriteAllText(Out+"/result.txt",e.ToString());}}
  static void Inspect()
  {
   var scene=SceneManager.GetActiveScene();var lines=new List<string>{scene.path+" dirty="+scene.isDirty};
   foreach(var root in scene.GetRootGameObjects())
   {
    lines.Add("ROOT "+root.name+" "+root.transform.position+" active="+root.activeSelf);
    foreach(Transform t in root.transform)
    {
     if(!t.gameObject.activeInHierarchy)continue;
     var rr=t.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();Bounds b=rr.Length>0?rr[0].bounds:new Bounds(t.position,Vector3.zero);foreach(var r in rr)b.Encapsulate(r.bounds);
     lines.Add("  "+t.name+" pos="+t.position+" bounds="+b+" components="+string.Join(",",t.GetComponents<Component>().Where(c=>c).Select(c=>c.GetType().Name)));
    }
   }
   foreach(var f in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FenceRoute>(true)))lines.Add("FENCE "+f.name+" "+string.Join(" -> ",f.Points.Select(p=>p.position.ToString("F2"))));
   File.WriteAllLines(Out+"/scene.txt",lines);
  }
  const string Marker="Upper farm | author layout R1";
  const string Art="Assets/Game/Art/UpperLayoutR1";
  static MeshCollider oldGround,newGround;
  static string run;
  static int moved,meshes;
  static readonly Dictionary<int,float> sourceEdges=new Dictionary<int,float>(),sourceWest=new Dictionary<int,float>(),eastHeights=new Dictionary<int,float>(),westHeights=new Dictionary<int,float>();
  static readonly Vector3[] MainIntro={V(0,-6,-110),V(0,-6,-96),V(-3,-4,-79),V(2,-2,-62),V(1,-1,-48),V(0,-1,-36),V(0,3,-20),V(0,6,-7),V(0,6,-4)};
  static readonly Vector3[] Yard={V(0,6,19.5f),V(0,6,26),V(-13,5.6f,31),V(-18,4.2f,38),V(-8,2.3f,44),V(9,1,48),V(17,.5f,55),V(13,-2,62),V(3,-4.5f,68),V(-5,-6,74),V(-5,-6,78),V(0,-6,81),V(0,-6,85.8f)};
  static readonly Vector3[] Overlook={V(1,-1,-62),V(17,-1,-51),V(32,-.8f,-41),V(40,.2f,-30),V(30,2,-21),V(14,4.5f,-12),V(0,6,-7)};
  static readonly Vector3[] Forest={V(-3,-4,-79),V(-12,-3,-72),V(-23,-2,-64),V(-29,-1,-57)};
  static readonly Vector3[] Toilet={V(0,6,24),V(-9,6,25),V(-18,6,24),V(-21,6,22)};
  static readonly Vector3[] NearShed={V(0,6,24),V(8,6,22),V(23,6,22),V(27,6,24),V(27,4.7f,31)};
  static readonly Vector3[] FarShed={V(3,-4.5f,68),V(12,-5,73),V(22,-6,78)};
  static readonly Vector3[] PenAisle={V(-14,-6,60),V(-14,-6,88)};
  static readonly Vector3[] PenLink={V(-5,-6,74),V(-14,-6,74)};
  static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
  static float Smooth(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
  static float OldY(float x,float z)
  {
   if(!oldGround.Raycast(new Ray(V(x,100,z),Vector3.down),out var hit,160))return TerrainRemodelPass.HillHeight(x,z);
   return hit.point.y;
  }
  static float LedgeShift(float x,float z)
  {int row=Mathf.FloorToInt(z*2);float edge=sourceEdges.TryGetValue(row,out var a)&&sourceEdges.TryGetValue(row+1,out var b)?Mathf.Lerp(a,b,z*2-row):TerrainRemodelPass.HillCoastTopX(z);float blend=Smooth(-64,-52,z)*(1-Smooth(-25,-10,z));return Mathf.Max(0,48-edge)*blend*Smooth(edge-10,edge,x);}
  static Vector3 Map(Vector3 p){p.x+=LedgeShift(p.x,p.z);return p;}
  static float Height(float x,float z)
  {
   if(z<=-96)return OldY(x,z);
   if(z<-55)return Mathf.Lerp(-6,-1,Smooth(-96,-55,z));
   if(z<-36)return -1;
   if(z<-7)return Mathf.Lerp(-1,6,Smooth(-36,-7,z));
   if(z<=24)return 6;
   float h=z<45?Mathf.Lerp(6,1,Smooth(24,45,z)):z<54?1:Mathf.Lerp(1,-6,Smooth(54,77,z));
   // Lower west livestock deck is level. Its bank is deliberately outside the winding work lane.
   float pen=Smooth(47,58,z)*(1-Smooth(-13,-8,x));h=Mathf.Lerp(h,-6,pen);
   // Keep the existing physical feed slide's upper/lower support heights intact.
   float chute=(1-Smooth(2.4f,4.5f,Mathf.Abs(x-14.1f)))*Smooth(21,24,z)*(1-Smooth(39,43,z));
   h=Mathf.Lerp(h,OldY(x,z),chute);
   float shed=(1-Smooth(5,9,Mathf.Abs(x-24)))*(1-Smooth(35,43,z));float shedY=Mathf.Lerp(6,4.7f,Smooth(24,28,z));h=Mathf.Lerp(h,shedY,shed);
   h=Mathf.Lerp(h,-6,Smooth(19,22,x)*Smooth(68,72,z));
   return h;
  }
  static float GroundY(float x,float z)
  {if(!newGround.Raycast(new Ray(V(x,100,z),Vector3.down),out var h,160))throw new Exception("Missing new ground "+x+","+z);return h.point.y;}
  static float Distance(Vector3 p,Vector3[] line,out float along,out float height)
  {
   float best=1e9f,total=0;along=0;height=0;
   for(int i=1;i<line.Length;i++){var a=line[i-1];var b=line[i];var d=new Vector2(b.x-a.x,b.z-a.z);float len=d.magnitude;float t=Mathf.Clamp01(Vector2.Dot(new Vector2(p.x-a.x,p.z-a.z),d)/(len*len));float dist=Vector2.Distance(new Vector2(p.x,p.z),new Vector2(a.x,a.z)+d*t);if(dist<best){best=dist;along=total+t*len;height=Mathf.Lerp(a.y,b.y,t);}total+=len;}
   return best;
  }
  static readonly Vector3[][] Lines={MainIntro,Yard,Overlook,Forest,Toilet,NearShed,FarShed,PenAisle,PenLink};
  static float RoadDistance(Vector3 p,out float width,out float along)
  {
   float d=1e9f;width=1;along=0;
   for(int i=0;i<Lines.Length;i++){float v=Distance(p,Lines[i],out var a,out _);float w=i==0?3.15f:i==1?1.5f:.95f;if(v-w<d-width){d=v;width=w;along=a;}}
   return d;
  }
  static void SetMesh(MeshFilter mf,Mesh mesh,string label)
  {
   mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,run+"/"+label+"_"+(meshes++)+".asset");Undo.RecordObject(mf,"Install author layout mesh");mf.sharedMesh=mesh;
   var c=mf.GetComponent<MeshCollider>();if(c){Undo.RecordObject(c,"Match author layout collision");c.sharedMesh=null;c.sharedMesh=mesh;}
  }
  static Transform Zone(Transform parent,string name){var go=new GameObject(name);go.transform.SetParent(parent,false);Undo.RegisterCreatedObjectUndo(go,"Author layout");return go.transform;}
  static void Hide(Transform t){foreach(var r in t.GetComponentsInChildren<Renderer>(true)){Undo.RecordObject(r,"Retire overlapping layout");r.enabled=false;}foreach(var c in t.GetComponentsInChildren<Collider>(true)){Undo.RecordObject(c,"Retire old layout collision");c.enabled=false;}}
  static void Move(Transform t,Vector3 p,Quaternion? rotation=null)
  {
   var delta=p-t.position;Undo.RecordObject(t,"Seat original assembly on author layout");t.position=p;if(rotation.HasValue)t.rotation=rotation.Value;
   foreach(var wind in t.GetComponentsInChildren<VegetationWind>(true)){var so=new SerializedObject(wind);so.FindProperty("anchor").vector3Value+=delta;so.ApplyModifiedProperties();}
   PrefabUtility.RecordPrefabInstancePropertyModifications(t);moved++;
  }
  static void GroundRigid(Transform t)
  {
   if(!t.gameObject.activeInHierarchy || t.GetComponent<FenceRoute>())return;
   if(t.name.Contains("Wayfinding destination") || t.name.Contains("Distant castle"))return;
   bool visible=t.GetComponent<Renderer>() && t.GetComponent<Renderer>().enabled;
   bool collision=t.GetComponent<Collider>() && t.GetComponent<Collider>().enabled;
   bool assembly=t.GetComponent<VegetationWind>() || t.GetComponent<Rigidbody>();
   if(!visible&&!collision&&!assembly){foreach(Transform c in t)GroundRigid(c);return;}
   if(!visible&&!collision && !t.GetComponentsInChildren<Renderer>().Any(r=>r.enabled))return;
   var p=t.position;
   if(p.z<=-96 || p.z>=98 || p.y<-13 || (p.z>=-7 && p.z<=24))return;
   if(t.name.Contains("Natural cliff")||t.name.Contains("plateau")||t.name.Contains("Winding trail")||t.name.Contains("ground"))return;
   if(!oldGround.Raycast(new Ray(V(p.x,100,p.z),Vector3.down),out var h,150))return;
   var q=Map(p);q.y+=GroundY(q.x,q.z)-h.point.y;Move(t,q);
  }
  static void Apply()
  {
   var scene=SceneManager.GetActiveScene();if(scene.name!="FranksConveyor"||scene.isDirty)throw new Exception("Saved farm required");
   var roots=scene.GetRootGameObjects();if(roots.Any(g=>g.name==Marker))throw new Exception("Already applied");
   var all=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
   var terrain=all.Single(t=>t.name=="Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();newGround=terrain.GetComponent<MeshCollider>();
   GameObject oldObj=null;
   run=Art+"/Run_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss");Directory.CreateDirectory(run);AssetDatabase.Refresh();
   if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new Exception("Backup failed");
   oldObj=new GameObject("Author layout old ground audit");oldGround=oldObj.AddComponent<MeshCollider>();oldGround.sharedMesh=terrain.sharedMesh;Physics.SyncTransforms();
   Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();Undo.SetCurrentGroupName("Upper farm author layout R1");
   bool batching=false;
   try
   {
    var root=Zone(null,Marker);meshes=0;moved=0;AssetDatabase.StartAssetEditing();batching=true;
    var mesh=UnityEngine.Object.Instantiate(terrain.sharedMesh);var vv=mesh.vertices;var top=new HashSet<int>(mesh.GetTriangles(0));var uv=mesh.uv;var uv2=mesh.uv2;
    sourceEdges.Clear();sourceWest.Clear();eastHeights.Clear();westHeights.Clear();foreach(int i in top){int row=Mathf.RoundToInt(vv[i].z*2);if(!sourceEdges.ContainsKey(row)||sourceEdges[row]<vv[i].x){sourceEdges[row]=vv[i].x;eastHeights[row]=vv[i].y;}if(!sourceWest.ContainsKey(row)||sourceWest[row]>vv[i].x){sourceWest[row]=vv[i].x;westHeights[row]=vv[i].y;}}
    for(int i=0;i<vv.Length;i++)
    {
     var p=vv[i];var q=Map(p);if(top.Contains(i)){q.y=Height(p.x,p.z);float d=RoadDistance(q,out var width,out var along);uv[i]=new Vector2(d,along);uv2[i]=new Vector2(999,width);}
     else {int row=Mathf.RoundToInt(p.z*2);var table=p.x<0?westHeights:eastHeights;if(table.TryGetValue(row,out var rimY)){float factor=Mathf.Clamp01((p.y+30)/Mathf.Max(1,rimY+30));q.y=p.y+(Height(p.x,p.z)-rimY)*factor;}}
     vv[i]=q;
    }
    mesh.vertices=vv;mesh.uv=uv;mesh.uv2=uv2;mesh.RecalculateNormals();SetMesh(terrain,mesh,"Terrain");Physics.SyncTransforms();
    // Retire only previous authored lane/bed overlays. Terrain now owns coherent path masks.
    foreach(var t in all.Where(t=>t.name=="Lift approach | editable path points" || t.name=="01 | Winding lane and north livestock service aisle"||t.name=="04 | Garden soil follows the lower shelf"||t.name=="05 | Garden aisle clearance and sack slide contact"||t.name=="05 | Upper work lane and seated garden fixtures"))Hide(t);
    foreach(var rootName in new[]{"01 | Cliff and forest approach","14 | Worn earth vegetation and wind","Forest approach | studio pass","Reference one | forest and valley","Overnight | relief and meadow r1","Terrain | Meshy tree root collars","Night Meshy | scene review candidates"})
    {var scope=roots.FirstOrDefault(g=>g.name==rootName);if(scope)foreach(Transform t in scope.transform)GroundRigid(t);}
    // Rigid stones of the perimeter use the same delta as the terrain, while large low-poly surfaces deform with it.
    var edge=all.First(t=>t.name=="02 | High stone perimeter and terraced banks");
    foreach(Transform t in edge){if(t.name.StartsWith("Short ")){Hide(t);continue;}DeformSurface(t);}
    var farm=roots.Single(g=>g.name=="04 | Spacious surface farm").transform;
    foreach(Transform t in farm)
    {
     if(t.name=="Service awning"||t.name=="Awning support"){Hide(t);continue;}
     if(t.name=="Farm livestock | static pig and hen review"){foreach(Transform child in t)MovePenPiece(child);continue;}
     if(t.name=="Ordinary sheep"||t.name=="Trough"||t.name=="Trough water"||t.GetComponent<DarkFantasy.FranksConveyor.ConveyorInteraction>()||t.name=="Pump handle"||t.name.StartsWith("Sign | КОРМ")){if(t.position.z>40&&t.position.z<57)MovePenPiece(t);else GroundRigid(t);}
     else if(t.name=="Vegetable bed")Hide(t);
     else if(t.name=="Cabbage"){var p=t.position;float x=23+(p.x-13)*.6f,z=43+(p.z-54)*.55f;Move(t,V(x,GroundY(x,z)+p.y-OldY(p.x,p.z),z));}
     else GroundRigid(t);
    }
    MoveLift(roots.Single(g=>g.name=="07 | Rune freight room").transform);
    foreach(Transform t in roots.Single(g=>g.name=="12 | Far yard freight house and approach").transform)
     if(t.name=="Lamp bracket"||t.name=="Lamp glow"||t.name=="Warm pool")Move(t,t.position+Vector3.down*6);
    // Grass retains its authored clumps and colours; only its roots and route exclusions change.
    foreach(var mf in terrain.transform.parent.GetComponentsInChildren<MeshFilter>().Where(f=>f.name.StartsWith("Meadow chunk")))RefitMeadow(mf);
    RefitOrchard(all);
    BuildBuildings(root,roots,all);
    BuildGarden(root,all);
    AssetDatabase.StopAssetEditing();batching=false;
    BuildRoutes(root);
    RebuildFences(root,all);
    RefitHabitats(root,farm);
    ClearRoutes(roots);
    Physics.SyncTransforms();AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
    File.WriteAllText(Out+"/applied.txt",$"{DateTime.UtcNow:O} {moved} assemblies seated, {meshes} meshes. House/portal anchors kept; lift upper -6, lower unchanged. Backup {run}/Before.unity");
    Undo.CollapseUndoOperations(undo);
   }
   catch {try{Capture("failure-plan",V(0,180,-40),V(0,0,-40),90,true,90);Capture("failure-yard",V(52,35,45),V(-2,0,57));}catch{}Undo.RevertAllDownToGroup(undo);throw;}
   finally{if(batching)AssetDatabase.StopAssetEditing();UnityEngine.Object.DestroyImmediate(oldObj);oldGround=null;EditorSceneManager.SaveScene(scene);}
  }
  static Vector3 PenMap(Vector3 p,int which)
  {float left=-29+which*12.8f;return V(-17.3f-(p.z-43)*.9f,-6,59+which*10.5f+(p.x-left)*.85f);}
  static void MovePenPiece(Transform t)
  {
   var p=t.position;int which=p.x<-16.2f?0:p.x<-3.4f?1:2;var q=PenMap(p,which);q.y=p.y-OldY(p.x,p.z)-6;
   Move(t,q,Quaternion.Euler(0,-90,0)*t.rotation);
   var habitat=t.GetComponent<SheepFlockHabitat>();if(habitat){var so=new SerializedObject(habitat);so.FindProperty("halfSize").vector2Value=new Vector2(3.8f,3.6f);so.ApplyModifiedProperties();}
  }
  static void DeformSurface(Transform t)
  {
   var mf=t.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)return;
   var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var vv=mesh.vertices;
   for(int i=0;i<vv.Length;i++){var p=t.TransformPoint(vv[i]);if(p.z>24&&p.z<99){p.y+=Height(p.x,p.z)-OldY(p.x,p.z);vv[i]=t.InverseTransformPoint(p);}}
   mesh.vertices=vv;mesh.RecalculateNormals();
   var pb=t.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();if(pb)Undo.DestroyObjectImmediate(pb);
   SetMesh(mf,mesh,"Perimeter");
   // Box collision remains valid for short bays; put its center at the new physical bank.
   var box=t.GetComponent<BoxCollider>();if(box){Undo.RecordObject(box,"Seat perimeter box");var center=t.TransformPoint(box.center);center.y+=Height(center.x,center.z)-OldY(center.x,center.z);box.center=t.InverseTransformPoint(center);}
  }
  static void RefitMeadow(MeshFilter mf)
  {
   var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var v=mesh.vertices;var uv=mesh.uv;var keep=new List<int>();var accepted=new bool[v.Length];
   for(int i=0;i+4<v.Length;i+=5){var p=mf.transform.TransformPoint((v[i]+v[i+1])*.5f);var q=Map(p);q.y=GroundY(q.x,q.z)+.006f;float d=RoadDistance(q,out var width,out _);bool clear=d<width+.45f||q.z>57&&q.x<-15&&q.x>-31||q.z>73&&q.x>19&&q.x<31;var offset=mf.transform.InverseTransformVector(q-p);for(int j=i;j<i+5;j++){v[j]+=offset;uv[j].x=q.y;accepted[j]=!clear;}}
   var tris=mesh.triangles;for(int i=0;i<tris.Length;i+=3)if(accepted[tris[i]]&&accepted[tris[i+1]]&&accepted[tris[i+2]])keep.AddRange(new[]{tris[i],tris[i+1],tris[i+2]});
   mesh.vertices=v;mesh.uv=uv;mesh.triangles=keep.ToArray();SetMesh(mf,mesh,"Meadow");
  }
  static void MoveLift(Transform root)
  {
   var lift=root.GetComponentInChildren<DarkFantasy.FranksConveyor.RuneFreightLift>();var so=new SerializedObject(lift);var upper=so.FindProperty("upper").vector3Value;if(Mathf.Abs(upper.y)>.01f)throw new Exception("Unexpected upper lift datum");upper.y=-6;so.FindProperty("upper").vector3Value=upper;so.ApplyModifiedProperties();
   foreach(Transform t in root)
   {
    if(t.name=="Moving room"||t.name=="Stone lift | building"||t.name=="Upper landing front gate"||t.name=="Call lift from yard"||t.name=="Upper rear landing"||t.name=="Call landing footing"||t.name=="Stone threshold | fixed landing"&&t.position.y>-5)Move(t,t.position+Vector3.down*6);
    if(t.name.Contains("below-ground render only")){var mf=t.GetComponent<MeshFilter>();var m=UnityEngine.Object.Instantiate(mf.sharedMesh);var v=m.vertices;for(int i=0;i<v.Length;i++){var p=t.TransformPoint(v[i]);p.y=Mathf.Min(p.y,-6);v[i]=t.InverseTransformPoint(p);}m.vertices=v;m.RecalculateNormals();SetMesh(mf,m,"ShaftTop");}
   }
  }
  static Material Mat(string name)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/"+name+".mat");
  static Transform Block(Transform parent,string name,Vector3 center,Vector3 size,Material mat,Quaternion? rot=null)
  {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.SetPositionAndRotation(center,rot??Quaternion.identity);go.transform.localScale=size;go.GetComponent<Renderer>().sharedMaterial=mat;Undo.RegisterCreatedObjectUndo(go,"Author layout joinery");return go.transform;}
  static void RefitOrchard(Transform[] all)
  {
   var trees=all.Where(t=>t.name=="CommonTree_2"&&t.gameObject.activeInHierarchy&&t.position.z>40&&t.position.z<95&&t.GetComponent<Renderer>()&&t.GetComponent<Renderer>().enabled).ToArray();
   int i=0;foreach(var t in trees){var p=t.position;float x=26+(i%2)*5,z=41+(i/2)*7;float oldFloor=GroundY(p.x,p.z);Move(t,V(x,GroundY(x,z)+(p.y-oldFloor),z));i++;}
  }
  static void RefitHabitats(Transform root,Transform farm)
  {
   var sheep=farm.GetComponentsInChildren<DarkFantasy.Tests.SheepWanderAgent>();
   foreach(var old in farm.GetComponentsInChildren<SheepFlockHabitat>())Undo.DestroyObjectImmediate(old);
   for(int pen=0;pen<3;pen++)
   {
    float z=59+pen*10.5f;var center=Zone(root,"Livestock habitat "+pen);center.position=V(-23.15f,-6,z+4.5f);
    var habitat=center.gameObject.AddComponent<SheepFlockHabitat>();var so=new SerializedObject(habitat);var flock=sheep.Where(s=>s.transform.position.z>=z&&s.transform.position.z<z+9).ToArray();if(flock.Length!=4)throw new Exception("Expected4 sheep in pen"+pen);
    so.FindProperty("halfSize").vector2Value=new Vector2(4.8f,3.5f);var list=so.FindProperty("flock");list.arraySize=flock.Length;for(int i=0;i<flock.Length;i++)list.GetArrayElementAtIndex(i).objectReferenceValue=flock[i];so.ApplyModifiedProperties();
   }
  }
  static void BuildGarden(Transform root,Transform[] all)
  {
   var source=all.First(t=>t.name=="Vegetable bed").GetComponent<Renderer>().sharedMaterial;
   for(int row=0;row<4;row++)
   {
    var go=Zone(root,"Reused garden bed "+row);var vertices=new List<Vector3>();var tris=new List<int>();var uv=new List<Vector2>();
    for(int i=0;i<=28;i++){float z=42.4f+i*.5f,x=23+row*3;vertices.Add(V(x-.7f,GroundY(x-.7f,z)+.05f,z));vertices.Add(V(x+.7f,GroundY(x+.7f,z)+.05f,z));uv.Add(new Vector2(0,i*.25f));uv.Add(new Vector2(1,i*.25f));if(i>0){int a=(i-1)*2;tris.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});}}
    var m=new Mesh();m.SetVertices(vertices);m.SetTriangles(tris,0);m.SetUVs(0,uv);m.RecalculateNormals();go.gameObject.AddComponent<MeshRenderer>().sharedMaterial=source;SetMesh(go.gameObject.AddComponent<MeshFilter>(),m,"Garden");
   }
  }
  static void BuildBuildings(Transform root,GameObject[] roots,Transform[] all)
  {
   var house=roots.Single(g=>g.name=="02 | Compact house shell").transform;
   var near=Zone(root,"Narrow shed | east rear courtyard");
   foreach(var t in house.Cast<Transform>().Where(t=>t.name.StartsWith("Woodshed")).ToArray())
   {var p=t.position;var copy=UnityEngine.Object.Instantiate(t.gameObject,near);Undo.RegisterCreatedObjectUndo(copy,"Reuse annex kit for separate shed");copy.name=t.name;var q=V(23+(p.x-14),GroundY(23,31)+(p.y-6),31+(p.z-5));Move(copy.transform,q);}
   var wood=Mat("Old_oak");var stone=Mat("Damp_foundation_stone");var slate=Mat("Weathered_limestone");
   float y=GroundY(23,31);Block(near,"Shed rear planks",V(21,y+1.3f,31),V(.2f,2.6f,7),wood);Block(near,"Shed end planks",V(23,y+1.3f,34.4f),V(4,2.6f,.2f),wood);
   var far=Zone(root,"Long shed | east lower yard");y=GroundY(26,80);
   // Reuse existing awning roof mesh; normalize actual mesh bounds to avoid ProBuilder scale multiplication.
   var source=all.Single(t=>t.name=="Service awning");var clone=UnityEngine.Object.Instantiate(source.gameObject,far);clone.name="Reused slate roof | correctly sized";Undo.RegisterCreatedObjectUndo(clone,"Reuse service roof");var pb=clone.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();if(pb)UnityEngine.Object.DestroyImmediate(pb);clone.GetComponent<Renderer>().enabled=true;
   var bounds=clone.GetComponent<MeshFilter>().sharedMesh.bounds;clone.transform.rotation=Quaternion.identity;clone.transform.localScale=V(8/bounds.size.x,.3f/bounds.size.y,16/bounds.size.z);clone.transform.position=V(26,y+3.2f,80)-Vector3.Scale(bounds.center,clone.transform.localScale);
   Block(far,"Grounded long shed floor",V(26,y-.1f,80),V(8,.2f,16),stone);
   foreach(float z in new[]{73f,80,87})foreach(float x in new[]{22.3f,29.7f})Block(far,"Timber support",V(x,y+1.5f,z),V(.26f,3,.26f),wood);
   Block(far,"Long shed rear wall",V(29.8f,y+1.5f,80),V(.22f,3,16),wood);foreach(float z in new[]{72.1f,87.9f})Block(far,"Shed end",V(26,y+1.5f,z),V(8,3,.22f),wood);
   var toilet=Zone(root,"Toilet | west upper yard");y=GroundY(-21,24);
   Block(toilet,"Old privy foundation",V(-21,y,24),V(2.1f,.18f,2.25f),stone);
   Block(toilet,"Privy left wall",V(-22,y+1.2f,24),V(.16f,2.4f,2.2f),wood);Block(toilet,"Privy right wall",V(-20,y+1.2f,24),V(.16f,2.4f,2.2f),wood);Block(toilet,"Privy back wall",V(-21,y+1.2f,25),V(2.1f,2.4f,.16f),wood);Block(toilet,"Privy door",V(-21,y+1.15f,22.95f),V(1.8f,2.25f,.14f),wood);Block(toilet,"Privy sloping roof",V(-21,y+2.52f,24),V(2.45f,.17f,2.65f),slate,Quaternion.Euler(9,0,0));
  }
  static void BuildRoutes(Transform root)
  {
   var zone=Zone(root,"Paths | main and optional author branches");var material=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/GroundRoadR1/TravelledGround.mat");
   string[] names={"Main approach","Winding backyard descent","Coastal overlook loop","Forest branch","Toilet branch","Narrow shed branch","Lower shed branch","Livestock service aisle","Livestock aisle connection"};
   var errors=new List<string>();
   for(int i=0;i<Lines.Length;i++)
   {
    var go=Zone(zone,names[i]);var path=go.gameObject.AddComponent<DarkFantasy.Paths.WaypointPath>();var so=new SerializedObject(path);so.FindProperty("width").floatValue=i==0?5.8f:i==1?2.8f:1.75f;so.FindProperty("cornerRadius").floatValue=i<=2?4f:1.8f;so.FindProperty("sampleSpacing").floatValue=.25f;so.FindProperty("maximumSlope").floatValue=40;so.FindProperty("surfaceOffset").floatValue=.012f;so.FindProperty("maximumGroundDeviation").floatValue=.13f;so.FindProperty("material").objectReferenceValue=material;so.FindProperty("groundColliders").arraySize=1;so.FindProperty("groundColliders").GetArrayElementAtIndex(0).objectReferenceValue=newGround;var list=so.FindProperty("points");list.arraySize=Lines[i].Length;
    for(int j=0;j<Lines[i].Length;j++){var point=Zone(go,"Point "+j);point.position=Lines[i][j];point.position=V(point.position.x,GroundY(point.position.x,point.position.z),point.position.z);list.GetArrayElementAtIndex(j).objectReferenceValue=point;}so.ApplyModifiedProperties();
    if(!WaypointPathEditor.BuildAndSave(path,run+"/Path_"+i+".asset",out var message))errors.Add(names[i]+": "+message);
   }
   if(errors.Count>0)throw new Exception(string.Join("\n",errors));
  }
  static Vector3[] Refined(Vector3[] source)
  {
   var result=new List<Vector3>{source[0]};
   void Segment(Vector3 a,Vector3 b,int depth)
   {bool split=false;for(int k=1;k<4;k++){var p=Vector3.Lerp(a,b,k/4f);if(Mathf.Abs(GroundY(p.x,p.z)-p.y)>.08f)split=true;}
    if(split&&depth<7&&Vector2.Distance(new Vector2(a.x,a.z),new Vector2(b.x,b.z))>.4f){var mid=(a+b)*.5f;mid.y=GroundY(mid.x,mid.z);Segment(a,mid,depth+1);Segment(mid,b,depth+1);}else result.Add(b);}
   for(int i=1;i<source.Length;i++){var a=source[i-1];a.y=GroundY(a.x,a.z);var b=source[i];b.y=GroundY(b.x,b.z);Segment(a,b,0);}result[0]=V(source[0].x,GroundY(source[0].x,source[0].z),source[0].z);return result.ToArray();
  }
  static void MakeFence(Transform root,string name,Vector3[] points,int seed)
  {
   points=Refined(points);var go=Zone(root,name);var route=go.gameObject.AddComponent<FenceRoute>();var so=new SerializedObject(route);so.FindProperty("bank").objectReferenceValue=AssetDatabase.LoadAssetAtPath<FenceBank>("Assets/Game/Art/FarmFences/FarmFenceBank.asset");so.FindProperty("seed").intValue=seed;so.FindProperty("snapToGround").boolValue=true;so.FindProperty("maxSlope").floatValue=55;so.FindProperty("groundTolerance").floatValue=.25f;so.FindProperty("ground").arraySize=1;so.FindProperty("ground").GetArrayElementAtIndex(0).objectReferenceValue=newGround;
   so.FindProperty("endPost").boolValue=Vector3.Distance(points[0],points[points.Length-1])>.1f;
   so.FindProperty("points").arraySize=points.Length;for(int i=0;i<points.Length;i++){var p=Zone(go,"Point "+i);p.position=points[i];p.gameObject.AddComponent<FencePoint>();so.FindProperty("points").GetArrayElementAtIndex(i).objectReferenceValue=p;}so.ApplyModifiedProperties();FenceRouteEditor.Build(route);
  }
  static void RebuildFences(Transform root,Transform[] all)
  {
   var fenceRoot=all.Single(t=>t.name=="Farm fences | authored routes");
   foreach(var f in fenceRoot.GetComponentsInChildren<FenceRoute>().ToArray())
   {
    int id=int.Parse(f.name.Substring(f.name.Length-2));
    if(id<=2||id>=7||id==4||id==5){Undo.DestroyObjectImmediate(f.gameObject);continue;}
    if(id==6)continue;
    var points=f.Points.Select(p=>{var q=Map(p.position);q.y=GroundY(q.x,q.z);return q;}).ToArray();
    var refined=Refined(points);var fs=new SerializedObject(f);fs.FindProperty("points").arraySize=refined.Length;var former=f.Points.ToArray();
    for(int j=0;j<refined.Length;j++){var p=Zone(f.transform,"Author point "+j);p.position=refined[j];p.gameObject.AddComponent<FencePoint>();fs.FindProperty("points").GetArrayElementAtIndex(j).objectReferenceValue=p;}fs.ApplyModifiedProperties();foreach(var p in former)Undo.DestroyObjectImmediate(p.gameObject);
    try{FenceRouteEditor.Build(f);}catch(Exception e){throw new Exception(f.name+": "+e.Message,e);}
   }
   for(int pen=0;pen<3;pen++)
   {
    float z=59+pen*10.5f;MakeFence(fenceRoot,"Livestock pen "+pen,new[]{V(-29,-6,z),V(-17.3f,-6,z),V(-17.3f,-6,z+9),V(-29,-6,z+9),V(-29,-6,z)},100+pen);
   }
   MakeFence(fenceRoot,"Upper terrace bank",new[]{V(-30,6,28),V(-27,5.7f,30),V(-23,5.5f,32),V(-21,4.9f,36)},111);
   MakeFence(fenceRoot,"Middle terrace bank",new[]{V(-10,1,51),V(-3,1,53),V(4,1,55),V(7,.4f,58)},112);
   var coast=new List<Vector3>();for(float z=-93;z<=-19.5f;z+=1.5f)
   {
    float top=Height(0,z),edgeX=float.NaN;
    for(float x=60;x>=-20;x-=.25f)if(newGround.Raycast(new Ray(V(x,50,z),Vector3.down),out var hit,100)&&hit.triangleIndex<(long)newGround.sharedMesh.GetIndexCount(0)/3&&Mathf.Abs(hit.point.y-top)<.15f&&hit.normal.y>.8f){edgeX=x;break;}
    if(float.IsNaN(edgeX))throw new Exception("No top edge at "+z);
    coast.Add(V(edgeX-3,top,z));
   }
   File.WriteAllLines(Out+"/coast-points.txt",coast.Select(p=>p.ToString("F2")));
   MakeFence(fenceRoot,"Coastal edge and overlook",coast.ToArray(),113);
  }
  static void ClearRoutes(GameObject[] roots)
  {
   foreach(var t in roots.SelectMany(g=>g.GetComponentsInChildren<VegetationWind>()).Select(w=>w.transform).Distinct())
   {
    if(!t.gameObject.activeInHierarchy || !t.GetComponentsInChildren<Renderer>().Any(r=>r.enabled))continue;
    var p=t.position;if(p.z<=-96||p.z>95)continue;float d=RoadDistance(p,out var w,out _);if(d>=w+1.4f)continue;
    // Move the existing tree to the side of the trail, keeping its original visual asset.
    var best=p;float distance=d;foreach(float dx in new[]{-5f,5f,-8f,8f}){var q=p+Vector3.right*dx;float n=RoadDistance(q,out var width,out _);if(n>distance&&n>width+1.4f&&newGround.Raycast(new Ray(q+Vector3.up*40,Vector3.down),out var hit,100)){best=q;best.y=p.y+hit.point.y-GroundY(p.x,p.z);distance=n;}}
    if(best!=p)Move(t,best);
   }
  }
  static void CoastTaper()
  {
   var original=AssetDatabase.LoadAssetAtPath<Mesh>(AssetDatabase.GUIDToAssetPath("16b20aee1dc964dd08628193eb50d460"));var mf=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();var mesh=mf.sharedMesh;var before=original.vertices;var v=mesh.vertices;if(v.Length!=before.Length)throw new Exception("Terrain topology changed");var top=new HashSet<int>(mesh.GetTriangles(0));var edge=new Dictionary<int,float>();foreach(int n in top){int row=Mathf.RoundToInt(v[n].z*2);edge[row]=edge.TryGetValue(row,out var x)?Mathf.Max(x,v[n].x):v[n].x;}var heights=new Dictionary<int,float>();foreach(int n in top){int row=Mathf.RoundToInt(before[n].z*2);if(!heights.ContainsKey(row))heights[row]=before[n].y;else heights[row]=Mathf.Max(heights[row],before[n].y);}
   float maxBefore=0,maxAfter=0;int changed=0;for(int n=0;n<v.Length;n++)if(!top.Contains(n)&&before[n].z>-64&&before[n].z<-10){float delta=v[n].x-before[n].x;maxBefore=Mathf.Max(maxBefore,delta);if(delta<=.001f)continue;int row=Mathf.RoundToInt(before[n].z*2);float ceiling=heights.TryGetValue(row,out var h)?h:6;v[n].x=before[n].x+delta*Smooth(-30,ceiling,before[n].y);if(edge.TryGetValue(row,out var rim))v[n].x=Mathf.Min(v[n].x,rim+4);maxAfter=Mathf.Max(maxAfter,v[n].x-before[n].x);changed++;}mesh.vertices=v;mesh.RecalculateNormals();mesh.RecalculateBounds();var collider=mf.GetComponent<MeshCollider>();collider.sharedMesh=null;collider.sharedMesh=mesh;EditorUtility.SetDirty(mesh);AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());File.WriteAllText(Out+"/coast-taper.txt","Compared backup mesh GUID16b20aee1dc964dd08628193eb50d460; below-rim vertices="+changed+" maximum X deformation before="+maxBefore+" after="+maxAfter+"; top walkable vertices unchanged.");
  }
  static void PathUV()
  {
   foreach(var path in GameObject.Find(Marker).GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>())
   {var mesh=path.GetComponent<MeshFilter>().sharedMesh;var uv=new Vector2[mesh.vertexCount];var uv2=new Vector2[mesh.vertexCount];var vertices=mesh.vertices;for(int n=0;n<vertices.Length;n++){var p=path.transform.TransformPoint(vertices[n]);float d=RoadDistance(p,out var width,out var along);uv[n]=new Vector2(d,along);uv2[n]=new Vector2(999,width);}mesh.uv=uv;mesh.uv2=uv2;EditorUtility.SetDirty(mesh);}
   AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  }
  static void TrimJunction()
  {
   var root=GameObject.Find(Marker);foreach(var path in root.GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>())
   {
    if(path.name!="Winding backyard descent")continue;var mesh=path.GetComponent<MeshFilter>().sharedMesh;var vertices=mesh.vertices;var triangles=mesh.triangles;var keep=new List<int>();for(int n=0;n<triangles.Length;n+=3){float z=0;for(int k=0;k<3;k++)z+=path.transform.TransformPoint(vertices[triangles[n+k]]).z;if(z/3>=27)keep.AddRange(new[]{triangles[n],triangles[n+1],triangles[n+2]});}mesh.SetTriangles(keep,0);EditorUtility.SetDirty(mesh);
   }AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  }
  static void ShedSeat()
  {
   foreach(var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name.StartsWith("Woodshed")&&t.position.z>100))Move(t,t.position+V(-45,6.5f,-130));
   EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  }
  static void Banks()
  {
   newGround=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();var root=GameObject.Find("Farm fences | authored routes").transform;
   MakeFence(root,"Upper terrace west boundary join",new[]{V(-33,0,28),V(-30,0,28)},121);
   MakeFence(root,"Middle bank east continuation",new[]{V(7,0,58),V(9,0,59)},122);
   MakeFence(root,"Middle bank coastal boundary join",new[]{V(17,0,66),V(23,0,67),V(32,0,68)},123);
   EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  }
  static void Junctions()
  {
   newGround=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();var root=GameObject.Find(Marker);
   foreach(var path in root.GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>())
   {
    Vector3? point=null;if(path.name=="Toilet branch")point=V(-2.3f,0,24.25f);if(path.name=="Narrow shed branch")point=V(2.3f,0,23.4f);if(path.name=="Livestock aisle connection")point=V(-6.6f,0,74);
    if(!point.HasValue)continue;var p=point.Value;p.y=GroundY(p.x,p.z);path.Points[0].position=p;var so=new SerializedObject(path);so.FindProperty("surfaceOffset").floatValue=.055f;so.ApplyModifiedProperties();if(!WaypointPathEditor.BuildAndSave(path,AssetDatabase.GetAssetPath(path.GetComponent<MeshFilter>().sharedMesh),out var msg))throw new Exception(msg);
   }
   foreach(Transform t in GameObject.Find("05 | Cavern and narrow working pier").transform.Cast<Transform>().ToArray())if(t.name.StartsWith("Cavern ceiling")){var r=t.GetComponent<Renderer>();if(!r||!r.enabled)continue;var b=r.bounds;Hide(t);Block(t.parent,"Buried roof shell | "+t.name,V(b.center.x,-8.5f,b.center.z),V(b.size.x,1,b.size.z),r.sharedMaterial);}
   EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();
   var dependencies=new HashSet<string>(AssetDatabase.GetDependencies(SceneManager.GetActiveScene().path,true));var active=Path.GetDirectoryName(AssetDatabase.GetAssetPath(newGround.sharedMesh)).Replace('\\','/');var removed=new List<string>();
   foreach(var directory in AssetDatabase.GetSubFolders(Art))if(directory!=active&&!dependencies.Any(d=>d.StartsWith(directory+"/"))){AssetDatabase.DeleteAsset(directory);removed.Add(directory);}
   File.WriteAllLines(Out+"/unused-attempts-cleaned.txt",removed);AssetDatabase.SaveAssets();
  }
  static void Polish()
  {
   newGround=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();run=Path.GetDirectoryName(AssetDatabase.GetAssetPath(newGround.sharedMesh)).Replace('\\','/');var root=GameObject.Find(Marker);
   foreach(var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m=>m.name.StartsWith("Woodshed")))
   {if(!mf.sharedMesh)continue;var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var shift=mesh.bounds.center;var vs=mesh.vertices;for(int n=0;n<vs.Length;n++)vs[n]-=shift;mesh.vertices=vs;var pb=mf.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();if(pb)Undo.DestroyObjectImmediate(pb);SetMesh(mf,mesh,"shed_unique_centered");var bc=mf.GetComponent<BoxCollider>();if(bc){bc.center=mesh.bounds.center;bc.size=mesh.bounds.size;}}
   var guard=GameObject.Find("High ledge masonry and slot guard");if(guard){var mat=guard.GetComponent<Renderer>().sharedMaterial;Block(root.transform,"Chute short guard west",V(16.2f,6.65f,27.42f),V(3.4f,1.3f,.32f),mat);Block(root.transform,"Chute short guard east",V(21,6.65f,27.42f),V(3.4f,1.3f,.32f),mat);}
   foreach(var path in root.GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>()){var so=new SerializedObject(path);so.FindProperty("surfaceOffset").floatValue=.045f;so.FindProperty("sampleSpacing").floatValue=.12f;so.ApplyModifiedProperties();var asset=AssetDatabase.GetAssetPath(path.GetComponent<MeshFilter>().sharedMesh);if(!WaypointPathEditor.BuildAndSave(path,asset,out var message))throw new Exception(message);}
   AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
  }
  static void Finish()
  {
   newGround=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();run=AssetDatabase.GetAssetPath(newGround.sharedMesh);run=Path.GetDirectoryName(run).Replace('\\','/');
   var notes=new List<string>();
   foreach(var w in UnityEngine.Object.FindObjectsByType<VegetationWind>(FindObjectsSortMode.None))
   {
    var p=w.transform.position;if(p.z<-96||p.z>98||p.y<-13)continue;
    if(!newGround.Raycast(new Ray(V(p.x,100,p.z),Vector3.down),out var hit,160))continue;
    // Actual mesh vertices rather than wind-expanded renderer bounds.
    float bottom=float.PositiveInfinity;foreach(var mf in w.GetComponentsInChildren<MeshFilter>())if(mf.sharedMesh&&mf.GetComponent<Renderer>()&&mf.GetComponent<Renderer>().enabled)foreach(var v in mf.sharedMesh.vertices)bottom=Mathf.Min(bottom,mf.transform.TransformPoint(v).y);
    if(float.IsInfinity(bottom))continue;var dy=hit.point.y-bottom-.08f;if(Mathf.Abs(dy)>.12f){Move(w.transform,p+Vector3.up*dy);notes.Add("Seated "+Full(w.transform)+" delta="+dy);}
   }
   var cavern=GameObject.Find("05 | Cavern and narrow working pier");
   foreach(Transform t in cavern.transform)if(t.name.StartsWith("Cavern ceiling")||t.name=="Cavern front")
   {
    var mf=t.GetComponent<MeshFilter>();if(!mf||!mf.sharedMesh)continue;
    var mesh=UnityEngine.Object.Instantiate(mf.sharedMesh);var vs=mesh.vertices;for(int n=0;n<vs.Length;n++){var p=t.TransformPoint(vs[n]);p.y=Mathf.Min(p.y,-8);vs[n]=t.InverseTransformPoint(p);}mesh.vertices=vs;mesh.RecalculateNormals();var pb=t.GetComponent<UnityEngine.ProBuilder.ProBuilderMesh>();if(pb)Undo.DestroyObjectImmediate(pb);SetMesh(mf,mesh,"buried_cavern");var bc=t.GetComponent<BoxCollider>();if(bc){bc.center=mesh.bounds.center;bc.size=mesh.bounds.size;}notes.Add("Cropped upper cavern shell "+t.name);
   }
   var north=GameObject.Find("North boundary");if(north){var p=north.transform.position;Move(north.transform,V(p.x,-4.3f,p.z));}
   var guard=GameObject.Find("High ledge masonry and slot guard");if(guard){Hide(guard.transform);notes.Add("Retired overwide chute guard blocking shed route");}
   Physics.SyncTransforms();EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();File.WriteAllLines(Out+"/finish.txt",notes);
  }
  static string Full(Transform t)=>t.parent?Full(t.parent)+"/"+t.name:t.name;
  static void Diagnose()
  {
   var lines=new List<string>();newGround=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();Physics.SyncTransforms();
   foreach(var p in new[]{V(-5,-5,74.6f),V(-3,-5,79.4f),V(27,5.5f,27.3f),V(16,-5,75),V(-14,-5,88)})
   {lines.Add("POINT "+p);foreach(var c in Physics.OverlapSphere(p,1.5f))lines.Add("COL "+Full(c.transform)+" "+c.bounds);}
   foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.transform.position.y>-15&&r.bounds.max.z>24&&r.bounds.min.z<100&&r.bounds.size.x>8))lines.Add("LARGE "+Full(r.transform)+" "+r.bounds);
   foreach(var w in UnityEngine.Object.FindObjectsByType<VegetationWind>(FindObjectsSortMode.None).Where(w=>w.transform.position.z>-60&&w.transform.position.z<0)){var rr=w.GetComponentsInChildren<Renderer>().Where(r=>r.enabled).ToArray();if(rr.Length==0)continue;var b=rr[0].bounds;foreach(var r in rr)b.Encapsulate(r.bounds);lines.Add("TREE "+Full(w.transform)+" pos "+w.transform.position+" "+b+" ground="+GroundY(w.transform.position.x,w.transform.position.z));}
   var cameraGo=new GameObject("diagnostic camera");var cam=cameraGo.AddComponent<Camera>();cam.transform.position=V(0,7.65f,22);cam.transform.LookAt(V(0,-3,72));cam.aspect=1.6f;cam.fieldOfView=65;
   foreach(var uv in new[]{new Vector3(.75f,.62f),new Vector3(.5f,.97f),new Vector3(.45f,.24f)}){var ray=cam.ViewportPointToRay(uv);lines.Add("RAY "+uv);foreach(var h in Physics.RaycastAll(ray,500))lines.Add("PHYS "+Full(h.transform)+" at="+h.point);foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.enabled&&r.bounds.IntersectRay(ray)))lines.Add("HIT "+Full(r.transform)+" "+r.bounds);}
   foreach(var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r=>r.enabled)){var uv=cam.WorldToViewportPoint(r.bounds.center);if(uv.z>0&&Mathf.Abs(uv.x-.75f)<.07f&&Mathf.Abs(uv.y-.62f)<.06f)lines.Add("SCREEN "+Full(r.transform)+" "+r.bounds+" pos="+r.transform.position+" local="+r.transform.localPosition+" uv="+uv);}
   UnityEngine.Object.DestroyImmediate(cameraGo);
   File.WriteAllLines(Out+"/diagnose.txt",lines);
  }
  static void Review()
  {
   var scene=SceneManager.GetActiveScene();var root=scene.GetRootGameObjects().Single(g=>g.name==Marker);newGround=GameObject.Find("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();Physics.SyncTransforms();
   var lines=new List<string>{DateTime.UtcNow.ToString("O"),"Scene "+scene.path};
   foreach(var point in new[]{V(0,0,-101),V(0,0,-48),V(0,0,-36),V(0,0,0),V(0,0,25),V(8,0,48),V(-23,0,65),V(0,0,85)})lines.Add("HEIGHT "+point.x+","+point.z+" = "+GroundY(point.x,point.z));
   var original=GameObject.Find("Player").GetComponent<CharacterController>();var go=new GameObject("Author route validation capsule");var cc=go.AddComponent<CharacterController>();cc.height=original.height;cc.radius=original.radius;cc.center=original.center;cc.slopeLimit=original.slopeLimit;cc.stepOffset=original.stepOffset;cc.skinWidth=original.skinWidth;
   int failed=0;
   try
   {
    foreach(var path in root.GetComponentsInChildren<DarkFantasy.Paths.WaypointPath>())
    {
     if(!WaypointPathEditor.TrySampleCenterline(path.Points.Select(t=>t.position).ToArray(),path.CornerRadius,.1f,out var samples,out var error))throw new Exception(error);
     foreach(bool reverse in new[]{false,true})
     {
      var pts=reverse?samples.AsEnumerable().Reverse().ToArray():samples.ToArray();cc.enabled=false;go.transform.position=V(pts[0].x,GroundY(pts[0].x,pts[0].z)+.12f,pts[0].z);cc.enabled=true;Physics.SyncTransforms();float worst=0;bool blocked=false;
      for(int i=1;i<pts.Length;i++)
      {
       var p=go.transform.position;var goal=pts[i];var delta=V(goal.x-p.x,-.055f,goal.z-p.z);cc.Move(delta);Physics.SyncTransforms();float miss=Vector2.Distance(new Vector2(go.transform.position.x,go.transform.position.z),new Vector2(goal.x,goal.z));worst=Mathf.Max(worst,miss);
       if(miss>.45f){lines.Add("BLOCKED "+path.name+" reverse="+reverse+" sample="+i+" actual="+go.transform.position+" target="+goal+" error="+miss);failed++;blocked=true;break;}
      }
      if(!blocked)lines.Add("PASS capsule "+path.name+" reverse="+reverse+" samples="+pts.Length+" worstXZ="+worst.ToString("F3"));
     }
    }
   }finally{UnityEngine.Object.DestroyImmediate(go);}
   // Check coincident rail segments across distinct route owners, rather than overlapping whole bounds.
   var edges=new List<(Vector3 a,Vector3 b,string owner)>();int duplicates=0;
   foreach(var route in scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<FenceRoute>()))foreach(var section in route.Generated.GetComponentsInChildren<FenceSection>())
   {var rail=section.Rails[0];var a=rail.position;var b=rail.TransformPoint(Vector3.right*route.Bank.NativeLength);if(edges.Any(e=>e.owner!=route.name&&((Vector3.Distance(e.a,a)<.05f&&Vector3.Distance(e.b,b)<.05f)||(Vector3.Distance(e.a,b)<.05f&&Vector3.Distance(e.b,a)<.05f))))duplicates++;edges.Add((a,b,route.name));}
   lines.Add("Cross-route coincident edges="+duplicates);lines.Add("Capsule blocked routes="+failed);File.WriteAllLines(Out+"/validation.txt",lines);
   Capture("plan",V(0,180,-40),V(0,0,-40),90,true,270);
   Capture("profile",V(190,18,-40),V(0,0,-40),90,true,0);
   Capture("approach",V(0,GroundY(0,-36)+1.65f,-36),V(0,8,0));
   Capture("overlook",V(39,GroundY(39,-30)+1.65f,-30),V(130,-8,-25));
   Capture("yard",V(0,7.65f,22),V(0,-3,72));
   Capture("yard-overview",V(52,35,45),V(-2,0,57));
   Capture("lift",V(0,-4.35f,81),V(0,-2,89.5f));
   EditorSceneManager.SaveScene(scene);
  }
  static void Capture(string name,Vector3 pos,Vector3 target,float size=0,bool ortho=false,float yaw=0)
  {
   var go=new GameObject("Author layout review camera");var camera=go.AddComponent<Camera>();camera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(target-pos));camera.fieldOfView=65;camera.nearClipPlane=.1f;camera.farClipPlane=1000;camera.orthographic=ortho;camera.orthographicSize=size;if(yaw!=0)camera.transform.rotation=Quaternion.Euler(90,yaw,0);
   var rt=new RenderTexture(1600,1000,24);var tex=new Texture2D(1600,1000,TextureFormat.RGB24,false);var prior=RenderTexture.active;
   try{camera.targetTexture=rt;camera.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1600,1000),0,0);tex.Apply();File.WriteAllBytes(Out+"/"+name+".png",tex.EncodeToPNG());}finally{RenderTexture.active=prior;camera.targetTexture=null;UnityEngine.Object.DestroyImmediate(tex);rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(go);}
  }
 }
}
