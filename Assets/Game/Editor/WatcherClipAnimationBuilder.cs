using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Builds the Watcher's Animator Controller from the motion-capture clips in
    /// Assets/Game/Art/Watcher/Motion. Run it from Dark Fantasy → Watcher → Build Clip Animation after clips are added
    /// or replaced. It sets the import options of each clip, measures the ground speed each movement loop was
    /// recorded at, writes the controller and the WatcherMotionSet asset, and logs the slots that still have no clip.
    /// </summary>
    public static class WatcherClipAnimationBuilder
    {
        public const string MotionFolder = "Assets/Game/Art/Watcher/Motion";
        public const string OutputFolder = "Assets/Game/Art/Watcher/Animation";
        public const string ControllerPath = OutputFolder + "/Watcher.controller";
        public const string MotionSetPath = OutputFolder + "/WatcherMotionSet.asset";
        public const string ModelPath = "Assets/Game/Art/Watcher/WatcherPlayer.fbx";
        public const string AvatarPath = OutputFolder + "/WatcherClipAvatar.asset";

        public enum SlotKind { Idle, Moving, Turn, Jump, Fall, Land }

        public readonly struct Slot
        {
            public readonly string Id;
            public readonly SlotKind Kind;
            /// <summary>File names (without extension) that fill this slot. Case, spaces and underscores are ignored.</summary>
            public readonly string[] FileNames;
            public Slot(string id, SlotKind kind, params string[] fileNames) { Id = id; Kind = kind; FileNames = fileNames; }
        }

        /// <summary>
        /// The clip slots. File names are the builder's own name first, then the names the clips have in the Mixamo
        /// library. Sideways clips and the turn are recorded for the left side only; the right side is their mirrored
        /// copy, so both sides move the same way.
        /// </summary>
        public static readonly Slot[] Slots =
        {
            new Slot("Idle", SlotKind.Idle, "Idle", "Breathing Idle", "Standing Idle"),
            new Slot("WalkForward", SlotKind.Moving, "WalkForward", "Walking"),
            new Slot("RunForward", SlotKind.Moving, "RunForward", "Running"),
            new Slot("SprintForward", SlotKind.Moving, "SprintForward", "FastRun", "Fast Run"),
            new Slot("WalkBackward", SlotKind.Moving, "WalkBackward", "Walking Backwards Plain", "Walking Backward"),
            new Slot("RunBackward", SlotKind.Moving, "RunBackward", "Jog Backward"),
            new Slot("SprintBackward", SlotKind.Moving, "SprintBackward", "Running Backward"),
            new Slot("JogStrafeLeft", SlotKind.Moving, "JogStrafeLeft", "Jog Strafe Left"),
            new Slot("RunStrafeLeft", SlotKind.Moving, "RunStrafeLeft", "Left Strafe"),
            new Slot("TurnLeft", SlotKind.Turn, "TurnLeft", "Left Turn 90", "Standing Turn Left 90", "Left Turn"),
            new Slot("JumpStanding", SlotKind.Jump, "JumpStanding", "Standing Jump"),
            new Slot("JumpRunning", SlotKind.Jump, "JumpRunning", "Running Jump"),
            new Slot("Fall", SlotKind.Fall, "Fall", "Falling Idle"),
            new Slot("Land", SlotKind.Land, "Land", "Falling To Landing"),
            new Slot("LandHard", SlotKind.Land, "LandHard", "Hard Landing"),
            new Slot("Vault", SlotKind.Jump, "Vault", "Vault Over Box"),
            new Slot("LandRunning", SlotKind.Land, "LandRunning", "Running Jump Landing", "Standing Jump Running Landing"),
        };

        public const string MirroredSuffix = "Mirrored";
        /// <summary>Two clips closer than this in ground velocity (m/s) count as the same movement.</summary>
        public const float MirrorSpeedGap = .4f;

        private sealed class Measured
        {
            public string Slot, Path, ClipName, Mirror;
            public Vector2 Velocity;
            public float Length, LeftPhase, RightPhase, ChestYaw;
        }

        public sealed class Report
        {
            public readonly List<string> Found = new List<string>();
            public readonly List<string> Missing = new List<string>();
            public bool IdleIsPlaceholder;
            public WatcherMotionSet MotionSet;
        }

        [MenuItem("Dark Fantasy/Watcher/Build Clip Animation")]
        public static void BuildFromMenu()
        {
            var report = Build();
            Debug.Log("[DarkFantasy] Watcher clip animation built. Clips: " + string.Join(", ", report.Found)
                      + (report.Missing.Count > 0 ? ". No clip yet for: " + string.Join(", ", report.Missing) : ".")
                      + (report.IdleIsPlaceholder ? " The idle is a stand-in from another character." : ""));
        }

        public static Report Build()
        {
            var report = new Report();
            if (!AssetDatabase.IsValidFolder(OutputFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(OutputFolder).Replace('\\', '/'), Path.GetFileName(OutputFolder));
            var files = FindFiles();
            var chosen = new Dictionary<string, string>();
            foreach (var slot in Slots)
            {
                string path = slot.FileNames.Select(name => files.TryGetValue(Normalize(name), out var p) ? p : null).FirstOrDefault(p => p != null);
                if (path == null) { report.Missing.Add(slot.Id); continue; }
                chosen[slot.Id] = path;
                report.Found.Add(slot.Id);
            }
            foreach (var slot in Slots)
            {
                if (!chosen.TryGetValue(slot.Id, out var path)) continue;
                bool loop = slot.Kind == SlotKind.Idle || slot.Kind == SlotKind.Moving || slot.Kind == SlotKind.Fall;
                // A turn keeps its rotation as root motion: the pose then steps in place and the code turns the body.
                ConfigureImport(path, loop, slot.Id, slot.Kind == SlotKind.Turn ? true : (bool?)null, slot.Kind != SlotKind.Turn);
            }

            var avatar = BuildClipAvatar();
            var measured = new List<Measured>();
            var actions = new List<WatcherMotionSet.ActionClip>();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var sampler = UnityEngine.Object.Instantiate(model);
            sampler.hideFlags = HideFlags.HideAndDontSave;
            sampler.GetComponent<Animator>().avatar = avatar;
            try
            {
                // Measure each movement loop on the Watcher body.
                foreach (var slot in Slots)
                {
                    if (slot.Kind != SlotKind.Moving || !chosen.TryGetValue(slot.Id, out var path)) continue;
                    var clip = LoadClip(path, slot.Id);
                    if (clip == null) continue;
                    var entry = new Measured { Slot = slot.Id, Path = path, ClipName = slot.Id, Length = clip.length };
                    entry.Velocity = MeasureGroundVelocity(sampler, clip, out entry.LeftPhase, out entry.RightPhase);
                    entry.ChestYaw = MeasureChestYaw(sampler, clip);
                    measured.Add(entry);
                }

                // A clip that plays once must start facing straight ahead, like the stand it starts from.
                foreach (var slot in Slots)
                {
                    if (slot.Kind == SlotKind.Moving || !chosen.TryGetValue(slot.Id, out var path)) continue;
                    AlignFacing(path, slot.Id, sampler, slot.Kind == SlotKind.Fall);
                    if (slot.Kind == SlotKind.Turn) AlignFacing(path, slot.Id + MirroredSuffix, sampler, false);
                }

                // The standing pose gives the floor height the one-shot clips are measured against.
                AnimationClip stand = chosen.TryGetValue("Idle", out var standPath) ? LoadClip(standPath, "Idle") : null;
                float floor = stand != null ? LowestFoot(sampler, stand, 0f) : 0f;
                // LowestFoot has just posed the sampler in the stand.
                float standingHips = sampler.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips).position.y - sampler.transform.position.y;
                foreach (var slot in Slots)
                {
                    if (slot.Kind == SlotKind.Idle || slot.Kind == SlotKind.Moving || !chosen.TryGetValue(slot.Id, out var path)) continue;
                    var clip = LoadClip(path, slot.Id);
                    if (clip == null) continue;
                    var action = MeasureAction(sampler, clip, slot.Id, slot.Kind, floor, standingHips);
                    actions.Add(action);
                    if (slot.Kind != SlotKind.Turn) continue;
                    var mirrored = LoadClip(path, slot.Id + MirroredSuffix);
                    if (mirrored == null) continue;
                    action.Slot = "TurnRight";
                    action.Clip = mirrored;
                    action.TurnDegrees = -action.TurnDegrees;
                    actions.Add(action);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(sampler); }

            // A sideways loop also serves the other side as a mirrored copy, unless a clip recorded for that side
            // already has that speed. Left and right then move the same way; clips from a library are often not a pair.
            foreach (var entry in measured.ToArray())
            {
                var mirroredVelocity = new Vector2(-entry.Velocity.x, entry.Velocity.y);
                bool wanted = Mathf.Abs(entry.Velocity.x) > .3f
                              && !measured.Any(other => other.Mirror == null && (other.Velocity - mirroredVelocity).magnitude < MirrorSpeedGap);
                ConfigureImport(entry.Path, true, entry.Slot, wanted);
                if (!wanted) continue;
                measured.Add(new Measured
                {
                    Slot = entry.Slot + MirroredSuffix, Path = entry.Path, ClipName = entry.Slot + MirroredSuffix, Mirror = entry.Slot,
                    Length = entry.Length, Velocity = mirroredVelocity, LeftPhase = entry.RightPhase, RightPhase = entry.LeftPhase,
                    ChestYaw = -entry.ChestYaw
                });
            }

            // Clips are loaded after the last reimport, so every reference points at the final asset.
            AnimationClip idle = chosen.TryGetValue("Idle", out var idlePath) ? LoadClip(idlePath, "Idle") : null;
            var moving = new List<WatcherMotionSet.MovingClip>();
            foreach (var entry in measured)
            {
                var clip = LoadClip(entry.Path, entry.ClipName);
                if (clip == null) continue;
                // The loops are aligned on the moment the left foot lands, so blended clips step together.
                moving.Add(new WatcherMotionSet.MovingClip
                {
                    Slot = entry.Slot, Clip = clip, Velocity = entry.Velocity, Length = entry.Length, CycleOffset = entry.LeftPhase,
                    ChestYaw = entry.ChestYaw
                });
            }
            for (int i = 0; i < actions.Count; i++)
            {
                var action = actions[i];
                string source = action.Slot == "TurnRight" ? "TurnLeft" : action.Slot;
                action.Clip = LoadClip(chosen[source], action.Slot == "TurnRight" ? "TurnLeft" + MirroredSuffix : action.Slot);
                actions[i] = action;
            }

            var controller = BuildController(idle, moving, actions);
            var set = AssetDatabase.LoadAssetAtPath<WatcherMotionSet>(MotionSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<WatcherMotionSet>();
                AssetDatabase.CreateAsset(set, MotionSetPath);
            }
            set.Controller = controller;
            set.Avatar = avatar;
            set.Idle = idle;
            set.IdleIsPlaceholder = report.IdleIsPlaceholder;
            set.Moving = moving.ToArray();
            set.StandLength = moving.Any(clip => Mathf.Abs(clip.Velocity.x) > .3f) ? StandLengthInTree(idle, moving) : 0f;
            set.Actions = actions.ToArray();
            set.MissingSlots = report.Missing.ToArray();
            EditorUtility.SetDirty(set);
            // Only these assets are written; other assets that happen to be dirty in the editor stay untouched.
            AssetDatabase.SaveAssetIfDirty(controller);
            AssetDatabase.SaveAssetIfDirty(set);
            report.MotionSet = set;
            return report;
        }

        /// <summary>
        /// Builds the Avatar the clips are played through.
        ///
        /// The Avatar inside WatcherPlayer.fbx was created from the bind pose of the model, in which the arms hang
        /// down, and it takes that pose for the T-pose. A clip from a correct Avatar then arrives with the arms turned
        /// about 70 degrees inward: crossed behind the back in an idle, raised in other clips. This Avatar is built
        /// from the same skeleton and the same bone mapping, with the arms and legs first put into a true T-pose.
        /// The model file and its own Avatar are not changed, so nothing else that uses them is affected.
        /// </summary>
        public static Avatar BuildClipAvatar()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var instance = UnityEngine.Object.Instantiate(model);
            instance.name = model.name;
            instance.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var animator = instance.GetComponent<Animator>();
                Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
                Straighten(Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.LeftHand), Bone(HumanBodyBones.LeftMiddleProximal), Vector3.left);
                Straighten(Bone(HumanBodyBones.RightUpperArm), Bone(HumanBodyBones.RightLowerArm), Bone(HumanBodyBones.RightHand), Bone(HumanBodyBones.RightMiddleProximal), Vector3.right);
                Straighten(Bone(HumanBodyBones.LeftUpperLeg), Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.LeftFoot), null, Vector3.down);
                Straighten(Bone(HumanBodyBones.RightUpperLeg), Bone(HumanBodyBones.RightLowerLeg), Bone(HumanBodyBones.RightFoot), null, Vector3.down);

                var description = importer.humanDescription;
                description.skeleton = instance.GetComponentsInChildren<Transform>(true)
                    .Select(bone => new SkeletonBone { name = bone.name, position = bone.localPosition, rotation = bone.localRotation, scale = bone.localScale })
                    .ToArray();
                var built = AvatarBuilder.BuildHumanAvatar(instance, description);
                if (built == null || !built.isValid || !built.isHuman)
                    throw new InvalidOperationException("The Watcher clip Avatar could not be built from " + ModelPath + ".");
                built.name = Path.GetFileNameWithoutExtension(AvatarPath);
                var existing = AssetDatabase.LoadAssetAtPath<Avatar>(AvatarPath);
                if (existing == null)
                {
                    AssetDatabase.CreateAsset(built, AvatarPath);
                    return built;
                }
                // Keep the asset and its GUID; only its content is replaced.
                EditorUtility.CopySerialized(built, existing);
                EditorUtility.SetDirty(existing);
                AssetDatabase.SaveAssetIfDirty(existing);
                UnityEngine.Object.DestroyImmediate(built);
                return existing;
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
        }

        // Turns a three-bone limb so that every segment points along one world direction.
        private static void Straighten(Transform upper, Transform middle, Transform end, Transform tip, Vector3 direction)
        {
            if (upper == null || middle == null || end == null) return;
            Point(upper, middle, direction);
            Point(middle, end, direction);
            if (tip != null) Point(end, tip, direction);
        }

        private static void Point(Transform bone, Transform child, Vector3 direction)
        {
            Vector3 current = child.position - bone.position;
            if (current.sqrMagnitude < 1e-10f) return;
            bone.rotation = Quaternion.FromToRotation(current, direction) * bone.rotation;
        }

        /// <summary>Adds the clip animation component to the Watcher player of the open scene.</summary>
        [MenuItem("Dark Fantasy/Watcher/Add Clip Animation To Open Scene")]
        public static void InstallInOpenScene()
        {
            var set = AssetDatabase.LoadAssetAtPath<WatcherMotionSet>(MotionSetPath);
            if (set == null) set = Build().MotionSet;
            foreach (var bridge in UnityEngine.Object.FindObjectsByType<WatcherUhpaLocomotion>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                Install(bridge.gameObject, set);
        }

        public static WatcherClipAnimation Install(GameObject player, WatcherMotionSet set)
        {
            var clips = player.GetComponent<WatcherClipAnimation>();
            if (clips == null) clips = player.AddComponent<WatcherClipAnimation>();
            clips.Configure(set);
            EditorUtility.SetDirty(clips);
            if (!Application.isPlaying) EditorSceneManager.MarkSceneDirty(player.scene);
            return clips;
        }

        private static string Normalize(string name)
            => new string(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

        private static Dictionary<string, string> FindFiles()
        {
            var result = new Dictionary<string, string>();
            if (!AssetDatabase.IsValidFolder(MotionFolder)) return result;
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { MotionFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                result[Normalize(Path.GetFileNameWithoutExtension(path))] = path;
            }
            return result;
        }

        /// <summary>The clip of a model file; with a name, that clip, else the first one.</summary>
        public static AnimationClip LoadClip(string path, string name = null)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(clip => !clip.name.StartsWith("__preview__")).ToArray();
            return (name != null ? clips.FirstOrDefault(clip => clip.name == name) : null) ?? clips.FirstOrDefault(clip => !clip.name.EndsWith(MirroredSuffix)) ?? clips.FirstOrDefault();
        }

        /// <summary>
        /// Humanoid import with the root motion of loops kept out of the pose: the root does not turn or bob with each
        /// step, and a clip recorded in place stays in place. Returns true when the asset was reimported.
        /// </summary>
        public static bool ConfigureImport(string path, bool loop, string clipName = null, bool? mirroredCopy = null, bool bakeRotation = true)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return false;
            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            var clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0) clips = importer.defaultClipAnimations;
            // The first clip is the recorded one. A second clip, when present, is its mirrored copy.
            bool hasMirror = clips.Length > 1 && clips[1].mirror;
            bool wantMirror = mirroredCopy ?? hasMirror;
            if (clips.Length != (wantMirror ? 2 : 1)) changed = true;
            clips = new[] { clips[0] };

            // A loop recorded in place has no root travel; one recorded with travel keeps it as root motion, which the
            // Animator ignores because the CharacterController moves the body. Travel can only be read while it is
            // not baked into the pose, so a new or replaced file is imported once without the bake and measured.
            // The answer is kept in the importer's user data together with the file size, so later builds skip this.
            // The size, not the file time: the time differs in every checkout and would rewrite the .meta files of
            // every teammate who builds.
            string stamp = "watcher-clip:size" + new FileInfo(path).Length + ":";
            bool inPlace;
            if (!loop) inPlace = false;
            else if (importer.userData != null && importer.userData.StartsWith(stamp)) inPlace = importer.userData.EndsWith(":inplace");
            else
            {
                foreach (var clip in clips) clip.lockRootPositionXZ = false;
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                var measured = LoadClip(path);
                inPlace = measured == null || measured.averageSpeed.magnitude < .2f;
                importer.userData = stamp + (inPlace ? "inplace" : "travel");
                changed = true;
                clips = new[] { importer.clipAnimations[0] };
            }
            foreach (var clip in clips)
            {
                // Every Mixamo file calls its clip "mixamo.com"; the slot name tells the clips apart in the editor.
                if (clipName != null && clip.name != clipName) { clip.name = clipName; changed = true; }
                Set(ref changed, clip.loopTime, loop, v => clip.loopTime = v);
                Set(ref changed, clip.loopPose, loop, v => clip.loopPose = v);
                Set(ref changed, clip.lockRootRotation, bakeRotation, v => clip.lockRootRotation = v);
                Set(ref changed, clip.keepOriginalOrientation, true, v => clip.keepOriginalOrientation = v);
                Set(ref changed, clip.lockRootHeightY, true, v => clip.lockRootHeightY = v);
                Set(ref changed, clip.keepOriginalPositionY, true, v => clip.keepOriginalPositionY = v);
                if (loop)
                {
                    Set(ref changed, clip.lockRootPositionXZ, inPlace, v => clip.lockRootPositionXZ = v);
                    Set(ref changed, clip.keepOriginalPositionXZ, true, v => clip.keepOriginalPositionXZ = v);
                }
            }
            if (!changed) return false;
            if (wantMirror)
            {
                var source = clips[0];
                var previous = importer.clipAnimations;
                var copy = new ModelImporterClipAnimation
                {
                    rotationOffset = previous != null && previous.Length > 1 ? previous[1].rotationOffset : 0f,
                    name = source.name + MirroredSuffix, takeName = source.takeName, firstFrame = source.firstFrame, lastFrame = source.lastFrame,
                    mirror = true, loopTime = source.loopTime, loopPose = source.loopPose,
                    lockRootRotation = source.lockRootRotation, keepOriginalOrientation = source.keepOriginalOrientation,
                    lockRootHeightY = source.lockRootHeightY, keepOriginalPositionY = source.keepOriginalPositionY,
                    lockRootPositionXZ = source.lockRootPositionXZ, keepOriginalPositionXZ = source.keepOriginalPositionXZ
                };
                clips = new[] { source, copy };
            }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            return true;
        }

        private static void Set(ref bool changed, bool current, bool wanted, Action<bool> assign)
        {
            if (current == wanted) return;
            assign(wanted);
            changed = true;
        }

        /// <summary>
        /// Ground velocity of a movement loop on the Watcher body, in metres per second (x right, y forward).
        ///
        /// A clip recorded with root travel states its speed directly: the distance the root covers in one loop.
        /// A clip recorded in place does not, so the speed is read from the feet: while a foot is on the ground it
        /// moves backward under the body at the speed the body moves forward. The mean velocity of the planted
        /// ankles, negated, is the estimate. Checked against FastRun, which has root travel: the feet estimate is
        /// within 3 % of the root travel.
        /// </summary>
        public static Vector2 MeasureGroundVelocity(GameObject sampler, AnimationClip clip, int samples = 96)
            => MeasureGroundVelocity(sampler, clip, out _, out _, samples);

        /// <summary>
        /// As above, and also the point of the loop (0..1) at which each foot lands: the start of the longest stretch
        /// in which that foot is low and does not move over the ground.
        /// </summary>
        public static Vector2 MeasureGroundVelocity(GameObject sampler, AnimationClip clip, out float leftPhase, out float rightPhase, int samples = 96)
        {
            var animator = sampler.GetComponent<Animator>();
            Transform[] feet = { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            Transform[] toes = { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
            var position = new Vector3[2][];
            var height = new float[2][];
            for (int side = 0; side < 2; side++) { position[side] = new Vector3[samples + 1]; height[side] = new float[samples + 1]; }
            Vector3 rootStart = Vector3.zero, rootEnd = Vector3.zero;
            for (int i = 0; i <= samples; i++)
            {
                sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clip.SampleAnimation(sampler, clip.length * i / samples);
                Vector3 root = sampler.transform.position;
                Quaternion inverse = Quaternion.Inverse(sampler.transform.rotation);
                if (i == 0) rootStart = root;
                if (i == samples) rootEnd = root;
                for (int side = 0; side < 2; side++)
                {
                    position[side][i] = inverse * (feet[side].position - root);
                    float toe = toes[side] != null ? (inverse * (toes[side].position - root)).y : float.PositiveInfinity;
                    height[side][i] = Mathf.Min(position[side][i].y, toe);
                }
            }
            Vector3 travel = (rootEnd - rootStart) / clip.length;
            Vector2 velocity;
            if (new Vector2(travel.x, travel.z).magnitude > .2f) velocity = new Vector2(travel.x, travel.z);
            else
            {
                float dt = clip.length / samples;
                Vector2 sum = Vector2.zero;
                int count = 0;
                for (int side = 0; side < 2; side++)
                {
                    float lowest = height[side].Min();
                    for (int i = 0; i < samples; i++)
                    {
                        // Planted: the sole is within 2.5 cm of its lowest point of the loop at both ends of the step.
                        if (height[side][i] > lowest + .025f || height[side][i + 1] > lowest + .025f) continue;
                        Vector3 step = (position[side][i + 1] - position[side][i]) / dt;
                        sum -= new Vector2(step.x, step.z);
                        count++;
                    }
                }
                velocity = count > 0 ? sum / count : Vector2.zero;
            }
            // A forward loop drifts a little sideways in the data; that is noise, not a direction.
            if (Mathf.Abs(velocity.x) < .25f) velocity.x = 0f;
            if (Mathf.Abs(velocity.y) < .25f) velocity.y = 0f;

            var phase = new float[2];
            var ground = new Vector3(velocity.x, 0f, velocity.y);
            float still = Mathf.Max(.35f * velocity.magnitude, .25f);
            for (int side = 0; side < 2; side++)
            {
                float lowest = height[side].Min();
                var planted = new bool[samples];
                for (int i = 0; i < samples; i++)
                {
                    // Foot positions are relative to the root, so a planted foot moves at minus the ground velocity.
                    Vector3 slide = (position[side][i + 1] - position[side][i]) / (clip.length / samples) + ground;
                    slide.y = 0f;
                    planted[i] = slide.magnitude < still && height[side][i] < lowest + .08f;
                }
                int bestStart = 0, bestLength = 0;
                for (int start = 0; start < samples; start++)
                {
                    if (!planted[start] || planted[(start + samples - 1) % samples]) continue;
                    int length = 0;
                    while (length < samples && planted[(start + length) % samples]) length++;
                    if (length > bestLength) { bestLength = length; bestStart = start; }
                }
                phase[side] = bestStart / (float)samples;
            }
            leftPhase = phase[0];
            rightPhase = phase[1];
            return velocity;
        }

        /// <summary>Mean turn of the chest away from straight ahead over a loop, in degrees, positive to the right.</summary>
        public static float MeasureChestYaw(GameObject sampler, AnimationClip clip, int samples = 24)
        {
            var animator = sampler.GetComponent<Animator>();
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), right = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            float sum = 0f;
            for (int i = 0; i < samples; i++)
            {
                sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                clip.SampleAnimation(sampler, clip.length * i / samples);
                Vector3 forward = Quaternion.Inverse(sampler.transform.rotation) * Vector3.Cross(right.position - left.position, Vector3.up);
                sum += Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            }
            return sum / samples;
        }

        // Turn of the hips away from the root's forward at one point of a clip, in degrees, positive to the right.
        private static float HipsYaw(GameObject sampler, AnimationClip clip, float time)
        {
            var animator = sampler.GetComponent<Animator>();
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), right = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            clip.SampleAnimation(sampler, time);
            Vector3 forward = Quaternion.Inverse(sampler.transform.rotation) * Vector3.Cross(right.position - left.position, Vector3.up);
            return Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// Some library clips are recorded with the body turned away from straight ahead by a fixed angle (a standing
        /// jump by 56 degrees, a fall by 40). This sets the clip's rotation offset in the importer so that the hips
        /// face straight ahead at the start of the clip, or on average for a loop. Returns true when it reimported.
        /// </summary>
        public static bool AlignFacing(string path, string clipName, GameObject sampler, bool loop)
        {
            const float tolerance = 1.5f;
            float Measure()
            {
                var clip = LoadClip(path, clipName);
                if (clip == null || clip.name != clipName) return 0f;
                if (!loop) return HipsYaw(sampler, clip, 0f);
                float sum = 0f;
                for (int i = 0; i < 8; i++) sum += HipsYaw(sampler, clip, clip.length * i / 8f);
                return sum / 8f;
            }
            float yaw = Measure();
            if (Mathf.Abs(yaw) <= tolerance) return false;
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return false;
            // The sign of the offset is not documented; the first try is checked and reversed when it made things worse.
            foreach (float sign in new[] { -1f, 1f })
            {
                var clips = importer.clipAnimations;
                int index = Array.FindIndex(clips, c => c.name == clipName);
                if (index < 0) return false;
                float before = clips[index].rotationOffset;
                clips[index].rotationOffset = before + sign * yaw;
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                float after = Measure();
                if (Mathf.Abs(after) < Mathf.Abs(yaw)) { yaw = after; break; }
                clips = importer.clipAnimations;
                clips[index].rotationOffset = before;
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
            return true;
        }

        // Height of the lower foot (ankle or toe base) above the sampler's origin at one point of a clip.
        private static float LowestFoot(GameObject sampler, AnimationClip clip, float time)
        {
            var animator = sampler.GetComponent<Animator>();
            sampler.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            clip.SampleAnimation(sampler, time);
            float lowest = float.PositiveInfinity;
            foreach (var bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                var joint = animator.GetBoneTransform(bone);
                if (joint != null) lowest = Mathf.Min(lowest, joint.position.y - sampler.transform.position.y);
            }
            return lowest;
        }

        /// <summary>
        /// Reads from a one-shot clip what the code needs to play it: how high the feet are above the floor over the
        /// clip, when they leave the ground and come back, and for a turn how the rotation progresses.
        /// </summary>
        public static WatcherMotionSet.ActionClip MeasureAction(GameObject sampler, AnimationClip clip, string slot, SlotKind kind,
            float floor, float standingHips, int samples = 60)
        {
            const float airborne = .04f;
            var animator = sampler.GetComponent<Animator>();
            var hipsBone = animator.GetBoneTransform(HumanBodyBones.Hips);
            var hips = new float[samples + 1];
            var turn = new Keyframe[samples + 1];
            var travel = new Vector3[samples + 1];
            float yaw = 0f, previousYaw = 0f;
            int first = -1, last = -1, firstContact = -1;
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                float height = Mathf.Max(0f, LowestFoot(sampler, clip, clip.length * t) - floor);
                hips[i] = hipsBone.position.y - sampler.transform.position.y;
                float current = sampler.transform.eulerAngles.y;
                if (i > 0) yaw += Mathf.DeltaAngle(previousYaw, current);
                previousYaw = current;
                turn[i] = new Keyframe(t, yaw);
                travel[i] = sampler.transform.position;
                if (height > airborne) { if (first < 0) first = i; last = i; }
                else if (first >= 0 && firstContact < 0) firstContact = i;
            }
            for (int i = 0; i <= samples; i++) turn[i].value = Mathf.Abs(yaw) > 1f ? Mathf.Clamp01(turn[i].value / yaw) : 0f;
            int takeoff = first < 0 ? 0 : Mathf.Max(0, first - 1), landing = last < 0 ? 0 : Mathf.Min(samples, last + 1);
            // A landing into a run goes on with running steps, and both feet are off the ground in each of them. Its
            // landing is the first touch-down, and the ground speed is that of the run after it.
            float speed = 0f;
            bool intoRun = kind == SlotKind.Land && slot == WatcherClipAnimation.LandRunningState;
            if (intoRun && firstContact > 0 && firstContact < samples)
            {
                landing = firstContact;
                Vector3 run = travel[samples] - travel[landing];
                run.y = 0f;
                speed = run.magnitude / Mathf.Max(clip.length * (samples - landing) / samples, .01f);
            }

            // The rise of the body that the clip has of its own. In the game the CharacterController carries the body,
            // so the clip skeleton is lowered by this much and the hips follow the real flight. The legs fold and
            // reach relative to the hips, as in the clip, and the feet are on the ground when the clip says so.
            var rise = new Keyframe[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float value = 0f;
                if (kind == SlotKind.Jump && landing > takeoff && i > takeoff && i < landing)
                    value = hips[i] - Mathf.Lerp(hips[takeoff], hips[landing], (i - takeoff) / (float)(landing - takeoff));
                else if (kind == SlotKind.Fall) value = hips[i] - standingHips;
                else if (kind == SlotKind.Land && i < landing) value = hips[i] - hips[landing];
                rise[i] = new Keyframe(i / (float)samples, kind == SlotKind.Fall ? value : Mathf.Max(0f, value));
            }
            return new WatcherMotionSet.ActionClip
            {
                Slot = slot, Clip = clip, Length = clip.length,
                Takeoff = takeoff / (float)samples, Landing = landing / (float)samples,
                Lift = Linear(rise), TurnProgress = Linear(turn), TurnDegrees = yaw, Speed = speed
            };
        }

        private static AnimationCurve Linear(Keyframe[] keys)
        {
            var curve = new AnimationCurve(keys);
            for (int i = 0; i < keys.Length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }

        // Loop length the stand has inside the movement blend: that of the slowest gait. Zero: no stand in the blend.
        private static float StandLengthInTree(AnimationClip idle, List<WatcherMotionSet.MovingClip> moving)
        {
            if (idle == null || idle.length < 1e-3f || moving.Count == 0) return 0f;
            return moving.OrderBy(clip => clip.Velocity.magnitude).First().Length;
        }

        private static AnimatorController BuildController(AnimationClip idle, List<WatcherMotionSet.MovingClip> moving,
            List<WatcherMotionSet.ActionClip> actions)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            // Rebuild in place so the asset keeps its GUID and every reference to it stays valid.
            foreach (var parameter in controller.parameters.ToArray()) controller.RemoveParameter(parameter);
            while (controller.layers.Length > 0) controller.RemoveLayer(0);
            foreach (var leftover in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
                if (leftover != null && leftover != controller) UnityEngine.Object.DestroyImmediate(leftover, true);

            controller.AddParameter(WatcherClipAnimation.VelocityXParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(WatcherClipAnimation.VelocityZParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = WatcherClipAnimation.CycleRateParameter, type = AnimatorControllerParameterType.Float, defaultFloat = 1f
            });
            controller.AddLayer("Body");
            // The IK pass lets the foot planting layer correct a planted foot after the clips are evaluated.
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var machine = controller.layers[0].stateMachine;

            // The states have no transitions: WatcherClipAnimation chooses the state and cross-fades to it, so the
            // rules for every action are in one place in code.
            var idleState = machine.AddState(WatcherClipAnimation.IdleState, new Vector3(260f, 60f));
            idleState.motion = idle;
            idleState.iKOnFeet = true;
            machine.defaultState = idleState;

            var tree = new BlendTree { name = WatcherClipAnimation.LocomotionState, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.useAutomaticThresholds = false;
            bool sideways = moving.Any(clip => Mathf.Abs(clip.Velocity.x) > .3f);
            if (sideways)
            {
                tree.blendType = BlendTreeType.FreeformCartesian2D;
                tree.blendParameter = WatcherClipAnimation.VelocityXParameter;
                tree.blendParameterY = WatcherClipAnimation.VelocityZParameter;
                foreach (var clip in moving) tree.AddChild(clip.Clip, clip.Velocity);
                // The stand is the sample at zero speed. Without it a start from rest is a mix of clips that walk in
                // opposite directions, and the feet skate. It is played at a rate that makes its loop as long as the
                // slowest gait loop, so it does not stretch the blended step.
                float standLength = StandLengthInTree(idle, moving);
                if (standLength > 0f) tree.AddChild(idle, Vector2.zero);
                var children = tree.children;
                for (int i = 0; i < moving.Count; i++) children[i].cycleOffset = moving[i].CycleOffset;
                if (standLength > 0f) children[moving.Count].timeScale = idle.length / standLength;
                tree.children = children;
            }
            else
            {
                tree.blendType = BlendTreeType.Simple1D;
                tree.blendParameter = WatcherClipAnimation.VelocityZParameter;
                var ordered = moving.OrderBy(clip => clip.Velocity.y).ToArray();
                foreach (var clip in ordered) tree.AddChild(clip.Clip, clip.Velocity.y);
                var children = tree.children;
                for (int i = 0; i < children.Length; i++) children[i].cycleOffset = ordered[i].CycleOffset;
                tree.children = children;
            }
            var moveState = machine.AddState(WatcherClipAnimation.LocomotionState, new Vector3(520f, 60f));
            moveState.motion = tree;
            moveState.iKOnFeet = true;
            moveState.speedParameter = WatcherClipAnimation.CycleRateParameter;
            moveState.speedParameterActive = true;

            float row = 160f;
            foreach (var action in actions)
            {
                var state = machine.AddState(action.Slot, new Vector3(260f + 260f * (actions.IndexOf(action) % 3), row + 70f * (actions.IndexOf(action) / 3)));
                state.motion = action.Clip;
                state.iKOnFeet = true;
                // The fall loops on its own clock. Every other action is placed on its clip by the code, which
                // matches the clip to what the body really does (take-off, flight, landing, turn).
                if (action.Slot == WatcherClipAnimation.FallState) continue;
                string clock = WatcherClipAnimation.ActionTimePrefix + action.Slot;
                controller.AddParameter(clock, AnimatorControllerParameterType.Float);
                state.timeParameter = clock;
                state.timeParameterActive = true;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }
    }
}
