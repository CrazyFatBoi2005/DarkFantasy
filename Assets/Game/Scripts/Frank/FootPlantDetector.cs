namespace DarkFantasy.Frank
{
    /// <summary>
    /// Finds the moment a foot lands, from the foot's height above the body's root, frame by frame. The floor height is
    /// learned from the lowest the foot goes (it drifts up slowly so a slope or a crouch re-calibrates). A foot counts as
    /// lifted once it rises <see cref="Lift"/> above that floor and as landed when it comes back within <see cref="Plant"/>.
    /// The two thresholds keep a foot that trembles near the ground from firing twice. Pure, so it is tested without a scene.
    /// </summary>
    public sealed class FootPlantDetector
    {
        public const float Lift = .07f, Plant = .03f, Drift = .05f;
        private float floor = float.PositiveInfinity;
        private bool planted = true;

        public bool Planted => planted;
        public float Floor => floor;
        public void Reset()
        {
            floor = float.PositiveInfinity;
            planted = true;
        }

        /// <summary>Feeds one frame. Returns true on the frame the foot lands while the body moves faster than <paramref name="minSpeed"/>.</summary>
        public bool Tick(float height, float dt, float bodySpeed, float minSpeed = .2f)
        {
            if (float.IsInfinity(floor) || height < floor) floor = height;
            else floor = System.Math.Min(height, floor + Drift * dt);
            if (planted)
            {
                if (height > floor + Lift) planted = false;
                return false;
            }
            if (height > floor + Plant) return false;
            planted = true;
            return bodySpeed >= minSpeed;
        }
    }
}
