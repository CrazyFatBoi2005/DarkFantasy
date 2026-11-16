using UnityEngine;
using Unity.Netcode;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
namespace DarkFantasy.VFX
{
    [DefaultExecutionOrder(500), DisallowMultipleComponent]
    public sealed class NecromancerHeadVfx : MonoBehaviour
    {
        [Header("Appearance")]
        [SerializeField] private Color tint = new Color(.12f,.72f,.76f);
        [SerializeField] private bool usePlayerColor = true;
        [SerializeField, Range(0,4)] private float glow = 1.15f;
        [SerializeField, Range(0,2)] private float flowSpeed = .45f;
        [Tooltip("Very faint background mist between the independent streams.")]
        [SerializeField, Range(0,.1f)] private float haze = .025f;
        private WatcherFloatingSkull floating;
        private SkeletonBody body;
        private Animator model;
        private Transform neck;
        private Renderer source, visibleSkull;
        private SkeletonPartView lastPart;
        private Renderer[] skullPieces;
        private HeadBindingThreads threads;
        private GameObject threadRoot;
        [Tooltip("Visual seeking radius only; does not change assembly rules or move the skull.")]
        [SerializeField, Min(.1f)] private float nearbyDistance = 1.25f;
        [Header("Distance response")]
        [SerializeField, Min(.001f)] private float minimumSpread = .012f;
        [SerializeField, Min(.001f)] private float maximumSpread = .22f;
        [SerializeField, Min(.31f)] private float diffuseDistance = 3f;
        public float Scatter => threads!=null?threads.Scatter:0;
        public HeadBindingPhase Phase => threads!=null?threads.Phase:HeadBindingPhase.Dormant;
        private Renderer cachedSkull;
        private Renderer anchoredSkull;
        private Vector3 anchorLocal;
        private GameObject volume;
        private MeshRenderer volumeRenderer;
        private MaterialPropertyBlock properties;
        public bool IsVisible => (threads!=null&&threads.IsVisible)||(volumeRenderer&&volumeRenderer.enabled);
        public Color Tint {get=>tint;set{tint=value;usePlayerColor=false;}}
        public float CaptureTime {get;set;} = -1;
        public static Color PlayerColor(int index)
        {
            switch((index%4+4)%4){case 1:return new Color(.94f,.55f,.14f);case 2:return new Color(.68f,.34f,.92f);case 3:return new Color(.2f,.8f,.48f);default:return new Color(.12f,.72f,.76f);}
        }
        public static Color IdentityColor(SkeletonBody identity)
        {
            if (!identity) return PlayerColor(0);
            var manager = NetworkManager.Singleton;
            return PlayerColor(identity.IsSpawned && manager && manager.IsListening
                ? (int)(identity.OwnerClientId % 4) : (int)((identity.BodyId - 1) % 4));
        }
        private void Awake()=>Initialize();
        public void Initialize()
        {
            if(volumeRenderer)return;
            floating=GetComponent<WatcherFloatingSkull>();body=GetComponentInParent<SkeletonBody>();model=GetComponentInChildren<Animator>();
            if(!model)model=GetComponent<Animator>();
            if(model&&model.isHuman)neck=model.GetBoneTransform(HumanBodyBones.Neck);
            var material=Resources.Load<Material>("VFX/NecromancerHead");
            if(!floating||!material)return;
            volume=GameObject.CreatePrimitive(PrimitiveType.Cube);volume.name="Necromancer head binding";
            volume.GetComponent<Collider>().enabled=false;
            if(Application.isPlaying)Destroy(volume.GetComponent<Collider>());else DestroyImmediate(volume.GetComponent<Collider>());volume.transform.SetParent(transform,false);
            volumeRenderer=volume.GetComponent<MeshRenderer>();volumeRenderer.sharedMaterial=material;
            volumeRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;volumeRenderer.receiveShadows=false;volumeRenderer.enabled=false;
            properties=new MaterialPropertyBlock();
            var threadMaterial=Resources.Load<Material>("VFX/HeadBindingThreads");
            if(threadMaterial){threadRoot=new GameObject("Necromancer threads");threadRoot.transform.SetParent(transform,false);threads=new HeadBindingThreads(threadRoot.transform,threadMaterial);}
        }
        private void OnDisable(){if(volumeRenderer)volumeRenderer.enabled=false;threads?.Hide();}
        private void OnDestroy(){if(threadRoot){if(Application.isPlaying)Destroy(threadRoot);else DestroyImmediate(threadRoot);}if(volume){if(Application.isPlaying)Destroy(volume);else DestroyImmediate(volume);}}
        private void LateUpdate()=>Evaluate();
        public void Evaluate()
        {
            if(!volumeRenderer||!floating)return;
            if(body&&body.AshDead){volumeRenderer.enabled=false;threads?.Hide();lastPart=null;return;}
            source=floating.SkullRenderer;if(!source){volumeRenderer.enabled=false;threads?.Hide();return;}
            var part=body&&body.World?body.World.Installed(body.BodyId,SkeletonSlot.Skull):null;
            bool installed=!body||!body.World||part;
            if(!part&&body&&body.World){
                // Keep the actual detached head as the target; distance changes appearance, not identity.
                if(CanReachDetached(lastPart))part=lastPart;
                if(!part){var own=body.World.Part(body.BodyId*3);if(CanReachDetached(own))part=own;}
                if(!part){
                    float closest=nearbyDistance*nearbyDistance;Vector3 origin=neck?neck.position:transform.position;
                    foreach(var candidate in body.World.Parts){
                        if(!CanReachDetached(candidate))continue;
                        float distance=(candidate.transform.position-origin).sqrMagnitude;
                        if(distance<closest){closest=distance;part=candidate;}
                    }
                }
            }
            if(part!=lastPart){lastPart=part;visibleSkull=part?part.GetComponentInChildren<MeshRenderer>():null;}
            var skull=part?visibleSkull:source;
            Color color=tint;
            if(usePlayerColor&&body){
                var identity=part&&body.World?body.World.Body(part.Id/3):body;
                color=IdentityColor(identity?identity:body);
            }
            RenderBinding(skull,installed,installed||part,CaptureTime>=0?CaptureTime:Time.time,color);
        }
        private bool CanReachDetached(SkeletonPartView part)
        {
            if(!part||part.Slot!=SkeletonSlot.Skull||part.Location==PartLocation.Installed)return false;
            var owner=body.World.Body(part.OriginalBodyId);
            return !owner||!owner.AshDead;
        }
        public void EvaluatePreview(Renderer skull,bool attached,float time)
        {
            RenderBinding(skull,attached,skull!=null,time,tint);
        }
        private void RenderBinding(Renderer skull,bool attached,bool hasTarget,float time,Color color)
        {
            if(!skull||!volumeRenderer||!floating){if(volumeRenderer)volumeRenderer.enabled=false;threads?.Hide();return;}
            if(!floating.enabled||!skull.gameObject.activeInHierarchy||(!attached&&body&&!body.gameObject.activeInHierarchy)){volumeRenderer.enabled=false;threads?.Hide();return;}
            Bounds headBounds=skull.bounds;
            if(cachedSkull!=skull){cachedSkull=skull;skullPieces=skull.GetComponentsInChildren<Renderer>();}
            foreach(var piece in skullPieces)if(piece.enabled&&piece.gameObject.activeInHierarchy)headBounds.Encapsulate(piece.bounds);
            Vector3 back=-transform.forward;
            Vector3 root=(neck?neck.position:transform.position)+Vector3.down*.045f+back*.025f;
            if(anchoredSkull!=skull){anchoredSkull=skull;anchorLocal=SkullBindingAnchor.ResolveLocal(skull,root,back);}
            Vector3 tip=skull.transform.TransformPoint(anchorLocal);
            threads?.Update(root,tip,attached,hasTarget,time,color,glow,headBounds,attached?skull.gameObject.layer:gameObject.layer,minimumSpread,maximumSpread,diffuseDistance);
            volumeRenderer.enabled=threads!=null&&threads.IsVisible;
            volume.transform.position=root+Vector3.up*.04f;volume.transform.rotation=Quaternion.identity;
            var parentScale=transform.lossyScale;
            volume.transform.localScale=new Vector3(.23f/Mathf.Max(.001f,Mathf.Abs(parentScale.x)),.17f/Mathf.Max(.001f,Mathf.Abs(parentScale.y)),.23f/Mathf.Max(.001f,Mathf.Abs(parentScale.z)));
            volume.layer=attached?skull.gameObject.layer:gameObject.layer;
            properties.SetVector("_HeadBoundsMin",headBounds.min);properties.SetVector("_HeadBoundsMax",headBounds.max);
            properties.SetFloat("_HeadCeiling",root.y+.13f);properties.SetFloat("_Haze",haze);
            properties.SetColor("_Tint",color);properties.SetFloat("_Density",0);properties.SetFloat("_Glow",glow);
            properties.SetFloat("_Speed",flowSpeed);properties.SetFloat("_CaptureTime",time);
            volumeRenderer.SetPropertyBlock(properties);
        }
    }
}
