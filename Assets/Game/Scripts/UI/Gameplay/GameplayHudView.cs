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
        public bool ShowsPickupReticle => IsVisible && pickupPalm != null && pickupPalm.isActiveAndEnabled;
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
            // uGUI defaults to UpperLeft, which makes labels look visibly too high inside the
            // compact pixel panels. All HUD labels start centred and specialised labels below
            // can still choose their own horizontal alignment.
            t.alignment=TextAnchor.MiddleLeft;
            return t;
        }
        private void Build()
        {
            if(canvas!=null)return;
            if(font==null||panel==null||hand==null){Debug.LogError("[DarkFantasy] HUD art references missing.",this);return;}
            canvas=new GameObject("Gameplay HUD",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform,false);canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder=30;canvas.pixelPerfect=true;
            root=Rect("HUD pixel grid",canvas.transform,new Vector2(960,540),new Vector2(.5f,.5f),Vector2.zero);
            statusBox=Box("Body status",new Vector2(150,48),Vector2.zero,new Vector2(12,12));
            Label(statusBox,"Caption",new Vector2(12,-8),new Vector2(126,14),10,Ash).text="STATUS";
            state=Label(statusBox,"State",new Vector2(12,-24),new Vector2(126,20),14,Bone);
            heldBox=Box("Held object",new Vector2(250,86),new Vector2(1,0),new Vector2(-12,12));
            var slot=Rect("Active item slot",heldBox,new Vector2(60,60),new Vector2(0,1),new Vector2(10,-12));
            var surface=slot.gameObject.AddComponent<Image>();surface.color=new Color32(5,6,9,180);surface.raycastTarget=false;
            var frame=Rect("Slot frame",slot,new Vector2(60,60),new Vector2(.5f,.5f),Vector2.zero).gameObject.AddComponent<EquipmentFrameGraphic>();
            frame.Configure(Ash,.7f,0,false);
            heldIcon=Rect("Real item model",slot,new Vector2(54,54),new Vector2(.5f,.5f),Vector2.zero).gameObject.AddComponent<Image>();
            heldIcon.preserveAspect=true;heldIcon.raycastTarget=false;heldIcon.enabled=false;
            hands=Label(heldBox,"Hands",new Vector2(82,-8),new Vector2(156,14),10,Ash);
            held=Label(heldBox,"Item",new Vector2(82,-24),new Vector2(156,28),14,Bone);
            heldAction=Label(heldBox,"Actions",new Vector2(82,-54),new Vector2(156,26),10,Ash);
            mapHint=Shortcut("Map shortcut",out mapAction,out var mapIcon);
            microphoneHint=Shortcut("Microphone shortcut",out microphoneAction,out microphoneIcon);
            microphoneIcon.Configure(true);
            // The pickup reticle follows the screen center, independent of the HUD safe area.
            var screenCenter = new Vector2(.5f, .5f);
            const float pickupReticleSize = 48f;
            pickupPalm = Rect("Palm", canvas.transform, Vector2.one * pickupReticleSize, screenCenter, Vector2.zero)
                .gameObject.AddComponent<Image>();
            pickupPalm.sprite = hand;
            pickupPalm.raycastTarget = false;
            pickupPalm.enabled = false;

            var promptOffset = new Vector2(0, -(pickupReticleSize * .5f + 3f + 25f));
            targetBox = Rect("Interaction", canvas.transform, new Vector2(320, 50), screenCenter, promptOffset);
            target = Label(targetBox, "Target", Vector2.zero, new Vector2(320, 22), 14, Bone);
            target.alignment = TextAnchor.MiddleCenter;
            action = Label(targetBox, "Verb", new Vector2(0, -24), new Vector2(320, 22), 14, Bone);
            action.alignment = TextAnchor.MiddleCenter;
            message=Label(root,"Feedback",Vector2.zero,new Vector2(450,46),14,Bone);
            var mr=message.rectTransform;mr.anchorMin=mr.anchorMax=mr.pivot=new Vector2(.5f,0);mr.anchoredPosition=new Vector2(0,112);
            message.alignment=TextAnchor.MiddleCenter;
            Font.textureRebuilt+=Rebuilt;Rebuilt(font);
            canvas.gameObject.SetActive(false);
        }
        private void Rebuilt(Font f){if(f==font&&font.material!=null&&font.material.mainTexture!=null)font.material.mainTexture.filterMode=FilterMode.Point;}
        private RectTransform Shortcut(string name, out Text text, out ControlHintArt icon)
        {
            var box=Box(name,new Vector2(250,26),new Vector2(1,0),new Vector2(-12,106));
            icon=Rect("Icon",box,new Vector2(18,18),new Vector2(0,1),new Vector2(10,-4)).gameObject.AddComponent<ControlHintArt>();
            icon.color=Bone;icon.raycastTarget=false;
            text=Label(box,"Action",new Vector2(36,-3),new Vector2(204,20),14,Bone);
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
            microphoneHint.anchoredPosition=new Vector2(-12,mapHint.gameObject.activeSelf?138:106);
            microphoneIcon.Configure(true,data.MicrophoneMuted);
            heldIcon.sprite=data.HeldIcon;heldIcon.enabled=data.HeldIcon!=null;
            bool interact=!string.IsNullOrEmpty(data.Action);
            pickupPalm.enabled=interact && data.CanPickup;
            if(targetBox.gameObject.activeSelf!=interact)targetBox.gameObject.SetActive(interact);
            Layout(Screen.safeArea);
        }
        private static void Set(Text t,string value){value=value??"";if(t.text!=value)t.text=value;}
        public static float ResolveScale(Rect safe)
            => Mathf.Min(Mathf.Max(.75f,safe.height/900f),Mathf.Max(1f,safe.width)/520f);
        private void Layout(Rect safe)
        {
            float scale=ResolveScale(safe);
            canvas.scaleFactor=scale;
            root.localScale=Vector3.one;
            root.sizeDelta=safe.size/scale;
            root.position=new Vector3(safe.center.x,safe.center.y,0);
        }
        private void OnDisable(){if(canvas!=null)canvas.gameObject.SetActive(false);}
        private void OnDestroy()
        {
            Font.textureRebuilt-=Rebuilt;
            if(canvas!=null){if(Application.isPlaying)Destroy(canvas.gameObject);else DestroyImmediate(canvas.gameObject);}
        }
    }
}
