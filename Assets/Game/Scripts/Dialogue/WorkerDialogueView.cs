using Bindings = DarkFantasy.UI.ControlBindings;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DarkFantasy.UI;
namespace DarkFantasy.Dialogue
{
    /// <summary>Standalone worker dialogue using the shared screen-space presentation.</summary>
    [DefaultExecutionOrder(11000)]
    public sealed class WorkerDialogueView : MonoBehaviour
    {
        [SerializeField] private Text content;
        [SerializeField] private GameObject panel;
        [SerializeField] private Font dialogueFont;
        private Canvas dialogueCanvas;
        private TextMesh hint;
        private bool hintWasActive;
        private DialogueNode shown;
        private int shownSelection=-1, shownRevision=-1, page;
        private readonly DialogueVoicePlayer voice = new DialogueVoicePlayer();
        private int visibleLength = int.MaxValue;
        private readonly List<string> pages=new List<string>();
        private readonly RectTransform[] rows=new RectTransform[4];
        private readonly Text[] answers=new Text[4];
        private readonly int[] indices=new int[4];
        private RectTransform caption, answerViewport;
        private UiChoiceViewport answerScroll;
        private Text footer,speaker;
        private bool built;
        private void LateUpdate()
        {
            if (!dialogueCanvas || !dialogueCanvas.gameObject.activeInHierarchy) return;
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
            if (!built) return;
            bool newVisit=shown!=node||shownRevision!=revision;
            bool changed=newVisit||shownSelection!=selected||!dialogueCanvas.gameObject.activeSelf;
            if(newVisit)
            {
                shown=node;shownRevision=revision;page=0;pages.Clear();
                pages.AddRange(SplitCaption(node.Text,150));
                PlayPage();
            }
            shownSelection=selected;
            if(hint)hint.gameObject.SetActive(false);dialogueCanvas.gameObject.SetActive(true);if(changed)Render();
        }
        private void Render()
        {
            if(shown==null)return;
            speaker.text=(shown.Speaker ?? "").ToUpperInvariant();
            speaker.gameObject.SetActive(speaker.text.Length > 0);
            UpdateVisibleText();
            int start=shownSelection/4*4;
            answerViewport.gameObject.SetActive(!HasMoreText && start < shown.Choices.Count);
            for(int slot=0;slot<4;slot++)
            {
                int index=start+slot;indices[slot]=index;
                bool visible=!HasMoreText&&index<shown.Choices.Count;rows[slot].gameObject.SetActive(visible);
                if(!visible)continue;
                bool selected=index==shownSelection;
                answers[slot].text=(selected?"› ":"  ")+(slot+1)+". "+shown.Choices[index].Text;
                rows[slot].GetComponent<UiWidgetStates>().Apply(selected?UiWidgetState.Selected:UiWidgetState.Normal);
                if (selected) answerScroll.Show(rows[slot]);
            }
            footer.text=HasMoreText?$"{Bindings.Name(Bindings.MenuConfirm)} · next   "+(page+1)+" / "+pages.Count:
                $"{Bindings.MenuNavigation} / mouse — select   {Bindings.Name(Bindings.MenuConfirm)} / 1–4 — answer   {Bindings.Name(Bindings.Back)} — leave";
            if(!HasMoreText&&shown.Choices.Count>4)footer.text+="    "+(start+1)+"–"+Mathf.Min(start+4,shown.Choices.Count)+" / "+shown.Choices.Count;
        }
        public int ChoiceAt(Vector2 point, Camera camera)
        {
            if (!camera || !built || HasMoreText || !DialogueUi.Hit(answerViewport, point)) return -1;
            for (int i = 0; i < rows.Length; i++)
                if (DialogueUi.Hit(rows[i], point)) return indices[i];
            return -1;
        }

        public bool CaptionAt(Vector2 point, Camera camera)
            => camera && built && DialogueUi.Hit(caption, point);

        public static bool TryViewportPoint(Vector2 point, UnityEngine.Rect displayRect, out Vector2 viewport)
        {
            viewport = default;
            if (displayRect.width <= 0 || displayRect.height <= 0 || !displayRect.Contains(point)) return false;
            viewport = (point - displayRect.min) / displayRect.size;
            return true;
        }

        public string Diagnostics => "viewValid=" + IsValid + " panelActive="
            + (dialogueCanvas && dialogueCanvas.gameObject.activeInHierarchy) + " textPage=" + (page + 1) + "/" + pages.Count;

        public void Face(Camera camera)
        {
            if (camera) EnsureLayout();
        }

        private void EnsureLayout()
        {
            if (built || !content || !panel) return;
            // Keep the authored canvas dormant. The shared overlay applies the same pixel scale as group dialogue.
            panel.SetActive(false);
            dialogueCanvas = DialogueUi.MakeCanvas(null, "Worker dialogue canvas", 210);
            dialogueCanvas.gameObject.SetActive(false);
            var surface = UiPrefabLibrary.Instantiate("Dialogue/Panel", dialogueCanvas.transform);
            surface.name = "Dialogue surface";
            caption = DialogueUi.InlineCaption(surface);
            speaker = UiPrefabLibrary.Require<Text>(caption, "Content/Speaker");
            content = UiPrefabLibrary.Require<Text>(caption, "Content/Text");
            answerViewport = UiPrefabLibrary.Instantiate("Dialogue/ChoiceViewport", surface);
            answerScroll = answerViewport.GetComponent<UiChoiceViewport>();
            var choiceContent = answerViewport.GetComponent<ScrollRect>().content;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = UiPrefabLibrary.Instantiate("Dialogue/ChoiceRow", choiceContent);
                rows[i].name = "Choice " + (i + 1);
                answers[i] = UiPrefabLibrary.Require<Text>(rows[i], "Text");
                UiPrefabLibrary.Require<Text>(rows[i], "Voters").gameObject.SetActive(false);
                UiPrefabLibrary.Require<Image>(rows[i], "Bar").color = Color.clear;
            }
            footer = UiPrefabLibrary.Instantiate("Text/Meta", surface).GetComponent<Text>();
            footer.alignment = TextAnchor.MiddleLeft;
            built=true;
        }
        private void Awake(){hint=GetComponentInChildren<TextMesh>(true);hintWasActive=hint&&hint.gameObject.activeSelf;Hide();}
        public void Hide()
        {
            voice.Stop();
            if (dialogueCanvas) dialogueCanvas.gameObject.SetActive(false);
            if (panel) panel.SetActive(false);
            if (hint) hint.gameObject.SetActive(hintWasActive);
            shown = null;
            shownSelection = shownRevision = -1;
        }

        private void OnDisable() => Hide();

        private void OnDestroy()
        {
            voice.Stop();
            if (dialogueCanvas) Destroy(dialogueCanvas.gameObject);
        }
    }
}
