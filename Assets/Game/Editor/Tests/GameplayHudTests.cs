using System.Collections;
using System.IO;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Knowledge;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public sealed class GameplayHudTests
    {
        [Test]
        public void FarmMapAndStartingItemUseEnglishLabels()
        {
            var map=AssetDatabase.LoadMainAssetAtPath("Assets/Game/Art/Watcher/Map/FranksConveyorMap.asset");
            Assert.That(map,Is.Not.Null);
            var field=new SerializedObject(map).GetIterator();
            while(field.NextVisible(true))
                if(field.propertyType==SerializedPropertyType.String&&field.propertyPath.EndsWith(".label"))
                    Assert.That(System.Text.RegularExpressions.Regex.IsMatch(field.stringValue,"[А-Яа-яЁё]"),Is.False,field.propertyPath);
            var lantern=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Game/Art/FarmSheepIntake/FarmNetworkLantern.prefab");
            Assert.That(lantern.GetComponentInChildren<HeldItem>(true).DisplayName,Is.EqualTo("Ring lantern"));
        }
        [TestCase(640,360)]
        [TestCase(800,600)]
        [TestCase(1280,720)]
        [TestCase(1920,1080)]
        [TestCase(3840,2160)]
        [TestCase(2560,1080)]
        public void ResponsiveScaleKeepsCompactPanelsInsideTheViewport(int width,int height)
        {
            float scale=GameplayHudView.ResolveScale(new Rect(0,0,width,height));
            Assert.That(scale,Is.GreaterThan(0));
            Assert.That((150+250+36)*scale,Is.LessThanOrEqualTo(width));
            Assert.That(176*scale,Is.LessThanOrEqualTo(height));
            Assert.That(250*scale/width,Is.LessThan(.3f));
        }
        [Test]
        public void ResponsiveScaleChangesSmoothlyAndDoublesAt4K()
        {
            float fullHd=GameplayHudView.ResolveScale(new Rect(0,0,1920,1080));
            Assert.That(GameplayHudView.ResolveScale(new Rect(0,0,3840,2160)),Is.EqualTo(fullHd*2).Within(.0001f));
            Assert.That(GameplayHudView.ResolveScale(new Rect(0,0,1600,900))-GameplayHudView.ResolveScale(new Rect(0,0,1600,899)),Is.InRange(0f,.002f));
        }
        [Test]
        public void IncapacitationOverridesLocomotionAndUnknownNamesStayPrivate()
        {
            Assert.That(GameplayHudModel.ResolveBody(false,false,false,true,true,true),Is.EqualTo(HudBodyState.Rising));
            Assert.That(GameplayHudModel.ResolveBody(true,true,false,true,true,true),Is.EqualTo(HudBodyState.Dead));
            Assert.That(GameplayHudModel.ResolveBody(false,false,false,false,false,true),Is.EqualTo(HudBodyState.Crawling));
            var go=new GameObject("Secret");
            try
            {
                var item=go.AddComponent<HeldItem>();var data=new SerializedObject(item);
                data.FindProperty("displayName").stringValue="Secret artifact";data.ApplyModifiedPropertiesWithoutUndo();
                var identity=go.AddComponent<ItemIdentity>();identity.SetKnown(false);
                Assert.That(GameplayHudModel.SafeItemName(item),Is.EqualTo("Unknown item"));
                Assert.That(GameplayHudModel.CanPreview(item),Is.False,"A thumbnail must not disclose an unknown identity.");
                identity.SetKnown(true);Assert.That(GameplayHudModel.SafeItemName(item),Is.EqualTo("Secret artifact"));
                Assert.That(GameplayHudModel.CanPreview(item),Is.True);
                Assert.That(GameplayHudModel.CanPreview(null),Is.False);
            }
            finally{Object.DestroyImmediate(go);}
        }
        [Test]
        public void CompactHudLabelsAreVerticallyCentredInsideTheirPanels()
        {
            var hud=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.GameplayHudBuilder.PrefabPath));
            try
            {
                typeof(GameplayHudView).GetMethod("Build",BindingFlags.Instance|BindingFlags.NonPublic)
                    .Invoke(hud.GetComponent<GameplayHudView>(),null);
                foreach(var path in new[]{
                    "Gameplay HUD/HUD pixel grid/Held object/Item",
                    "Gameplay HUD/HUD pixel grid/Held object/Actions",
                    "Gameplay HUD/Interaction/Target",
                    "Gameplay HUD/Interaction/Primary action/Verb",
                    "Gameplay HUD/Interaction/Secondary action/Verb"})
                {
                    var label=hud.transform.Find(path)?.GetComponent<Text>();
                    Assert.That(label,Is.Not.Null,path);
                    Assert.That(label.alignment,Is.EqualTo(TextAnchor.MiddleLeft).Or.EqualTo(TextAnchor.MiddleCenter),path);
                }
                Assert.That(hud.transform.Find("Gameplay HUD/HUD pixel grid/Body status"),Is.Null,
                    "Body status is not gameplay information and must not occupy the HUD.");
                hud.GetComponent<GameplayHudView>().Present(new GameplayHudModel { Visible=true });
                Assert.That(hud.transform.Find("Gameplay HUD/HUD pixel grid/Held object").gameObject.activeSelf,Is.False,
                    "The held-object panel should not show an empty hand or an empty slot.");
            }
            finally { Object.DestroyImmediate(hud); }
        }
        [UnityTest]
        public IEnumerator LocalBindingReleasesLegacyHudAndRendersPixelView()
        {
            // Keep queued recompilation and the last authoring scene out of this ownership fixture.
            yield return new RecompileScripts(false);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            bool reloadDomain = !EditorSettings.enterPlayModeOptionsEnabled
                || (EditorSettings.enterPlayModeOptions & EnterPlayModeOptions.DisableDomainReload) == 0;
            yield return new EnterPlayMode(reloadDomain);
            yield return null;
            yield return null;
            Assert.That(Application.isPlaying, Is.True);
            var player=new GameObject("Local HUD fixture");
            var cameraObject=new GameObject("Owner camera");cameraObject.transform.SetParent(player.transform);
            var camera=cameraObject.AddComponent<Camera>();cameraObject.tag="MainCamera";
            var hands=player.AddComponent<ItemHands>();
            var hud=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.GameplayHudBuilder.PrefabPath));
            hud.SetActive(true);
            var presenter=hud.GetComponent<GameplayHudPresenter>();var view=hud.GetComponent<GameplayHudView>();
            var originalLock=Cursor.lockState;bool originalVisible=Cursor.visible;
            try
            {
                var data=new SerializedObject(presenter);data.FindProperty("player").objectReferenceValue=hands;data.ApplyModifiedPropertiesWithoutUndo();
                yield return null;
                Cursor.lockState=CursorLockMode.Locked;
                // Batch mode refuses OS cursor capture; inject only that environmental signal.
                typeof(GameplayHudPresenter).GetMethod("Refresh",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(presenter,new object[]{true});
                Assert.That(hands.HudPresentationOwner,Is.EqualTo(presenter), $"view={view.isActiveAndEnabled} cam={hands.OwnerViewCamera} enabled={camera.isActiveAndEnabled} cursor={Cursor.lockState} menu={AdaptiveMainMenu.IsOpen}");Assert.That(view.IsVisible,Is.True);
                using(GameplayInputGate.Acquire())
                {
                    typeof(GameplayHudPresenter).GetMethod("Refresh",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(presenter,new object[]{true});
                    Assert.That(view.IsVisible,Is.False);Assert.That(hands.HudPresentationOwner,Is.Null);
                }
                presenter.enabled=false;Assert.That(hands.HudPresentationOwner,Is.Null);Assert.That(view.IsVisible,Is.False);
                var model=new GameplayHudModel {Visible=true,CanPickup=true,Body=HudBodyState.Crawling,Target="Unknown item",PrimaryKey="E",PrimaryVerb="take",SecondaryKey="R",SecondaryVerb="inspect"};
                view.Present(model);
                Assert.That(view.ShowsPickupReticle,Is.True,"The skeleton palm must replace the crosshair while a pickup is targeted.");
                Assert.That(hud.transform.Find("Gameplay HUD/Interaction/Primary action/Key/Label").GetComponent<Text>().text,Is.EqualTo("E"));
                Assert.That(hud.transform.Find("Gameplay HUD/Interaction/Secondary action/Key/Label").GetComponent<Text>().text,Is.EqualTo("R"));
                var interaction=hud.transform.Find("Gameplay HUD/Interaction") as RectTransform;
                var primaryAction=hud.transform.Find("Gameplay HUD/Interaction/Primary action") as RectTransform;
                var secondaryAction=hud.transform.Find("Gameplay HUD/Interaction/Secondary action") as RectTransform;
                float rowStart=primaryAction.anchoredPosition.x;
                float rowEnd=secondaryAction.anchoredPosition.x+secondaryAction.rect.width;
                Assert.That(rowStart+rowEnd,Is.EqualTo(interaction.rect.width).Within(.01f),"The visible E/R action row must be centred as one unit.");
                model.MapAction="M — Map"; model.MicrophoneAction="Off"; model.MicrophoneMuted=true;
                model.MicrophoneKey="F10"; model.MicrophoneThreshold=.25f;
                view.Present(model);
                var mapHint=hud.transform.Find("Gameplay HUD/HUD pixel grid/Map shortcut");
                var micHint=hud.transform.Find("Gameplay HUD/HUD pixel grid/Microphone shortcut");
                Assert.That(mapHint.gameObject.activeSelf&&micHint.gameObject.activeSelf,Is.True);
                Assert.That(mapHint.GetComponent<Image>().sprite,Is.EqualTo(hud.transform.Find("Gameplay HUD/HUD pixel grid/Held object").GetComponent<Image>().sprite));
                Assert.That(mapHint.GetComponentInChildren<Text>().font,Is.EqualTo(hud.transform.Find("Gameplay HUD/HUD pixel grid/Held object").GetComponentInChildren<Text>().font));
                Assert.That(micHint.GetComponentInChildren<ControlHintArt>().raycastTarget,Is.False);
                Assert.That(micHint.GetComponentInChildren<ControlHintArt>().GetComponent<CanvasRenderer>(),Is.Not.Null);
                Assert.That(micHint.GetComponent<Image>().sprite, Is.EqualTo(mapHint.GetComponent<Image>().sprite));
                Assert.That(micHint.Find("Toggle key/Label").GetComponent<Text>().text, Is.EqualTo("F10"));
                var signal = micHint.Find("Meter/Signal").GetComponent<Image>();
                Assert.That(signal.rectTransform.rect.height, Is.Zero);
                model.MicrophoneAction="On"; model.MicrophoneMuted=false; model.MicrophoneLevel=.75f;
                view.Present(model);
                var threshold = micHint.Find("Meter/Noise threshold").GetComponent<RectTransform>();
                Assert.That(signal.rectTransform.rect.height, Is.GreaterThan(threshold.anchoredPosition.y));
                Assert.That(signal.color, Is.EqualTo(AshenUi.Rust));
                foreach(var size in new[]{new Vector2(640,360),new Vector2(868,420),new Vector2(1920,1080),new Vector2(3840,2160)})
                {
                    var safe=new Rect(20,30,size.x-40,size.y-60);
                    typeof(GameplayHudView).GetMethod("Layout",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(view,new object[]{safe});
                    foreach(var name in new[]{"Map shortcut","Microphone shortcut"})
                    {
                        var rect=hud.transform.Find("Gameplay HUD/HUD pixel grid/"+name) as RectTransform;
                        var corners=new Vector3[4];rect.GetWorldCorners(corners);
                        Assert.That(corners[0].x,Is.GreaterThanOrEqualTo(safe.xMin-.01f),name);
                        Assert.That(corners[0].y,Is.GreaterThanOrEqualTo(safe.yMin-.01f),name);
                        Assert.That(corners[2].x,Is.LessThanOrEqualTo(safe.xMax+.01f),name);
                        Assert.That(corners[2].y,Is.LessThanOrEqualTo(safe.yMax+.01f),name);
                    }
                }
                model.MapAction="";model.MicrophoneAction="";view.Present(model);
                Assert.That(mapHint.gameObject.activeSelf||micHint.gameObject.activeSelf,Is.False);
                foreach(var raycaster in hud.GetComponentsInChildren<GraphicRaycaster>())
                    Assert.That(raycaster.enabled,Is.False,"The display-only HUD must never receive pointer events.");
                foreach(var graphic in hud.GetComponentsInChildren<Graphic>())Assert.That(graphic.raycastTarget,Is.False);
                var c=hud.GetComponentInChildren<Canvas>();var rt=new RenderTexture(1600,896,24);
                var pixels=new Texture2D(1600,896,TextureFormat.RGB24,false);var old=RenderTexture.active;
                try
                {
                    camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color32(5,6,9,255);
                    camera.allowHDR=false;camera.allowMSAA=false;camera.targetTexture=rt;
                    c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=camera;c.planeDistance=1;
                    var grid=c.transform.GetChild(0) as RectTransform;
                    grid.anchorMin=grid.anchorMax=grid.pivot=new Vector2(.5f,.5f);grid.anchoredPosition=Vector2.zero;
                    grid.sizeDelta=new Vector2(800,448);grid.localScale=Vector3.one;c.scaleFactor=2;
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,1600,896),0,0);pixels.Apply();
                    Directory.CreateDirectory("output/gameplay-hud");File.WriteAllBytes("output/gameplay-hud/unity-hud.png",pixels.EncodeToPNG());
                    model.Target="";model.PrimaryKey="";model.PrimaryVerb="";model.SecondaryKey="";model.SecondaryVerb="";model.Body=HudBodyState.Standing;
                    model.Held="Heavy crate";
                    model.HeldKey="E";model.HeldVerb="put down";
                    view.Present(model);
                    grid.anchoredPosition=Vector2.zero;grid.localPosition=Vector3.zero;grid.sizeDelta=new Vector2(800,448);grid.localScale=Vector3.one;c.scaleFactor=2;
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,1600,896),0,0);pixels.Apply();
                    File.WriteAllBytes("output/gameplay-hud/unity-heavy-carry.png",pixels.EncodeToPNG());
                    view.Present(default);Assert.That(view.IsVisible,Is.False);
                }
                finally{RenderTexture.active=old;camera.targetTexture=null;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(pixels);}
            }
            finally
            {
                Cursor.lockState=originalLock;Cursor.visible=originalVisible;
                Object.DestroyImmediate(hud);Object.DestroyImmediate(player);
            }
            yield return null;
            yield return new ExitPlayMode();
        }
    }
}
