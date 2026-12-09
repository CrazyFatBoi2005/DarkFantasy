using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerBunkerMineCorridorPass
    {
        private const string DescentTimberName = "Wood crosspieces and inset timber lagging";
        private const string PilotRemainderName = "Mine descent timber outside pilot";
        private const string PilotTimberName = "Mine turn recessed sleepers and threshold decking";
        private const string PilotBearingName = "Mine turn stone bearings";
        private const string DescentPassageName = "01 | S bends from the raised landing";

        private static bool IsTimberPilot(Station station) => IsTimberPilot(station.Floor);

        private static bool IsTimberPilot(Vector3 position) =>
            position.x >= 25.5f && position.z >= 5.8f && position.z <= 20.10f;

        private static void BuildDescentTimber(Station[] rows, Faces original, Faces bed,
            Faces pilotWood, Faces pilotStone, Action<Station, int> placeSupport)
        {
            float walked = 0f;
            float nextSupport = 1.66f;
            float nextTie = .65f;
            int support = 0;
            for (int i = 1; i < rows.Length - 2; i++)
            {
                var station = rows[i];
                walked += Vector3.Distance(station.Floor, rows[i - 1].Floor);
                bool pilot = IsTimberPilot(station);
                bool byDoor = station.Floor.x > 29f &&
                    (Door(station.Floor.z - .55f) || Door(station.Floor.z + .55f));
                if (walked >= nextTie)
                {
                    nextTie = walked + .48f + .16f * Mathf.Abs(Mathf.Sin(i * 1.37f));
                    var a = station.P(-station.Width + .15f, .022f);
                    var b = station.P(station.Width - .15f, .018f) +
                        station.Forward * (.05f * Mathf.Sin(i * 2.2f));
                    if (pilot)
                    {
                        if (!byDoor)
                        {
                            // Existing bed elevations are 0.014 m plus local shale relief.
                            // Recess the timber body into that bed and expose its worn top.
                            var seat = Vector3.up * .014f;
                            pilotWood.Beam(a - seat, b - seat, .049f,
                                .22f + .045f * Mathf.Abs(Mathf.Sin(i * 1.7f)), i, Vector3.up);
                        }
                    }
                    else
                    {
                        original?.Beam(a, b, .08f, .19f + .045f * Mathf.Abs(Mathf.Sin(i * 1.7f)), i, Vector3.up);
                    }
                    if (bed != null)
                    {
                        foreach (var endSeat in new[] { a, b })
                            bed.Beam(endSeat - Vector3.up * .085f, endSeat + Vector3.up * .029f, .24f, .215f, i + 6);
                    }
                }
                if (walked < nextSupport || byDoor)
                    continue;

                nextSupport = walked + 2.65f + .55f * Mathf.Abs(Mathf.Sin(i * 1.17f));
                placeSupport?.Invoke(station, i);
                if (pilot)
                {
                    // Match the two post centres of Hewn mine support after its width scaling.
                    float lateral = (station.Width - .10f) / 1.44f;
                    foreach (float post in new[] { -1.44f, 1.42f })
                    {
                        float x = lateral * post;
                        Vector3 sill = station.P(x, -.083f);
                        pilotStone.Beam(sill, sill + Vector3.up * .163f, .39f, .45f, i, station.Right);
                    }
                }
                else if (support % 3 == 0 && i + 2 < rows.Length - 2 &&
                    Vector3.Dot(station.Right, rows[i + 2].Right) > .97f)
                {
                    var end = rows[i + 2];
                    for (int j = 0; j < 4; j++)
                        original?.Beam(station.P(-station.Width + .20f, .38f + .43f * j),
                            end.P(-end.Width + .20f, .39f + .43f * j), .26f, .085f, i + j, Vector3.up);
                }
                support++;
            }

            // The rest-room sill is at x = 31.65, with the corridor floor at y = 0.
            // This short band ends at the sill and leaves the centre of the passage as stone.
            for (int i = 0; i < 8; i++)
            {
                float z = 17.76f + i * .265f;
                float start = 30.35f + .035f * Mathf.Sin(i * 2.41f);
                float end = 31.53f + .035f * Mathf.Cos(i * 1.31f);
                pilotWood.Beam(new Vector3(start, .039f, z), new Vector3(end, .039f, z + .013f),
                    .053f, .239f, i + 35, Vector3.up);
            }
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Mine Turn Timber Pilot")]
        public static void ApplyMineTurnTimberPilot()
        {
            Scene scene = EditorSceneManager.GetActiveScene();
            if (Application.isBatchMode)
                scene = EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            if (scene.path != FranksConveyorBuilder.ScenePath || scene.isDirty ||
                EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Open the saved FranksConveyor scene in Edit Mode.");

            var bunker = scene.GetRootGameObjects().Single(g => g.name == LowerBunkerPass.RootName).transform;
            var passage = Require(bunker, DescentName + "/" + DescentPassageName);
            if (passage.Find(PilotTimberName) && passage.Find(PilotBearingName))
                return;
            if (passage.Find(PilotTimberName) || passage.Find(PilotBearingName))
                throw new InvalidOperationException("Mine pilot is partially installed.");

            var rows = DescentStations();
            var wood = new Faces();
            var stone = new Faces();
            BuildDescentTimber(rows, null, null, wood, stone, null);

            var installed = Require(passage, DescentTimberName).GetComponent<MeshFilter>();
            var installedMesh = installed.sharedMesh;
            string installedPath = AssetDatabase.GetAssetPath(installedMesh);
            if (installedPath != Art + "/" + DescentTimberName + ".asset" &&
                installedPath != "Assets/Game/Art/FranksConveyor/Straight Dock/Mine timber/Metric timber surfaces.asset")
                throw new InvalidOperationException("Unexpected source mesh for the installed timber: " + installedPath);
            var retained = RetainOutsidePilot(installedMesh, out int floorTimbers, out int wallBoards);
            if (floorTimbers < 8 || wallBoards != 4)
                throw new InvalidOperationException($"Unexpected pilot geometry: {floorTimbers} floor timbers, {wallBoards} wall boards.");

            var before = MineTimberClearance(scene, passage, rows);
            var review = Path.GetFullPath(
                Environment.GetEnvironmentVariable("DF_MINE_TIMBER_REVIEW") ?? "output/mine-timber-pilot");
            Directory.CreateDirectory(review);
            string stamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            File.Copy(scene.path, Path.Combine(review, "before-" + stamp + ".unity"));
            var installedMaterial = installed.GetComponent<MeshRenderer>().sharedMaterial;

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Fit the mine turn timber pilot");
            try
            {
                PlaceMesh(passage, PilotTimberName, wood, installedMaterial);
                PlaceMesh(passage, PilotBearingName, stone, Need<Material>(Art + "/Packed floor shale.mat"));
                Undo.RegisterCreatedObjectUndo(Require(passage, PilotTimberName).gameObject, "Fit recessed mine timber");
                Undo.RegisterCreatedObjectUndo(Require(passage, PilotBearingName).gameObject, "Set mine frame bearings");
                var rest = new Mesh { name = PilotRemainderName };
                rest.SetVertices(retained.Vertices);
                rest.SetNormals(retained.Normals);
                rest.SetUVs(0, retained.Uv);
                rest.SetTriangles(Enumerable.Range(0, retained.Vertices.Count).ToArray(), 0);
                rest.RecalculateBounds();
                AssetDatabase.CreateAsset(rest, Art + "/" + PilotRemainderName + ".asset");
                Undo.RecordObject(installed, "Fit the retained mine timber");
                installed.sharedMesh = rest;
                var after = MineTimberClearance(scene, passage, rows);
                if (before.Length != after.Length ||
                    !before.Zip(after, (a, b) => a.Issues == b.Issues && a.Position.Equals(b.Position)).All(match => match))
                    throw new InvalidOperationException("Clearance samples changed after the visual timber pass.");

                var route = $"Route Clearance: {after.Length} samples; " +
                            $"{after.Count(s => s.Issues != RouteClearanceIssue.None)} existing warnings; no new warnings.";
                File.WriteAllLines(Path.Combine(review, "verification.txt"), new[]
                {
                    "Hewn mine support prefab, original stone bed, thresholds and existing collision retained.",
                    $"Removed {wallBoards} unsupported wall boards and renewed {floorTimbers} floor timbers within the pilot.",
                    "Preserved the existing mesh position, normal and UV data for all beams outside the pilot.",
                    "Pilot model is visual only and bounded to the bend and first room sill.",
                    route,
                    "Standing capsule 1.70 m / 0.36 m radius; centred sample cargo 1.00 x 0.65 x 0.85 m."
                });
                EditorSceneManager.MarkSceneDirty(scene);
                AssetDatabase.SaveAssetIfDirty(rest);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new IOException("Could not save the mine timber pilot.");
                Undo.CollapseUndoOperations(group);
                Debug.Log("[DarkFantasy] Mine timber pilot installed. " + route);
            }
            catch
            {
                Undo.RevertAllDownToGroup(group);
                throw;
            }
        }

        private static (List<Vector3> Vertices, List<Vector3> Normals, List<Vector2> Uv) RetainOutsidePilot(
            Mesh mesh, out int floorTimbers, out int wallBoards)
        {
            // Faces.Beam emits six faces with two separate triangles per face, in order.
            const int verticesPerBeam = 36;
            var positions = mesh.vertices;
            var normals = mesh.normals;
            var uv = mesh.uv;
            if (mesh.subMeshCount != 1 || positions.Length % verticesPerBeam != 0 ||
                positions.Length != normals.Length || positions.Length != uv.Length ||
                !mesh.triangles.SequenceEqual(Enumerable.Range(0, positions.Length)))
                throw new InvalidOperationException("Unexpected vertex packing in the installed mine timber.");
            var kept = (Vertices: new List<Vector3>(), Normals: new List<Vector3>(), Uv: new List<Vector2>());
            floorTimbers = 0;
            wallBoards = 0;
            for (int start = 0; start < positions.Length; start += verticesPerBeam)
            {
                var center = Vector3.zero;
                for (int offset = 0; offset < verticesPerBeam; offset++)
                    center += positions[start + offset];
                center /= verticesPerBeam;
                if (IsTimberPilot(center))
                {
                    if (center.y < .22f) floorTimbers++;
                    else wallBoards++;
                    continue;
                }
                for (int offset = 0; offset < verticesPerBeam; offset++)
                {
                    int index = start + offset;
                    kept.Vertices.Add(positions[index]);
                    kept.Normals.Add(normals[index]);
                    kept.Uv.Add(uv[index]);
                }
            }
            return kept;
        }

        private static RouteClearanceSample[] MineTimberClearance(Scene scene, Transform passage, Station[] rows)
        {
            Physics.SyncTransforms();
            var central = rows.Where(IsTimberPilot).Select(s => passage.TransformPoint(s.Floor)).ToArray();
            var throughDoor = new[] { new Vector3(30f, 0f, 18.85f), new Vector3(31.25f, 0f, 18.85f),
                new Vector3(32.1f, 0f, 18.85f) }.Select(passage.TransformPoint).ToArray();
            var settings = new RouteClearanceSettings(.36f, 1.7f, new Vector3(1f, .65f, .85f));
            var probe = new RouteClearanceProbe(scene, settings);
            IEnumerable<IReadOnlyList<Vector3>> routes = new[] { central, throughDoor };
            if (!probe.TryCheck(routes, out var result, out var error))
                throw new InvalidOperationException("Mine timber clearance could not run: " + error);
            return result.SelectMany(r => r).ToArray();
        }
    }
}
