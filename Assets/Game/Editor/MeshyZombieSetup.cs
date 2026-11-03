using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Builds the new visual against the existing skeleton; gameplay references stay intact.</summary>
    public static class MeshyZombieSetup
    {
        public const string Folder = "Assets/Game/Art/Models/MeshyZombie";
        public const string MeshPath = Folder + "/MeshyZombie.asset";
        public const string MaterialPath = Folder + "/MeshyZombie.mat";
        private const string OriginalPath = "Assets/Game/Art/Models/zombie-rigged.fbx";
        private const string PlayerPath = "Assets/Game/Prefabs/NetPlayer.prefab";

        [Serializable] private class Source
        {
            public Vector3[] vertices;
            public Vector3[] normals;
            public Vector2[] uv;
            public int[] loops;
            public int[] triangles;
            public Weights[] weights;
            public BoneAnchor[] sourceBones;
            public int triangleCount;
        }
        [Serializable] private class Weights { public string[] names; public float[] values; }
        [Serializable] private class BoneAnchor { public string name; public Vector3 position; }

        [MenuItem("Dark Fantasy/Meshy Zombie/Build And Integrate")]
        public static void BuildAndIntegrate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before changing model assets.");
            BuildMesh();
            BuildMaterial();
            IntegratePrefab();
            int changed = 0;
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.name == "ZombieBody" && ApplyVisual(skin)) changed++;
            if (changed > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            Debug.Log($"Meshy zombie integrated into NetPlayer and {changed} loaded scene renderers.");
        }

        public static bool ApplyVisual(SkinnedMeshRenderer skin)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mesh == null || material == null || skin == null) return false;
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(OriginalPath)
                .GetComponentInChildren<SkinnedMeshRenderer>(true);
            // Bind-pose indices are meaningful only with this exact existing skeleton order.
            if (skin.bones.Length != original.bones.Length) throw new InvalidOperationException("Unexpected zombie bone count.");
            for (int i = 0; i < skin.bones.Length; i++)
                if (skin.bones[i] == null || skin.bones[i].name != original.bones[i].name)
                    throw new InvalidOperationException($"Unexpected zombie bone at index {i}.");
            Undo.RecordObject(skin, "Use Meshy zombie visual");
            skin.sharedMesh = mesh;
            skin.sharedMaterials = new[] { material };
            // The original conservative animated bounds cover the fitted body, including its hands.
            EditorUtility.SetDirty(skin);
            PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
            return true;
        }

        private static void BuildMesh()
        {
            var data = JsonUtility.FromJson<Source>(File.ReadAllText(Folder + "/MeshyZombie_Source.json"));
            var original = AssetDatabase.LoadAssetAtPath<GameObject>(OriginalPath);
            var instance = Object.Instantiate(original);
            try
            {
                var skin = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                var anchors = data.sourceBones.ToDictionary(x => x.name, x => x.position);
                var bones = skin.bones.ToDictionary(x => x.name, x => x);
                Matrix4x4 sourceBasis = Basis(anchors["Hips"], anchors["Head"], anchors["LeftFoot"], anchors["RightFoot"], false);
                Matrix4x4 targetBasis = Basis(bones["Hips"].position, bones["Head"].position,
                    bones["LeftFoot"].position, bones["RightFoot"].position, true);
                Matrix4x4 toLocal = skin.transform.worldToLocalMatrix * targetBasis * sourceBasis.inverse;
                Matrix4x4 normalMatrix = toLocal.inverse.transpose;
                var boneIndices = skin.bones.Select((b, i) => (b.name, i)).ToDictionary(p => p.name, p => p.i);
                var positions = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>();
                var weights = new List<BoneWeight>(); var indices = new int[data.triangles.Length];
                var unique = new Dictionary<(int, Vector2), int>();
                for (int corner = 0; corner < data.triangles.Length; corner++)
                {
                    int loop = data.triangles[corner]; int vertex = data.loops[loop];
                    var key = (vertex, data.uv[loop]);
                    if (!unique.TryGetValue(key, out int index))
                    {
                        index = positions.Count; unique.Add(key, index);
                        positions.Add(toLocal.MultiplyPoint3x4(data.vertices[vertex]));
                        normals.Add(normalMatrix.MultiplyVector(data.normals[vertex]).normalized);
                        uvs.Add(data.uv[loop]);
                        var w = data.weights[vertex];
                        var bw = new BoneWeight();
                        if (w.names.Length > 4) throw new InvalidDataException("Too many bone influences.");
                        float total = w.values.Sum();
                        if (Mathf.Abs(total - 1f) > .001f) throw new InvalidDataException("Invalid skin weight sum.");
                        for (int k = 0; k < w.names.Length; k++)
                        {
                            int bone = boneIndices[w.names[k]];
                            switch (k)
                            {
                                case 0: bw.boneIndex0 = bone; bw.weight0 = w.values[k]; break;
                                case 1: bw.boneIndex1 = bone; bw.weight1 = w.values[k]; break;
                                case 2: bw.boneIndex2 = bone; bw.weight2 = w.values[k]; break;
                                case 3: bw.boneIndex3 = bone; bw.weight3 = w.values[k]; break;
                            }
                        }
                        weights.Add(bw);
                    }
                    indices[corner] = index;
                }
                if (toLocal.determinant < 0)
                    for (int i = 0; i < indices.Length; i += 3)
                        (indices[i + 1], indices[i + 2]) = (indices[i + 2], indices[i + 1]);
                var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
                if (mesh == null) { mesh = new Mesh { name = "MeshyZombie" }; AssetDatabase.CreateAsset(mesh, MeshPath); }
                else mesh.Clear();
                mesh.SetVertices(positions); mesh.SetNormals(normals); mesh.SetUVs(0, uvs);
                mesh.boneWeights = weights.ToArray(); mesh.bindposes = skin.sharedMesh.bindposes;
                mesh.SetTriangles(indices, 0); mesh.RecalculateBounds(); mesh.RecalculateTangents();
                EditorUtility.SetDirty(mesh);
            }
            finally { Object.DestroyImmediate(instance); }
        }

        private static Matrix4x4 Basis(Vector3 hips, Vector3 head, Vector3 left, Vector3 right, bool reflectDepth)
        {
            Vector3 up = (head - hips).normalized;
            Vector3 across = Vector3.ProjectOnPlane(left - right, up).normalized;
            Vector3 front = Vector3.Cross(across, up).normalized * (reflectDepth ? -1f : 1f);
            Matrix4x4 m = Matrix4x4.identity;
            m.SetColumn(0, new Vector4(across.x, across.y, across.z, 0));
            m.SetColumn(1, new Vector4(up.x, up.y, up.z, 0));
            m.SetColumn(2, new Vector4(front.x, front.y, front.z, 0));
            m.SetColumn(3, new Vector4(hips.x, hips.y, hips.z, 1));
            return m;
        }

        private static void BuildMaterial()
        {
            string path = Folder + "/MeshyZombie_Albedo.png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default; importer.sRGBTexture = true;
            importer.mipmapEnabled = true; importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024; importer.filterMode = FilterMode.Bilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.isReadable = false; importer.SaveAndReimport();
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/Game/Materials/Zombie.mat");
                material = new Material(original) { name = "MeshyZombie" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            material.SetTexture("_BaseMap", texture); material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", Color.white); material.SetColor("_Color", Color.white);
            material.SetFloat("_Smoothness", 0f); material.SetFloat("_Metallic", 0f);
            material.enableInstancing = true; EditorUtility.SetDirty(material);
        }

        private static void IntegratePrefab()
        {
            var root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.name == "ZombieBody") ApplyVisual(skin);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        // Batch entry point: generates artifacts, checks the actual rig, and renders a Unity preview.
        public static void BuildAndValidate()
        {
            try
            {
                BuildAndIntegrate();
                var setup = EditorSceneManager.GetSceneManagerSetup();
                try
                {
                    var testScene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
                    foreach (var sceneRoot in testScene.GetRootGameObjects())
                        foreach (var sceneSkin in sceneRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            if (sceneSkin.name == "ZombieBody") ApplyVisual(sceneSkin);
                    EditorSceneManager.SaveScene(testScene);
                }
                finally
                {
                    if (setup.Any(s => s.isLoaded && s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
                    else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                }
                var root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
                try
                {
                    var skin = root.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "ZombieBody");
                    var animator = skin.GetComponentInParent<Animator>();
                    var metrics = RigMetrics.Measure(animator, skin);
                    var mesh = skin.sharedMesh;
                    if (!animator.isHuman || !animator.avatar.isValid || !metrics.IsValid)
                        throw new InvalidOperationException("Avatar or locomotion metrics invalid.");
                    if (mesh.triangles.Length / 3 != 5208 || mesh.subMeshCount != 1)
                        throw new InvalidOperationException("Unexpected geometry or material count.");
                    var baked = new Mesh(); skin.BakeMesh(baked, true);
                    var rest = baked.vertices;
                    var head = animator.GetBoneTransform(HumanBodyBones.Head);
                    Quaternion restRotation = head.localRotation;
                    head.localRotation *= Quaternion.Euler(0, 35, 0); skin.BakeMesh(baked, true);
                    float headMotion = 0; var posed = baked.vertices;
                    for (int i = 0; i < rest.Length; i++) headMotion = Mathf.Max(headMotion, Vector3.Distance(rest[i], posed[i]));
                    head.localRotation = restRotation;
                    if (headMotion < .0001f) throw new InvalidOperationException("Head skin does not move.");
                    Object.DestroyImmediate(baked);
                    Directory.CreateDirectory("output/meshy-zombie");
                    File.WriteAllText("output/meshy-zombie/unity-validation.txt",
                        $"Avatar valid: {animator.avatar.isValid}\nHumanoid: {animator.isHuman}\nVertices: {mesh.vertexCount}\nTriangles: {mesh.triangles.Length / 3}\nMaterials: {skin.sharedMaterials.Length}\nBones: {skin.bones.Length}\nHeight: {metrics.Height:F4}\nLegLength: {metrics.LegLength:F4}\nHeadSize: {metrics.HeadSize:F4}\nHead pose vertex displacement: {headMotion:F6}\n");
                    File.AppendAllText("output/meshy-zombie/unity-validation.txt",
                        $"Material: {skin.sharedMaterial.name} Shader: {skin.sharedMaterial.shader.name} Texture: {skin.sharedMaterial.GetTexture("_BaseMap").name} UV0: {mesh.uv[0]} UV range: {mesh.uv.Min(v => v.x)}..{mesh.uv.Max(v => v.x)}\n");
                    RenderPreview(root, skin);
                }
                finally { Object.DestroyImmediate(root); }
                AssetDatabase.SaveAssets();
            }
            catch (Exception e) { Debug.LogException(e); throw; }
        }

        public static void RenderPreview(GameObject root, SkinnedMeshRenderer skin, string filename = "unity-preview.png")
        {

            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var camera in root.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
            foreach (var light in root.GetComponentsInChildren<Light>(true)) light.enabled = false;
            var cameraObject = new GameObject("Preview Camera");
            var cameraComponent = cameraObject.AddComponent<Camera>();
            cameraComponent.cullingMask = 1 << 31;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true)) renderer.gameObject.layer = 31;
            cameraComponent.clearFlags = CameraClearFlags.SolidColor; cameraComponent.backgroundColor = new Color(.12f,.13f,.14f);
            cameraComponent.orthographic = true; cameraComponent.orthographicSize = 1.12f;
            Vector3 center = skin.bounds.center;
            cameraObject.transform.position = center + new Vector3(2f,.15f,4f);
            cameraObject.transform.LookAt(center);
            var lightObject = new GameObject("Preview Light");
            var key = lightObject.AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.5f; key.cullingMask = 1 << 31;
            lightObject.transform.rotation = Quaternion.Euler(35,-35,0);
            var target = new RenderTexture(800,900,24); cameraComponent.targetTexture = target;
            cameraComponent.Render(); RenderTexture.active = target;
            var image = new Texture2D(800,900,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,800,900),0,0); image.Apply();
            File.WriteAllBytes("output/meshy-zombie/" + filename,image.EncodeToPNG());
            RenderTexture.active = null; cameraComponent.targetTexture = null;
            Object.DestroyImmediate(image); Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject); Object.DestroyImmediate(lightObject);
        }
    }
}
