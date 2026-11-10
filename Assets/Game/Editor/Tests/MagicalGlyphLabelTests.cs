using NUnit.Framework;
using UnityEngine;
namespace DarkFantasy.EditorTests
{
    public sealed class MagicalGlyphLabelTests
    {
        [Test]
        public void ChangingTextReplacesGeometryAndReportsUnsupportedCharacters()
        {
            var root = new GameObject("Glyph label test"); var mesh = new Mesh();
            try
            {
                mesh.vertices = new[] { new Vector3(-.3f, 0, -.05f), new Vector3(.3f, 0, -.05f), new Vector3(0, 1, .05f) };
                mesh.subMeshCount = 2; mesh.SetTriangles(new[] { 0, 1, 2 }, 0); mesh.SetTriangles(new int[0], 1); mesh.RecalculateBounds();
                var library = new[] {
                    new MagicalGlyphLabel.Glyph { character="F", mesh=mesh, advance=.624f, minY=0,maxY=1 },
                    new MagicalGlyphLabel.Glyph { character="?", mesh=mesh, advance=.624f, minY=0,maxY=1 },
                    new MagicalGlyphLabel.Glyph { character="'", mesh=mesh, advance=.2f, minY=.7f,maxY=1 } };
                var label = root.AddComponent<MagicalGlyphLabel>(); label.Configure(library, null, null, 3.25f, "F F");
                Assert.AreEqual(2, root.transform.childCount);
                label.SetText("FЖ");
                Assert.AreEqual(2, root.transform.childCount); Assert.AreEqual("Ж", label.UnsupportedCharacters);
                Assert.AreEqual("Glyph ?", root.transform.GetChild(1).name);
                Assert.AreEqual(1, root.transform.GetChild(0).localScale.z, "Layout must preserve actual extrusion depth.");
                label.SetText("F\u2019"); Assert.AreEqual(string.Empty, label.UnsupportedCharacters);
                Assert.AreEqual("Glyph '", root.transform.GetChild(1).name);
                label.SetText("F"); Assert.LessOrEqual(root.transform.GetChild(0).localScale.y, .82001f);
                Assert.AreEqual(0, root.transform.GetChild(0).localPosition.x, .0001f);
                var same = root.transform.GetChild(0); label.SetText("F"); Assert.AreSame(same, root.transform.GetChild(0));
                label.SetText(string.Empty); Assert.AreEqual(0, root.transform.childCount);
            }
            finally { Object.DestroyImmediate(root); Object.DestroyImmediate(mesh); }
        }
    }
}
