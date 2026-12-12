using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerMineCorridorPass
    {
        private const string DescentFloorName = "Mine descent continuous fitted shale";
        private const string DescentSleepersName = "Mine descent embedded oak crossbeams";
        private const string DescentSillsName = "Mine descent fitted sills and frame sockets";

        [MenuItem("Dark Fantasy/Franks Conveyor/Fit Timber Along Entire Mine Descent")]
        public static void FitTimberAlongEntireMineDescent()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (Application.isBatchMode)
                scene = EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");

            var bunker = scene.GetRootGameObjects().Single(g => g.name == LowerBunkerPass.RootName).transform;
            var passage = Require(bunker, DescentName + "/" + DescentPassageName);
            var timber = Require(passage, DescentTimberName).GetComponent<MeshFilter>();
            var floor = Require(passage, InstalledFloorName).GetComponent<MeshFilter>();
            if (AssetDatabase.GetAssetPath(timber.sharedMesh) == Art + "/" + DescentSleepersName + ".asset" &&
                AssetDatabase.GetAssetPath(floor.sharedMesh) == Art + "/" + DescentFloorName + ".asset" &&
                passage.Find(DescentSillsName))
                return;

            var sill = Require(passage, TurnSillName);
            var frames = passage.Cast<Transform>().Where(t => t.name == "Hewn mine support").ToArray();
            if (frames.Length < 12 || frames.Any(t => !t.GetComponent<MeshFilter>() ||
                !t.GetComponent<MeshRenderer>() || t.GetComponentsInChildren<Collider>(true).Length != 0) ||
                timber.GetComponent<Collider>() || floor.GetComponent<Collider>() || sill.GetComponent<Collider>())
                throw new InvalidOperationException("Mine support or floor contract changed.");
            if (AssetDatabase.GetAssetPath(timber.sharedMesh) != Art + "/" + PilotRemainderName + ".asset" ||
                AssetDatabase.GetAssetPath(floor.sharedMesh) != Art + "/" + TurnFloorName + ".asset")
                throw new InvalidOperationException("Expected the saved mine turn revision.");

            var rows = DescentStations();
            int faceVertices = (rows.Length - 1) * 24;
            var continuous = ExtractContinuousShale(floor.sharedMesh, faceVertices, out int seatsRemoved);
            var beams = BuildEmbeddedSleepers(rows, continuous.vertices, out int sleeperCount);
            var timberMesh = MakeTurnMesh(DescentSleepersName, beams);
            var sills = RoomSill();
            sills.Box(new Vector3(31.665f,-.028f,31.60f), new Vector3(.19f,.140f,2.40f));
            var assemblies = MakeTurnMesh(DescentSillsName, sills, FrameSockets(frames));
            var frameMesh = Need<Mesh>(Art + "/" + TurnFrameName + ".asset");
            var woodMaterial = Need<Material>(MineBeamsMaterial);
            var rockMaterial = Need<Material>(Art + "/Packed floor shale.mat");
            var before = WholeDescentClearance(scene, passage, rows);

            var output = Path.GetFullPath(Environment.GetEnvironmentVariable("DF_MINE_DESCENT_REVIEW") ?? "output/mine-descent-timber");
            Directory.CreateDirectory(output);
            File.Copy(scene.path, Path.Combine(output, "before-" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity"));
            var written = new List<string>();
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fit timber for the full mine descent");
            try
            {
                foreach(var mesh in new[]{continuous,timberMesh,assemblies})
                {
                    string path = Art + "/" + mesh.name + ".asset";
                    if (AssetDatabase.LoadMainAssetAtPath(path))
                        throw new InvalidOperationException("Expected an unused output path: " + path);
                    AssetDatabase.CreateAsset(mesh,path);
                    written.Add(path);
                }
                Undo.RecordObject(floor, "Keep the shaft bed clear of old sleeper seats");
                floor.sharedMesh = continuous;
                AssignDescentTimber(timber, timberMesh, woodMaterial);
                Undo.RecordObject(sill.gameObject, "Name the fitted sills and sockets");
                sill.name = DescentSillsName;
                AssignDescentTimber(sill.GetComponent<MeshFilter>(), assemblies, woodMaterial, rockMaterial);
                foreach (var frame in frames)
                    AssignDescentTimber(frame.GetComponent<MeshFilter>(), frameMesh, woodMaterial);

                var after = WholeDescentClearance(scene, passage, rows);
                if (before.Length != after.Length ||
                    !before.Zip(after, (a,b)=>a.Issues==b.Issues && a.Position.Equals(b.Position)).All(x=>x))
                    throw new InvalidOperationException("The mine clearance changed after updating visual geometry.");
                var warningGroups = after.Where(s => s.Issues != RouteClearanceIssue.None)
                    .GroupBy(s => s.Issues).Select(g => g.Key + ": " + g.Count());
                string summary = $"[DarkFantasy] Fitted the full mine descent. {sleeperCount} embedded oak beams, " +
                    $"{frames.Length} support frames, {seatsRemoved} obsolete stone seats removed from the prior shaft mesh.";
                File.WriteAllLines(Path.Combine(output,"verification.txt"),new[]{
                    summary,
                    $"Route Clearance: {after.Length} samples, {after.Count(s => s.Issues != RouteClearanceIssue.None)} unchanged baseline warnings.",
                    string.Join(", ", warningGroups),
                    "Standing body and 1.00 × 0.65 × 0.85 m cargo. Full tunnel and both room thresholds.",
                    "Existing collision, doors, lights and full continuous shale face data preserved."
                });
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("Could not save the complete mine descent.");
                Undo.CollapseUndoOperations(undo);
                Debug.Log(summary);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                foreach(var path in written)AssetDatabase.DeleteAsset(path);
                throw;
            }
        }

        private static void AssignDescentTimber(MeshFilter filter, Mesh mesh, params Material[] materials)
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            Undo.RecordObjects(new Object[]{filter,renderer},"Fit mine timber and materials");
            filter.sharedMesh = mesh;
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }

        private static Mesh ExtractContinuousShale(Mesh source, int faceVertices, out int removed)
        {
            const int verticesPerSeat = 36;
            var vp=source.vertices;
            var normal=source.normals;
            var uv=source.uv;
            int remainder=vp.Length-faceVertices;
            if (faceVertices <= 0 || remainder <= 0 || remainder % (2*verticesPerSeat)!=0 ||
                source.subMeshCount!=1 || normal.Length!=vp.Length || uv.Length!=vp.Length ||
                !source.triangles.SequenceEqual(Enumerable.Range(0,vp.Length)))
                throw new InvalidOperationException("Unexpected mesh packing in the shaft floor.");
            removed=remainder/verticesPerSeat;
            var mesh=new Mesh{name=DescentFloorName};
            mesh.SetVertices(vp.Take(faceVertices).ToList());
            mesh.SetNormals(normal.Take(faceVertices).ToList());
            mesh.SetUVs(0,uv.Take(faceVertices).ToList());
            mesh.SetTriangles(Enumerable.Range(0,faceVertices).ToArray(),0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Faces BuildEmbeddedSleepers(Station[] rows, Vector3[] surface, out int count)
        {
            var beams=new Faces();
            float walked=0f;
            float next=2.4f;
            count=0;
            for(int i=1;i<rows.Length-3;i++)
            {
                var station=rows[i];
                walked+=Vector3.Distance(rows[i-1].Floor,station.Floor);
                if(walked<next)continue;
                if(station.Floor.x>29f && (Door(station.Floor.z-.52f)||Door(station.Floor.z+.52f)))
                    continue;
                next=walked+1.52f+.20f*Mathf.Abs(Mathf.Sin(i*1.66f));
                AddEmbeddedSleeper(beams,station,surface,i);
                count++;
            }
            if(count<20)throw new InvalidOperationException("The entire shaft did not receive floor timbers.");
            return beams;
        }

        private static void AddEmbeddedSleeper(Faces faces,Station s,Vector3[] surface,int seed)
        {
            const int slices=8;
            const float embeddedDepth=.19f;
            float halfWidth=.185f+.025f*Mathf.Abs(Mathf.Sin(seed*2.17f));
            var near=new Vector3[slices+1];
            var far=new Vector3[slices+1];
            var origin=s.Floor;
            for(int i=0;i<=slices;i++)
            {
                float fraction=i/(float)slices;
                float x=Mathf.Lerp(-s.Width+.105f,s.Width-.105f,fraction);
                float skew=.026f*(fraction-.5f)*Mathf.Sin(seed*1.43f);
                float shoulder=i==0||i==slices?.018f:0f;
                near[i]=s.P(x,0)+s.Forward*(-halfWidth+skew+shoulder);
                far[i]=s.P(x,0)+s.Forward*(halfWidth+skew-shoulder);
                near[i].y=BedHeight(surface,near[i],origin.y)+.024f-shoulder*.26f;
                far[i].y=BedHeight(surface,far[i],origin.y)+.024f-shoulder*.26f;
            }
            var bottom=Vector3.down*embeddedDepth;
            Vector2 TopUv(Vector3 p)=>new Vector2(Vector3.Dot(p-origin,s.Right)*.64f,Vector3.Dot(p-origin,s.Forward)*.76f);
            Vector2 SideUv(Vector3 p)=>new Vector2(Vector3.Dot(p-origin,s.Right)*.64f,(p.y-origin.y)*.82f);
            for(int i=0;i<slices;i++)
            {
                faces.MappedQuad(near[i],far[i],far[i+1],near[i+1],TopUv);
                faces.MappedQuad(near[i],near[i+1],near[i+1]+bottom,near[i]+bottom,SideUv);
                faces.MappedQuad(far[i],far[i]+bottom,far[i+1]+bottom,far[i+1],SideUv);
            }
            faces.Quad(near[0],near[0]+bottom,far[0]+bottom,far[0]);
            faces.Quad(near[slices],far[slices],far[slices]+bottom,near[slices]+bottom);
        }

        private static float BedHeight(Vector3[] surface, Vector3 point, float stationY)
        {
            float nearest=float.NegativeInfinity;
            for(int i=0;i<surface.Length;i+=3)
            {
                var a=surface[i]; var b=surface[i+1]; var c=surface[i+2];
                if(Mathf.Abs(a.y-stationY)>.30f)continue;
                float denom=(b.z-c.z)*(a.x-c.x)+(c.x-b.x)*(a.z-c.z);
                if(Mathf.Abs(denom)<.00001f)continue;
                float u=((b.z-c.z)*(point.x-c.x)+(c.x-b.x)*(point.z-c.z))/denom;
                float v=((c.z-a.z)*(point.x-c.x)+(a.x-c.x)*(point.z-c.z))/denom;
                float w=1f-u-v;
                if(u>=-.0001f && v>=-.0001f && w>=-.0001f)
                    nearest=Mathf.Max(nearest,a.y*u+b.y*v+c.y*w);
            }
            if(!float.IsFinite(nearest))
                throw new InvalidOperationException("A sleeper extends beyond the visible shale near "+point.ToString("F2"));
            return nearest;
        }

        private static RouteClearanceSample[] WholeDescentClearance(Scene scene,Transform passage,Station[] rows)
        {
            Physics.SyncTransforms();
            var centre=rows.Select(s=>passage.TransformPoint(s.Floor)).ToArray();
            var rest=DoorRoute(passage,18.85f);
            var store=DoorRoute(passage,31.60f);
            var probe=new RouteClearanceProbe(scene,new RouteClearanceSettings(.36f,1.7f,new Vector3(1f,.65f,.85f)));
            IEnumerable<IReadOnlyList<Vector3>> routes=new[]{centre,rest,store};
            if(!probe.TryCheck(routes,out var results,out var error))
                throw new InvalidOperationException("Whole-descent clearance check could not run: "+error);
            return results.SelectMany(r=>r).ToArray();
        }

        private static Vector3[] DoorRoute(Transform passage,float z) =>
            new[]{new Vector3(30f,0,z),new Vector3(31.25f,0,z),new Vector3(32.1f,0,z)}
                .Select(passage.TransformPoint).ToArray();
    }
}
