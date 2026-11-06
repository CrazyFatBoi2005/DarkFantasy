using UnityEngine;
namespace UHPA.Physics
{
    [CreateAssetMenu(menuName = "UHPA/Physics Rig Settings")]
    public sealed class PhysicsRigDefinition : ScriptableObject
    {
        [SerializeField, Min(.1f), Tooltip("Total physical mass distributed across anatomical segments.")] private float totalMass = 60;
        [SerializeField, Range(.01f, .1f), Tooltip("Capsule radius as fraction of measured body height.")] private float radiusFraction = .035f;
        [SerializeField, Min(1)] private int solverIterations = 96;
        [SerializeField, Range(.0001f, .01f), Tooltip("Contact skin relative to measured body height.")] private float contactOffsetFraction = .005f;
        [SerializeField, Min(0)] private float linearDamping = .15f;
        [SerializeField, Min(0)] private float angularDamping = .8f;
        [SerializeField, Min(1), Tooltip("Angular speed cap in radians/second; small limbs need enough speed to resolve impact constraints.")] private float maxAngularSpeed = 30;
        [SerializeField, Min(1), Tooltip("Maximum neighboring body mass range; avoids unstable constraints on stylized oversized heads.")] private float maxMassRatio = 8;
        [SerializeField, Min(1), Tooltip("Bounds principal inertia differences between tiny limbs and oversized heads.")] private float maxInertiaRatio = 2;
        public float TotalMass => totalMass;
        public float RadiusFraction => radiusFraction;
        public int SolverIterations => solverIterations;
        public float ContactOffsetFraction => contactOffsetFraction;
        public float LinearDamping => linearDamping;
        public float AngularDamping => angularDamping;
        public float MaxAngularSpeed => maxAngularSpeed;
        public float MaxMassRatio => maxMassRatio;
        public float MaxInertiaRatio => maxInertiaRatio;
    }
}
