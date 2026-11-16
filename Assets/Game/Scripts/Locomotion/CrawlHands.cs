using UnityEngine;
namespace DarkFantasy.Locomotion
{
    /// <summary>World-space palm plants driven by the opposite foot's swing. The rig owns the base pose.</summary>
    public sealed class CrawlHands
    {
        private sealed class Arm
        {
            public Transform Upper, Lower, Hand;
            public Quaternion Basis;
            public Vector3 Plant, From, To, Normal = Vector3.up;
            public bool Seeded, Moving, WasFootSwing;
            public float Progress;
        }
        private readonly Arm[] arms = new Arm[2];
        private readonly RaycastHit[] hits = new RaycastHit[24];
        private readonly Transform root;
        public CrawlHands(Animator animator, Transform owner)
        {
            root = owner;
            for (int i=0;i<2;i++)
            {
                bool left=i==0;
                var arm = new Arm {
                    Upper=DarkFantasy.Locomotion.CharacterBones.Resolve(animator, left?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm),
                    Lower=DarkFantasy.Locomotion.CharacterBones.Resolve(animator, left?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm),
                    Hand=DarkFantasy.Locomotion.CharacterBones.Resolve(animator, left?HumanBodyBones.LeftHand:HumanBodyBones.RightHand)
                };
                arm.Basis = PalmBasis(animator, arm.Hand, left) ?? Quaternion.identity;
                arms[i]=arm;
            }
        }
        internal static Quaternion? PalmBasis(Animator animator, Transform hand, bool left)
        {
            var middle = CharacterBones.Resolve(animator, left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var index = CharacterBones.Resolve(animator, left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var little = CharacterBones.Resolve(animator, left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (hand == null || middle == null || index == null || little == null) return null;
            Vector3 forward = hand.InverseTransformDirection(middle.position - hand.position);
            Vector3 normal = Vector3.Cross(index.position - hand.position, little.position - hand.position);
            if (left) normal = -normal;
            return forward.sqrMagnitude > .000001f && normal.sqrMagnitude > .000001f
                ? Quaternion.LookRotation(forward, hand.InverseTransformDirection(normal)) : null;
        }

        public void Reset() { foreach(var arm in arms) {arm.Seeded=false;arm.Moving=false;arm.WasFootSwing=false;} }
        public void Apply(float dt,float weight,Vector3 facing,Vector3 ground,Vector3 velocity,
            bool leftFootSwing,bool rightFootSwing,LayerMask mask,float palmLift,float stepSeconds,int occupiedHands)
        {
            if(weight<=.001f) {Reset();return;}
            Vector3 across=Vector3.Cross(Vector3.up,facing).normalized;
            for(int i=0;i<2;i++)
            {
                var arm=arms[i];
                if(occupiedHands>0 && i==1) {arm.Seeded=false;continue;}
                if(arm.Upper==null||arm.Lower==null||arm.Hand==null)continue;
                float a=Vector3.Distance(arm.Upper.position,arm.Lower.position);
                float b=Vector3.Distance(arm.Lower.position,arm.Hand.position);
                Vector3 desired=arm.Upper.position+facing*.035f+Vector3.ClampMagnitude(velocity*.18f,.10f);
                Vector3 origin=new Vector3(desired.x,Mathf.Max(ground.y,arm.Upper.position.y)+.45f,desired.z);
                int count=Physics.RaycastNonAlloc(origin,Vector3.down,hits,1.4f,mask,QueryTriggerInteraction.Ignore);
                bool found=false; RaycastHit support=default; float nearest=float.PositiveInfinity;
                if(count<hits.Length)for(int j=0;j<count;j++)
                {
                    var hit=hits[j];
                    if(hit.collider==null||hit.transform.IsChildOf(root)||hit.normal.y<.5f||hit.distance>=nearest)continue;
                    nearest=hit.distance;support=hit;found=true;
                }
                if(!found) {arm.Seeded=false;continue;}
                desired=support.point+support.normal*.025f;
                bool swing=i==0?rightFootSwing:leftFootSwing;
                if(!arm.Seeded) {arm.Plant=arm.From=arm.To=desired;arm.Seeded=true;}
                bool stretched=Vector3.Distance(arm.Upper.position,arm.Plant)>(a+b)*.94f;
                if(!arm.Moving && ((swing&&!arm.WasFootSwing)||stretched))
                {
                    arm.From=arm.Plant;arm.To=desired;arm.Progress=0;arm.Moving=true;
                }
                arm.WasFootSwing=swing;
                if(arm.Moving)
                {
                    arm.Progress=Mathf.Min(1,arm.Progress+Mathf.Max(0,dt)/Mathf.Max(.1f,stepSeconds));
                    arm.Plant=SwingPoint(arm.From,arm.To,arm.Progress,palmLift);
                    if(arm.Progress>=1)arm.Moving=false;
                }
                arm.Normal=support.normal;
                Quaternion upper=arm.Upper.localRotation,lower=arm.Lower.localRotation,hand=arm.Hand.localRotation;
                Vector3 elbow,end;
                TwoBoneIk.Solve(arm.Upper.position,a,b,arm.Plant,
                    across*(i==0?-1f:1f)-facing*.35f,out elbow,out end);
                arm.Upper.rotation=Quaternion.FromToRotation(arm.Lower.position-arm.Upper.position,elbow-arm.Upper.position)*arm.Upper.rotation;
                arm.Lower.rotation=Quaternion.FromToRotation(arm.Hand.position-arm.Lower.position,end-arm.Lower.position)*arm.Lower.rotation;
                Vector3 fingers=Vector3.ProjectOnPlane(facing,arm.Normal).normalized;
                if(fingers.sqrMagnitude>.0001f)arm.Hand.rotation=Quaternion.LookRotation(fingers,arm.Normal)*Quaternion.Inverse(arm.Basis);
                Quaternion goalUpper=arm.Upper.localRotation,goalLower=arm.Lower.localRotation,goalHand=arm.Hand.localRotation;
                arm.Upper.localRotation=Quaternion.Slerp(upper,goalUpper,weight);
                arm.Lower.localRotation=Quaternion.Slerp(lower,goalLower,weight);
                arm.Hand.localRotation=Quaternion.Slerp(hand,goalHand,weight);
            }
        }
        public static Vector3 SwingPoint(Vector3 start,Vector3 end,float progress,float lift)
        {
            float t=Mathf.Clamp01(progress);
            return Vector3.Lerp(start,end,t*t*(3-2*t))+Vector3.up*(Mathf.Sin(t*Mathf.PI)*Mathf.Max(0,lift));
        }
    }
}
