using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class EnvironmentRouteCorrectionPass
    {
        public const string RootName="Environment corrections | portal and farmhouse routes";
        const string Report="output/house-night/route-correction.txt";
        const string Architecture="Assets/Game/Art/FranksFarmArchitecture/";
        const string RockModel="Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/Rock_Medium_3.fbx";
        static readonly string[] Preserve={"Wayfinding destination | first forest bend","Distant castle and long bridge | 2D backdrop",
            "Front door | locked at night","Porch lantern | visual study","Warm porch pool | independent of Frank awake signal"};

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Portal and Farmhouse Route Corrections")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            if(roots.Any(g=>g.name==RootName))throw new InvalidOperationException("Route correction is already installed; review or undo before repeating.");
            var all=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Named(string n)=>all.Single(t=>t.name==n);
            var terrainRoot=Named(TerrainRemodelPass.RootName);
            var terrainFilter=Named("Relief | Continuous authoritative terrain").GetComponent<MeshFilter>();
            var ground=terrainFilter.GetComponent<MeshCollider>();
            var portal=Named("Portal arrival | art pass");
            var reference=Named(EnvironmentReferenceOnePass.RootName);
            var previousMasonry=Named(OvernightEnvironmentPass.RootName);
            var shell=Named("02 | Compact house shell");
            var yard=Named("12 | Far yard freight house and approach");
            var porch=Named("Meshy porch | fitted main entrance").GetComponent<MeshFilter>();
            var meshTrees=Named(NightMeshyPlacementPass.RootName).GetComponentsInChildren<MeshFilter>()
                .Where(m=>m.name.StartsWith("Meshy tree ")).ToArray();
            if(!terrainRoot.Find(HouseLandscapeNightPass.Revision) || !ground || terrainFilter.sharedMesh!=ground.sharedMesh ||
                !porch || meshTrees.Length==0)throw new InvalidOperationException("Current raised terrain and fitted Meshy porch/trees are required.");
            var poses=Preserve.Select(n=>new Pose(Named(n))).ToArray();
            var stone=Need<Material>(Architecture+"Weathered_limestone.mat");
            var wood=Need<Material>(Architecture+"Old_oak.mat");
            var iron=Need<Material>(Architecture+"Black_iron.mat");
            var outcrop=Need<GameObject>(RockModel);
            var rockMaterial=Need<Material>("Assets/Game/Art/FranksConveyor/Prop_Rocks.mat");
            var barkSource=Need<Material>("Assets/Game/Art/FranksConveyor/Prop_Bark_NormalTree.mat");
            if(!barkSource.GetTexture("_BaseMap"))throw new InvalidOperationException("Existing bark texture is missing.");
            string run="Assets/Game/Art/TerrainRemodel/RouteCorrection_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run); AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed.");
            Undo.IncrementCurrentGroup(); int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Correct portal and farmhouse paths");
            var report=new List<string>{"Portal/farmhouse scoped corrections; no shoreline or water assets changed."};
            try
            {
                Physics.SyncTransforms();
                var root=Zone(null,RootName);
                var apron=Zone(root,"01 | Portal landing and joined cliff edge");
                var backyard=Zone(root,"02 | Backyard perimeter and grounded descent");
                UpdateHeadlandRoad(terrainFilter,ground,run);
                var legacyApron=portal.GetComponentsInChildren<Renderer>().Where(r=>r.name.StartsWith("Landing stone ")).ToArray();
                foreach(var r in legacyApron)Hide(r);
                var tiles=new List<Vector3>();
                Pave(tiles,ground,-102.9f,-97.4f,0,6.85f,1.05f,.62f,.029f);
                MakeMesh(apron,"Portal | worn limestone setts",tiles,stone,run+"/PortalPaving.asset");

                var oldEdge=new HashSet<string>{"Bridge parapet masonry","Weathered stone coping","Stone bridge pier"};
                foreach(Transform t in previousMasonry)
                    if(oldEdge.Contains(t.name) && t.position.z>=-112.5f && t.position.z<=-94)
                        Retire(t);
                foreach(Transform t in reference)
                    if((t.name=="Weathered cliff rail" || t.name=="Cliff post" || t.name=="Visible rail boundary collider") &&
                        t.position.z>=-113f && t.position.z<-94.15f) Retire(t);
                Vector2 PortalEdge(float z)
                {
                    float taper=Mathf.InverseLerp(-111.9f,-108,z);
                    return new Vector2(TerrainRemodelPass.HillCoastTopX(z)-Mathf.Lerp(1.4f,.65f,taper),z);
                }
                var wall=Zone(apron,"Stone landing barrier | joins wood trail fence");
                for(int i=0;i<14;i++)
                {
                    float a=-112+i*1.275f,b=Mathf.Min(-94.0f,a+1.275f);
                    if(b<=a)continue;
                    var u=PortalEdge(a);var v=PortalEdge(b);
                    Wall(wall,ground,u,v,.98f,.64f,stone,"Dressed portal masonry");
                    Wall(wall,ground,u,v,.16f,.82f,stone,"Weathered coping",.94f,false);
                }
                var joint=PortalEdge(-94.15f);
                Block(wall,"Masonry-to-oak end pier",At(ground,joint)+Vector3.up*.63f,new Vector3(.82f,1.35f,.82f),Quaternion.identity,stone,true);

                // The only opening between the two sides of the bluff is through the house.
                BuildFlank(backyard,ground,stone,iron,false);
                BuildFlank(backyard,ground,stone,iron,true);
                var berm=Zone(backyard,"West flank | exposed wooded outcrops");
                for(int i=0;i<9;i++)
                    Rock(berm,ground,outcrop,rockMaterial,-14.9f-i*3.65f,3.9f+.54f*Mathf.Sin(i*2.6f),
                        2.15f+.72f*Mathf.Cos(i*1.53f),i*61f);
                foreach(Transform t in yard)
                    if(t.name=="Worn yard paving" && t.position.z>=22 && t.position.z<67)
                        foreach(var r in t.GetComponentsInChildren<Renderer>())Hide(r);
                tiles.Clear();
                Pave(tiles,ground,20.05f,67.0f,0,2.23f,1.07f,.65f,.023f);
                MakeMesh(backyard,"Rear route | pavers fitted to slope",tiles,stone,run+"/RearPaving.asset");
                var rails=Zone(backyard,"Rear descent | ground-following handrails");
                foreach(float side in new[]{-1f,1f})
                {
                    float x=side*2.9f;
                    for(float z=20.8f;z<45;z+=2.15f)
                    {
                        var p=At(ground,new Vector2(x,z));
                        Block(rails,"Oak post",p+Vector3.up*.46f,new Vector3(.16f,1.01f,.16f),Quaternion.identity,wood,true);
                        Wall(rails,ground,new Vector2(x,z),new Vector2(x,z+2.15f),.16f,.15f,wood,"Oak handrail",.86f,true);
                    }
                }

                var footprint=porch.GetComponent<MeshRenderer>().bounds;
                TrimPorch(porch,run+"/PorchAtFacade.asset");
                foreach(var r in shell.GetComponentsInChildren<Renderer>())
                    if(r.name=="Porch footing" || (r.name=="Facade upright" && Mathf.Abs(r.transform.position.x)<.06f))Hide(r);

                var bark=new Material(meshTrees[0].GetComponent<MeshRenderer>().sharedMaterials[0]) {name="Textured weathered bark"};
                bark.SetTexture("_BaseMap",barkSource.GetTexture("_BaseMap"));
                if(bark.HasProperty("_BaseColor"))bark.SetColor("_BaseColor",new Color(.76f,.73f,.68f,1));
                if(bark.HasProperty("_BumpMap") && barkSource.GetTexture("_BumpMap"))
                { bark.SetTexture("_BumpMap",barkSource.GetTexture("_BumpMap")); bark.EnableKeyword("_NORMALMAP"); }
                AssetDatabase.CreateAsset(bark,run+"/WeatheredBark.mat");
                var treeMesh=TexturedTree(meshTrees[0].sharedMesh,run+"/TexturedTree.asset");
                foreach(var mf in meshTrees)
                {
                    var mr=mf.GetComponent<MeshRenderer>(); var materials=mr.sharedMaterials; materials[0]=bark;
                    Undo.RecordObject(mf,"Add bark UV coordinates");Undo.RecordObject(mr,"Apply existing bark texture");
                    mf.sharedMesh=treeMesh;mr.sharedMaterials=materials;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mf);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(mr);
                }
                var candidateTrees=all.Where(t=>t.gameObject.activeInHierarchy && IsTree(t) &&
                    t.position.z>=-180 && t.position.z<=25 && Mathf.Abs(t.position.x)<53).ToArray();
                var set=new HashSet<Transform>(candidateTrees);
                var topTrees=candidateTrees.Where(t=>!HasTreeAncestor(t,set)).ToArray();
                int moved=0,checkedRoots=0,rearranged=0,forestVariation=0;
                var treeVertices=new Dictionary<Mesh,Vector3[]>();
                foreach(var t in topTrees)
                {
                    if(!TryTreeBase(t,treeVertices,out var bounds,out var basePoint))continue;
                    var original=t.position;
                    float variation=Mathf.Repeat(Mathf.Sin(original.x*3.41f+original.z*2.13f)*413.43f,1);
                    if(original.z>-92 && original.z<-34 && variation<.22f &&
                        Mathf.Abs(original.x-TerrainRemodelPass.HillRoadCentre(original.z))>5.7f &&
                        Mathf.Abs(original.x-ForestApproachPass.FootRouteCentre(original.z))>3.3f &&
                        !t.GetComponentsInChildren<Collider>().Any(c=>c.enabled))
                    {
                        Undo.RecordObject(t,"Break repeated forest tree spacing and crown size");
                        t.localScale=Vector3.Scale(t.localScale,new Vector3(1.04f,.88f+variation*.98f,.94f));
                        t.Rotate(0,(variation-.11f)*160f,0,Space.World);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                        TryTreeBase(t,treeVertices,out bounds,out basePoint);
                        forestVariation++;
                    }
                    if(!TryAt(ground,new Vector2(basePoint.x,basePoint.z),out var actual))continue;
                    checkedRoots++;
                    var pos=t.position;
                    float dy=actual.y-basePoint.y-.07f;
                    if(dy<-.045f && dy> -10f){ RecordMove(t,pos+Vector3.up*dy);moved++; }
                    // Pull visible trunks clear of the new bend, keeping neighboring clumps instead of rows.
                    var p=t.position;
                    if(p.z<-107 && p.z>-160 && Mathf.Abs(p.x-SideCentre(p.z))<SideWidth(p.z)+.64f)
                    {
                        float direction=p.x<SideCentre(p.z)?-1:1;
                        var target=new Vector2(SideCentre(p.z)+direction*(SideWidth(p.z)+1.45f),p.z+Mathf.Sin(p.z*2.03f)*.68f);
                        if(TerrainRemodelPass.InHillSurface(target.x,target.y) &&
                            topTrees.All(o=>o==t || Vector2.Distance(target,new Vector2(o.position.x,o.position.z))>1.6f) &&
                            TryAt(ground,target,out var planted) && TryTreeBase(t,treeVertices,out _,out basePoint))
                        {
                            var delta=planted-basePoint-Vector3.up*.07f;
                            RecordMove(t,t.position+delta);rearranged++;
                        }
                    }
                    if(t.TryGetComponent<VegetationWind>(out var wind) && TryTreeBase(t,treeVertices,out bounds,out _))
                    {
                        var so=new SerializedObject(wind);
                        so.FindProperty("anchor").vector3Value=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                        so.FindProperty("height").floatValue=bounds.size.y;
                        so.ApplyModifiedProperties();
                    }
                }
                foreach(var pose in poses) if(!pose.Matches())throw new InvalidOperationException("Protected scene transform changed: "+pose.target.name);
                report.Add($"Trees with readable mesh/ground={checkedRoots}; lowered floating bases={moved}; route clearance relocations={rearranged}; varied forest crowns={forestVariation}; generated trunks textured={meshTrees.Length}.");
                report.Add($"Porch trimmed at facade z=-.32; prior bounds {footprint}. Footings and center facade upright renderers hidden; stair/door colliders untouched.");
                report.Add("Both flank walls meet the house and terrain edges. Exterior bypasses and rear grade need CharacterController proof in Play.");
                Physics.SyncTransforms();
                Directory.CreateDirectory(Path.GetDirectoryName(Report));File.WriteAllLines(Report,report);
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Portal and farmhouse corrections ready for native route verification and save.");
            }
            catch {Undo.RevertAllDownToGroup(undo);throw;}
        }

        static float SideCentre(float z)
        {
            float[] zs={-102,-110,-121,-131,-142,-151,-164};
            float[] xs={0,3.65f,3.8f,.4f,-6.6f,-12.4f,-16};
            for(int i=0;i<zs.Length-1;i++)
                if(z>=zs[i+1])return Mathf.Lerp(xs[i],xs[i+1],Mathf.SmoothStep(0,1,Mathf.InverseLerp(zs[i],zs[i+1],z)));
            return xs[xs.Length-1];
        }
        static float SideWidth(float z)=>Mathf.Lerp(1.34f,-1.05f,Mathf.SmoothStep(0,1,Mathf.InverseLerp(-148,-165,z)));
        static void UpdateHeadlandRoad(MeshFilter filter,MeshCollider ground,string run)
        {
            var mesh=Object.Instantiate(filter.sharedMesh);
            mesh.name="Continuous ground | narrow headland bend";
            var points=mesh.vertices;var road=mesh.uv;var width=mesh.uv2;
            for(int i=0;i<points.Length;i++)
            {
                var p=points[i]; if(p.z>=-102)continue;
                float mix=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-102,-112,p.z));
                road[i].x=Mathf.Lerp(road[i].x,p.x-SideCentre(p.z),mix);
                width[i].y=Mathf.Lerp(width[i].y,SideWidth(p.z),mix);
            }
            mesh.uv=road;mesh.uv2=width;AssetDatabase.CreateAsset(mesh,run+"/HeadlandRoad.asset");
            Undo.RecordObject(filter,"Paint headland trail");Undo.RecordObject(ground,"Keep collider on identical terrain");
            filter.sharedMesh=mesh;ground.sharedMesh=null;ground.sharedMesh=mesh;Physics.SyncTransforms();
        }

        static void BuildFlank(Transform parent,MeshCollider ground,Material stone,Material iron,bool east)
        {
            var root=Zone(parent,east?"Cliff wall | behind woodshed":"Wooded berm | west flank");
            float z=east?15.45f:5.8f;
            float edge=east?TerrainRemodelPass.HillCoastTopX(z)-.52f:TerrainRemodelPass.HillWestX(z)+.48f;
            float inner=east?11.9f:-11.9f;
            int sections=Mathf.CeilToInt(Mathf.Abs(edge-inner)/2.1f);
            for(int i=0;i<sections;i++)
            {
                float a=Mathf.Lerp(inner,edge,i/(float)sections),b=Mathf.Lerp(inner,edge,(i+1)/(float)sections);
                Vector2 u=new Vector2(a,z),v=new Vector2(b,z);
                float h=2.45f+.17f*Mathf.Sin(i*2.44f);
                Wall(root,ground,u,v,h,east?.94f:1.7f,stone,east?"High cliff masonry":"High forest stone berm",-.16f,true);
                Wall(root,ground,u,v,.21f,east?1.08f:1.83f,stone,"Rough stone cap",h-.16f,false);
                var p=At(ground,(u+v)*.5f);
                Block(root,"Dark thorn on perimeter",p+Vector3.up*(h+.20f),new Vector3(.09f,.71f,.10f),
                    Quaternion.Euler(11*Mathf.Sin(i),0,21*Mathf.Cos(i*1.7f)),iron,false);
            }
        }
        static void Pave(List<Vector3> tris,MeshCollider ground,float from,float to,float cx,float half,float length,float width,float offset)
        {
            // Apron uses x=0..6.85; rear lane is centered on x=0.
            float x0=half>5?cx:cx-half,x1=cx+half;
            int row=0;
            for(float z=from;z<to;z+=length)
            {
                float shift=(row++%2)*width*.45f;
                for(float x=x0-shift;x<x1;x+=width)
                {
                    float a=Mathf.Max(x0,x)+.025f,b=Mathf.Min(x1,x+width)-.025f;
                    float c=z+.027f,d=Mathf.Min(to,z+length)-.027f;
                    if(b<=a || d<=c)continue;
                    Vector3 P(float px,float pz)=>At(ground,new Vector2(px,pz))+Vector3.up*offset;
                    var p0=P(a,c);var p1=P(b,c);var p2=P(a,d);var p3=P(b,d);var mid=P((a+b)*.5f,(c+d)*.5f);
                    tris.AddRange(new[]{p0,p2,mid,p2,p3,mid,p3,p1,mid,p1,p0,mid});
                }
            }
        }
        static void MakeMesh(Transform parent,string name,List<Vector3> tris,Material material,string path)
        {
            var mesh=new Mesh {name=name};
            mesh.SetVertices(tris);
            mesh.SetUVs(0,tris.Select(v=>new Vector2(v.x*.55f,v.z*.55f)).ToList());
            mesh.SetTriangles(Enumerable.Range(0,tris.Count).ToArray(),0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            var t=Zone(parent,name);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        }

        static void TrimPorch(MeshFilter filter,string path)
        {
            var source=filter.sharedMesh;var points=source.vertices;var normals=source.normals;var uv=source.uv;
            var pv=new List<Vector3>();var nv=new List<Vector3>();var tv=new List<Vector2>();
            var groups=new List<int[]>();
            float Plane(Vector3 p)=>-.32f-filter.transform.TransformPoint(p).z;
            for(int s=0;s<source.subMeshCount;s++)
            {
                var indices=new List<int>(); var input=source.GetTriangles(s);
                for(int i=0;i<input.Length;i+=3)
                {
                    var outPoly=new List<(Vector3 p,Vector3 n,Vector2 t)>();
                    for(int j=0;j<3;j++)
                    {
                        int a=input[i+j],b=input[i+(j+1)%3];float da=Plane(points[a]),db=Plane(points[b]);
                        if(da>=0)outPoly.Add((points[a],normals[a],uv[a]));
                        if((da>=0)!=(db>=0))
                        {
                            float f=da/(da-db);
                            outPoly.Add((Vector3.LerpUnclamped(points[a],points[b],f),Vector3.LerpUnclamped(normals[a],normals[b],f).normalized,Vector2.LerpUnclamped(uv[a],uv[b],f)));
                        }
                    }
                    int k=pv.Count;
                    foreach(var q in outPoly){pv.Add(q.p);nv.Add(q.n);tv.Add(q.t);}
                    for(int j=1;j+1<outPoly.Count;j++)indices.AddRange(new[]{k,k+j,k+j+1});
                }
                groups.Add(indices.ToArray());
            }
            if(pv.Count<source.vertexCount/3)throw new InvalidOperationException("Unexpected porch clipping amount.");
            var mesh=new Mesh {name="Fitted Meshy porch | facade interface trimmed"};
            mesh.SetVertices(pv);mesh.SetNormals(nv);mesh.SetUVs(0,tv);mesh.subMeshCount=groups.Count;
            for(int i=0;i<groups.Count;i++)mesh.SetTriangles(groups[i],i);
            mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Remove porch/facade mesh overlap");filter.sharedMesh=mesh;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
        }

        static Mesh TexturedTree(Mesh source,string path)
        {
            var m=Object.Instantiate(source);m.name="Meshy tree | cylindrical bark coordinates";
            var points=m.vertices; var uv=m.uv;
            var barkVertices=new HashSet<int>(m.GetTriangles(0));
            // Normalized trunk mesh: repeating bark around trunk and vertically. Crown shader is unchanged.
            foreach(int i in barkVertices)
                uv[i]=new Vector2(Mathf.Atan2(points[i].z,points[i].x)/(Mathf.PI*2)+.5f,points[i].y*4.2f);
            m.uv=uv;AssetDatabase.CreateAsset(m,path);return m;
        }

        static bool IsTree(Transform t)=>t.name.StartsWith("Pine_") || t.name.StartsWith("CommonTree_") ||
            t.name.StartsWith("TwistedTree_") || t.name.StartsWith("DeadTree_") || t.name.StartsWith("Meshy tree ");
        static bool HasTreeAncestor(Transform t,HashSet<Transform> set)
        { for(var p=t.parent;p;p=p.parent)if(set.Contains(p))return true; return false; }
        static bool TryTreeBase(Transform t,Dictionary<Mesh,Vector3[]> cache,out Bounds bounds,out Vector3 foot)
        {
            bounds=new Bounds();foot=default;bool found=false;
            foreach(var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                if(!mf.sharedMesh || !mf.TryGetComponent<MeshRenderer>(out var r) || !r.enabled)continue;
                if(!cache.TryGetValue(mf.sharedMesh,out var vertices))
                {
                    using(var meshes=MeshUtility.AcquireReadOnlyMeshData(mf.sharedMesh))
                    using(var buffer=new NativeArray<Vector3>(meshes[0].vertexCount,Allocator.Temp))
                    {
                        meshes[0].GetVertices(buffer);
                        vertices=buffer.ToArray();
                    }
                    cache.Add(mf.sharedMesh,vertices);
                }
                foreach(var v in vertices)
                {
                    var p=mf.transform.TransformPoint(v);
                    if(!found){bounds=new Bounds(p,Vector3.zero);foot=p;found=true;}
                    else {bounds.Encapsulate(p);if(p.y<foot.y)foot=p;}
                }
            }
            return found;
        }
        static void RecordMove(Transform t,Vector3 p)
        { Undo.RecordObject(t,"Replant tree on terrain");t.position=p;PrefabUtility.RecordPrefabInstancePropertyModifications(t); }
        static void Retire(Transform t)
        {
            foreach(var r in t.GetComponents<Renderer>())Hide(r);
            foreach(var c in t.GetComponents<Collider>())if(c.enabled){Undo.RecordObject(c,"Replace old edge collider");c.enabled=false;}
        }
        static void Hide(Renderer r)
        { if(!r.enabled)return;Undo.RecordObject(r,"Hide superseded scenery");r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        static void Rock(Transform root,Collider ground,GameObject asset,Material material,float x,float z,float height,float yaw)
        {
            var p=At(ground,new Vector2(x,z));
            var rock=(GameObject)PrefabUtility.InstantiatePrefab(asset,root);
            Undo.RegisterCreatedObjectUndo(rock,"Dress stone berm with existing outcrop");
            rock.name="Weathered west outcrop";
            rock.transform.rotation=Quaternion.Euler(0,yaw,0)*rock.transform.rotation;
            var rr=rock.GetComponentsInChildren<Renderer>();
            Bounds Bounds()
            {
                var b=rr[0].bounds;
                foreach(var r in rr)b.Encapsulate(r.bounds);
                return b;
            }
            rock.transform.localScale*=height/Mathf.Max(.01f,Bounds().size.y);
            var bounds=Bounds();
            rock.transform.position+=p-new Vector3(bounds.center.x,bounds.min.y+.35f,bounds.center.z);
            foreach(var r in rr)r.sharedMaterials=r.sharedMaterials.Select(_=>material).ToArray();
            foreach(var c in rock.GetComponentsInChildren<Collider>())Object.DestroyImmediate(c);
        }
        static void Wall(Transform root,Collider ground,Vector2 a,Vector2 b,float height,float width,Material mat,string name,float rise=0,bool solid=true)
        {
            var u=At(ground,a);var v=At(ground,b);var along=v-u;
            Block(root,name,(u+v)*.5f+Vector3.up*(rise+height*.5f),new Vector3(width,height,along.magnitude+.12f),Quaternion.LookRotation(along),mat,solid);
        }
        static void Block(Transform root,string name,Vector3 position,Vector3 size,Quaternion rotation,Material mat,bool solid)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;g.transform.SetParent(root,false);
            g.transform.SetPositionAndRotation(position,rotation);g.transform.localScale=size;
            g.GetComponent<MeshRenderer>().sharedMaterial=mat;
            if(!solid)Object.DestroyImmediate(g.GetComponent<BoxCollider>());
            Undo.RegisterCreatedObjectUndo(g,"Create route boundary");
        }
        static bool TryAt(Collider support,Vector2 xz,out Vector3 point)
        {
            bool hit=support.Raycast(new Ray(new Vector3(xz.x,22,xz.y),Vector3.down),out var r,48);
            point=r.point;return hit && r.normal.y>.35f;
        }
        static Vector3 At(Collider support,Vector2 xz)
        { if(TryAt(support,xz,out var p))return p;throw new InvalidOperationException($"No terrain at {xz}."); }
        static T Need<T>(string path) where T:Object=>AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing "+path);
        static Transform Zone(Transform parent,string name)
        {
            var g=new GameObject(name);g.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(g,"Create route corrections");return g.transform;
        }
        readonly struct Pose
        {
            public readonly Transform target;
            readonly Transform parent;
            readonly Vector3 p,local,s;
            readonly Quaternion r,lr;
            public Pose(Transform t){target=t;parent=t.parent;p=t.position;local=t.localPosition;s=t.localScale;r=t.rotation;lr=t.localRotation;}
            public bool Matches()=>target && target.parent==parent && target.position.Equals(p) && target.localPosition.Equals(local) &&
                target.localScale.Equals(s) && target.rotation.Equals(r) && target.localRotation.Equals(lr);
        }
    }
}
