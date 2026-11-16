using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace DarkFantasy.Locomotion.Diagnostics
{
    /// <summary>
    /// Plays a scripted sequence of real keyboard and mouse events on the player and records what the body does:
    /// one row of bone data per frame, and optional side and front images. It is a measuring tool for animation work
    /// and for Play Mode tests. It never changes the character; it only presses keys and reads transforms.
    ///
    /// Scenario text: segments separated by ';'. Each segment is "keys:seconds" or "keys:seconds:yawDegreesPerSecond".
    /// Keys are Input System key names joined by '+', or "none". Example: "none:1;W:2;W+LeftShift:2;A:3:45".
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class WatcherMotionProbe : MonoBehaviour
    {
        public struct Segment
        {
            public string Label;
            public Key[] Keys;
            public float Seconds;
            public float YawDegreesPerSecond;
        }

        public struct Sample
        {
            public int Frame;
            public int Segment;
            public float Time;
            public Vector3 Root;
            public float Yaw;
            public Vector3 LocalVelocity;
            public Vector3 Hips, LeftFoot, RightFoot, LeftToe, RightToe, LeftHand, RightHand, Head;
            public float LeftGround, RightGround;
            public float LeftKnee, RightKnee, LeftElbow, RightElbow;
            public float ClipWeight, CycleRate;
            public int Action;
            public float BodyYaw, ActionTime, ClipLift;
            public bool LeftPlanted, RightPlanted;
            public float LeftCorrection, RightCorrection, LeftLift, RightLift, PelvisDrop;
            public Vector3 Eye;
            public bool Finite;
        }

        public static WatcherMotionProbe Active { get; private set; }

        public bool Done { get; private set; }
        public string Error { get; private set; }
        public IReadOnlyList<Sample> Samples => samples;
        public IReadOnlyList<Segment> Segments => segments;
        public string OutputDirectory { get; private set; }

        private readonly List<Sample> samples = new List<Sample>();
        private readonly List<Segment> segments = new List<Segment>();
        private Animator animator;
        private Transform player;
        private Transform hips, leftFoot, rightFoot, leftToe, rightToe, leftHand, rightHand, head;
        private Transform leftUpperLeg, leftLowerLeg, rightUpperLeg, rightLowerLeg;
        private Transform leftUpperArm, leftLowerArm, rightUpperArm, rightLowerArm;
        private Transform[] allBones;
        private WatcherClipAnimation clipAnimation;
        private Camera eye;
        private int segmentIndex;
        private float segmentTime;
        private int frame;
        private int imageEvery;
        private int imageSize;
        private Camera sideCamera, frontCamera, chaseCamera;
        private Light light;
        private RenderTexture target;
        private Texture2D readback;
        private Vector3 previousRoot;
        private bool hasPrevious;
        private int savedCaptureFramerate;
        private InputSettings.EditorInputBehaviorInPlayMode savedEditorBehavior;
        private bool settingsSaved;
        private PlayerBodyMover mover;
        private InputSettings.BackgroundBehavior savedBackgroundBehavior;
        private bool savedRunInBackground;
        private LayerMask groundMask = ~0;
        private float viewHeight = 2.4f;

        /// <summary>Starts a probe on the active player. Images are saved every <paramref name="imageEveryFrames"/>
        /// frames when it is above zero. The frame time is fixed at 1/60 s so that runs are repeatable.</summary>
        public static WatcherMotionProbe Begin(string outputDirectory, string scenario, int imageEveryFrames = 0, int imageSize = 384,
            bool flatArena = false, float startBlockHeight = 0f, bool terrainCourse = false)
        {
            if (Active != null) Destroy(Active.gameObject);
            var mover = FindFirstObjectByType<PlayerBodyMover>();
            if (mover == null) throw new InvalidOperationException("No PlayerBodyMover in the scene.");
            var host = new GameObject("WatcherMotionProbe");
            var probe = host.AddComponent<WatcherMotionProbe>();
            if (flatArena) probe.MoveToFlatArena(mover, startBlockHeight);
            if (flatArena && terrainCourse) probe.BuildTerrainCourse();
            probe.Setup(mover.transform, outputDirectory, scenario, imageEveryFrames, imageSize);
            Active = probe;
            return probe;
        }

        public const float ArenaHeight = 100f;

        // A large flat floor high above the scene, so that a long straight run meets no station of the lab.
        // startBlockHeight above zero puts the player on a block of that height, 3 m deep, so that a walk forward ends
        // in a drop: the test of the fall and of the landing.
        private void MoveToFlatArena(PlayerBodyMover mover, float startBlockHeight)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Probe flat arena";
            floor.transform.SetParent(transform, false);
            floor.transform.position = new Vector3(0f, ArenaHeight - .5f, 0f);
            floor.transform.localScale = new Vector3(600f, 1f, 600f);
            floor.GetComponent<Renderer>().material.color = new Color(.12f, .2f, .22f);
            var controller = mover.GetComponent<CharacterController>();
            controller.enabled = false;
            if (startBlockHeight > 0f)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = "Probe start block";
                block.transform.SetParent(transform, false);
                block.transform.position = new Vector3(0f, ArenaHeight + startBlockHeight * .5f, 0f);
                block.transform.localScale = new Vector3(6f, startBlockHeight, 3f);
                block.GetComponent<Renderer>().material.color = new Color(.2f, .28f, .3f);
            }
            mover.transform.SetPositionAndRotation(new Vector3(0f, ArenaHeight + startBlockHeight + .02f, 0f), Quaternion.identity);
            controller.enabled = true;
            mover.ResetMotionAfterRecovery();
            Physics.SyncTransforms();
        }

        /// <summary>Slope of the course ramp in degrees, its length along the ground and the height of one stair.</summary>
        public const float CourseSlope = 12f, CourseRampLength = 4f, CourseStair = .166f;

        // Ahead of the start, along +Z: a ramp up, a short plateau, stairs down. A run forward crosses all three.
        private void BuildTerrainCourse()
        {
            float rise = CourseRampLength * Mathf.Sin(CourseSlope * Mathf.Deg2Rad), run = CourseRampLength * Mathf.Cos(CourseSlope * Mathf.Deg2Rad);
            var color = new Color(.2f, .28f, .3f);
            GameObject Block(string name, Vector3 center, Vector3 size, Quaternion rotation)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = name;
                block.transform.SetParent(transform, false);
                block.transform.SetPositionAndRotation(center, rotation);
                block.transform.localScale = size;
                block.GetComponent<Renderer>().material.color = color;
                return block;
            }
            var tilt = Quaternion.Euler(-CourseSlope, 0f, 0f);
            Vector3 top = new Vector3(0f, ArenaHeight + rise * .5f, 3f + run * .5f);
            Block("Probe ramp", top - tilt * Vector3.up * .25f, new Vector3(6f, .5f, CourseRampLength), tilt);
            float plateau = 3f + run;
            Block("Probe plateau", new Vector3(0f, ArenaHeight + rise * .5f, plateau + 1f), new Vector3(6f, rise, 2f), Quaternion.identity);
            int steps = Mathf.Max(1, Mathf.RoundToInt(rise / CourseStair));
            for (int i = 0; i < steps - 1; i++)
            {
                float height = rise - rise / steps * (i + 1);
                Block("Probe stair " + i, new Vector3(0f, ArenaHeight + height * .5f, plateau + 2f + .3f * i + .15f), new Vector3(6f, height, .3f), Quaternion.identity);
            }
            Physics.SyncTransforms();
        }

        public static List<Segment> Parse(string scenario)
        {
            var result = new List<Segment>();
            foreach (string raw in scenario.Split(';'))
            {
                string text = raw.Trim();
                if (text.Length == 0) continue;
                string[] parts = text.Split(':');
                if (parts.Length < 2) throw new FormatException("Segment needs keys and seconds: " + text);
                var keys = new List<Key>();
                if (!string.Equals(parts[0], "none", StringComparison.OrdinalIgnoreCase))
                    foreach (string name in parts[0].Split('+'))
                        keys.Add((Key)Enum.Parse(typeof(Key), name.Trim(), true));
                result.Add(new Segment
                {
                    Label = parts[0],
                    Keys = keys.ToArray(),
                    Seconds = float.Parse(parts[1], CultureInfo.InvariantCulture),
                    YawDegreesPerSecond = parts.Length > 2 ? float.Parse(parts[2], CultureInfo.InvariantCulture) : 0f
                });
            }
            return result;
        }

        private void Setup(Transform playerRoot, string outputDirectory, string scenario, int imageEveryFrames, int size)
        {
            player = playerRoot;
            mover = player.GetComponent<PlayerBodyMover>();
            OutputDirectory = outputDirectory;
            imageEvery = imageEveryFrames;
            imageSize = size;
            segments.AddRange(Parse(scenario));
            // The procedural runtime detaches the humanoid Avatar while it owns the pose, so bones are found by name.
            foreach (var candidate in player.GetComponentsInChildren<Animator>())
                if (Find(candidate.transform, "mixamorig:Hips") != null) { animator = candidate; break; }
            if (animator == null) throw new InvalidOperationException("The player has no Mixamo skeleton.");
            hips = Bone(HumanBodyBones.Hips);
            leftFoot = Bone(HumanBodyBones.LeftFoot); rightFoot = Bone(HumanBodyBones.RightFoot);
            leftToe = Bone(HumanBodyBones.LeftToes); rightToe = Bone(HumanBodyBones.RightToes);
            leftHand = Bone(HumanBodyBones.LeftHand); rightHand = Bone(HumanBodyBones.RightHand);
            head = Bone(HumanBodyBones.Head);
            leftUpperLeg = Bone(HumanBodyBones.LeftUpperLeg); leftLowerLeg = Bone(HumanBodyBones.LeftLowerLeg);
            rightUpperLeg = Bone(HumanBodyBones.RightUpperLeg); rightLowerLeg = Bone(HumanBodyBones.RightLowerLeg);
            leftUpperArm = Bone(HumanBodyBones.LeftUpperArm); leftLowerArm = Bone(HumanBodyBones.LeftLowerArm);
            rightUpperArm = Bone(HumanBodyBones.RightUpperArm); rightLowerArm = Bone(HumanBodyBones.RightLowerArm);
            allBones = animator.GetComponentsInChildren<Transform>();
            clipAnimation = player.GetComponent<WatcherClipAnimation>();
            eye = player.GetComponentInChildren<Camera>();
            Directory.CreateDirectory(outputDirectory);

            savedCaptureFramerate = Time.captureFramerate;
            Time.captureFramerate = 60;
            savedEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            // The run must not depend on which window has the focus, or on the screen being awake.
            savedBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            savedRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            // A device that was switched off when the editor lost the focus stays off until it is switched on again.
            if (Keyboard.current != null && !Keyboard.current.enabled) InputSystem.EnableDevice(Keyboard.current);
            if (Mouse.current != null && !Mouse.current.enabled) InputSystem.EnableDevice(Mouse.current);
            settingsSaved = true;

            if (imageEvery > 0)
            {
                target = new RenderTexture(imageSize, imageSize, 24, RenderTextureFormat.ARGB32);
                readback = new Texture2D(imageSize, imageSize, TextureFormat.RGB24, false);
                sideCamera = MakeCamera("ProbeSideCamera");
                frontCamera = MakeCamera("ProbeFrontCamera");
                // The view a player has in the debug third-person mode: behind and above, looking down at the body.
                chaseCamera = MakeCamera("ProbeChaseCamera");
                chaseCamera.orthographic = false;
                chaseCamera.fieldOfView = 50f;
                var lightObject = new GameObject("ProbeLight");
                lightObject.transform.SetParent(transform, false);
                lightObject.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
                light = lightObject.AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 2f;
                light.shadows = LightShadows.None;
            }
        }

        private Transform Bone(HumanBodyBones bone)
        {
            var found = Find(animator.transform, "mixamorig:" + MixamoName(bone));
            if (found == null) throw new InvalidOperationException("Bone not found: " + bone);
            return found;
        }

        public static string MixamoName(HumanBodyBones bone)
        {
            switch (bone)
            {
                case HumanBodyBones.LeftUpperLeg: return "LeftUpLeg";
                case HumanBodyBones.RightUpperLeg: return "RightUpLeg";
                case HumanBodyBones.LeftLowerLeg: return "LeftLeg";
                case HumanBodyBones.RightLowerLeg: return "RightLeg";
                case HumanBodyBones.LeftToes: return "LeftToeBase";
                case HumanBodyBones.RightToes: return "RightToeBase";
                case HumanBodyBones.LeftUpperArm: return "LeftArm";
                case HumanBodyBones.RightUpperArm: return "RightArm";
                case HumanBodyBones.LeftLowerArm: return "LeftForeArm";
                case HumanBodyBones.RightLowerArm: return "RightForeArm";
                default: return bone.ToString();
            }
        }

        public static Transform Find(Transform root, string boneName)
        {
            if (root.name == boneName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = Find(root.GetChild(i), boneName);
                if (found != null) return found;
            }
            return null;
        }

        private Camera MakeCamera(string cameraName)
        {
            var cameraObject = new GameObject(cameraName);
            cameraObject.transform.SetParent(transform, false);
            var view = cameraObject.AddComponent<Camera>();
            view.enabled = false;
            view.orthographic = true;
            view.orthographicSize = viewHeight * .5f;
            view.nearClipPlane = .05f;
            view.farClipPlane = 30f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.35f, .38f, .42f);
            view.targetTexture = target;
            return view;
        }

        private void Update()
        {
            if (Done) return;
            if (segmentIndex >= segments.Count) { Finish(null); return; }
            var segment = segments[segmentIndex];
            var keyboard = Keyboard.current;
            if (keyboard == null) { Finish("No keyboard device."); return; }
            // An editor in the background can switch the device off again in the middle of a run.
            if (!keyboard.enabled) InputSystem.EnableDevice(keyboard);
            if (Mouse.current != null && !Mouse.current.enabled) InputSystem.EnableDevice(Mouse.current);
            // The event is read by the Input System at the start of the next frame, like a real key press.
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(segment.Keys));
            var mouse = Mouse.current;
            if (Mathf.Abs(segment.YawDegreesPerSecond) <= 1e-4f) return;
            float degrees = segment.YawDegreesPerSecond * Time.deltaTime;
            // Batch-mode macOS has no captured mouse. Drive the same view angle without faking a body turn.
            if (Application.isBatchMode && mover)
                mover.SetEventFocusLook(Quaternion.AngleAxis(degrees, Vector3.up) * mover.RecoveryViewRotation);
            else if (mouse != null)
                InputSystem.QueueDeltaStateEvent(mouse.delta, new Vector2(degrees / .08f, 0f));
        }

        private void LateUpdate()
        {
            if (Done) return;
            if (segmentIndex >= segments.Count) return;
            Record();
            if (imageEvery > 0 && frame % imageEvery == 0) SaveImages();
            frame++;
            segmentTime += Time.deltaTime;
            if (segmentTime >= segments[segmentIndex].Seconds - 1e-5f)
            {
                segmentIndex++;
                segmentTime = 0f;
            }
        }

        private void Record()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-5f);
            var planting = clipAnimation != null ? clipAnimation.FootPlanting : null;
            Vector3 root = player.position;
            Vector3 velocity = hasPrevious ? (root - previousRoot) / dt : Vector3.zero;
            previousRoot = root;
            hasPrevious = true;
            bool finite = true;
            for (int i = 0; i < allBones.Length; i++)
            {
                Vector3 p = allBones[i].position;
                Quaternion q = allBones[i].rotation;
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y)
                    || float.IsInfinity(p.z) || float.IsNaN(q.x) || float.IsNaN(q.y) || float.IsNaN(q.z) || float.IsNaN(q.w))
                {
                    finite = false;
                    break;
                }
            }
            samples.Add(new Sample
            {
                Frame = frame, Segment = segmentIndex, Time = Time.time, Root = root, Yaw = player.eulerAngles.y,
                LocalVelocity = player.InverseTransformDirection(velocity),
                Hips = hips.position, LeftFoot = leftFoot.position, RightFoot = rightFoot.position,
                LeftToe = leftToe ? leftToe.position : leftFoot.position, RightToe = rightToe ? rightToe.position : rightFoot.position,
                LeftHand = leftHand.position, RightHand = rightHand.position, Head = head.position,
                LeftGround = GroundBelow(leftFoot.position), RightGround = GroundBelow(rightFoot.position),
                LeftKnee = Interior(leftUpperLeg, leftLowerLeg, leftFoot), RightKnee = Interior(rightUpperLeg, rightLowerLeg, rightFoot),
                LeftElbow = Interior(leftUpperArm, leftLowerArm, leftHand), RightElbow = Interior(rightUpperArm, rightLowerArm, rightHand),
                ClipWeight = clipAnimation != null ? clipAnimation.Weight : 0f,
                Action = clipAnimation != null ? (int)clipAnimation.CurrentAction : -1,
                BodyYaw = clipAnimation != null ? clipAnimation.BodyYaw : 0f,
                ActionTime = clipAnimation != null ? clipAnimation.CurrentActionTime : 0f,
                ClipLift = clipAnimation != null ? clipAnimation.CurrentLift : 0f,
                CycleRate = clipAnimation != null ? clipAnimation.CurrentCycleRate : 0f,
                Eye = eye != null ? eye.transform.position : Vector3.zero,
                LeftPlanted = planting != null && planting.LeftPlanted, RightPlanted = planting != null && planting.RightPlanted,
                LeftCorrection = planting != null ? planting.LeftCorrection : 0f, RightCorrection = planting != null ? planting.RightCorrection : 0f,
                LeftLift = planting != null ? planting.LeftLift : 0f, RightLift = planting != null ? planting.RightLift : 0f,
                PelvisDrop = planting != null ? planting.PelvisDrop : 0f,
                Finite = finite
            });
        }

        /// <summary>Interior angle at the middle joint in degrees: 180 is a straight limb.</summary>
        public static float Interior(Transform upper, Transform middle, Transform end)
            => Vector3.Angle(upper.position - middle.position, end.position - middle.position);

        private float GroundBelow(Vector3 point)
        {
            var hits = Physics.RaycastAll(point + Vector3.up * .6f, Vector3.down, 3f, groundMask, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.transform.IsChildOf(player)) continue;
                if (hits[i].point.y > best) best = hits[i].point.y;
            }
            return best;
        }

        private void SaveImages()
        {
            Vector3 focus = new Vector3(player.position.x, player.position.y + viewHeight * .42f, player.position.z);
            Vector3 right = player.right, forward = player.forward;
            sideCamera.transform.position = focus + right * 6f;
            sideCamera.transform.rotation = Quaternion.LookRotation(-right, Vector3.up);
            frontCamera.transform.position = focus + forward * 6f;
            frontCamera.transform.rotation = Quaternion.LookRotation(-forward, Vector3.up);
            Save(sideCamera, "side");
            Save(frontCamera, "front");
            Vector3 chest = player.position + Vector3.up * .9f;
            chaseCamera.transform.position = player.position - forward * 2.6f + right * .9f + Vector3.up * 2.5f;
            chaseCamera.transform.rotation = Quaternion.LookRotation(chest - chaseCamera.transform.position, Vector3.up);
            Save(chaseCamera, "chase");
        }

        private void Save(Camera view, string label)
        {
            view.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, imageSize, imageSize), 0, 0);
            readback.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(OutputDirectory, $"{label}_{frame:D5}.png"), readback.EncodeToPNG());
        }

        private void Finish(string error)
        {
            Error = error;
            var keyboard = Keyboard.current;
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            WriteCsv();
            Restore();
            Done = true;
        }

        private void Restore()
        {
            if (!settingsSaved) return;
            Time.captureFramerate = savedCaptureFramerate;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorBehavior;
            InputSystem.settings.backgroundBehavior = savedBackgroundBehavior;
            Application.runInBackground = savedRunInBackground;
            settingsSaved = false;
        }

        private void OnDestroy()
        {
            Restore();
            if (target != null) target.Release();
            if (Active == this) Active = null;
        }

        private void WriteCsv()
        {
            var text = new StringBuilder();
            text.AppendLine("frame,segment,label,time,rootX,rootY,rootZ,yaw,velX,velY,velZ,hipsX,hipsY,hipsZ,"
                + "lfX,lfY,lfZ,rfX,rfY,rfZ,ltX,ltY,ltZ,rtX,rtY,rtZ,lGround,rGround,lKnee,rKnee,lElbow,rElbow,headX,headY,headZ,eyeX,eyeY,eyeZ,clipWeight,cycleRate,lPlanted,rPlanted,lCorrection,rCorrection,lLift,rLift,pelvisDrop,action,bodyYaw,actionTime,clipLift,finite");
            var culture = CultureInfo.InvariantCulture;
            foreach (var s in samples)
            {
                text.Append(s.Frame).Append(',').Append(s.Segment).Append(',').Append(segments[s.Segment].Label).Append(',')
                    .Append(s.Time.ToString("F4", culture)).Append(',');
                Append(text, s.Root); text.Append(s.Yaw.ToString("F2", culture)).Append(',');
                Append(text, s.LocalVelocity); Append(text, s.Hips); Append(text, s.LeftFoot); Append(text, s.RightFoot);
                Append(text, s.LeftToe); Append(text, s.RightToe);
                text.Append(s.LeftGround.ToString("F4", culture)).Append(',').Append(s.RightGround.ToString("F4", culture)).Append(',')
                    .Append(s.LeftKnee.ToString("F1", culture)).Append(',').Append(s.RightKnee.ToString("F1", culture)).Append(',')
                    .Append(s.LeftElbow.ToString("F1", culture)).Append(',').Append(s.RightElbow.ToString("F1", culture)).Append(',');
                Append(text, s.Head); Append(text, s.Eye);
                text.Append(s.ClipWeight.ToString("F3", culture)).Append(',').Append(s.CycleRate.ToString("F3", culture)).Append(',')
                    .Append(s.LeftPlanted ? 1 : 0).Append(',').Append(s.RightPlanted ? 1 : 0).Append(',')
                    .Append(s.LeftCorrection.ToString("F3", culture)).Append(',').Append(s.RightCorrection.ToString("F3", culture)).Append(',')
                    .Append(s.LeftLift.ToString("F3", culture)).Append(',').Append(s.RightLift.ToString("F3", culture)).Append(',')
                    .Append(s.PelvisDrop.ToString("F3", culture)).Append(',')
                    .Append(s.Action).Append(',').Append(s.BodyYaw.ToString("F1", culture)).Append(',')
                    .Append(s.ActionTime.ToString("F3", culture)).Append(',').Append(s.ClipLift.ToString("F3", culture)).Append(',');
                text.Append(s.Finite ? 1 : 0).AppendLine();
            }
            File.WriteAllText(Path.Combine(OutputDirectory, "samples.csv"), text.ToString());
        }

        private static void Append(StringBuilder text, Vector3 v)
        {
            var culture = CultureInfo.InvariantCulture;
            text.Append(v.x.ToString("F4", culture)).Append(',').Append(v.y.ToString("F4", culture)).Append(',')
                .Append(v.z.ToString("F4", culture)).Append(',');
        }
    }
}
