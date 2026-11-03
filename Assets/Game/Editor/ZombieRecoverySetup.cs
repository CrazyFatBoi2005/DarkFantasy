using System.IO;
using System.Linq;
using System.Text;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace DarkFantasy.EditorTools
{
    public static class ZombieRecoverySetup
    {
        private static AnimationClip[] LoadClips() => new[] { "Stand_Up1", "push_up_to_idle" }
            .SelectMany(name => AssetDatabase.LoadAllAssetsAtPath("Assets/Game/Art/Animations/MeshyZombie/Separated/" + name + ".fbx"))
            .OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__preview__")).ToArray();

        public static void ValidateMeshyImports()
        {
            ConfigureMeshySkeletons();
            var clips = LoadClips();
            if (clips.Length != 2 || clips.Any(c => !c.isHumanMotion))
                throw new System.InvalidOperationException("Meshy recovery requires two humanoid clips.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab");
            var serialized = new SerializedObject(prefab.GetComponent<ZombieRecovery>());
            var refs = serialized.FindProperty("clips");
            if (refs.arraySize != 2) throw new System.InvalidOperationException("Recovery clips not assigned.");
            for (int i = 0; i < refs.arraySize; i++)
                if (!clips.Contains(refs.GetArrayElementAtIndex(i).objectReferenceValue as AnimationClip))
                    throw new System.InvalidOperationException("Recovery clip reference did not resolve.");
            Debug.Log("MESHY_RECOVERY_IMPORT_OK: " + string.Join(", ", clips.Select(c => c.name + " " + c.length + "s")));
        }

        [MenuItem("Dark Fantasy/Meshy Zombie/Configure Separate Animation Imports")]
        public static void ConfigureMeshySkeletons()
        {
            const string folder = "Assets/Game/Art/Animations/MeshyZombie/Separated";
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var human = importer.humanDescription;
                // Skinned exports add SmartRigArmature; use their actual rest hierarchy.
                human.skeleton = model.GetComponentsInChildren<Transform>(true)
                    .Select(t => new SkeletonBone { name = t.name, position = t.localPosition,
                        rotation = t.localRotation, scale = t.localScale }).ToArray();
                importer.humanDescription = human;
                importer.SaveAndReimport();
            }
        }

        private static void Wire(GameObject host, AnimationClip[] clips)
        {
            var recovery = host.GetComponent<ZombieRecovery>();
            if (recovery == null) recovery = host.AddComponent<ZombieRecovery>();
            // Both Meshy get-up clips are selected at runtime by the fallen pelvis pose.
            var serialized = new SerializedObject(recovery);
            var array = serialized.FindProperty("clips");
            array.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            serialized.FindProperty("duration").floatValue = 3f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(recovery);
        }

        [MenuItem("Dark Fantasy/Configure Animated Recovery")]
        public static void ConfigureRecoveryForTests()
        {
            AnimationClip[] clips = LoadClips();
            if (clips.Length != 2) throw new System.InvalidOperationException("Expected both Meshy get-up clips.");
            const string prefabPath = "Assets/Game/Prefabs/NetPlayer.prefab";
            GameObject prefab = PrefabUtility.LoadPrefabContents(prefabPath);
            try { Wire(prefab, clips); PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath); }
            finally { PrefabUtility.UnloadPrefabContents(prefab); }
            var scene = EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/DarkFantasy_Test.unity");
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (ZombieRagdoll ragdoll in root.GetComponentsInChildren<ZombieRagdoll>(true)) Wire(ragdoll.gameObject, clips);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Recovery wired: " + string.Join(", ", clips.Select(c => c.name + " " + c.length + "s")));
        }

        /// <summary>Isolated preview objects only; writes five external frames per source clip.</summary>
        public static void InspectClips()
        {
            const string folder = "Library/RecoveryValidation";
            Directory.CreateDirectory(folder);
            var report = new StringBuilder();
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject host = null;
            Camera camera = null;
            PlayableGraph graph = default;
            try
            {
                host = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Prefabs/NetPlayer.prefab"), preview);
                foreach (MonoBehaviour script in host.GetComponentsInChildren<MonoBehaviour>(true)) script.enabled = false;
                foreach (Camera child in host.GetComponentsInChildren<Camera>(true)) child.enabled = false;
                foreach (AudioListener listener in host.GetComponentsInChildren<AudioListener>(true)) listener.enabled = false;
                Transform physics = host.transform.Find("Ragdoll_Rig");
                if (physics != null) physics.gameObject.SetActive(false);
                Animator animator = host.GetComponentInChildren<Animator>();
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
                Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
                Transform left = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform right = animator.GetBoneTransform(HumanBodyBones.RightFoot);
                var cameraObject = new GameObject("Recovery preview camera");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraObject, preview);
                camera = cameraObject.AddComponent<Camera>();
                camera.scene = preview;
                camera.transform.position = new Vector3(4f, 2.2f, -4f);
                camera.transform.LookAt(new Vector3(0f, .8f, 0f));
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.15f, .16f, .18f);
                camera.orthographic = true;
                camera.orthographicSize = 1.8f;
                var lightObject = new GameObject("Recovery preview light");
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightObject, preview);
                lightObject.AddComponent<Light>().type = LightType.Directional;
                lightObject.transform.rotation = Quaternion.Euler(45f, -35f, 0f);
                graph = PlayableGraph.Create("Inspect recovery clips");
                graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                var output = AnimationPlayableOutput.Create(graph, "Preview", animator);
                foreach (AnimationClip clip in LoadClips())
                {
                    var playable = AnimationClipPlayable.Create(graph, clip);
                    playable.SetSpeed(0d);
                    output.SetSourcePlayable(playable);
                    for (int frame = 0; frame <= 4; frame++)
                    {
                        playable.SetTime(clip.length * frame / 4d);
                        graph.Evaluate(0f);
                        report.AppendLine($"{clip.name} length={clip.length:F3} time={clip.length * frame / 4f:F3} hips={hips.position} hipsRotation={hips.rotation.eulerAngles} head={head.position} feet={left.position}/{right.position}");
                        if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                            Capture(camera, folder + "/" + clip.name + "-" + frame + ".png");
                    }
                    graph.DestroyPlayable(playable);
                }
            }
            finally
            {
                if (graph.IsValid()) graph.Destroy();
                EditorSceneManager.ClosePreviewScene(preview);
                File.WriteAllText(folder + "/source-clips.txt", report.ToString());
            }
        }

        private static void Capture(Camera camera, string path)
        {
            RenderTexture old = RenderTexture.active;
            var target = new RenderTexture(800, 600, 24);
            var image = new Texture2D(800, 600, TextureFormat.RGB24, false);
            camera.targetTexture = target;
            try
            {
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, 800, 600), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = old;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(target);
            }
        }
    }
}
