using UnityEngine;

namespace DarkFantasy.Locomotion
{
    /// <summary>
    /// Every length the locomotion system is allowed to reason about, measured off the actual
    /// rig instead of typed in. Tunables are factors of these, so swapping the model or
    /// editing its proportions rescales the whole system without touching code.
    ///
    /// This matters more than it sounds: the zombie is not human-proportioned. Its legs are
    /// 0.287 of its height where a human is ~0.52, its head is 0.381 where a human is ~0.13,
    /// its thigh is 2.33x its shin where a human is about 1:1, and its arms are longer than
    /// its legs. Numbers lifted from human locomotion are off by roughly a factor of two.
    ///
    /// Two different origins live in this struct and they are not interchangeable.
    /// <see cref="LegLength"/> is measured from the <c>Hips</c> bone down to the sole.
    /// Everything about reach — <see cref="LegChain"/>, <see cref="ReachLimit"/>, the IK solver
    /// itself — is rooted at the <c>UpperLeg</c> joint, because that is where the bone chain
    /// starts. <see cref="HipToJointDrop"/> is the only value that converts between the two;
    /// any reach calculation that skips it is measuring from the wrong point.
    /// </summary>
    [System.Serializable]
    public struct RigMetrics
    {
        public float Height;
        public float LegLength;    // Hips bone down to the sole, not the bone chain and not what IK can span
        public float Thigh;
        public float Shin;
        public float StanceWidth;
        public float AnkleHeight;  // vertical only: the Foot bone is the ankle, not the sole
        public float RootToSole;
        public float ArmLength;
        public float HeadSize;
        public float TorsoLength;

        /// <summary>
        /// Vertical drop from the <c>Hips</c> bone down to the <c>UpperLeg</c> joint, signed:
        /// positive when the joint hangs below the bone. This is the piece that reconciles
        /// <see cref="LegLength"/> (hips to sole) with <see cref="LegChain"/> (joint to ankle).
        ///
        /// On this rig it is -0.0030: the joints sit three millimetres <em>above</em> the Hips
        /// bone, so the pelvis buys the leg no extra reach at all. That is why standing the
        /// pelvis at <see cref="LegLength"/> does not work here — see <see cref="RestLegSpan"/>.
        ///
        /// <c>Measure()</c> must fill this from <c>hips.position.y - leftUpperLeg.position.y</c>.
        /// Leaving it at zero silently re-introduces the mismatch it exists to expose.
        /// </summary>
        public float HipToJointDrop;

        /// <summary>Sum of the two leg bones, measured from the <c>UpperLeg</c> joint to the
        /// ankle. Shorter than <see cref="LegLength"/> both because the rest pose is not fully
        /// extended and because it starts lower — this, not LegLength, bounds what IK can
        /// reach.</summary>
        public float LegChain => Thigh + Shin;

        /// <summary>Furthest a foot target may sit from the <c>UpperLeg</c> joint — not from the
        /// Hips bone — before the leg is asked to stretch. Kept just under the chain so the
        /// solver never sits exactly on the singularity.</summary>
        public float ReachLimit => 0.98f * LegChain;

        /// <summary>
        /// <em>Closest</em> a foot target may sit to the <c>UpperLeg</c> joint before the leg folds:
        /// the near end of the same annulus <see cref="ReachLimit"/> bounds from outside.
        /// <see cref="TwoBoneIk"/> clamps its working distance to <c>|Thigh - Shin|</c> and answers
        /// anything nearer by laying the shin flat back along the thigh — no exception, no log, and
        /// the foot ends up short of its world target with a hyper-folded knee.
        ///
        /// On a human rig thigh and shin are near enough equal that this radius is millimetres and
        /// nobody ever meets it. Here the thigh is 2.33x the shin, so it is 0.1851 — 40% of the
        /// whole chain, and only 0.0345 short of the vertical the flat-ground pose already stands
        /// at once a slope has taken the pelvis down toward the lower foot.
        ///
        /// Held 2% <em>outside</em> the fold radius, the mirror of the 2% <see cref="ReachLimit"/>
        /// keeps inside the straight one, so neither end of the annulus is ever solved for exactly
        /// on the singularity.
        /// </summary>
        public float FoldLimit => 1.02f * Mathf.Abs(Thigh - Shin);

        /// <summary>
        /// Vertical half of the fold envelope: the <em>least</em> the <c>UpperLeg</c> joint may sit
        /// above a foot target <paramref name="horizontalOffset"/> away from it and still be outside
        /// <see cref="FoldLimit"/>. Zero once the horizontal offset alone clears the fold, which is
        /// the ordinary case — the interesting one is a foot near enough under its own hip that only
        /// height keeps it out.
        ///
        /// The exact counterpart of <see cref="ReachSpan"/>, and deliberately shaped like it: the
        /// pelvis has to stand between the two, and code that reads one and not the other is solving
        /// half an annulus.
        /// </summary>
        public float FoldSpan(float horizontalOffset)
        {
            float fold = Mathf.Max(FoldLimit, 0f);
            return Mathf.Sqrt(Mathf.Max(fold * fold - horizontalOffset * horizontalOffset, 0f));
        }

        /// <summary>
        /// The <em>lowest</em> the <c>Hips</c> bone may stand above the ground plane while a foot
        /// target <paramref name="horizontalOffset"/> away is still outside <see cref="FoldLimit"/>
        /// — the floor to <see cref="HipsHeightForReach"/>'s ceiling, in the same frame and with the
        /// same ankle and joint conversions folded in.
        /// </summary>
        public float HipsHeightForFold(float horizontalOffset)
        {
            return AnkleHeight + HipToJointDrop + FoldSpan(horizontalOffset);
        }

        /// <summary>
        /// Height of the IK root (the <c>UpperLeg</c> joint) above the sole in the rest pose.
        /// Use this, never <see cref="LegLength"/>, as the origin of any reach calculation.
        /// </summary>
        public float IkRootHeight => LegLength - HipToJointDrop;

        /// <summary>
        /// Vertical distance the bone chain would have to span if the pelvis stood at
        /// <see cref="LegLength"/> above the ground: IK root down to a foot target sitting one
        /// <see cref="AnkleHeight"/> off the floor.
        ///
        /// On this rig that is 0.4616 against a <see cref="ReachLimit"/> of 0.4540 — already
        /// 1.7% past the limit and 99.6% of the raw chain, i.e. a locked-straight knee with the
        /// foot directly under the hips and zero stride. Anything that puts the pelvis at
        /// LegLength therefore hands the solver targets it cannot hit, and TwoBoneIk answers
        /// out-of-range targets by straightening rather than failing, so the feet would slide
        /// off their world targets silently. Use <see cref="HipsHeightForReach"/> instead.
        /// </summary>
        public float RestLegSpan => IkRootHeight - AnkleHeight;

        /// <summary>
        /// The highest the <c>Hips</c> bone may stand above the ground plane while a foot target
        /// <paramref name="horizontalOffset"/> away — half a stride plus whatever lateral offset
        /// the stance carries — is still inside <see cref="ReachLimit"/>. This is the rest height
        /// the hips solver wants; <see cref="LegLength"/> is not it.
        ///
        /// Offsets past the chain clamp to the joint sitting on the target's own height rather
        /// than producing a NaN.
        /// </summary>
        /// <remarks>
        /// There is deliberately no overload that holds a margin back out of
        /// <see cref="ReachLimit"/> for excursions of the <c>UpperLeg</c> joint itself. There was
        /// one, and a reserve is the wrong shape for that job: a joint displacement is a vector, it
        /// costs reach only to the extent it runs along the line from the joint to its own foot
        /// target, and it moves the two joints in opposite directions — so a scalar taken off the
        /// limit and handed to both legs charges each of them for the other's swing as well as its
        /// own, 0.1396 m of crouch on this rig for a pose that geometrically costs 0.0434.
        /// <c>HipsSolver.JointShift</c> applies the displacement to the geometry instead.
        /// </remarks>
        public float HipsHeightForReach(float horizontalOffset)
        {
            return AnkleHeight + HipToJointDrop + ReachSpan(horizontalOffset);
        }

        /// <summary>
        /// How far the <c>UpperLeg</c> joint may sit above a foot target that is
        /// <paramref name="horizontalOffset"/> away from it horizontally:
        /// <c>sqrt(ReachLimit² - horizontal²)</c>, the vertical half of the reach envelope.
        ///
        /// The whole envelope in one expression, because more than one thing has to agree on it and
        /// they are in different files. <c>HipsSolver</c> spends it deciding where the pelvis
        /// stands, and <c>FootPlanner.OutOfReach</c> has to predict the same number to tell a foot
        /// the body has walked away from apart from one it is merely striding over — a test built on
        /// a different guess either re-plants during ordinary gait or, as it did, never fires at all.
        ///
        /// It shrinks as the horizontal grows, which is why one shared value cannot serve two feet
        /// that are not the same distance away: at strideFactor 0.7 it is 0.4161 at the stride's own
        /// 0.1817, and 0.3926 once a 50 degree ramp has added the ankle offset's horizontal share.
        /// </summary>
        public float ReachSpan(float horizontalOffset)
        {
            float reach = Mathf.Max(ReachLimit, 0f);
            return Mathf.Sqrt(Mathf.Max(reach * reach - horizontalOffset * horizontalOffset, 0f));
        }

        /// <summary>Turns a tunable factor into a length on this particular rig.</summary>
        public float Scaled(float factor) => factor * LegLength;

        /// <summary><see cref="HipToJointDrop"/> is deliberately not checked: it is legitimately
        /// zero or negative on rigs whose hip joints sit level with the pelvis bone, this one
        /// included.</summary>
        public bool IsValid => Height > 0f && LegLength > 0f && Thigh > 0f && Shin > 0f;

        /// <summary>
        /// Measures the rig in whatever pose it is currently in — call this from Awake before
        /// anything has posed it, so it reads the bind pose.
        /// </summary>
        public static RigMetrics Measure(Animator animator, SkinnedMeshRenderer skin)
        {
            var m = new RigMetrics();
            if (animator == null || skin == null || skin.sharedMesh == null)
            {
                return m;
            }

            Transform hips = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Hips);
            Transform head = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Head);
            Transform chest = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.Chest);
            Transform lUpLeg = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperLeg);
            Transform lLoLeg = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftLowerLeg);
            Transform lFoot = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftFoot);
            Transform rFoot = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.RightFoot);
            Transform lUpArm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftUpperArm);
            Transform lLoArm = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftLowerArm);
            Transform lHand = DarkFantasy.Locomotion.CharacterBones.Resolve(animator, HumanBodyBones.LeftHand);
            if (hips == null || head == null || lFoot == null || rFoot == null)
            {
                return m;
            }

            // Everything below the bones needs the mesh's CPU-side vertex data, and this model
            // ships with Read/Write disabled (zombie-rigged.fbx.meta: isReadable 0). A player
            // build drops that data entirely, so BakeMesh and the per-vertex reads throw a
            // UnityException there — out of Awake, leaving every consumer with a default
            // RigMetrics and no locomotion at all. Fall back to what the renderer can still
            // report instead: its world bounds, which the bind pose fits, since Measure runs
            // before anything has posed the rig.
            float soleY;
            float topY;
            float footSoleY;
            if (skin.sharedMesh.isReadable)
            {
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                Vector3[] verts = baked.vertices;
                Matrix4x4 toWorld = skin.transform.localToWorldMatrix;

                soleY = float.PositiveInfinity;
                topY = float.NegativeInfinity;
                for (int i = 0; i < verts.Length; i++)
                {
                    float y = toWorld.MultiplyPoint3x4(verts[i]).y;
                    if (y < soleY) soleY = y;
                    if (y > topY) topY = y;
                }

                footSoleY = LowestVertexOfBone(skin, baked, toWorld, "LeftFoot", soleY);
                Object.DestroyImmediate(baked);
            }
            else
            {
                Bounds bounds = skin.bounds;
                soleY = bounds.min.y;
                topY = bounds.max.y;
                footSoleY = soleY;   // no per-vertex data, so the whole-mesh sole is the best ankle reference
                Debug.LogWarning(
                    $"RigMetrics: mesh '{skin.sharedMesh.name}' has Read/Write disabled, so Height, " +
                    "LegLength and AnkleHeight come from the renderer bounds rather than the skin. " +
                    "Enable Read/Write in the model importer for exact numbers.", skin);
            }

            // A floating skull is intentionally absent from the skinned body mesh.
            var floating = animator.GetComponent<WatcherFloatingSkull>();
            if (floating != null && floating.SkullRenderer != null)
                topY = Mathf.Max(topY, floating.SkullRenderer.bounds.max.y);
            m.Height = topY - soleY;
            m.LegLength = hips.position.y - soleY;
            m.Thigh = lUpLeg != null && lLoLeg != null ? Vector3.Distance(lUpLeg.position, lLoLeg.position) : 0f;
            m.Shin = lLoLeg != null ? Vector3.Distance(lLoLeg.position, lFoot.position) : 0f;
            // Along the character's own right vector, not world x: the character is spawned yawed
            // in the test scene, and a world-axis reading would shrink with cos(yaw) — zero at
            // 90 degrees, which collapses the stance to a tightrope and stops turn-in-place
            // from ever accumulating stride.
            m.StanceWidth = Mathf.Abs(Vector3.Dot(lFoot.position - rFoot.position, animator.transform.right));
            m.AnkleHeight = lFoot.position.y - footSoleY;
            // The one value that converts LegLength (Hips to sole) into the chain's own origin.
            // Leaving it at zero silently puts every reach calculation back on the Hips bone.
            m.HipToJointDrop = lUpLeg != null ? hips.position.y - lUpLeg.position.y : 0f;
            m.RootToSole = animator.transform.position.y - soleY;
            m.ArmLength = lUpArm != null && lLoArm != null && lHand != null
                ? Vector3.Distance(lUpArm.position, lLoArm.position) + Vector3.Distance(lLoArm.position, lHand.position)
                : 0f;
            m.HeadSize = topY - head.position.y;
            m.TorsoLength = chest != null
                ? Vector3.Distance(hips.position, chest.position) + Vector3.Distance(chest.position, head.position)
                : Vector3.Distance(hips.position, head.position);
            return m;
        }

        /// <summary>
        /// Lowest world-space vertex weighted mostly to one bone. Used for the ankle offset:
        /// the sole under the foot, not the lowest point of the whole mesh, which on a posed
        /// rig can belong to the other leg.
        ///
        /// Reads the bone weights off the imported mesh, which requires Read/Write to be
        /// enabled on it; without that the call throws rather than returning empty, so the
        /// caller's fallback is returned instead.
        /// </summary>
        private static float LowestVertexOfBone(
            SkinnedMeshRenderer skin, Mesh baked, Matrix4x4 toWorld, string boneName, float fallback)
        {
            if (skin.sharedMesh == null || !skin.sharedMesh.isReadable)
            {
                return fallback;
            }

            int boneIndex = -1;
            for (int i = 0; i < skin.bones.Length; i++)
            {
                if (skin.bones[i] != null && skin.bones[i].name == boneName)
                {
                    boneIndex = i;
                    break;
                }
            }

            if (boneIndex < 0)
            {
                return fallback;
            }

            var weights = skin.sharedMesh.GetAllBoneWeights();
            var perVertex = skin.sharedMesh.GetBonesPerVertex();
            Vector3[] verts = baked.vertices;

            float lowest = float.PositiveInfinity;
            int cursor = 0;
            for (int v = 0; v < perVertex.Length && v < verts.Length; v++)
            {
                int count = perVertex[v];
                for (int k = 0; k < count; k++)
                {
                    var w = weights[cursor + k];
                    if (w.boneIndex == boneIndex && w.weight > 0.5f)
                    {
                        float y = toWorld.MultiplyPoint3x4(verts[v]).y;
                        if (y < lowest) lowest = y;
                        break;
                    }
                }

                cursor += count;
            }

            return float.IsPositiveInfinity(lowest) ? fallback : lowest;
        }
    }
}
