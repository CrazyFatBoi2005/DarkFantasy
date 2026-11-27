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
        [SerializeField] private Sprite keycap;
        private Canvas canvas;
        private RectTransform root, heldBox, targetBox;
        private RectTransform primaryAction, secondaryAction;
        private Text target, held, heldAction, message, heldActionKey, primaryKey, primaryVerb, secondaryKey, secondaryVerb;
        private Image heldIcon, heldActionKeycap, pickupPalm, primaryKeycap, secondaryKeycap;
        private RectTransform mapHint, microphoneHint;
        private Text mapAction, microphoneAction;
        private ControlHintArt microphoneIcon;
        internal Font LabelFont => font;
        internal Sprite KeycapSprite => keycap;
        internal const int ActionFontSize = 14;
        internal const int KeyFontSize = 10;
        internal static readonly Color Bone = new Color32(241,230,204,255);
        private Image microphoneLevel, microphoneKeycap;
        private Text microphoneKey;
        private RectTransform microphoneThreshold;
        private const float MeterHeight = 66f;
        internal static readonly Color Ash = new Color32(189,186,169,255);
        public bool IsVisible => canvas != null && canvas.gameObject.activeSelf;
        public bool ShowsPickupReticle => IsVisible && pickupPalm != null && pickupPalm.isActiveAndEnabled;
        private void Awake() { Build(); }
        private RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 anchor, Vector2 offset)
        {
            var rect = UiPrefabLibrary.Instantiate("Container", parent);
            rect.name = name; rect.sizeDelta=size;
            rect.anchorMin=rect.anchorMax=rect.pivot=anchor; rect.anchoredPosition=offset;
            return rect;
        }
        private RectTransform Box(string name,Vector2 size,Vector2 anchor,Vector2 offset)
        {
            var r=UiPrefabLibrary.Instantiate("HudPanel",root); r.name=name;
            r.sizeDelta=size; r.anchorMin=r.anchorMax=r.pivot=anchor; r.anchoredPosition=offset;
            return r;
        }
        private Text Label(Transform parent,string name,Vector2 pos,Vector2 size,int fontSize,Color color)
        {
            var t=UiLayout.Text("Hud"+fontSize,parent,name,string.Empty,size,pos);
            t.color=color;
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
            if(font==null||panel==null||hand==null||keycap==null){Debug.LogError("[DarkFantasy] HUD art references missing.",this);return;}
            canvas=UiPrefabLibrary.Instantiate("DisplayCanvas",transform).GetComponent<Canvas>();
            canvas.name="Gameplay HUD"; canvas.GetComponent<CanvasScaler>().uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
            canvas.sortingOrder=30;canvas.pixelPerfect=true;
            root=Rect("HUD pixel grid",canvas.transform,new Vector2(960,540),new Vector2(.5f,.5f),Vector2.zero);
            heldBox=Box("Held object",new Vector2(196,56),new Vector2(1,0),new Vector2(-12,12));
            var slot=Rect("Active item slot",heldBox,new Vector2(38,38),new Vector2(0,1),new Vector2(9,-9));
            var surface=UiPrefabLibrary.Instantiate("Icon",slot).GetComponent<Image>();UiLayout.Stretch(surface.rectTransform);surface.color=new Color32(5,6,9,180);surface.raycastTarget=false;
            var frame=UiPrefabLibrary.Instantiate("EquipmentFrame",slot).GetComponent<EquipmentFrameGraphic>();UiLayout.Stretch(frame.rectTransform);
            frame.Configure(Ash,.7f,0,false);
            heldIcon=UiPrefabLibrary.Instantiate("Icon",slot).GetComponent<Image>();
            heldIcon.rectTransform.anchorMin=heldIcon.rectTransform.anchorMax=heldIcon.rectTransform.pivot=new Vector2(.5f,.5f);heldIcon.rectTransform.sizeDelta=new Vector2(34,34);
            heldIcon.preserveAspect=true;heldIcon.raycastTarget=false;heldIcon.enabled=false;
            held=Label(heldBox,"Item",new Vector2(57,-5),new Vector2(128,22),ActionFontSize,Bone);
            heldActionKeycap=Keycap("Action key",heldBox,new Vector2(57,-29),new Vector2(24,18),out heldActionKey);
            heldAction=Label(heldBox,"Actions",new Vector2(85,-29),new Vector2(100,18),10,Ash);
            heldBox.gameObject.SetActive(false);
            mapHint=Shortcut("Map shortcut",out mapAction,out var mapIcon);
            BuildMicrophone();
            // The pickup reticle follows the screen center, independent of the HUD safe area.
            var screenCenter = new Vector2(.5f, .5f);
            const float pickupReticleSize = 48f;
            pickupPalm = UiPrefabLibrary.Instantiate("PickupPalm",canvas.transform).GetComponent<Image>();
            pickupPalm.rectTransform.anchorMin=pickupPalm.rectTransform.anchorMax=pickupPalm.rectTransform.pivot=screenCenter;
            pickupPalm.rectTransform.sizeDelta=Vector2.one*pickupReticleSize;
            pickupPalm.sprite = hand;
            pickupPalm.raycastTarget = false;
            pickupPalm.enabled = false;

            var promptOffset = new Vector2(0, -(pickupReticleSize * .5f + 3f + 25f));
            targetBox = Rect("Interaction", canvas.transform, new Vector2(360, 50), screenCenter, promptOffset);
            target = Label(targetBox, "Target", Vector2.zero, new Vector2(360, 22), 14, Bone);
            target.alignment = TextAnchor.MiddleCenter;
            primaryAction=ActionPrompt("Primary action",targetBox,out primaryKeycap,out primaryKey,out primaryVerb);
            secondaryAction=ActionPrompt("Secondary action",targetBox,out secondaryKeycap,out secondaryKey,out secondaryVerb);
            message=Label(root,"Feedback",Vector2.zero,new Vector2(450,46),ActionFontSize,Bone);
            var mr=message.rectTransform;mr.anchorMin=mr.anchorMax=mr.pivot=new Vector2(.5f,0);mr.anchoredPosition=new Vector2(0,112);
            message.alignment=TextAnchor.MiddleCenter;
            Font.textureRebuilt+=Rebuilt;Rebuilt(font);
            canvas.gameObject.SetActive(false);
        }
        private Image Keycap(string name,Transform parent,Vector2 position,Vector2 size,out Text label)
        {
            var image=UiLayout.At<Image>("Keycap",parent,name,size,position);
            label=UiPrefabLibrary.Require<Text>(image.transform,"Label");
            image.GetComponent<UiKeycap>().SetResolvedLabel(string.Empty);
            return image;
        }
        private RectTransform ActionPrompt(string name,Transform parent,out Image cap,out Text key,out Text verb)
        {
            // Prompts form one centred row. Their widths come from the rendered verb, rather
            // than two equal boxes that would leave the row visibly shifted to the right.
            var group=Rect(name,parent,new Vector2(1,22),Vector2.zero,new Vector2(0,2));
            cap=Keycap("Key",group,new Vector2(0,1),new Vector2(28,20),out key);
            verb=Label(group,"Verb",new Vector2(38,0),new Vector2(1,22),ActionFontSize,Bone);
            return group;
        }
        private void Rebuilt(Font f){if(f==font&&font.material!=null&&font.material.mainTexture!=null)font.material.mainTexture.filterMode=FilterMode.Point;}
        private RectTransform Shortcut(string name, out Text text, out ControlHintArt icon)
        {
            var box=Box(name,new Vector2(250,26),new Vector2(1,0),new Vector2(-12,106));
            icon=UiLayout.At<ControlHintArt>("ControlIcon",box,"Icon",new Vector2(18,18),new Vector2(10,-4));
            icon.color=Bone;icon.raycastTarget=false;
            text=Label(box,"Action",new Vector2(36,-3),new Vector2(204,20),ActionFontSize,Bone);
            box.gameObject.SetActive(false);
            return box;
        }
        private void BuildMicrophone()
        {
            var center = new Vector2(.5f, .5f);
            microphoneHint = Box("Microphone shortcut", new Vector2(54, 150), new Vector2(1, .5f), new Vector2(-12, 0));
            microphoneIcon = UiPrefabLibrary.Instantiate("ControlIcon",microphoneHint).GetComponent<ControlHintArt>();
            microphoneIcon.rectTransform.anchorMin=microphoneIcon.rectTransform.anchorMax=microphoneIcon.rectTransform.pivot=center;
            microphoneIcon.rectTransform.sizeDelta=new Vector2(22,22);microphoneIcon.rectTransform.anchoredPosition=new Vector2(0,55);
            microphoneIcon.raycastTarget = false;
            var track = Rect("Meter", microphoneHint, new Vector2(6, MeterHeight), center, new Vector2(0, 5));
            var rail = UiPrefabLibrary.Instantiate("Icon",track).GetComponent<Image>();UiLayout.Stretch(rail.rectTransform);
            rail.name = "Rail"; rail.color = AshenUi.Rule;
            rail.raycastTarget = false;
            microphoneLevel = UiPrefabLibrary.Instantiate("Icon",track).GetComponent<Image>();
            microphoneLevel.name = "Signal";
            microphoneLevel.rectTransform.anchorMin=microphoneLevel.rectTransform.anchorMax=microphoneLevel.rectTransform.pivot=Vector2.zero;
            microphoneLevel.raycastTarget = false;
            var mark = UiPrefabLibrary.Instantiate("Icon",track).GetComponent<Image>();
            mark.rectTransform.anchorMin=mark.rectTransform.anchorMax=mark.rectTransform.pivot=Vector2.zero; mark.rectTransform.sizeDelta=new Vector2(16,2);
            mark.name = "Noise threshold"; mark.color = Ash;
            mark.raycastTarget = false;
            microphoneThreshold = mark.rectTransform;
            microphoneAction = Label(microphoneHint, "State", Vector2.zero, new Vector2(44, 18), 12, Bone);
            microphoneAction.rectTransform.anchorMin = microphoneAction.rectTransform.anchorMax = microphoneAction.rectTransform.pivot = center;
            microphoneAction.rectTransform.anchoredPosition = new Vector2(0, -39);
            microphoneAction.alignment = TextAnchor.MiddleCenter;
            microphoneKeycap = Keycap("Toggle key", microphoneHint, Vector2.zero, new Vector2(26, 18), out microphoneKey);
            microphoneKeycap.rectTransform.anchorMin = microphoneKeycap.rectTransform.anchorMax = microphoneKeycap.rectTransform.pivot = center;
            microphoneKeycap.rectTransform.anchoredPosition = new Vector2(0, -59);
            microphoneHint.gameObject.SetActive(false);
        }

        private void PresentMicrophone(GameplayHudModel data)
        {
            bool show = !string.IsNullOrEmpty(data.MicrophoneAction);
            microphoneHint.gameObject.SetActive(show);
            if (!show) return;
            Set(microphoneAction, data.MicrophoneAction);
            Set(microphoneKey, data.MicrophoneKey);
            float width = FitKeycap(microphoneKeycap, microphoneKey, 26);
            microphoneHint.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Max(54, width + 18));
            microphoneIcon.Configure(true, data.MicrophoneMuted);
            microphoneIcon.color = data.MicrophoneMuted ? Ash : Bone;
            microphoneLevel.rectTransform.sizeDelta = new Vector2(6, Mathf.Round(MeterHeight * Mathf.Clamp01(data.MicrophoneLevel)));
            microphoneLevel.color = data.MicrophoneLevel > data.MicrophoneThreshold ? AshenUi.Rust : Bone;
            microphoneThreshold.anchoredPosition = new Vector2(-5, Mathf.Round(MeterHeight * Mathf.Clamp01(data.MicrophoneThreshold)));
        }
        public void Present(GameplayHudModel data)
        {
            if(canvas==null)Build();if(canvas==null)return;
            bool visible=data.Visible&&isActiveAndEnabled;
            if(canvas.gameObject.activeSelf!=visible)canvas.gameObject.SetActive(visible);
            if(!visible){heldIcon.sprite=null;heldIcon.enabled=false;return;}
            Set(held,data.Held);Set(heldAction,data.HeldVerb);Set(target,data.Target);Set(message,data.Message);
            Set(mapAction,data.MapAction);
            PresentMicrophone(data);
            mapHint.gameObject.SetActive(!string.IsNullOrEmpty(data.MapAction));
            bool holding=!string.IsNullOrEmpty(data.Held);
            heldBox.gameObject.SetActive(holding);
            heldIcon.sprite=holding ? data.HeldIcon : null;heldIcon.enabled=holding&&data.HeldIcon!=null;
            heldActionKeycap.gameObject.SetActive(holding&&!string.IsNullOrEmpty(data.HeldKey));Set(heldActionKey,data.HeldKey);
            if (heldActionKeycap.gameObject.activeSelf)
            {
                float width = FitKeycap(heldActionKeycap, heldActionKey, 24f);
                var label = heldAction.rectTransform;
                label.anchoredPosition = new Vector2(61f + width, -29f);
                label.sizeDelta = new Vector2(Mathf.Max(1f, 124f - width), 18f);
            }
            bool primary=!string.IsNullOrEmpty(data.PrimaryVerb),secondary=!string.IsNullOrEmpty(data.SecondaryVerb);
            primaryAction.gameObject.SetActive(primary);secondaryAction.gameObject.SetActive(secondary);
            if(primary)
            {
                primaryKeycap.gameObject.SetActive(!string.IsNullOrEmpty(data.PrimaryKey));
                Set(primaryKey,data.PrimaryKey);
                Set(primaryVerb,data.PrimaryVerb);
            }
            if(secondary)
            {
                secondaryKeycap.gameObject.SetActive(!string.IsNullOrEmpty(data.SecondaryKey));
                Set(secondaryKey,data.SecondaryKey);
                Set(secondaryVerb,data.SecondaryVerb);
            }
            LayoutActions(primary,secondary);
            pickupPalm.enabled=primary && data.CanPickup;
            bool interact=primary||secondary;
            if(targetBox.gameObject.activeSelf!=interact)targetBox.gameObject.SetActive(interact);
            Layout(Screen.safeArea);
        }
        private void LayoutActions(bool showPrimary,bool showSecondary)
        {
            const float actionGap=18f;
            float primaryWidth = showPrimary ? SizeAction(primaryAction, primaryKeycap, primaryKey, primaryVerb) : 0;
            float secondaryWidth = showSecondary ? SizeAction(secondaryAction, secondaryKeycap, secondaryKey, secondaryVerb) : 0;
            float rowWidth=primaryWidth+(showPrimary&&showSecondary?actionGap:0)+secondaryWidth;
            float x=(targetBox.rect.width-rowWidth)*.5f;
            if(showPrimary)
            {
                primaryAction.anchoredPosition=new Vector2(x,2);
                x+=primaryWidth+actionGap;
            }
            if(showSecondary)
            {
                secondaryAction.anchoredPosition=new Vector2(x,2);
            }
        }

        private static float FitKeycap(Image cap, Text key, float minimum)
        {
            float width = Mathf.Max(minimum, Mathf.Ceil(key.preferredWidth) + 12f);
            cap.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            key.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            return width;
        }

        private static float SizeAction(RectTransform action, Image cap, Text key, Text verb)
        {
            float offset = cap.gameObject.activeSelf ? FitKeycap(cap, key, 28f) + 10f : 0f;
            float width = offset + Mathf.Ceil(verb.preferredWidth) + 4f;
            action.sizeDelta = new Vector2(width, 22);
            verb.rectTransform.anchoredPosition = new Vector2(offset, 0);
            verb.rectTransform.sizeDelta = new Vector2(width - offset, 22);
            return width;
        }
        private static void Set(Text t,string value)
        {
            value=value??"";
            var cap=t.transform.parent.GetComponent<UiKeycap>();
            if(cap!=null)cap.SetResolvedLabel(value);else if(t.text!=value)t.text=value;
        }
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
