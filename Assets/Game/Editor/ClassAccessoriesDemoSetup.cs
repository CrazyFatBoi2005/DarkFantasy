using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Wardrobe;
using DarkFantasy.WardrobeDemo;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Authored fitting study; deliberately does not alter the default player outfit.</summary>
    public static class ClassAccessoriesDemoSetup
    {
        public const string ArtFolder = "Assets/Game/Art/ClassAccessories";
        public const string ItemsFolder = ArtFolder + "/Items";
        public const string ScenePath = "Assets/Game/Scenes/Tests/ClassAccessoriesDemo.unity";
        public static readonly string[] ItemNames = { "MageHat", "StrongmanBootLeft", "StrongmanBoot", "RogueBelt" };
        public static readonly string[] SlotIds = { "head", "left-foot", "right-foot", "waist" };
        static readonly HumanBodyBones[] SlotBones = { HumanBodyBones.Head, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.Hips };
        static readonly Vector2 BeltHoleRadii = new Vector2(.295f, .315f);
        // Blender's cut centre (0,.06,0) becomes Unity (0,0,-.06).
        static readonly Vector3 BeltHoleCenter = new Vector3(0, 0, -.06f);

        [MenuItem("Dark Fantasy/Wardrobe/Build Class Accessories Fitting Demo")]
        public static void BuildDemo()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before rebuilding the fitting scene.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildBatch();
        }
        [MenuItem("Dark Fantasy/Wardrobe/Open Class Accessories Fitting Demo")]
        public static void OpenDemo()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
        public static void BuildBatch()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before rebuilding the fitting scene.");
            Directory.CreateDirectory(ItemsFolder); AssetDatabase.Refresh();
            ConfigureImports();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var actor = new GameObject("Native accessory fitting stand");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(GloomSproutSetup.BasePath));
            model.transform.SetParent(actor.transform, false);
            var animator = model.GetComponent<Animator>();
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            var metrics = RigMetrics.Measure(animator, skin);
            var wardrobe = actor.AddComponent<CharacterWardrobe>(); wardrobe.ModelRoot = model.transform;
            for (int i = 0; i < SlotIds.Length; i++) CreateSocket(animator, SlotIds[i], SlotBones[i], metrics);
            var head = WeightedBounds(skin, animator, HumanBodyBones.Head);
            float beltY = animator.GetBoneTransform(HumanBodyBones.Hips).position.y + metrics.Height * .07f;
            var trunk = TrunkSection(skin, animator, beltY, metrics.Height * .015f);
            var items = new WardrobeItem[4];
            for (int i = 0; i < items.Length; i++)
            {
                string materialName = ItemNames[i] == "StrongmanBootLeft" ? "StrongmanBoot" : ItemNames[i];
                var prefab = BuildPrefab(ItemNames[i], MakeMaterial(materialName));
                var bounds = LocalBounds(prefab);
                var socket = model.GetComponentsInChildren<WardrobeSocket>().Single(s => s.SlotId == SlotIds[i]).transform;
                Vector3 scale, target;
                Quaternion rotation = Quaternion.identity;
                if (i == 0)
                {
                    float uniform = Mathf.Max(head.size.x * 1.35f / bounds.size.x, head.size.z * 1.2f / bounds.size.z);
                    scale = Vector3.one * uniform;
                    target = new Vector3(head.center.x, head.max.y - head.size.y * .20f - bounds.min.y * uniform, head.center.z - bounds.center.z * uniform);
                }
                else if (i < 3)
                {
                    bool isLeft = i == 1;
                    var ankle = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                    rotation = FootFrame(animator, isLeft) * Quaternion.FromToRotation(BootForward(prefab), Vector3.forward);
                    var footPoints = WeightedPoints(skin, animator,
                        isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot,
                        isLeft ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                    var local = footPoints.Select(p => Quaternion.Inverse(rotation) * (p - ankle.position)).ToArray();
                    var foot = new Bounds(local[0], Vector3.zero);
                    foreach (var p in local) foot.Encapsulate(p);
                    var cuff = BootCuffCenter(prefab);
                    // Centre the shaft on the ankle; size heel and toe room around that axis independently.
                    const float margin = .008f;
                    scale = new Vector3(
                        Mathf.Max((foot.max.x + margin) / (bounds.max.x - cuff.x),
                            (-foot.min.x + margin) / (cuff.x - bounds.min.x)) * 1.22f,
                        Mathf.Max(foot.size.y * 1.65f, metrics.Height * .135f) / bounds.size.y,
                        Mathf.Max((foot.max.z + margin) / (bounds.max.z - cuff.z),
                            (-foot.min.z + margin) / (cuff.z - bounds.min.z)) * 1.12f);
                    var offset = new Vector3(-cuff.x * scale.x,
                        foot.min.y - .012f - bounds.min.y * scale.y, -cuff.z * scale.z);
                    target = ankle.position + rotation * offset;
                }
                else
                {
                    // Cover the entire tunic section with the actual open ellipse, not its outer renderer bounds.
                    float rx = trunk.size.x * .5f + .006f, rz = trunk.size.z * .5f + .006f;
                    float factor = TrunkEllipseFactor(skin, animator, beltY, metrics.Height * .015f, trunk.center, rx, rz);
                    rx *= factor; rz *= factor;
                    scale = new Vector3(rx / BeltHoleRadii.x, metrics.Height * .065f / bounds.size.y, rz / BeltHoleRadii.y);
                    target = new Vector3(trunk.center.x, beltY, trunk.center.z) - Vector3.Scale(BeltHoleCenter, scale);
                }
                if (i == 3) prefab = ConformBelt(prefab, skin, animator, beltY, metrics.Height * .015f, trunk.center, target, scale);
                items[i] = MakeItem(ItemNames[i], SlotIds[i], prefab, socket, target, scale, rotation);
                if (!wardrobe.Equip(items[i])) throw new InvalidOperationException(wardrobe.LastError);
            }
            var panel = new GameObject("Class accessory fitting controls").AddComponent<ClassAccessoriesDemoController>();
            panel.Wardrobe = wardrobe; panel.Turntable = actor.transform;
            panel.Hat = items[0]; panel.LeftBoot = items[1]; panel.RightBoot = items[2]; panel.Belt = items[3];
            var hatRenderers = wardrobe.GetEquippedInstance("head").GetComponentsInChildren<Renderer>();
            var headAndHat = head;
            foreach (var renderer in hatRenderers) headAndHat.Encapsulate(renderer.bounds);
            panel.HeadViewTarget = headAndHat.center;
            panel.HeadViewSize = Mathf.Max(headAndHat.size.y * .60f, headAndHat.size.x * .65f);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder); floor.name = "Fitting turntable floor";
            floor.transform.position = new Vector3(0, -.055f, 0); floor.transform.localScale = new Vector3(2f, .05f, 2f);
            var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit")); floorMat.color = new Color(.13f, .15f, .17f);
            string floorPath = ItemsFolder + "/FittingFloor.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(floorPath) != null) { Object.DestroyImmediate(floorMat); floorMat = AssetDatabase.LoadAssetAtPath<Material>(floorPath); }
            else AssetDatabase.CreateAsset(floorMat, floorPath);
            floor.GetComponent<Renderer>().sharedMaterial = floorMat;
            foreach (var x in new[] { (new Vector3(-3, 4, 4), 1.4f), (new Vector3(3, 2, -3), .8f) })
            {
                var light = new GameObject("Fitting light").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = x.Item2;
                light.transform.position = x.Item1; light.transform.LookAt(new Vector3(0, 1, 0));
            }
            RenderSettings.ambientLight = new Color(.4f, .4f, .4f);
            var camera = new GameObject("Fitting camera").AddComponent<Camera>(); camera.tag = "MainCamera";
            camera.orthographic = true; camera.nearClipPlane = .01f; camera.farClipPlane = 30;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .09f, .11f);
            panel.FittingCamera = camera; panel.SetHeadView(false);
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
            ValidateSavedDemo();
            Debug.Log("CLASS_ACCESSORIES_FITTING_BUILT " + ScenePath);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null) RenderPreview();
        }
        static void ConfigureImports()
        {
            foreach (string name in ItemNames)
            {
                string path = ArtFolder + "/" + name + ".fbx";
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null) throw new FileNotFoundException("Missing fitting mesh", path);
                importer.isReadable = true; importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.animationType = ModelImporterAnimationType.None; importer.importAnimation = false;
                importer.SaveAndReimport();
            }
            foreach (string name in new[] { "MageHat", "StrongmanBoot", "RogueBelt" })
            {
                var importer = AssetImporter.GetAtPath(ArtFolder + "/" + name + "_Albedo_256.png") as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing albedo for " + name);
                importer.sRGBTexture = true; importer.filterMode = FilterMode.Point; importer.maxTextureSize = 256;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp; importer.SaveAndReimport();
                AssetDatabase.ImportAsset(ArtFolder + "/" + name + "_Albedo_256.png", ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            }
        }
        static Material MakeMaterial(string name)
        {
            string path = ItemsFolder + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, path); }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ArtFolder + "/" + name + "_Albedo_256.png"));
            material.SetColor("_BaseColor", Color.white); material.SetFloat("_Smoothness", 0f); material.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(material); return material;
        }
        static GameObject BuildPrefab(string name, Material material)
        {
            var root = new GameObject(name);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ArtFolder + "/" + name + ".fbx"));
            model.transform.SetParent(root.transform, false);
            foreach (var renderer in model.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, ItemsFolder + "/" + name + ".prefab");
            Object.DestroyImmediate(root); return prefab;
        }
        static GameObject ConformBelt(GameObject prefab, SkinnedMeshRenderer skin, Animator animator,
            float beltY, float halfHeight, Vector3 centre, Vector3 target, Vector3 scale)
        {
            var profiles = new Dictionary<int, List<Vector2>>();
            string path = AssetDatabase.GetAssetPath(prefab);
            var editable = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int index = 0;
                foreach (var filter in editable.GetComponentsInChildren<MeshFilter>())
                {
                    var mesh = Object.Instantiate(filter.sharedMesh);
                    var points = mesh.vertices.Select(v => editable.transform.InverseTransformPoint(filter.transform.TransformPoint(v))).ToArray();
                    // The ring is conformed continuously; each pouch and buckle moves rigidly toward its attachment.
                    int Group(Vector3 p) => Mathf.Abs(Mathf.Abs(p.y) - .035f) < .001f ? 0 : Mathf.Abs(p.x) > .08f ? (p.x < 0 ? 1 : 2) : 3;
                    var offsets = new Dictionary<int, Vector3>();
                    Vector3 Shift(Vector3 local)
                    {
                        var world = target + Vector3.Scale(local, scale);
                        var delta = new Vector2(world.x - centre.x, world.z - centre.z);
                        var direction = delta.normalized;
                        float inner = 1f / Mathf.Sqrt(Mathf.Pow(direction.x / (scale.x * BeltHoleRadii.x), 2)
                            + Mathf.Pow(direction.y / (scale.z * BeltHoleRadii.y), 2));
                        float level = Group(local) == 0 ? world.y : beltY;
                        int profileKey = Mathf.RoundToInt(level * 10000f);
                        if (!profiles.TryGetValue(profileKey, out var profile))
                        {
                            var section = TrunkPoints(skin, animator, level, .0008f);
                            profile = ConvexHull(section.Select(p => new Vector2(p.x - centre.x, p.z - centre.z)).ToList());
                            profiles.Add(profileKey, profile);
                        }
                        float desired = HullRadius(profile, direction) + .012f;
                        return new Vector3(direction.x, 0, direction.y) * (desired - inner + (Group(local) == 3 ? .020f : 0f));
                    }
                    foreach (int group in new[] { 1, 2, 3 })
                    {
                        var set = points.Where(p => Group(p) == group).ToArray();
                        var box = new Bounds(set[0], Vector3.zero); foreach (var p in set) box.Encapsulate(p);
                        offsets[group] = Shift(box.center);
                    }
                    for (int i = 0; i < points.Length; i++)
                    {
                        int group = Group(points[i]);
                        var world = target + Vector3.Scale(points[i], scale) + (group == 0 ? Shift(points[i]) : offsets[group]);
                        var local = Divide(world - target, scale);
                        points[i] = filter.transform.InverseTransformPoint(editable.transform.TransformPoint(local));
                    }
                    mesh.vertices = points; mesh.RecalculateBounds(); mesh.RecalculateNormals();
                    string meshPath = ItemsFolder + "/RogueBelt_Fitted" + index++ + ".asset";
                    var saved = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if (saved == null) { saved = mesh; AssetDatabase.CreateAsset(saved, meshPath); }
                    else { EditorUtility.CopySerialized(mesh, saved); Object.DestroyImmediate(mesh); }
                    filter.sharedMesh = saved; EditorUtility.SetDirty(saved);
                }
                PrefabUtility.SaveAsPrefabAsset(editable, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(editable); }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }
        static List<Vector2> ConvexHull(List<Vector2> points)
        {
            var sorted = points.Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToArray();
            float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            var hull = new List<Vector2>();
            foreach (var p in sorted) { while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1); hull.Add(p); }
            int lower = hull.Count;
            foreach (var p in sorted.Reverse().Skip(1)) { while (hull.Count > lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], p) <= 0) hull.RemoveAt(hull.Count - 1); hull.Add(p); }
            hull.RemoveAt(hull.Count - 1); return hull;
        }
        static float HullRadius(List<Vector2> hull, Vector2 direction)
        {
            float distance = 0;
            for (int i = 0; i < hull.Count; i++)
            {
                var a = hull[i]; var edge = hull[(i + 1) % hull.Count] - a;
                float det = direction.x * edge.y - direction.y * edge.x;
                if (Mathf.Abs(det) < .000001f) continue;
                float t = (a.x * edge.y - a.y * edge.x) / det;
                float u = (a.x * direction.y - a.y * direction.x) / det;
                if (t > 0 && u >= 0 && u <= 1) distance = Mathf.Max(distance, t);
            }
            if (distance <= 0) throw new InvalidOperationException("Cannot fit belt to native waist contour.");
            return distance;
        }
        static WardrobeItem MakeItem(string name, string slot, GameObject prefab, Transform socket, Vector3 position, Vector3 worldScale, Quaternion worldRotation)
        {
            string path = ItemsFolder + "/" + name + ".asset";
            var item = AssetDatabase.LoadAssetAtPath<WardrobeItem>(path);
            if (item == null) { item = ScriptableObject.CreateInstance<WardrobeItem>(); AssetDatabase.CreateAsset(item, path); }
            item.name = name; item.SlotId = slot; item.Prefab = prefab; item.AttachmentMode = WardrobeAttachmentMode.Rigid;
            item.LocalPosition = socket.InverseTransformPoint(position);
            item.LocalEulerAngles = (Quaternion.Inverse(socket.rotation) * worldRotation).eulerAngles;
            item.LocalScale = Divide(worldScale, socket.lossyScale); EditorUtility.SetDirty(item); return item;
        }
        static void CreateSocket(Animator animator, string id, HumanBodyBones boneId, RigMetrics metrics)
        {
            var bone = animator.GetBoneTransform(boneId); var node = new GameObject("Wardrobe_" + id).transform;
            node.SetParent(bone, false); node.localScale = Divide(Vector3.one, bone.lossyScale);
            if (id == "head") node.position = bone.position + Vector3.up * metrics.HeadSize;
            node.gameObject.AddComponent<WardrobeSocket>().SlotId = id;
        }
        public static Bounds LocalBounds(GameObject prefab)
        {
            var points = prefab.GetComponentsInChildren<MeshFilter>(true).SelectMany(f => f.sharedMesh.vertices.Select(v => prefab.transform.InverseTransformPoint(f.transform.TransformPoint(v)))).ToArray();
            if (points.Length == 0) throw new InvalidOperationException("Accessory has no mesh vertices.");
            var bounds = new Bounds(points[0], Vector3.zero); foreach (var p in points) bounds.Encapsulate(p); return bounds;
        }
        public static Quaternion FootFrame(Animator animator, bool left)
        {
            var ankle = animator.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            var toe = animator.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var points = WeightedPoints(skin, animator, left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot,
                left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            var centre = points.Aggregate(Vector3.zero, (sum, p) => sum + p) / points.Count;
            var up = animator.transform.up;
            var forward = Vector3.ProjectOnPlane(toe.position - ankle.position, up).normalized;
            // Imported toe-joint axes can face toward the heel; use the actual foot mesh to disambiguate.
            if (Vector3.Dot(forward, Vector3.ProjectOnPlane(centre - ankle.position, up)) < 0) forward = -forward;
            return Quaternion.LookRotation(forward, up);
        }
        public static Vector3 BootForward(GameObject prefab)
        {
            var bounds = LocalBounds(prefab);
            var cuff = BootCuffCenter(prefab);
            // The source FBX's distal toe can be -Z after axis conversion. The shaft identifies its heel side.
            return bounds.center.z > cuff.z ? Vector3.forward : Vector3.back;
        }

        public static Vector3 BootCuffCenter(GameObject prefab)
        {
            var bounds = LocalBounds(prefab);
            var upper = prefab.GetComponentsInChildren<MeshFilter>(true)
                .SelectMany(f => f.sharedMesh.vertices.Select(v => prefab.transform.InverseTransformPoint(f.transform.TransformPoint(v))))
                .Where(v => v.y > bounds.max.y - bounds.size.y * .13f).ToArray();
            var cuff = new Bounds(upper[0], Vector3.zero);
            foreach (var p in upper) cuff.Encapsulate(p);
            return cuff.center;
        }
        static Vector3[] RenderedVertices(SkinnedMeshRenderer skin)
        {
            var baked = new Mesh();
            try { skin.BakeMesh(baked); return baked.vertices; }
            finally { Object.DestroyImmediate(baked); }
        }
        public static List<Vector3> WeightedPoints(SkinnedMeshRenderer skin, Animator animator, params HumanBodyBones[] ids)
        {
            var selected = new HashSet<Transform>(ids.Select(animator.GetBoneTransform).Where(t => t != null));
            var vertices = RenderedVertices(skin); var weights = skin.sharedMesh.boneWeights; var points = new List<Vector3>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var w = weights[i]; float sum = 0;
                if (selected.Contains(skin.bones[w.boneIndex0])) sum += w.weight0;
                if (selected.Contains(skin.bones[w.boneIndex1])) sum += w.weight1;
                if (selected.Contains(skin.bones[w.boneIndex2])) sum += w.weight2;
                if (selected.Contains(skin.bones[w.boneIndex3])) sum += w.weight3;
                if (sum > .35f) points.Add(skin.transform.TransformPoint(vertices[i]));
            }
            if (points.Count == 0) throw new InvalidOperationException("Native anatomy has no selected weighted vertices.");
            return points;
        }
        public static Bounds WeightedBounds(SkinnedMeshRenderer skin, Animator animator, params HumanBodyBones[] ids)
        {
            var points = WeightedPoints(skin, animator, ids);
            var result = new Bounds(points[0], Vector3.zero); foreach (var p in points) result.Encapsulate(p); return result;
        }
        internal static List<Vector3> TrunkPoints(SkinnedMeshRenderer skin, Animator animator, float y, float halfHeight)
        {
            var bones = new HashSet<Transform>(new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest }
                .Select(animator.GetBoneTransform).Where(t => t != null));
            var mesh = skin.sharedMesh; var vertices = RenderedVertices(skin); var weights = mesh.boneWeights;
            var points = vertices.Select(v => skin.transform.TransformPoint(v)).ToArray();
            bool[] trunk = weights.Select(w => (bones.Contains(skin.bones[w.boneIndex0]) ? w.weight0 : 0) + (bones.Contains(skin.bones[w.boneIndex1]) ? w.weight1 : 0) +
                (bones.Contains(skin.bones[w.boneIndex2]) ? w.weight2 : 0) + (bones.Contains(skin.bones[w.boneIndex3]) ? w.weight3 : 0) > .35f).ToArray();
            var result = new List<Vector3>(); var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (!trunk[triangles[i]] && !trunk[triangles[i + 1]] && !trunk[triangles[i + 2]]) continue;
                for (int edge = 0; edge < 3; edge++)
                {
                    var a = points[triangles[i + edge]]; var b = points[triangles[i + (edge + 1) % 3]];
                    if (Mathf.Abs(a.y - y) <= halfHeight) result.Add(a);
                    foreach (float level in new[] { y - halfHeight, y, y + halfHeight })
                        if ((a.y <= level && b.y >= level || b.y <= level && a.y >= level) && Mathf.Abs(a.y - b.y) > .00001f)
                            result.Add(Vector3.Lerp(a, b, (level - a.y) / (b.y - a.y)));
                }
            }
            if (result.Count == 0) throw new InvalidOperationException("Could not measure tunic belt section.");
            return result;
        }
        static Bounds TrunkSection(SkinnedMeshRenderer skin, Animator animator, float y, float halfHeight)
        {
            var points = TrunkPoints(skin, animator, y, halfHeight); var result = new Bounds(points[0], Vector3.zero);
            foreach (var p in points) result.Encapsulate(p); return result;
        }
        static float TrunkEllipseFactor(SkinnedMeshRenderer skin, Animator animator, float y, float halfHeight, Vector3 center, float rx, float rz)
        {
            float factor = 1;
            foreach (var p in TrunkPoints(skin, animator, y, halfHeight))
                factor = Mathf.Max(factor, Mathf.Sqrt(Mathf.Pow((p.x - center.x) / rx, 2) + Mathf.Pow((p.z - center.z) / rz, 2)) / .94f);
            return factor;
        }
        static Vector3 Divide(Vector3 a, Vector3 b) => new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
        public static void ValidateSavedDemo()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var panel = Object.FindAnyObjectByType<ClassAccessoriesDemoController>();
            if (panel == null || panel.Wardrobe == null || panel.Wardrobe.ModelRoot.GetComponent<Animator>()?.isHuman != true)
                throw new InvalidOperationException("Fitting scene lost native base or controls.");
            foreach (string slot in SlotIds)
            {
                var instance = panel.Wardrobe.GetEquippedInstance(slot);
                if (instance == null || instance.GetComponentsInChildren<Collider>(true).Length != 0)
                    throw new InvalidOperationException("Fitting scene has invalid equipped " + slot);
            }
            Debug.Log("CLASS_ACCESSORIES_FITTING_VALID: native base, four independent slots, no accessory physics.");
        }
        public static void RenderPreview()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Debug.Log("Fitting preview needs a graphics device."); return; }
            EditorSceneManager.OpenScene(ScenePath); var panel = Object.FindAnyObjectByType<ClassAccessoriesDemoController>();
            Directory.CreateDirectory("output/wardrobe-class-kits/accessory-fitting");
            foreach (string view in new[] { "full", "head", "feet-front", "feet-side", "waist", "waist-side", "waist-back" })
            {
                panel.SetHeadView(view == "head"); var camera = panel.FittingCamera;
                if (view.StartsWith("feet"))
                {
                    panel.SetFeetView(view == "feet-side");
                }
                if (view.StartsWith("waist"))
                {
                    var belt = panel.Wardrobe.GetEquippedInstance("waist").GetComponentsInChildren<Renderer>();
                    var bounds = belt[0].bounds; foreach (var r in belt.Skip(1)) bounds.Encapsulate(r.bounds);
                    camera.orthographicSize = .29f;
                    camera.transform.position = bounds.center + (view == "waist-side" ? new Vector3(4f, .2f, 0)
                        : view == "waist-back" ? new Vector3(0, .2f, -4f) : new Vector3(1.8f, .4f, 4f));
                    camera.transform.LookAt(bounds.center);
                }
                var rt = new RenderTexture(1000, 1000, 24); var previous = RenderTexture.active;
                var image = new Texture2D(1000, 1000, TextureFormat.RGB24, false);
                try
                {
                    camera.targetTexture = rt;
                    // A freshly opened scene may still initialise URP material buffers on its first render.
                    // Warm the same target before readback rather than recording that transient frame.
                    for (int warmup = 0; warmup < 3; warmup++) { camera.Render(); GL.Flush(); }
                    RenderTexture.active = rt;
                    image.ReadPixels(new Rect(0, 0, 1000, 1000), 0, 0); image.Apply();
                    File.WriteAllBytes("output/wardrobe-class-kits/accessory-fitting/" + view + ".png", image.EncodeToPNG());
                }
                finally { RenderTexture.active = previous; camera.targetTexture = null; Object.DestroyImmediate(image); Object.DestroyImmediate(rt); }
            }
        }
    }
}
