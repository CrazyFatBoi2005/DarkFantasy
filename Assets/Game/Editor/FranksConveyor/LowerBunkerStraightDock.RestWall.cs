using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Faces = DarkFantasy.EditorTools.LowerBunkerMineCorridorPass.Faces;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerStraightDock
    {
        internal static void FitRestWallFixtures(Transform furnishings, Material cloth)
        {
            if (furnishings.Find("Rest room bedside peg rails")) return;
            var timber = TimberMaterial("Hewn mine beams");
            var iron = DispatchFurnitureIron();
            var bedsideBoards = new Faces();
            var bedsidePegs = new Faces();
            for (int i = 0; i < 4; i++)
            {
                float z = 18.052f + 2.18f * i;
                FitRestRail(bedsideBoards, bedsidePegs, 1.102f, z, .94f, .156f);
                FitRestPeg(bedsidePegs, 1.11f, z - .24f, 38.644f);
                FitRestPeg(bedsidePegs, 1.11f, z + .24f, 38.644f);
            }
            DispatchJoinery(furnishings, "Rest room bedside peg rails", (bedsideBoards, timber, .87f), (bedsidePegs, iron, 0));

            var rackBoard = new Faces();
            var rackPegs = new Faces();
            const float rackZ = 22.22f;
            FitRestRail(rackBoard, rackPegs, 1.610f, rackZ, 1.16f, .174f);
            foreach (float shift in new[] { -.345f, 0f, .345f })
                FitRestPeg(rackPegs, 1.62f, rackZ + shift, 38.607f);
            DispatchJoinery(furnishings, "Rest room fitted wall rack", (rackBoard, timber, .87f), (rackPegs, iron, 0));

            var drape = new Faces();
            var rows = new (float height, float halfWidth, float x, float offset)[]
            {
                (1.656f, .048f, 38.618f, 0), (1.595f, .092f, 38.595f, -.006f),
                (1.474f, .144f, 38.584f, .010f), (1.276f, .147f, 38.563f, -.009f),
                (1.079f, .133f, 38.575f, -.017f)
            };
            const int columns = 7;
            Vector3 Point(int row, int col)
            {
                var (height, halfWidth, x, offset) = rows[row];
                float u = col / (columns - 1f);
                float ridge = Mathf.Cos(u * 15.5f + row * .33f) * (.007f + row * .006f);
                float hem = row == rows.Length - 1 ? Mathf.Cos(u * 8f + .4f) * .016f + .022f * u : 0;
                return new Vector3(x + ridge, height + hem, rackZ + offset + (2f * u - 1f) * halfWidth);
            }
            var backing = Vector3.right * .006f;
            for (int row = 0; row < rows.Length - 1; row++)
                for (int col = 0; col < columns - 1; col++)
                {
                    var a = Point(row, col);
                    var b = Point(row, col + 1);
                    var c = Point(row + 1, col + 1);
                    var d = Point(row + 1, col);
                    drape.Quad(a,d,c,b);
                    drape.Quad(b+backing,c+backing,d+backing,a+backing);
                    if (col == 0) drape.Quad(d,a,a+backing,d+backing);
                    if (col == columns - 2) drape.Quad(b,c,c+backing,b+backing);
                    if (row == 0) drape.Quad(a,b,b+backing,a+backing);
                    if (row == rows.Length - 2) drape.Quad(c,d,d+backing,c+backing);
                }
            DispatchJoinery(furnishings, "Rest room draped cloth", (drape, cloth, 0));

            var lower = furnishings.parent.parent;
            var oldBunks = lower.Find("12 | Lower bunker rebuild/02 | Bunks and stores");
            if (oldBunks)
            {
                RetainStoreGeometry(Require(oldBunks, "Smoke cured oak"), lower, "Bunks and stores retained oak");
                RetainStoreGeometry(Require(oldBunks, "Forged shutter"), lower, "Bunks and stores retained iron");
            }
            foreach (var part in furnishings.Cast<Transform>()
                         .Where(t => t.name is "Wall peg strip" or "Iron wall peg" or "Hanging cloth").ToArray())
                Undo.DestroyObjectImmediate(part.gameObject);
        }

        private static void FitRestRail(Faces wood, Faces iron, float y, float z, float span, float height)
        {
            // Sink the broad back face just into the uneven shale and fix both ends.
            wood.Box(new Vector3(38.837f, y, z), new Vector3(.128f, height, span));
            foreach (float end in new[] { -.5f, .5f })
                iron.Box(new Vector3(38.768f, y, z + end * (span - .102f)), new Vector3(.022f, .027f, .027f));
        }

        private static void FitRestPeg(Faces iron, float y, float z, float end)
        {
            iron.Box(new Vector3(38.770f, y, z), new Vector3(.035f, .063f, .055f));
            iron.Beam(new Vector3(38.774f, y - .003f, z), new Vector3(end + .019f, y + .005f, z),
                .033f, .036f, 6);
            iron.Beam(new Vector3(end + .024f, y + .002f, z), new Vector3(end, y + .055f, z),
                .033f, .034f, 8);
        }

        private static void RetainStoreGeometry(Transform part, Transform lower, string name)
        {
            string path = PrefabFolder + "/" + name + ".asset";
            var filter = part.GetComponent<MeshFilter>();
            var original = filter.sharedMesh;
            if (AssetDatabase.GetAssetPath(original) == path) return;
            var retained = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!retained)
            {
                // The imported batch contains separate triangles for bedside fittings and the storeroom.
                var vertices = original.vertices;
                var intoBunker = lower.worldToLocalMatrix * part.localToWorldMatrix;
                var current = original.triangles;
                var indices = new List<int>(current.Length);
                for (int i = 0; i < current.Length; i += 3)
                {
                    int a = current[i], b = current[i + 1], c = current[i + 2];
                    bool Store(int index) => intoBunker.MultiplyPoint3x4(vertices[index]).z >= 28f;
                    if (Store(a) && Store(b) && Store(c))
                    {
                        indices.Add(a);
                        indices.Add(b);
                        indices.Add(c);
                    }
                    else if (Store(a) || Store(b) || Store(c))
                        throw new InvalidOperationException("The bunk and storage geometry overlap the partition.");
                }
                if (indices.Count == 0 || indices.Count == current.Length)
                    throw new InvalidOperationException("Expected both the bedside and storage faces in " + original.name);
                retained = Object.Instantiate(original);
                retained.name = name;
                retained.SetTriangles(indices, 0, false);
                var bounds = new Bounds(vertices[indices[0]], Vector3.zero);
                foreach (int i in indices) bounds.Encapsulate(vertices[i]);
                retained.bounds = bounds;
                AssetDatabase.CreateAsset(retained, path);
            }
            Undo.RecordObject(filter, "Keep the existing storeroom fittings");
            filter.sharedMesh = retained;
        }
    }
}
