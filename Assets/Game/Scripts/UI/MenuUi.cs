using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace DarkFantasy.UI
{
    public static class MenuUi
    {
        public static readonly Color Ivory = new Color(0.788f, 0.749f, 0.639f);
        public static readonly Color Muted = new Color(0.48f, 0.45f, 0.37f);
        public static readonly Color Gold = new Color(0.87f, 0.65f, 0.31f);
        public static readonly Color Background = new Color(0.0392f, 0.0314f, 0.0275f);
        public static readonly Color Green = new Color(0.62f, 0.82f, 0.36f);
        static Font font;
        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = Resources.Load<Font>("Fonts/DepartureMono-Regular");
                    UnityEngine.Font.textureRebuilt -= PixelFontTexture;
                    UnityEngine.Font.textureRebuilt += PixelFontTexture;
                }
                if (font == null) throw new System.InvalidOperationException("Departure Mono font asset is missing.");
                PixelFontTexture(font);
                return font;
            }
        }

        static void PixelFontTexture(Font rebuilt)
        {
            if (rebuilt == font && rebuilt != null && rebuilt.material != null && rebuilt.material.mainTexture != null)
                rebuilt.material.mainTexture.filterMode = FilterMode.Point;
        }

        public static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
            => UiLayout.At("Container", parent, name, size, position);

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        public static Canvas Canvas(string name, Transform parent, int order)
        {
            var canvas = UiPrefabLibrary.Instantiate("Canvas", parent).GetComponent<Canvas>();
            canvas.name = name; canvas.sortingOrder = order; canvas.pixelPerfect = true;
            return canvas;
        }

        public static void EnsureEventSystem()
        {
            var events = EventSystem.current;
            var module = events != null
                ? events.GetComponent<InputSystemUIInputModule>()
                : new GameObject("Menu EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule)).GetComponent<InputSystemUIInputModule>();
            if (module == null) return;
            ConfigureNavigation(module.move?.action);
            ConfigureSubmit(module.submit?.action);
        }

        private static void ConfigureNavigation(InputAction move)
        {
            if(move==null)return;
            const string configured="Configured menu navigation";
            bool remapped=ControlBindings.MenuPrevious!=Key.UpArrow||ControlBindings.MenuNext!=Key.DownArrow;
            int custom=-1;
            for(int i=0;i<move.bindings.Count;i++)
                if(move.bindings[i].isComposite&&move.bindings[i].name==configured){custom=i;break;}
            if(!remapped&&custom<0)return;
            bool enabled=move.enabled;if(enabled)move.Disable();
            try
            {
                if(custom<0)
                {
                    custom=move.bindings.Count;
                    move.AddCompositeBinding("2DVector").With("Up","<Keyboard>/"+ControlBindings.MenuPrevious)
                        .With("Down","<Keyboard>/"+ControlBindings.MenuNext);
                    move.ChangeBinding(custom).WithName(configured);
                }
                bool inCustom=false;
                for(int i=0;i<move.bindings.Count;i++)
                {
                    var binding=move.bindings[i];
                    if(binding.isComposite){inCustom=i==custom;continue;}
                    if(inCustom&&binding.isPartOfComposite)
                    {
                        move.ApplyBindingOverride(i,"<Keyboard>/"+(string.Equals(binding.name,"Up",System.StringComparison.OrdinalIgnoreCase)?ControlBindings.MenuPrevious:ControlBindings.MenuNext));
                        continue;
                    }
                    if(!binding.path.StartsWith("<Keyboard>/",System.StringComparison.OrdinalIgnoreCase))continue;
                    bool vertical=string.Equals(binding.name,"up",System.StringComparison.OrdinalIgnoreCase)
                        ||string.Equals(binding.name,"down",System.StringComparison.OrdinalIgnoreCase);
                    if(!vertical)continue;
                    if(remapped)move.ApplyBindingOverride(i,string.Empty);else move.RemoveBindingOverride(i);
                }
            }
            finally{if(enabled)move.Enable();}
        }

        private static void ConfigureSubmit(InputAction submit)
        {
            if(submit==null)return;
            bool enabled=submit.enabled;if(enabled)submit.Disable();
            try
            {
                string desired="<Keyboard>/"+ControlBindings.MenuConfirm;
                bool found=false;
                for(int i=0;i<submit.bindings.Count;i++)
                {
                    var binding=submit.bindings[i];
                    if(binding.path=="*/{Submit}")
                    {
                        // The wildcard includes Enter. Keep controller Submit while replacing the keyboard key.
                        if(ControlBindings.MenuConfirm==Key.Enter)submit.RemoveBindingOverride(i);
                        else submit.ApplyBindingOverride(i,"<Gamepad>/{Submit}");
                    }
                    else if(binding.path.StartsWith("<Keyboard>/",System.StringComparison.OrdinalIgnoreCase))
                    {
                        bool selected=string.Equals(binding.path,desired,System.StringComparison.OrdinalIgnoreCase);
                        found|=selected;
                        if(selected)submit.RemoveBindingOverride(i);else submit.ApplyBindingOverride(i,string.Empty);
                    }
                }
                if(!found)submit.AddBinding(desired);
            }
            finally{if(enabled)submit.Enable();}
        }

        public static Image Panel(Transform parent, string name, Vector2 size, Vector2 position, Color color)
        {
            // Solid fills and rules carry their own tint; the nine-slice already contains its panel colours.
            var image = UiLayout.At<Image>("Icon", parent, name, size, position);
            image.color = color;
            return image;
        }

        public static Text Label(Transform parent, string name, string value, int fontSize,
            Vector2 size, Vector2 position, Color? color = null)
        {
            var text = UiLayout.Text("Terminal" + fontSize, parent, name, value, size, position);
            if (color.HasValue) text.color = color.Value;
            return text;
        }

        public static Button Button(Transform parent, string name, string value, float y, UnityAction action)
            => Button(parent, name, value, y, action, UiCue.Confirm);

        internal static Button Button(Transform parent, string name, string value, float y, UnityAction action, UiCue? cue)
        {
            var button = UiLayout.At<Button>("TerminalButton", parent, name, new Vector2(1320, 44), new Vector2(0, y));
            var label = UiPrefabLibrary.Require<Text>(button.transform, "Label");
            label.text = value; label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(16, 0); label.rectTransform.offsetMax = new Vector2(-16, 0);
            button.onClick.AddListener(() =>
            {
                if (cue.HasValue) UiAudio.Play(cue.Value, .24f);
                action?.Invoke();
            });
            return button;
        }

        public static InputField Input(Transform parent, string name, string initial, float y, UnityAction<string> changed, string caption = null)
        {
            Label(parent, name + " label", (caption ?? name).ToUpperInvariant(), 22, new Vector2(900, 28), new Vector2(0, y), Muted);
            var input = UiLayout.At<InputField>("TerminalInput", parent, name, new Vector2(900, 36), new Vector2(0, y - 30));
            input.text = initial;
            input.onValueChanged.AddListener(changed);
            string committed = input.text;
            input.onEndEdit.AddListener(text =>
            {
                if (input.wasCanceled || text == committed) return;
                committed = text;
                UiAudio.Play(UiCue.Adjust, .18f);
            });
            return input;
        }
    }
}
