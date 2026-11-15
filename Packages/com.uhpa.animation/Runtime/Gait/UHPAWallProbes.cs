using System.Collections.Generic;
using UHPA.Baked;
using UHPA.Contacts;
using UHPA.Contacts.Batched;
using Unity.Mathematics;
using UnityEngine;

namespace UHPA.Gait
{
    /// <summary>Short horizontal rays share the terrain batch; no independent physics query or per-frame allocation.</summary>
    public sealed class UHPAWallProbes
    {
        public const int MaximumProbes = 30;
        private readonly int[] slots = new int[MaximumProbes];
        private readonly IReadOnlyList<Collider> self;
        private int owner;
        private bool collected;
        public UHPAWallProbes(IReadOnlyList<Collider> selfColliders = null) => self = selfColliders;

        public void Collect(UHPASurfaceQueryBatch batch, in UHPABodyData body, in UHPAGaitSettings settings,
            Vector3 root, Quaternion rotation, Vector3 ground)
        {
            if (owner == 0) owner = batch.RegisterOwner(self);
            float l = body.MinimumLegReach;
            float floor = .5f * (body.LeftLeg.ContactReference.y + body.RightLeg.ContactReference.y);
            float shoulder = .5f * (body.LeftArm.UpperReference.y + body.RightArm.UpperReference.y) - floor;
            float chest = body.ChestReference.y - floor;
            // Feet see faces above walkable step height, so stair risers do not become infinite wall planes.
            float footY = ground.y + (settings.StepOverFraction + settings.WallFootClearanceFraction) * l;
            float chestY = ground.y + math.lerp(chest, shoulder, .5f);
            float handY = ground.y + shoulder - settings.WallProbeHandDropFraction * math.min(body.LeftArm.Reach, body.RightArm.Reach);
            for (int layer = 0; layer < 3; layer++)
            {
                var start = new Vector3(root.x, layer == 0 ? footY : layer == 1 ? chestY : handY, root.z);
                float range = layer == 0 ? settings.WalkStrideMaxFraction * l : math.max(body.LeftArm.Reach, body.RightArm.Reach)
                    + .5f * math.distance(body.LeftArm.UpperReference, body.RightArm.UpperReference);
                for (int dir = 0; dir < 4; dir++)
                {
                    Vector3 d = rotation * (dir == 0 ? Vector3.forward : dir == 1 ? Vector3.back : dir == 2 ? Vector3.left : Vector3.right);
                    slots[layer * 4 + dir] = batch.Add(owner, new SupportProbeRequest(start, start,
                        Quaternion.identity, Vector3.zero, -d, 0f, range, 0f, 4f * body.Height, 90f));
                }
                // A forward swinging hand or toe can meet a finite wall before the root reaches
                // its side face. The same side rays ahead/behind the root see those caps early.
                // Reach is measured per rig; half a leg also covers the foot's leading envelope.
                float look = math.max(settings.WallProbeLookaheadFraction * l, math.max(body.LeftArm.Reach, body.RightArm.Reach));
                Vector3 forward = rotation * Vector3.forward;
                for (int ahead = 0; ahead < 2; ahead++)
                {
                    Vector3 shifted = start + forward * (ahead == 0 ? look : -look);
                    for (int side = 0; side < 2; side++)
                    {
                        Vector3 d = rotation * (side == 0 ? Vector3.left : Vector3.right);
                        slots[12 + layer * 4 + ahead * 2 + side] = batch.Add(owner,
                            new SupportProbeRequest(shifted, shifted, Quaternion.identity, Vector3.zero,
                                -d, 0f, range, 0f, 4f * body.Height, 90f));
                    }
                }
            }
            for (int side = 0; side < 2; side++)
            {
                var arm = side == 0 ? body.LeftArm : body.RightArm;
                Vector3 start = root + rotation * (Vector3)arm.UpperReference;
                for (int direction = 0; direction < 3; direction++)
                {
                    Vector3 ray = rotation * (direction == 0 ? Vector3.forward : direction == 1 ? Vector3.back
                        : side == 0 ? Vector3.left : Vector3.right);
                    slots[24 + side * 3 + direction] = batch.Add(owner, new SupportProbeRequest(start, start,
                        Quaternion.identity, Vector3.zero, -ray, 0, arm.Reach, 0, 4f * body.Height, 90));
                }
            }
            collected = true;
        }

        public void Fill(UHPASurfaceQueryBatch batch, ref UHPAGaitInput input)
        {
            if (!collected) return;
            var chest = Planes(batch, 4);
            if (chest.Front.Valid == 0) chest.Front = First(Hit(batch, 24), Hit(batch, 27));
            if (chest.Back.Valid == 0) chest.Back = First(Hit(batch, 25), Hit(batch, 28));
            if (chest.Left.Valid == 0) chest.Left = Hit(batch, 26);
            if (chest.Right.Valid == 0) chest.Right = Hit(batch, 29);
            var feet = Planes(batch, 0);
            feet.Front = Tall(feet.Front, chest.Front);
            feet.Back = Tall(feet.Back, chest.Back);
            feet.Left = Tall(feet.Left, chest.Left);
            feet.Right = Tall(feet.Right, chest.Right);
            input.Walls = new UHPAWallSample { Valid = 1, Feet = feet, Chest = chest, Hands = Planes(batch, 8) };
        }

        private static UHPAGroundHit First(UHPAGroundHit a, UHPAGroundHit b) => a.Valid != 0 ? a : b;

        private static UHPAGroundHit Tall(UHPAGroundHit foot, UHPAGroundHit chest)
        {
            if (foot.Valid == 0 || chest.Valid == 0 || math.dot(foot.Normal, chest.Normal) < .99f
                || math.abs(math.dot(chest.Point - foot.Point, foot.Normal)) > 1e-3f) return default;
            return foot;
        }

        private UHPAWallPlanes Planes(UHPASurfaceQueryBatch batch, int offset)
        {
            int extra = 12 + offset;
            return new UHPAWallPlanes
            {
                Front = Hit(batch, offset), Back = Hit(batch, offset + 1),
                Left = Side(batch, offset + 2, extra, extra + 2),
                Right = Side(batch, offset + 3, extra + 1, extra + 3)
            };
        }

        private UHPAGroundHit Side(UHPASurfaceQueryBatch batch, int current, int ahead, int behind)
        {
            var hit = Hit(batch, current);
            if (hit.Valid != 0) return hit;
            hit = Hit(batch, ahead);
            return hit.Valid != 0 ? hit : Hit(batch, behind);
        }
        private UHPAGroundHit Hit(UHPASurfaceQueryBatch batch, int index)
        {
            var result = batch.GetResult(slots[index]);
            if (!result.Succeeded || Mathf.Abs(result.Hit.Normal.y) > .1f) return default;
            return new UHPAGroundHit { Point = result.Hit.Point, Normal = result.Hit.Normal, Valid = 1 };
        }
    }
}
