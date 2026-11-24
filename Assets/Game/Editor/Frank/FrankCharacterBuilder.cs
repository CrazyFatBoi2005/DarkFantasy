using System;
using System.IO;
using System.Linq;
using DarkFantasy.Frank;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Brings Frank into the game as a character animated by motion-capture clips.
    ///
    /// Source: the approved Meshy model with its 23-bone rig (Frank_Test_Walk.glb, the walk review asset). Its bones carry
    /// humanoid names (Hips, Spine, Chest, Neck, Head, arms, legs), so a humanoid Avatar is built from them, with the arms and
    /// legs first straightened into a true T-pose (the same fix as the Watcher's clip Avatar). Through that Avatar Frank plays
    /// the project's library clips: Breathing Idle and Walking. The hunt walk is the same Walking clip with a thin layer in
    /// <see cref="FrankCharacter"/>.
    ///
    /// Output: Assets/Game/Art/Frank/ (Avatar, controller), Assets/Game/Prefabs/Frank.prefab, Frank installed in FranksConveyor
    /// on the existing silhouette proxy (which keeps its name, position and dialogue, so every farm script still finds it), and
    /// the lab scene Assets/Game/Scenes/Tests/FrankLab.unity.
    ///
    /// Batch: Unity -batchmode -quit -projectPath . -executeMethod DarkFantasy.EditorTools.FrankCharacterBuilder.BuildAll
    /// </summary>
    public static class FrankCharacterBuilder
    {
        public const string Folder = "Assets/Game/Art/Frank";
        public const string AvatarPath = Folder + "/FrankAvatar.asset";
        public const string ControllerPath = Folder + "/Frank.controller";
        public const string PrefabPath = "Assets/Game/Prefabs/Frank.prefab";
        public const string LabScenePath = "Assets/Game/Scenes/Tests/FrankLab.unity";
        public const string FarmScenePath = "Assets/Game/Scenes/FranksConveyor.unity";
        public const string ProxyName = "Frank | silhouette proxy";
        public const string ModelPath = FrankWalkReviewBuilder.AssetRoot + "/Frank_Test_Walk.glb";
        public const string MaterialPath = FrankWalkReviewBuilder.StaticAssetRoot + "/Frank_Matte_0.mat";
        public const string IdleClipPath = "Assets/Game/Art/Watcher/Motion/Breathing Idle.fbx";
        public const string WalkClipPath = "Assets/Game/Art/Watcher/Motion/Walking.fbx";
        public const float Height = 2.2f;

        private static readonly (HumanBodyBones bone, string name)[] Bones =
        {
            (HumanBodyBones.Hips, "Hips"), (HumanBodyBones.Spine, "Spine"), (HumanBodyBones.Chest, "Chest"),
            (HumanBodyBones.Neck, "Neck"), (HumanBodyBones.Head, "Head"),
            (HumanBodyBones.LeftUpperLeg, "LeftUpperLeg"), (HumanBodyBones.LeftLowerLeg, "LeftLowerLeg"), (HumanBodyBones.LeftFoot, "LeftFoot"), (HumanBodyBones.LeftToes, "LeftToes"),
            (HumanBodyBones.RightUpperLeg, "RightUpperLeg"), (HumanBodyBones.RightLowerLeg, "RightLowerLeg"), (HumanBodyBones.RightFoot, "RightFoot"), (HumanBodyBones.RightToes, "RightToes"),
            (HumanBodyBones.LeftUpperArm, "LeftUpperArm"), (HumanBodyBones.LeftLowerArm, "LeftLowerArm"), (HumanBodyBones.LeftHand, "LeftHand"),
            (HumanBodyBones.RightUpperArm, "RightUpperArm"), (HumanBodyBones.RightLowerArm, "RightLowerArm"), (HumanBodyBones.RightHand, "RightHand"),
        };

        [MenuItem("Dark Fantasy/Frank/Build Frank Character, Install On Farm And Lab")]
        public static void BuildAll()
        {
            BuildPrefab();
            InstallOnFarm();
            BuildLab();
            AssetDatabase.SaveAssets();
            Debug.Log("[Frank] Character built, installed on the farm, lab written.");
        }

        // ------------------------------------------------------------------ prefab

        [MenuItem("Dark Fantasy/Frank/Build Frank Prefab")]
        public static GameObject BuildPrefab()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game/Art", "Frank");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (model == null || material == null) throw new InvalidOperationException("Frank model or material missing: " + ModelPath);

            var root = new GameObject("Frank");
            try
            {
                var visual = MakeVisual(model, material, root.transform);
                var avatar = BuildAvatar(model, material);
                var idle = LoadClip(IdleClipPath);
                var walk = LoadClip(WalkClipPath);
                var controller = BuildController(idle, walk);

                var animator = visual.AddComponent<Animator>();
                animator.avatar = avatar;
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var character = visual.AddComponent<FrankCharacter>();
                var so = new SerializedObject(character);
                // Humanoid clip speeds are in units of a body of human scale 1; the character multiplies by its own scale.
                float speed = walk.averageSpeed.magnitude;
                so.FindProperty("walkClipSpeed").floatValue = speed > .1f ? speed : 1.4f;
                so.ApplyModifiedPropertiesWithoutUndo();
                visual.AddComponent<FrankDialogueHead>();
                FrankPresentationSetup.Configure(character);

                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return prefab;
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        /// <summary>The model, unpacked, with its legacy animation removed, the approved material, 2.2 m tall, facing +Z, feet at 0.</summary>
        private static GameObject MakeVisual(GameObject model, Material material, Transform parent)
        {
            // The Animator lives on a clean object at the feet; the model keeps its own offset, turn and scale underneath. A humanoid
            // body is placed relative to the Animator's object, so an offset on that object would lift Frank off the ground.
            var wrapper = new GameObject("Frank_Visual");
            wrapper.transform.SetParent(parent, false);
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(model);
            PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            visual.name = "Frank_Model";
            visual.transform.SetParent(wrapper.transform, false);
            foreach (var legacy in visual.GetComponentsInChildren<Animation>(true)) UnityEngine.Object.DestroyImmediate(legacy);
            foreach (var skin in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.sharedMaterials = Enumerable.Repeat(material, skin.sharedMaterials.Length).ToArray();
                skin.updateWhenOffscreen = true;
            }
            var foot = Find(visual.transform, "LeftFoot"); var toes = Find(visual.transform, "LeftToes");
            if (foot != null && toes != null)
            {
                Vector3 forward = Vector3.ProjectOnPlane(toes.position - foot.position, Vector3.up);
                if (forward.sqrMagnitude > 1e-6f) visual.transform.rotation = Quaternion.FromToRotation(forward.normalized, Vector3.forward) * visual.transform.rotation;
            }
            var bounds = Bounds(visual);
            visual.transform.localScale *= Height / bounds.size.y;
            bounds = Bounds(visual);
            visual.transform.position -= new Vector3(bounds.center.x - parent.position.x, bounds.min.y - parent.position.y, bounds.center.z - parent.position.z);
            return wrapper;
        }

        private static Bounds Bounds(GameObject root)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var b = renderers[0].bounds;
            foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
            return b;
        }

        private static Transform Find(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        /// <summary>Humanoid Avatar from a separate copy of the model, arms and legs straightened into a T-pose first.</summary>
        public static Avatar BuildAvatar(GameObject model, Material material)
        {
            var holder = new GameObject("Frank avatar source") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var visual = MakeVisual(model, material, holder.transform);
                Transform B(string n) => Find(visual.transform, n);
                Straighten(B("LeftUpperArm"), B("LeftLowerArm"), B("LeftHand"), Vector3.left);
                Straighten(B("RightUpperArm"), B("RightLowerArm"), B("RightHand"), Vector3.right);
                Straighten(B("LeftUpperLeg"), B("LeftLowerLeg"), B("LeftFoot"), Vector3.down);
                Straighten(B("RightUpperLeg"), B("RightLowerLeg"), B("RightFoot"), Vector3.down);
                var description = new HumanDescription
                {
                    human = Bones.Select(b => new HumanBone { humanName = HumanTrait.BoneName[(int)b.bone], boneName = b.name, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                    skeleton = visual.GetComponentsInChildren<Transform>(true)
                        .Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                    upperArmTwist = .5f, lowerArmTwist = .5f, upperLegTwist = .5f, lowerLegTwist = .5f,
                    armStretch = .05f, legStretch = .05f, feetSpacing = 0f, hasTranslationDoF = false,
                };
                var built = AvatarBuilder.BuildHumanAvatar(visual, description);
                UnityEngine.Object.DestroyImmediate(visual);
                if (built == null || !built.isValid || !built.isHuman) throw new InvalidOperationException("Frank's humanoid Avatar could not be built.");
                built.name = "FrankAvatar";
                var existing = AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
                if (existing == null) { AssetDatabase.CreateAsset(built, AvatarPath); return built; }
                EditorUtility.CopySerialized(built, existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                UnityEngine.Object.DestroyImmediate(built);
                return existing;
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        private static void Straighten(Transform upper, Transform middle, Transform end, Vector3 direction)
        {
            if (upper == null || middle == null || end == null) return;
            Point(upper, middle, direction);
            Point(middle, end, direction);
        }

        private static void Point(Transform bone, Transform child, Vector3 direction)
        {
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < 1e-10f) return;
            bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
        }

        private static AnimationClip LoadClip(string path)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) throw new InvalidOperationException("No clip in " + path);
            return clip;
        }

        private static AnimatorController BuildController(AnimationClip idle, AnimationClip walk)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var machine = controller.layers[0].stateMachine;
            // No transitions: FrankCharacter picks the state from the measured speed and cross-fades.
            var idleState = machine.AddState(FrankCharacter.IdleState, new Vector3(260f, 60f));
            idleState.motion = idle;
            var walkState = machine.AddState(FrankCharacter.WalkState, new Vector3(260f, 140f));
            walkState.motion = walk;
            machine.defaultState = idleState;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssetIfDirty(controller);
            return controller;
        }

        // ------------------------------------------------------------------ farm

        [MenuItem("Dark Fantasy/Frank/Install Frank On The Farm")]
        public static void InstallOnFarm()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var scene = EditorSceneManager.OpenScene(FarmScenePath, OpenSceneMode.Single);
            var proxy = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == ProxyName);
            if (proxy == null) throw new InvalidOperationException("No '" + ProxyName + "' in " + FarmScenePath);
            foreach (Transform child in proxy.Cast<Transform>().ToArray())
                if (PrefabUtility.GetCorrespondingObjectFromSource(child.gameObject) == prefab) UnityEngine.Object.DestroyImmediate(child.gameObject);

            // The proxy stays as the anchor every farm script moves and finds by name; only its stand-in look is hidden.
            foreach (var r in proxy.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            var frank = (GameObject)PrefabUtility.InstantiatePrefab(prefab, proxy);
            frank.name = "Frank";
            frank.transform.localPosition = Vector3.zero;
            frank.transform.localRotation = Quaternion.identity;
            // Feet on the ground under the proxy (its pivot floats half a metre up, matching the chase code).
            Physics.SyncTransforms();
            float ground = proxy.position.y - .5f;
            foreach (var hit in Physics.RaycastAll(proxy.position + Vector3.up * 1.5f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!hit.collider.transform.IsChildOf(proxy)) { ground = hit.point.y; break; }
            frank.transform.position = new Vector3(proxy.position.x, ground, proxy.position.z);

            // The greeting portrait looks at the real face now.
            var npc = proxy.GetComponent<DarkFantasy.Dialogue.WorkerDialogueNpc>();
            var head = frank.GetComponentInChildren<Animator>()?.GetBoneTransform(HumanBodyBones.Head);
            if (npc != null && head != null)
            {
                var so = new SerializedObject(npc);
                so.FindProperty("faceTarget").objectReferenceValue = head;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        // ------------------------------------------------------------------ lab

        [MenuItem("Dark Fantasy/Frank/Build Frank Lab")]
        public static void BuildLab()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Floor"; floor.transform.localScale = new Vector3(6f, 1f, 6f);
            var light = new GameObject("Moon").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.1f; light.color = new Color(.8f, .86f, 1f);
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var fill = new GameObject("Lantern").AddComponent<Light>();
            fill.type = LightType.Point; fill.range = 14f; fill.intensity = 6f; fill.color = new Color(1f, .78f, .5f);
            fill.transform.position = new Vector3(0f, 3f, 0f);

            var actor = new GameObject("Frank Actor");
            var frank = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath), actor.transform);
            frank.name = "Frank";
            actor.AddComponent<FrankLabDriver>();

            var player = AssetDatabase.LoadAssetAtPath<GameObject>(SharedPlayer.Path);
            if (player != null)
            {
                var p = (GameObject)PrefabUtility.InstantiatePrefab(player, scene);
                p.transform.SetPositionAndRotation(new Vector3(0f, .05f, -9f), Quaternion.identity);
            }
            EditorSceneManager.SaveScene(scene, LabScenePath);
        }
    }
}
