using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    public static class OpenWaterOverlayPass
    {
        const string Art = "Assets/Game/Art/WaterCliffWaves";
        const string ObjectName = "Open water | broken foam and fine ripples";

        [MenuItem("Dark Fantasy/Franks Conveyor/Apply Open Water Overlay")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "FranksConveyor")
                throw new InvalidOperationException("Requires FranksConveyor in Edit Mode.");
            var river = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                .FirstOrDefault(r => r.gameObject.scene == scene && r.name == "River beneath spawn" && r.enabled);
            var root = scene.GetRootGameObjects().SingleOrDefault(go => go.name == "Water | cliff breaking waves");
            var shader = Shader.Find("DarkFantasy/Open Water Overlay");
            if (!river || !root || !shader)
                throw new InvalidOperationException("Existing river, coastal waves and overlay shader are required.");
            string texturePath = Art + "/OpenWaterMasks.asset";
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (!texture)
            {
                const int size = 256;
                texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
                { name = "Open water seamless masks", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 2 };
                var pixels = new Color[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float u = x / (float)size, v = y / (float)size;
                        pixels[y * size + x] = new Color(Mask(u,v,3.1f,17),Mask(u,v,5.3f,43),Mask(u,v,7.7f,89),1);
                    }
                texture.SetPixels(pixels);
                texture.Apply(true, true);
                AssetDatabase.CreateAsset(texture, texturePath);
            }
            string materialPath = Art + "/OpenWaterOverlay.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(shader) { name = "Open water broken crests" };
                material.SetTexture("_Masks", texture);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            var existing = root.transform.Find(ObjectName);
            if (!existing)
            {
                var go = new GameObject(ObjectName, typeof(MeshFilter), typeof(MeshRenderer));
                Undo.RegisterCreatedObjectUndo(go, "Add open water overlay");
                SceneManager.MoveGameObjectToScene(go, scene);
                Undo.SetTransformParent(go.transform, root.transform, "Parent open water overlay");
                existing = go.transform;
            }
            var filter = existing.GetComponent<MeshFilter>();
            var renderer = existing.GetComponent<MeshRenderer>();
            if (!filter || !renderer) throw new InvalidOperationException("Overlay object has an unexpected structure.");
            string meshPath = Art + "/OpenWaterOverlay.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            // Build once in the editor; animation needs no Update, particles or CPU mesh writes.
            if (!mesh)
            {
                const int rows = 79;
                var vertices = new Vector3[rows * 2];
                var uv = new Vector2[rows * 2];
                var triangles = new int[(rows - 1) * 6];
                for (int row = 0; row < rows; row++)
                {
                    float z = -220 + row * 5;
                    float shore = WaterCliffWavesPass.CoastFootX(Mathf.Clamp(z, -150, 90)) + 8;
                    vertices[row*2] = existing.InverseTransformPoint(new Vector3(shore,-29.65f,z));
                    vertices[row*2+1] = existing.InverseTransformPoint(new Vector3(350,-29.65f,z));
                    uv[row*2] = new Vector2(0,z+220);
                    uv[row*2+1] = new Vector2(350-shore,z+220);
                    if (row == 0) continue;
                    int a = row*2, k = (row-1)*6;
                    triangles[k]=a-2; triangles[k+1]=a; triangles[k+2]=a-1;
                    triangles[k+3]=a-1; triangles[k+4]=a; triangles[k+5]=a+1;
                }
                mesh = new Mesh { name = "Open water overlay static coastal strip", vertices = vertices, uv = uv, triangles = triangles };
                mesh.RecalculateNormals(); mesh.RecalculateBounds();
                AssetDatabase.CreateAsset(mesh, meshPath);
            }
            Undo.RecordObjects(new UnityEngine.Object[]{filter,renderer}, "Configure open water overlay");
            filter.sharedMesh = mesh;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            EditorUtility.SetDirty(filter); EditorUtility.SetDirty(renderer);
            // Retain the opaque depth/fresnel base while letting the less regular overlay carry crests.
            var baseMaterial = river.sharedMaterial;
            if (baseMaterial && baseMaterial.HasProperty("_SurfaceDetail"))
            {
                Undo.RecordObject(baseMaterial, "Reduce base river stroke contrast");
                baseMaterial.SetFloat("_SurfaceDetail", .32f);
                EditorUtility.SetDirty(baseMaterial);
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[DarkFantasy] Open water overlay: 1 renderer, 156 triangles, 1 material, 1 mipmapped mask texture; existing shoreline and ships preserved. Scene awaits visual review/save.");
        }

        // Geometry-only refresh after an authored cliff toe changes. Preserve all material settings.
        public static void RebuildCoastalBoundary()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.name != "FranksConveyor")
                throw new InvalidOperationException("Requires idle FranksConveyor");
            var root = scene.GetRootGameObjects().Single(g => g.name == "Water | cliff breaking waves");
            var tr = root.transform.Find(ObjectName);
            if (!tr) throw new InvalidOperationException("Existing overlay required");
            var mesh = tr.GetComponent<MeshFilter>().sharedMesh;
            if (!mesh || mesh.vertexCount != 158) throw new InvalidOperationException("Unexpected overlay topology");
            Undo.RecordObject(mesh, "Fit open water to coastal toe");
            var vertices = mesh.vertices; var uv = mesh.uv;
            for (int row = 0; row < 79; row++)
            {
                float z = -220 + row * 5;
                float shore = WaterCliffWavesPass.CoastFootX(Mathf.Clamp(z, -150, 90)) + 8;
                vertices[row*2] = tr.InverseTransformPoint(new Vector3(shore,-29.65f,z));
                uv[row*2+1] = new Vector2(350-shore,z+220);
            }
            mesh.vertices = vertices; mesh.uv = uv; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh); AssetDatabase.SaveAssets();
        }

        static float Mask(float u, float v, float scale, float seed)
        {
            // Crossfade translated copies across a complete period; both tile seams match.
            float a = Mathf.PerlinNoise(seed+u*scale,seed+v*scale);
            float b = Mathf.PerlinNoise(seed+(u-1)*scale,seed+v*scale);
            float c = Mathf.PerlinNoise(seed+u*scale,seed+(v-1)*scale);
            float d = Mathf.PerlinNoise(seed+(u-1)*scale,seed+(v-1)*scale);
            return Mathf.Lerp(Mathf.Lerp(a,b,Mathf.SmoothStep(0,1,u)),Mathf.Lerp(c,d,Mathf.SmoothStep(0,1,u)),Mathf.SmoothStep(0,1,v));
        }
    }
}
