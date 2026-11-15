using UnityEngine;
using UnityEngine.InputSystem;
namespace DarkFantasy.FranksConveyor
{
    [DefaultExecutionOrder(-205)]
    public sealed class ConveyorPlayerInteraction : MonoBehaviour
    {
        [SerializeField, Min(1)] private float reach=3.5f;
        private Camera view;
        private ConveyorInteraction focus;
        private GUIStyle style;
        private float progress;
        private ConveyorInteraction previous;
        public ConveyorInteraction Focus => focus;
        public Camera ViewCamera => view;
        public FarmBenchSeat Bench { get; internal set; }
        void Start(){view=GetComponentInChildren<Camera>();}
        void Update()
        {
            focus=null;
            if (TryGetComponent<Unity.Netcode.NetworkObject>(out var net) && net.IsSpawned && !net.IsOwner) return;
            if (Bench && Keyboard.current != null)
            {
                if (Keyboard.current.eKey.wasPressedThisFrame)
                {
                    GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
                    Bench.Toggle(this);
                }
                return;
            }
            if(DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this) || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this))
            {
                progress=0;previous=null;
                return;
            }
            var skeleton=GetComponent<DarkFantasy.Skeleton.SkeletonBody>();
            var actionView=skeleton && skeleton.Controls?skeleton.ActionView:view;
            if(actionView==null || Keyboard.current==null) return;
            if(Physics.Raycast(actionView.transform.position,actionView.transform.forward,out var hit,reach,~0,QueryTriggerInteraction.Ignore))
                focus=hit.collider.GetComponentInParent<ConveyorInteraction>();
            if(focus && !focus.Available) focus = null;
            if (focus && Keyboard.current.eKey.wasPressedThisFrame)
                GetComponent<DarkFantasy.Items.ItemHands>()?.ConsumeInteractionPress();
            if(focus!=previous){progress=0;previous=focus;}
            bool hold=focus!=null&&(focus.Action==FarmAction.Feed||focus.Action==FarmAction.Pump||focus.Action==FarmAction.Brush);
            if(hold)
            {
                progress=Keyboard.current.eKey.isPressed?progress+Time.deltaTime:0;
                if(progress>=2.5f){focus.Use(this);progress=-1000;}
            }
            else if(focus!=null&&Keyboard.current.eKey.wasPressedThisFrame)focus.Use(this);
        }
        void OnGUI()
        {
            if (TryGetComponent<Unity.Netcode.NetworkObject>(out var net) && net.IsSpawned && !net.IsOwner) return;
            if(DarkFantasy.EventFocus.PlayerActionLocks.Blocks(this) || !DarkFantasy.Skeleton.SkeletonBody.AllowsBodyInput(this))return;
            if(style==null) style=new GUIStyle(GUI.skin.box){fontSize=18,wordWrap=true,alignment=TextAnchor.MiddleCenter};
            GUI.Label(new Rect(Screen.width/2-5,Screen.height/2-8,15,20),"+");
            if (Bench) GUI.Box(new Rect(Screen.width/2-150,Screen.height-78,300,36),"E — встать",style);
            else if(focus!=null) GUI.Box(new Rect(Screen.width/2-260,Screen.height-106,520,65),"E — "+focus.Label+(progress>0?" · "+Mathf.CeilToInt(100*progress/2.5f)+"%":""),style);
        }
    }
}
