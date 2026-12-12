using System;
using System.IO;
using DarkFantasy.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Creates the shared source assets through Unity, including actual nested prefab instances.</summary>
    public static class UiPrefabLibraryBuilder
    {
        private const string Folder = "Assets/Game/Resources/UI/Library";
        private static readonly Color Bone = new Color32(241, 230, 204, 255);
        private static readonly Color Ash = new Color32(189, 186, 169, 255);
        private static readonly Color Ember = new Color32(219, 168, 97, 255);
        private static Font mono, body, serif;
        private static Sprite panel, keycap, hand;
        private static int saved;

        [MenuItem("Dark Fantasy/UI/Build Shared Prefab Library")]
        public static void Build()
        {
            EquipmentClothArt.Ensure();
            saved = 0;
            mono = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Art/Fonts/Resources/Fonts/DepartureMono-Regular.otf");
            body = mono;
            serif = AssetDatabase.LoadAssetAtPath<Font>("Assets/Game/Art/Fonts/Resources/Fonts/PTSerif-Equipment.ttf");
            if (mono == null || body == null || serif == null) throw new InvalidOperationException("Load the bundled fonts before building UI.");
            var hud = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/UI/AshenEquipment/GameplayHud.prefab");
            var source = hud != null ? hud.GetComponent<GameplayHudView>() : null;
            if (source == null) throw new InvalidOperationException("The canonical GameplayHud prefab is missing.");
            var fields = new SerializedObject(source);
            panel = (Sprite)fields.FindProperty("panel").objectReferenceValue;
            keycap = (Sprite)fields.FindProperty("keycap").objectReferenceValue;
            hand = (Sprite)fields.FindProperty("hand").objectReferenceValue;
            if (panel == null || keycap == null || hand == null) throw new InvalidOperationException("GameplayHud art is incomplete.");

            Save("Container", Rect("Container"));
            var list = Rect("List");
            var listLayout = list.AddComponent<VerticalLayoutGroup>();
            listLayout.spacing = 6; listLayout.childControlWidth = listLayout.childControlHeight = true;
            listLayout.childForceExpandWidth = true; listLayout.childForceExpandHeight = false;
            Save("List", list);
            var dialoguePanel = Nested("List", null, "Dialogue panel");
            var dialogueRect = dialoguePanel.GetComponent<RectTransform>();
            dialogueRect.anchorMin = dialogueRect.anchorMax = dialogueRect.pivot = new Vector2(.5f, 0);
            dialogueRect.sizeDelta = new Vector2(1180, 100); dialogueRect.anchoredPosition = new Vector2(0, 24);
            dialoguePanel.GetComponent<VerticalLayoutGroup>().spacing = 8;
            dialoguePanel.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Save("Dialogue/Panel", dialoguePanel);
            var canvas = Rect("Canvas");
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            canvas.AddComponent<GraphicRaycaster>();
            Save("Canvas", canvas);
            var displayCanvas=Nested("Canvas",null,"Display canvas");
            displayCanvas.GetComponent<GraphicRaycaster>().enabled=false;
            Save("DisplayCanvas",displayCanvas);
            Save("Panel", MakeImage("Panel", panel, Color.white));
            Save("Icon", MakeImage("Icon", null, Bone));
            var raw = Rect("Model viewport"); raw.AddComponent<RawImage>().raycastTarget = false; Save("ModelViewport", raw);

            var sectionSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/UI/AshenEquipment/AshenPanel.prefab");
            if (sectionSource == null) throw new InvalidOperationException("The canonical AshenPanel prefab is missing.");
            Save("Section", (GameObject)PrefabUtility.InstantiatePrefab(sectionSource));

            TextPrefab("Text/Body", body, 22, Bone);
            TextPrefab("Text/Meta", body, 18, Ash);
            TextPrefab("Text/Heading", mono, 26, Ember);
            TextPrefab("Text/Dialogue", body, 30, Bone);
            TextPrefab("Text/Answer", body, 26, Bone);
            TextPrefab("Text/Speaker", body, 22, Ember);
            TextPrefab("Text/Hud", mono, 14, Bone);
            TextPrefab("Text/HudMeta", mono, 10, Ash);
            TextPrefab("Text/Equipment", serif, 16, Bone);
            TextPrefab("Text/Terminal", mono, 22, Bone, true);
            TextPrefab("Text/Prompt",body,22,Bone,false,TextAnchor.MiddleCenter);
            foreach (int size in new[] { 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 38, 40, 42, 44, 46, 48, 52, 56, 60, 64, 72, 80 })
            {
                TextVariant("Terminal", size);
                TextVariant("Body", size);
                TextVariant("Equipment", size);
                TextVariant("Hud", size);
            }
            var frame = Rect("Equipment frame"); frame.AddComponent<EquipmentFrameGraphic>().Configure(AshenUi.Rule, 1, 7, true); Save("EquipmentFrame", frame);
            var cloth = MakeImage("Equipment cloth", Resources.Load<Sprite>("UI/Cloth/Backing"), Color.white);
            var clothSprite = cloth.GetComponent<Image>().sprite;
            if (clothSprite != null) cloth.GetComponent<Image>().pixelsPerUnitMultiplier = Mathf.Max(clothSprite.border.x, clothSprite.border.y) / 12f;
            Save("EquipmentCloth", cloth);
            var controlArt = Rect("Control icon"); controlArt.AddComponent<ControlHintArt>().raycastTarget = false; Save("ControlIcon", controlArt);
            var shadow = Rect("Portrait shadow"); shadow.AddComponent<EquipmentGroundShadowGraphic>(); Save("EquipmentShadow", shadow);
            var vignette = Rect("Location vignette"); vignette.AddComponent<EquipmentBackdropGraphic>(); Save("EquipmentBackdrop", vignette);
            var worldLabel = new GameObject("World hint text"); worldLabel.AddComponent<TMPro.TextMeshPro>();
            Save("WorldHintText", worldLabel);
            var worldCaps = new GameObject("World keycaps", typeof(MeshFilter), typeof(MeshRenderer)); Save("WorldKeycaps", worldCaps);

            ButtonPrefab("Button", false);
            ButtonPrefab("TerminalButton", true);
            var equipmentButton = Nested("Button", null, "Equipment button");
            var equipmentLabel = equipmentButton.transform.Find("Label").GetComponent<Text>();
            SetFont(equipmentLabel,serif,10);
            equipmentLabel.alignment = TextAnchor.MiddleLeft;
            var equipmentState = new SerializedObject(equipmentButton.GetComponent<UiWidgetStates>());
            equipmentState.FindProperty("primary").objectReferenceValue = equipmentLabel; equipmentState.ApplyModifiedPropertiesWithoutUndo();
            equipmentState.FindProperty("normalFill").colorValue=new Color(.035f,.032f,.030f,.48f);
            equipmentState.FindProperty("selectedFill").colorValue=new Color(.072f,.063f,.050f,.96f);
            equipmentState.FindProperty("primaryInk").colorValue=new Color(.82f,.79f,.70f);
            equipmentState.FindProperty("accentInk").colorValue=new Color(.82f,.79f,.70f);
            equipmentState.ApplyModifiedPropertiesWithoutUndo();
            Save("EquipmentButton", equipmentButton);
            var hudButton = Nested("Button", null, "HUD button");
            var hudLabel = hudButton.transform.Find("Label").GetComponent<Text>();SetFont(hudLabel,mono,14);hudLabel.alignment = TextAnchor.MiddleCenter;
            var hudState = new SerializedObject(hudButton.GetComponent<UiWidgetStates>());
            hudState.FindProperty("primary").objectReferenceValue = hudLabel; hudState.ApplyModifiedPropertiesWithoutUndo();
            Save("HudButton", hudButton);
            BuildInput();
            BuildSlider();
            var key = MakeImage("Keycap", keycap, Color.white);
            key.GetComponent<RectTransform>().sizeDelta = new Vector2(24, 18);
            var keyLabel = Nested("Text/HudMeta", key.transform, "Label").GetComponent<Text>();
            keyLabel.alignment = TextAnchor.MiddleCenter; keyLabel.color = Bone;
            var binding = key.AddComponent<UiKeycap>();
            var keyFields = new SerializedObject(binding); keyFields.FindProperty("label").objectReferenceValue = keyLabel; keyFields.ApplyModifiedPropertiesWithoutUndo();
            Save("Keycap", key);
            BuildInspectionHint();
            var palm = MakeImage("Pickup palm", hand, Bone); palm.GetComponent<Image>().preserveAspect = true; Save("PickupPalm", palm);
            BuildCaption();
            var observer=Nested("Dialogue/Caption",null,"Observer caption");
            observer.GetComponent<RectTransform>().sizeDelta=new Vector2(420,40);
            observer.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var observerContent=observer.transform.Find("Content").GetComponent<VerticalLayoutGroup>();observerContent.padding=new RectOffset(18,18,9,12);observerContent.spacing=2;
            observer.transform.Find("Content/Speaker").GetComponent<Text>().fontSize=20;
            observer.transform.Find("Content/Text").GetComponent<Text>().fontSize=24;
            Save("Dialogue/ObserverCaption",observer);
            BuildNoticeAndPrompt();
            BuildSubtitle();
            BuildChoice();
            BuildFooter();
            BuildWheel();
            var choiceViewport=Nested("ScrollRegion",null,"Answer viewport");
            choiceViewport.AddComponent<UiChoiceViewport>();
            var choiceContent=Nested("ScrollContent",choiceViewport.GetComponent<ScrollRect>().viewport,"Content");
            choiceViewport.GetComponent<ScrollRect>().content=choiceContent.GetComponent<RectTransform>();
            Save("Dialogue/ChoiceViewport",choiceViewport);
            BuildShop();
            BuildSessions();
            UiApprovedVisualStyle.Apply();
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Shared UI library saved " + saved + " prefabs. GameplayHud and AshenPanel remain the art sources.");
        }

        private static void BuildNoticeAndPrompt()
        {
            var notice=Nested("Panel",null,"Dialogue notice");
            var rect=notice.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,1);rect.anchoredPosition=new Vector2(0,-36);rect.sizeDelta=new Vector2(760,110);
            var text=Nested("Text/Body26",notice.transform,"Text").GetComponent<Text>();
            text.alignment=TextAnchor.MiddleCenter;text.rectTransform.offsetMin=new Vector2(28,14);text.rectTransform.offsetMax=new Vector2(-28,-14);
            text.resizeTextForBestFit=true;text.resizeTextMinSize=18;text.resizeTextMaxSize=26;Save("Dialogue/Notice",notice);
            BuildDialoguePrompt();
        }

        private static void BuildDialoguePrompt()
        {
            var prompt=Nested("Panel",null,"Dialogue prompt");var promptRect=prompt.GetComponent<RectTransform>();
            promptRect.anchorMin=promptRect.anchorMax=promptRect.pivot=new Vector2(.5f,0);promptRect.anchoredPosition=new Vector2(0,120);promptRect.sizeDelta=new Vector2(420,52);
            var label=Nested("Text/Body26",prompt.transform,"Text").GetComponent<Text>();label.alignment=TextAnchor.MiddleCenter;
            label.rectTransform.offsetMin=new Vector2(12,7);label.rectTransform.offsetMax=new Vector2(-12,-7);Save("Dialogue/Prompt",prompt);
        }

        private static void BuildSubtitle()
        {
            var root=Nested("Panel",null,"Dialogue subtitle");
            var rect=root.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,0);rect.anchoredPosition=new Vector2(0,96);
            var frame=Nested("EquipmentFrame",root.transform,"Frame");
            var speaker=Nested("Text/Body17",root.transform,"Speaker").GetComponent<Text>();speaker.color=AshenUi.Speaker;speaker.alignment=TextAnchor.UpperCenter;
            var bodyText=Nested("Text/Body27",root.transform,"Text").GetComponent<Text>();bodyText.alignment=TextAnchor.UpperCenter;bodyText.lineSpacing=1.05f;
            foreach(var label in new[]{speaker,bodyText}){var r=label.rectTransform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(.5f,1);}
            var shadow=bodyText.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.6f);shadow.effectDistance=new Vector2(1,-1);
            Save("Dialogue/Subtitle",root);
        }

        private static void BuildShopBackdrop()
        {
            string texturePath = Folder + "/Art/OrbGlass.png";
            var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Missing approved orb glass texture.");
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
                || importer.filterMode != FilterMode.Point || importer.mipmapEnabled
                || importer.textureCompression != TextureImporterCompression.Uncompressed
                || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.filterMode = FilterMode.Point;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.SaveAndReimport();
            }

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(texturePath);
            var backdrop = MakeImage("Orb glass", sprite, Color.white);
            backdrop.GetComponent<Image>().type = Image.Type.Simple;
            var fitter = backdrop.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
            Save("Shop/Backdrop", backdrop);
        }

        private static void BuildShop()
        {
            BuildShopBackdrop();
            var amount=Nested("Container",null,"Currency amount");
            var amountLayout=amount.AddComponent<HorizontalLayoutGroup>();amountLayout.spacing=8;amountLayout.childAlignment=TextAnchor.MiddleCenter;
            amountLayout.childControlWidth=amountLayout.childControlHeight=true;amountLayout.childForceExpandWidth=amountLayout.childForceExpandHeight=false;
            var crystal=Nested("Icon",amount.transform,"Currency");crystal.GetComponent<Image>().color=new Color32(166,199,223,255);
            crystal.transform.localRotation=Quaternion.Euler(0,0,45);var crystalSize=crystal.AddComponent<LayoutElement>();crystalSize.preferredWidth=crystalSize.preferredHeight=8;
            var amountText=Nested("Text/Body18",amount.transform,"Value").GetComponent<Text>();amountText.horizontalOverflow=HorizontalWrapMode.Overflow;amountText.alignment=TextAnchor.MiddleCenter;
            Save("Shop/Amount",amount);
            var action=Nested("Button",null,"Orb action");
            var actionState=new SerializedObject(action.GetComponent<UiWidgetStates>());
            actionState.FindProperty("normalFill").colorValue=new Color(.18f,.07f,.28f,.65f);
            actionState.FindProperty("focusedFill").colorValue=new Color(.24f,.13f,.38f,.85f);
            actionState.FindProperty("selectedFill").colorValue=new Color(.24f,.13f,.38f,.85f);
            actionState.FindProperty("primaryInk").colorValue=new Color32(196,217,234,255);actionState.ApplyModifiedPropertiesWithoutUndo();
            Save("Shop/ActionButton",action);
            var card=Nested("Button",null,"Offer card");
            card.GetComponent<RectTransform>().sizeDelta=new Vector2(180,250);
            card.GetComponent<Image>().color=Color.clear;
            var thumb=Nested("Icon",card.transform,"Thumbnail");Place(thumb,4,0,172,172);thumb.GetComponent<Image>().preserveAspect=true;
            var name=card.transform.Find("Label").gameObject;name.name="Name";SetFont(name.GetComponent<Text>(),body,18);Place(name,4,176,172,48);name.GetComponent<Text>().alignment=TextAnchor.MiddleCenter;
            var price=Nested("Shop/Amount",card.transform,"Price");Place(price,4,226,172,26);
            var state=new SerializedObject(card.GetComponent<UiWidgetStates>());
            state.FindProperty("primary").objectReferenceValue=name.GetComponent<Text>();
            state.FindProperty("secondary").objectReferenceValue=price.transform.Find("Value").GetComponent<Text>();
            state.FindProperty("normalFill").colorValue=Color.clear;
            state.FindProperty("focusedFill").colorValue=new Color(.18f,.1f,.26f,.55f);
            state.FindProperty("selectedFill").colorValue=new Color(.18f,.1f,.26f,.55f);
            state.ApplyModifiedPropertiesWithoutUndo();Save("Shop/OfferCard",card);
            var window=Nested("Container",null,"Orb shop");
            Place(window,120,80,1360,740);window.AddComponent<UiShopStyle>();
            var title=Nested("Text/Terminal40",window.transform,"Title");Place(title,0,0,1360,60);title.GetComponent<Text>().alignment=TextAnchor.MiddleCenter;title.GetComponent<Text>().color=new Color32(197,223,241,255);
            var balance=Nested("Shop/Amount",window.transform,"Balance");Place(balance,760,72,580,32);balance.GetComponent<HorizontalLayoutGroup>().childAlignment=TextAnchor.MiddleRight;
            for(int i=0;i<7;i++){var offer=Nested("Shop/OfferCard",window.transform,"Offer "+i);Place(offer,i*194,110,180,250);}
            var model=Nested("ModelViewport",window.transform,"Model");Place(model,4,110,172,172);
            var slot=Nested("Text/Meta",window.transform,"Slot");Place(slot,0,394,800,28);
            var item=Nested("Text/Body30",window.transform,"Item");Place(item,0,428,800,45);
            var effects=Nested("Text/Body22",window.transform,"Effects");Place(effects,0,486,880,110);
            var status=Nested("Text/Meta",window.transform,"Status");Place(status,0,602,820,48);
            var hint=Nested("Text/Body16",window.transform,"Model hint");Place(hint,0,658,880,30);
            var buy=Nested("Shop/ActionButton",window.transform,"Buy");Place(buy,970,570,370,52);
            var message=Nested("Text/Meta",window.transform,"Receipt");Place(message,950,630,390,60);message.GetComponent<Text>().alignment=TextAnchor.UpperRight;
            var leave=Nested("Shop/ActionButton",window.transform,"Leave");Place(leave,1100,700,240,42);
            Save("Shop/Window",window);
            var modal=Nested("Container",null,"Purchase confirmation");
            var dim=Nested("Icon",modal.transform,"Dim");dim.GetComponent<Image>().color=new Color(0,0,0,.8f);dim.GetComponent<Image>().raycastTarget=true;
            var panel=Nested("Panel",modal.transform,"Panel");Center(panel,760,400);
            var heading=Nested("Text/Heading",panel.transform,"Title");Place(heading,28,22,704,42);
            var icon=Nested("Icon",panel.transform,"Thumbnail");Place(icon,28,82,150,150);icon.GetComponent<Image>().preserveAspect=true;
            var itemName=Nested("Text/Body30",panel.transform,"Item");Place(itemName,208,82,524,84);
            var terms=Nested("Text/Body22",panel.transform,"Terms");Place(terms,208,182,524,100);
            var confirm=Nested("Shop/ActionButton",panel.transform,"Confirm");Place(confirm,28,318,340,52);
            var cancel=Nested("Button",panel.transform,"Cancel");Place(cancel,392,318,340,52);
            Save("Shop/Confirmation",modal);
        }

        private static void BuildSlider()
        {
            var root = Nested("Container", null, "Volume slider"); root.GetComponent<RectTransform>().sizeDelta = new Vector2(440, 32);
            var hitArea=root.AddComponent<Image>();hitArea.color=Color.clear;hitArea.raycastTarget=true;
            var track = Nested("Icon", root.transform, "Track");
            track.GetComponent<Image>().color=new Color(.38f,.35f,.29f,.9f);
            var trackRect=track.GetComponent<RectTransform>();trackRect.anchorMin=new Vector2(0,.4f);trackRect.anchorMax=new Vector2(1,.6f);
            trackRect.offsetMin=trackRect.offsetMax=Vector2.zero;
            track.GetComponent<Image>().raycastTarget=true;
            var area=Nested("Container",root.transform,"Handle area");
            var areaRect=area.GetComponent<RectTransform>();
            UiLayout.Stretch(areaRect);areaRect.offsetMin=new Vector2(7,0);areaRect.offsetMax=new Vector2(-7,0);
            var handle=Nested("Icon",area.transform,"Handle");handle.GetComponent<Image>().color=Ember;handle.GetComponent<Image>().raycastTarget=true;
            var handleRect=handle.GetComponent<RectTransform>();
            handleRect.anchorMin=new Vector2(.5f,0);handleRect.anchorMax=new Vector2(.5f,1);handleRect.sizeDelta=new Vector2(14,0);
            var slider=root.AddComponent<UiSoundSlider>();slider.handleRect=handle.GetComponent<RectTransform>();slider.targetGraphic=handle.GetComponent<Image>();
            slider.minValue=-50;slider.maxValue=50;slider.wholeNumbers=true;
            Save("Slider",root);
        }

        private static void BuildInspectionHint()
        {
            var hint = Nested("Button", null, "Inspection hint");
            var row = hint.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(7, 7, 3, 3); row.spacing = 7;
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            row.childAlignment = TextAnchor.MiddleCenter;
            var element = hint.GetComponent<LayoutElement>(); element.preferredWidth = -1; element.preferredHeight = 26;
            var cap = Nested("Keycap", hint.transform, "Key");
            cap.transform.SetAsFirstSibling();
            var capSize = cap.AddComponent<LayoutElement>(); capSize.preferredWidth = 40; capSize.preferredHeight = 20;
            var label = hint.transform.Find("Label").GetComponent<Text>();SetFont(label,mono,14);
            label.alignment = TextAnchor.MiddleLeft;
            var state = new SerializedObject(hint.GetComponent<UiWidgetStates>());
            state.FindProperty("primary").objectReferenceValue = label; state.ApplyModifiedPropertiesWithoutUndo();
            Save("Inspection/Hint", hint);
        }

        private static void BuildInput()
        {
            var root = Nested("Panel", null, "Terminal input");
            root.GetComponent<Image>().raycastTarget = true;
            var value = Nested("Text/Terminal", root.transform, "Value").GetComponent<TerminalText>();
            value.EditableValue = true; value.alignment = TextAnchor.MiddleLeft;
            value.rectTransform.offsetMin = new Vector2(16, 0); value.rectTransform.offsetMax = new Vector2(-16, 0);
            var input = root.AddComponent<InputField>(); input.targetGraphic = root.GetComponent<Image>();
            input.textComponent = value; input.characterLimit = 64;
            Save("TerminalInput", root);
        }

        private static void BuildCaption()
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Section.prefab"));
            root.name = "Dialogue caption";
            var reveal = root.GetComponent<PixelPanelReveal>();
            if (reveal != null)
            {
                var motion = new SerializedObject(reveal);
                motion.FindProperty("reducedMotion").boolValue = true;
                motion.ApplyModifiedPropertiesWithoutUndo();
                reveal.enabled = false;
            }
            var content = root.transform.Find("Content");
            if (content == null) throw new InvalidOperationException("AshenPanel must expose Content.");
            var frame = root.transform.Find("Frame");
            if (frame != null)
            {
                frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var frameRect = (RectTransform)frame;
                frameRect.anchorMin = Vector2.zero; frameRect.anchorMax = Vector2.one;
                frameRect.offsetMin = frameRect.offsetMax = Vector2.zero;
            }
            var contentGroup = content.GetComponent<CanvasGroup>();
            if (contentGroup != null) { contentGroup.alpha = 1; contentGroup.interactable = contentGroup.blocksRaycasts = true; }
            var outer = root.GetComponent<VerticalLayoutGroup>() ?? root.AddComponent<VerticalLayoutGroup>();
            outer.childControlWidth = outer.childControlHeight = true;
            outer.childForceExpandWidth = true; outer.childForceExpandHeight = false;
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(24, 24, 14, 16); layout.spacing = 5;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true; layout.childForceExpandHeight = false;
            Nested("Text/Speaker", content, "Speaker"); Nested("Text/Dialogue", content, "Text");
            Save("Dialogue/Caption", root);
        }

        /// <summary>
        /// Online room list for the menu and the farm. Builds only these two sources, so adding the
        /// list does not regenerate (and reset) the rest of the library.
        /// </summary>
        [MenuItem("Dark Fantasy/UI/Build Session List Prefabs")]
        public static void BuildSessionsOnly()
        {
            saved = 0;
            BuildSessions();
            AssetDatabase.SaveAssets();
            Debug.Log("[DarkFantasy] Session list prefabs saved: " + saved + ".");
        }

        private const float SessionHostWidth = 250, SessionPlayersWidth = 110, SessionPlaceWidth = 150, SessionStateWidth = 140;

        private static void BuildSessions()
        {
            // Row: a TerminalButton variant. Its own Label stays first, so TerminalMenuButton tints the
            // room name on focus; the other columns keep the menu's muted and gold inks.
            var row = Nested("TerminalButton", null, "Session row");
            var rowRect = row.GetComponent<RectTransform>();
            rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(0, 1); rowRect.sizeDelta = new Vector2(1100, 44);
            var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
            rowLayout.padding = new RectOffset(16, 16, 0, 0); rowLayout.spacing = 12; rowLayout.childAlignment = TextAnchor.MiddleLeft;
            rowLayout.childControlWidth = rowLayout.childControlHeight = true;
            rowLayout.childForceExpandWidth = false; rowLayout.childForceExpandHeight = true;
            var element = row.GetComponent<LayoutElement>(); element.preferredHeight = 44; element.minHeight = 44;
            var name = row.transform.Find("Label").GetComponent<Text>();
            name.alignment = TextAnchor.MiddleLeft; name.horizontalOverflow = HorizontalWrapMode.Wrap; name.verticalOverflow = VerticalWrapMode.Truncate;
            var nameElement = name.gameObject.AddComponent<LayoutElement>(); nameElement.flexibleWidth = 1; nameElement.minWidth = 0;
            var host = SessionColumn(row.transform, "Host", 22, SessionHostWidth, MenuUi.Muted, TextAnchor.MiddleLeft);
            var players = SessionColumn(row.transform, "Players", 22, SessionPlayersWidth, MenuUi.Ivory, TextAnchor.MiddleCenter);
            var place = SessionColumn(row.transform, "Place", 22, SessionPlaceWidth, MenuUi.Muted, TextAnchor.MiddleLeft);
            var state = SessionColumn(row.transform, "State", 22, SessionStateWidth, MenuUi.Gold, TextAnchor.MiddleRight);
            var binding = new SerializedObject(row.AddComponent<UiSessionRow>());
            binding.FindProperty("roomName").objectReferenceValue = name;
            binding.FindProperty("host").objectReferenceValue = host;
            binding.FindProperty("players").objectReferenceValue = players;
            binding.FindProperty("place").objectReferenceValue = place;
            binding.FindProperty("state").objectReferenceValue = state;
            binding.ApplyModifiedPropertiesWithoutUndo();
            Save("Sessions/SessionRow", row);

            // List: column header aligned with the row columns, a scroll region and a message line.
            var list = Rect("Session list");
            list.GetComponent<RectTransform>().sizeDelta = new Vector2(1100, 360);
            var header = Nested("Container", list.transform, "Header");
            var headerRect = header.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0, 1); headerRect.anchorMax = Vector2.one; headerRect.pivot = new Vector2(.5f, 1);
            headerRect.offsetMin = new Vector2(0, -30); headerRect.offsetMax = Vector2.zero;
            var headerLayout = header.AddComponent<HorizontalLayoutGroup>();
            headerLayout.padding = new RectOffset(16, 16, 0, 0); headerLayout.spacing = 12; headerLayout.childAlignment = TextAnchor.MiddleLeft;
            headerLayout.childControlWidth = headerLayout.childControlHeight = true;
            headerLayout.childForceExpandWidth = false; headerLayout.childForceExpandHeight = true;
            var roomHeader = SessionColumn(header.transform, "Room", 18, 0, MenuUi.Muted, TextAnchor.MiddleLeft);
            roomHeader.GetComponent<LayoutElement>().flexibleWidth = 1;
            var hostHeader = SessionColumn(header.transform, "Host", 18, SessionHostWidth, MenuUi.Muted, TextAnchor.MiddleLeft);
            var playersHeader = SessionColumn(header.transform, "Players", 18, SessionPlayersWidth, MenuUi.Muted, TextAnchor.MiddleCenter);
            var placeHeader = SessionColumn(header.transform, "Place", 18, SessionPlaceWidth, MenuUi.Muted, TextAnchor.MiddleLeft);
            SessionColumn(header.transform, "State", 18, SessionStateWidth, MenuUi.Muted, TextAnchor.MiddleRight);

            var region = Nested("ScrollRegion", list.transform, "Rooms");
            var regionRect = region.GetComponent<RectTransform>();
            regionRect.offsetMin = Vector2.zero; regionRect.offsetMax = new Vector2(0, -36);
            var scroll = region.GetComponent<ScrollRect>();
            var content = Nested("ScrollContent", scroll.viewport, "Content");
            scroll.content = content.GetComponent<RectTransform>();
            var message = Nested("Text/Terminal22", list.transform, "Message").GetComponent<Text>();
            var messageRect = message.rectTransform; messageRect.offsetMin = new Vector2(16, 0); messageRect.offsetMax = new Vector2(-16, -36);
            message.alignment = TextAnchor.MiddleCenter; message.color = MenuUi.Muted;

            var view = new SerializedObject(list.AddComponent<UiSessionList>());
            view.FindProperty("roomHeader").objectReferenceValue = roomHeader;
            view.FindProperty("hostHeader").objectReferenceValue = hostHeader;
            view.FindProperty("playersHeader").objectReferenceValue = playersHeader;
            view.FindProperty("placeHeader").objectReferenceValue = placeHeader;
            view.FindProperty("scroll").objectReferenceValue = scroll;
            view.FindProperty("content").objectReferenceValue = content.GetComponent<RectTransform>();
            view.FindProperty("message").objectReferenceValue = message;
            view.ApplyModifiedPropertiesWithoutUndo();
            Save("Sessions/SessionList", list);
        }

        private static Text SessionColumn(Transform parent, string name, int size, float width, Color ink, TextAnchor alignment)
        {
            var label = Nested("Text/Terminal" + size, parent, name).GetComponent<Text>();
            label.alignment = alignment; label.color = ink;
            // One line per cell: long names are cut at the column edge instead of running into the next.
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.verticalOverflow = VerticalWrapMode.Truncate;
            var layout = label.gameObject.AddComponent<LayoutElement>();
            layout.preferredWidth = width; layout.minWidth = width;
            return label;
        }

        private static void BuildChoice()
        {
            var root = Nested("Panel", null, "Answer");
            var layout = root.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(16, 18, 9, 9); layout.spacing = 14;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = true;
            var bar = Nested("Icon", root.transform, "Bar"); bar.AddComponent<LayoutElement>().preferredWidth = 4;
            Nested("Text/Answer", root.transform, "Text").AddComponent<LayoutElement>().flexibleWidth = 1;
            var voters = Nested("Text/Meta", root.transform, "Voters");
            voters.GetComponent<Text>().alignment = TextAnchor.MiddleRight;
            voters.AddComponent<LayoutElement>().preferredWidth = 230;
            var states = new SerializedObject(root.AddComponent<UiWidgetStates>());
            states.FindProperty("backing").objectReferenceValue = root.GetComponent<Image>();
            states.FindProperty("primary").objectReferenceValue = root.transform.Find("Text").GetComponent<Text>();
            states.FindProperty("secondary").objectReferenceValue = voters.GetComponent<Text>();
            states.ApplyModifiedPropertiesWithoutUndo();
            Save("Dialogue/ChoiceRow", root);
        }

        private static void ButtonPrefab(string name, bool terminal)
        {
            var root = MakeImage(name, panel, Color.white);
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(240, 44);
            var image = root.GetComponent<Image>(); image.raycastTarget = true;
            Button button = terminal ? root.AddComponent<TerminalMenuButton>() : root.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = new Color(.035f, .032f, .030f, .94f);
            colors.highlightedColor = new Color(.17f, .125f, .065f);
            colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(.25f, .18f, .08f);
            colors.disabledColor = new Color(.035f, .032f, .030f, .5f); colors.fadeDuration = 0;
            button.colors = colors;
            var text = Nested(terminal ? "Text/Terminal" : "Text/Body", root.transform, "Label").GetComponent<Text>();
            text.alignment = TextAnchor.MiddleCenter;
            if (!terminal)
            {
                button.transition = Selectable.Transition.None;
                var states = new SerializedObject(root.AddComponent<UiWidgetStates>());
                states.FindProperty("backing").objectReferenceValue = image;
                states.FindProperty("primary").objectReferenceValue = text;
                states.ApplyModifiedPropertiesWithoutUndo();
                root.GetComponent<UiWidgetStates>().Apply(UiWidgetState.Normal);
            }
            var element = root.AddComponent<LayoutElement>(); element.preferredWidth = 220; element.preferredHeight = 42;
            Save(name, root);
        }

        private static void BuildFooter()
        {
            var root = Nested("List", null, "Dialogue footer");
            var row = Nested("Container", root.transform, "Buttons");
            var layout = row.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12; layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false; layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleLeft;
            row.AddComponent<LayoutElement>().minHeight = 42;
            Nested("Text/Meta", root.transform, "Hint");
            Save("Dialogue/Footer", root);

            var cancel = MakeImage("Cancel control", null, Color.clear);
            var element = cancel.AddComponent<LayoutElement>(); element.preferredWidth = 300; element.preferredHeight = 42;
            var fill = Nested("Icon", cancel.transform, "Fill");
            fill.GetComponent<Image>().color = new Color(.80f, .45f, .36f, .45f);
            var fillRect = fill.GetComponent<RectTransform>(); fillRect.anchorMax = new Vector2(0, 1);
            var label = Nested("Text/Meta", cancel.transform, "Label").GetComponent<Text>();
            label.alignment = TextAnchor.MiddleCenter;
            Save("Dialogue/CancelControl", cancel);
        }

        private static void BuildWheel()
        {
            TextPrefab("Text/WheelSector", body, 16, Bone);
            string artPath = Folder + "/Art/WheelDisc.png";
            Directory.CreateDirectory(Path.GetDirectoryName(artPath));
            if (!File.Exists(artPath))
            {
                const int side = 256;
                var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
                var pixels = new Color32[side * side];
                for (int y = 0; y < side; y++) for (int x = 0; x < side; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + .5f, y + .5f), Vector2.one * side * .5f);
                    pixels[y * side + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(side * .5f - distance) * 255));
                }
                texture.SetPixels32(pixels); texture.Apply();
                File.WriteAllBytes(artPath, texture.EncodeToPNG()); Object.DestroyImmediate(texture);
                AssetDatabase.ImportAsset(artPath);
            }
            var importer = (TextureImporter)AssetImporter.GetAtPath(artPath);
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.SaveAndReimport();
            var circle = AssetDatabase.LoadAssetAtPath<Sprite>(artPath);
            var dot = Nested("Icon", null, "Interaction dot");
            dot.GetComponent<Image>().sprite=circle;dot.GetComponent<Image>().preserveAspect=true;
            dot.GetComponent<RectTransform>().sizeDelta=new Vector2(7,7);
            Save("ReticleDot",dot);
            var sector = Nested("Icon", null, "Wheel sector");
            var sectorImage = sector.GetComponent<Image>(); sectorImage.sprite = circle;
            sectorImage.type = Image.Type.Filled; sectorImage.fillMethod = Image.FillMethod.Radial360;
            sectorImage.fillOrigin = (int)Image.Origin360.Top; sectorImage.fillClockwise = true;
            Save("Dialogue/WheelSector", sector);

            const float diameter = 340;
            var wheel = Nested("Container", null, "Wheel");
            wheel.GetComponent<RectTransform>().sizeDelta = Vector2.one * diameter;
            wheel.AddComponent<UiWheelStyle>();
            var disc = Nested("Container", wheel.transform, "Disc"); Center(disc, diameter, diameter);
            var rim = Nested("Icon", disc.transform, "Rim"); Center(rim, diameter, diameter);
            rim.GetComponent<Image>().sprite = circle; rim.GetComponent<Image>().color = Ash;
            for (int i = 0; i < 12; i++)
            {
                var slice = Nested("Dialogue/WheelSector", disc.transform, "Sector " + i); Center(slice, diameter - 8, diameter - 8);
                var label = Nested("Text/WheelSector", disc.transform, "Label " + i); Center(label, 112, 76);
                label.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            }
            var pointer = Nested("Icon", wheel.transform, "Pointer");
            var pointerRect = pointer.GetComponent<RectTransform>();
            pointerRect.anchorMin = pointerRect.anchorMax = pointerRect.pivot = new Vector2(.5f, 1);
            pointerRect.sizeDelta = new Vector2(22, 22); pointerRect.anchoredPosition = new Vector2(0, 4);
            pointerRect.localRotation = Quaternion.Euler(0, 0, 45); pointer.GetComponent<Image>().color = Ember;
            Save("Dialogue/WheelDisc", wheel);
            BoneWheelArt.Build();

            var scrollRoot = Rect("Scroll region");
            var scroll = scrollRoot.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 26;
            var viewport = Nested("Panel", scrollRoot.transform, "Viewport");
            viewport.GetComponent<Image>().color = Color.clear; viewport.GetComponent<Image>().raycastTarget = true;
            viewport.AddComponent<RectMask2D>(); scroll.viewport = viewport.GetComponent<RectTransform>();
            scrollRoot.AddComponent<UiScrollNavigation>(); Save("ScrollRegion", scrollRoot);
            var scrollContent = Nested("List", null, "Scroll content");
            var contentRect = scrollContent.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0, 1); contentRect.anchorMax = Vector2.one; contentRect.pivot = new Vector2(.5f, 1);
            contentRect.sizeDelta = Vector2.zero;
            scrollContent.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            Save("ScrollContent", scrollContent);

            var window = Nested("Panel", null, "Wheel panel");
            var windowRect = window.GetComponent<RectTransform>();
            windowRect.anchorMin = windowRect.anchorMax = windowRect.pivot = new Vector2(.5f, .5f);
            windowRect.sizeDelta = new Vector2(1180, 520); windowRect.anchoredPosition = new Vector2(0, 30);
            var title = Nested("Text/Heading", window.transform, "Title"); Place(title, 24, 16, 1132, 36); title.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            var wheelInstance = Nested("Dialogue/WheelDisc", window.transform, "Wheel"); Place(wheelInstance, 34, 68, diameter, diameter);
            var legend = Nested("ScrollRegion", window.transform, "Legend"); Place(legend, 426, 68, 730, 340);
            var navigation = new SerializedObject(legend.GetComponent<UiScrollNavigation>());
            navigation.FindProperty("useMenuNavigation").boolValue = true; navigation.ApplyModifiedPropertiesWithoutUndo();
            var result = Nested("Text/Meta", window.transform, "Result"); Place(result, 24, 416, 1132, 30); result.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            var sync = Nested("Text/Meta", window.transform, "Sync"); Place(sync, 24, 444, 1132, 24); sync.GetComponent<Text>().alignment = TextAnchor.MiddleCenter;
            var footer = Nested("Container", window.transform, "Footer"); Place(footer, 24, 470, 1132, 42);
            Save("Dialogue/WheelPanel", window);
        }

        private static void Center(GameObject target, float width, float height)
        {
            var rect = target.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(width, height);
        }

        private static void Place(GameObject target, float x, float y, float width, float height)
        {
            var rect = target.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        }

        private static void TextPrefab(string name, Font font, int size, Color ink, bool terminal = false,TextAnchor alignment=TextAnchor.UpperLeft)
        {
            var root = Rect(Path.GetFileName(name));
            Text text = terminal ? root.AddComponent<TerminalText>() : root.AddComponent<Text>();
            text.font = font; text.fontSize = size; text.color = ink; text.raycastTarget = false; text.supportRichText = false;
            text.alignment=alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap; text.verticalOverflow = VerticalWrapMode.Overflow;
            var fallback = new SerializedObject(root.AddComponent<UiTextFallback>());
            fallback.FindProperty("preferred").objectReferenceValue = font;
            fallback.FindProperty("fallback").objectReferenceValue = body;
            fallback.ApplyModifiedPropertiesWithoutUndo();
            Save(name, root);
        }

        private static void TextVariant(string role, int size)
        {
            var root = Nested("Text/" + role, null, role + " " + size);
            root.GetComponent<Text>().fontSize = size;
            Save("Text/" + role + size, root);
        }

        private static void SetFont(Text label,Font font,int size)
        {
            label.font=font;label.fontSize=size;
            var fallback=new SerializedObject(label.GetComponent<UiTextFallback>());
            fallback.FindProperty("preferred").objectReferenceValue=font;
            fallback.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Rect(string name) => new GameObject(name, typeof(RectTransform));
        private static GameObject MakeImage(string name, Sprite sprite, Color tint)
        {
            var root = Rect(name); var image = root.AddComponent<Image>();
            image.sprite = sprite; image.color = tint; image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple; image.raycastTarget = false;
            return root;
        }

        private static GameObject Nested(string name, Transform parent, string instanceName)
        {
            var root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + ".prefab"), parent);
            root.name = instanceName;
            var rect = root.GetComponent<RectTransform>(); rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            return root;
        }

        private static void Save(string name, GameObject root)
        {
            string path = Folder + "/" + name + ".prefab";
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\','/'));
            PrefabUtility.SaveAsPrefabAsset(root, path); Object.DestroyImmediate(root); saved++;
        }

        private static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            string parent=Path.GetDirectoryName(path).Replace('\\','/');EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        }
    }
}
