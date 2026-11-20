using System.Collections;
using System.IO;
using System.Reflection;
using DarkFantasy.Items;
using DarkFantasy.Knowledge;
using DarkFantasy.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace DarkFantasy.EditorTests
{
    public sealed class GameplayHudTests
    {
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
        [TestCase("E","E — Take")]
        [TestCase("F","F — Take")]
        [TestCase("","")]
        public void PickupPromptUsesTheActualInteractionBinding(string key,string expected)
            => Assert.That(GameplayHudModel.PickupAction(key),Is.EqualTo(expected));
        [UnityTest]
        public IEnumerator LocalBindingReleasesLegacyHudAndRendersPixelView()
        {
            yield return new EnterPlayMode();
            var player=new GameObject("Local HUD fixture");
            var cameraObject=new GameObject("Owner camera");cameraObject.transform.SetParent(player.transform);
            var camera=cameraObject.AddComponent<Camera>();cameraObject.tag="MainCamera";
            var hands=player.AddComponent<ItemHands>();
            var hud=Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EditorTools.GameplayHudBuilder.PrefabPath));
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
                var model=new GameplayHudModel {Visible=true,Body=HudBodyState.Crawling,Target="Unknown item",Action="E — take · R — inspect",Held="Empty",Hands="RIGHT HAND"};
                view.Present(model);
                model.MapAction="M — Карта";model.MicrophoneAction="P — Микрофон ВЫКЛ";model.MicrophoneMuted=true;
                view.Present(model);
                var mapHint=hud.transform.Find("Gameplay HUD/HUD pixel grid/Map shortcut");
                var micHint=hud.transform.Find("Gameplay HUD/HUD pixel grid/Microphone shortcut");
                Assert.That(mapHint.gameObject.activeSelf&&micHint.gameObject.activeSelf,Is.True);
                Assert.That(mapHint.GetComponent<Image>().sprite,Is.EqualTo(hud.transform.Find("Gameplay HUD/HUD pixel grid/Held object").GetComponent<Image>().sprite));
                Assert.That(mapHint.GetComponentInChildren<Text>().font,Is.EqualTo(hud.transform.Find("Gameplay HUD/HUD pixel grid/Held object").GetComponentInChildren<Text>().font));
                Assert.That(micHint.GetComponentInChildren<ControlHintArt>().raycastTarget,Is.False);
                Assert.That(micHint.GetComponentInChildren<ControlHintArt>().GetComponent<CanvasRenderer>(),Is.Not.Null);
                model.MapAction="";model.MicrophoneAction="";view.Present(model);
                Assert.That(mapHint.gameObject.activeSelf||micHint.gameObject.activeSelf,Is.False);
                Assert.That(hud.GetComponentsInChildren<GraphicRaycaster>(),Is.Empty);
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
                    grid.sizeDelta=new Vector2(800,448);grid.localScale=Vector3.one*2;
                    Canvas.ForceUpdateCanvases();camera.Render();RenderTexture.active=rt;
                    pixels.ReadPixels(new Rect(0,0,1600,896),0,0);pixels.Apply();
                    Directory.CreateDirectory("output/gameplay-hud");File.WriteAllBytes("output/gameplay-hud/unity-hud.png",pixels.EncodeToPNG());
                    model.Target="";model.Action="";model.Body=HudBodyState.Standing;
                    model.Hands="BOTH HANDS";model.Held="Heavy crate";
                    model.HeldAction="E — put down\nWheel — rotate · R — tilt";
                    view.Present(model);
                    grid.anchoredPosition=Vector2.zero;grid.localPosition=Vector3.zero;grid.sizeDelta=new Vector2(800,448);grid.localScale=Vector3.one*2;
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
