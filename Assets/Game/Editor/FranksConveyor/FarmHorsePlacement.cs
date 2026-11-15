using System;
using System.IO;
using System.Linq;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Paths;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class FarmHorsePlacement
    {
        private const string Scene = "Assets/Game/Scenes/FranksConveyor.unity";
        private const string Horse = "Assets/Game/Art/Models/Horse/";
        private const string Pale = "Assets/Game/Art/Models/PaleHorse/";

        public static void Apply()
        {
            var scene = EditorSceneManager.OpenScene(Scene);
            var wagon = Object.FindAnyObjectByType<FarmRoadWagon>();
            var data = new SerializedObject(wagon);
            var vehicle = (Transform)data.FindProperty("vehicle").objectReferenceValue;
            var team = vehicle.Find("Draught horse");
            var ground = Object.FindObjectsByType<WaypointPath>().Single(p => p.name == "Main approach").GroundColliders.Single();
            var walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(Horse + "Horse_Walk_8FPS.anim");
            Physics.SyncTransforms();
            var route = FindFrontRoute(ground);
            CaptureWagon(wagon, vehicle, "wagon-before");
            CaptureFront(null, route[0], "approach-before");
            if (!team.Find("Horse"))
            {
                foreach (var part in team.Cast<Transform>().ToArray())
                    if (!part.name.EndsWith(" trace", StringComparison.Ordinal) &&
                        !part.name.EndsWith(" collar", StringComparison.Ordinal) &&
                        part.name != "Breast strap")
                        Object.DestroyImmediate(part.gameObject);
                var brown = Attach(Horse + "Horse.prefab", team, 1.52f);
                wagon.ConfigureHorse(team, null, Array.Empty<Transform>(), Array.Empty<Transform>());
                wagon.ConfigureRiggedHorse(brown, walk);
            }
            var loose = GameObject.Find("Pale horse | front approach") ?? new GameObject("Pale horse | front approach");
            var roamer = loose.GetComponent<FarmRoamingHorse>();
            if (!roamer)
            {
                roamer = loose.AddComponent<FarmRoamingHorse>();
                roamer.Configure(Attach(PalePrefab(), loose.transform, 1f), walk, route);
            }
            // Keep the saved authored scene at its default wagon transform; review captures don't move scene objects on disk.
            Debug.Log($"[Farm horses] {route.Length} grounded outside points; x {route.Min(p => p.x):F1}..{route.Max(p => p.x):F1}, z {route.Min(p => p.z):F1}..{route.Max(p => p.z):F1}.");
            roamer.ApplyTime(0);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the farm horses.");
            CaptureWagon(wagon, vehicle, "wagon-after");
            CaptureFront(roamer, route[0], "approach-after");
        }

        private static Animator Attach(string prefab, Transform parent, float scale)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(prefab));
            root.transform.SetParent(parent, false);
            root.transform.localScale = Vector3.one * scale;
            // The shared FBX faces local +Z. Its hoof plane is 2.7 cm above the source pivot.
            root.transform.localPosition = Vector3.down * (.027f * scale);
            var animator = root.GetComponentInChildren<Animator>();
            animator.enabled = false;
            return animator;
        }

        private static string PalePrefab()
        {
            string prefab = Pale + "PaleHorse.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(prefab)) return prefab;
            string path = Pale + "PaleHorse.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
            string texturePath = Pale + "PaleHorse_Albedo.png";
            var texture = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            texture.filterMode = FilterMode.Point;
            texture.SaveAndReimport();
            var material = new Material(AssetDatabase.LoadAssetAtPath<Material>(Horse + "Horse.mat"));
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            AssetDatabase.CreateAsset(material, Pale + "PaleHorse.mat");
            var root = new GameObject("Pale horse");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            model.transform.SetParent(root.transform, false);
            var animator = model.GetComponent<Animator>();
            if (!animator) animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Horse + "Horse.controller");
            animator.applyRootMotion = false;
            foreach (var renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, prefab);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static Vector3[] FindFrontRoute(Collider ground)
        {
            // The entry threshold is at z=-5.6. Stay forward of it and outside the carriage road.
            foreach (var side in new[] { 1f, -1f })
                foreach (float x in new[] { 6.8f, 5.5f, 8.1f })
                    foreach (float z in new[] { -14f, -17f, -20f })
                    {
                        const int count = 48;
                        var route = new Vector3[count + 1];
                        bool valid = true;
                        for (int i = 0; i < count; i++)
                        {
                            float angle = i * (2 * Mathf.PI / count);
                            var p = new Vector3(side * (x + 1.45f * Mathf.Cos(angle)), 40, z + 3.1f * Mathf.Sin(angle));
                            if (Mathf.Abs(p.x - TerrainRemodelPass.HillRoadCentre(p.z)) < 2.55f ||
                                !ground.Raycast(new Ray(p, Vector3.down), out var hit, 100) ||
                                Vector3.Angle(hit.normal, Vector3.up) > 24 ||
                                Physics.OverlapCapsule(hit.point + Vector3.up * .45f, hit.point + Vector3.up * 1.15f,
                                    .37f, ~0, QueryTriggerInteraction.Ignore).Any(c => c != ground))
                            { valid = false; break; }
                            route[i] = hit.point + Vector3.up * .018f;
                        }
                        if (!valid) continue;
                        route[^1] = route[0];
                        return route;
                    }
            throw new InvalidOperationException("No clear walk loop outside the farm entrance.");
        }

        private static void CaptureWagon(FarmRoadWagon wagon, Transform vehicle, string name)
        {
            bool active = vehicle.gameObject.activeSelf;
            var position = vehicle.position;
            var rotation = vehicle.rotation;
            try
            {
                vehicle.gameObject.SetActive(true);
                wagon.ApplyVisual(44, out _, out _);
                Capture(vehicle.TransformPoint(new Vector3(6.1f, 2.4f, 5.9f)), vehicle.TransformPoint(new Vector3(0, .85f, 1.6f)), name);
            }
            finally
            {
                vehicle.SetPositionAndRotation(position, rotation);
                vehicle.gameObject.SetActive(active);
            }
        }

        private static void CaptureFront(FarmRoamingHorse roamer, Vector3 point, string name)
        {
            if (roamer) roamer.ApplyTime(.45);
            Capture(point + new Vector3(4, 1.65f, -5.4f), point + Vector3.up * 1.05f, name);
        }

        private static void Capture(Vector3 from, Vector3 look, string name)
        {
            var camera = new GameObject("Horse evidence camera").AddComponent<Camera>();
            var pixels = new RenderTexture(1400, 788, 24);
            var image = new Texture2D(pixels.width, pixels.height, TextureFormat.RGB24, false);
            var former = RenderTexture.active;
            try
            {
                camera.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from));
                camera.fieldOfView = 53;
                camera.targetTexture = pixels;
                camera.Render();
                RenderTexture.active = pixels;
                image.ReadPixels(new Rect(0, 0, pixels.width, pixels.height), 0, 0);
                image.Apply();
                Directory.CreateDirectory("docs/testing/farm-horses");
                File.WriteAllBytes($"docs/testing/farm-horses/{name}.png", image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = former;
                Object.DestroyImmediate(camera.gameObject);
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(image);
            }
        }
    }
}
