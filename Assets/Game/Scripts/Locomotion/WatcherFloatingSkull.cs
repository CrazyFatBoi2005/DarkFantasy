using UHPA.Anatomy;
using UnityEngine;

namespace DarkFantasy.Locomotion
{
    // Runs after locomotion, carry IK and the ragdoll pose. The skull is a sibling
    // of the armature, never a child of a scaled, animated neck joint.
    [DefaultExecutionOrder(220)]
    public sealed class WatcherFloatingSkull : MonoBehaviour
    {
        [SerializeField] RigDefinition anatomy;
        [SerializeField] Transform skull, jaw;
        [SerializeField] Vector3 restOffset;
        [SerializeField] Quaternion restRotation = Quaternion.identity, closedJaw = Quaternion.identity;
        [Header("Magical tether")]
        [SerializeField, Min(.01f)] float response = .15f;
        [SerializeField, Min(0)] float maxLag = .11f;
        [Header("Speech")]
        [SerializeField, Range(0, 1)] float mouthOpen;
        [SerializeField, Range(0, 45)] float openDegrees = 26;
        Transform anchor;
        // Store the simulated pose in world space. Reading skull.position here would
        // inherit the parent's displacement before the spring has a chance to respond.
        Vector3 velocity, lastTarget, worldPosition;
        Quaternion worldRotation;
        bool seeded;
        public Renderer SkullRenderer => skull ? skull.GetComponent<Renderer>() : null;
        public void SetMouthOpen(float amount) => mouthOpen = Mathf.Clamp01(amount);
        public void Configure(RigDefinition profile, Transform head, Transform cranium, Transform mandible)
        {
            anatomy=profile;anchor=head;skull=cranium;jaw=mandible;seeded=false;
            restOffset=Quaternion.Inverse(head.rotation)*(skull.position-head.position);
            restRotation=Quaternion.Inverse(head.rotation)*skull.rotation;
            closedJaw=jaw.localRotation;
        }
        void Start()
        {
            if (!GetComponent<DarkFantasy.VFX.NecromancerHeadVfx>())
                gameObject.AddComponent<DarkFantasy.VFX.NecromancerHeadVfx>();
        }
        void OnEnable() => ResetMotion();
        public void ResetMotion()
        {
            seeded=false;velocity=Vector3.zero;
            if (!anatomy || !skull || !jaw) return;
            if (RigBinder.TryBind(transform,anatomy,out var binding,out _)) anchor=binding[BoneRole.Head];
            else Debug.LogError("Watcher head: invalid anatomical mapping.",this);
        }
        public void SetMotion(float lag, float travel)
        {
            response=Mathf.Clamp(lag,.04f,.4f);
            maxLag=Mathf.Clamp(travel,0,.15f);
        }
        public bool TryGetLivingPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = Quaternion.identity;
            if (!anchor || !skull) return false;
            position = anchor.position + anchor.rotation * restOffset;
            rotation = anchor.rotation * restRotation;
            return true;
        }

        internal void SnapToLivingPose()
        {
            seeded = false;
            EvaluateMotion(0f);
        }

        void LateUpdate() => EvaluateMotion(Time.deltaTime);
        public void EvaluateMotion(float deltaTime)
        {
            if (!TryGetLivingPose(out var goal, out var orientation)) return;
            if(!seeded || (goal-lastTarget).sqrMagnitude>1){
                worldPosition=goal;worldRotation=orientation;velocity=Vector3.zero;seeded=true;
            }else{
                var next=Vector3.SmoothDamp(worldPosition,goal,ref velocity,response,Mathf.Infinity,deltaTime);
                worldPosition=goal+Vector3.ClampMagnitude(next-goal,maxLag);
                worldRotation=Quaternion.Slerp(worldRotation,orientation,1-Mathf.Exp(-2*deltaTime/response));
            }
            skull.SetPositionAndRotation(worldPosition,worldRotation);
            lastTarget=goal;
            jaw.localRotation=closedJaw*Quaternion.AngleAxis(openDegrees*mouthOpen,Vector3.right);
        }
    }
}
