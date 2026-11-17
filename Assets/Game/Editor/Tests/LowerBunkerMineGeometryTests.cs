using System.Collections.Generic;
using System.Reflection;
using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class LowerBunkerMineGeometryTests
    {
        [TestCase(2.64f)]
        [TestCase(2.76f)]
        public void LowDoorHeaderHasNoInvertedOrDegenerateFaces(float ceiling)
        {
            var builder=typeof(LowerBunkerMineCorridorPass);
            var facesType=builder.GetNestedType("Faces",BindingFlags.NonPublic);
            var faces=System.Activator.CreateInstance(facesType,true);
            builder.GetMethod("RockWall",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,
                new object[]{faces,new Vector3(31.65f,0,32.94f),new Vector3(31.65f,0,30.28f),2.41f,ceiling,.035f,3});
            var vertices=(List<Vector3>)facesType.GetField("P").GetValue(faces);
            var triangles=(List<int>)facesType.GetField("I").GetValue(faces);
            Assert.That(triangles.Count,Is.GreaterThan(0));
            for(int i=0;i<triangles.Count;i+=3)
            {
                var a=vertices[triangles[i]];
                var b=vertices[triangles[i+1]];
                var c=vertices[triangles[i+2]];
                Assert.That(Vector3.Cross(b-a,c-a).x,Is.GreaterThan(.00001f),
                    $"Header triangle {i/3} folds away from the room and exposes the backing wall.");
            }
        }
    }
}
