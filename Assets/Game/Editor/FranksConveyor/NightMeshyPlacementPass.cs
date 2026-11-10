using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>Places imported meshes for scene review without modifying existing gameplay geometry.</summary>
    public static class NightMeshyPlacementPass
    {
        public const string RootName = "Night Meshy | scene review candidates";
        const string Generated = "Assets/Game/Art/NightMeshy/Generated/";
        const string Report = "output/night-meshy/placement-report.txt";

        [MenuItem("Dark Fantasy/Franks Conveyor/Place Night Meshy Review Candidates")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode before placing the Meshy review models.");

            var roots = scene.GetRootGameObjects();
            var previous = roots.SingleOrDefault(g => g.name == RootName);
            var current = roots.Where(g => g != previous).SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Existing(string name) => current.Single(t => t.name == name);
            var landscape = Existing(TerrainRemodelPass.RootName);
            var terrain = Existing("Relief | Continuous authoritative terrain").GetComponent<MeshCollider>();
            var barnFloor = Existing("Workers room floor").GetComponent<Collider>();
            var frontLantern = Existing("Porch lantern | visual study");
            var frontLight = Existing("Warm porch pool | independent of Frank awake signal");
            var shell = Existing("02 | Compact house shell");
            var dressing = Existing("House approach | studio dressing");
            var stairs = shell.GetComponentsInChildren<Collider>().Where(c => c.name=="Front stair").ToArray();
            if (stairs.Length!=3) throw new InvalidOperationException("Expected three original entry stairs.");
            var iron=AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Black_iron.mat");
            if (!iron) throw new InvalidOperationException("Existing forged iron material is required.");
            var protectedPoses = new[] {
                "Wayfinding destination | first forest bend",
                "Distant castle and long bridge | 2D backdrop",
                "Front door | locked at night", "Inspector desk", "Manifest desk"
            }.Select(n => new Pose(Existing(n))).ToArray();
            if (!landscape.Find(HouseLandscapeNightPass.Revision) || !terrain || !barnFloor)
                throw new InvalidOperationException("Raised farmhouse terrain and working barn are required.");
            if (!Existing("Conveyor | Lower intake split stations").gameObject.activeInHierarchy)
                throw new InvalidOperationException("Install the lower intake layout before positioning its fixture samples.");

            var prefabs = new Dictionary<string, GameObject>();
            GameObject Load(string folder, string name)
            {
                var path = Generated + folder + "/" + name + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!prefab || prefab.GetComponentsInChildren<Collider>(true).Length != 0 ||
                    !prefab.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh && f.sharedMesh.vertexCount > 0))
                    throw new InvalidOperationException("Expected an imported visual-only prefab: " + path);
                prefabs.Add(name,prefab);
                return prefab;
            }
            var tree = Load("Tree","Tree");
            if (!tree.TryGetComponent<VegetationWind>(out _))
                throw new InvalidOperationException("The generated tree prefab is missing its shared wind setup.");
            var porch = Load("Porch","Porch_Full");
            var porchMesh = EntryFitMesh(porch.GetComponent<MeshFilter>().sharedMesh);
            for (int p=1;p<=4;p++) Load("HouseProps",$"HouseProps_Part{p:00}");
            for (int p=1;p<=2;p++) Load("ConveyorKit",$"ConveyorKit_Part{p:00}");
            for (int p=1;p<=3;p++) Load("Animals",$"Animals_Part{p:00}");

            Physics.SyncTransforms();
            var report = new List<string> {
                "Night Meshy candidate placement in the current native scene.",
                "Existing house entry, fixtures, gameplay cargo, castle and waypoint kept.",
                "Static visual candidates only; physical traversal and artistic fit require Play Mode review."
            };
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Place imported Night Meshy review models");
            try
            {
                var owned = Zone(null,RootName + " (building)");
                var frontage = Zone(owned,"01 | Raised house - main entrance and domestic props");
                var woods = Zone(owned,"02 | Portal headland and forest edges - tree forms");
                var stations = Zone(owned,"03 | Lower intake - equipment samples");
                var animals = Zone(owned,"04 | Barn - static creature review");

                // Sink the generated floor below the existing stair approach. Fit the
                // opening independently from the decorative roof height; retain the authored steps.
                var entry=Place(frontage,porch,"Meshy porch | fitted main entrance",
                    OnSurface(terrain,.13f,-2.3f)-Vector3.up*.95f,new Vector3(6.4f,7.6f,5.45f),180,0,report,porchMesh);
                float stairTop=stairs.Max(c => c.bounds.max.y);
                var door=Existing("Front door | locked at night");
                ValidateEntry(entry.GetComponent<MeshFilter>(),stairTop,door.position.z,report);
                HideLegacyPorch(shell,dressing,report);
                RehangLantern(frontage,entry.GetComponent<MeshFilter>(),frontLantern,frontLight,iron,stairTop,report);
                Place(frontage,prefabs["HouseProps_Part01"],"Meshy wood rack | west work bay",
                    OnSurface(terrain,-11.4f,-1.75f), Vector3.one*3.15f,-9,0,report);
                Place(frontage,prefabs["HouseProps_Part02"],"Meshy wagon | west yard shoulder",
                    OnSurface(terrain,-12.65f,-4.2f), Vector3.one*3.7f,21,0,report);
                Place(frontage,prefabs["HouseProps_Part03"],"Meshy trough | east threshold side",
                    OnSurface(terrain,4.75f,-1.9f), Vector3.one*2.15f,-8,0,report);
                Place(frontage,prefabs["HouseProps_Part04"],"Meshy sacks | east side work bay",
                    OnSurface(terrain,10.0f,-1.72f), Vector3.one*2.8f,12,0,report);

                var nearby = current.Where(t => t.gameObject.activeInHierarchy &&
                    (t.name.Contains("Pine_") || t.name.Contains("CommonTree_") || t.name.Contains("TwistedTree_")) &&
                    t.GetComponentsInChildren<MeshRenderer>().Any(r => r.enabled))
                    .Select(t=>new Vector2(t.position.x,t.position.z)).ToList();
                var plantings = new[] {
                    new TreeSite(-21,-132,8.9f,.70f,.62f,114, 3),
                    new TreeSite(-37,-146,10.6f,.67f,.58f,28,-3),
                    new TreeSite(-26,-151,7.5f,.88f,.66f,204,5),
                    new TreeSite(-27,-163,6.8f,.62f,.56f,167,-3),
                    new TreeSite(-18,-178,5.7f,.63f,.53f,62,2),
                    new TreeSite(-34,-62,8.2f,.72f,.65f,159,3),
                    new TreeSite(-16,-14,8.3f,.74f,.62f,18,3),
                    new TreeSite(15,-12,7.0f,.65f,.79f,231,-3)
                };
                int trees=0;
                foreach (var site in plantings)
                {
                    var xz=new Vector2(site.x,site.z);
                    float heightScale=site.height/.851f;
                    // Keep even the canopy away from the two route centres and behind the coast edge.
                    float radius=heightScale*Mathf.Max(site.width,site.depth)*.58f;
                    float edge=Mathf.Min(site.x-TerrainRemodelPass.HillWestX(site.z),TerrainRemodelPass.HillCoastTopX(site.z)-site.x);
                    bool onRoad=site.z>=-102 && Mathf.Abs(site.x-TerrainRemodelPass.HillRoadCentre(site.z)) < radius+3.5f;
                    bool onFoot=site.z>=-89.36f && site.z<=-34 && Mathf.Abs(site.x-ForestApproachPass.FootRouteCentre(site.z)) < radius+1.4f;
                    if (edge<radius+1 || onRoad || onFoot || nearby.Any(p => Vector2.Distance(p,xz)<3.35f))
                    {
                        report.Add($"Tree site ({site.x}, {site.z}) skipped: reserve around existing tree, shore or route.");
                        continue;
                    }
                    var planted=Place(woods,tree,$"Meshy tree {++trees:00} | {(site.z< -100?"headland":"forest edge")}",
                        OnSurface(terrain,site.x,site.z)-Vector3.up*.095f, heightScale*new Vector3(site.width,1,site.depth),
                        site.yaw,site.lean,report);
                    nearby.Add(xz);
                    if (!planted.TryGetComponent<VegetationWind>(out var wind))
                        throw new InvalidOperationException("Tree instance lost its imported wind component.");
                    var bounds = MeshBounds(planted);
                    wind.enabled = false;
                    wind.Configure(planted.GetComponentsInChildren<MeshRenderer>(),bounds,bounds.size.y*.026f,
                        bounds.size.y*.003f,bounds.size.y*.008f,2.5f,4.1f);
                    wind.enabled = true;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(wind);
                }
                if (trees<4) throw new InvalidOperationException($"Only {trees} candidate tree sites fit. Recheck the live terrain.");

                // Full-size equipment on the east edge of the pier, clear of the west bypass and controls.
                Collider PierAt(float z)=>current.Single(t=>t.name=="Pier oak plank" && Mathf.Abs(t.position.z-z)<.01f).GetComponent<Collider>();
                Place(stations,prefabs["ConveyorKit_Part01"],"Meshy crate and lever | inspection floor equipment",
                    OnSurface(PierAt(107),2.08f,107),Vector3.one*2.8f,0,0,report);
                Place(stations,prefabs["ConveyorKit_Part02"],"Meshy rollers | routing floor equipment",
                    OnSurface(PierAt(123),1.90f,123),Vector3.one*4.3f,0,0,report);

                // Reviewing silhouettes along the barn wall keeps them separate from active delivery animals.
                foreach (var item in new[] { (part:1,name:"Rust monster",x:-21.3f,scale:3.7f,yaw:93f),
                    (part:2,name:"Cockatrice",x:-18.65f,scale:3.3f,yaw:102f),(part:3,name:"Owlbear",x:-15.95f,scale:6.4f,yaw:86f) })
                    Place(animals,prefabs[$"Animals_Part{item.part:00}"],$"Meshy {item.name} | static review only",
                        OnSurface(barnFloor,item.x,104.0f),Vector3.one*item.scale,item.yaw,0,report);

                foreach (var pose in protectedPoses) if (!pose.Matches())
                    throw new InvalidOperationException("Unexpected change to protected scene object: "+pose.target.name);
                if (previous) Undo.DestroyObjectImmediate(previous);
                owned.name=RootName;
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                File.WriteAllLines(Report,report);
                EditorSceneManager.MarkSceneDirty(scene);
                Undo.CollapseUndoOperations(undo);
                Debug.Log($"[DarkFantasy] Placed {trees} imported tree instances, porch, four house groups, two lower kit groups and three static creatures. Scene changes are ready for review and save.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        readonly struct TreeSite
        {
            public readonly float x,z,height,width,depth,yaw,lean;
            public TreeSite(float x,float z,float height,float width,float depth,float yaw,float lean)
            {
                this.x=x; this.z=z; this.height=height; this.width=width; this.depth=depth;
                this.yaw=yaw; this.lean=lean;
            }
        }
        readonly struct Pose
        {
            public readonly Transform target;
            readonly Transform parent;
            readonly Vector3 position,localPosition,scale;
            readonly Quaternion rotation,localRotation;
            public Pose(Transform target)
            {
                this.target=target; parent=target.parent; position=target.position; localPosition=target.localPosition;
                scale=target.localScale; rotation=target.rotation; localRotation=target.localRotation;
            }
            public bool Matches()=>target && target.parent==parent && target.position.Equals(position) &&
                target.localPosition.Equals(localPosition) && target.localScale.Equals(scale) &&
                target.rotation.Equals(rotation) && target.localRotation.Equals(localRotation);
        }

        static Transform Zone(Transform parent,string name)
        {
            var go=new GameObject(name);
            if (parent) go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Create Meshy review zone");
            return go.transform;
        }
        static GameObject Place(Transform parent,GameObject prefab,string name,Vector3 contact,Vector3 scale,float yaw,float lean,List<string> report,Mesh replacement=null)
        {
            var placed=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);
            if (!placed) throw new InvalidOperationException("Could not instantiate "+prefab.name);
            Undo.RegisterCreatedObjectUndo(placed,"Place imported Meshy model");
            placed.name=name;
            if (replacement)
            {
                var filter=placed.GetComponent<MeshFilter>();
                filter.sharedMesh=replacement;
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            }
            var t=placed.transform;
            t.localScale=scale;
            t.rotation=Quaternion.Euler(0,yaw,lean);
            t.position=contact;
            var b=MeshBounds(placed);
            t.position+=contact-new Vector3(b.center.x,b.min.y,b.center.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            b=MeshBounds(placed);
            report.Add($"{name} | bottom={new Vector3(b.center.x,b.min.y,b.center.z):F3} | size={b.size:F3} | yaw={yaw} | {AssetDatabase.GetAssetPath(prefab)}");
            return placed;
        }
        static Bounds MeshBounds(GameObject obj)
        {
            var bounds=new Bounds();
            bool found=false;
            // Use mesh vertices, not the renderer bounds expanded for wind.
            foreach (var mf in obj.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var p=mf.transform.TransformPoint(v);
                    if (found) bounds.Encapsulate(p);
                    else { bounds=new Bounds(p,Vector3.zero); found=true; }
                }
            }
            if (!found) throw new InvalidOperationException("Imported candidate has no readable vertices: "+obj.name);
            return bounds;
        }
        static Vector3 OnSurface(Collider support,float x,float z)
        {
            var ray=new Ray(new Vector3(x,support.bounds.max.y+2,z),Vector3.down);
            if (!support.Raycast(ray,out var hit,support.bounds.size.y+4) || hit.normal.y<.45f)
                throw new InvalidOperationException($"No floor on {support.name} at ({x}, {z}).");
            return hit.point;
        }
        static Mesh EntryFitMesh(Mesh source)
        {
            if (!source || !source.isReadable) throw new InvalidOperationException("Missing readable generated porch mesh.");
            const string path=Generated+"Porch/Porch_EntryFit_r1.asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing) return existing;
            var fit=UnityEngine.Object.Instantiate(source);
            fit.name="Meshy porch | opening preserved, compact roof";
            var vertices=fit.vertices;
            var normals=fit.normals;
            for (int i=0;i<vertices.Length;i++)
            {
                if (vertices[i].y<=.53f) continue;
                vertices[i].y=.53f+(vertices[i].y-.53f)*.57f;
                if (normals.Length==vertices.Length)
                {
                    normals[i].y/=.57f;
                    normals[i].Normalize();
                }
            }
            fit.vertices=vertices;
            if (normals.Length==vertices.Length) fit.normals=normals;
            fit.RecalculateBounds();
            AssetDatabase.CreateAsset(fit,path);
            AssetDatabase.SaveAssets();
            return fit;
        }

        static void ValidateEntry(MeshFilter filter,float stairTop,float doorZ,List<string> report)
        {
            var floor=stairTop+.006f;
            var min=new Vector3(-.75f,floor,filter.GetComponent<MeshRenderer>().bounds.min.z-.03f);
            var max=new Vector3(.75f,floor+2.4f,doorZ-.04f);
            var world=filter.sharedMesh.vertices.Select(filter.transform.TransformPoint).ToArray();
            var triangles=filter.sharedMesh.triangles;
            for (int i=0;i<triangles.Length;i+=3)
            {
                var clipped=new List<Vector3> {world[triangles[i]],world[triangles[i+1]],world[triangles[i+2]]};
                for (int axis=0;axis<3 && clipped.Count>0;axis++)
                {
                    Clip(clipped,axis,min[axis],true);
                    Clip(clipped,axis,max[axis],false);
                }
                if (clipped.Count>0) throw new InvalidOperationException("Fitted porch mesh overlaps the 1.5m × 2.4m main entry clearance.");
            }
            report.Add($"Generated porch mesh clears the full 1.5 × 2.4 m entry prism above stairs (y={floor:F3}..{max.y:F3}); original door and stairs retained.");
        }

        static void Clip(List<Vector3> polygon,int axis,float edge,bool keepAbove)
        {
            if (polygon.Count==0) return;
            var output=new List<Vector3>(polygon.Count+1);
            for (int i=0;i<polygon.Count;i++)
            {
                var a=polygon[i]; var b=polygon[(i+1)%polygon.Count];
                float da=(a[axis]-edge)*(keepAbove?1:-1), db=(b[axis]-edge)*(keepAbove?1:-1);
                if (da>=0) output.Add(a);
                if ((da>=0)!=(db>=0)) output.Add(Vector3.LerpUnclamped(a,b,da/(da-db)));
            }
            polygon.Clear(); polygon.AddRange(output);
        }

        static void HideLegacyPorch(Transform shell,Transform dressing,List<string> report)
        {
            var shellNames=new HashSet<string> {
                "Porch oak column","Porch knee brace","Entrance canopy slate slope","Entrance canopy slate course",
                "Entrance canopy ridge","Entrance canopy gable infill","Entrance canopy barge left",
                "Entrance canopy barge right","Entrance canopy king post","Entrance canopy tie"
            };
            var hardwareNames=new HashSet<string> {"Porch iron foot band","Porch iron joint plate","Broad forged pin"};
            var old=shell.GetComponentsInChildren<Renderer>().Where(r=>shellNames.Contains(r.name))
                .Concat(dressing.GetComponentsInChildren<Renderer>().Where(r=>hardwareNames.Contains(r.name))).ToArray();
            if (old.Length<12) throw new InvalidOperationException("Original porch decoration layout differs; inspect before replacement.");
            foreach (var renderer in old)
            {
                Undo.RecordObject(renderer,"Hide replaced porch decoration");
                renderer.enabled=false;
            }
            report.Add($"Hidden {old.Length} exact legacy canopy, column and ironwork renderers; no colliders changed.");
        }

        static void RehangLantern(Transform group,MeshFilter entry,Transform lantern,Transform light,Material iron,float stairTop,List<string> report)
        {
            var p=new Vector3(1.38f,stairTop+2.18f,-4.62f);
            Undo.RecordObject(lantern,"Rehang existing porch lantern");
            Undo.RecordObject(light,"Move existing warm porch pool");
            lantern.position=p;
            light.position=p+new Vector3(.02f,.03f,-.28f);
            float top=lantern.GetComponentsInChildren<Renderer>().Max(r=>r.bounds.max.y);
            var vertices=entry.sharedMesh.vertices.Select(entry.transform.TransformPoint).ToArray();
            var tris=entry.sharedMesh.triangles;
            float roof=float.PositiveInfinity;
            for (int i=0;i<tris.Length;i+=3)
            {
                var a=vertices[tris[i]]; var b=vertices[tris[i+1]]; var c=vertices[tris[i+2]];
                float d=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                if (Mathf.Abs(d)<.0000001f) continue;
                float u=((b.z-c.z)*(p.x-c.x)+(c.x-b.x)*(p.z-c.z))/d;
                float v=((c.z-a.z)*(p.x-c.x)+(a.x-c.x)*(p.z-c.z))/d;
                if (u<0 || v<0 || u+v>1) continue;
                float y=a.y*u+b.y*v+c.y*(1-u-v);
                if (y>top+.04f) roof=Mathf.Min(roof,y);
            }
            if (float.IsInfinity(roof) || roof-top>2f)
                throw new InvalidOperationException("Cannot attach the hanging lantern to the generated eave.");
            var hanger=GameObject.CreatePrimitive(PrimitiveType.Cube);
            hanger.name="Forged lantern suspension";
            hanger.transform.SetParent(group,false);
            hanger.transform.position=new Vector3(p.x,(top+roof)*.5f,p.z);
            hanger.transform.localScale=new Vector3(.038f,roof-top+.02f,.038f);
            UnityEngine.Object.DestroyImmediate(hanger.GetComponent<Collider>());
            hanger.GetComponent<Renderer>().sharedMaterial=iron;
            Undo.RegisterCreatedObjectUndo(hanger,"Attach porch lantern suspension");
            report.Add($"Existing registered porch light rehung at {p:F3}; attachment y={roof:F3}, window story light untouched.");
        }
    }
}
