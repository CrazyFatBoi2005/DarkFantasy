using System.IO;
using System.Linq;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class FrankStaticModelTests
    {
        [Test]
        public void ImportedMeshHasFiniteCompleteGeometryStreams()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FrankStaticModelReview.AssetRoot + "/Frank.glb");
            Assert.That(model, Is.Not.Null, "glTFast model missing");
            var filters = model.GetComponentsInChildren<MeshFilter>(true);
            Assert.That(filters.Length, Is.GreaterThan(0));
            int count = 0;
            foreach (var filter in filters)
            {
                var mesh = filter.sharedMesh;
                Assert.That(mesh, Is.Not.Null);
                var vertices = mesh.vertices; var uv = mesh.uv; var normals = mesh.normals; var triangles = mesh.triangles;
                Assert.That(uv.Length, Is.EqualTo(vertices.Length)); Assert.That(normals.Length, Is.EqualTo(vertices.Length));
                Assert.That(triangles.Length % 3, Is.Zero);
                for (int i=0;i<vertices.Length;i++)
                {
                    Assert.That(float.IsNaN(vertices[i].sqrMagnitude) || float.IsInfinity(vertices[i].sqrMagnitude), Is.False);
                    Assert.That(normals[i].sqrMagnitude, Is.InRange(.95f,1.05f));
                }
                for (int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    Assert.That(a,Is.InRange(0,vertices.Length-1)); Assert.That(b,Is.InRange(0,vertices.Length-1)); Assert.That(c,Is.InRange(0,vertices.Length-1));
                    Assert.That(Vector3.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]).sqrMagnitude,Is.GreaterThan(1e-18f));
                }
                count += triangles.Length/3;
            }
            Assert.That(count,Is.InRange(1000,10000));
        }
        [Test]
        public void EverySubmeshHasProjectMatteMaterialAndPointTexture()
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(FrankStaticModelReview.PrefabPath);
            Assert.That(prefab,Is.Not.Null);
            foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                Assert.That(renderer.sharedMaterials.Length,Is.EqualTo(renderer.GetComponent<MeshFilter>().sharedMesh.subMeshCount));
                foreach (var mat in renderer.sharedMaterials)
                {
                    Assert.That(mat,Is.Not.Null); Assert.That(mat.shader.name,Is.EqualTo("DarkFantasy/Readable/Matte Study"));
                    Assert.That(ShaderUtil.ShaderHasError(mat.shader),Is.False);
                    var texture=mat.GetTexture("_BaseMap"); Assert.That(texture,Is.Not.Null); Assert.That(texture.filterMode,Is.EqualTo(FilterMode.Point));
                    Assert.That(mat.GetFloat("_Surface"),Is.Zero); Assert.That(mat.GetFloat("_MetalResponse"),Is.Zero);
                    Assert.That(mat.HasProperty("_Cull"),Is.True,"Meshy double-sided import contract needs a per-material cull mode");
                    Assert.That(mat.GetFloat("_Cull"),Is.Zero,"Do not discard the reverse-wound Meshy face surfaces");
                }
            }
        }
        [Test]
        public void PrefabPivotGroundsSolesAndUsesUniformPreviewScale()
        {
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(FrankStaticModelReview.PrefabPath);
            Assert.That(source,Is.Not.Null);
            var clone=Object.Instantiate(source);
            try
            {
                clone.transform.position=Vector3.zero;
                var bounds=FrankStaticModelReview.VisualBounds(clone);
                Assert.That(bounds.min.y,Is.EqualTo(0).Within(.003f)); Assert.That(bounds.size.y,Is.EqualTo(2.2f).Within(.003f));
                Assert.That(bounds.center.x,Is.EqualTo(0).Within(.003f)); Assert.That(bounds.center.z,Is.EqualTo(0).Within(.003f));
                Assert.That(clone.GetComponentsInChildren<Animator>(true),Is.Empty,"Static review should not invent a rig/controller");
                var scale=clone.transform.GetChild(0).localScale;
                Assert.That(scale.x,Is.EqualTo(scale.y).Within(1e-5f));Assert.That(scale.y,Is.EqualTo(scale.z).Within(1e-5f));
            }
            finally { Object.DestroyImmediate(clone); }
        }
        [Test]
        public void NativeReferenceSplitsHaveSameScaleFrameAndDistinctViews()
        {
            string folder=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"output/frank-concepts/2026-11-11/full-pipeline-static-v01");
            var views = new[]{"front","left","back"};
            if (!views.Any(view => File.Exists(Path.Combine(folder, "reference-" + view + ".png"))))
                Assert.Ignore("Optional source concept exports are not distributed with the Unity project.");
            int size=0;
            foreach (string view in views)
            {
                var image=new Texture2D(2,2);
                try
                {
                    Assert.That(image.LoadImage(File.ReadAllBytes(Path.Combine(folder,"reference-"+view+".png"))),Is.True);
                    Assert.That(image.width,Is.EqualTo(image.height)); if(size==0)size=image.width;Assert.That(image.width,Is.EqualTo(size));
                }
                finally { Object.DestroyImmediate(image); }
            }
            Assert.That(File.ReadAllBytes(Path.Combine(folder,"reference-front.png")).SequenceEqual(File.ReadAllBytes(Path.Combine(folder,"reference-left.png"))),Is.False);
        }
    }
}
