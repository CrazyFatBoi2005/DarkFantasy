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
        private const string TurnFrameName = "Mine turn heavy support frame";
        private const string TurnFloorName = "Mine turn continuous shale floor";
        private const string TurnSillName = "Mine turn fitted sill and sockets";
        private const string InstalledFloorName = "One continuous sloping shale bed";
        private const string MineBeamsMaterial =
            "Assets/Game/Art/FranksConveyor/Straight Dock/Mine timber/Hewn mine beams.mat";

        [MenuItem("Dark Fantasy/Franks Conveyor/Fit Mine Turn Frames and Sill")]
        public static void FitMineTurnFramesAndSill()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (Application.isBatchMode)
                scene = EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");

            var bunker = scene.GetRootGameObjects().Single(g => g.name == LowerBunkerPass.RootName).transform;
            var passage = Require(bunker, DescentName + "/" + DescentPassageName);
            var floor = Require(passage, InstalledFloorName).GetComponent<MeshFilter>();
            if (passage.Find(TurnSillName))
            {
                if (AssetDatabase.GetAssetPath(floor.sharedMesh) != Art + "/" + TurnFloorName + ".asset")
                    throw new InvalidOperationException("The mine turn finish is partially installed.");
                return;
            }

            var oldWood = Require(passage, PilotTimberName);
            var oldStone = Require(passage, PilotBearingName);
            if (oldWood.GetComponentsInChildren<Collider>(true).Length != 0 ||
                oldStone.GetComponentsInChildren<Collider>(true).Length != 0 ||
                oldWood.childCount != 0 || oldStone.childCount != 0)
                throw new InvalidOperationException("The prototype includes unexpected objects or collision.");
            var frames = passage.Cast<Transform>()
                .Where(t => t.name == "Hewn mine support" && IsTimberPilot(t.localPosition))
                .ToArray();
            if (frames.Length != 5 || frames.Any(f => !f.GetComponent<MeshFilter>() || !f.GetComponent<MeshRenderer>() ||
                f.GetComponentsInChildren<Collider>(true).Length != 0))
                throw new InvalidOperationException("Expected the five visual supports from the fitted mine route.");

            var rows = DescentStations();
            if (AssetDatabase.GetAssetPath(floor.sharedMesh) != Art + "/Shale corridor bed clear of room slabs.asset")
                throw new InvalidOperationException("Expected the joined bed with its fitted doorway.");
            var cleanedFloor = RemoveUnusedSleeperSeats(floor.sharedMesh, (rows.Length - 1) * 4 * 6, out int removed);
            if (removed != 40)
                throw new InvalidOperationException($"Expected 40 obsolete sleeper seats in the fitted section; found {removed}.");
            var before = MineTimberClearance(scene, passage, rows);
            var report = Path.GetFullPath(Environment.GetEnvironmentVariable("DF_MINE_TURN_REVIEW") ?? "output/mine-turn-finish");
            Directory.CreateDirectory(report);
            File.Copy(scene.path, Path.Combine(report, "before-" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff") + ".unity"));

            var beams = Need<Material>(MineBeamsMaterial);
            var rock = Need<Material>(Art + "/Packed floor shale.mat");
            var generated = new List<string>();
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fit the mine turn frames and room sill");
            try
            {
                var frameShape = CreateTurnFrame();
                var frameMesh = MakeTurnMesh(TurnFrameName, frameShape);
                var sockets = FrameSockets(frames);
                var sill = RoomSill();
                var sillMesh = MakeTurnMesh(TurnSillName, sill, sockets);
                foreach (var mesh in new[] { cleanedFloor, frameMesh, sillMesh })
                {
                    string path = Art + "/" + mesh.name + ".asset";
                    if (AssetDatabase.LoadMainAssetAtPath(path))
                        throw new InvalidOperationException("An existing asset needs review: " + path);
                    AssetDatabase.CreateAsset(mesh, path);
                    generated.Add(path);
                }

                Undo.RecordObject(floor, "Remove obsolete stone sleeper supports");
                floor.sharedMesh = cleanedFloor;
                foreach (var frame in frames)
                {
                    var filter = frame.GetComponent<MeshFilter>();
                    var renderer = frame.GetComponent<MeshRenderer>();
                    Undo.RecordObjects(new Object[] { filter, renderer }, "Fit a heavier mine frame");
                    filter.sharedMesh = frameMesh;
                    renderer.sharedMaterial = beams;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                }

                Undo.RecordObject(oldWood.gameObject, "Fit a single timber sill at the room boundary");
                oldWood.name = TurnSillName;
                var sillFilter = oldWood.GetComponent<MeshFilter>();
                var sillRenderer = oldWood.GetComponent<MeshRenderer>();
                Undo.RecordObjects(new Object[] { sillFilter, sillRenderer }, "Fit sill and stone post sockets");
                sillFilter.sharedMesh = sillMesh;
                sillRenderer.sharedMaterials = new[] { beams, rock };
                Undo.DestroyObjectImmediate(oldStone.gameObject);

                var after = MineTimberClearance(scene, passage, rows);
                if (before.Length != after.Length ||
                    !before.Zip(after, (a, b) => a.Issues == b.Issues && a.Position.Equals(b.Position)).All(match => match))
                    throw new InvalidOperationException("Clearance changed after the visual pass.");

                var result = $"[DarkFantasy] Fitted {frames.Length} frames, removed {removed} old stone seats. " +
                    $"Route Clearance: {after.Length} samples, {after.Count(s => s.Issues != RouteClearanceIssue.None)} warnings.";
                File.WriteAllLines(Path.Combine(report, "verification.txt"), new[]
                {
                    result,
                    "Doorway checked with a standing capsule and a 1.00 x 0.65 x 0.85 m cargo box.",
                    "No collider, door, floor grade, light or route authoring edits.",
                    "Floor positions, normals and UVs retained everywhere except removed sleeper seats."
                });
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("Could not save the finished mine turn.");
                Undo.CollapseUndoOperations(group);
                Debug.Log(result);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                foreach (var path in generated)
                    AssetDatabase.DeleteAsset(path);
                throw;
            }
        }

        private static Mesh RemoveUnusedSleeperSeats(Mesh source, int floorVertices, out int removed)
        {
            const int verticesPerSeat = 36;
            const int verticesPerPair = 2 * verticesPerSeat;
            var vertices = source.vertices;
            var normals = source.normals;
            var uv = source.uv;
            if (source.subMeshCount != 1 || floorVertices >= vertices.Length ||
                (vertices.Length - floorVertices) % verticesPerPair != 0 ||
                vertices.Length != normals.Length || vertices.Length != uv.Length ||
                !source.triangles.SequenceEqual(Enumerable.Range(0, vertices.Length)))
                throw new InvalidOperationException("Unexpected geometry in the sloping shale bed.");
            var keep = Enumerable.Range(0, floorVertices).ToList();
            removed = 0;
            for (int first = floorVertices; first < vertices.Length; first += verticesPerPair)
            {
                var center = Vector3.zero;
                for (int i = first; i < first + verticesPerPair; i++)
                    center += vertices[i];
                if (IsTimberPilot(center / verticesPerPair))
                    removed += 2;
                else
                    keep.AddRange(Enumerable.Range(first, verticesPerPair));
            }
            var mesh = new Mesh { name = TurnFloorName };
            mesh.SetVertices(keep.Select(i => vertices[i]).ToList());
            mesh.SetNormals(keep.Select(i => normals[i]).ToList());
            mesh.SetUVs(0, keep.Select(i => uv[i]).ToList());
            mesh.SetTriangles(Enumerable.Range(0, keep.Count).ToArray(), 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Faces CreateTurnFrame()
        {
            var frames = new Faces();
            // Keep the low ends of the braces against the wall, outside the cargo envelope.
            frames.Beam(new Vector3(-1.46f,-.025f,0), new Vector3(-1.30f,2.60f,0), .40f,.43f,11,Vector3.right);
            frames.Beam(new Vector3(1.44f,-.025f,0), new Vector3(1.26f,2.62f,0), .43f,.45f,19,Vector3.right);
            frames.Beam(new Vector3(-1.62f,2.66f,0), new Vector3(1.56f,2.69f,0), .39f,.48f,29,Vector3.up);
            frames.Beam(new Vector3(-1.36f,1.94f,0), new Vector3(-.84f,2.72f,0), .19f,.24f,17,Vector3.right);
            frames.Beam(new Vector3(1.34f,1.96f,0), new Vector3(.82f,2.73f,0), .20f,.25f,28,Vector3.right);
            AlignTimberGrain(frames);
            return frames;
        }

        private static Faces FrameSockets(IEnumerable<Transform> frames)
        {
            var stone = new Faces();
            foreach (var frame in frames)
            {
                var right = frame.localRotation * Vector3.right;
                var offset = frame.localPosition;
                foreach (float post in new[] { -1.46f, 1.44f })
                {
                    var seat = offset + right * (post * frame.localScale.x);
                    stone.Beam(seat - Vector3.up * .11f, seat + Vector3.up * .042f,
                        .365f, .425f, Mathf.RoundToInt(seat.z * 10f), right);
                }
            }
            return stone;
        }

        private static Faces RoomSill()
        {
            var sill = new Faces();
            // The fitted stone reveal ends at x = 31.66. Recess a threshold at the reveal,
            // between the jambs, and tuck its back edge under the existing room boards.
            sill.Box(new Vector3(31.665f,-.028f,18.85f), new Vector3(.19f,.140f,2.34f));
            AlignTimberGrain(sill);
            return sill;
        }

        private static void AlignTimberGrain(Faces timber)
        {
            // Mine beams sample along U, while the beam builder puts its long axis in V.
            for (int i = 0; i < timber.U.Count; i++)
            {
                var uv = timber.U[i];
                timber.U[i] = new Vector2(uv.y, uv.x);
            }
        }

        private static Mesh MakeTurnMesh(string name, params Faces[] sections)
        {
            var mesh = new Mesh { name = name };
            var positions = new List<Vector3>();
            var uv = new List<Vector2>();
            foreach (var section in sections)
            {
                positions.AddRange(section.P);
                uv.AddRange(section.U);
            }
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = sections.Length;
            int offset = 0;
            for (int slot = 0; slot < sections.Length; slot++)
            {
                mesh.SetTriangles(sections[slot].I.Select(i => i + offset).ToArray(), slot);
                offset += sections[slot].P.Count;
            }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
