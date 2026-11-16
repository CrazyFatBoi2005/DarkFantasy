using UnityEngine;

namespace UHPA.Playground.Showcase
{
    /// <summary>Flat root lane with independently measured low obstacles and blocking ends.</summary>
    public sealed class ObstacleCourse
    {
        private readonly float leg, height;
        public const int LowCount = 4;
        public float Start => -8f * leg;
        public float HighFront => 10f * leg;
        public float WallFront => -10f * leg;
        public float LowCenter(int index) => (index * 4f - 6f) * leg;
        public float LowHeight(int index) => (index == 0 ? .15f : index == 1 ? .3f : index == 2 ? .5f : .2f) * leg;
        public float LowDepth(int index) => (index == 0 ? .15f : index == 1 ? .3f : index == 2 ? .25f : .6f) * leg;
        public float Width => 1.5f * height;
        public float HighHeight => .7f * leg;
        public float WallHeight => height;
        public float BlockingDepth => .3f * leg;

        public ObstacleCourse(float leg, float height) { this.leg = leg; this.height = height; }

        // The analytic course is used only by verification. Runtime perception samples its colliders.
        public float SurfaceHeight(float x, float z)
        {
            if (Mathf.Abs(x) > Width * .5f) return 0f;
            for (int i = 0; i < LowCount; i++)
            {
                float dz = Mathf.Abs(z - LowCenter(i));
                if (dz > LowDepth(i) * .5f) continue;
                if (i != 1) return LowHeight(i);
                float radius = LowHeight(i) * .5f;
                return radius + Mathf.Sqrt(Mathf.Max(0f, radius * radius - dz * dz));
            }
            if (z >= HighFront && z <= HighFront + BlockingDepth) return HighHeight;
            if (z >= WallFront - BlockingDepth && z <= WallFront) return WallHeight;
            return 0f;
        }

        public void BuildGeometry(Transform parent, Vector3 origin, Material material, string actorName)
        {
            var root = new GameObject("Obstacle course · " + actorName).transform;
            root.SetParent(parent, true);
            root.position = origin;
            for (int i = 0; i < LowCount; i++)
            {
                var obstacle = GameObject.CreatePrimitive(i == 1 ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                obstacle.name = i == 0 ? "Curb 0.15L" : i == 1 ? "Round log 0.3L" : i == 2 ? "Debris box 0.5L" : "Wide low 0.2L";
                obstacle.transform.SetParent(root, false);
                obstacle.transform.localPosition = new Vector3(0f, LowHeight(i) * .5f, LowCenter(i));
                if (i == 1)
                {
                    obstacle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    obstacle.transform.localScale = new Vector3(LowHeight(i), Width * .5f, LowDepth(i));
                }
                else obstacle.transform.localScale = new Vector3(Width, LowHeight(i), LowDepth(i));
                if (material != null) obstacle.GetComponent<Renderer>().sharedMaterial = material;
            }
            for (int i = 0; i < 2; i++)
            {
                float h = i == 0 ? HighHeight : WallHeight;
                var obstacle = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obstacle.name = i == 0 ? "Blocked box 0.7L" : "Blocked wall";
                obstacle.transform.SetParent(root, false);
                obstacle.transform.localPosition = new Vector3(0f, h * .5f,
                    i == 0 ? HighFront + BlockingDepth * .5f : WallFront - BlockingDepth * .5f);
                obstacle.transform.localScale = new Vector3(Width, h, BlockingDepth);
                if (material != null) obstacle.GetComponent<Renderer>().sharedMaterial = material;
            }
        }
    }
}
