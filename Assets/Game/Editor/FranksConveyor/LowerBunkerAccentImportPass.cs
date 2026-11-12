using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class LowerBunkerAccentImportPass
    {
        private const string AssetsRoot = "Assets/Game/Art/LowerBunkerAccents";
        private const string Generated = AssetsRoot + "/Generated";
        private const string Output = "output/franks-lower-accents";
        private const string InstallName = "Lower bunker | imported accent review";
        private static readonly string[] Names = { "Door", "Console", "Cage", "Shutter", "Desk", "Supervisor" };

        [MenuItem("Dark Fantasy/Franks Conveyor/Import lower bunker accents")]
        public static void ImportAll()
        {
            RequireEditMode();
            if (!AssetDatabase.IsValidFolder(AssetsRoot)) throw new DirectoryNotFoundException(AssetsRoot);
            EnsureFolder(AssetsRoot, "Generated");
            var report = new List<string> { "Native accent import; Y up, base-center pivot, source UV atlas, static supervisor." };
            try
            {
                foreach (string name in Names)
                {
                    string dir = AssetsRoot + "/Source/" + name;
                    string modelPath = dir + "/" + name + ".fbx";
                    if (!File.Exists(modelPath)) { report.Add(name + ": waiting for source"); continue; }
                    try { ImportOne(name, modelPath, FindAtlas(dir, name), report); }
                    catch (Exception error) { report.Add(name + ": FAILED " + error.Message); Debug.LogException(error); }
                }
                AssetDatabase.SaveAssets();
            }
            finally { Write("import.txt", report); }
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Preview lower bunker accents")]
        public static void PreviewAll()
        {
            RequireEditMode();
            Directory.CreateDirectory(Output);
            foreach (string name in Names)
            {
                var prefab = LoadPrefab(name);
                if (!prefab) continue;
                RenderPreview(prefab, name + "-front", new Vector3(.72f,.46f,1.5f));
                RenderPreview(prefab, name + "-rear", new Vector3(-.72f,.44f,-1.5f));
                if (name == "Cage")
                    foreach (var angle in new[] { 0, 90, 180, 270 })
                        RenderPreview(prefab, "Cage-open-" + angle, Quaternion.Euler(0,angle,0) * new Vector3(0,.05f,1.8f));
            }
            Debug.Log("[DarkFantasy] Lower bunker asset preview renders saved to " + Output + ".");
        }

        [MenuItem("Dark Fantasy/Franks Conveyor/Place verified lower bunker accents")]
        public static void Place()
        {
            RequireEditMode();
            var scene = SceneManager.GetActiveScene();
            if (scene.name != "FranksConveyor" || scene.isDirty || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Open the saved FranksConveyor scene.");
            var objects = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<Transform>(true)).ToArray();
            if (objects.Any(t => t.name == InstallName)) { Debug.Log("[DarkFantasy] Lower bunker accent review already placed."); return; }
            Transform Existing(string name) => objects.Single(t => t.name == name);
            var bunker = Existing("Lower bunker | north bypass and south shift");
            var stand = Existing("Inspection shallow stand");
            var cageAnchor = Existing("Bunker | enclosed cargo shell on existing carriage");
            var desk = Existing("Observer desk silhouette");
            var supervisor = Existing("Observer | inaccessible silhouette placeholder");
            var assets = Names.ToDictionary(name => name, name => LoadPrefab(name));
            foreach (var pair in assets.Where(pair => !pair.Value))
                throw new InvalidOperationException("Import " + pair.Key + " before placement.");

            var cageMesh = assets["Cage"].GetComponent<MeshFilter>().sharedMesh;
            var aperture = Apertures(cageMesh);
            int angle = Enumerable.Range(0, 4).OrderByDescending(i => aperture[i]).First();
            if (aperture[angle] < .82f)
                throw new InvalidOperationException("Cage aperture appears filled. See import.txt and Cage-open previews. No scene edits made.");
            // The imported front is rotated to the booth side (+Z), with the existing cargo pivot unchanged.
            float cageYaw = -angle * 90;
            if (!TryOpeningEnvelope(cageMesh, angle, out var opening))
                throw new InvalidOperationException("Cage aperture is not wide and tall enough for the existing closed shutter.");
            Directory.CreateDirectory(Output);
            string backup = Output + "/before-placement-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff") + ".unity";
            File.Copy(scene.path, backup);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Place lower bunker accent art");
            try
            {
                var report = new List<string> { "Static visual candidates. Existing controls, collisions, routing and story remain authoritative." };
                var review = Group(InstallName, bunker);
                var consoleBounds = stand.GetComponent<Renderer>().bounds;
                var console = PlaceAt(assets["Console"], review, "Inspect console | visual body", Bottom(consoleBounds), new Vector3(2.04f,1.02f,.52f), 0, report);
                FitConsoleControls(console.transform, consoleBounds, report);
                HideVisual(stand);

                var deskBounds = desk.GetComponent<Renderer>().bounds;
                PlaceAt(assets["Desk"], review, "Steward desk | behind sealed glass", Bottom(deskBounds), new Vector3(2.94f,1.08f,.94f), 180, report);
                HideVisual(desk);
                var supervisorBounds = supervisor.GetComponent<Renderer>().bounds;
                PlaceAt(assets["Supervisor"], review, "Supervisor | static A-pose behind glass", Bottom(supervisorBounds), new Vector3(.70f,1.81f,.57f), 180, report);
                HideVisual(supervisor);

                var cageVisual = Group("Cage art | moving with original carriage", cageAnchor);
                Vector3 cageSize = new Vector3(3.32f,2.785f,3.30f);
                if (angle % 2 != 0) cageSize = new Vector3(cageSize.z,cageSize.y,cageSize.x);
                PlaceAt(assets["Cage"], cageVisual, "Opaque cage | verified front aperture", cageAnchor.position, cageSize, cageAnchor.eulerAngles.y + cageYaw, report);
                var shutter = Group("Cage shutter | closed pose pivot", cageVisual);
                shutter.localPosition = new Vector3(0,.135f,1.66f);
                PlaceAt(assets["Shutter"], shutter, "Independent shutter visual", shutter.position, new Vector3(3.22f,2.52f,.16f), cageAnchor.eulerAngles.y, report);
                foreach (Transform child in cageAnchor)
                {
                    if (child == cageVisual) continue;
                    if (child.name.StartsWith("Opaque cargo ", StringComparison.Ordinal) || child.name == "Recessed cargo rune" ||
                        (child.name == "Closed cargo shutter" && child.localPosition.z > 0))
                        HideVisual(child);
                }
                report.Add($"Cage front samples clear={aperture[angle]:P0}; accepted normalized rectangle={opening}. Rear placeholder shutter retained to prevent unintended sightlines.");
                PlaceDoor(assets["Door"], bunker, review, report);

                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Unable to save the lower bunker accent placement.");
                Undo.CollapseUndoOperations(undo);
                Write("placement.txt", report);
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        private static void ImportOne(string name, string modelPath, string atlasPath, List<string> report)
        {
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(atlasPath, ImportAssetOptions.ForceSynchronousImport);
            var modelImporter = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            var textureImporter = AssetImporter.GetAtPath(atlasPath) as TextureImporter;
            if (!modelImporter || !textureImporter) throw new InvalidOperationException("Missing FBX or atlas importer.");
            if (!modelImporter.isReadable || modelImporter.importAnimation || modelImporter.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                modelImporter.isReadable = true;
                modelImporter.importAnimation = false;
                modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
                modelImporter.SaveAndReimport();
            }
            if (textureImporter.maxTextureSize != 512 || textureImporter.filterMode != FilterMode.Point || !textureImporter.sRGBTexture ||
                textureImporter.textureCompression != TextureImporterCompression.Uncompressed)
            {
                textureImporter.maxTextureSize = 512;
                textureImporter.filterMode = FilterMode.Point;
                textureImporter.sRGBTexture = true;
                textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
                textureImporter.SaveAndReimport();
            }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>(atlasPath);
            if (!model || !atlas) throw new InvalidOperationException("Could not load model/atlas.");
            var mesh = Flatten(model, name, out var sourceBounds);
            string meshPath = Generated + "/" + name + ".asset";
            var prior = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (prior)
            {
                EditorUtility.CopySerialized(mesh, prior);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(prior);
                mesh = prior;
            }
            else AssetDatabase.CreateAsset(mesh, meshPath);

            var root = new GameObject(name);
            try
            {
                root.AddComponent<MeshFilter>().sharedMesh = mesh;
                root.AddComponent<MeshRenderer>().sharedMaterial = SaveMaterial(name, atlas);
                if (!PrefabUtility.SaveAsPrefabAsset(root, Generated + "/" + name + ".prefab"))
                    throw new IOException("Unable to save " + name + " prefab.");
            }
            finally { Object.DestroyImmediate(root); }
            report.Add($"{name}: bounds min={sourceBounds.min:F3}, max={sourceBounds.max:F3}, bottom-centered size={mesh.bounds.size:F3}, triangles={mesh.GetIndexCount(0)/3}, atlas={atlas.width}×{atlas.height}");
            if (name == "Cage")
            {
                var aperture = Apertures(mesh);
                report.Add("Cage front aperture clear samples (+Z,+X,-Z,-X): " + string.Join(", ", aperture.Select(n => n.ToString("P0"))));
                if (aperture.Max() < .82f)
                    report.Add("CAGE BLOCKED FOR PLACEMENT: central opening did not survive import; inspect and regenerate or repair separately.");
            }
        }

        private static Mesh Flatten(GameObject model, string name, out Bounds sourceBounds)
        {
            var instance = Object.Instantiate(model);
            var temporary = new List<Mesh>();
            var inputs = new List<CombineInstance>();
            void Add(Mesh mesh, Matrix4x4 matrix)
            {
                if (!mesh) return;
                for (int slot = 0; slot < mesh.subMeshCount; slot++)
                    if (mesh.GetTopology(slot) == MeshTopology.Triangles)
                        inputs.Add(new CombineInstance { mesh = mesh, subMeshIndex = slot, transform = matrix });
            }
            try
            {
                foreach (var filter in instance.GetComponentsInChildren<MeshFilter>(true))
                    Add(filter.sharedMesh, filter.transform.localToWorldMatrix);
                foreach (var skin in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var pose = new Mesh();
                    temporary.Add(pose);
                    skin.BakeMesh(pose, false);
                    Add(pose, skin.transform.localToWorldMatrix);
                }
                if (inputs.Count == 0) throw new InvalidOperationException("No triangular mesh.");
                var result = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                result.CombineMeshes(inputs.ToArray(), true, true);
                result.RecalculateBounds();
                sourceBounds = result.bounds;
                var vertices = result.vertices;
                if (result.uv.Length != vertices.Length || vertices.Length < 3)
                { Object.DestroyImmediate(result); throw new InvalidOperationException("Mesh has no complete UV0 atlas."); }
                var bottom = Bottom(sourceBounds);
                for (int i = 0; i < vertices.Length; i++) vertices[i] -= bottom;
                result.vertices = vertices;
                if (result.normals.Length != vertices.Length) result.RecalculateNormals();
                result.RecalculateBounds();
                return result;
            }
            finally
            {
                Object.DestroyImmediate(instance);
                foreach (var mesh in temporary) Object.DestroyImmediate(mesh);
            }
        }

        private static Material SaveMaterial(string name, Texture2D atlas)
        {
            string path = Generated + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) throw new InvalidOperationException("URP/Lit not found.");
            if (!material) { material = new Material(shader) { name = name + " matte atlas" }; AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.SetTexture("_BaseMap", atlas);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", .08f);
            material.SetFloat("_SpecularHighlights", 0);
            material.SetFloat("_EnvironmentReflections", 0);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static string FindAtlas(string dir, string name)
        {
            foreach (string candidate in new[] { name + "_base_color.png", "base_color.png", "albedo.png" })
                if (File.Exists(dir + "/" + candidate)) return dir + "/" + candidate;
            var matches = Directory.GetFiles(dir, "*.png").Where(path => Path.GetFileName(path).IndexOf("base_color", StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            if (matches.Length != 1) throw new IOException("Expected one base-color PNG beside " + name + ".fbx");
            return matches[0].Replace('\\','/');
        }

        private static float[] Apertures(Mesh cage)
        {
            var vertices = cage.vertices;
            var indices = cage.GetTriangles(0);
            var results = new float[4];
            for (int angle = 0; angle < results.Length; angle++)
            {
                int clear = 0;
                for (int y = 0; y < 7; y++)
                for (int x = 0; x < 9; x++)
                    if (ClearRay(cage.bounds, vertices, indices, angle, Mathf.Lerp(-.28f,.28f,x/8f), Mathf.Lerp(.25f,.72f,y/6f))) clear++;
                results[angle] = clear / 63f;
            }
            return results;
        }

        private static bool TryOpeningEnvelope(Mesh cage, int angle, out Rect opening)
        {
            var vertices = cage.vertices;
            var indices = cage.GetTriangles(0);
            opening = new Rect(-.26f,.27f,.52f,.42f);
            // Probe the sides and diagonal corners as well as the center; a few crack pixels do not count.
            for (int y = 0; y <= 4; y++)
            for (int x = 0; x <= 6; x++)
                if (!ClearRay(cage.bounds, vertices, indices, angle, Mathf.Lerp(opening.xMin,opening.xMax,x/6f),
                        Mathf.Lerp(opening.yMin,opening.yMax,y/4f))) return false;
            return true;
        }

        private static bool ClearRay(Bounds bounds, Vector3[] vertices, int[] indices, int side, float x, float y)
        {
            Vector3 forward = Quaternion.Euler(0,side*90,0) * Vector3.forward;
            Vector3 right = Quaternion.Euler(0,side*90,0) * Vector3.right;
            float width = side % 2 == 0 ? bounds.size.x : bounds.size.z;
            float depth = side % 2 == 0 ? bounds.size.z : bounds.size.x;
            var start = bounds.center + forward * (depth*.5f + .02f) + right * (x*width);
            start.y = bounds.min.y + bounds.size.y * y;
            for (int i = 0; i < indices.Length; i += 3)
            {
                var a = vertices[indices[i]];
                var u = vertices[indices[i+1]]-a; var v = vertices[indices[i+2]]-a;
                var p = Vector3.Cross(-forward,v); float det = Vector3.Dot(u,p);
                if (Mathf.Abs(det) < .0000001f) continue;
                float inverse = 1/det;
                var t = start-a; float baryA = Vector3.Dot(t,p)*inverse;
                if (baryA < 0 || baryA > 1) continue;
                var q = Vector3.Cross(t,u); float baryB = Vector3.Dot(-forward,q)*inverse;
                if (baryB < 0 || baryA + baryB > 1) continue;
                float distance = Vector3.Dot(v,q)*inverse;
                if (distance >= 0 && distance < depth*.53f+.02f) return false;
            }
            return true;
        }

        private static void RenderPreview(GameObject prefab, string label, Vector3 direction)
        {
            var preview = new PreviewRenderUtility();
            try
            {
                var instance = Object.Instantiate(prefab);
                preview.AddSingleGO(instance);
                Bounds bounds = instance.GetComponent<Renderer>().bounds;
                preview.lights[0].intensity = 1.4f;
                preview.lights[0].transform.rotation = Quaternion.Euler(35,35,0);
                preview.lights[1].intensity = .65f;
                preview.ambientColor = new Color(.33f,.33f,.37f);
                preview.camera.transform.position = bounds.center + direction.normalized * (bounds.size.magnitude * 1.75f);
                preview.camera.transform.LookAt(bounds.center);
                preview.camera.nearClipPlane = Mathf.Max(.001f, bounds.size.magnitude * .01f);
                preview.camera.farClipPlane = Mathf.Max(10, bounds.size.magnitude * 10);
                preview.camera.fieldOfView = 40;
                preview.camera.clearFlags = CameraClearFlags.Color;
                preview.camera.backgroundColor = new Color(.18f,.19f,.22f);
                preview.BeginStaticPreview(new Rect(0,0,840,680));
                preview.Render(true);
                var image = preview.EndStaticPreview();
                try { File.WriteAllBytes(Output + "/" + label + ".png", image.EncodeToPNG()); }
                finally { Object.DestroyImmediate(image); }
            }
            finally { preview.Cleanup(); }
        }

        private static GameObject PlaceAt(GameObject prefab, Transform parent, string label, Vector3 bottom, Vector3 size, float yaw, List<string> report)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            Undo.RegisterCreatedObjectUndo(instance, "Place " + label);
            instance.name = label;
            var meshSize = prefab.GetComponent<MeshFilter>().sharedMesh.bounds.size;
            if (meshSize.x < .0001f || meshSize.y < .0001f || meshSize.z < .0001f)
                throw new InvalidOperationException("Degenerate source bounds: " + prefab.name);
            instance.transform.SetPositionAndRotation(bottom, Quaternion.Euler(0,yaw,0));
            instance.transform.localScale = new Vector3(size.x/meshSize.x,size.y/meshSize.y,size.z/meshSize.z);
            report.Add($"{label}: bottom={bottom:F2}, target size={size:F2}, yaw={yaw:F0}");
            return instance;
        }

        private static void FitConsoleControls(Transform console, Bounds originalStand, List<string> report)
        {
            var iron = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Black_iron.mat");
            var brass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Art/FranksFarmArchitecture/Brass.mat");
            if (!iron || !brass) throw new InvalidOperationException("Expected existing iron and brass console materials.");
            var group = Group("Console hardware | independent visual pivots", console.parent);
            group.position = new Vector3(originalStand.center.x, originalStand.min.y + .89f, originalStand.center.z);
            group.rotation = console.rotation;
            for (int i = 0; i < 3; i++)
            {
                var pivot = Group("Lever " + (i+1) + " pivot", group);
                pivot.localPosition = new Vector3((i-1)*.40f,0,0);
                pivot.localRotation = Quaternion.Euler(-18,0,0);
                Hardware(pivot,"Lever rod",PrimitiveType.Cube,new Vector3(0,.14f,0),new Vector3(.046f,.30f,.046f),iron);
                Hardware(pivot,"Lever grip",PrimitiveType.Cube,new Vector3(0,.29f,0),new Vector3(.14f,.06f,.08f),brass);
            }
            Hardware(group,"Inspection button",PrimitiveType.Cylinder,new Vector3(.72f,.014f,.06f),new Vector3(.14f,.035f,.14f),brass);
            report.Add("Three independent visual levers and one button; no interaction or collider was added.");
        }

        private static void Hardware(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var go = GameObject.CreatePrimitive(type);
            Undo.RegisterCreatedObjectUndo(go, "Add decorative console hardware");
            go.name = name;
            go.transform.SetParent(parent,false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static void PlaceDoor(GameObject asset, Transform bunker, Transform review, List<string> report)
        {
            var anchor = bunker.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Accent anchor | stowed door leaf");
            if (!anchor) { report.Add("Door leaf retained as reusable prefab/preview. No verified stowed-leaf anchor; traversable openings unchanged."); return; }
            PlaceAt(asset,review,"Stone door leaf | stowed visual candidate",anchor.position,new Vector3(1.88f,2.82f,.23f),anchor.eulerAngles.y,report);
        }

        private static void HideVisual(Transform transform)
        {
            var renderer = transform.GetComponent<Renderer>();
            if (!renderer) return;
            Undo.RecordObject(renderer,"Hide replaced accent renderer");
            renderer.enabled = false;
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent,false);
            return go.transform;
        }

        private static Vector3 Bottom(Bounds bounds) => new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
        private static GameObject LoadPrefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Generated + "/" + name + ".prefab");
        private static void EnsureFolder(string parent, string child)
        { if (!AssetDatabase.IsValidFolder(parent + "/" + child)) AssetDatabase.CreateFolder(parent,child); }
        private static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                throw new InvalidOperationException("Use stable Edit Mode.");
        }
        private static void Write(string name, IEnumerable<string> report)
        { Directory.CreateDirectory(Output); File.WriteAllLines(Output + "/" + name,report); }
    }
}
