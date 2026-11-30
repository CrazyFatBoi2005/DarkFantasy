using System;
using System.Linq;
using DarkFantasy.Cadence;
using DarkFantasy.FranksConveyor;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    public static partial class LowerConveyorCreatureArt
    {
        private static void ConfigurePresentation(GameObject root, string species, Animator animator, NightCargoSheepEyes eyes = null)
        {
            (float clipSpeed, float preferredSpeed) = species switch
            {
                "Owlbear" => (.236f, .45f),
                "Cockatrice" => (.399f, .54f),
                "RustMonster" => (.245f, .43f),
                BlinkDog => (ConveyorCreaturePresentation.CanineWalkClipSpeed, .54f),
                "Basilisk" => (.177f, .35f),
                _ => (.202f, .30f)
            };
            root.AddComponent<ConveyorCreaturePresentation>().Configure(animator, clipSpeed, preferredSpeed, eyes,
                (CargoCreatureSpecies)Enum.Parse(typeof(CargoCreatureSpecies), species));
            root.AddComponent<PoseCadenceHold>();
        }

        private static AnimationClip SaveSheepPose(string id, Transform animator, Transform head)
        {
            float length = id switch
            {
                "Inspect" => ConveyorCreaturePresentation.InspectionSeconds,
                "ReleaseReady" => ConveyorCreaturePresentation.ReleaseReadySeconds,
                "PenVariation" => ConveyorCreaturePresentation.PenVariationSeconds,
                "IdleVariation" => 1.6f,
                "Turn" => 1f,
                "Carried" => 2.75f,
                _ => 3.25f
            };
            string path = Folder + Sheep + id + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (!clip)
            {
                clip = new AnimationClip { name = id, frameRate = 24 };
                AssetDatabase.CreateAsset(clip, path);
            }
            clip.ClearCurves();

            var bones = animator.Find("Armature").GetComponentsInChildren<Transform>(true);
            const int samples = 13;
            foreach (var bone in bones)
            {
                string bind = AnimationUtility.CalculateTransformPath(bone, animator);
                var parent = bone.parent;
                Vector3 yaw = parent.InverseTransformDirection(animator.up);
                Vector3 pitch = parent.InverseTransformDirection(animator.right);
                Vector3 roll = parent.InverseTransformDirection(animator.forward);
                var rest = bone.localRotation;
                var poses = new Quaternion[samples];
                for (int frame = 0; frame < samples; frame++)
                {
                    float phase = (float)frame / (samples - 1);
                    Vector3 degrees = SheepBoneAngles(id, bone.name, bone == head, phase);
                    poses[frame] = Quaternion.AngleAxis(degrees.y, yaw) * Quaternion.AngleAxis(degrees.x, pitch)
                        * Quaternion.AngleAxis(degrees.z, roll) * rest;
                }
                for (int axis = 0; axis < 4; axis++)
                {
                    int a = axis;
                    WriteCurve(clip, bind, "m_LocalRotation." + "xyzw"[axis], length, poses.Select(rotation => rotation[a]).ToArray());
                }
                for (int axis = 0; axis < 3; axis++)
                {
                    WriteCurve(clip, bind, "m_LocalPosition." + "xyz"[axis], length, bone.localPosition[axis], bone.localPosition[axis]);
                    WriteCurve(clip, bind, "m_LocalScale." + "xyz"[axis], length, bone.localScale[axis], bone.localScale[axis]);
                }
            }

            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = LoopState(id);
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static Vector3 SheepBoneAngles(string pose, string bone, bool head, float phase)
        {
            const float tau = Mathf.PI * 2f;
            float wave = Mathf.Sin(phase * tau);
            float envelope = Mathf.Sin(phase * Mathf.PI);
            if (pose is "ReleaseReady" or "Carried")
            {
                float tuck = pose == "Carried" ? 1f : Mathf.SmoothStep(0, 1, phase);
                float breathing = pose == "Carried" ? wave : 0f;
                if (head) return new Vector3(-7f * tuck + 2.2f * breathing, 4f * breathing, -3f * tuck);
                if (bone == "chest") return new Vector3(1.5f * breathing, 0, 0);
                string leg = bone.StartsWith("R_", StringComparison.Ordinal) ? bone.Substring(2) : bone;
                float fold = leg switch
                {
                    "frontleg" => 24f,
                    "frontleg0" => -50f,
                    "frontleg1" => 22f,
                    "backleg" => -23f,
                    "backleg0" => 44f,
                    "backleg1" => -19f,
                    _ => 0f
                };
                return Vector3.right * (tuck * fold);
            }

            if (head)
            {
                if (pose == "Inspect")
                {
                    // The still head after the blink lets the small moving pupils carry the reveal.
                    float acknowledgement = Mathf.Sin(Mathf.PI * Mathf.Clamp01(phase / .34f));
                    return new Vector3(-4f * acknowledgement, -4f * acknowledgement, 0f);
                }
                if (pose is "IdleVariation" or "PenVariation" or "Turn")
                    return new Vector3(3f * envelope, -13f * wave * envelope, 2f * wave);
                return new Vector3(1.3f * wave, 2f * wave, 0f);
            }

            if (bone is "earend" or "R_earend")
            {
                float sign = bone == "R_earend" ? -1f : 1f;
                return Vector3.forward * (sign * 3f * wave * envelope);
            }
            if (bone == "chest" && (pose is "Idle" or "PenIdle"))
                return Vector3.right * (.95f * wave);
            return Vector3.zero;
        }
    }
}
