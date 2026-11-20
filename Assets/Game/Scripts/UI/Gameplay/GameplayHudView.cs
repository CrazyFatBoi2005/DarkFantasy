using UnityEngine;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    [DisallowMultipleComponent]
    public sealed class GameplayHudView : MonoBehaviour
    {
        [SerializeField] private Font font;
        [SerializeField] private Sprite panel;
        [SerializeField] private Sprite hand;
        private Canvas canvas;
        private RectTransform root, statusBox, heldBox, targetBox;
        private Text state, target, action, held, hands, heldAction, message;
        private Image heldIcon, pickupPalm;
        private RectTransform mapHint, microphoneHint;
        private Text mapAction, microphoneAction;
        private ControlHintArt microphoneIcon;
        private static readonly Color Bone = new Color32(241,230,204,255);
        private static readonly Color Ash = new Color32(189,186,169,255);
        public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;
        private void Awake() { Build(); }
        private RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 anchor, Vector2 offset)
        {
            var rect = new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false); rect.sizeDelta=size;
            rect.anchorMin=rect.anchorMax=rect.pivot=anchor; rect.anchoredPosition=offset;
            return rect;
        }
        private RectTransform Box(string name,Vector2 size,Vector2 anchor,Vector2 offset)
        {
            var r=Rect(name,root,size,anchor,offset);
            var im=r.gameObject.AddComponent<Image>(); im.sprite=panel; im.type=Image.Type.Sliced; im.raycastTarget=false;
            return r;
        }
        private Text Label(Transform parent,string name,Vector2 pos,Vector2 size,int fontSize,Color color)
        {
            var t=Rect(name,parent,size,new Vector2(0,1),pos).gameObject.AddComponent<Text>();
            t.font=font; t.fontSize=fontSize; t.color=color; t.raycastTarget=false; t.supportRichText=false;
            t.horizontalOverflow=HorizontalWrapMode.Wrap; t.verticalOverflow=VerticalWrapMode.Truncate;
            return t;
        }
        private void Build()
        {
            if(canvas!=null)return;
            if(font==null||panel==null||hand==null){Debug.LogError("[DarkFantasy] HUD art references missing.",this);return;}
            canvas=new GameObject("Gameplay HUD",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform,false);canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=30;canvas.pixelPerfect=true;
            root=Rect("HUD pixel grid",canvas.transform,new Vector2(800,448),new Vector2(.5f,.5f),Vector2.zero);
            statusBox=Box("Body status",new Vector2(190,64),Vector2.zero,new Vector2(12,12));
            Label(statusBox,"Caption",new Vector2(12,-8),new Vector2(166,18),12,Ash).text="STATUS";
            state=Label(statusBox,"State",new Vector2(12,-30),new Vector2(166,28),16,Bone);
            heldBox=Box("Held object",new Vector2(300,104),new Vector2(1,0),new Vector2(-12,12));
            var slot=Rect("Active item slot",heldBox,new Vector2(76,76),new Vector2(0,1),new Vector2(14,-14));
            var surface=slot.gameObject.AddComponent<Image>();surface.color=new Color32(5,6,9,180);surface.raycastTarget=false;
            var frame=Rect("Slot frame",slot,new Vector2(76,76),new Vector2(.5f,.5f),Vector2.zero).gameObject.AddComponent<EquipmentFrameGraphic>();
            frame.Configure(Ash,.7f,0,false);
            heldIcon=Rect("Real item model",slot,new Vector2(66,66),new Vector2(.5f,.5f),Vector2.zero).gameObject.AddComponent<Image>();
            heldIcon.preserveAspect=true;heldIcon.raycastTarget=false;heldIcon.enabled=false;
            hands=Label(heldBox,"Hands",new Vector2(104,-12),new Vector2(182,17),11,Ash);
            held=Label(heldBox,"Item",new Vector2(104,-31),new Vector2(182,32),15,Bone);
            heldAction=Label(heldBox,"Actions",new Vector2(104,-66),new Vector2(182,30),11,Ash);
            mapHint=Shortcut("Map shortcut",out mapAction,out var mapIcon);
            microphoneHint=Shortcut("Microphone shortcut",out microphoneAction,out microphoneIcon);
            microphoneIcon.Configure(true);
            targetBox=Rect("Interaction",root,new Vector2(380,85),new Vector2(.5f,.5f),new Vector2(0,-46));
            var palm=Rect("Palm",targetBox,new Vector2(18,18),new Vector2(.5f,1),Vector2.zero).gameObject.AddComponent<Image>();
            palm.sprite=hand;palm.raycastTarget=false;pickupPalm=palm;
            target=Label(targetBox,"Target",new Vector2(0,-23),new Vector2(380,26),16,Bone);target.alignment=TextAnchor.UpperCenter;
            action=Label(targetBox,"Verb",new Vector2(0,-51),new Vector2(380,28),16,Bone);action.alignment=TextAnchor.UpperCenter;
            message=Label(root,"Feedback",Vector2.zero,new Vector2(450,46),14,Bone);
            var mr=message.rectTransform;mr.anchorMin=mr.anchorMax=mr.pivot=new Vector2(.5f,0);mr.anchoredPosition=new Vector2(0,140);
            message.alignment=TextAnchor.MiddleCenter;
            Font.textureRebuilt+=Rebuilt;Rebuilt(font);
            canvas.gameObject.SetActive(false);
        }
        private void Rebuilt(Font f){if(f==font&&font.material!=null&&font.material.mainTexture!=null)font.material.mainTexture.filterMode=FilterMode.Point;}
        private RectTransform Shortcut(string name, out Text text, out ControlHintArt icon)
        {
            var box=Box(name,new Vector2(300,32),new Vector2(1,0),new Vector2(-12,124));
            icon=Rect("Icon",box,new Vector2(22,22),new Vector2(0,1),new Vector2(12,-5)).gameObject.AddComponent<ControlHintArt>();
            icon.color=Bone;icon.raycastTarget=false;
            text=Label(box,"Action",new Vector2(44,-8),new Vector2(244,18),12,Bone);
            box.gameObject.SetActive(false);
            return box;
        }
        public void Present(GameplayHudModel data)
        {
            if(canvas==null)Build();if(canvas==null)return;
            bool visible=data.Visible&&isActiveAndEnabled;
            if(canvas.gameObject.activeSelf!=visible)canvas.gameObject.SetActive(visible);
            if(!visible){heldIcon.sprite=null;heldIcon.enabled=false;return;}
            Set(state,GameplayHudModel.BodyLabel(data.Body));Set(held,data.Held);Set(hands,data.Hands);
            Set(heldAction,data.HeldAction);Set(target,data.Target);Set(action,data.Action);Set(message,data.Message);
            Set(mapAction,data.MapAction);Set(microphoneAction,data.MicrophoneAction);
            mapHint.gameObject.SetActive(!string.IsNullOrEmpty(data.MapAction));
            microphoneHint.gameObject.SetActive(!string.IsNullOrEmpty(data.MicrophoneAction));
            microphoneHint.anchoredPosition=new Vector2(-12,mapHint.gameObject.activeSelf?164:124);
            microphoneIcon.Configure(true,data.MicrophoneMuted);
            heldIcon.sprite=data.HeldIcon;heldIcon.enabled=data.HeldIcon!=null;
            pickupPalm.enabled=data.CanPickup;
            bool interact=!string.IsNullOrEmpty(data.Action);
            if(targetBox.gameObject.activeSelf!=interact)targetBox.gameObject.SetActive(interact);
            Layout(Screen.safeArea);
        }
        private static void Set(Text t,string value){value=value??"";if(t.text!=value)t.text=value;}
        private void Layout(Rect safe)
        {
            float scale=Mathf.Max(1,Mathf.Floor(safe.height/448f));
            root.localScale=Vector3.one*scale;
            root.sizeDelta=new Vector2(Mathf.Floor(safe.width/scale),Mathf.Floor(safe.height/scale));
            root.position=new Vector3(Mathf.Round(safe.center.x),Mathf.Round(safe.center.y),0);
        }
        private void OnDisable(){if(canvas!=null)canvas.gameObject.SetActive(false);}
        private void OnDestroy()
        {
            Font.textureRebuilt-=Rebuilt;
            if(canvas!=null){if(Application.isPlaying)Destroy(canvas.gameObject);else DestroyImmediate(canvas.gameObject);}
        }
    }
}
