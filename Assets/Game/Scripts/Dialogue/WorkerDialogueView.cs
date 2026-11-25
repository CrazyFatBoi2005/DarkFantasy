using Bindings = DarkFantasy.UI.ControlBindings;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DarkFantasy.Rendering;
namespace DarkFantasy.Dialogue
{
    /// <summary>Existing graph presentation: camera-local parchment caption and separate answer strips.</summary>
    [DefaultExecutionOrder(11000)]
    public sealed class WorkerDialogueView : MonoBehaviour
    {
        [SerializeField] private Text content;
        [SerializeField] private GameObject panel;
        [SerializeField] private Font dialogueFont;
        private Material presentationMaterial;
        private Texture2D paperTexture;
        private Sprite paperSprite;
        private TextMesh hint;
        private bool hintWasActive;
        private DialogueNode shown;
        private int shownSelection=-1, shownRevision=-1, page;
        private readonly DialogueVoicePlayer voice = new DialogueVoicePlayer();
        private int visibleLength = int.MaxValue;
        private readonly List<string> pages=new List<string>();
        private readonly RectTransform[] rows=new RectTransform[4];
        private readonly Text[] answers=new Text[4];
        private readonly Image[] strips=new Image[4];
        private readonly int[] indices=new int[4];
        private RectTransform caption;
        private Text footer,speaker;
        private bool built;
        private Camera activeCamera;
        private void LateUpdate()
        {
            if (!panel || !panel.activeInHierarchy) return;
            if (activeCamera) Face(activeCamera);
            if (shown != null && visibleLength != voice.VisibleLength) UpdateVisibleText();
        }
        public bool IsValid => isActiveAndEnabled && content && content.enabled && panel;
        public bool HasMoreText => page+1<pages.Count;
        public int TextPage => page;
        public int TextPageCount => pages.Count;
        public void Configure(Text label,GameObject surface){content=label;panel=surface;Hide();}
        public void ConfigureFont(Font font){dialogueFont=font;}
        public static IReadOnlyList<string> SplitCaption(string text,int limit=150)
        {
            var result=new List<string>();text=(text??string.Empty).Trim();limit=Mathf.Max(20,limit);
            while(text.Length>limit)
            {
                int cut=text.LastIndexOf(' ',limit);if(cut<limit/2)cut=limit;
                result.Add(text.Substring(0,cut).Trim());text=text.Substring(cut).TrimStart();
            }
            if(text.Length>0||result.Count==0)result.Add(text);return result;
        }
        public bool RevealText()
        {
            if (!voice.Reveal()) return false;
            UpdateVisibleText();
            return true;
        }

        public bool ContinueText()
        {
            if (!HasMoreText) return false;
            page++;
            PlayPage();
            Render();
            return true;
        }

        private void PlayPage()
        {
            if (Application.isPlaying) voice.Play(gameObject, shown.Speaker, pages[page], shown.VoiceTempo);
        }

        private void UpdateVisibleText()
        {
            visibleLength = voice.VisibleLength;
            DialogueVoicePlayer.SetVisibleText(content, pages[page], visibleLength);
        }
        public void Show(DialogueNode node,int selected=0,int revision=-1)
        {
            if(node==null){Hide();return;}EnsureLayout();
            bool newVisit=shown!=node||shownRevision!=revision;
            bool changed=newVisit||shownSelection!=selected||!panel.activeSelf;
            if(newVisit)
            {
                shown=node;shownRevision=revision;page=0;pages.Clear();
                pages.AddRange(SplitCaption(node.Text,105));
                PlayPage();
            }
            shownSelection=selected;
            if(hint)hint.gameObject.SetActive(false);panel.SetActive(true);if(changed)Render();
        }
        private void Render()
        {
            if(shown==null)return;
            speaker.text=(shown.Speaker ?? "").ToUpperInvariant();UpdateVisibleText();
            int start=shownSelection/4*4;
            for(int slot=0;slot<4;slot++)
            {
                int index=start+slot;indices[slot]=index;
                bool visible=!HasMoreText&&index<shown.Choices.Count;rows[slot].gameObject.SetActive(visible);
                if(!visible)continue;
                bool selected=index==shownSelection;
                answers[slot].text=(selected?"› ":"  ")+(slot+1)+". "+shown.Choices[index].Text;
                answers[slot].color=selected?new Color(.10f,.105f,.115f):new Color(.78f,.76f,.69f);
                strips[slot].color=selected?new Color(.77f,.74f,.65f,.98f):new Color(.055f,.065f,.08f,.95f);
            }
            footer.text=HasMoreText?$"{Bindings.Name(Bindings.MenuConfirm)} / Space / click — next   ·   "+(page+1)+" / "+pages.Count:
                $"{Bindings.MenuNavigation} / mouse — select   {Bindings.Name(Bindings.MenuConfirm)} / 1–4 — answer   {Bindings.Name(Bindings.Back)} — leave";
            if(!HasMoreText&&shown.Choices.Count>4)footer.text+="    "+(start+1)+"–"+Mathf.Min(start+4,shown.Choices.Count)+" / "+shown.Choices.Count;
        }
        public int ChoiceAt(Vector2 point, Camera camera)
        {
            if (!built || HasMoreText || !panel.activeInHierarchy || !TryPointerRay(point, camera, out var ray)) return -1;
            for (int i = 0; i < rows.Length; i++)
                if (rows[i].gameObject.activeInHierarchy && Contains(rows[i], ray)) return indices[i];
            return -1;
        }

        public bool CaptionAt(Vector2 point, Camera camera)
            => built && panel.activeInHierarchy && TryPointerRay(point, camera, out var ray) && Contains(caption, ray);

        public static bool TryViewportPoint(Vector2 point, UnityEngine.Rect displayRect, out Vector2 viewport)
        {
            viewport = default;
            if (displayRect.width <= 0 || displayRect.height <= 0 || !displayRect.Contains(point)) return false;
            viewport = (point - displayRect.min) / displayRect.size;
            return true;
        }

        private static bool TryPointerRay(Vector2 point, Camera camera, out Ray ray)
        {
            ray = default;
            if (!camera) return false;
            // Pointer coordinates come from the presented image, not from the low-resolution target.
            var displayRect = camera.targetTexture ? new UnityEngine.Rect(0, 0, Screen.width, Screen.height) : camera.pixelRect;
            if (camera.TryGetComponent<ReadablePixelCanvas>(out var canvas) && canvas.TryGetDisplayRect(out var presented))
                displayRect = presented;
            if (!TryViewportPoint(point, displayRect, out var viewport)) return false;
            ray = camera.ViewportPointToRay(viewport);
            return true;
        }

        private static bool Contains(RectTransform rect, Ray ray)
        {
            var plane = new Plane(rect.forward, rect.position);
            return plane.Raycast(ray, out float distance) && rect.rect.Contains(rect.InverseTransformPoint(ray.GetPoint(distance)));
        }

        public string Diagnostics=>"viewValid="+IsValid+" panelActive="+(panel&&panel.activeInHierarchy)+" textPage="+(page+1)+"/"+pages.Count;
        public void Face(Camera camera)
        {
            if(!panel||!camera)return;activeCamera=camera;EnsureLayout();
            const float distance=.8f;
            var rect=panel.GetComponent<RectTransform>();float aspect=Mathf.Max(.01f,camera.aspect);
            float layoutAspect=Mathf.Min(aspect,2.1f);
            rect.sizeDelta=new Vector2(1200,1200/layoutAspect);
            float width=2*distance*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)*layoutAspect;
            panel.transform.SetPositionAndRotation(camera.transform.position+camera.transform.forward*distance,camera.transform.rotation);
            panel.transform.localScale=Vector3.one*(width/1200);
        }
        private void EnsureLayout()
        {
            if(built||!content||!panel)return;
            var shader=Shader.Find("DarkFantasy/Dialogue/PixelPanel");
            if(!shader)throw new System.InvalidOperationException("Dialogue pixel panel shader missing");
            presentationMaterial=new Material(shader){name="Dialogue local parchment",hideFlags=HideFlags.HideAndDontSave};
            // A runtime NPC clone may contain a previous view's generated children; rebuild only our layout.
            content.transform.SetParent(panel.transform,false);
            for(int i=panel.transform.childCount-1;i>=0;i--)
            {var child=panel.transform.GetChild(i);if(child.name=="Caption parchment"||child.name=="Controls"||child.name.StartsWith("Choice ")){child.gameObject.SetActive(false);Destroy(child.gameObject);}}
            // Original authored panel remains the single canvas; replace its full-screen paper locally.
            foreach(var image in panel.GetComponentsInChildren<Image>(true))image.enabled=false;
            var font=dialogueFont?dialogueFont:content.font;
            var canvas=panel.GetComponent<Canvas>();if(canvas){canvas.overrideSorting=true;canvas.sortingOrder=100;}
            CreatePaper();
            caption=Rect("Caption parchment",panel.transform,new Vector2(.5f,1),new Vector2(1080,138),new Vector2(0,-24),new Vector2(.5f,1));
            var imageCaption=caption.gameObject.AddComponent<Image>();imageCaption.sprite=paperSprite;imageCaption.color=new Color32(218,208,182,255);imageCaption.material=presentationMaterial;
            content.transform.SetParent(caption,false);Layout(content.rectTransform,new Vector2(.5f,.5f),new Vector2(978,92),new Vector2(0,-11),new Vector2(.5f,.5f));
            Style(content,font,33,new Color32(29,26,24,255));content.alignment=TextAnchor.MiddleCenter;content.resizeTextForBestFit=true;content.resizeTextMinSize=28;content.resizeTextMaxSize=33;
            speaker=Label("Speaker",caption,font,22,new Vector2(960,26),new Vector2(0,-10),new Vector2(.5f,1));speaker.color=new Color32(83,70,59,255);
            for(int i=0;i<4;i++)
            {
                rows[i]=Rect("Choice "+(i+1),panel.transform,new Vector2(.5f,0),new Vector2(1060,54),new Vector2(0,48+(3-i)*58),new Vector2(.5f,0));
                strips[i]=rows[i].gameObject.AddComponent<Image>();strips[i].sprite=paperSprite;strips[i].material=presentationMaterial;
                answers[i]=Label("Answer",rows[i],font,28,new Vector2(990,48),Vector2.zero,new Vector2(.5f,.5f));answers[i].alignment=TextAnchor.MiddleLeft;
                answers[i].resizeTextForBestFit=true;answers[i].resizeTextMinSize=22;answers[i].resizeTextMaxSize=28;
            }
            var controls=Rect("Controls",panel.transform,new Vector2(.5f,0),new Vector2(1050,35),new Vector2(0,8),new Vector2(.5f,0));
            var controlsPaper=controls.gameObject.AddComponent<Image>();
            controlsPaper.sprite=paperSprite;controlsPaper.material=presentationMaterial;
            controlsPaper.color=new Color32(25,24,27,246);controlsPaper.raycastTarget=false;
            footer=Label("Controls text",controls,font,25,new Vector2(1005,34),Vector2.zero,new Vector2(.5f,.5f));
            footer.color=new Color32(235,228,208,255);
            built=true;
        }
        private void CreatePaper()
        {
            const int w=256,h=32;paperTexture=new Texture2D(w,h,TextureFormat.RGBA32,false){name="Authored torn parchment",filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            var colors=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                uint noise=unchecked((uint)(x*73856093^y*19349663));
                int endInset=(int)((noise>>5)%3), topInset=(x/9*7)%3, bottomInset=(x/7*11)%3;
                int rim=Mathf.Min(Mathf.Min(x-2-endInset,w-3-endInset-x),Mathf.Min(y-1-bottomInset,h-2-topInset-y));
                int crease=Mathf.Max(0,2-Mathf.Abs(x-(158+y/9)));
                int fleck=noise%19==0?19:noise%7==0?8:0;
                byte shade=(byte)(246-fleck-crease*6-(rim==0?42:rim==1?12:0));
                colors[y*w+x]=new Color32(shade,shade,shade,(byte)(rim<0?0:255));
            }
            paperTexture.SetPixels32(colors);paperTexture.Apply();paperSprite=Sprite.Create(paperTexture,new Rect(0,0,w,h),Vector2.one*.5f,100);paperSprite.hideFlags=HideFlags.HideAndDontSave;
        }
        private Text Label(string name,Transform parent,Font font,int size,Vector2 dimensions,Vector2 position,Vector2 anchor)
        {var rect=Rect(name,parent,anchor,dimensions,position,anchor);var text=rect.gameObject.AddComponent<Text>();Style(text,font,size,Color.white);text.alignment=TextAnchor.MiddleCenter;return text;}
        private void Style(Text text,Font font,int size,Color color){text.font=font;text.fontSize=size;text.color=color;text.supportRichText=false;text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;text.raycastTarget=false;text.material=presentationMaterial;}
        private static RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 size,Vector2 offset,Vector2 pivot){var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);var rect=go.GetComponent<RectTransform>();Layout(rect,anchor,size,offset,pivot);return rect;}
        private static void Layout(RectTransform rect,Vector2 anchor,Vector2 size,Vector2 offset,Vector2 pivot){rect.anchorMin=rect.anchorMax=anchor;rect.pivot=pivot;rect.sizeDelta=size;rect.anchoredPosition=offset;rect.localRotation=Quaternion.identity;rect.localScale=Vector3.one;}
        private void Awake(){hint=GetComponentInChildren<TextMesh>(true);hintWasActive=hint&&hint.gameObject.activeSelf;Hide();}
        public void Hide(){voice.Stop();if(panel)panel.SetActive(false);if(hint)hint.gameObject.SetActive(hintWasActive);shown=null;shownSelection=shownRevision=-1;}
        private void OnDisable() => voice.Stop();
        private void OnDestroy(){voice.Stop();if(presentationMaterial)Destroy(presentationMaterial);if(paperSprite)Destroy(paperSprite);if(paperTexture)Destroy(paperTexture);}
    }
}
