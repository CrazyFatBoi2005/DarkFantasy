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
    /// <summary>Scoped forest continuation; does not rebuild the farm or author portal effects.</summary>
    [InitializeOnLoad]
    public static class ForestApproachPass
    {
        public const string Revision = "forest-approach-2.0";
        public const string RootName = "Forest approach | studio pass";
        const string Output = "output/forest-approach";
        static double nextPoll;
        static ForestApproachPass() { EditorApplication.update += Poll; }

        static void Poll()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + .5;
            foreach (string command in new[] { "validate", "apply" })
            {
                string request = Output + "/" + command + ".request";
                if (!File.Exists(request)) continue;
                // Explicit requests only; consume even rejected Apply so it cannot unexpectedly run later.
                File.Delete(request);
                try
                {
                    if (command == "apply") Apply();
                    string report = Validate() + "\n" + ValidateWalkRoad();
                    File.WriteAllText(Output + "/" + command + "-report.txt", DateTime.UtcNow.ToString("O") + "\n" + report);
                    File.WriteAllText(Output + "/" + command + "-status.txt", Revision + " COMPLETED " + DateTime.UtcNow.ToString("O"));
                }
                catch (Exception e)
                {
                    File.WriteAllText(Output + "/" + command + "-report.txt", DateTime.UtcNow.ToString("O") + "\n" + e);
                    File.WriteAllText(Output + "/" + command + "-status.txt", Revision + " FAILED " + DateTime.UtcNow.ToString("O"));
                    Debug.LogException(e);
                }
                return;
            }
        }

        const string Art = "Assets/Game/Art/ForestApproach";
        const string Nature = "Assets/AssetReview/q_stylized-nature-megakit/FBX_q_stylized-nature-megakit/FBX (Unity)/";
        const string ExistingArt = "Assets/Game/Art/FranksConveyor/";
        const float StartZ = -89.36f, EndZ = -34f, HalfRoad = 2.8f;
        static readonly float[] RouteZ = { StartZ, -80, -66, -52, -42, EndZ };
        static readonly float[] RouteX = { 0, -4, 2, 9, 1, -5.64f };
        static readonly float[] FootZ = { StartZ, -78, -64, -48, EndZ };
        static readonly float[] FootX = { 0, -8, -9, -8, -5.64f };
        const float HalfFoot = .8f, WheelOffset = 1.55f, HalfRut = .24f;
        static readonly string[] Models = { "Pine_1", "Pine_2", "Bush_Common", "Grass_Common_Short", "Rock_Medium_1", "Rock_Medium_3" };

        // Read-only preflight: no scene saves, transforms, Physics.SyncTransforms or asset creation.
        public static string Validate()
        {
            var scene = SceneManager.GetActiveScene();
            var lines = new List<string> { Revision, "Scene: " + scene.path,
                "Dirty: " + scene.isDirty, "Playing: " + EditorApplication.isPlayingOrWillChangePlaymode,
                "Compiling/updating: " + (EditorApplication.isCompiling || EditorApplication.isUpdating) };
            var roots = scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : Array.Empty<GameObject>();
            lines.Add("Owned roots: " + roots.Count(g => g.name == RootName));
            lines.Add("Portal arrival roots: " + roots.Count(g => g.name == "Portal arrival | art pass"));
            var landscape = roots.FirstOrDefault(g => g.name == "01 | Cliff and forest approach");
            lines.Add("Landscape root: " + (landscape != null));
            if (landscape != null)
                lines.Add("Exact legacy candidates: " + string.Join(", ", LegacyObjects(landscape.transform)
                    .Select(t => t.name + " @ " + t.position.ToString("F2") + " active=" + t.gameObject.activeSelf)));
            foreach (var model in Models)
                lines.Add(model + ": " + (AssetDatabase.LoadAssetAtPath<GameObject>(Nature + model + ".fbx") != null));
            lines.Add("Portal lower gap is source-derived 4.35m; wagon envelope and 20–30 second route are UNVERIFIED.");
            return string.Join("\n", lines);
        }

        public static string ValidateWalkRoad()
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath)
                return "ROAD UNVERIFIED: active scene is not FranksConveyor.";
            if (!scene.GetRootGameObjects().Any(g => g.name == RootName))
                return "ROAD UNVERIFIED: forest pass is not applied.";
            var failures = new List<string>();
            int samples = 0;
            foreach (bool footpath in new[] { false, true })
            foreach (float lane in footpath ? new[] { -.55f, 0, .55f } : new[] { -1.65f, 0, 1.65f })
            {
                float previous = float.NaN;
                // Includes the original apron and yard on both sides of the new collider.
                for (float z = StartZ - .5f; z <= EndZ + .51f; z += .25f)
                {
                    float x = (footpath ? FootCentre(z) : Centre(z)) + lane;
                    var hits = Physics.RaycastAll(new Vector3(x, 8, z), Vector3.down, 12, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => h.collider.gameObject.scene == scene && h.collider.GetComponentInParent<CharacterController>() == null)
                        .OrderBy(h => h.distance).ToArray();
                    samples++;
                    if (hits.Length == 0) { failures.Add("No floor @ " + new Vector2(x, z)); previous = float.NaN; continue; }
                    var hit = hits[0];
                    if (!float.IsNaN(previous) && Mathf.Abs(hit.point.y - previous) > .2f)
                        failures.Add("Floor step >0.2m @ " + new Vector2(x, z) + " on " + hit.collider.name);
                    if (hit.normal.y < .85f) failures.Add("Steep floor @ " + new Vector2(x, z));
                    previous = hit.point.y;
                }
            }
            string mode = EditorApplication.isPlaying ? "Play physics" : "Edit physics snapshot (not runtime traversal)";
            return mode + " road samples=" + samples + "; issues=" + failures.Count + "\n" +
                string.Join("\n", failures.Take(20)) +
                "\nThis samples floor continuity for both road and footpath only. Actual controller movement, wagon envelope, pursuit and full portal-to-house time remain unverified. Forest props are visual-only/noncolliding candidates.";
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Validate Forest Approach (Read Only)")]
        static void ValidateMenu() { Debug.Log("[DarkFantasy] " + Validate() + "\n" + ValidateWalkRoad()); }

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Forest Approach Studio Pass")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Forest pass requires idle Edit Mode.");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != FranksConveyorBuilder.ScenePath || !scene.isLoaded)
                throw new InvalidOperationException("Open the farm FranksConveyor scene first.");
            if (scene.isDirty) throw new InvalidOperationException("Save or resolve unsaved scene edits first.");
            var roots = scene.GetRootGameObjects();
            var landscape = roots.SingleOrDefault(g => g.name == "01 | Cliff and forest approach");
            if (landscape == null || roots.Count(g => g.name == "Portal arrival | art pass") != 1)
                throw new InvalidOperationException("Expected landscape and preserved PortalArrival roots are required.");
            if (roots.Count(g => g.name == RootName) > 1)
                throw new InvalidOperationException("Duplicate owned roots; inspect before replacing.");
            var earth = GroundRoadR1.Material();
            var road = earth;
            foreach (var model in Models)
            {
                var source = Required<GameObject>(Nature + model + ".fbx");
                foreach (var renderer in source.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (material != null) Required<Material>(ExistingArt + "Prop_" + material.name.Replace('/', '_') + ".mat");
            }
            EnsureFolder(Art);
            EnsureFolder(Art + "/Backups");
            var backup = AssetDatabase.GenerateUniqueAssetPath(Art + "/Backups/FranksConveyor_before_forest.unity");
            if (!EditorSceneManager.SaveScene(scene, backup, true))
                throw new IOException("Scene backup failed; no scene edits applied.");
            // Retain old meshes for backup scenes; replacing a shared mesh would silently alter backups.
            var run = Art + "/Pass_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
            EnsureFolder(run);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Forest approach studio pass");
            try
            {
                var previous = roots.FirstOrDefault(g => g.name == RootName);
                var owned = new GameObject(RootName + " (building)");
                SceneManager.MoveGameObjectToScene(owned, scene);
                Undo.RegisterCreatedObjectUndo(owned, "Create forest approach");
                var root = owned.transform;
                var ground = BuildGround(root, run, earth, road);
                BuildPortalMargins(root, run, earth);
                Physics.SyncTransforms();
                BuildPlanting(root, ground);
                var changed = new List<string>();
                foreach (var t in LegacyObjects(landscape.transform))
                {
                    changed.Add(GlobalObjectId.GetGlobalObjectIdSlow(t.gameObject) + " " + t.name + " " + t.position.ToString("F2") + " wasActive=" + t.gameObject.activeSelf);
                    if (!t.gameObject.activeSelf) continue;
                    Undo.RecordObject(t.gameObject, "Disable superseded forest blockout");
                    t.gameObject.SetActive(false);
                }
                if (previous != null) Undo.DestroyObjectImmediate(previous);
                owned.name = RootName;
                AssetDatabase.SaveAssets();
                File.WriteAllText(run + "/integration-report.txt", Revision + "\nBackup: " + backup +
                    "\nLegacy scoped objects (original active state):\n" + string.Join("\n", changed) +
                    "\nNew route width 5.6m is a blockout hypothesis, not wagon validation.\n" +
                    "Two surface routes share the generated ground collider; narrow path width1.6m is a traversal hypothesis. Own grass uses existing FarmAmbientMotion; no duplicate audio or birds. No lighting, palette, Wayfinding, PortalArrival, NPC or gameplay system changes. Forest trees/rocks/bushes are visual-only noncolliding candidates.\n" +
                    "Needs native 224p player-view before/after, seam checks, wagon swept volume and timed forward/reverse traversal.\n");
                AssetDatabase.ImportAsset(run + "/integration-report.txt");
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Farm scene save failed.");
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] " + Revision + " saved: " + root.childCount + " owned objects; " + changed.Count +
                    " exact legacy candidates. No gameplay/visual PASS claimed. Backup " + backup);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                Debug.LogError("[DarkFantasy] Forest pass rolled back in memory. Backup: " + backup + "; retain generated assets until inspection.");
                throw;
            }
        }

        static IEnumerable<Transform> LegacyObjects(Transform landscape)
        {
            // Only direct children made by Landscape; never enter portal, interaction, or authored nested roots.
            foreach (Transform t in landscape)
                if (t.position.z >= -93 && t.position.z < -34 &&
                    (t.name == "Winding trail" || t.name == "Pine_1" || t.name == "Pine_2")) yield return t;
        }

        public static float RoadCentre(float z) => Centre(z);
        public static float FootRouteCentre(float z) => FootCentre(z);

        static float Centre(float z)
        {
            z = Mathf.Clamp(z, StartZ, EndZ);
            for (int i = 0; i < RouteZ.Length - 1; i++)
                if (z <= RouteZ[i + 1])
                {
                    float t = Mathf.InverseLerp(RouteZ[i], RouteZ[i + 1], z);
                    return Mathf.Lerp(RouteX[i], RouteX[i + 1], t * t * (3 - 2 * t));
                }
            return RouteX[RouteX.Length - 1];
        }

        static float FootCentre(float z)
        {
            z = Mathf.Clamp(z, StartZ, EndZ);
            for (int i = 0; i < FootZ.Length - 1; i++)
                if (z <= FootZ[i + 1])
                {
                    float t = Mathf.InverseLerp(FootZ[i], FootZ[i + 1], z);
                    return Mathf.Lerp(FootX[i], FootX[i + 1], t * t * (3 - 2 * t));
                }
            return FootX[FootX.Length - 1];
        }

        static bool InFootCorridor(float x, float z, float margin = 0)
        {
            return z >= StartZ && z <= EndZ && Mathf.Abs(x - FootCentre(z)) < HalfFoot + margin;
        }

        static float Height(float x, float z)
        {
            float d = Mathf.Abs(x - Centre(z));
            float shoulder = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(4, 11, d));
            shoulder *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HalfFoot, HalfFoot + 2, Mathf.Abs(x - FootCentre(z))));
            float edge = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(26, 32, Mathf.Abs(x)));
            float h = .052f + shoulder * edge * (.15f + .65f * Mathf.PerlinNoise(x * .08f + 19, z * .09f));
            float arrival = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(StartZ, StartZ + 4, z));
            h = Mathf.Lerp(.0475f, h, arrival);
            // Match the existing forecourt height function at the ownership boundary.
            float yardShoulder = Mathf.SmoothStep(0, 1, (Mathf.Abs(x) - 6) / 9);
            float yard = .025f + yardShoulder * (.12f + Mathf.PerlinNoise(x * .085f + 12, z * .075f) * 1.7f);
            float result = Mathf.Lerp(h, yard, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-38, EndZ, z)));
            if (z > -67 && z < -40)
                result *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, 1.5f, ForestCliffReveal.EdgeX(z) - x));
            return result;
        }

        static MeshCollider BuildGround(Transform root, string run, Material earth, Material road)
        {
            const int rows = 112;
            var vertices = new List<Vector3>();
            var uv = new List<Vector2>();
            var curveUV = new List<Vector2>();
            var collisionVertices = new List<Vector3>();
            var starts = new int[rows];
            var widths = new int[rows];
            var roadFaces = new List<int>(); var soilFaces = new List<int>(); var rutFaces = new List<int>();
            for (int row = 0; row < rows; row++)
            {
                float z = Mathf.Lerp(StartZ, EndZ, row / (float)(rows - 1)), c = Centre(z);
                float fringe = .25f * Mathf.Sin(z * 1.3f) + .15f * Mathf.Sin(z * 3.1f);
                float[] xs;
                if (row == rows - 1)
                {
                    // GroundPatch's first row is exactly 33 vertices at even x, not a sample of our sparse ribbon.
                    xs = new float[33];
                    for (int i = 0; i < xs.Length; i++) xs[i] = -32 + i * 2;
                    z = EndZ;
                }
                else
                {
                    float f = FootCentre(z);
                    xs = new[] { -32, c - 14, c - 6, c - HalfRoad + fringe,
                        c - WheelOffset - .4f, c - WheelOffset - HalfRut, c - WheelOffset, c - WheelOffset + HalfRut, c - WheelOffset + .4f, c,
                        c + WheelOffset - .4f, c + WheelOffset - HalfRut, c + WheelOffset, c + WheelOffset + HalfRut, c + WheelOffset + .4f,
                        c + HalfRoad + fringe, c + 6, c + 14, 32,
                        f - HalfFoot, f, f + HalfFoot }.Distinct().OrderBy(x => x).ToArray();
                }
                float edge = Mathf.Min(32, ForestCliffReveal.EdgeX(z));
                xs = xs.Where(x => x < edge).Concat(new[] { edge }).Distinct().OrderBy(x => x).ToArray();
                starts[row] = vertices.Count; widths[row] = xs.Length;
                foreach (float x in xs)
                {
                    var original = new Vector3(x, Height(x, z), z);
                    collisionVertices.Add(original);
                    float endFade = 1; // Adjacent forecourt now uses the same ground language.
                    var skin = original - Vector3.up * GroundRoadR1.RutDepth(x - c, z) * endFade;
                    if (z >= -38) skin.y = Mathf.Max(.008f, skin.y);
                    vertices.Add(skin);
                    uv.Add(new Vector2(x - c, z));
                    curveUV.Add(new Vector2(x - FootCentre(z), HalfRoad));
                }
            }
            for (int row = 0; row < rows - 1; row++)
            {
                int a = 0, b = 0;
                // Stitch unequal row counts without a T-junction or interpolation across unmatched seam vertices.
                while (a < widths[row] - 1 || b < widths[row + 1] - 1)
                {
                    int ia = starts[row] + a, ib = starts[row + 1] + b;
                    bool advanceA = b == widths[row + 1] - 1 ||
                        (a < widths[row] - 1 && vertices[ia + 1].x <= vertices[ib + 1].x);
                    int third = advanceA ? ia + 1 : ib + 1;
                    Vector3 midpoint = (vertices[ia] + vertices[ib] + vertices[third]) / 3;
                    float mainDistance = Mathf.Abs(midpoint.x - Centre(midpoint.z));
                    bool wheelTrack = Mathf.Abs(mainDistance - WheelOffset) <= HalfRut;
                    var faces = wheelTrack ? rutFaces : mainDistance <= HalfRoad || InFootCorridor(midpoint.x, midpoint.z) ? roadFaces : soilFaces;
                    faces.AddRange(new[] { ia, ib, third });
                    if (advanceA) a++; else b++;
                }
            }
            var mesh = new Mesh { name = "Forest road and undulating shoulders" };
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetUVs(1, curveUV);
            mesh.SetTriangles(soilFaces.Concat(roadFaces).Concat(rutFaces).ToArray(), 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var collider = MeshObject(root, run, mesh, new[] { road }, true);
            // The shallow sculpted skin does not alter the accepted walking/carrying collision surface.
            var collision = UnityEngine.Object.Instantiate(mesh); collision.name = "Preserved forest walking surface";
            collision.SetVertices(collisionVertices); collision.RecalculateNormals(); collision.RecalculateBounds();
            AssetDatabase.CreateAsset(collision, run + "/Preserved_forest_walking_surface.asset"); collider.sharedMesh = collision;
            return collider;
        }

        static void BuildPortalMargins(Transform root, string run, Material earth)
        {
            // Outside the apron/bench/tether/portal and existing baseline collision; no overlapping walk surface.
            for (int side = -1; side <= 1; side += 2)
            {
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                for (int row = 0; row < 20; row++)
                    for (int col = 0; col < 9; col++)
                    {
                        float x = side * Mathf.Lerp(8, 29, col / 8f), z = Mathf.Lerp(-108, StartZ, row / 19f);
                        v.Add(new Vector3(x, Mathf.Lerp(.012f, .0475f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-91, StartZ, z))), z)); uv.Add(new Vector2(999, z));
                        if (row == 19 || col == 8) continue;
                        int a = row * 9 + col;
                        tri.AddRange(side > 0 ? new[] { a, a + 9, a + 1, a + 1, a + 9, a + 10 } : new[] { a, a + 1, a + 9, a + 1, a + 10, a + 9 });
                    }
                var mesh = new Mesh { name = "Portal soil margin " + side };
                mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetUVs(1, v.Select(p => new Vector2(999, HalfRoad)).ToList()); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                MeshObject(root, run, mesh, new[] { earth }, false);
            }
        }

        static MeshCollider MeshObject(Transform parent, string run, Mesh mesh, Material[] materials, bool collision)
        {
            AssetDatabase.CreateAsset(mesh, run + "/" + mesh.name.Replace(' ', '_') + ".asset");
            var go = new GameObject(mesh.name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterials = materials;
            if (!collision) return null;
            var collider = go.AddComponent<MeshCollider>(); collider.sharedMesh = mesh;
            return collider;
        }

        static void BuildPlanting(Transform root, MeshCollider ground)
        {
            var rng = new System.Random(81026);
            var movingGrass = new List<Transform>();
            for (int i = 0; i < 56; i++)
            {
                float z = -106 + (float)rng.NextDouble() * 70;
                int side = i % 2 == 0 ? -1 : 1;
                float x = Centre(z) + side * (10 + (float)rng.NextDouble() * 15);
                // An east-facing opening from the bend reveals the edge/distant landscape; no claims about camera framing.
                if (side > 0 && z > -60 && z < -43) continue;
                if (x > ForestCliffReveal.EdgeX(z) - 1.5f || Mathf.Abs(x) > 30 || InFootCorridor(x, z, 1.5f)) continue;
                Prop(root, ground, i % 3 == 0 ? "Pine_2" : "Pine_1", x, z, 7 + (float)rng.NextDouble() * 8, i * 137.5f);
            }
            for (int i = 0; i < 155; i++)
            {
                float z = -106 + (float)rng.NextDouble() * 70;
                float side = i % 2 == 0 ? -1 : 1;
                float offset = 5.2f + (float)rng.NextDouble() * 16;
                float x = Centre(z) + side * offset;
                if (x > ForestCliffReveal.EdgeX(z) - 1.5f || Mathf.Abs(x) > 30 || (z < StartZ && Mathf.Abs(x) < 8) || InFootCorridor(x, z, .6f)) continue;
                // Keep the cliff opening low enough to read from the player camera.
                if (side > 0 && z > -60 && z < -43 && i % 4 == 0) continue;
                string model = i % 11 == 0 ? "Rock_Medium_1" : i % 4 == 0 ? "Bush_Common" : "Grass_Common_Short";
                float height = model.StartsWith("Rock") ? .6f + (float)rng.NextDouble() : model.StartsWith("Bush") ? .65f + (float)rng.NextDouble() * .55f : .22f + (float)rng.NextDouble() * .38f;
                var plant = Prop(root, ground, model, x, z, height, i * 71);
                if (model == "Grass_Common_Short") movingGrass.Add(plant);
            }
            // Keep visual rock tops below the existing plateau: protruding noncolliding boulders hid the actual drop.
            // The plateau collider remains authoritative; this does not create a walkable extension.
            for (int i = 0; i < 10; i++)
            {
                float z = -70 + i * 4;
                if (z > -67 && z < -40) continue; // The visible coastline wall now owns this opening.
                Prop(root, ground, "Rock_Medium_3", 40 + (i % 2), z, 19 + i % 3 * 2, i * 41, -(19 + i % 3 * 2) - .8f);
            }
            // Close background gaps with irregular groups, leaving the east reveal and both paths open.
            for (int cluster = 0; cluster < 6; cluster++)
                for (int member = 0; member < 3; member++)
                {
                    float z = -85 + cluster * 8 + member * 1.7f;
                    float x = -21 - (cluster % 2) * 3 + member * 1.9f;
                    Prop(root, ground, member == 1 ? "Pine_2" : "Pine_1", x, z, 9 + member * 2 + cluster % 3, cluster * 53 + member * 71);
                }
            // Own only new grass references; the existing landscape retains its audio and flock.
            var motionObject = new GameObject("Forest grass wind");
            motionObject.transform.SetParent(root, false);
            motionObject.SetActive(false);
            motionObject.AddComponent<DarkFantasy.FranksConveyor.FarmAmbientMotion>()
                .Configure(movingGrass.ToArray(), Array.Empty<Transform>());
            motionObject.SetActive(true);
        }

        static Transform Prop(Transform root, MeshCollider ground, string model, float x, float z, float height, float yaw, float? baseY = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Required<GameObject>(Nature + model + ".fbx"), root);
            go.name = "Forest " + model;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * go.transform.rotation;
            var rr = go.GetComponentsInChildren<Renderer>(true);
            if (rr.Length == 0) throw new InvalidOperationException("Model has no renderer: " + model);
            Bounds b = rr[0].bounds; foreach (var r in rr) b.Encapsulate(r.bounds);
            go.transform.localScale *= height / Mathf.Max(.001f, b.size.y);
            b = rr[0].bounds; foreach (var r in rr) b.Encapsulate(r.bounds);
            float y;
            if (baseY.HasValue) y = baseY.Value;
            else if (z < StartZ) y = .012f; // The portal margin is explicitly planar.
            else
            {
                // Query only this run's generated collider, never old ground, previous pass or analytic heights.
                if (!ground.Raycast(new Ray(new Vector3(x, 20, z), Vector3.down), out var hit, 40))
                    throw new InvalidOperationException("New forest ground has no planting surface at " + new Vector2(x, z));
                y = hit.point.y;
            }
            go.transform.position += new Vector3(x, y, z) - new Vector3(b.center.x, b.min.y, b.center.z);
            foreach (var r in rr) r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? null :
                Required<Material>(ExistingArt + "Prop_" + m.name.Replace('/', '_') + ".mat")).ToArray();
            foreach (var collider in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(collider);
            return go.transform;
        }

        static T Required<T>(string path) where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new InvalidOperationException("Missing required existing asset: " + path);
            return asset;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
