using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>
    /// Mantle station lane (terrain spec §6b, showcase station 10): a tower of cubes along local +Z, each
    /// standing on the floor, sized by the lane body's own leg reach L and height H so every body meets every
    /// height class: step-up (0.7 L), press (middle of 0.88 L – 0.69 H), pull-press (middle of 0.69–0.82 H),
    /// then one cube 0.9 H higher than the last, over the 0.82 H cap, which must be rejected.
    /// </summary>
    public readonly struct MantleTower
    {
        public const int Cubes = 4;
        public readonly float Leg, Height;

        public MantleTower(float leg, float height) { Leg = leg; Height = height; }

        /// <summary>Lane-local z of the first face (the body starts at z = 0).</summary>
        public float FirstFace => 2f * Leg;
        /// <summary>Depth of each cube's top along the lane: stand point, a short walk, the next standoff.</summary>
        public float Depth => 2f * Leg;
        /// <summary>Cube width across the lane (palms are 0.26 H apart).</summary>
        public float Width => Height;

        /// <summary>Height of cube k above the previous top (Δh of the mantle onto it).</summary>
        public float Rise(int k)
        {
            switch (k)
            {
                case 0: return .7f * Leg;
                case 1: return .5f * (.88f * Leg + .69f * Height);
                case 2: return .5f * (.69f * Height + .82f * Height);
                default: return .9f * Height;
            }
        }

        public float Top(int k)
        {
            float top = 0f;
            for (int i = 0; i <= k && i < Cubes; i++) top += Rise(i);
            return top;
        }

        public float Face(int k) => FirstFace + k * Depth;

        /// <summary>Surface height at lane-local z (0 on the floor before the first face).</summary>
        public float SurfaceHeight(float z)
        {
            if (z < FirstFace) return 0f;
            return Top(Mathf.Min(Cubes - 1, Mathf.FloorToInt((z - FirstFace) / Depth)));
        }

        /// <summary>True when a lane-local point lies inside a cube by more than margin.</summary>
        public bool Inside(Vector3 local, float margin)
            => Mathf.Abs(local.x) < Width * .5f - margin && local.z > FirstFace + margin
               && local.z < Face(Cubes) - margin && local.y < SurfaceHeight(local.z) - margin && local.y > margin;
    }
}
