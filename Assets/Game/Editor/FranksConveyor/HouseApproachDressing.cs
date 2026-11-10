using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>Approved exterior dressing only. Existing floor, door, lights and gameplay remain authoritative.</summary>
    public static class HouseApproachDressing
    {
        public const string Revision = "house-approach-1.0";
        const string RootName = "House approach | studio dressing";
        const string Art = "Assets/Game/Art/HouseApproach";
        const string Architecture = "Assets/Game/Art/FranksFarmArchitecture/";
        const string Props = "Assets/AssetReview/q_fantasy-props-megakit/FBX_Exports/";
        static readonly string[] RequiredProps = { "Crate_Wooden", "Bucket_Wooden_1", "Axe_Bronze" };

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Approved House Approach")]
        public static void Apply()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || scene.isDirty)
                throw new InvalidOperationException("House dressing requires saved idle Edit Mode.");
            if (scene.path != FranksConveyorBuilder.ScenePath) throw new InvalidOperationException("Open FranksConveyor first.");
            var roots = scene.GetRootGameObjects();
            var house = roots.SingleOrDefault(g => g.name == "02 | Compact house shell");
            if (house == null || roots.Count(g => g.name == RootName) > 1) throw new InvalidOperationException("Expected unique house and dressing roots.");
            var door = house.GetComponentsInChildren<Transform>(true).SingleOrDefault(t => t.name == "Front door | locked at night");
            if (door == null || Vector3.Distance(door.position, new Vector3(0, 1.9f, 0)) > .1f)
                throw new InvalidOperationException("Door contract changed; inspect before dressing.");
            foreach (var prop in RequiredProps)
                foreach (var renderer in Required<GameObject>(Props + prop + ".fbx").GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (material != null) Required<Material>("Assets/Game/Art/FranksConveyor/Prop_" + material.name.Replace('/', '_') + ".mat");
            var woodSource = Required<Material>(Architecture + "Old_oak.mat");
            var stoneSource = Required<Material>(Architecture + "Weathered_limestone.mat");
            var plasterSource = Required<Material>(Architecture + "Aged_lime_plaster.mat");
            var iron = Required<Material>(Architecture + "Black_iron.mat");
            Folder(Art); Folder(Art + "/Backups");
            string backup = AssetDatabase.GenerateUniqueAssetPath(Art + "/Backups/Before_house_dressing.unity");
            if (!EditorSceneManager.SaveScene(scene, backup, true)) throw new IOException("Backup failed.");
            string run = Art + "/Pass_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff"); Folder(run);
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Approved house exterior dressing");
            try
            {
                var previous = roots.SingleOrDefault(g => g.name == RootName);
                var owned = new GameObject(RootName + " (building)");
                Undo.RegisterCreatedObjectUndo(owned, "House dressing");
                var root = owned.transform;
                var wood = WornCopy(woodSource, run, "Worn porch oak", .91f);
                var stone = WornCopy(stoneSource, run, "Worn porch masonry", .94f);
                var plaster = WornCopy(plasterSource, run, "Weathered front plaster", .93f);
                int remapped = 0;
                foreach (var renderer in house.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.transform == door || renderer.bounds.center.z > .5f) continue;
                    string n = renderer.gameObject.name;
                    Material replacement = (n == "Front facade pier" || n.EndsWith("gable infill")) ? plaster :
                        n.StartsWith("Porch ") || n == "Window jamb" || n == "Window head and sill" || n == "Open oak shutter" ? wood :
                        n == "Front stair" || n == "Porch footing" || n == "Stone plinth" ? stone : null;
                    if (replacement == null) continue;
                    // Footings remain stone, even though they share the porch naming prefix.
                    if (n == "Porch footing") replacement = stone;
                    Undo.RecordObject(renderer, "Local exterior material"); renderer.sharedMaterial = replacement; remapped++;
                }
                foreach (float x in new[] { -2.5f, 2.5f })
                {
                    Box(root, "Porch iron foot band", new Vector3(x, .56f, -4.15f), new Vector3(.38f, .32f, .045f), iron);
                    Box(root, "Porch iron joint plate", new Vector3(x, 2.76f, -4.16f), new Vector3(.38f, .36f, .045f), iron);
                    foreach (float dx in new[] { -.11f, .11f }) foreach (float y in new[] { .47f, .65f, 2.66f, 2.86f })
                        Box(root, "Broad forged pin", new Vector3(x + dx, y, -4.19f), Vector3.one * .065f, iron);
                }
                Prop(root, "Crate_Wooden", new Vector3(-3.55f, Floor(-3.55f, -1.9f), -1.9f), .86f, -8, run);
                Prop(root, "Crate_Wooden", new Vector3(-3.55f, Floor(-3.55f, -1.9f) + .86f, -1.9f), .68f, 5, run);
                Prop(root, "Bucket_Wooden_1", new Vector3(3.6f, Floor(3.6f, -2), -2), .5f, 20, run);
                float ground = Floor(-8.8f, -1.6f);
                // Simple low-poly cut wood keeps the approved silhouette without another asset generation.
                Cylinder(root, "Chopping block", new Vector3(-8.8f, ground + .39f, -1.6f), new Vector3(.7f, .39f, .7f), wood);
                Prop(root, "Axe_Bronze", new Vector3(-8.8f, ground + .62f, -1.6f), .66f, -35, run);
                for (int row = 0; row < 3; row++) for (int col = 0; col < 4 - row; col++)
                {
                    var log = Cylinder(root, "Split firewood", new Vector3(-7.5f + col * .26f + row * .13f, ground + .14f + row * .24f, -1.25f), new Vector3(.25f, .42f, .25f), wood);
                    log.transform.rotation = Quaternion.Euler(90, 0, 0);
                }
                Beam(root, "Rake shaft", new Vector3(-4.6f, Floor(-4.6f, -1.5f), -2), new Vector3(-4.1f, 2.25f, -.53f), .065f, wood);
                Beam(root, "Rake head", new Vector3(-4.98f, .15f, -2), new Vector3(-4.2f, .15f, -2), .08f, wood);
                for (int i = 0; i < 6; i++) Beam(root, "Rake tine", new Vector3(-4.95f + i * .14f, .15f, -2), new Vector3(-4.95f + i * .14f, .08f, -2.32f), .035f, iron);
                var damp = new Material(stoneSource) { name = "Damp trodden earth" };
                damp.SetColor("_BaseColor", new Color(.13f, .14f, .13f)); damp.SetFloat("_Smoothness", .14f);
                AssetDatabase.CreateAsset(damp, run + "/Damp_earth.mat");
                foreach (var p in new[] { new Vector3(-2.8f, 0, -7), new Vector3(2.7f, 0, -10), new Vector3(-1.8f, 0, -15) })
                    GroundPatch(root, p, damp, run);
                if (previous != null) Undo.DestroyObjectImmediate(previous);
                owned.name = RootName;
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Scene save failed.");
                File.WriteAllText(run + "/handoff.txt", Revision + "\nBackup: " + backup + "\nRemapped front renderers: " + remapped +
                    "\nNo floor/door/quest/light/collider changes. Props and damp patches are visual only. Inspect 224p, prop contacts, door interaction and night escape; no visual PASS claimed.\n");
                Undo.CollapseUndoOperations(undo);
                Debug.Log("[DarkFantasy] " + Revision + " saved; " + root.childCount + " exterior objects, " + remapped + " local material assignments.");
            }
            catch { Undo.RevertAllDownToGroup(undo); throw; }
        }

        static float Floor(float x, float z)
        {
            var hits = Physics.RaycastAll(new Vector3(x, 8, z), Vector3.down, 12, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.gameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene() &&
                    h.collider.GetComponentInParent<CharacterController>() == null && h.normal.y > .8f && h.point.y < .65f)
                .OrderByDescending(h => h.point.y).ToArray();
            if (hits.Length == 0) throw new InvalidOperationException("No exterior floor at " + x + "," + z);
            return hits[0].point.y;
        }
        static Material WornCopy(Material source, string run, string name, float value)
        {
            var mat = new Material(source) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", mat.GetColor("_BaseColor") * new Color(value, value, value, 1));
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .035f);
            if (mat.HasProperty("_BaseMap") && source.GetTexture("_BaseMap") != null)
            {
                // Copy through the GPU because source imports need not be CPU readable.
                var rt = RenderTexture.GetTemporary(256, 256, 0, RenderTextureFormat.ARGB32);
                var previous = RenderTexture.active;
                Texture2D texture = null;
                try
                {
                    Graphics.Blit(source.GetTexture("_BaseMap"), rt); RenderTexture.active = rt;
                    texture = new Texture2D(256, 256, TextureFormat.RGBA32, true) { name = name + " surface", wrapMode = TextureWrapMode.Repeat };
                    texture.ReadPixels(new Rect(0, 0, 256, 256), 0, 0);
                    var pixels = texture.GetPixels();
                    for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
                    {
                        float patches = Mathf.PerlinNoise(x * .028f + 17, y * .016f + 5);
                        float streaks = Mathf.PerlinNoise(x * .08f + 4, y * .009f + 22);
                        float wear = Mathf.Lerp(.73f, 1.06f, Mathf.Clamp01(patches * .7f + streaks * .3f));
                        var c = pixels[y * 256 + x]; pixels[y * 256 + x] = new Color(c.r * wear, c.g * wear, c.b * wear, c.a);
                    }
                    texture.SetPixels(pixels); texture.Apply();
                    AssetDatabase.CreateAsset(texture, run + "/" + name.Replace(' ', '_') + "_surface.asset");
                    mat.SetTexture("_BaseMap", texture);
                }
                finally { RenderTexture.active = previous; RenderTexture.ReleaseTemporary(rt); }
            }
            AssetDatabase.CreateAsset(mat, run + "/" + name.Replace(' ', '_') + ".mat"); return mat;
        }
        static GameObject Box(Transform root, string name, Vector3 p, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube); go.name = name; go.transform.SetParent(root); go.transform.position = p; go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<Renderer>().sharedMaterial = mat; return go;
        }
        static GameObject Cylinder(Transform root, string name, Vector3 p, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); go.name = name; go.transform.SetParent(root); go.transform.position = p; go.transform.localScale = size;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>()); go.GetComponent<Renderer>().sharedMaterial = mat; return go;
        }
        static void Beam(Transform root, string name, Vector3 a, Vector3 b, float width, Material mat)
        {
            var go = Box(root, name, (a + b) / 2, new Vector3(width, Vector3.Distance(a, b), width), mat); go.transform.rotation = Quaternion.FromToRotation(Vector3.up, b - a);
        }
        static void Prop(Transform root, string name, Vector3 bottom, float height, float yaw, string run)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Required<GameObject>(Props + name + ".fbx"), root);
            go.transform.rotation = Quaternion.Euler(0, yaw, 0) * go.transform.rotation;
            var rr = go.GetComponentsInChildren<Renderer>(true); if (rr.Length == 0) throw new InvalidOperationException("No prop renderer: " + name);
            Bounds bounds = rr[0].bounds; foreach (var r in rr) bounds.Encapsulate(r.bounds);
            go.transform.localScale *= height / Mathf.Max(.001f, bounds.size.y);
            bounds = rr[0].bounds; foreach (var r in rr) bounds.Encapsulate(r.bounds);
            go.transform.position += bottom - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            foreach (var r in rr) r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? null : Required<Material>("Assets/Game/Art/FranksConveyor/Prop_" + m.name.Replace('/', '_') + ".mat")).ToArray();
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
        }
        static void GroundPatch(Transform root, Vector3 p, Material mat, string run)
        {
            var vertices = new Vector3[13]; vertices[0] = new Vector3(p.x, Floor(p.x, p.z) + .012f, p.z);
            var tri = new int[36];
            for (int i = 0; i < 12; i++)
            {
                float angle = i * Mathf.PI / 6, radius = .65f + .12f * Mathf.Sin(i * 7.3f);
                float x = p.x + Mathf.Cos(angle) * radius, z = p.z + Mathf.Sin(angle) * radius * 1.8f;
                vertices[i + 1] = new Vector3(x, Floor(x, z) + .012f, z);
                tri[i * 3] = 0; tri[i * 3 + 1] = (i + 1) % 12 + 1; tri[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "Damp hollow " + p.z }; mesh.vertices = vertices; mesh.triangles = tri; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, run + "/Damp_" + p.z + ".asset");
            var go = new GameObject(mesh.name); go.transform.SetParent(root); go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        }
        static T Required<T>(string path) where T : UnityEngine.Object
        { var asset = AssetDatabase.LoadAssetAtPath<T>(path); if (asset == null) throw new InvalidOperationException("Missing " + path); return asset; }
        static void Folder(string path)
        { if (AssetDatabase.IsValidFolder(path)) return; string parent = Path.GetDirectoryName(path).Replace('\\', '/'); Folder(parent); AssetDatabase.CreateFolder(parent, Path.GetFileName(path)); }
    }
}
