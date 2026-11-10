using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;

namespace DarkFantasy.EditorTools
{
    /// <summary>
    /// Possesses the scene's lab Player with the imported humanoid body: the model goes under the existing
    /// Player object, the ProceduralRig drives it, <see cref="PlayerBodyMover"/> replaces
    /// <see cref="FirstPersonController"/> (disabled, not deleted — one click brings the human
    /// controller back), and the existing camera becomes a <see cref="PlayerHeadCamera"/> on
    /// the head bone.
    ///
    /// Also lays the held-item groundwork: an <c>ItemSocket_R</c> transform on the RightHand
    /// bone, and nothing in it. The socket is the contract — first person and other players
    /// both see whatever hangs there because it hangs off the one shared skeleton; there is no
    /// separate FP-arms rig to keep in sync. The socket's local pose is the artist's to nudge
    /// by eye; a rebuild keeps it, same rule as the bench keeps the hand-placed model.
    ///
    /// What goes IN the socket is not this tool's business (B4, 2026-08-01). Props are prefabs
    /// carrying <c>HeldItem</c>, and <c>ItemHands</c> on the Player puts them there — see
    /// <see cref="TorchItemSetup"/> for the torch that used to be welded on here.
    ///
    /// Idempotent like everything under Dark Fantasy/*.
    /// </summary>
    public static class PlayerBodySetup
    {
        private const string PlayerName = "Player";
        private const string ModelPath = "Assets/Game/Art/Models/zombie-rigged.fbx";
        private const string SocketName = "ItemSocket_R";

        [MenuItem("Dark Fantasy/Labs/Apply Imported Humanoid Body")]
        public static void Build()
        {
            GameObject player = GameObject.Find(PlayerName);
            if (player == null)
            {
                Debug.LogError("Possess: no 'Player' object in the scene.");
                return;
            }

            if (GloomSproutSetup.Available)
            {
                GloomSproutSetup.ApplyToHost(player);
                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
            {
                Debug.LogError($"Possess: model not found at {ModelPath}.");
                return;
            }

            var controller = player.GetComponent<CharacterController>();
            if (controller == null)
            {
                Debug.LogError("Possess: Player has no CharacterController.");
                return;
            }

            // The human controller steps aside but stays: possession must be reversible with a
            // checkbox, not a git revert.
            var human = player.GetComponent<FirstPersonController>();
            if (human != null && human.enabled)
            {
                Undo.RecordObject(human, "Labs/Apply Imported Humanoid Body");
                human.enabled = false;
            }

            // Rebuild the model child from scratch, keeping a hand-placed local pose — the
            // same contract as ProceduralBenchSetup, for the same reason.
            Vector3? handPlacedPosition = null;
            Quaternion? handPlacedRotation = null;
            Vector3? socketPosition = null;
            Quaternion? socketRotation = null;
            Transform stale = FindModelChild(player.transform);
            if (stale != null)
            {
                handPlacedPosition = stale.localPosition;
                handPlacedRotation = stale.localRotation;

                // The socket lives INSIDE the model child and dies with it — its artist-nudged
                // local pose is carried across the rebuild by hand, exactly like the model's.
                var staleAnimator = stale.GetComponent<Animator>();
                Transform staleHand = staleAnimator != null
                    ? ProceduralBenchSetup.FindBone(staleAnimator, HumanBodyBones.RightHand)
                    : null;
                Transform staleSocket = staleHand != null ? staleHand.Find(SocketName) : null;
                if (staleSocket != null)
                {
                    socketPosition = staleSocket.localPosition;
                    socketRotation = staleSocket.localRotation;
                }
            }

            // Spring bone NAMES, captured while the old skeleton is still alive: the entries'
            // numbers survive on the Player's ProceduralRig, but their Bone references die with
            // the model child and a destroyed reference does not remember what it pointed at.
            var springBoneNames = new System.Collections.Generic.List<string>();
            var existingRig = player.GetComponent<ProceduralRig>();
            if (existingRig != null)
            {
                var probe = new SerializedObject(existingRig);
                SerializedProperty existingSprings = probe.FindProperty("springs");
                for (int i = 0; existingSprings != null && i < existingSprings.arraySize; i++)
                {
                    var bone = existingSprings.GetArrayElementAtIndex(i)
                        .FindPropertyRelative("Bone").objectReferenceValue as Transform;
                    springBoneNames.Add(bone != null ? bone.name : null);
                }
            }

            // Validated BEFORE it is parented under Player: a failure path that returns with a
            // half-built child in place would poison the next run — the stale-capture above
            // records the broken pose as "hand-placed", or, with no Animator on the instance,
            // FindModelChild never recognises it and every re-run stacks another copy.
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(model);
            Undo.RegisterCreatedObjectUndo(rig, "Labs/Apply Imported Humanoid Body");

            var animator = rig.GetComponent<Animator>();
            var skin = rig.GetComponentInChildren<SkinnedMeshRenderer>(true);
            MeshyZombieSetup.ApplyVisual(skin);
            RigMetrics metrics = animator != null && skin != null
                ? RigMetrics.Measure(animator, skin)
                : default;
            if (animator == null || skin == null || !metrics.IsValid)
            {
                Object.DestroyImmediate(rig);
                Debug.LogError(
                    animator == null || skin == null
                        ? "Possess: the model has no Animator or no SkinnedMeshRenderer; scene left untouched."
                        : "Possess: RigMetrics came back invalid (Read/Write off on the model?); scene left untouched.");
                return;
            }

            // The old child dies only now, after the replacement has proven itself — a failed
            // run leaves the previous possession fully intact.
            if (stale != null)
            {
                Undo.DestroyObjectImmediate(stale.gameObject);
            }

            rig.transform.SetParent(player.transform, false);

            // Where the OLD capsule's lowest point sat, measured before the resize: the human
            // Player was authored with the capsule centred on the transform (pivot at the
            // waist, transform ~1.1 m up), while the imported rig convention puts the contact plane
            // AT the transform. Resize without re-anchoring and the body plus its capsule hang
            // a metre in the air in edit mode — the seventh possession's "гигантский столб" —
            // and every play session opens with a spawn drop.
            float oldBottom = player.transform.position.y
                + controller.center.y - controller.height * 0.5f;

            Undo.RecordObject(controller, "Labs/Apply Imported Humanoid Body");
            controller.height = metrics.Height;
            // The WIDEST part of this creature is the skull, not the stance: HeadSize 0.65 m
            // against a 0.36 m stance. A stance-sized capsule leaves the head 0.15 m proud of
            // the collider on every side, so two players' heads pass through each other before
            // their capsules ever touch — the eleventh play test. The capsule must cover the
            // head; the feet stay comfortably inside.
            controller.radius = Mathf.Max(metrics.StanceWidth * 0.5f, metrics.HeadSize * 0.5f);

            // Capped, NOT a straight fraction of the radius. A CharacterController rests hovering
            // about one skin width off the floor, and FootPlanner's surface-drift grace —
            // Scaled(0.12) = 0.062 m — has to absorb that hover: when the skull-sized radius took
            // skin from 0.018 to 0.035, the resting hover crept to ~0.07, every frame read as
            // "the body left the surface the feet stand on", and the planner Reset the gait EVERY
            // frame — feet glued to a gliding body, the thirteenth play test. 0.02 keeps the
            // hover well inside the grace at any radius this creature will ever have.
            controller.skinWidth = Mathf.Min(controller.radius * 0.1f, 0.02f);
            controller.center = new Vector3(0f, metrics.Height * 0.5f - controller.skinWidth, 0f);
            controller.stepOffset = Mathf.Min(controller.stepOffset, metrics.Scaled(0.35f));

            Undo.RecordObject(player.transform, "Labs/Apply Imported Humanoid Body");
            Vector3 anchored = player.transform.position;
            anchored.y = oldBottom + controller.skinWidth;
            player.transform.position = anchored;

            rig.transform.localPosition = handPlacedPosition ?? new Vector3(0f, metrics.RootToSole, 0f);
            rig.transform.localRotation = handPlacedRotation ?? Quaternion.identity;

            var mover = player.GetComponent<PlayerBodyMover>();
            if (mover == null)
            {
                mover = Undo.AddComponent<PlayerBodyMover>(player);
            }

            var moverSo = new SerializedObject(mover);
            SetRef(moverSo, "rigAnimator", animator);
            SetRef(moverSo, "rigSkin", skin);
            moverSo.ApplyModifiedPropertiesWithoutUndo();

            var procedural = player.GetComponent<ProceduralRig>();
            if (procedural == null)
            {
                procedural = Undo.AddComponent<ProceduralRig>(player);
            }

            var rigSo = new SerializedObject(procedural);
            SetRef(rigSo, "animator", animator);
            SetRef(rigSo, "skin", skin);
            SetRef(rigSo, "sourceBehaviour", mover);
            SetRef(rigSo, "walkingClip", MeshyLocomotionSetup.LoadClip("Walking"));
            SetRef(rigSo, "runningClip", MeshyLocomotionSetup.LoadClip("Running"));
            SerializedProperty mask = rigSo.FindProperty("groundMask");
            if (mask != null)
            {
                mask.intValue = ~0;
            }

            // Springs are written ONCE, on first possession. A re-run must not reset them: the
            // tester pins SwingLever from the derived-lever log and hand-tunes swing degrees
            // and the carry-arm RestOffset, and "refresh the model" silently reverting all of
            // that is the exact class of loss the hand-placed-pose capture above exists to
            // prevent. The bones inside the entries die with the old model child though, so
            // rebind Bone references by slot while keeping every number.
            SerializedProperty springsProp = rigSo.FindProperty("springs");
            if (springsProp == null || springsProp.arraySize == 0)
            {
                ProceduralBenchSetup.WriteSprings(rigSo, animator);
            }
            else
            {
                RebindSpringBones(springsProp, animator, springBoneNames);
                // Bones the table has and the scene does not — a spring DESIGNED after this
                // scene was tuned — arrive here without touching a single tuned number.
                ProceduralBenchSetup.MergeMissingSprings(rigSo, animator);
            }

            rigSo.ApplyModifiedPropertiesWithoutUndo();

            WireCamera(player, mover, animator);
            BuildItemSocket(animator, metrics, socketPosition, socketRotation);
            RagdollBuilder.Build(player, animator, metrics);

            var headLook = player.GetComponent<HeadYawLook>();
            if (headLook == null)
            {
                headLook = Undo.AddComponent<HeadYawLook>(player);
            }

            var headLookSo = new SerializedObject(headLook);
            SetRef(headLookSo, "mover", mover);
            SetRef(headLookSo, "rigAnimator", animator);
            headLookSo.ApplyModifiedPropertiesWithoutUndo();

            var headHide = player.GetComponent<HeadSelfHide>();
            if (headHide == null)
            {
                headHide = Undo.AddComponent<HeadSelfHide>(player);
            }

            var headHideSo = new SerializedObject(headHide);
            SetRef(headHideSo, "rigAnimator", animator);
            headHideSo.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(player);
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            Selection.activeGameObject = player;

            // Speeds computed from the metrics THIS run measured — the component's own
            // properties read the Awake-time metrics, which in edit mode is the unmeasured
            // default, and its fallback stride happens to match this rig to two decimals: the
            // one coincidence that would keep a wrong number invisible for months.
            float stride = metrics.Scaled(0.7f);
            Debug.Log(
                "Imported humanoid body applied to the lab player.\n" +
                $"  capsule height {controller.height:F3} radius {controller.radius:F3}\n" +
                $"  walk {stride * 2.6f:F2} m/s sprint {stride * 4.5f:F2} m/s (rig-sized)\n" +
                "  FirstPersonController disabled, not removed — re-enable it and disable " +
                "PlayerBodyMover+PlayerHeadCamera to get the human controller back.\n" +
                $"  {SocketName} sits empty on the RightHand bone — nudge it by eye, a rebuild " +
                "keeps the pose. Props go in it via Dark Fantasy/Build Torch Item and ItemHands.",
                player);
        }

        /// <summary>
        /// Points surviving spring entries at the NEW skeleton's bones by the names captured
        /// off the old one. Every tuned number stays; only the dead references heal. A name
        /// the new skeleton lacks logs rather than silently leaving a dead spring.
        /// </summary>
        private static void RebindSpringBones(
            SerializedProperty springs, Animator animator,
            System.Collections.Generic.List<string> names)
        {
            Transform[] all = animator.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < springs.arraySize; i++)
            {
                string wanted = i < names.Count ? names[i] : null;
                if (string.IsNullOrEmpty(wanted))
                {
                    continue;
                }

                Transform found = null;
                foreach (Transform t in all)
                {
                    if (t.name == wanted)
                    {
                        found = t;
                        break;
                    }
                }

                if (found == null)
                {
                    Debug.LogWarning($"Possess: new skeleton has no bone '{wanted}'; spring {i} left unbound.");
                }

                springs.GetArrayElementAtIndex(i)
                    .FindPropertyRelative("Bone").objectReferenceValue = found;
            }
        }

        /// <summary>The instantiated model child, recognised by its Animator — the camera is
        /// also a child of Player and must not be treated as a stale model.</summary>
        private static Transform FindModelChild(Transform player)
        {
            foreach (Transform child in player)
            {
                if (child.GetComponent<Animator>() != null)
                {
                    return child;
                }
            }

            return null;
        }

        private static void WireCamera(GameObject player, PlayerBodyMover mover, Animator animator)
        {
            Camera camera = player.GetComponentInChildren<Camera>(true);
            if (camera == null)
            {
                Debug.LogWarning("Possess: Player has no camera child; PlayerHeadCamera not added.");
                return;
            }

            // 0.02, not the default 0.3: at pitch the near plane otherwise starts inside the
            // chest, the frame fills with culled backfaces and looking down shows solid black —
            // measured on the first possessed play test. Thinner still since the obstruction
            // spherecast can park the lens a centimetre off a wall, and the near plane has to
            // fit in that gap.
            Undo.RecordObject(camera, "Labs/Apply Imported Humanoid Body");
            camera.nearClipPlane = Mathf.Min(camera.nearClipPlane, 0.02f);

            var eye = camera.GetComponent<PlayerHeadCamera>();
            if (eye == null)
            {
                eye = Undo.AddComponent<PlayerHeadCamera>(camera.gameObject);
            }

            var so = new SerializedObject(eye);
            SetRef(so, "mover", mover);
            SetRef(so, "rigAnimator", animator);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// The held-item contract: one socket transform on the hand bone. The model child is
        /// rebuilt from scratch, so the socket is re-created every run — the artist's nudged
        /// local pose is captured off the stale skeleton by the caller and re-applied here.
        /// </summary>
        private static void BuildItemSocket(
            Animator animator, RigMetrics metrics, Vector3? keepPosition, Quaternion? keepRotation)
        {
            Transform hand = ProceduralBenchSetup.FindBone(animator, HumanBodyBones.RightHand);
            if (hand == null)
            {
                Debug.LogWarning("Possess: no RightHand bone; item socket skipped.");
                return;
            }

            Transform socket = hand.Find(SocketName);
            if (socket == null)
            {
                socket = new GameObject(SocketName).transform;
                Undo.RegisterCreatedObjectUndo(socket.gameObject, "Labs/Apply Imported Humanoid Body");
                socket.SetParent(hand, false);

                // The hand bone carries the FBX unit compensation — this rig's skeleton children
                // are scaled x100 against centimetre bone units — and a socket that inherits it
                // turns a 0.035 m torch into a 3.5 x 9 m pillar hanging off the wrist (the ninth
                // play test's "гигантский столб"). Counter-scale the socket so everything
                // parented to it lives in TRUE METRES, whatever the exporter did.
                Vector3 lossy = hand.lossyScale;
                socket.localScale = new Vector3(
                    1f / Mathf.Max(Mathf.Abs(lossy.x), 1e-6f),
                    1f / Mathf.Max(Mathf.Abs(lossy.y), 1e-6f),
                    1f / Mathf.Max(Mathf.Abs(lossy.z), 1e-6f));

                // A palm's breadth below the wrist joint, in METRES, converted into the bone's
                // scaled frame, unless a nudged pose survived the rebuild. Direction is a guess
                // the artist corrects by eye — nothing on this rig records where the palm faces.
                socket.localPosition = keepPosition
                    ?? Vector3.Scale(
                        Vector3.down * metrics.Scaled(0.06f),
                        new Vector3(
                            1f / Mathf.Max(Mathf.Abs(lossy.x), 1e-6f),
                            1f / Mathf.Max(Mathf.Abs(lossy.y), 1e-6f),
                            1f / Mathf.Max(Mathf.Abs(lossy.z), 1e-6f)));
                socket.localRotation = keepRotation ?? Quaternion.identity;
            }

            // No prop is created here any more. Possession builds the SOCKET and stops: what hangs
            // in it is an item's business, and the torch that used to be welded on at this point
            // now lives in Assets/Game/Prefabs/Item_Torch.prefab with a HeldItem on it. Building a
            // prop here again would give this rig one privileged object that can never be dropped
            // — the exact thing B4 exists to undo. See Dark Fantasy/Build Torch Item.
        }

        private static void SetRef(SerializedObject so, string path, Object value)
        {
            SerializedProperty p = so.FindProperty(path);
            if (p != null)
            {
                p.objectReferenceValue = value;
            }
            else
            {
                Debug.LogWarning($"Possess: no serialized field '{path}' on {so.targetObject.GetType().Name}.");
            }
        }
    }
}
