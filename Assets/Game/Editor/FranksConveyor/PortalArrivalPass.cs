using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;
namespace DarkFantasy.EditorTools
{
 [InitializeOnLoad] public static class PortalArrivalPass
 {
  const string Out="output/portal-arrival";
  const string Art="Assets/Game/Art/PortalArrival";
  static Transform root;static Material stone,wood,soil,paving;
  const string Review="output/portal-arrival-r3";
  static PortalArrivalPass(){EditorApplication.update+=Poll;}
  static void Poll(){if(SmokePoll())return;if(!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(Out+"/house-before.request")){File.Delete(Out+"/house-before.request");CaptureHouseComparison();return;}if(!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(Out+"/cliff.request")){File.Delete(Out+"/cliff.request");try{ForestCliffReveal.Apply();EditorSceneManager.SaveScene(SceneManager.GetActiveScene());ForestApproachPass.Apply();File.WriteAllText(Review+"/cliff-validation.txt",ForestApproachPass.ValidateWalkRoad()+"\n"+ForestCliffReveal.ValidateEdge());CaptureEye("cliff-road-edge",new Vector3(11.4f,1.75f,-52),new Vector3(95,-32,-52));CaptureEye("cliff-main-path",new Vector3(9,1.75f,-52),new Vector3(95,-10,-52));CaptureEye("cliff-forward",new Vector3(7.5f,1.75f,-56),new Vector3(40,-3,-46));EditorSceneManager.SaveScene(SceneManager.GetActiveScene());}catch(Exception e){File.WriteAllText(Review+"/cliff-error.txt",e.ToString());}return;}if(!EditorApplication.isCompiling&&!EditorApplication.isUpdating&&!EditorApplication.isPlayingOrWillChangePlaymode&&File.Exists(Out+"/house.request")){File.Delete(Out+"/house.request");try{HouseApproachDressing.Apply();CaptureEye("house-front",new Vector3(3,1.65f,-13),new Vector3(0,2,-2));CaptureEye("forest-bend",new Vector3(-4,1.65f,-79),new Vector3(2,1.5f,-65));CaptureEye("forest-cliff",new Vector3(9,1.65f,-52),new Vector3(28,1,-49));}catch(Exception e){File.WriteAllText(Review+"/house-error.txt",e.ToString());}return;}if(!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling&&File.Exists(Out+"/motion.request")){File.Delete(Out+"/motion.request");CaptureMotion();return;}if(EditorApplication.isCompiling||EditorApplication.isUpdating||EditorApplication.isPlayingOrWillChangePlaymode)return;if(File.Exists(Out+"/restore-boundary.request")){File.Delete(Out+"/restore-boundary.request");RestoreBoundary();return;}if(File.Exists(Out+"/finish.request")){File.Delete(Out+"/finish.request");Finish();return;}if(!File.Exists(Out+"/apply.request"))return;File.Delete(Out+"/apply.request");try{Apply();}catch(Exception e){File.WriteAllText(Out+"/error.txt",e.ToString());Debug.LogException(e);}}
  [MenuItem("Dark Fantasy/Franks Conveyor/Apply Portal Arrival Art Pass")]
  public static void Apply(){
            FenceSceneMigration.RequireLegacyScene();
   var scene=SceneManager.GetActiveScene();if(scene.path!=FranksConveyorBuilder.ScenePath)throw new Exception("Open FranksConveyor first");
   if(scene.isDirty)throw new Exception("Scene has unsaved edits; save them before applying portal pass");
   Directory.CreateDirectory(Out);Directory.CreateDirectory(Art);AssetDatabase.Refresh();
   EditorSceneManager.SaveScene(scene,AssetDatabase.GenerateUniqueAssetPath("Assets/Game/Scenes/Backups/FranksConveyor_before_portal.unity"),true);
   Directory.CreateDirectory(Review); if(!File.Exists(Out+"/r3-before.png")){Capture("r3-before"); CaptureEye("before-exit",new Vector3(0,1.65f,-99),new Vector3(-4,1.3f,-80));}
   var previous=scene.GetRootGameObjects().FirstOrDefault(g=>g.name=="Portal arrival | art pass");if(previous!=null)UnityEngine.Object.DestroyImmediate(previous);
   root=new GameObject("Portal arrival | art pass").transform;
   stone=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Weathered_limestone.mat");
   wood=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Old_oak.mat");soil=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksConveyor/Worn_path.mat");
   paving=stone; stone=StructuralStone();
   var all=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
   foreach(var t in all){if(t.position.z < -85 && new[]{"Portal left","Portal right","Portal lintel","Portal veil"}.Contains(t.name))t.gameObject.SetActive(false);}
   foreach(var t in all)if(t.name=="Winding trail"&&t.position.z<=-93)t.gameObject.SetActive(false);
   Vector3 p=new Vector3(0,0,-101);
   BuildImportedArch(p);
   foreach(int side in new[]{-1,1}){var coping=Box("Stone roof coping "+side,p+new Vector3(side*1.7f,5.55f,0),new Vector3(3.8f,.8f,1.55f),paving);coping.transform.Rotate(0,0,-side*18);}

   var membraneMat=PortalCurtainBuilder.BuildMaterial(5.2f,5.1f,3.1f);
   var membrane=GameObject.CreatePrimitive(PrimitiveType.Quad);membrane.name="Public portal membrane";membrane.transform.SetParent(root);membrane.transform.position=p+Vector3.up*2.55f;membrane.transform.localScale=new Vector3(5.2f,5.1f,1);UnityEngine.Object.DestroyImmediate(membrane.GetComponent<Collider>());membrane.GetComponent<Renderer>().sharedMaterial=membraneMat;
   BuildRoad();
   DressForest(all);
   Box("Bench seat",p+new Vector3(-4.6f,.68f,3),new Vector3(.65f,.15f,2.5f),wood);
   foreach(float z in new[]{2.1f,3.9f})Box("Bench support "+z,p+new Vector3(-4.6f,.3f,z),new Vector3(.48f,.6f,.25f),stone);
   for(int i=0;i<5;i++){Box("Roadside boundary "+i,p+new Vector3(6,.58f,2+i*2),new Vector3(.6f,1.16f,1.96f),stone);Box("Boundary cap "+i,p+new Vector3(6,1.2f,2+i*2),new Vector3(.8f,.14f,2),stone);}
   Box("Tether rail",p+new Vector3(-5,1.1f,7),new Vector3(2.4f,.15f,.15f),wood);
   foreach(float x in new[]{-6f,-4f})Box("Tether post "+x,p+new Vector3(x,.65f,7),new Vector3(.18f,1.3f,.18f),wood);
   var marker=new GameObject("VFX sign mount - reserved");marker.transform.SetParent(root,false);marker.transform.position=p+new Vector3(3.4f,2.45f,9.3f);
   var signAsset=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/Wayfinding/MagicalWayfindingSign.prefab");
   if(signAsset!=null){var sign=(GameObject)PrefabUtility.InstantiatePrefab(signAsset);sign.transform.SetParent(marker.transform,false);sign.transform.localScale=Vector3.one*.8f;var waypoint=new GameObject("Wayfinding destination | first forest bend").transform;waypoint.SetParent(root);waypoint.position=new Vector3(-4,0,-80);sign.GetComponent<MagicalWayfindingSign>().Target=waypoint;sign.GetComponent<MagicalWayfindingSign>().Tick(0,true);}
   // Keep the existing return interaction and its world-space location.
   var seal=all.FirstOrDefault(t=>t.name=="Portal return seal"&&t.position.z<-85);
   if(seal!=null)seal.position=p+new Vector3(-2.98f,1.45f,.85f);
   Finish();
  }
  static void Finish(){
   Physics.SyncTransforms();var p=new Vector3(0,0,-101);
   for(float x=-1.9f;x<=1.9f;x+=.95f){var a=p+new Vector3(x,.45f,-2);var hits=Physics.CapsuleCastAll(a,a+Vector3.up*1.4f,.3f,Vector3.forward,9);foreach(var h in hits)if(h.collider.GetComponentInParent<CharacterController>()==null&&h.collider.name!="Player")throw new Exception("Portal corridor blocked lane "+x+" by "+h.collider.name+" at "+h.point+" normal "+h.normal);}
   var blocked=new List<string>();for(float z=-102;z<=-90;z+=1){var hits=Physics.OverlapBox(new Vector3(RoadX(z),1.35f,z),new Vector3(1.2f,1.1f,1.6f),Quaternion.identity,~0,QueryTriggerInteraction.Ignore);foreach(var c in hits)if(c.GetComponentInParent<CharacterController>()==null&&c.name!="Player")blocked.Add(c.name);}if(blocked.Count>0)throw new Exception("2.4m cart envelope blocked: "+string.Join(",",blocked.Distinct()));
   var shaders=root==null?GameObject.Find("Portal arrival | art pass").GetComponentsInChildren<Renderer>():root.GetComponentsInChildren<Renderer>();
   var messages=shaders.SelectMany(r=>r.sharedMaterials).Where(m=>m!=null).Select(m=>m.shader).Distinct().SelectMany(sh=>ShaderUtil.GetShaderMessages(sh).Select(m=>sh.name+": "+m.severity+" "+m.message)).ToArray();
   var scene=SceneManager.GetActiveScene();var seal=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t=>t.name=="Portal return seal"&&t.position.z<-85);
   File.WriteAllText(Review+"/functional-validation.txt","Scene: "+scene.path+"\nFive capsule lanes clear. 13 cart envelope overlap probes clear (2.4m wide, 3.2m long, 2.2m tall; hypothesis, no actual cart driving).\nSeal retained: "+(seal!=null)+" @ "+(seal!=null?seal.position.ToString():"missing")+"\nSign: existing v2 prefab instance; Transform target (-4,0,-80), first reachable forest bend.\nRendering: existing Readable_Renderer used for 398x224 eye1.65m captures; no palette, exposure, lighting or shader global changes. Non-sign TMP world labels suppressed only for capture and restored. These are editor-rendered gameplay-height cameras, not a played walkthrough.\nPlay Mode not entered; portal interaction not exercised.\n"+DateTime.UtcNow.ToString("O"));
   File.WriteAllText(Review+"/shader-validation.txt",messages.Length==0?"No messages on shaders used by portal pass renderers.":string.Join("\n",messages));
   EditorSceneManager.SaveScene(SceneManager.GetActiveScene());AssetDatabase.SaveAssets();Capture("r3-after");CaptureEye("cliff-road-edge",new Vector3(11.4f,1.75f,-52),new Vector3(95,-32,-52));CaptureEye("cliff-main-path",new Vector3(9,1.75f,-52),new Vector3(95,-10,-52));CaptureEye("cliff-forward",new Vector3(7.5f,1.75f,-56),new Vector3(40,-3,-46));File.WriteAllText(Review+"/cliff-validation.txt",ForestApproachPass.ValidateWalkRoad()+"\n"+ForestCliffReveal.ValidateEdge());CaptureEye("cliff-probe",new Vector3(35.5f,1.7f,-52),new Vector3(80,-17,-52));CaptureEye("after-exit",new Vector3(0,1.65f,-99),new Vector3(-4,1.3f,-80));CaptureEye("after-arrival-sign",new Vector3(0,1.65f,-96.5f),new Vector3(2.8f,2.1f,-91));CaptureEye("after-bend",new Vector3(-3,1.65f,-84),new Vector3(0,2.6f,-101));if(File.Exists(Out+"/error.txt"))File.Delete(Out+"/error.txt");File.WriteAllText(Out+"/complete.txt","Portal pass saved. Five capsule lanes and 2.4m wide cart envelope clear excluding player actor; envelope is design hypothesis. Existing return seal retained. No VFX sign assets changed.");
  }

  static GameObject Box(string n,Vector3 p,Vector3 size,Material mat,bool collision=true){var pb=ShapeGenerator.GenerateCube(PivotLocation.Center,size);pb.name=n;pb.transform.SetParent(root);pb.transform.position=p;pb.GetComponent<Renderer>().sharedMaterial=mat;pb.ToMesh();pb.Refresh();ProjectUV(pb,n.StartsWith("Stone roof")?.14f:.45f);Save(pb);if(!collision){foreach(var c in pb.GetComponents<Collider>())UnityEngine.Object.DestroyImmediate(c);} return pb.gameObject; }
  static void Wedge(string n,Vector3 p,float a,float b,float inner,float outer,float depth){
   var v=new Vector3[8];for(int z=0;z<2;z++){v[z*4]=new Vector3(Mathf.Cos(a)*inner,Mathf.Sin(a)*inner,z==0?-depth:depth);v[z*4+1]=new Vector3(Mathf.Cos(b)*inner,Mathf.Sin(b)*inner,z==0?-depth:depth);v[z*4+2]=new Vector3(Mathf.Cos(b)*outer,Mathf.Sin(b)*outer,z==0?-depth:depth);v[z*4+3]=new Vector3(Mathf.Cos(a)*outer,Mathf.Sin(a)*outer,z==0?-depth:depth);}
   var faces=new[]{new Face(new[]{0,2,1,0,3,2}),new Face(new[]{4,5,6,4,6,7}),new Face(new[]{0,1,5,0,5,4}),new Face(new[]{1,2,6,1,6,5}),new Face(new[]{2,3,7,2,7,6}),new Face(new[]{3,0,4,3,4,7})};var pb=ProBuilderMesh.Create(v,faces.Select(f=>new Face(f.indexes.Reverse().ToArray())));pb.name=n;pb.transform.SetParent(root);pb.transform.position=p;pb.GetComponent<Renderer>().sharedMaterial=stone;pb.ToMesh();pb.Refresh();ProjectUV(pb,.45f);pb.gameObject.AddComponent<MeshCollider>().sharedMesh=pb.GetComponent<MeshFilter>().sharedMesh;Save(pb);
  }
  static void Save(ProBuilderMesh pb){pb.preserveMeshAssetOnDestroy=true;var mesh=pb.GetComponent<MeshFilter>().sharedMesh;var path=Art+"/R2_"+pb.name.Replace(' ','_')+".asset";var old=AssetDatabase.LoadAssetAtPath<Mesh>(path);if(old==null)AssetDatabase.CreateAsset(mesh,path);else{EditorUtility.CopySerialized(mesh,old);pb.GetComponent<MeshFilter>().sharedMesh=old;var mc=pb.GetComponent<MeshCollider>();if(mc!=null)mc.sharedMesh=old;EditorUtility.SetDirty(old);}}
  static void RestoreBoundary(){
   var current=SceneManager.GetActiveScene();var backup=EditorSceneManager.OpenScene("Assets/Game/Scenes/Backups/FranksConveyor_before_portal 2.unity",OpenSceneMode.Additive);
   try{var source=backup.GetRootGameObjects().Where(g=>g.name!="Portal arrival | art pass").SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();var targets=current.GetRootGameObjects().Where(g=>g.name!="Portal arrival | art pass").SelectMany(g=>g.GetComponentsInChildren<Transform>(true));int count=0;
    foreach(var t in targets){if(t.position.z<-89.36f||t.position.z>-75||!(t.name.StartsWith("Pine_")||t.name=="Winding trail"))continue;var match=source.FirstOrDefault(b=>b.name==t.name&&b.root.name==t.root.name&&Vector3.Distance(b.position,t.position)<.001f);if(match!=null&&t.gameObject.activeSelf!=match.gameObject.activeSelf){t.gameObject.SetActive(match.gameObject.activeSelf);count++;}}
    File.WriteAllText(Review+"/boundary-restoration.txt",count+" original states restored outside portal boundary from initial scene backup.");
    var active=current.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();try{foreach(var g in active)g.SetActive(false);SceneManager.SetActiveScene(backup);Capture("r3-before");CaptureEye("before-exit",new Vector3(0,1.65f,-99),new Vector3(-4,1.3f,-80));}finally{foreach(var g in active)g.SetActive(true);}
   }finally{EditorSceneManager.CloseScene(backup,true);SceneManager.SetActiveScene(current);}Finish();
  }
  static int smokeFrames;
  static bool SmokePoll(){
   if(File.Exists(Out+"/play-smoke.request")&&!EditorApplication.isPlayingOrWillChangePlaymode&&!EditorApplication.isCompiling){File.Delete(Out+"/play-smoke.request");if(SceneManager.GetActiveScene().isDirty)throw new Exception("Save before Play smoke");SessionState.SetBool("PortalArrivalSmoke",true);EditorApplication.isPlaying=true;return true;}
   if(!SessionState.GetBool("PortalArrivalSmoke",false))return false;
   if(!EditorApplication.isPlaying||EditorApplication.isCompiling)return true;
   if(++smokeFrames<180)return true;
   SessionState.SetBool("PortalArrivalSmoke",false);
   try{
    var controller=UnityEngine.Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None).First(c=>c.name=="Player");var actor=controller.transform;var spawned=actor.position;var mover=actor.GetComponent<DarkFantasy.Locomotion.PlayerBodyMover>();if(mover!=null)mover.enabled=false;
    controller.enabled=false;actor.position=new Vector3(0,.15f,-103);controller.enabled=true;Physics.SyncTransforms();float min=100,max=-100;
    for(int i=0;i<238;i++){controller.Move(new Vector3(0,-.05f,.06f));min=Mathf.Min(min,actor.position.y);max=Mathf.Max(max,actor.position.y);}
    var reached=actor.position;bool pass=reached.z>-89.1f&&min>-.3f&&max<.8f;
    var routeReports=new List<string>();foreach(var methodName in new[]{"Centre","FootCentre"}){var method=typeof(ForestApproachPass).GetMethod(methodName,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);controller.enabled=false;actor.position=new Vector3(0,.15f,-89.36f);controller.enabled=true;Physics.SyncTransforms();float worst=0,minY=100,maxY=-100;int samples=0;
     for(float z=-89.26f;z<=-34f;z+=.1f){float x=(float)method.Invoke(null,new object[]{z});controller.Move(new Vector3(x-actor.position.x,-.05f,z-actor.position.z));worst=Mathf.Max(worst,Vector2.Distance(new Vector2(actor.position.x,actor.position.z),new Vector2(x,z)));minY=Mathf.Min(minY,actor.position.y);maxY=Mathf.Max(maxY,actor.position.y);samples++;}
     routeReports.Add(methodName+" controller samples="+samples+" max horizontal error="+worst+" Y="+minY+".."+maxY+" PASS="+(worst<.25f&&minY>-.3f&&maxY<1.5f));
    }
    controller.enabled=false;actor.position=new Vector3(9,.15f,-52);controller.enabled=true;Physics.SyncTransforms();for(int step=0;step<100;step++)controller.Move(new Vector3(.1f,-.05f,0));float edgeX=ForestCliffReveal.EdgeX(-52);routeReports.Add("Cliff guard end="+actor.position+" edgeX="+edgeX+" PASS="+(actor.position.x<edgeX-.2f&&actor.position.x>edgeX-1.5f&&actor.position.y>-.2f));
    File.WriteAllText(Review+"/route-play-smoke.txt",string.Join("\n",routeReports)+"\nActual CharacterController.Move in Play, deterministic position steps (not input simulation, not travel-time measurement). No wagon/pursuit simulation.");

    var seal=UnityEngine.Object.FindObjectsByType<DarkFantasy.FranksConveyor.ConveyorInteraction>(FindObjectsSortMode.None).First(c=>c.name=="Portal return seal"&&c.transform.position.z<-85);
    var level=UnityEngine.Object.FindAnyObjectByType<DarkFantasy.FranksConveyor.ConveyorLevel>();var phase=level.Phase;seal.Use();var message=(string)typeof(DarkFantasy.FranksConveyor.ConveyorLevel).GetField("message",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(level);
    bool gated=level.Phase==phase&&message.Contains("Вернитесь с ней");
    File.WriteAllText(Review+"/play-smoke.txt","PLAY MODE native smoke\nObserved initial Player position: "+spawned+"\nCharacterController.Move 238 steps from(0,.15,-103), step(.0,-.05,.06); end "+reached+"; Y range "+min+" .. "+max+"; traversal PASS="+pass+"\nMover disabled only in transient runtime test to avoid competing input, no locomotion/gameplay source changed.\nExisting seal.Use() invoked without quest sheep; phase "+phase+" -> "+level.Phase+"; expected gate PASS="+gated+"\nResponse: "+message+"\nNo quest completion forced, successful teleport not tested. Play will be stopped and scene restored by Unity.\n"+DateTime.UtcNow.ToString("O"));
   }catch(Exception e){File.WriteAllText(Review+"/play-smoke.txt","FAILED "+e);Debug.LogException(e);}finally{EditorApplication.isPlaying=false;}
   return true;
  }
  static void ProjectUV(ProBuilderMesh pb,float scale){var m=pb.GetComponent<MeshFilter>().sharedMesh;var v=m.vertices;var n=m.normals;var uv=new Vector2[v.Length];for(int i=0;i<v.Length;i++){var a=n[i];uv[i]=(Mathf.Abs(a.y)>.7f?new Vector2(v[i].x,v[i].z):Mathf.Abs(a.x)>.7f?new Vector2(v[i].z,v[i].y):new Vector2(v[i].x,v[i].y))*scale;}m.uv=uv;}
  static Material StructuralStone(){
   string path=Art+"/StructuralStone.mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(mat==null){mat=new Material(stone);AssetDatabase.CreateAsset(mat,path);}
   var tex=new Texture2D(128,128,TextureFormat.RGB24,false);var pixels=new Color[128*128];
   for(int y=0;y<128;y++)for(int x=0;x<128;x++){float n=Mathf.PerlinNoise(x*.055f,y*.055f)*.18f+Mathf.PerlinNoise(x*.4f,y*.4f)*.06f;pixels[y*128+x]=new Color(.54f+n,.55f+n,.53f+n);}
   tex.SetPixels(pixels);tex.Apply();File.WriteAllBytes(Art+"/StructuralStone.png",tex.EncodeToPNG());UnityEngine.Object.DestroyImmediate(tex);AssetDatabase.ImportAsset(Art+"/StructuralStone.png");
   mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/StructuralStone.png"));mat.SetColor("_BaseColor",new Color(.68f,.71f,.67f));EditorUtility.SetDirty(mat);return mat;
  }
  static void BuildImportedArch(Vector3 p){
   var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Art+"/PortalStoneR3.fbx");if(asset==null)throw new Exception("Import PortalStoneR3 FBX first");
   var arch=(GameObject)PrefabUtility.InstantiatePrefab(asset);arch.name="Stone portal | Meshy R3 corrected";arch.transform.SetParent(root,false);arch.transform.position=p;
   var renderers=arch.GetComponentsInChildren<Renderer>();var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
   // Imported FBX units are verified against the desired metres, never assumed.
   arch.transform.localScale*=6.25f/Mathf.Max(.01f,bounds.size.y);bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);arch.transform.position+=new Vector3(p.x-bounds.center.x,p.y-bounds.min.y,p.z-bounds.center.z);
   foreach(var r in renderers)r.sharedMaterial=paving;
   foreach(var mf in arch.GetComponentsInChildren<MeshFilter>()){var mc=mf.gameObject.AddComponent<MeshCollider>();mc.sharedMesh=mf.sharedMesh;}
   foreach(float x in new[]{-2f,2f}){var glow=new GameObject("Curtain stone spill");glow.transform.SetParent(root);glow.transform.position=p+new Vector3(x,2.7f,1.25f);var l=glow.AddComponent<Light>();l.type=LightType.Point;l.color=new Color(.26f,.38f,.57f);l.intensity=1.6f;l.range=4.5f;l.shadows=LightShadows.None;}
   File.WriteAllText(Review+"/model-import.txt","Actual imported triangles: "+arch.GetComponentsInChildren<MeshFilter>().Sum(m=>m.sharedMesh.triangles.Length/3)+"; planar metric UV, corrected depth, thin closed lining. Unity renderer bounds: "+bounds.size+". Mesh collider follows open aperture.");
  }
  static float RoadX(float z){return 0;}
  static void DressRoadSurface(){
   var wet=AssetDatabase.LoadAssetAtPath<Material>(Art+"/DampEarth.mat");if(wet==null){wet=new Material(soil);wet.name="Damp earth";wet.SetColor("_BaseColor",new Color(.16f,.17f,.15f));wet.SetFloat("_Smoothness",.5f);AssetDatabase.CreateAsset(wet,Art+"/DampEarth.mat");}
   var rng=new System.Random(951);for(int i=0;i<30;i++){float z=-96+(float)rng.NextDouble()*6.3f;float x=(i%2==0?-1:1)*(2.15f+(float)rng.NextDouble()*.8f);float length=.18f+(float)rng.NextDouble()*.4f;var slab=Box("Embedded verge stone "+i,new Vector3(x,.017f,z),new Vector3(length,.045f,length*.7f),paving,false);slab.transform.Rotate((float)rng.NextDouble()*7, (float)rng.NextDouble()*180, (float)rng.NextDouble()*7);}
   for(int i=0;i<7;i++){float z=-96+i*.85f,x=(i%2==0?-1:1)*1.55f;var verts=new List<Vector3>{new Vector3(x,.024f,z)};for(int j=0;j<9;j++){float a=j*Mathf.PI*2/8;float r=.8f+(float)rng.NextDouble()*.3f;verts.Add(new Vector3(x+Mathf.Cos(a)*.2f*r,.024f,z+Mathf.Sin(a)*.5f*r));}var faces=new List<Face>();for(int j=0;j<8;j++)faces.Add(new Face(new[]{0,j+2,j+1}));var pb=ProBuilderMesh.Create(verts,faces);pb.name="Damp wheel pocket "+i;pb.transform.SetParent(root);pb.GetComponent<Renderer>().sharedMaterial=wet;pb.ToMesh();pb.Refresh();ProjectUV(pb,.3f);Save(pb);}
  }
  static void BuildRoad(){
   var groundRoot=new GameObject(GroundRoadR1.PortalRoot);groundRoot.transform.SetParent(root,false);
   GroundRoadR1.BuildPortalSurface(groundRoot.transform,GroundRoadR1.NewRun());
  }
  static void DressForest(Transform[] all){
   // Reuse imported art and its converted materials; the planting stays outside the cart corridor.
   var samples=all.Where(t=>t.name.StartsWith("Pine_")&&t.GetComponentInChildren<Renderer>()!=null).GroupBy(t=>t.name).Select(g=>g.First().gameObject).Take(2).ToArray();
   if(samples.Length==0)throw new Exception("No existing pine art available");
   foreach(var t in all)if(t.name.StartsWith("Pine_")&&t.position.z<-89.36f)t.gameObject.SetActive(false);
   Vector3[] points={new Vector3(-7,0,-104),new Vector3(-10,0,-101),new Vector3(-8,0,-96),new Vector3(-12,0,-93),new Vector3(-6,0,-88),new Vector3(-4,0,-83),new Vector3(-8,0,-78),new Vector3(8,0,-104),new Vector3(12,0,-101),new Vector3(10,0,-97),new Vector3(13,0,-91),new Vector3(16,0,-85),new Vector3(18,0,-79)};
   for(int i=0;i<points.Length;i++){if(points[i].z>-90)continue;var tree=UnityEngine.Object.Instantiate(samples[i%samples.Length],root);tree.name="Arrival grove "+i;tree.SetActive(true);tree.transform.position=points[i];tree.transform.Rotate(0,i*67,0);FitHeight(tree,points[i],8+(i%4)*1.1f);}
   var rockSample=all.FirstOrDefault(t=>t.name.StartsWith("Rock_Medium")&&t.GetComponentInChildren<Renderer>()!=null);
   if(rockSample!=null)for(int i=0;i<8;i++){float z=-100+i*1.3f;float side=i%2==0?-1:1;var g=UnityEngine.Object.Instantiate(rockSample.gameObject,root);g.name="Arrival verge rock "+i;g.SetActive(true);g.transform.position=new Vector3(RoadX(z)+side*(4.2f+(i%3)*.7f),-.15f,z);g.transform.localScale*=.45f+(i%3)*.13f;g.transform.Rotate(0,i*71,0);FitHeight(g,g.transform.position,.5f+(i%3)*.28f);}
   var grassSample=all.FirstOrDefault(t=>t.name.StartsWith("Grass_")&&t.GetComponentInChildren<Renderer>()!=null);
   if(grassSample!=null)for(int i=0;i<30;i++){float z=-101+(i/2)*.76f;float side=i%2==0?-1:1;var g=UnityEngine.Object.Instantiate(grassSample.gameObject,root);g.name="Arrival verge tuft "+i;g.SetActive(true);g.transform.position=new Vector3(RoadX(z)+side*(3.2f+(i%5)*.32f),.035f,z);g.transform.Rotate(0,i*41,0);FitHeight(g,g.transform.position,.25f+(i%4)*.08f);}
  }
  static void FitHeight(GameObject go,Vector3 bottom,float height){var r=go.GetComponentsInChildren<Renderer>();if(r.Length==0)return;var b=r[0].bounds;foreach(var rr in r)b.Encapsulate(rr.bounds);go.transform.localScale*=height/Mathf.Max(.01f,b.size.y);b=r[0].bounds;foreach(var rr in r)b.Encapsulate(rr.bounds);go.transform.position+=new Vector3(bottom.x-b.center.x,bottom.y-b.min.y,bottom.z-b.center.z);}
  static void CaptureHouseComparison(){
   var current=SceneManager.GetActiveScene();var active=current.GetRootGameObjects().Where(g=>g.activeSelf).ToArray();var backup=EditorSceneManager.OpenScene("Assets/Game/Art/HouseApproach/Backups/Before_house_dressing.unity",OpenSceneMode.Additive);
   try{foreach(var g in active)g.SetActive(false);SceneManager.SetActiveScene(backup);CaptureEye("house-before",new Vector3(3,1.65f,-13),new Vector3(0,2,-2));}finally{EditorSceneManager.CloseScene(backup,true);SceneManager.SetActiveScene(current);foreach(var g in active)g.SetActive(true);}
   CaptureEye("house-after",new Vector3(3,1.65f,-13),new Vector3(0,2,-2));EditorSceneManager.SaveScene(current);
  }
  static void CaptureMotion(){
   Directory.CreateDirectory(Review+"/motion");var mats=SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Renderer>()).SelectMany(r=>r.sharedMaterials).Where(m=>m!=null&&(m.HasProperty("_CaptureTime")||m.HasProperty("_PreviewTime"))).Distinct().ToArray();
   var old=mats.Select(m=>m.GetFloat(m.HasProperty("_PreviewTime")?"_PreviewTime":"_CaptureTime")).ToArray();
   var particles=GameObject.Find("Portal arrival | art pass").GetComponentsInChildren<ParticleSystem>();foreach(var ps in particles)ps.Simulate(1,true,true);
   try{for(int f=0;f<192;f++){foreach(var ps in particles)ps.Simulate(1f/24,true,false);float t=f/24f;for(int j=0;j<mats.Length;j++)mats[j].SetFloat(mats[j].HasProperty("_PreviewTime")?"_PreviewTime":"_CaptureTime",t+2);Vector3 pos,target;
    if(f<96){float x=Mathf.Lerp(-5,5,f/95f);pos=new Vector3(x,1.65f,-91);target=new Vector3(0,3.1f,-101);}else{float k=(f-96)/95f;pos=Vector3.Lerp(new Vector3(-2,1.65f,-97),new Vector3(6,1.65f,-88),k);target=new Vector3(3.4f,2.45f,-91.7f);}
    CaptureEye("motion/frame-"+f.ToString("D4"),pos,target);
   }}finally{for(int j=0;j<mats.Length;j++)mats[j].SetFloat(mats[j].HasProperty("_PreviewTime")?"_PreviewTime":"_CaptureTime",old[j]);}
   File.WriteAllText(Review+"/motion.txt","192 native Unity 398x224 frames /24fps. Moving editor camera, eye1.65m; first4s arch, second4s sign. Deterministic magic shader clock; actual scene assets. No Play walkthrough/audio captured.");
  }
  static Renderer[] HideCaptureLabels(){var rs=UnityEngine.Object.FindObjectsByType<TMPro.TMP_Text>(FindObjectsSortMode.None).Where(t=>t.GetComponentInParent<MagicalWayfindingSign>()==null).Select(t=>t.GetComponent<Renderer>()).Where(r=>r!=null&&r.enabled).ToArray();foreach(var r in rs)r.enabled=false;return rs;}
  static void CaptureEye(string suffix,Vector3 position,Vector3 target){
   var hidden=HideCaptureLabels();var go=new GameObject("Arrival gameplay-height review");var c=go.AddComponent<Camera>();c.transform.position=position;c.transform.LookAt(target);c.fieldOfView=65;c.clearFlags=CameraClearFlags.Skybox;
   var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;var list=new SerializedObject(pipeline).FindProperty("m_RendererDataList");int index=-1;
   for(int i=0;i<list.arraySize;i++)if(AssetDatabase.GetAssetPath(list.GetArrayElementAtIndex(i).objectReferenceValue)=="Assets/Game/Rendering/Readable/Readable_Renderer.asset")index=i;
   if(index<0)throw new Exception("Readable renderer missing");c.GetUniversalAdditionalCameraData().SetRenderer(index);
   var rt=new RenderTexture(398,224,24);var tex=new Texture2D(398,224,TextureFormat.RGB24,false);var old=RenderTexture.active;try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,398,224),0,0);tex.Apply();File.WriteAllBytes(Review+"/"+suffix+"-224.png",tex.EncodeToPNG());}finally{foreach(var r in hidden)if(r!=null)r.enabled=true;RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(go);rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}
  }
  static void Capture(string suffix){var hidden=HideCaptureLabels();var go=new GameObject("Portal review camera");var c=go.AddComponent<Camera>();c.transform.position=new Vector3(11,3.1f,-88);c.transform.LookAt(new Vector3(0,2.6f,-101));c.fieldOfView=58;c.clearFlags=CameraClearFlags.Skybox;var rt=new RenderTexture(1280,800,24);var tex=new Texture2D(1280,800,TextureFormat.RGB24,false);var old=RenderTexture.active;try{c.targetTexture=rt;c.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,800),0,0);tex.Apply();File.WriteAllBytes(Out+"/"+suffix+".png",tex.EncodeToPNG());}finally{foreach(var r in hidden)if(r!=null)r.enabled=true;RenderTexture.active=old;UnityEngine.Object.DestroyImmediate(go);rt.Release();UnityEngine.Object.DestroyImmediate(rt);UnityEngine.Object.DestroyImmediate(tex);}}
 }
}
