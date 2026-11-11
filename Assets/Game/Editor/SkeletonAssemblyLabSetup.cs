using System;
using System.Collections.Generic;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    public static class SkeletonAssemblyLabSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Tests/SkeletonAssemblyLab.unity";
        private const string Folder = "Assets/Game/Art/SkeletonAssembly";
        [MenuItem("Dark Fantasy/Skeleton/Open Assembly Lab")]
        public static void Open()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("[DarkFantasy] Assembly lab opened: " + scene.path + "; loaded=" + scene.isLoaded);
        }
        [MenuItem("Dark Fantasy/Skeleton/Build Assembly Lab")]
        public static void Build()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Stop Play before building the lab.");
            System.IO.Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sourceScene = EditorSceneManager.OpenPreviewScene("Assets/Game/Scenes/Tests/ReadablePixelLab.unity");
            GameObject template;
            try
            {
                var source = sourceScene.GetRootGameObjects().Single(g => g.name == "Player" && g.activeSelf);
                template = Object.Instantiate(source); SceneManager.MoveGameObjectToScene(template, SceneManager.GetActiveScene());
            }
            finally { EditorSceneManager.ClosePreviewScene(sourceScene); }
            SceneManager.MoveGameObjectToScene(template, scene); SceneManager.SetActiveScene(scene);
            template.name = "Skeleton A"; template.transform.position = new Vector3(-1, .1f, 0);
            Configure(template, 1);
            var second = Object.Instantiate(template); second.name = "Skeleton B"; second.transform.position = new Vector3(2, .1f, 0);
            var secondState = new SerializedObject(second.GetComponent<SkeletonBody>());
            secondState.FindProperty("offlineId").ulongValue = 2; secondState.ApplyModifiedPropertiesWithoutUndo();
            var target = Object.Instantiate(template); target.name = "Assembly target";
            target.transform.position = template.transform.position + template.transform.forward * 3f;
            var targetState = new SerializedObject(target.GetComponent<SkeletonBody>());
            targetState.FindProperty("offlineId").ulongValue = 3; targetState.ApplyModifiedPropertiesWithoutUndo();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Safe floor";
            floor.transform.position = new Vector3(0, -.25f, 0); floor.transform.localScale = new Vector3(18, .5f, 18);
            var light = new GameObject("Lab light").AddComponent<Light>(); light.type = LightType.Directional;
            light.intensity = 2; light.transform.rotation = Quaternion.Euler(45, -25, 0);
            RenderSettings.ambientLight = new Color(.35f, .35f, .4f);
            var coordinator = new GameObject("Skeleton authority"); coordinator.AddComponent<NetworkObject>(); var world = coordinator.AddComponent<SkeletonWorld>();
            var tuning = new SerializedObject(world); tuning.FindProperty("interactionDistance").floatValue = 4f; tuning.ApplyModifiedPropertiesWithoutUndo();
            var manager = new GameObject("Network manager").AddComponent<NetworkManager>();
            var transport = manager.gameObject.AddComponent<UnityTransport>(); manager.NetworkConfig.NetworkTransport = transport;
            manager.NetworkConfig.EnableSceneManagement = true;
            coordinator.AddComponent<SkeletonNetworkProbe>();
            var lab = coordinator.AddComponent<SkeletonAssemblyLab>();
            var settings = new SerializedObject(lab); var players = settings.FindProperty("players"); players.arraySize = 2;
            players.GetArrayElementAtIndex(0).objectReferenceValue = template.GetComponent<SkeletonBody>();
            players.GetArrayElementAtIndex(1).objectReferenceValue = second.GetComponent<SkeletonBody>();
            settings.FindProperty("assemblyTarget").objectReferenceValue = target.GetComponent<SkeletonBody>();
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath); AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Skeleton assembly lab: 2 intact players and one assembly target, 9 detachable parts, legs retained, one network authority.");
        }
        public static void BuildPlayer()
        {
            Build();
            BuildExistingPlayer("/tmp/SkeletonAssemblyLab.app");
        }

        internal static void BuildExistingPlayer(string destination)
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var microphone = settings.FindProperty("microphoneUsageDescription");
            if (microphone == null) throw new InvalidOperationException("Missing microphone description setting.");
            string microphoneDescription = microphone.stringValue;
            try
            {
                if (string.IsNullOrEmpty(microphoneDescription))
                    { microphone.stringValue = "Optional voice features; skeleton tests do not record audio."; settings.ApplyModifiedPropertiesWithoutUndo(); }
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ScenePath },
                    locationPathName = destination, target = BuildTarget.StandaloneOSX,
                    options = BuildOptions.Development });
                if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                    throw new InvalidOperationException("Skeleton lab player build failed: " + report.summary.result);
            }
            finally { settings.Update(); settings.FindProperty("microphoneUsageDescription").stringValue = microphoneDescription; settings.ApplyModifiedPropertiesWithoutUndo(); }

        }
        private static void Configure(GameObject host, ulong id)
        {
            if (!host.GetComponent<NetworkObject>()) host.AddComponent<NetworkObject>();
            var sync = host.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (!sync) sync = host.AddComponent<Unity.Netcode.Components.NetworkTransform>();
            sync.AuthorityMode = Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner;
            // NetPlayer assumes one owning body/view; the isolated lab assigns explicit participants.
            var existingNet = host.GetComponent<DarkFantasy.Net.NetPlayer>(); if (existingNet) Object.DestroyImmediate(existingNet);
            ConfigureSkeletonRig(host, id, Folder);
        }

        internal static void ConfigureSkeletonRig(GameObject host, ulong id, string meshFolder)
        {
            if (host.GetComponent<SkeletonBody>()) return;
            System.IO.Directory.CreateDirectory(meshFolder);
            AssetDatabase.Refresh();
            var model = host.GetComponentInChildren<Animator>();
            var skin = model.GetComponentsInChildren<SkinnedMeshRenderer>().OrderByDescending(r => r.sharedMesh.vertexCount).First();
            var sourceMesh = skin.sharedMesh;
            var armMeshes = Split(sourceMesh, skin.bones, model);
            skin.sharedMesh = SaveMesh(armMeshes[0], "Torso", meshFolder);
            var left = CopySkin(skin, SaveMesh(armMeshes[1], "LeftArm", meshFolder), "Left arm source");
            var right = CopySkin(skin, SaveMesh(armMeshes[2], "RightArm", meshFolder), "Right arm source");
            var body = host.AddComponent<SkeletonBody>(); var so = new SerializedObject(body);
            so.FindProperty("offlineId").ulongValue = id; so.FindProperty("model").objectReferenceValue = model;
            var parts = so.FindProperty("parts"); parts.arraySize = 3;
            var skull = host.GetComponentInChildren<WatcherFloatingSkull>().SkullRenderer;
            Renderer[] renderers = { skull, left, right };
            Transform[] sockets = { skull.transform, model.GetBoneTransform(HumanBodyBones.LeftUpperArm), model.GetBoneTransform(HumanBodyBones.RightUpperArm) };
            for (int i = 0; i < 3; i++)
            {
                var entry = parts.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("socket").objectReferenceValue = sockets[i];
                entry.FindPropertyRelative("visual").objectReferenceValue = renderers[i];
            }
            var rightHand = model.GetBoneTransform(HumanBodyBones.RightHand);
            var rightGrip = rightHand.Find("ItemSocket_R");
            if (!rightGrip) throw new InvalidOperationException("Existing normalized right-hand socket is required.");
            var leftHand = model.GetBoneTransform(HumanBodyBones.LeftHand);
            var leftGrip = leftHand.Find("ItemSocket_L");
            if (!leftGrip) { leftGrip = new GameObject("ItemSocket_L").transform; leftGrip.SetParent(leftHand, false); }
            leftGrip.localPosition = rightGrip.localPosition; leftGrip.localRotation = rightGrip.localRotation;
            leftGrip.localScale = rightGrip.localScale;
            so.FindProperty("leftGrip").objectReferenceValue = leftGrip;
            so.FindProperty("rightGrip").objectReferenceValue = rightGrip;
            so.FindProperty("viewCamera").objectReferenceValue = host.GetComponentInChildren<Camera>(); so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static SkinnedMeshRenderer CopySkin(SkinnedMeshRenderer source, Mesh mesh, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(source.transform.parent, false);
            go.transform.localPosition = source.transform.localPosition; go.transform.localRotation = source.transform.localRotation;
            go.transform.localScale = source.transform.localScale;
            var result = go.AddComponent<SkinnedMeshRenderer>(); result.sharedMesh = mesh; result.sharedMaterials = source.sharedMaterials;
            result.bones = source.bones; result.rootBone = source.rootBone; result.updateWhenOffscreen = true; return result;
        }
        private static Mesh SaveMesh(Mesh mesh, string name, string folder)
        {
            string path = folder + "/" + name + ".asset"; var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            mesh.name = name;
            if (old) { EditorUtility.CopySerialized(mesh, old); Object.DestroyImmediate(mesh); return old; }
            AssetDatabase.CreateAsset(mesh, path); return mesh;
        }
        private static Mesh[] Split(Mesh original, Transform[] bones, Animator model)
        {
            var left = model.GetBoneTransform(HumanBodyBones.LeftUpperArm); var right = model.GetBoneTransform(HumanBodyBones.RightUpperArm);
            int[] groups = new int[original.vertexCount]; var weights = original.boneWeights;
            for (int i = 0; i < groups.Length; i++)
            {
                var w = weights[i]; int bone = w.boneIndex0; float max = w.weight0;
                if (w.weight1 > max) { bone = w.boneIndex1; max = w.weight1; }
                if (w.weight2 > max) { bone = w.boneIndex2; max = w.weight2; }
                if (w.weight3 > max) bone = w.boneIndex3;
                groups[i] = bones[bone] == left || bones[bone].IsChildOf(left) ? 1 : bones[bone] == right || bones[bone].IsChildOf(right) ? 2 : 0;
            }
            var result = new[] { Object.Instantiate(original), Object.Instantiate(original), Object.Instantiate(original) };
            for (int sub = 0; sub < original.subMeshCount; sub++)
            {
                var lists = new[] { new List<int>(), new List<int>(), new List<int>() }; var triangles = original.GetTriangles(sub);
                for (int i = 0; i < triangles.Length; i += 3)
                {
                    int a = groups[triangles[i]], b = groups[triangles[i + 1]], c = groups[triangles[i + 2]];
                    int group = a == b || a == c ? a : b == c ? b : 0;
                    lists[group].Add(triangles[i]); lists[group].Add(triangles[i + 1]); lists[group].Add(triangles[i + 2]);
                }
                for (int group = 0; group < 3; group++) result[group].SetTriangles(lists[group], sub);
            }
            return result;
        }
    }
}
