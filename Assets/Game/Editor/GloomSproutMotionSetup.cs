using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>Imports the supplied native rig and clips without replacing their mesh or weights.</summary>
    public static class GloomSproutMotionSetup
    {
        public const string Folder = "Assets/Game/Art/Animations/GloomSprout";
        public const string BaseModelPath = Folder + "/Walking.fbx";
        public static readonly string[] ClipNames =
        {
            "Angry_Ground_Stomp", "Running", "Stand_Up2", "Stand_Up4", "Walking",
            "Wave_for_Help_2", "Zombie_Scream", "baseball_pitching", "mage_soell_cast_1",
            "mage_soell_cast_2", "mage_soell_cast_4", "mage_soell_cast_5", "mage_soell_cast_8",
            "run_fast_10_inplace", "run_fast_8_inplace"
        };

        public static AnimationClip LoadClip(string name) => AssetDatabase.LoadAllAssetsAtPath(
            Folder + "/" + name + ".fbx").OfType<AnimationClip>()
            .FirstOrDefault(clip => !clip.name.StartsWith("__preview__", StringComparison.Ordinal));

        public static bool ShouldLoop(string name) => name == "Walking" || name == "Running"
            || name == "run_fast_10_inplace" || name == "run_fast_8_inplace";

        /// <summary>Explicit entry point: never changes imports on editor startup.</summary>
        [MenuItem("Dark Fantasy/Gloom Sprout/Configure Native Motion Imports")]
        public static void ConfigureImports()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Stop Play before configuring Gloom Sprout imports.");
            AssetDatabase.Refresh();
            var baseModel = AssetDatabase.LoadAssetAtPath<GameObject>(BaseModelPath);
            if (baseModel == null) throw new InvalidDataException("Missing shared native base skeleton.");
            var bindSkeleton = BuildBindSkeleton(baseModel);
            foreach (string name in ClipNames) ConfigureImport(name, bindSkeleton);
            AssetDatabase.SaveAssets();
            ValidateImports();
        }

        private static void ConfigureImport(string name, SkeletonBone[] bindSkeleton)
        {
            string path = Folder + "/" + name + ".fbx";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) throw new FileNotFoundException("Missing supplied Gloom Sprout clip", path);
            // Read the actual FBX hierarchy, including SmartRigArmature, before constructing
            // the avatar. Copying another export's skeleton can silently discard all motion.
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null) throw new InvalidDataException("Cannot load Gloom Sprout hierarchy: " + path);
            var transforms = model.GetComponentsInChildren<Transform>(true);
            var byName = transforms.ToDictionary(t => t.name, t => t);
            var human = importer.humanDescription;
            human.human = BuildHumanMapping(byName);
            // All clips use the same SKIN BIND pose. Their model transforms contain the
            // first animated frame; using those as an avatar rest pose inverts get-up motion.
            human.skeleton = bindSkeleton.Select((bone, index) => new SkeletonBone
            {
                name = index == 0 ? model.name : bone.name, position = bone.position,
                rotation = bone.rotation, scale = bone.scale
            }).ToArray();
            human.upperArmTwist = .5f;
            human.lowerArmTwist = .5f;
            human.upperLegTwist = .5f;
            human.lowerLegTwist = .5f;
            human.armStretch = .05f;
            human.legStretch = .05f;
            human.feetSpacing = 0f;
            human.hasTranslationDoF = false;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.humanDescription = human;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            importer.isReadable = true; // RigMetrics measures the native skinned base at runtime.
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.animationCompression = ModelImporterAnimationCompression.Off;
            var clips = importer.defaultClipAnimations;
            if (clips.Length != 1) throw new InvalidDataException("Expected one take in " + path);
            // Preserve imported bounds: Blender's frame 1 corresponds to Unity's firstFrame 0.
            // Never trim using the source file name or assume every clip has the same duration.
            clips[0].name = name;
            clips[0].loopTime = ShouldLoop(name);
            clips[0].loopPose = ShouldLoop(name);
            clips[0].lockRootRotation = true;
            clips[0].lockRootHeightY = true;
            clips[0].lockRootPositionXZ = true;
            clips[0].keepOriginalOrientation = true;
            clips[0].keepOriginalPositionY = true;
            clips[0].keepOriginalPositionXZ = true;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        internal static SkeletonBone[] BuildBindSkeleton(GameObject model)
        {
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin == null || skin.sharedMesh == null || skin.bones.Length != skin.sharedMesh.bindposes.Length)
                throw new InvalidDataException("Native skin bind pose is incomplete.");
            var worlds = new Dictionary<Transform, Matrix4x4>();
            var bindposes = skin.sharedMesh.bindposes;
            for (int i = 0; i < skin.bones.Length; i++)
                if (skin.bones[i] != null)
                    worlds[skin.bones[i]] = skin.transform.localToWorldMatrix * bindposes[i].inverse;
            var transforms = model.GetComponentsInChildren<Transform>(true);
            // Unweighted helpers/end bones keep their LOCAL offset under the restored parent.
            foreach (var t in transforms)
                if (!worlds.ContainsKey(t))
                    worlds[t] = t.parent != null && worlds.TryGetValue(t.parent, out var parentBind)
                        ? parentBind * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale)
                        : t.localToWorldMatrix;
            return transforms.Select(t =>
            {
                Matrix4x4 world = worlds.TryGetValue(t, out var value) ? value : t.localToWorldMatrix;
                Matrix4x4 parent = t.parent == null ? Matrix4x4.identity
                    : worlds.TryGetValue(t.parent, out var parentWorld) ? parentWorld : t.parent.localToWorldMatrix;
                Matrix4x4 local = parent.inverse * world;
                return new SkeletonBone { name = t.name, position = local.GetColumn(3),
                    rotation = local.rotation, scale = local.lossyScale };
            }).ToArray();
        }

        private static HumanBone[] BuildHumanMapping(Dictionary<string, Transform> bones)
        {
            var result = new List<HumanBone>();
            void Add(HumanBodyBones slot, string source)
            {
                string bone = "mixamorig:" + source;
                if (!bones.ContainsKey(bone))
                {
                    if (HumanTrait.RequiredBone((int)slot))
                        throw new InvalidDataException("Missing required Gloom Sprout bone: " + bone);
                    return;
                }
                result.Add(new HumanBone { boneName = bone, humanName = HumanTrait.BoneName[(int)slot],
                    limit = new HumanLimit { useDefaultValues = true } });
            }
            Add(HumanBodyBones.Hips, "Hips");
            Add(HumanBodyBones.Spine, "Spine");
            Add(HumanBodyBones.Chest, "Spine1");
            Add(HumanBodyBones.UpperChest, "Spine2");
            Add(HumanBodyBones.Neck, "Neck");
            Add(HumanBodyBones.Head, "Head");
            Add(HumanBodyBones.LeftShoulder, "LeftShoulder");
            Add(HumanBodyBones.RightShoulder, "RightShoulder");
            Add(HumanBodyBones.LeftUpperArm, "LeftArm");
            Add(HumanBodyBones.RightUpperArm, "RightArm");
            Add(HumanBodyBones.LeftLowerArm, "LeftForeArm");
            Add(HumanBodyBones.RightLowerArm, "RightForeArm");
            Add(HumanBodyBones.LeftHand, "LeftHand");
            Add(HumanBodyBones.RightHand, "RightHand");
            Add(HumanBodyBones.LeftUpperLeg, "LeftUpLeg");
            Add(HumanBodyBones.RightUpperLeg, "RightUpLeg");
            Add(HumanBodyBones.LeftLowerLeg, "LeftLeg");
            Add(HumanBodyBones.RightLowerLeg, "RightLeg");
            Add(HumanBodyBones.LeftFoot, "LeftFoot");
            Add(HumanBodyBones.RightFoot, "RightFoot");
            Add(HumanBodyBones.LeftToes, "LeftToeBase");
            Add(HumanBodyBones.RightToes, "RightToeBase");
            foreach (string side in new[] { "Left", "Right" })
                foreach (string finger in new[] { "Thumb", "Index", "Middle", "Ring", "Little" })
                    for (int segment = 1; segment <= 3; segment++)
                    {
                        string joint = new[] { "Proximal", "Intermediate", "Distal" }[segment - 1];
                        var slot = (HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), side + finger + joint);
                        Add(slot, side + "Hand" + (finger == "Little" ? "Pinky" : finger) + segment);
                    }
            // headfront is a rig helper, not an eye; mapping it as LeftEye deforms the face.
            return result.ToArray();
        }

        /// <summary>Import-only checks, no gameplay run or visual acceptance.</summary>
        public static void ValidateImports()
        {
            var report = new List<string>();
            foreach (string name in ClipNames)
            {
                string path = Folder + "/" + name + ".fbx";
                var assets = AssetDatabase.LoadAllAssetsAtPath(path);
                var avatar = assets.OfType<Avatar>().FirstOrDefault();
                var clip = LoadClip(name);
                if (avatar == null || !avatar.isValid || !avatar.isHuman || clip == null || !clip.isHumanMotion
                    || clip.length <= 0f || clip.isLooping != ShouldLoop(name))
                    throw new InvalidDataException("Invalid Gloom Sprout humanoid import: " + name);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var skin = model.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (skin == null || skin.sharedMesh == null || skin.sharedMesh.triangles.Length / 3 != 1544)
                    throw new InvalidDataException("Supplied Gloom Sprout mesh changed: " + name);
                var animator = model.GetComponent<Animator>();
                if (animator == null || animator.GetBoneTransform(HumanBodyBones.LeftIndexDistal) == null
                    || animator.GetBoneTransform(HumanBodyBones.RightIndexDistal) == null
                    || animator.GetBoneTransform(HumanBodyBones.LeftMiddleIntermediate) == null
                    || animator.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate) == null)
                    throw new InvalidDataException("Finger avatar mapping missing: " + name);
                report.Add($"{name}: seconds={clip.length:F6} fps={clip.frameRate:F3} loop={clip.isLooping} "
                    + $"human={clip.isHumanMotion} triangles={skin.sharedMesh.triangles.Length / 3} bones={skin.bones.Length}");
            }
            Directory.CreateDirectory("output/gloom-sprout");
            File.WriteAllLines("output/gloom-sprout/import-validation.txt", report);
            Debug.Log("GLOOM_SPROUT_IMPORT_OK\n" + string.Join("\n", report));
        }
    }
}
