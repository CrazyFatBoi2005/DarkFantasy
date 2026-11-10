using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class EnvironmentRouteFinishPass
    {
        public const string RootName="Environment corrections | portal transitions and closed wall ends";
        const string Report="output/house-night/route-finish.txt";

        [MenuItem("Dark Fantasy/Franks Conveyor/Finish Portal Stone Transitions and Wall Ends")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Save FranksConveyor in idle Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            var all=roots.SelectMany(g=>g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Named(string name)=>all.Single(t=>t.name==name);
            var first=Named(EnvironmentRouteCorrectionPass.RootName);
            var terrain=Named(TerrainRemodelPass.RootName);
            var surface=terrain.Find("Relief | Continuous authoritative terrain");
            if(!surface || !surface.TryGetComponent<MeshCollider>(out var ground) || !ground.enabled ||
                ground.sharedMesh!=surface.GetComponent<MeshFilter>().sharedMesh)
                throw new InvalidOperationException("Expected authoritative terrain and matching collider.");
            if(roots.Any(g=>g.name==RootName))throw new InvalidOperationException("Portal route finish is already installed.");
            var oldPaving=first.GetComponentsInChildren<MeshRenderer>().Single(r=>r.name=="Portal | worn limestone setts");
            if(!oldPaving.enabled || !oldPaving.sharedMaterial)throw new InvalidOperationException("Expected active original portal paving.");
            var west=first.GetComponentsInChildren<Transform>().Single(t=>t.name=="Wooded berm | west flank");
            var east=first.GetComponentsInChildren<Transform>().Single(t=>t.name=="Cliff wall | behind woodshed");
            var portal=Named("Portal arrival | art pass");
            var poses=new[]{"Wayfinding destination | first forest bend","Distant castle and long bridge | 2D backdrop"}
                .Select(name=>new Pose(Named(name))).ToArray();
            string run="Assets/Game/Art/TerrainRemodel/RouteFinish_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(run);AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,run+"/Before.unity",true))throw new IOException("Backup failed.");
            Physics.SyncTransforms();
            var tiles=BuildTiles();
            Undo.IncrementCurrentGroup();int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Natural portal stone transitions and closed wall ends");
            try
            {
                var root=NewGroup(null,RootName);
                var apron=NewGroup(root,"Portal | irregular limestone into dirt");
                var wall=NewGroup(root,"Backyard | stone caps at both bluff edges");
                var material=oldPaving.sharedMaterial;
                AddPaving(apron,ground,tiles,material,run+"/IrregularSetts.asset");
                Hide(oldPaving);
                int retired=0;
                var legacy=portal.GetComponentsInChildren<MeshRenderer>()
                    .Where(r=>r.enabled && r.name.StartsWith("Worn landing fragment ",StringComparison.Ordinal) &&
                        HasNamedAncestor(r.transform,portal,"Portal ground | approved r1")).ToArray();
                foreach(var r in legacy)
                {
                    var b=r.bounds;
                    var center=new Vector2(b.center.x,b.center.z);
                    if(b.size.x>1.35f || b.size.z>1.35f || !Contains(tiles,center) ||
                        !TryGround(ground,center,out var y) || b.max.y<y-.045f || b.min.y>y+.28f)continue;
                    Hide(r);retired++;
                }
                int changed=0,removed=0;
                var meadow=terrain.Find("Ground cover | continuous meadow");
                if(!meadow)throw new InvalidOperationException("Expected active continuous meadow chunks.");
                foreach(var mf in meadow.GetComponentsInChildren<MeshFilter>())
                {
                    if(!mf.name.StartsWith("Meadow chunk ",StringComparison.Ordinal))continue;
                    int n=ClearIntersectingBlades(mf,tiles,run+"/Meadow_"+changed+".asset");
                    if(n>0){changed++;removed+=n;}
                }
                var westEnd=CloseEnd(wall,ground,west,false,material);
                var eastEnd=CloseEnd(wall,ground,east,true,material);
                foreach(var pose in poses)if(!pose.Matches())throw new InvalidOperationException("Protected transform changed: "+pose.t.name);
                Physics.SyncTransforms();
                AssetDatabase.SaveAssets();EditorSceneManager.MarkSceneDirty(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                File.WriteAllLines(Report,new[]{
                    $"Installed {tiles.Count} irregular setts with recessed sparse transitions at north/south ends.",
                    $"Removed {removed} meadow blades whose root edge intersects actual stone polygons, across {changed} chunks. Retired {retired} matched legacy stone visuals; no legacy collider touched.",
                    $"Closed west/east flank ends through the terrain rim: collider x ranges {westEnd.min.x:F3}..{westEnd.max.x:F3} and {eastEnd.min.x:F3}..{eastEnd.max.x:F3}.",
                    "Castle and waypoint transforms matched exactly. Terrain and water meshes unchanged. Play screenshots and traversal still required."
                });
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Portal transition and edge caps installed; review and save in Unity.");
            }
            catch { Undo.RevertAllDownToGroup(undo);throw; }
        }

        sealed class Tile
        {
            public Vector2[] points;
            public float rise;
            public Vector2 center;
            public Vector2 min,max;
        }

        static List<Tile> BuildTiles()
        {
            var result=new List<Tile>();
            float[] left={.2f,.02f,.17f,-.25f,-.16f,-.06f,.22f,.15f};
            float[] right={6.13f,6.66f,6.82f,6.9f,6.62f,6.36f,5.78f,4.93f};
            float[] widths={.62f,.75f,.82f,.64f,.9f,.73f,.77f};
            // Dense around the landing, with an irregular shoulder instead of aligned edge rows.
            for(int row=0;row<8;row++)
            {
                float z=-103.05f+row*.67f;
                float x=left[row]-(row%2)*.27f;
                for(int col=0;x<right[row] && col<14;col++)
                {
                    float wide=widths[(col+2*row)%widths.Length];
                    float a=Mathf.Max(x,left[row]),b=Mathf.Min(x+wide,right[row]);
                    if(b-a>.27f)
                        TileAt(result,(a+b)*.5f,z+.22f,.5f*(b-a)-.038f,.285f,.023f+(col%3)*.003f,row*17+col);
                    x+=wide;
                }
            }
            // Leave dirt between the last worn stones on both branches.
            foreach(var p in new[]{
                (x:.37f,z:-97.31f,w:.41f,d:.30f),(x:1.25f,z:-97.27f,w:.37f,d:.25f),
                (x:2.17f,z:-97.17f,w:.29f,d:.26f),(x:3.01f,z:-97.32f,w:.28f,d:.19f),
                (x:.1f,z:-96.58f,w:.31f,d:.22f),(x:1.21f,z:-96.61f,w:.28f,d:.24f),
                (x:.64f,z:-95.89f,w:.24f,d:.17f),(x:-.08f,z:-95.26f,w:.21f,d:.14f),
                (x:.72f,z:-103.61f,w:.36f,d:.24f),(x:1.59f,z:-103.56f,w:.43f,d:.23f),
                (x:2.61f,z:-103.46f,w:.28f,d:.19f),(x:1.35f,z:-104.24f,w:.31f,d:.20f),
                (x:2.26f,z:-104.31f,w:.25f,d:.16f),(x:1.97f,z:-104.91f,w:.22f,d:.15f)
            }) TileAt(result,p.x,p.z,p.w,p.d,.0105f,result.Count*9);
            return result;
        }
        static void TileAt(List<Tile> result,float x,float z,float w,float d,float rise,int seed)
        {
            var c=new Vector2(x,z);
            // Ordered convex clipped corners, slight variations independent of the stone material.
            float bevel=.17f+.045f*Mathf.Sin(seed*3.1f);
            float angle=Mathf.Sin(seed*1.9f)*.10f;
            var vertices=new[]{new Vector2(-w*(1-bevel),-d),new Vector2(w*(1-bevel),-d),
                new Vector2(w,-d*(1-bevel)),new Vector2(w,d*(1-bevel)),new Vector2(w*(1-bevel),d),
                new Vector2(-w*(1-bevel),d),new Vector2(-w,d*(1-bevel)),new Vector2(-w,-d*(1-bevel))};
            float sin=Mathf.Sin(angle),cos=Mathf.Cos(angle);
            for(int i=0;i<vertices.Length;i++)
            {
                var v=vertices[i];
                vertices[i]=c+new Vector2(cos*v.x-sin*v.y,sin*v.x+cos*v.y);
            }
            result.Add(new Tile{points=vertices,center=c,rise=rise,
                min=new Vector2(vertices.Min(p=>p.x),vertices.Min(p=>p.y)),max=new Vector2(vertices.Max(p=>p.x),vertices.Max(p=>p.y))});
        }
        static void AddPaving(Transform group,MeshCollider ground,List<Tile> tiles,Material material,string path)
        {
            var points=new List<Vector3>();var tris=new List<int>();var uv=new List<Vector2>();
            int V(Vector2 p,float offset)
            {
                int index=points.Count;
                if(!TryGround(ground,p,out float y))throw new InvalidOperationException("Paver does not meet ground: "+p);
                points.Add(new Vector3(p.x,y+offset,p.y));uv.Add(p*.63f);return index;
            }
            foreach(var tile in tiles)
            {
                int center=V(tile.center,tile.rise+.006f);
                var top=tile.points.Select(p=>V(p,tile.rise)).ToArray();
                var lip=tile.points.Select(p=>V(p,-.014f)).ToArray();
                for(int i=0;i<top.Length;i++)
                {
                    int j=(i+1)%top.Length;
                    tris.AddRange(new[]{center,top[j],top[i],top[i],top[j],lip[i],top[j],lip[j],lip[i]});
                }
            }
            var mesh=new Mesh{name="Worn irregular stone landing and transitions"};
            mesh.SetVertices(points);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh,path);
            var go=NewGroup(group,mesh.name).gameObject;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
        }
        static int ClearIntersectingBlades(MeshFilter filter,List<Tile> tiles,string path)
        {
            var source=filter.sharedMesh;
            if(!source || !source.isReadable)return 0;
            var b=filter.GetComponent<MeshRenderer>().bounds;
            if(b.max.x<-.6f || b.min.x>7.2f || b.max.z<-105.4f || b.min.z>-94.8f)return 0;
            var vertices=source.vertices;
            if(vertices.Length%5!=0)throw new InvalidOperationException("Unexpected meadow blade layout: "+filter.name);
            var remove=new HashSet<int>();
            for(int first=0;first<vertices.Length;first+=5)
            {
                var a=filter.transform.TransformPoint(vertices[first]);var c=filter.transform.TransformPoint(vertices[first+1]);
                var u=new Vector2(a.x,a.z);var v=new Vector2(c.x,c.z);
                // Drop all three faces of a blade rooted through stone; leaves overhanging from the joints stay.
                if(tiles.Any(t=>Intersects(t,u,v)))remove.Add(first/5);
            }
            if(remove.Count==0)return 0;
            var mesh=Object.Instantiate(source);mesh.name=source.name+" | paving contact cleared";
            for(int sub=0;sub<mesh.subMeshCount;sub++)
            {
                var src=source.GetTriangles(sub);
                var dst=new List<int>(src.Length);
                for(int i=0;i<src.Length;i+=3)
                    if(!remove.Contains(src[i]/5)){dst.Add(src[i]);dst.Add(src[i+1]);dst.Add(src[i+2]);}
                mesh.SetTriangles(dst,sub,false);
            }
            AssetDatabase.CreateAsset(mesh,path);
            Undo.RecordObject(filter,"Clear grass rooted through portal setts");
            filter.sharedMesh=mesh;
            return remove.Count;
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        static bool Contains(List<Tile> tiles,Vector2 point)=>tiles.Any(t=>Contains(t,point));
        static bool Contains(Tile tile,Vector2 point)
        {
            if(point.x<tile.min.x || point.x>tile.max.x || point.y<tile.min.y || point.y>tile.max.y)return false;
            for(int i=0;i<tile.points.Length;i++)
            {
                var a=tile.points[i];var b=tile.points[(i+1)%tile.points.Length];
                if(Cross(b-a,point-a)<0)return false;
            }
            return true;
        }
        static bool Intersects(Tile tile,Vector2 a,Vector2 b)
        {
            if(Mathf.Max(a.x,b.x)<tile.min.x || Mathf.Min(a.x,b.x)>tile.max.x ||
                Mathf.Max(a.y,b.y)<tile.min.y || Mathf.Min(a.y,b.y)>tile.max.y)return false;
            if(Contains(tile,a) || Contains(tile,b))return true;
            for(int i=0;i<tile.points.Length;i++)
            {
                var c=tile.points[i];var d=tile.points[(i+1)%tile.points.Length];
                var ab=b-a;var cd=d-c;float div=Cross(ab,cd);
                if(Mathf.Abs(div)<.000001f)continue;
                float u=Cross(c-a,cd)/div,v=Cross(c-a,ab)/div;
                if(u>=0 && u<=1 && v>=0 && v<=1)return true;
            }
            return false;
        }
        static Bounds CloseEnd(Transform group,MeshCollider ground,Transform flank,bool east,Material material)
        {
            string segment=east?"High cliff masonry":"High forest stone berm";
            var end=flank.GetComponentsInChildren<BoxCollider>().Where(c=>c.enabled && c.name==segment)
                .OrderByDescending(c=>c.transform.position.x*(east?1:-1)).First();
            float z=end.transform.position.z;
            float sign=east?1:-1;
            float rim=east?TerrainRemodelPass.HillCoastTopX(z):TerrainRemodelPass.HillWestX(z);
            float x=rim-sign*.17f;
            if(!TryGround(ground,new Vector2(x,z),out var y) ||
                !TryGround(ground,new Vector2(rim-sign*.70f,z),out var inside))
                throw new InvalidOperationException("No support at flank's cliff endpoint.");
            float bottom=Mathf.Min(y,inside)-.35f;
            float top=Mathf.Max(y+2.25f,end.bounds.max.y);
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name=east?"East wall | keyed cliff cap":"West wall | keyed cliff cap";
            go.transform.SetParent(group,false);
            go.transform.position=new Vector3(x,(bottom+top)*.5f,z);
            go.transform.localScale=new Vector3(1.31f,top-bottom,east?1.02f:1.83f);
            go.GetComponent<MeshRenderer>().sharedMaterial=material;
            Undo.RegisterCreatedObjectUndo(go,"Close wall at terrain edge");
            Physics.SyncTransforms();
            var bounds=go.GetComponent<BoxCollider>().bounds;
            if(!bounds.Intersects(end.bounds) || (east?bounds.max.x<rim:bounds.min.x>rim))
                throw new InvalidOperationException("Terminal wall does not overlap both existing end and rim.");
            return bounds;
        }
        static bool HasNamedAncestor(Transform t,Transform stop,string name)
        { for(var p=t.parent;p&&p!=stop;p=p.parent)if(p.name==name)return true; return false; }
        static bool TryGround(MeshCollider ground,Vector2 p,out float y)
        {
            bool ok=ground.Raycast(new Ray(new Vector3(p.x,22,p.y),Vector3.down),out var hit,48);
            y=hit.point.y;return ok && hit.normal.y>.45f;
        }
        static Transform NewGroup(Transform parent,string name)
        {
            var go=new GameObject(name);go.transform.SetParent(parent,false);
            Undo.RegisterCreatedObjectUndo(go,"Build scoped route finish");return go.transform;
        }
        static void Hide(Renderer r)
        { Undo.RecordObject(r,"Retire superseded portal stone visual");r.enabled=false;PrefabUtility.RecordPrefabInstancePropertyModifications(r); }
        readonly struct Pose
        {
            public readonly Transform t;
            readonly Transform parent;
            readonly Vector3 p,local,scale;
            readonly Quaternion q,localQ;
            public Pose(Transform t)
            {this.t=t;parent=t.parent;p=t.position;local=t.localPosition;scale=t.localScale;q=t.rotation;localQ=t.localRotation;}
            public bool Matches()=>t && t.parent==parent && t.position.Equals(p) && t.localPosition.Equals(local) &&
                t.localScale.Equals(scale) && t.rotation.Equals(q) && t.localRotation.Equals(localQ);
        }
    }
}
