using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class TreeRootGroundFinishPass
    {
        const string RootName="Terrain | Meshy tree root collars";
        const string Art="Assets/Game/Art/TerrainRemodel";
        const string Report="output/farm-corrections/root-collars.txt";
        const int Sectors=24;
        const float CoverDepth=.04f;
        static readonly float[] Rings={.18f,.36f,.57f,.75f,.89f,1f};
        static readonly Vector2 OutsideMainRoute=new Vector2(100,100);
        // TEXCOORD1.y is the main road half-width, not a second distance.
        static readonly Vector2 OutsideFootRoute=new Vector2(100,1.6f);

        private struct RootPoint
        {
            public Vector2 Offset;
            public float Gap;
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Ground Meshy Tree Root Collars")]
        public static void Apply()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||scene.isDirty||
               EditorApplication.isPlaying||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Save FranksConveyor in Edit Mode first.");
            var roots=scene.GetRootGameObjects();
            if(roots.Any(go=>go.name==RootName))throw new InvalidOperationException("Root collars are already installed.");
            var all=roots.SelectMany(go=>go.GetComponentsInChildren<MeshFilter>(false)).ToArray();
            var groundFilter=all.Single(m=>m.name=="Relief | Continuous authoritative terrain");
            var terrain=groundFilter.GetComponent<MeshCollider>();
            var groundMaterial=groundFilter.GetComponent<MeshRenderer>().sharedMaterials[0];
            var trees=all.Where(m=>m.name.StartsWith("Meshy tree ",StringComparison.Ordinal))
                .OrderBy(m=>m.name,StringComparer.Ordinal).ToArray();
            if(!terrain||terrain.sharedMesh!=groundFilter.sharedMesh||!groundMaterial||trees.Length!=8)
                throw new InvalidOperationException("Expected the active terrain and eight placed Meshy trees.");
            Physics.SyncTransforms();

            var vertices=new List<Vector3>(1200);
            var coordinates=new List<Vector2>(1200);
            var faces=new List<int>(6000);
            var report=new List<string>{"Root collars follow the existing terrain collider; no tree or collider edits."};
            foreach(var tree in trees) BuildCollar(tree,terrain,vertices,coordinates,faces,report);
            var mesh=new Mesh{name="Root-support soil skirts"};
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,coordinates);
            mesh.SetUVs(1,Enumerable.Repeat(OutsideFootRoute,mesh.vertexCount).ToArray());
            mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            string folder=Art+"/RootCollars_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();
            if(!EditorSceneManager.SaveScene(scene,folder+"/Before.unity",true))
            {
                UnityEngine.Object.DestroyImmediate(mesh);
                throw new IOException("Could not back up the scene before adding root collars.");
            }

            Undo.IncrementCurrentGroup();
            int undo=Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Add terrain around existing tree roots");
            try
            {
                AssetDatabase.CreateAsset(mesh,folder+"/RootCollars.asset");
                var group=new GameObject(RootName,typeof(MeshFilter),typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(group,"Add Meshy tree root collars");
                group.GetComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=group.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=groundMaterial;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=true;
                EditorSceneManager.MarkSceneDirty(scene);
                Directory.CreateDirectory(Path.GetDirectoryName(Report));
                report.Add($"Mesh: {vertices.Count} vertices, {faces.Count/3} triangles, 1 renderer, 0 added colliders.");
                File.WriteAllLines(Report,report);
                AssetDatabase.SaveAssets();
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] Ground-conforming soil collars built for all 8 Meshy trees; inspect and save.");
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Fix Installed Root Collar Soil Coordinates")]
        public static void FixInstalledSoilCoordinates()
        {
            var scene=SceneManager.GetActiveScene();
            if(scene.path!=FranksConveyorBuilder.ScenePath||EditorApplication.isPlaying||
               EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open FranksConveyor in Edit Mode first.");
            var root=scene.GetRootGameObjects().SingleOrDefault(go=>go.name==RootName);
            if(!root||!root.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)
                throw new InvalidOperationException("Expected the installed root collar mesh.");
            var mesh=filter.sharedMesh;
            string assetPath=AssetDatabase.GetAssetPath(mesh);
            if(!assetPath.StartsWith(Art+"/RootCollars_",StringComparison.Ordinal)||
               Path.GetFileName(assetPath)!="RootCollars.asset")
                throw new InvalidOperationException("Refusing to edit a mesh outside the generated root collar assets.");
            var foot=new List<Vector2>(mesh.vertexCount);
            mesh.GetUVs(1,foot);
            if(foot.Count==mesh.vertexCount&&foot.All(uv=>uv.Equals(OutsideFootRoute)))return;
            Undo.RecordObject(mesh,"Use forest litter under tree roots");
            mesh.SetUVs(1,Enumerable.Repeat(OutsideFootRoute,mesh.vertexCount).ToArray());
            EditorUtility.SetDirty(mesh);
            AssetDatabase.SaveAssetIfDirty(mesh);
            Debug.Log("[DarkFantasy] Root collars now sample forest litter. Geometry and materials are unchanged.");
        }

        static void BuildCollar(MeshFilter tree,Collider ground,List<Vector3> vertices,List<Vector2> uv,
            List<int> faces,List<string> report)
        {
            var mesh=tree.sharedMesh;
            if(!mesh||!mesh.isReadable||mesh.subMeshCount<2)
                throw new InvalidOperationException("Readable bark and crown submeshes required: "+tree.name);
            var trunk=tree.transform;
            var center=new Vector2(trunk.position.x,trunk.position.z);
            var samples=new List<RootPoint>();
            var radii=new float[Sectors];
            var gaps=Enumerable.Repeat(float.PositiveInfinity,Sectors).ToArray();
            var local=mesh.vertices;
            // Use the low band of the bark submesh; crown and wind-expanded bounds are irrelevant.
            foreach(var i in new HashSet<int>(mesh.GetTriangles(0)))
            {
                Vector3 v=local[i];
                if(v.y>mesh.bounds.min.y+mesh.bounds.size.y*.145f || v.x*v.x+v.z*v.z<.055f*.055f)continue;
                Vector3 world=trunk.TransformPoint(v);
                Vector2 xz=new Vector2(world.x,world.z);
                Vector2 offset=xz-center;
                int sector=SectorOf(offset);
                float gap=world.y-GroundY(ground,xz);
                radii[sector]=Mathf.Max(radii[sector],offset.magnitude);
                gaps[sector]=Mathf.Min(gaps[sector],gap);
                samples.Add(new RootPoint{Offset=offset,Gap=gap});
            }
            var observed=gaps.Where(float.IsFinite).OrderBy(g=>g).ToArray();
            if(observed.Length<Sectors/2)throw new InvalidOperationException("Root support is undersampled: "+tree.name);
            float typical=observed[observed.Length/2];
            float peak=Mathf.Clamp(typical+.14f,.26f,.62f);
            float averageRadius=radii.Where(r=>r>0).Average();
            var heights=new float[Sectors];
            var edges=new float[Sectors];
            for(int j=0;j<Sectors;j++)
            {
                int prev=(j+Sectors-1)%Sectors,next=(j+1)%Sectors;
                float r=Mathf.Max(radii[j],Mathf.Max(radii[prev],radii[next])*.80f);
                edges[j]=Mathf.Clamp(r+.31f,averageRadius*.64f,averageRadius*1.48f);
                float gap=float.IsFinite(gaps[j])?gaps[j]:typical;
                heights[j]=Mathf.Clamp(gap+.07f,.14f,.64f);
            }
            int start=vertices.Count;
            AddVertex(center,peak);
            for(int ring=0;ring<Rings.Length;ring++)
            {
                for(int j=0;j<Sectors;j++)
                {
                    // Half a sector aligns each radial vertex with the samples used to size it.
                    float angle=-Mathf.PI+(j+.5f)*(2*Mathf.PI/Sectors);
                    var direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    AddVertex(center+direction*(edges[j]*Rings[ring]),Height(ring,peak,heights[j]));
                }
            }
            for(int j=0;j<Sectors;j++)
            {
                int next=(j+1)%Sectors;
                faces.AddRange(new[]{start,start+1+next,start+1+j});
                for(int r=1;r<Rings.Length;r++)
                {
                    int inner=start+1+(r-1)*Sectors;
                    int outer=inner+Sectors;
                    faces.AddRange(new[]{inner+j,outer+next,outer+j,inner+j,inner+next,outer+next});
                }
            }
            var estimatedGaps=Enumerable.Repeat(float.PositiveInfinity,Sectors).ToArray();
            foreach(var sample in samples)
            {
                int j=SectorOf(sample.Offset);
                float radius=sample.Offset.magnitude/edges[j];
                float support=0,previousRadius=0,previousHeight=peak;
                for(int r=0;r<Rings.Length;r++)
                {
                    float h=Height(r,peak,heights[j]);
                    if(radius<=Rings[r])
                    {
                        support=Mathf.Max(0,Mathf.Lerp(previousHeight,h,
                            Mathf.InverseLerp(previousRadius,Rings[r],radius)));
                        break;
                    }
                    previousRadius=Rings[r];previousHeight=h;
                }
                estimatedGaps[j]=Mathf.Min(estimatedGaps[j],sample.Gap-support);
            }
            report.Add($"{tree.name}: sector contact gaps {observed[0]:F2}/{typical:F2}/{observed[^1]:F2} m (min/median/max); " +
                $"sectors above .15 m {observed.Count(g=>g>.15f)}/{observed.Length} before, " +
                $"{estimatedGaps.Count(g=>float.IsFinite(g)&&g>.15f)}/{observed.Length} by collar profile estimate.");

            void AddVertex(Vector2 xz,float rise)
            {
                vertices.Add(new Vector3(xz.x,GroundY(ground,xz)+rise,xz.y));
                // The existing world-mapped ground shader uses these channels only to find roads.
                uv.Add(OutsideMainRoute);
            }
        }

        static float Height(int ring,float peak,float local)
        {
            switch(ring)
            {
                case 0:return peak*.97f;
                case 1:return Mathf.Lerp(peak,local,.29f);
                case 2:return Mathf.Lerp(peak,local,.72f);
                case 3:return local*.83f;
                case 4:return local*.32f;
                default:return -CoverDepth;
            }
        }

        static int SectorOf(Vector2 offset) => Mathf.Clamp(
            Mathf.FloorToInt((Mathf.Atan2(offset.y,offset.x)+Mathf.PI)*(Sectors/(2*Mathf.PI))),0,Sectors-1);

        static float GroundY(Collider ground,Vector2 xz)
        {
            var ray=new Ray(new Vector3(xz.x,ground.bounds.max.y+2,xz.y),Vector3.down);
            if(!ground.Raycast(ray,out var hit,ground.bounds.size.y+4) || hit.normal.y<.25f)
                throw new InvalidOperationException($"No suitable terrain support at {xz}; no root collars were installed.");
            return hit.point.y;
        }
    }
}
