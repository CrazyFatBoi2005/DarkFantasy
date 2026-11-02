using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Imports supplied motion as a reusable humanoid source; does not replace procedural locomotion.</summary>
    public static class MeshyZombieMotionSetup
    {
        public const string MotionPath = "Assets/Game/Art/Animations/MeshyZombie/Meshy_Biped_All.fbx";

        [MenuItem("Dark Fantasy/Meshy Zombie/Import And Preview Supplied Motion")]
        public static void ImportAndValidate()
        {
            if (EditorApplication.isPlaying) throw new InvalidOperationException("Stop Play before importing motion.");
            AssetDatabase.Refresh();
            var importer = (ModelImporter)AssetImporter.GetAtPath(MotionPath);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.optimizeGameObjects = false;
            var clips = importer.defaultClipAnimations;
            if (clips.Length != 1) throw new InvalidDataException("Expected one combined source take.");
            clips[0].name = "Meshy_Biped_All";
            clips[0].loopTime = false;
            var motion = importer.defaultClipAnimations[0];
            motion.name = "Meshy_Biped_Motion"; motion.firstFrame = 1; motion.lastFrame = 20; motion.loopTime = false;
            importer.clipAnimations = new[] { clips[0], motion };
            importer.SaveAndReimport();
            var assets = AssetDatabase.LoadAllAssetsAtPath(MotionPath);
            var avatar = assets.OfType<Avatar>().FirstOrDefault();
            var clip = assets.OfType<AnimationClip>().FirstOrDefault(c => c.name == "Meshy_Biped_Motion");
            if (avatar == null || !avatar.isValid || !avatar.isHuman || clip == null || !clip.isHumanMotion)
                throw new InvalidOperationException("Supplied animation did not produce a valid humanoid avatar/clip.");
            Directory.CreateDirectory("output/meshy-zombie/motion");
            var bindings = AnimationUtility.GetCurveBindings(clip);
            File.WriteAllText("output/meshy-zombie/motion/import-validation.txt",
                $"Source avatar valid: {avatar.isValid}\nSource humanoid: {avatar.isHuman}\nClip: {clip.name}\nHuman motion: {clip.isHumanMotion}\nDuration: {clip.length:F3}s\nFrame rate: {clip.frameRate}\nCurve bindings: {bindings.Length}\nFirst curves: {string.Join(", ", bindings.Take(12).Select(b => b.propertyName))}\nRaw take retained: Meshy_Biped_All\nTrimmed useful frames: 1..20\nRuntime controllers changed: false\n");
            AssetDatabase.SaveAssets();
        }
    }
}
