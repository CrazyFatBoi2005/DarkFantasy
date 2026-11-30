using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    /// <summary>Reusable prefab-backed overlay for map annotations and small gameplay status panels.</summary>
    public sealed class UiOverlaySurface : IDisposable
    {
        private sealed class Entry { public RectTransform Root; public Text Label; public Button Button; public bool Clicked; }
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly HashSet<string> used = new HashSet<string>();
        private readonly List<Button> keyboardControls = new List<Button>();
        private Canvas canvas;
        private CanvasScaler scaler;
        private RectTransform root;
        private readonly string name;
        private readonly int order;
        private float scale=1;
        private Vector2 topLeft;
        public UiOverlaySurface(string name, int order)
        {
            this.name=name;this.order=order;
        }
        private void Ensure()
        {
            if(canvas!=null){canvas.gameObject.SetActive(true);return;}
            MenuUi.EnsureEventSystem();
            canvas=MenuUi.Canvas(name,null,order);
            scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            root=UiLayout.At("Container",canvas.transform,"Safe area",Vector2.zero,Vector2.zero);
            PlaceRoot();
        }
        public void Begin(float scale, Vector2 topLeft = default)
        {
            used.Clear();
            keyboardControls.Clear();
            this.scale = Mathf.Max(.01f, scale);
            this.topLeft = topLeft;
            if (root != null) PlaceRoot();
        }
        private void PlaceRoot()
        {
            // TextGenerator rasterizes using the canvas scale. A scaled parent only resamples its finished glyphs.
            scaler.scaleFactor = canvas.scaleFactor = scale;
            root.anchoredPosition = new Vector2(Mathf.Round(topLeft.x), -Mathf.Round(topLeft.y)) / scale;
        }
        public void End()
        {
            foreach (var pair in entries)
                pair.Value.Root.gameObject.SetActive(used.Contains(pair.Key));
            if (used.Count == 0) Hide();
            if (keyboardControls.Count == 0) return;

            for (int i = 0; i < keyboardControls.Count; i++)
            {
                var previous = keyboardControls[(i + keyboardControls.Count - 1) % keyboardControls.Count];
                var next = keyboardControls[(i + 1) % keyboardControls.Count];
                keyboardControls[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previous, selectOnLeft = previous,
                    selectOnDown = next, selectOnRight = next
                };
            }

            var events = EventSystem.current;
            if (events != null && !WindowRouter.HasOpenWindows && !AdaptiveMainMenu.IsOpen
                && (events.currentSelectedGameObject == null || !events.currentSelectedGameObject.activeInHierarchy
                    || !events.currentSelectedGameObject.transform.IsChildOf(root)))
                events.SetSelectedGameObject(keyboardControls[0].gameObject);
        }

        public void Hide()
        {
            if (canvas == null) return;
            var events = EventSystem.current;
            var selection = events != null ? events.currentSelectedGameObject : null;
            if (selection != null && selection.transform.IsChildOf(root))
                events.SetSelectedGameObject(null);
            canvas.gameObject.SetActive(false);
        }

        public bool Button(string id, Rect rect, string text, bool selected = false)
        {
            bool clicked = Show(id, rect, text, "HudButton", selected);
            keyboardControls.Add(entries[id].Button);
            return clicked;
        }
        public void Label(string id, Rect rect, string text, string role="Hud", bool panel=true,
            TextAnchor? alignment=null, Color? color=null)
        {
            Show(id,rect,text,panel?"Panel":"Text/"+role,false,role);
            if(panel){entries[id].Label.rectTransform.offsetMin=new Vector2(8,2);entries[id].Label.rectTransform.offsetMax=new Vector2(-8,-2);}
            if(alignment.HasValue)entries[id].Label.alignment=alignment.Value;
            if(color.HasValue)entries[id].Label.color=color.Value;
        }
        public void Texture(string id,Rect rect,Texture texture,Color? tint=null,Rect? clip=null)
        {
            Rect visible=rect;
            if(clip.HasValue)
            {
                var c=clip.Value;
                visible=Rect.MinMaxRect(Mathf.Max(rect.xMin,c.xMin),Mathf.Max(rect.yMin,c.yMin),Mathf.Min(rect.xMax,c.xMax),Mathf.Min(rect.yMax,c.yMax));
                if(visible.width<=0||visible.height<=0)return;
            }
            Show(id,visible,string.Empty,"ModelViewport",false);
            var entry=entries[id];entry.Label.gameObject.SetActive(false);
            var image=entry.Root.GetComponent<RawImage>();image.texture=texture;image.color=tint??Color.white;
            image.uvRect=new Rect((visible.xMin-rect.xMin)/rect.width,1-(visible.yMax-rect.yMin)/rect.height,visible.width/rect.width,visible.height/rect.height);
        }
        public void Icon(string id,Rect rect,string source="Icon")
        {
            Show(id,rect,string.Empty,source,false);
            entries[id].Label.gameObject.SetActive(false);
        }
        public void Graphic(string id,Rect rect,Color color,float rotation=0)
        {
            Icon(id,rect);
            var widget=entries[id].Root;
            widget.GetComponent<Image>().color=color;
            widget.pivot=Vector2.one*.5f;widget.anchoredPosition+=new Vector2(rect.width*.5f,-rect.height*.5f);
            widget.localRotation=Quaternion.Euler(0,0,rotation);
        }
        public bool Hint(string id, Rect rect, string key, string action, bool keyboard = false)
        {
            bool clicked=Show(id,rect,action,"Inspection/Hint",false);
            var cap=UiPrefabLibrary.Require<UiKeycap>(entries[id].Root,"Key");cap.SetResolvedLabel(key);
            cap.GetComponent<LayoutElement>().preferredWidth=Mathf.Max(28,cap.GetComponentInChildren<Text>().preferredWidth+12);
            entries[id].Label.horizontalOverflow=HorizontalWrapMode.Overflow;
            if (keyboard) keyboardControls.Add(entries[id].Button);
            return clicked;
        }
        public static float HintWidth(string key, string action)
        {
            var layout = UiPrefabLibrary.Source<HorizontalLayoutGroup>("Inspection/Hint");
            var keyLabel = UiPrefabLibrary.Require<Text>(layout.transform, "Key/Label");
            var actionLabel = UiPrefabLibrary.Require<Text>(layout.transform, "Label");
            return layout.padding.horizontal + layout.spacing + Mathf.Max(28, TextWidth(keyLabel, key) + 12)
                + TextWidth(actionLabel, action);
        }

        internal static float TextWidth(Text source, string value)
        {
            var settings = source.GetGenerationSettings(Vector2.zero);
            return Mathf.Ceil(source.cachedTextGeneratorForLayout.GetPreferredWidth(value, settings) / source.pixelsPerUnit);
        }

        private bool Show(string id, Rect rect, string value, string source, bool selected, string role="Hud")
        {
            Ensure();
            if(!entries.TryGetValue(id,out var entry))
            {
                var widget=UiPrefabLibrary.Instantiate(source,root);widget.name=id;
                entry=new Entry{Root=widget};entries.Add(id,entry);
                var button=entry.Button=widget.GetComponent<Button>();
                if(button!=null)
                {
                    entry.Label=UiPrefabLibrary.Require<Text>(widget,"Label");
                    var saved=entry;button.onClick.AddListener(()=>saved.Clicked=true);
                    button.navigation=new Navigation{mode=Navigation.Mode.None};
                }
                else if(widget.TryGetComponent<Text>(out var text))entry.Label=text;
                else
                {
                    entry.Label=UiPrefabLibrary.Instantiate("Text/"+role,widget).GetComponent<Text>();
                    UiLayout.Stretch(entry.Label.rectTransform);entry.Label.rectTransform.offsetMin=new Vector2(8,4);entry.Label.rectTransform.offsetMax=new Vector2(-8,-4);
                }
            }
            used.Add(id);entry.Root.gameObject.SetActive(true);
            entry.Root.SetAsLastSibling();
            entry.Root.anchorMin=entry.Root.anchorMax=entry.Root.pivot=new Vector2(0,1);
            entry.Root.anchoredPosition=new Vector2(rect.x,-rect.y);entry.Root.sizeDelta=rect.size;
            entry.Label.text=value??string.Empty;
            var states=entry.Root.GetComponent<UiWidgetStates>();if(states!=null)states.Apply(selected?UiWidgetState.Selected:UiWidgetState.Normal);
            bool clicked=entry.Clicked;entry.Clicked=false;return clicked;
        }
        public void Dispose() { if(canvas!=null){if(Application.isPlaying)UnityEngine.Object.Destroy(canvas.gameObject);else UnityEngine.Object.DestroyImmediate(canvas.gameObject);}entries.Clear(); }
    }
}
