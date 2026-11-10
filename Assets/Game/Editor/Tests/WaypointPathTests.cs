using DarkFantasy.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace DarkFantasy.EditorTests
{
    public class WaypointPathTests
    {
        [Test]
        public void SmoothnessRoundsCornerAndKeepsEndpoints()
        {
            var points=new[]{Vector3.zero,new Vector3(8,0,0),new Vector3(8,0,8)};
            Assert.IsTrue(WaypointPathEditor.TrySampleCenterline(points,float.MaxValue,.25f,out var sharp,out var error,0),error);
            Assert.IsTrue(WaypointPathEditor.TrySampleCenterline(points,float.MaxValue,.25f,out var rounded,out error,1),error);
            Assert.Contains(points[1],sharp);
            Assert.IsFalse(rounded.Contains(points[1]));
            Assert.IsTrue(rounded.Exists(p=>p.x<7.95f && p.z>.05f));
            Assert.AreEqual(points[0],rounded[0]);
            Assert.AreEqual(points[2],rounded[rounded.Count-1]);
        }

        [Test]
        public void RebakeMovesCoverageAndRetainsSoftEdge()
        {
            var data=new Color[400];
            var bounds=new Vector4(0,0,20,20);
            WaypointPathMaskBaker.Rasterize(data,20,20,bounds,new[]{new Vector3(2,0,4.5f),new Vector3(16,0,4.5f)},1,2);
            Assert.AreEqual(1,data[4*20+8].a);
            Assert.That(data[6*20+8].a,Is.InRange(.1f,.9f));
            System.Array.Clear(data,0,data.Length);
            WaypointPathMaskBaker.Rasterize(data,20,20,bounds,new[]{new Vector3(2,0,12.5f),new Vector3(16,0,12.5f)},1,2);
            Assert.AreEqual(0,data[4*20+8].a);
            Assert.AreEqual(1,data[12*20+8].a);
        }
    }
}
