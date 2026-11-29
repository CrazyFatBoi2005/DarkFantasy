using UnityEngine;
namespace DarkFantasy.Stealth
{
    public enum LowPosture : byte { Standing, Crouch, Crawl }

    [DefaultExecutionOrder(-40), DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class CrawlCapsule : MonoBehaviour
    {
        [SerializeField, Range(.35f,.85f)] private float heightRatio = .5f;
        public const float DefaultCrouchHeightRatio = .65f;
        [SerializeField, Range(.35f,.85f)] private float crouchHeightRatio = DefaultCrouchHeightRatio;
        [SerializeField, Min(.001f)] private float headClearance = .015f;
        [SerializeField, HideInInspector] private float standingHeight;
        [SerializeField, HideInInspector] private Vector3 standingCenter;
        private CharacterController body;
        private StealthTarget target;
        private DarkFantasy.Locomotion.PlatformPatrol patrol;
        private readonly Collider[] overlaps = new Collider[32];
        private bool forcedCrouch;
        public LowPosture Posture { get; private set; }
        public bool IsLowered => Posture != LowPosture.Standing;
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
            if(target!=null && target.IsLocal) ApplyPlayerRequest(target.RequestedPosture);
            else if(patrol!=null) ApplyRequest(patrol.WantsToCrawl);
        }
        public static Vector3 CentreKeepingBottom(Vector3 centre,float oldHeight,float newHeight)
            => centre+Vector3.up*((newHeight-oldHeight)*.5f);
        public void ApplyRequest(bool crawl) => ApplyRequest(crawl ? LowPosture.Crawl : LowPosture.Standing);

        private void ApplyPlayerRequest(LowPosture request)
        {
            if (body == null) Awake();
            if (!body.enabled) return;

            if (request == LowPosture.Standing)
            {
                if (Posture == LowPosture.Standing && !HasRoomFor(standingHeight, tolerateContact: true)
                    && HasRoomFor(HeightFor(LowPosture.Crouch)))
                {
                    ApplyRequest(LowPosture.Crouch);
                    forcedCrouch = true;
                    return;
                }

                // Keep automatic recovery quiet until the player actually has room to stand.
                if (forcedCrouch && !CanStand()) return;
            }

            ApplyRequest(request);
        }

        public void ApplyRequest(LowPosture request)
        {
            if (body == null) Awake();
            if (!body.enabled) return;

            forcedCrouch = false;
            bool wasBlocked = StandBlocked;
            StandBlocked = false;
            if (request == Posture) return;
            float height = HeightFor(request);
            // A recovered Watcher can still be under a roof that only the lower crawl capsule fits.
            if (height > body.height && !HasRoomFor(height))
            {
                StandBlocked = true;
                if (!wasBlocked && target != null && target.IsLocal)
                    DarkFantasy.UI.UiAudio.Play(DarkFantasy.UI.UiCue.Denied, .16f);
                return;
            }

            body.height = height;
            body.center = CentreKeepingBottom(standingCenter, standingHeight, height);
            Posture = request;
        }

        private float HeightFor(LowPosture posture)
        {
            float ratio = posture == LowPosture.Crawl ? heightRatio
                : posture == LowPosture.Crouch ? crouchHeightRatio : 1f;
            return Mathf.Clamp(standingHeight * ratio, body.radius * 2f, standingHeight);
        }

        public float TopFor(LowPosture posture)
        {
            if (body == null) Awake();
            return standingCenter.y - standingHeight * .5f + HeightFor(posture);
        }

        public bool CanStand()
        {
            if (body == null) Awake();
            return HasRoomFor(standingHeight);
        }

        private bool HasRoomFor(float height, bool tolerateContact = false)
        {
            Vector3 scale=transform.lossyScale;
            float vertical=Mathf.Abs(scale.y);
            float horizontal=Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));
            float radius=body.radius*horizontal;
            Vector3 up=transform.up;
            Vector3 bottom=transform.TransformPoint(standingCenter)-up*(standingHeight*vertical*.5f);
            // Leave the existing floor contact out, while checking the complete space above the head.
            // The recovery probe ignores normal skin contact when approaching a low passage.
            float inset=tolerateContact?Mathf.Max(.002f,body.skinWidth*Mathf.Max(vertical,horizontal)):.002f;
            float queryRadius=Mathf.Max(.001f,radius-inset);
            Vector3 lower=bottom+up*(radius+body.skinWidth*vertical+.005f);
            float headMargin=tolerateContact?0f:headClearance;
            Vector3 upper=bottom+up*(height*vertical-radius+headMargin);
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
        private DarkFantasy.UI.UiOverlaySurface status;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            if(!StandBlocked||target==null||!target.IsLocal){status?.Hide();return;}
            status??=new DarkFantasy.UI.UiOverlaySurface("Standing clearance",45);
            status.Begin(1);
            status.Label("Reason",new Rect(Screen.width*.5f-180,Screen.height*.68f,360,40),
                DarkFantasy.UI.UiLanguage.Text("Сверху недостаточно места.","No room above."),"Body18");
            status.End();
        }
        private void OnDisable(){status?.Dispose();status=null;}
    }
}
