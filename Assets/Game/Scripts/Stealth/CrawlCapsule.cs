using UnityEngine;
namespace DarkFantasy.Stealth
{
    [DefaultExecutionOrder(-40), DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class CrawlCapsule : MonoBehaviour
    {
        [SerializeField, Range(.35f,.85f)] private float heightRatio = .5f;
        [SerializeField, Min(.001f)] private float headClearance = .015f;
        [SerializeField, HideInInspector] private float standingHeight;
        [SerializeField, HideInInspector] private Vector3 standingCenter;
        [SerializeField, HideInInspector] private bool lowered;
        private CharacterController body;
        private StealthTarget target;
        private DarkFantasy.Locomotion.PlatformPatrol patrol;
        private readonly Collider[] overlaps = new Collider[32];
        public bool IsLowered => lowered;
        public bool StandBlocked { get; private set; }
        private void Awake()
        {
            body=GetComponent<CharacterController>(); target=GetComponent<StealthTarget>(); patrol=GetComponent<DarkFantasy.Locomotion.PlatformPatrol>();
            if(standingHeight<=0) {standingHeight=body.height;standingCenter=body.center;}
        }
        private void Update()
        {
            if(target==null)target=GetComponent<StealthTarget>();
            if(Time.timeScale<=0)return;
            if(target!=null && target.IsLocal) ApplyRequest(target.WantsToCrawl);
            else if(patrol!=null) ApplyRequest(patrol.WantsToCrawl);
        }
        public static Vector3 CentreKeepingBottom(Vector3 centre,float oldHeight,float newHeight)
            => centre+Vector3.up*((newHeight-oldHeight)*.5f);
        public void ApplyRequest(bool crawl)
        {
            if(body==null)Awake();
            if(!body.enabled)return;
            StandBlocked=false;
            if(crawl)
            {
                float height=Mathf.Clamp(standingHeight*heightRatio,body.radius*2f,standingHeight);
                if(!lowered)
                {
                    body.height=height;
                    body.center=CentreKeepingBottom(standingCenter,standingHeight,height);
                    lowered=true;
                }
                return;
            }
            if(!lowered)return;
            if(!CanStand()) {StandBlocked=true;return;}
            body.height=standingHeight;body.center=standingCenter;lowered=false;
        }
        public bool CanStand()
        {
            if(body==null)Awake();
            Vector3 scale=transform.lossyScale;
            float vertical=Mathf.Abs(scale.y);
            float radius=body.radius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            Vector3 up=transform.up;
            Vector3 bottom=transform.TransformPoint(standingCenter)-up*(standingHeight*vertical*.5f);
            // Leave the existing floor contact out, while checking the complete space above the head.
            float queryRadius=Mathf.Max(.001f,radius-.002f);
            Vector3 lower=bottom+up*(radius+body.skinWidth*vertical+.005f);
            Vector3 upper=bottom+up*(standingHeight*vertical-radius+headClearance);
            if(Vector3.Dot(upper-lower,up)<0)lower=upper;
            int count=Physics.OverlapCapsuleNonAlloc(lower,upper,queryRadius,overlaps,~0,QueryTriggerInteraction.Ignore);
            if(count==overlaps.Length)return false;
            for(int i=0;i<count;i++)
            {
                Collider obstacle=overlaps[i];
                if(obstacle==null||obstacle==body||obstacle.transform.IsChildOf(transform)
                    || Physics.GetIgnoreLayerCollision(gameObject.layer,obstacle.gameObject.layer)
                    || Physics.GetIgnoreCollision(body,obstacle))continue;
                return false;
            }
            return true;
        }
        private void OnGUI()
        {
            if(!StandBlocked || target==null || !target.IsLocal)return;
            GUI.Box(new Rect(Screen.width*.5f-145,Screen.height*.68f,290,32),"Сверху нет места — продолжай ползти");
        }
    }
}
