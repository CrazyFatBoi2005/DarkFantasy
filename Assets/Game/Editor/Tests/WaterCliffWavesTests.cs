using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class WaterCliffWavesTests
    {
        [Test] public void ShoreAnchorsMatchRockToeAndOnlyExtendSeaward()
        {
            var mesh=WaterCliffWavesPass.BuildShoreMesh();try{var v=mesh.vertices;var uv=mesh.uv;for(int i=0;i<v.Length;i++){Assert.That(v[i].x-WaterCliffWavesPass.CoastFootX(v[i].z),Is.EqualTo(uv[i].x).Within(.0001));Assert.That(uv[i].x,Is.InRange(0,14));Assert.That(v[i].y,Is.EqualTo(-29.68f));}Assert.That(mesh.bounds.max.y,Is.GreaterThan(-28));}finally{Object.DestroyImmediate(mesh);}
        }
        [Test] public void SprayIsOneSmallBoundedMesh()
        {var mesh=WaterCliffWavesPass.BuildSprayMesh();try{Assert.That(mesh.vertexCount,Is.EqualTo(240));Assert.That(mesh.triangles.Length/3,Is.EqualTo(120));Assert.That(mesh.bounds.max.y,Is.EqualTo(-26.6f).Within(.001));}finally{Object.DestroyImmediate(mesh);}}
    }
}
