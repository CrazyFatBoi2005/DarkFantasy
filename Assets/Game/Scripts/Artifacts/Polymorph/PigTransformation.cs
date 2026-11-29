using System;
using System.Collections.Generic;
using UnityEngine;
using Unity.Netcode;
using DarkFantasy.Locomotion;
using DarkFantasy.Items;
using DarkFantasy.Skeleton;
using DarkFantasy.Stealth;
namespace DarkFantasy
{
    [DefaultExecutionOrder(650), DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed class PigTransformation : NetworkBehaviour, IArtifactCapability, IStealthForm
    {
        [SerializeField, Tooltip("Visual-only pig prefab. Never contains a second controller or NetworkObject.")] private GameObject pigPrefab;
        [SerializeField, Min(.2f)] private float pigHeight=.55f;
        [SerializeField, Min(.1f)] private float pigRadius=.23f;
        [SerializeField, Tooltip("Prototype additive bonus to the existing stealth dice check.")] private int stealthBonus=3;
        [SerializeField] private float eyeHeight=.43f;
        private readonly NetworkVariable<double> expires=new NetworkVariable<double>(0);
        private double offlineExpires;
        private CharacterController body;
        private SkeletonBody skeleton;
        private PlayerBodyMover mover;
        private GameObject visual;
        private Camera view;
        private PlayerHeadCamera headCamera;
        private CrawlCapsule crawl;
        private ItemHands hands;
        private ArtifactInput input;
        private bool applied,headEnabled,crawlEnabled,handsEnabled,inputEnabled;
        private float oldHeight,oldRadius,oldStep,oldSkin;
        private Vector3 oldCenter,lastStandingPosition;
        private readonly Dictionary<Renderer,bool> renderStates=new Dictionary<Renderer,bool>();
        private readonly Dictionary<Renderer,bool> externalRenderStates=new Dictionary<Renderer,bool>();
        private readonly HashSet<Renderer> installedRenderers=new HashSet<Renderer>();
        private readonly List<Renderer> obsoleteRenderers=new List<Renderer>();
        private readonly Dictionary<Collider,bool> colliderStates=new Dictionary<Collider,bool>();
        private double Now => IsSpawned?NetworkManager.ServerTime.Time:Time.timeAsDouble;
        private double Until => IsSpawned?expires.Value:offlineExpires;
        public bool Active => applied;
        public int StealthBonus => applied?stealthBonus:0;
        public bool FormActive => applied;
        public float Remaining => applied?(float)Math.Max(0,Until-Now):0;
        public bool CanBeTargeted => isActiveAndEnabled&&!applied&&Until<=Now&&GetComponent<PlayerBodyMover>()&&(!skeleton||(!skeleton.Blocked&&skeleton.HasHead&&skeleton.ArmCount==2));
        public bool CanTransform => CanBeTargeted&&(!IsSpawned||IsServer);
        public bool SupportsArtifact(string capability)=>capability=="pig-form";
        public static bool Expired(double now,double end)=>now>=end;
        void Awake(){Cache();}
        void Cache(){body=GetComponent<CharacterController>();skeleton=GetComponent<SkeletonBody>();mover=GetComponent<PlayerBodyMover>();view=GetComponentInChildren<Camera>(true);headCamera=view?view.GetComponent<PlayerHeadCamera>():null;crawl=GetComponent<CrawlCapsule>();hands=GetComponent<ItemHands>();input=GetComponent<ArtifactInput>();}
        public override void OnNetworkSpawn(){expires.OnValueChanged+=Changed;Sync(Now);}
        public override void OnNetworkDespawn(){expires.OnValueChanged-=Changed;Restore();}
        void Changed(double previous,double current){Sync(Now);}
        public bool TryTransform(float seconds)
        {
            Cache();if(!CanTransform||!float.IsFinite(seconds)||seconds<=0)return false;
            if(IsSpawned)expires.Value=Now+seconds;else offlineExpires=Now+seconds;
            Sync(Now);return true;
        }
        void Update(){Sync(Now);}
        public void Sync(double now)
        {
            bool wanted=Until>now;
            if(wanted&&!applied)Enter();else if(!wanted&&applied)Restore();
            if(applied&&StandingFits(transform.position))lastStandingPosition=transform.position;
        }
        void Enter()
        {
            Cache();if(!body)return;
            oldHeight=body.height;oldRadius=body.radius;oldCenter=body.center;oldStep=body.stepOffset;oldSkin=body.skinWidth;lastStandingPosition=transform.position;
            // Drop through the existing carry authority instead of hiding a held artifact.
            if(hands&&hands.Held){var carry=hands.Held.GetComponent<NetworkArtifactCarry>();if(carry&&carry.IsSpawned&&carry.IsServer)carry.ServerRelease();else if(!carry||!carry.IsSpawned)hands.DropForAssembly();}
            crawlEnabled=crawl&&crawl.enabled;if(crawl)crawl.enabled=false;
            headEnabled=headCamera&&headCamera.enabled;if(headCamera)headCamera.enabled=false;
            handsEnabled=hands&&hands.enabled;if(hands)hands.enabled=false;
            inputEnabled=input&&input.enabled;if(input)input.enabled=false;
            renderStates.Clear();foreach(var r in GetComponentsInChildren<Renderer>(true)){renderStates[r]=r.forceRenderingOff;r.forceRenderingOff=true;}
            colliderStates.Clear();foreach(var c in GetComponentsInChildren<Collider>(true))if(c!=body){colliderStates[c]=c.enabled;c.enabled=false;}
            float height=Mathf.Max(pigHeight,pigRadius*2);
            body.skinWidth=Mathf.Min(oldSkin,.025f);body.stepOffset=Mathf.Min(oldStep,height*.35f);body.radius=pigRadius;body.height=height;body.center=CrawlCapsule.CentreKeepingBottom(oldCenter,oldHeight,height);
            if(pigPrefab){visual=Instantiate(pigPrefab,transform);visual.transform.localPosition=oldCenter-Vector3.up*oldHeight*.5f;}
            applied=true;RefreshInstalledPartVisibility();
        }
        void LateUpdate()
        {
            if(!applied)return;
            RefreshInstalledPartVisibility();
            // Skeleton pose owners may keep running; forced rendering leaves their assembly state intact.
            foreach(var pair in renderStates)if(pair.Key)pair.Key.forceRenderingOff=true;
            bool local=skeleton?skeleton.Local:!IsSpawned||IsOwner;
            if(visual)foreach(var r in visual.GetComponentsInChildren<Renderer>())r.forceRenderingOff=local&&view&&view.isActiveAndEnabled;
            if(local&&view&&view.isActiveAndEnabled&&mover)
            {
                var rotation=mover.RecoveryViewRotation;
                view.transform.SetPositionAndRotation(transform.position+Vector3.up*eyeHeight+rotation*Vector3.forward*.2f,rotation);
            }
        }
        public void RefreshInstalledPartVisibility()
        {
            installedRenderers.Clear();
            if(skeleton&&skeleton.World)foreach(var part in skeleton.World.Parts)
                if(part&&part.Location==PartLocation.Installed&&part.Target==skeleton.BodyId)
                    foreach(var r in part.GetComponentsInChildren<Renderer>(true))installedRenderers.Add(r);
            obsoleteRenderers.Clear();
            foreach(var pair in externalRenderStates)if(!pair.Key||!installedRenderers.Contains(pair.Key))obsoleteRenderers.Add(pair.Key);
            foreach(var r in obsoleteRenderers){if(r)r.forceRenderingOff=externalRenderStates[r];externalRenderStates.Remove(r);}
            foreach(var r in installedRenderers){if(!externalRenderStates.ContainsKey(r))externalRenderStates[r]=r.forceRenderingOff;r.forceRenderingOff=true;}
        }
        public Vector3 StealthSample(int index)
        {
            var b=body.bounds;
            return index==0?b.center+Vector3.up*b.extents.y*.7f:index==2?b.center-Vector3.up*b.extents.y*.3f:b.center+transform.right*((index==3?-1:index==4?1:0)*b.extents.x*.7f);
        }
        bool StandingFits(Vector3 position)
        {
            if(!body)return false;
            Vector3 scale=transform.lossyScale;float radius=oldRadius*Mathf.Max(Mathf.Abs(scale.x),Mathf.Abs(scale.z));float height=Mathf.Max(oldHeight*Mathf.Abs(scale.y),2*radius);
            Vector3 center=position+transform.TransformVector(oldCenter),up=transform.up;
            Vector3 bottom=center-up*(height*.5f-radius)+up*.02f,top=center+up*(height*.5f-radius);
            foreach(var c in Physics.OverlapCapsule(bottom,top,Mathf.Max(.01f,radius-.02f),~0,QueryTriggerInteraction.Ignore))
                if(c!=body&&!c.transform.IsChildOf(transform)&&!Physics.GetIgnoreLayerCollision(gameObject.layer,c.gameObject.layer))return false;
            return true;
        }
        public void Restore()
        {
            if(!applied)return;
            // Duration remains exactly five seconds: under a low obstacle, return to the last full-height safe point.
            bool local=skeleton?skeleton.Local:!IsSpawned||IsOwner;
            if(body&&local&&!StandingFits(transform.position)){bool enabled=body.enabled;body.enabled=false;transform.position=lastStandingPosition;body.enabled=enabled;mover?.ResetMotionAfterRecovery();}
            if(body){body.radius=oldRadius;body.height=oldHeight;body.center=oldCenter;body.stepOffset=oldStep;body.skinWidth=oldSkin;}
            foreach(var pair in renderStates)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;renderStates.Clear();
            foreach(var pair in externalRenderStates)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;externalRenderStates.Clear();
            foreach(var pair in colliderStates)if(pair.Key)pair.Key.enabled=pair.Value;colliderStates.Clear();
            if(visual){visual.SetActive(false);Destroy(visual);}visual=null;
            if(crawl)crawl.enabled=crawlEnabled;if(headCamera)headCamera.enabled=headEnabled;if(hands)hands.enabled=handsEnabled;if(input)input.enabled=inputEnabled;
            applied=false;
        }
        void OnDisable(){prefabUi?.Hide();Restore();offlineExpires=0;}
        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI(){
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("PigTransformation",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {if(applied&&(skeleton?skeleton.Local:!IsSpawned||IsOwner))prefabUi.Label("line-1",new Rect(uiWidth*.5f-140,24,280,45),"Поросёнок · "+Remaining.ToString("0.0")+" с · скрытность +"+stealthBonus,"Prompt",true);
            }
            finally{prefabUi.End();}
        }
        private void OnDestroy(){prefabUi?.Dispose();}

    }
}
