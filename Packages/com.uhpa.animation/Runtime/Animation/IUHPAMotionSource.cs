namespace UHPA.Animation
{
    public interface IUHPAMotionSource
    {
        /// <summary>Write a complete root-space pose without allocating. Root world pose belongs to the controller.</summary>
        void Fill(ref UHPAPoseInput input, float deltaTime);
    }
}
