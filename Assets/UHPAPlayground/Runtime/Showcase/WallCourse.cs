using UHPA.Baked;
using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>Measured-rig wall course: left shoulder clearance, narrow corridor, then a hard stop.
    /// The host stops its root; the animation package owns the clearance and response of the limbs.</summary>
    public sealed class WallCourse
    {
        private readonly Bounds[] walls;
        private readonly float speed, ramp;
        public float Leg { get; }
        public float Height { get; }
        public float ShoulderWidth { get; }
        public float CorridorWidth => 1.4f * ShoulderWidth;
        public float SideFace => -.5f * ShoulderWidth - .15f * Leg;
        public float EndFace => 12f * Leg;
        public float StopZ { get; }
        public float StopSeconds { get; }
        public int WallCount => walls.Length;
        public Bounds Wall(int index) => walls[index];

        public WallCourse(in UHPABodyData body, float speed, float capsuleRadius, float responseSeconds)
        {
            Leg = body.MinimumLegReach;
            Height = body.Height;
            ShoulderWidth = Mathf.Abs(body.RightArm.UpperReference.x - body.LeftArm.UpperReference.x);
            this.speed = speed;
            ramp = Mathf.Max(responseSeconds, .001f);
            StopZ = EndFace - capsuleRadius - .03f * Leg;
            StopSeconds = StopZ / speed + .5f * ramp;
            float depth = .12f * Height;
            walls = new[]
            {
                new Bounds(new Vector3(SideFace - .5f * depth, .5f * Height, 2.5f * Leg),
                    new Vector3(depth, Height, 3f * Leg)),
                new Bounds(new Vector3(-.5f * CorridorWidth - .5f * depth, .5f * Height, 6.5f * Leg),
                    new Vector3(depth, Height, 3f * Leg)),
                new Bounds(new Vector3(.5f * CorridorWidth + .5f * depth, .5f * Height, 6.5f * Leg),
                    new Vector3(depth, Height, 3f * Leg)),
                new Bounds(new Vector3(0, .5f * Height, EndFace + .5f * depth),
                    new Vector3(2f * Height, Height, depth))
            };
        }

        public Vector3 Position(float seconds)
        {
            float z = seconds < ramp ? .5f * speed * seconds * seconds / ramp
                : speed * (seconds - .5f * ramp);
            return new Vector3(0, 0, Mathf.Min(z, StopZ));
        }

        /// <summary>Signed Euclidean distance to the nearest wall box, negative inside; local lane frame.</summary>
        public float Clearance(Vector3 point)
        {
            float nearest = float.PositiveInfinity;
            foreach (var wall in walls)
            {
                Vector3 d = point - wall.center;
                Vector3 q = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)) - wall.extents;
                Vector3 outside = Vector3.Max(q, Vector3.zero);
                float distance = outside.magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0f);
                nearest = Mathf.Min(nearest, distance);
            }
            return nearest;
        }

        public void BuildGeometry(Transform parent, Vector3 origin, Material material, string name)
        {
            var group = new GameObject("Wall course · " + name).transform;
            group.SetParent(parent, false);
            for (int i = 0; i < walls.Length; i++)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = i == 0 ? "Along wall" : i == 3 ? "Hard stop wall" : "Corridor wall " + i;
                box.transform.SetParent(group, false);
                box.transform.position = origin + walls[i].center;
                box.transform.localScale = walls[i].size;
                if (material != null) box.GetComponent<Renderer>().sharedMaterial = material;
            }
        }
    }
}
