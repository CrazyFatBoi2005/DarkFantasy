using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>One-time upgrade of the current continuous terrain; never restores older scene poses.</summary>
    public static class HouseLandscapeNightPass
    {
        public const string Revision = "Night landscape | headland and farmhouse";
        const string Art = "Assets/Game/Art/TerrainRemodel";
        const string Nature = "Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/";
        const string Props = "Assets/Game/Art/FranksConveyor/Prop_";
        static readonly string[] Protected = { "Wayfinding destination | first forest bend", "Distant castle and long bridge | 2D backdrop" };
        static readonly string[] Models = { "Pine_3", "Pine_5", "CommonTree_3", "TwistedTree_2" };

        [MenuItem("Dark Fantasy/Franks Conveyor/Install Raised Farmhouse and Headland")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open and save FranksConveyor in Edit Mode first.");
            var roots = scene.GetRootGameObjects();
            Transform Root(string n) => roots.Single(g => g.name == n && g.activeSelf).transform;
            var terrain = Root(TerrainRemodelPass.RootName);
            if (terrain.Find(Revision)) throw new InvalidOperationException("This landscape revision is already installed.");
            var mf = terrain.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Relief | Continuous authoritative terrain");
            var ground = mf.GetComponent<MeshCollider>();
            var dressing = Root("House approach | studio dressing");
            var shell = Root("02 | Compact house shell");
            var rooms = Root("03 | Rooms and story props");
            var yard = Root("12 | Far yard freight house and approach");
            var level = Root("Conveyor | Level flow").GetComponent<ConveyorLevel>();
            var flow = new SerializedObject(level);
            if (!ground || ground.sharedMesh != mf.sharedMesh || !ground.transform.localToWorldMatrix.Equals(Matrix4x4.identity))
                throw new InvalidOperationException("Continuous terrain collider must share the world-space visual mesh.");
            if (!NearHeight(ground, 0, 1, 0) || !NearHeight(ground, 0, -99, -6) || !NearHeight(ground, 10, 89, 0))
                throw new InvalidOperationException("Base terrain differs from the documented live profile. Inspect before migration.");
            var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToArray();
            var protectedPoses = Protected.Select(n => new Pose(all.Single(t => t.name == n))).ToArray();
            var porchLights = new[] { "Porch lantern | visual study", "Warm porch pool | independent of Frank awake signal" }
                .Select(n => all.SingleOrDefault(t => t.name == n)).Where(t => t).ToArray();
            var awakeLight = flow.FindProperty("windowLight").objectReferenceValue as Light;
            if (awakeLight) porchLights = porchLights.Concat(new[] { awakeLight.transform }).Distinct().ToArray();
            var models = Models.ToDictionary(n => n, n => Required<GameObject>(Nature + n + ".fbx"));
            var materials = models.Values.SelectMany(m => m.GetComponentsInChildren<Renderer>())
                .SelectMany(r => r.sharedMaterials).Where(m => m).Distinct()
                .ToDictionary(m => m, m => Required<Material>(Props +
                    (m.name=="Bark_TwistedTree"?"Bark_NormalTree":m.name.Replace('/', '_')) + ".mat"));
            var dampSource = dressing.GetComponentsInChildren<MeshRenderer>().First(r => r.name.StartsWith("Damp_")).sharedMaterial;
            var stone = Required<Material>("Assets/Game/Art/FranksFarmArchitecture/Weathered_limestone.mat");
            var targets = GatherGrounded(roots, yard).ToArray();
            var offsets = new List<(Transform target, Vector3 sample, float oldY)>();
            var retire = new List<Transform>();
            Physics.SyncTransforms();
            foreach (var t in targets)
            {
                var p = t.position;
                if ((p.z < -112 && IsRail(t)) || (p.z < -143 && !TerrainRemodelPass.InHillSurface(p.x,p.z)))
                { retire.Add(t); continue; }
                if (OvernightEnvironmentPass.IsPlantRoot(t.name) && TryMeshFoot(t, out var foot)) p = foot;
                if (Hit(ground, p.x,p.z,out float y) && p.y > y-3 && p.y < y+9)
                    offsets.Add((t,p,y));
            }

            string run = Art + "/HouseHill_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);
            AssetDatabase.Refresh();
            if (!EditorSceneManager.SaveScene(scene, run + "/Before.unity", true)) throw new IOException("Could not save the scene backup.");

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Raised farmhouse and coastal headland");
            try
            {
                var geometry = TerrainRemodelPass.BuildGeometry(true);
                AssetDatabase.CreateAsset(geometry.Mesh, run + "/Terrain.asset");
                Undo.RecordObject(mf,"Replace continuous ground mesh");
                Undo.RecordObject(ground,"Replace matching terrain collider");
                mf.sharedMesh = geometry.Mesh;
                ground.sharedMesh = null;
                ground.sharedMesh = geometry.Mesh;
                Physics.SyncTransforms();

                foreach (var item in offsets)
                {
                    if (Hit(ground,item.sample.x,item.sample.z,out float y))
                        Lift(item.target,item.target.name=="Worn yard paving"?y+.035f-item.target.position.y:y-item.oldY);
                    else if (item.sample.z < -143) retire.Add(item.target);
                }
                foreach (var t in retire.Distinct()) { Undo.RecordObject(t.gameObject,"Retire unsupported legacy shoreline object"); t.gameObject.SetActive(false); }

                float rise = TerrainRemodelPass.HouseRise;
                Lift(shell,rise);
                Lift(rooms,rise);
                foreach (var t in porchLights)
                    if (!t.IsChildOf(shell) && !t.IsChildOf(rooms) && !t.IsChildOf(dressing)) Lift(t,rise);
                var facade = Zone(shell, "House | porch and entry");
                var facadeNames = new HashSet<string> { "Porch footing", "Porch oak column", "Porch knee brace", "Front facade pier" };
                foreach (var t in shell.Cast<Transform>().Where(t => facadeNames.Contains(t.name)).ToArray()) Reparent(t,facade);
                var frontage = Zone(dressing, "Frontage | forged hardware and household work");
                var damp = Zone(dressing, "Frontage | wet road");
                foreach (var t in dressing.Cast<Transform>().Where(t => t != frontage && t != damp).ToArray())
                {
                    if (t.name.StartsWith("Damp_") && t.TryGetComponent<MeshFilter>(out var patch))
                    {
                        RetargetPatch(patch,ground,run + "/" + t.name + ".asset");
                        Reparent(t,damp);
                    }
                    else Reparent(t,frontage);
                }
                Lift(frontage,rise);
                var wet = new Material(dampSource) { name = "Shallow rainwater in compressed dirt" };
                if (wet.HasProperty("_Smoothness")) wet.SetFloat("_Smoothness",.42f);
                AssetDatabase.CreateAsset(wet,run + "/Rainwater.mat");
                Puddle(damp,ground,run,wet,"Threshold puddle",-3.45f,-5.5f,.58f,.73f);
                Puddle(damp,ground,run,wet,"Outer rut puddle",TerrainRemodelPass.HillRoadCentre(-13)+1.55f,-13,.29f,.81f);

                var installed = Zone(terrain,Revision);
                var headland = Zone(installed,"01 | Portal right - rocky headland");
                var forest = Zone(installed,"02 | Two forest routes - varied silhouettes");
                var boundaries = Zone(installed,"03 | Coastal edge and inland rock lines");
                var meadow = Zone(terrain,"Ground cover | continuous meadow");
                int chunks = 0;
                foreach (var chunk in terrain.Cast<Transform>().Where(t => t.name.StartsWith("Meadow chunk")).ToArray())
                {
                    if (chunk.TryGetComponent<MeshFilter>(out var grass)) RetargetGrass(grass,ground,run+"/Meadow_"+chunks++ +".asset");
                    Reparent(chunk,meadow);
                }
                foreach (var point in new[] {
                    (-19f,-120f,7.4f,"Pine_5"),(-5f,-133f,5.1f,"TwistedTree_2"),(-29f,-141f,10.0f,"Pine_3"),
                    (-13f,-150f,6.0f,"CommonTree_3"),(-29f,-157f,7.5f,"Pine_5"),(-9f,-160f,5.3f,"TwistedTree_2"),
                    (-20f,-168f,8.2f,"Pine_3"),(-17f,-173f,5.0f,"CommonTree_3"),(-31f,-163f,4.8f,"Pine_5"),
                    (-15f,-79f,8.4f,"Pine_5"),(-17f,-66f,7.9f,"CommonTree_3"),(16f,-53f,8.6f,"Pine_3"),
                    (-13f,-44f,6.9f,"TwistedTree_2"),(23f,-33f,7.7f,"Pine_5"),(-20f,-25f,6.8f,"CommonTree_3"),
                    (21f,2f,7.2f,"CommonTree_3") })
                {
                    var (x,z,h,name) = point;
                    var nearby = targets.Where(t => t && t.gameObject.activeInHierarchy && OvernightEnvironmentPass.IsPlantRoot(t.name));
                    if (nearby.Any(t => (new Vector2(t.position.x,t.position.z)-new Vector2(x,z)).sqrMagnitude < 4)) continue;
                    Model(z<-100?headland:forest,ground,models[name],materials,x,z,h);
                }
                BuildEdges(boundaries,ground,stone);

                flow.FindProperty("houseFloorOffset").floatValue = rise;
                flow.FindProperty("chaseExteriorGround").objectReferenceValue = ground;
                flow.ApplyModifiedProperties();
                foreach (var pose in protectedPoses) if (!pose.Unchanged()) throw new InvalidOperationException("Protected scene pose changed: " + pose.target.name);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the terrain upgrade.");
                Undo.CollapseUndoOperations(undo);
                Debug.Log($"[DarkFantasy] Raised farm +{rise} m; headland to {TerrainRemodelPass.HeadlandStartZ} z. {chunks} grass chunks and {offsets.Count} prop candidates; {retire.Distinct().Count()} legacy pieces retired. Native route/capture verification is separate.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        sealed class Pose
        {
            public readonly Transform target;
            readonly Vector3 position, local, scale;
            readonly Quaternion rotation, localRotation;
            readonly Transform parent;
            public Pose(Transform t)
            {
                target=t; position=t.position; rotation=t.rotation; local=t.localPosition;
                localRotation=t.localRotation; scale=t.localScale; parent=t.parent;
            }
            public bool Unchanged()=>target && target.position.Equals(position) && target.rotation.Equals(rotation) &&
                target.localPosition.Equals(local) && target.localRotation.Equals(localRotation) && target.localScale.Equals(scale) && target.parent==parent;
        }

        static bool Hit(MeshCollider ground,float x,float z,out float y)
        {
            bool hit=ground.Raycast(new Ray(new Vector3(x,28,z),Vector3.down),out var contact,42);
            y=contact.point.y;
            return hit && contact.normal.y>.15f;
        }
        static bool NearHeight(MeshCollider ground,float x,float z,float expected)=>Hit(ground,x,z,out var y) && Mathf.Abs(y-expected)<.1f;
        static T Required<T>(string path) where T:Object =>
            AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new InvalidOperationException("Missing required asset: "+path);
        static Transform Zone(Transform parent,string name)
        {
            var go=new GameObject(name);
            go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Create landscape zone");
            return go.transform;
        }
        static void Reparent(Transform child,Transform parent)
        {
            // The Unity Undo helper preserves the same world transform as SetParent(parent, true).
            Undo.SetTransformParent(child,parent,"Group landscape without changing world pose");
        }
        static void Lift(Transform t,float y)
        {
            if (Mathf.Abs(y)<.0001f) return;
            Undo.RecordObject(t,"Move to new ground");
            t.position+=Vector3.up*y;
            PrefabUtility.RecordPrefabInstancePropertyModifications(t);
            if (t.TryGetComponent<VegetationWind>(out var wind))
            {
                var so=new SerializedObject(wind);
                var anchor=so.FindProperty("anchor");
                anchor.vector3Value+=Vector3.up*y;
                so.ApplyModifiedProperties();
            }
        }
        static bool IsRail(Transform t)=>t.name=="Weathered cliff rail" || t.name=="Cliff post" ||
            t.name.Contains("Cliff guard") || t.name=="Visible rail boundary collider" || t.name.StartsWith("Roadside boundary");
        static IEnumerable<Transform> GatherGrounded(IEnumerable<GameObject> roots,Transform yard)
        {
            string[] scopes={"01 | Cliff and forest approach","14 | Worn earth vegetation and wind",ForestApproachPass.RootName,
                ForestCliffReveal.RootName,EnvironmentReferenceOnePass.RootName,OvernightEnvironmentPass.RootName};
            foreach (var root in roots.Where(g => g.activeSelf && scopes.Contains(g.name)))
            {
                var chosen=new HashSet<Transform>();
                foreach (var t in root.GetComponentsInChildren<Transform>())
                {
                    if (t==root.transform || TerrainRemodelPass.IsOldTerrain(t) || chosen.Any(p=>t.IsChildOf(p))) continue;
                    if (OvernightEnvironmentPass.IsPlantRoot(t.name) || IsRail(t) || t.name.Contains("Rock_") ||
                        t.name=="Western rock boundary" || t.name.StartsWith("Bridge parapet masonry") ||
                        t.name=="Weathered stone coping" || t.name=="Stone bridge pier")
                    { chosen.Add(t); yield return t; }
                }
            }
            foreach (Transform t in yard) if (t.name=="Worn yard paving") yield return t;
        }
        static bool TryMeshFoot(Transform t,out Vector3 foot)
        {
            foot=t.position;
            float y=float.PositiveInfinity;
            foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || !mf.sharedMesh.isReadable) continue;
                foreach (var v in mf.sharedMesh.vertices)
                {
                    var world=mf.transform.TransformPoint(v);
                    if (world.y<y) { y=world.y; foot=world; }
                }
            }
            return !float.IsInfinity(y);
        }
        static void RetargetPatch(MeshFilter filter,MeshCollider ground,string path)
        {
            var mesh=Object.Instantiate(filter.sharedMesh);
            var vv=mesh.vertices;
            for (int i=0;i<vv.Length;i++)
            {
                var p=filter.transform.TransformPoint(vv[i]);
                if (Hit(ground,p.x,p.z,out var y)) vv[i]=filter.transform.InverseTransformPoint(new Vector3(p.x,y+.017f,p.z));
            }
            mesh.vertices=vv; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Drape existing damp patch"); filter.sharedMesh=mesh;
        }
        static void RetargetGrass(MeshFilter filter,MeshCollider ground,string path)
        {
            var mesh=Object.Instantiate(filter.sharedMesh);
            var vv=mesh.vertices; var uv=mesh.uv;
            if (vv.Length%5!=0 || uv.Length!=vv.Length) throw new InvalidOperationException("Unexpected meadow blade encoding.");
            var submeshes=Enumerable.Range(0,mesh.subMeshCount).Select(s => mesh.GetTriangles(s)).ToArray();
            var removed=new HashSet<int>();
            for (int i=0;i<vv.Length;i+=5)
            {
                var p=filter.transform.TransformPoint((vv[i]+vv[i+1])*.5f);
                if (!Hit(ground,p.x,p.z,out float y)) { removed.Add(i/5); continue; }
                float root=y+.006f;
                var delta=filter.transform.InverseTransformVector(Vector3.up*(root-uv[i].x));
                for (int j=i;j<i+5;j++) { vv[j]+=delta; uv[j].x=root; }
            }
            mesh.vertices=vv; mesh.uv=uv;
            for (int s=0;s<submeshes.Length;s++)
            {
                var valid=new List<int>();
                var tri=submeshes[s];
                for (int i=0;i<tri.Length;i+=3) if (!removed.Contains(tri[i]/5)) { valid.Add(tri[i]); valid.Add(tri[i+1]); valid.Add(tri[i+2]); }
                mesh.SetTriangles(valid,s);
            }
            mesh.RecalculateBounds();
            var b=mesh.bounds; b.Expand(.6f); mesh.bounds=b;
            AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Reground continuous meadow"); filter.sharedMesh=mesh;
        }
        static void Puddle(Transform parent,MeshCollider ground,string run,Material mat,string name,float x,float z,float rx,float rz)
        {
            const int sides=10;
            var vertices=new Vector3[sides+1];
            Vector3 At(float px,float pz)
            {
                if (!Hit(ground,px,pz,out var y)) throw new InvalidOperationException("Missing ground below rainwater.");
                return parent.InverseTransformPoint(new Vector3(px,y+.019f,pz));
            }
            vertices[0]=At(x,z);
            var triangles=new int[sides*3];
            for (int i=0;i<sides;i++)
            {
                float a=i*Mathf.PI*2/sides, jag=.88f+.12f*Mathf.Sin(i*2.7f+.3f);
                vertices[i+1]=At(x+Mathf.Cos(a)*rx*jag,z+Mathf.Sin(a)*rz*jag);
                triangles[i*3]=0; triangles[i*3+1]=(i+1)%sides+1; triangles[i*3+2]=i+1;
            }
            var mesh=new Mesh { name=name,vertices=vertices,triangles=triangles };
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,run+"/"+name+".asset");
            var t=Zone(parent,name);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
        static void Model(Transform zone,MeshCollider ground,GameObject asset,Dictionary<Material,Material> materials,float x,float z,float height)
        {
            if (!Hit(ground,x,z,out float y)) return;
            var go=(GameObject)PrefabUtility.InstantiatePrefab(asset,zone);
            Undo.RegisterCreatedObjectUndo(go,"Plant coastal tree");
            go.transform.rotation=Quaternion.Euler(0,Mathf.Repeat(x*63+z*21,360),0)*go.transform.rotation;
            var rr=go.GetComponentsInChildren<Renderer>();
            if (rr.Length==0) throw new InvalidOperationException("Nature model has no renderer: "+asset.name);
            Bounds B() { var b=rr[0].bounds; foreach (var r in rr) b.Encapsulate(r.bounds); return b; }
            go.transform.localScale*=height/Mathf.Max(.01f,B().size.y);
            var b=B();
            go.transform.position+=new Vector3(x-b.center.x,y-b.min.y-.1f,z-b.center.z);
            foreach (var r in rr)
                r.sharedMaterials=r.sharedMaterials.Select(m=>m?materials[m]:null).ToArray();
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (go.name.Contains("Pine_")) VegetationWindPass.Apply(go.transform);
        }
        static void BuildEdges(Transform zone,MeshCollider ground,Material stone)
        {
            // Closely fitted low stone barriers follow the exposed part of the new footprint.
            // The old portal rail and north freight boundaries stay in place.
            foreach (bool west in new[] {false,true})
            {
                float Edge(float z)=>west?TerrainRemodelPass.HillWestX(z)+1.4f:TerrainRemodelPass.HillCoastTopX(z)-1.4f;
                for (float z=west?-145:-112;z> -185;z-=2.8f)
                    EdgeBlock(zone,ground,stone,west?"Inland broken stone shoulder":"Weathered headland parapet",
                        new Vector2(Edge(z),z),new Vector2(Edge(z-2.8f),z-2.8f),west?.95f:.82f);
            }
            EdgeBlock(zone,ground,stone,"Headland end outcrop",new Vector2(-19.8f,-186),new Vector2(-16.2f,-186),1.1f);
        }
        static void EdgeBlock(Transform zone,MeshCollider ground,Material stone,string name,Vector2 a,Vector2 b,float height)
        {
            if (!Hit(ground,a.x,a.y,out var ay)||!Hit(ground,b.x,b.y,out var by)) return;
            var start=new Vector3(a.x,ay-.18f,a.y);
            var end=new Vector3(b.x,by-.18f,b.y);
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=name; go.transform.SetParent(zone,false);
            var along=end-start;
            go.transform.SetPositionAndRotation((start+end)/2+Vector3.up*height*.5f,Quaternion.LookRotation(along));
            go.transform.localScale=new Vector3(.85f+.16f*Mathf.Sin(a.y),height,along.magnitude+.16f);
            go.GetComponent<MeshRenderer>().sharedMaterial=stone;
            Undo.RegisterCreatedObjectUndo(go,"Add solid stone boundary");
        }
    }
}
