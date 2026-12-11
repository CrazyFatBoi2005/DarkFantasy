using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Faces = DarkFantasy.EditorTools.LowerBunkerMineCorridorPass.Faces;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        private static void FitDispatchStationSign(Transform dispatch, Transform lantern, Transform pole, bool refresh = false)
        {
            const string name = "Dispatch station sign and lantern mount";
            if (!refresh && dispatch.Find(name)) return;

            var text = Require(dispatch, "Dispatcher sign").localPosition;
            var post = pole.localPosition;
            var light = lantern.localPosition;
            var wood = new Faces();
            var iron = new Faces();
            var brass = new Faces();

            wood.Beam(new Vector3(post.x, .04f, post.z), new Vector3(post.x, 2.91f, post.z), .158f, .157f, 8);
            iron.Box(new Vector3(post.x, .029f, post.z), new Vector3(.218f, .054f, .214f));
            iron.Box(new Vector3(post.x, .108f, post.z), new Vector3(.172f, .129f, .170f));
            iron.Box(new Vector3(post.x, 2.892f, post.z), new Vector3(.172f, .063f, .173f));
            brass.Box(new Vector3(post.x, .121f, post.z + .088f), new Vector3(.034f, .032f, .012f));

            // Seat the sign between iron end caps with a dark face behind the existing lettering.
            wood.Box(text + new Vector3(0, -.008f, -.064f), new Vector3(1.77f, .321f, .101f));
            iron.Box(text + new Vector3(0, -.008f, -.015f), new Vector3(1.652f, .235f, .020f));
            foreach (float x in new[] { -.851f, .851f })
            {
                iron.Box(text + new Vector3(x, -.008f, -.061f), new Vector3(.072f, .334f, .110f));
                foreach (float y in new[] { -.112f, .097f })
                    brass.Box(text + new Vector3(x, y, -.001f), new Vector3(.031f, .031f, .017f));
            }
            foreach (float y in new[] { -.140f, .124f })
                brass.Box(text + new Vector3(0, y, -.011f), new Vector3(1.63f, .012f, .015f));
            foreach (float y in new[] { -.092f, .082f })
                iron.Box(new Vector3(post.x, text.y + y, (post.z + text.z - .061f) * .5f),
                    new Vector3(.119f, .056f, text.z - post.z - .049f));

            // The diagonal brace meets the projecting arm, and a short eye links it to the lantern cap.
            iron.Box(new Vector3(post.x, light.y + .310f, post.z + .078f), new Vector3(.126f, .265f, .062f));
            iron.Beam(new Vector3(post.x, light.y + .384f, post.z + .028f),
                new Vector3(light.x, light.y + .378f, light.z), .070f, .074f, 15);
            iron.Beam(new Vector3(post.x, light.y + .205f, post.z + .063f),
                new Vector3(light.x, light.y + .355f, light.z - .101f), .058f, .054f, 5);
            iron.Box(light + new Vector3(0, .246f, 0), new Vector3(.064f, .043f, .064f));
            AddDispatchLanternEye(iron, light + Vector3.up * .312f);
            brass.Box(new Vector3(post.x, light.y + .315f, post.z + .112f), new Vector3(.032f, .031f, .014f));

            DispatchJoinery(dispatch, name, (wood, TimberMaterial("Hewn mine beams"), .87f),
                (iron, DispatchFurnitureIron(), 0), (brass, Load<Material>(PrefabFolder + "/Brass 805b56 64.mat"), 0));
            var poleRenderer = pole.GetComponent<MeshRenderer>();
            Undo.RecordObject(poleRenderer, "Use the fitted dispatch post");
            poleRenderer.enabled = false;
            foreach (var old in new[] { dispatch.Find("Dispatch lantern hook"), dispatch.Find("Dispatch | mounted station sign") })
                if (old) Undo.DestroyObjectImmediate(old.gameObject);
        }

        private static void AddDispatchLanternEye(Faces iron, Vector3 centre)
        {
            Vector3 Point(float angle, float radius, float side) =>
                centre + new Vector3(side, Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            const int facets = 12;
            const float outer = .059f, inner = .030f, halfDepth = .016f;
            for (int i = 0; i < facets; i++)
            {
                float a = i * Mathf.PI * 2 / facets, b = (i + 1) * Mathf.PI * 2 / facets;
                var u = Point(a, outer, halfDepth);
                var v = Point(b, outer, halfDepth);
                var w = Point(b, inner, halfDepth);
                var x = Point(a, inner, halfDepth);
                var back = Vector3.left * (halfDepth * 2);
                iron.Quad(u,v,w,x);
                iron.Quad(x+back,w+back,v+back,u+back);
                iron.Quad(v,u,u+back,v+back);
                iron.Quad(x,w,w+back,x+back);
            }
        }

        private static void FitDispatchWorktable(Transform table)
        {
            var boards = new Faces();
            var frame = new Faces();
            var pegs = new Faces();
            const float plankDepth = .77f / 3f;
            for (int i = -1; i <= 1; i++)
                boards.Box(new Vector3(0, .935f, i * plankDepth), new Vector3(1.46f, .12f, plankDepth - .003f));

            foreach (float x in new[] { -.56f, .56f })
            {
                foreach (float z in new[] { -.26f, .26f })
                {
                    frame.Box(new Vector3(x, .455f, z), new Vector3(.137f, .91f, .141f));
                    frame.Box(new Vector3(x, .046f, z), new Vector3(.155f, .092f, .157f));
                    pegs.Box(new Vector3(x, .746f, z + Mathf.Sign(z) * .074f), new Vector3(.031f, .028f, .012f));
                }
                frame.Box(new Vector3(x, .26f, 0), new Vector3(.094f, .102f, .62f));
                frame.Box(new Vector3(x, .792f, 0), new Vector3(.092f, .165f, .62f));
            }
            foreach (float z in new[] { -.270f, .270f })
                frame.Box(new Vector3(0, .801f, z), new Vector3(1.20f, .148f, .090f));
            frame.Box(new Vector3(0, .26f, 0), new Vector3(1.31f, .084f, .104f));
            pegs.Box(new Vector3(-.638f, .26f, 0), new Vector3(.056f, .057f, .033f));
            pegs.Box(new Vector3(.638f, .26f, 0), new Vector3(.056f, .057f, .033f));
            DispatchJoinery(table, "Dispatch table joinery",
                (boards, TimberMaterial("Sawn mine boards"), 1.55f), (frame, TimberMaterial("Hewn mine beams"), .87f),
                (pegs, DispatchFurnitureIron(), 0));

            // The existing five colliders retain the original table footprint and top height.
            foreach (Transform part in table)
                if (part.name is "Oak countertop" or "Trestle leg")
                    part.GetComponent<MeshRenderer>().enabled = false;
        }

        private static void FitAtlasReadingRest(Transform book, float tabletop, bool refresh = false)
        {
            if (!refresh && book.Find("Fitted atlas reading rest")) return;
            var boards = new Faces();
            var frame = new Faces();
            var pins = new Faces();
            for (int i = -1; i <= 1; i++)
                boards.Box(new Vector3(0, i * .213f + .014f, .063f), new Vector3(1.384f, .209f, .056f));

            Vector3 OnTable(Vector3 point)
            {
                var world = book.TransformPoint(point);
                world.y = tabletop;
                return book.InverseTransformPoint(world);
            }
            foreach (float x in new[] { -.55f, .55f })
            {
                // Broad timber cheeks reach the tabletop directly beneath the sloped reading bed.
                var a = new Vector3(x - .054f, -.219f, .083f);
                var b = new Vector3(x - .054f, .293f, .083f);
                var c = OnTable(b + new Vector3(0, .018f, .035f));
                var d = OnTable(a + new Vector3(0, -.033f, .055f));
                var span = Vector3.right * .108f;
                frame.Quad(a,d,c,b);
                frame.Quad(a+span,b+span,c+span,d+span);
                frame.Quad(a,b,b+span,a+span);
                frame.Quad(b,c,c+span,b+span);
                frame.Quad(c,d,d+span,c+span);
                frame.Quad(d,a,a+span,d+span);
                pins.Box(new Vector3(x, .245f, .032f), new Vector3(.027f, .025f, .012f));
                pins.Box(new Vector3(x, -.208f, .032f), new Vector3(.027f, .025f, .012f));
            }
            frame.Box(new Vector3(0, .254f, .106f), new Vector3(1.18f, .079f, .061f));
            DispatchJoinery(book, "Fitted atlas reading rest",
                (boards, TimberMaterial("Sawn mine boards"), 1.55f), (frame, TimberMaterial("Hewn mine beams"), .87f),
                (pins, DispatchFurnitureIron(), 0));
            foreach (var part in book.Cast<Transform>().Where(t => t.name is "Reading rest stile" or "Reading rest leg").ToArray())
                Undo.DestroyObjectImmediate(part.gameObject);
        }

        private static void FitManifestStationery(Transform clerk, bool refresh = false)
        {
            if (!refresh && clerk.Find("Manifest stationery drawer and shelf")) return;
            var wood = new Faces();
            var boards = new Faces();
            var iron = new Faces();
            wood.Box(new Vector3(0, -.225f, -.147f), new Vector3(.87f, .168f, .365f));
            wood.Box(new Vector3(0, -.237f, -.339f), new Vector3(.820f, .131f, .045f));
            boards.Box(new Vector3(0, -.234f, -.364f), new Vector3(.768f, .104f, .016f));

            // Recess the stationery shelf toward the back so the front remains clear at knee height.
            foreach (float z in new[] { -.025f, .109f, .243f })
                boards.Box(new Vector3(0, -.615f, z), new Vector3(1.16f, .058f, .131f));
            wood.Box(new Vector3(0, -.566f, .304f), new Vector3(1.16f, .064f, .041f));
            foreach (float x in new[] { -.56f, .56f })
            {
                wood.Box(new Vector3(x, -.662f, .135f), new Vector3(.096f, .083f, .405f));
                iron.Box(new Vector3(x, -.222f, -.318f), new Vector3(.040f, .127f, .013f));
            }
            foreach (float x in new[] { -.103f, .103f })
                iron.Box(new Vector3(x, -.238f, -.389f), new Vector3(.026f, .053f, .037f));
            iron.Box(new Vector3(0, -.239f, -.408f), new Vector3(.218f, .026f, .025f));
            DispatchJoinery(clerk, "Manifest stationery drawer and shelf",
                (boards, TimberMaterial("Sawn mine boards"), 1.55f),
                (wood, TimberMaterial("Hewn mine beams"), .87f),
                (iron, DispatchFurnitureIron(), 0));
        }

        private static Material DispatchFurnitureIron() => Load<Material>(PrefabFolder + "/Black_iron e915bd 64.mat");

        private static void DispatchJoinery(Transform mount, string name,
            params (Faces geometry, Material material, float grainRepeat)[] surfaces)
        {
            var temporary = new List<Mesh>(surfaces.Length);
            try
            {
                Weldment(mount, name, assembly =>
                {
                    foreach (var (geometry, material, grainRepeat) in surfaces)
                    {
                        var mesh = new Mesh { name = material.name };
                        temporary.Add(mesh);
                        mesh.SetVertices(geometry.P);
                        mesh.SetUVs(0, geometry.U);
                        mesh.SetTriangles(geometry.I, 0);
                        mesh.RecalculateNormals();
                        if (grainRepeat > 0)
                        {
                            mesh = ProjectTimberFaces(mesh, Vector3.one, new[] { grainRepeat });
                            temporary.Add(mesh);
                        }
                        var part = Group(assembly, material.name);
                        part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                        part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
                    }
                });
            }
            finally
            {
                foreach (var mesh in temporary) Object.DestroyImmediate(mesh);
            }
        }
    }
}
