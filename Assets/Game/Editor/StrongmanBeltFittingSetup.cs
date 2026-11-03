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
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Fits the approved Meshy support belt without replacing the earlier accessory study.</summary>
    public static class StrongmanBeltFittingSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/StrongmanBeltDemo.unity";
        const string Art = ClassAccessoriesDemoSetup.ArtFolder;
        const string Items = ClassAccessoriesDemoSetup.ItemsFolder;
        const string Output = "output/strongman-belt-master/fitting";
        const float ClothClearance = .012f;

        [MenuItem("Dark Fantasy/Wardrobe/Open Strongman Belt Fitting Demo")]
        public static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Dark Fantasy/Wardrobe/Build Strongman Belt Fitting Demo")]
        public static void Build()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before fitting.");
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildBatch();
        }

        public static void BuildBatch()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before fitting.");
            var modelImporter = (ModelImporter)AssetImporter.GetAtPath(Art + "/StrongmanBelt.fbx");
            modelImporter.isReadable = true; modelImporter.importAnimation = false;
            modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
            modelImporter.SaveAndReimport();
            var textureImporter = (TextureImporter)AssetImporter.GetAtPath(Art + "/StrongmanBelt_Albedo_256.png");
            textureImporter.filterMode = FilterMode.Point; textureImporter.mipmapEnabled = false;
            textureImporter.maxTextureSize = 256; textureImporter.sRGBTexture = true;
            textureImporter.textureCompression = TextureImporterCompression.Uncompressed;
            textureImporter.SaveAndReimport();

            // Save a separate study so existing footwear/hat tests and the old belt remain reviewable.
            var scene = EditorSceneManager.OpenScene(ClassAccessoriesDemoSetup.ScenePath);
            EditorSceneManager.SaveScene(scene, ScenePath);
            var panel = Object.FindAnyObjectByType<ClassAccessoriesDemoController>();
            var animator = panel.Wardrobe.ModelRoot.GetComponent<Animator>();
            var skin = animator.GetComponentInChildren<SkinnedMeshRenderer>();
            var metrics = RigMetrics.Measure(animator, skin);
            float beltY = animator.GetBoneTransform(HumanBodyBones.Hips).position.y + metrics.Height * .07f;
            var section = ClassAccessoriesDemoSetup.TrunkPoints(skin, animator, beltY, .001f);
            var bounds = new Bounds(section[0], Vector3.zero);
            foreach (var point in section) bounds.Encapsulate(point);
            var centre = new Vector3(bounds.center.x, beltY, bounds.center.z);

            var sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "/StrongmanBelt.fbx");
            var temporary = (GameObject)PrefabUtility.InstantiatePrefab(sourceModel);
            temporary.transform.rotation = Quaternion.Euler(0, 180, 0) * temporary.transform.rotation;
            var filter = temporary.GetComponentInChildren<MeshFilter>();
            var source = filter.sharedMesh;
            var vertices = source.vertices.Select(v => filter.transform.TransformPoint(v)).ToArray();
            var sourceBounds = new Bounds(vertices[0], Vector3.zero);
            foreach (var p in vertices) sourceBounds.Encapsulate(p);
            var triangles = source.triangles;
            float sx = (bounds.size.x + ClothClearance * 2) / .84f;
            float sz = (bounds.size.z + ClothClearance * 2) / .82f;
            float sy = metrics.Height * .085f / sourceBounds.size.y;
            var profiles = new Dictionary<int, List<Vector2>>();
            List<Vector2> Profile(float y)
            {
                int key = Mathf.RoundToInt(y * 1000);
                if (!profiles.TryGetValue(key, out var hull))
                {
                    hull = Hull(ClassAccessoriesDemoSetup.TrunkPoints(skin, animator, y, .001f)
                        .Select(p => new Vector2(p.x - centre.x, p.z - centre.z)).ToList());
                    profiles.Add(key, hull);
                }
                return hull;
            }
            float front = Radius(Profile(beltY), Vector2.up) + ClothClearance;
            float frontShift = front - .408f * sz;
            var fitted = new Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                float y = beltY + (p.y + .04f) * sy;
                if (p.z > .395f && Mathf.Abs(p.x) < .275f)
                {
                    // Keep the clasp, keeper and overlapping tongue together rather than bending their faces.
                    fitted[i] = new Vector3(centre.x + p.x * sx, y, centre.z + p.z * sz + frontShift) - centre;
                    continue;
                }
                var raw = new Vector2(p.x * sx, p.z * sz);
                var direction = raw.normalized;
                var sourceDirection = new Vector3(p.x, 0, p.z).normalized;
                float level = Mathf.Clamp(p.y, sourceBounds.min.y + .0001f, sourceBounds.max.y - .0001f);
                float inner = FirstHit(vertices, triangles, new Ray(new Vector3(0, level, 0), sourceDirection));
                if (float.IsInfinity(inner)) inner = new Vector2(p.x, p.z).magnitude;
                float thickness = Mathf.Max(0, new Vector2(p.x, p.z).magnitude - inner) * Mathf.Min(sx, sz);
                float radius = Radius(Profile(y), direction) + ClothClearance + thickness;
                fitted[i] = new Vector3(direction.x * radius, y - centre.y, direction.y * radius);
            }
            var mesh = Object.Instantiate(source); mesh.name = "StrongmanBelt_Fitted";
            mesh.vertices = fitted; mesh.RecalculateBounds(); mesh.RecalculateNormals();
            string meshPath = Items + "/StrongmanBelt_Fitted.asset";
            var savedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (savedMesh == null) { savedMesh = mesh; AssetDatabase.CreateAsset(mesh, meshPath); }
            else { EditorUtility.CopySerialized(mesh, savedMesh); Object.DestroyImmediate(mesh); }
            Object.DestroyImmediate(temporary);

            string materialPath = Items + "/StrongmanBelt.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, materialPath); }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/StrongmanBelt_Albedo_256.png"));
            material.SetColor("_BaseColor", Color.white); material.SetFloat("_Smoothness", 0); material.SetFloat("_Metallic", 0);
            EditorUtility.SetDirty(material);
            var root = new GameObject("StrongmanBelt");
            root.AddComponent<MeshFilter>().sharedMesh = savedMesh;
            root.AddComponent<MeshRenderer>().sharedMaterial = material;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, Items + "/StrongmanBelt.prefab"); Object.DestroyImmediate(root);
            string itemPath = Items + "/StrongmanBelt.asset";
            var item = AssetDatabase.LoadAssetAtPath<WardrobeItem>(itemPath);
            if (item == null) { item = ScriptableObject.CreateInstance<WardrobeItem>(); AssetDatabase.CreateAsset(item, itemPath); }
            var socket = animator.GetComponentsInChildren<WardrobeSocket>().Single(s => s.SlotId == "waist").transform;
            item.SlotId = "waist"; item.Prefab = prefab; item.AttachmentMode = WardrobeAttachmentMode.Rigid;
            item.LocalPosition = socket.InverseTransformPoint(centre);
            item.LocalEulerAngles = Quaternion.Inverse(socket.rotation).eulerAngles;
            item.LocalScale = new Vector3(1 / socket.lossyScale.x, 1 / socket.lossyScale.y, 1 / socket.lossyScale.z);
            EditorUtility.SetDirty(item); panel.Belt = item; panel.Clear();
            if (!panel.Wardrobe.Equip(item)) throw new InvalidOperationException(panel.Wardrobe.LastError);
            panel.SetHeadView(false); EditorUtility.SetDirty(panel);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output + "/fit-summary.json", JsonUtility.ToJson(new FitReport { triangles = triangles.Length / 3, vertices = vertices.Length, beltY = beltY, heightScale = sy, clearance = ClothClearance, sourceUvPreserved = source.uv.SequenceEqual(savedMesh.uv) }, true));
            RenderPreview();
            Debug.Log("[DarkFantasy] Strongman belt fitted: 1 waist item, " + triangles.Length / 3 + " triangles; " + ScenePath);
        }

        [Serializable] sealed class FitReport { public int triangles, vertices; public float beltY, heightScale, clearance; public bool sourceUvPreserved; }
        static List<Vector2> Hull(List<Vector2> points)
        {
            var sorted = points.Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToArray(); var result = new List<Vector2>();
            float Cross(Vector2 a, Vector2 b, Vector2 c) => (b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
            foreach (var p in sorted) { while (result.Count >= 2 && Cross(result[result.Count-2], result[result.Count-1], p) <= 0) result.RemoveAt(result.Count-1); result.Add(p); }
            int lower = result.Count;
            foreach (var p in sorted.Reverse().Skip(1)) { while (result.Count > lower && Cross(result[result.Count-2], result[result.Count-1], p) <= 0) result.RemoveAt(result.Count-1); result.Add(p); }
            result.RemoveAt(result.Count-1); return result;
        }
        static float Radius(List<Vector2> hull, Vector2 direction)
        {
            float result = 0;
            for (int i=0;i<hull.Count;i++)
            {
                var a=hull[i];var e=hull[(i+1)%hull.Count]-a;float det=direction.x*e.y-direction.y*e.x;
                if (Mathf.Abs(det)<1e-8f) continue;
                float t=(a.x*e.y-a.y*e.x)/det,u=(a.x*direction.y-a.y*direction.x)/det;
                if(t>0&&u>=0&&u<=1) result=Mathf.Max(result,t);
            }
            if(result<=0) throw new InvalidOperationException("Cannot measure waist contour.");return result;
        }
        static float FirstHit(Vector3[] vertices, int[] triangles, Ray ray)
        {
            float result=float.PositiveInfinity;
            for(int i=0;i<triangles.Length;i+=3)
            {
                var a=vertices[triangles[i]];var e1=vertices[triangles[i+1]]-a;var e2=vertices[triangles[i+2]]-a;
                var h=Vector3.Cross(ray.direction,e2);float det=Vector3.Dot(e1,h);if(Mathf.Abs(det)<1e-8f)continue;
                var o=ray.origin-a;float u=Vector3.Dot(o,h)/det;if(u<0||u>1)continue;
                var q=Vector3.Cross(o,e1);float v=Vector3.Dot(ray.direction,q)/det;if(v<0||u+v>1)continue;
                float t=Vector3.Dot(e2,q)/det;if(t>0)result=Mathf.Min(result,t);
            }
            return result;
        }
        public static void RenderPreview()
        {
            Directory.CreateDirectory(Output);
            var panel = Object.FindAnyObjectByType<ClassAccessoriesDemoController>();
            var camera=panel.FittingCamera;var belt=panel.Wardrobe.GetEquippedInstance("waist").GetComponentInChildren<Renderer>();
            foreach(string view in new[]{"full","waist","side","back"})
            {
                panel.SetHeadView(false);
                if(view!="full") {camera.orthographicSize=.32f;camera.transform.position=belt.bounds.center+(view=="side"?new Vector3(4,.1f,0):view=="back"?new Vector3(0,.1f,-4):new Vector3(.8f,.25f,4));camera.transform.LookAt(belt.bounds.center);}
                Capture(camera,Output+"/"+view+".png");
            }
            panel.SetHeadView(false);
        }
        public static void Capture(Camera camera,string path)
        {
            var rt=new RenderTexture(1000,1000,24);var previous=RenderTexture.active;var previousTarget=camera.targetTexture;var image=new Texture2D(1000,1000,TextureFormat.RGB24,false);
            // Fitting screenshots need visible cloth/strap boundaries; restore all global effects afterwards.
            var pipeline = new SerializedObject(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline);
            var renderers = pipeline.FindProperty("m_RendererDataList");
            var effects = new List<UnityEngine.Rendering.Universal.ScriptableRendererFeature>();
            for (int i=0;i<renderers.arraySize;i++)
            {
                var data=(UnityEngine.Rendering.Universal.ScriptableRendererData)renderers.GetArrayElementAtIndex(i).objectReferenceValue;
                foreach(var feature in data.rendererFeatures)
                    if(feature.isActive && (feature.name.Contains("ASCII") || feature.name.Contains("Unknown") || feature.name.Contains("Fog"))) {effects.Add(feature);feature.SetActive(false);}
            }
            try {camera.targetTexture=rt;for(int i=0;i<3;i++){camera.Render();GL.Flush();}RenderTexture.active=rt;image.ReadPixels(new Rect(0,0,1000,1000),0,0);image.Apply();File.WriteAllBytes(path,image.EncodeToPNG());}
            finally {foreach(var effect in effects)effect.SetActive(true);RenderTexture.active=previous;camera.targetTexture=previousTarget;Object.DestroyImmediate(image);Object.DestroyImmediate(rt);}
        }
    }
}
