using Bindings = DarkFantasy.UI.ControlBindings;
using DarkFantasy.Items;
using DarkFantasy.Interaction;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(-205)]
    public sealed class ConveyorPlayerInteraction : MonoBehaviour
    {
        [SerializeField, Min(1), Tooltip("Maximum reach for farm aim, prompts and use, in metres.")]
        private float reach = 2.25f;
        [SerializeField, Min(1f)] private float reachMultiplier = 1.2f;
        private const float ReachEyeHeight = 1.2f;
        private static readonly RaycastHit[] SightHits = new RaycastHit[32];
        private Camera view;
        private ConveyorInteraction focus;
        private GUIStyle style;
        private float progress;
        private ConveyorInteraction previous;
        public ConveyorInteraction Focus => focus;
        private bool AimsAtFieldGuide => focus && focus.Action is
            (FarmAction.Catalogue or FarmAction.CataloguePrevious or FarmAction.CatalogueNext);
        internal ConveyorLevel Level { get; set; }
        public Camera ViewCamera => view;
        public float Reach => reach * reachMultiplier;

        private static bool IsFarmSurface(Collider collider)
        {
            var interaction = collider.GetComponentInParent<ConveyorInteraction>();
            return interaction && (!collider.isTrigger || collider.GetComponentInParent<HouseWindowLadder>()
                || interaction.Action is FarmAction.RecoverSheep or FarmAction.CellKey or FarmAction.CellDoor);
        }

        private ConveyorInteraction RayTarget(Ray aim) =>
            InteractionAim.TryHit(aim, Reach, transform, IsFarmSurface, out var hit)
                ? InteractionAim.PhysicalSurface(hit.collider).GetComponentInParent<ConveyorInteraction>() : null;

        public ConveyorInteraction PickTarget(Ray aim)
        {
            var interaction = RayTarget(aim);
            return interaction && interaction.CanUse(this) ? interaction : null;
        }

        public bool CanReach(Transform target, Collider surface, bool checkSight = true, bool ignorePlayers = false)
        {
            var origin = transform.position + Vector3.up * ReachEyeHeight;
            var offset = (surface ? surface.ClosestPoint(origin) : target.position) - origin;
            if (offset.sqrMagnitude > Reach * Reach) return false;
            if (!checkSight || offset.sqrMagnitude < .000001f) return true;
            int count = Physics.RaycastNonAlloc(origin, offset.normalized, SightHits, Mathf.Max(0f, offset.magnitude - .035f),
                ~0, QueryTriggerInteraction.Ignore);
            if (count == SightHits.Length) return false;
            for (int i = 0; i < count; i++)
            {
                var obstacle = SightHits[i].transform;
                if (!obstacle.IsChildOf(transform) && !obstacle.IsChildOf(target)
                    && (!ignorePlayers || !obstacle.GetComponentInParent<DarkFantasy.Net.NetPlayer>())) return false;
            }
            return true;
        }
        public FarmBenchSeat Bench { get; internal set; }
        public HouseWindowLadder Ladder { get; internal set; }
        void Awake()
        {
            var body=GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            view=body && body.PlayerView ? body.PlayerView : GetComponentInChildren<Camera>(true);
        }
        void Update()
        {
            focus=null;
            if (TryGetComponent<Unity.Netcode.NetworkObject>(out var net) && net.IsSpawned && !net.IsOwner) return;
            if(DarkFantasy.UI.GameplayInputGate.Blocks(this) || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this))
            {
                progress=0;previous=null;
                return;
            }
            if (Bench && Keyboard.current != null)
            {
                if (Keyboard.current[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)
                {
                    GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                    Bench.Toggle(this);
                }
                return;
            }
            var skeleton=GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            var actionView=skeleton && skeleton.Controls?skeleton.ActionView:view;
            if (!actionView || !DarkFantasy.Rendering.GameplayView.IsGameplayView(view)
                || !DarkFantasy.UI.GameplayCursor.Locked || Time.timeScale <= 0f || Keyboard.current == null)
            {
                progress = 0; previous = null;
                return;
            }
            if (FarmSheepRound.Active && FarmSheepRound.Active.AimedYardTarget)
            {
                progress = 0; previous = null;
                return;
            }
            var target = Ladder ? null : RayTarget(new Ray(actionView.transform.position, actionView.transform.forward));
            focus = target && target.CanUse(this) ? target : null;
            if (Keyboard.current[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame &&
                TryGetComponent<DarkFantasy.Items.ItemHands>(out var hands) &&
                (Ladder || focus || hands.Held && target && target.Action == FarmAction.WindowLadder))
                hands.ConsumeInteractionPress();
            if (Ladder) return;
            if(focus!=previous){progress=0;previous=focus;}
            if (focus && focus.Action == FarmAction.Crank)
            {
                if (Keyboard.current[Bindings.KeyFor(Bindings.Action.Take, Key.E)].isPressed) focus.UseHeld(this, Time.deltaTime);
                return;
            }
            bool hold=focus!=null&&(focus.Action==FarmAction.Feed||focus.Action==FarmAction.Pump||focus.Action==FarmAction.Brush);
            if(hold)
            {
                progress=Keyboard.current[Bindings.KeyFor(Bindings.Action.Take, Key.E)].isPressed?progress+Time.deltaTime:0;
                if(progress>=2.5f){focus.Use(this);progress=-1000;}
            }
            else if (AimsAtFieldGuide && Mouse.current?.leftButton.wasPressedThisFrame == true)
            {
                if (TryGetComponent<ItemHands>(out var bookHands)) bookHands.ConsumeWorldClick();
                focus.Use(this);
            }
            else if(focus!=null&&Keyboard.current[Bindings.KeyFor(Bindings.Action.Take, Key.E)].wasPressedThisFrame)focus.Use(this);
        }
        private DarkFantasy.UI.UiOverlaySurface prefabUi;
        private void OnGUI()
        {
            if(Event.current.type!=EventType.Repaint)return;
            prefabUi ??= new DarkFantasy.UI.UiOverlaySurface("ConveyorPlayerInteraction",45);
            float uiScale=DarkFantasy.UI.GameplayHudView.ResolveScale(Screen.safeArea);
            float uiWidth=Screen.width/uiScale,uiHeight=Screen.height/uiScale;
            prefabUi.Begin(uiScale);
            try
            {
            if (TryGetComponent<Unity.Netcode.NetworkObject>(out var net) && net.IsSpawned && !net.IsOwner) return;
            if(DarkFantasy.UI.GameplayInputGate.Blocks(this) || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this))return;
            if(style==null) style=new GUIStyle(GUI.skin.box){fontSize=18,wordWrap=true,alignment=TextAnchor.MiddleCenter};
            if (!TryGetComponent<ItemHands>(out var hands)
                || hands.HudPresentationOwner is not GameplayHudPresenter hud
                || !hud || !hud.ShowsPickupReticle)
                prefabUi.Label("line-1",new Rect(uiWidth/2-12,uiHeight/2-16,24,32),"+","Prompt",false);
            if (Bench) prefabUi.Label("line-2",new Rect(uiWidth/2-150,uiHeight-78,300,36),$"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))} — stand up","Prompt",true);
            else if (Ladder) prefabUi.Label("line-3",new Rect(uiWidth/2-180,uiHeight-78,360,36),$"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Forward,Key.W))} — climb up · {Bindings.Name(Bindings.KeyFor(Bindings.Action.Backward,Key.S))} — climb down","Prompt",true);
            else if (AimsAtFieldGuide) prefabUi.Label("line-4",new Rect(uiWidth/2-260,uiHeight-106,520,65),UiLanguage.Text("ЛКМ", "LMB")+" / "+Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))+" — "+focus.Label,"Prompt",true);
            else if(focus!=null) prefabUi.Label("line-4",new Rect(uiWidth/2-260,uiHeight-106,520,65),$"{Bindings.Name(Bindings.KeyFor(Bindings.Action.Take, Key.E))} — "+focus.Label+(progress>0?" · "+Mathf.CeilToInt(100*progress/2.5f)+"%":""),"Prompt",true);

            }
            finally{prefabUi.End();}
        }
        private void OnDisable(){prefabUi?.Hide();}

        private void OnDestroy(){prefabUi?.Dispose();}

    }
}
