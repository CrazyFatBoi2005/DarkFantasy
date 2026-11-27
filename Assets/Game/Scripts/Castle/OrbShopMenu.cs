using Bindings=DarkFantasy.UI.ControlBindings;
using System;
using System.Collections.Generic;
using DarkFantasy.Equipment;
using DarkFantasy.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace DarkFantasy.Castle
{
    /// <summary>The approved seven-model orb layout. The server owns all prices, purchases and receipts.</summary>
    public sealed class OrbShopMenu
    {
        private readonly CastleTutorialController controller;
        private readonly NetworkEquipment equipment;
        private readonly EquipmentVisuals visuals;
        private readonly ulong localId;
        private readonly GameObject root;
        private readonly RectTransform window, modal;
        private readonly Text balance, itemName, itemSlot, effects, status, receipt, modelHint, buyLabel, confirmItem, confirmTerms, confirmLabel, cancelLabel;
        private readonly Button buy, confirm, cancel, leave;
        private readonly RawImage model;
        private readonly UiShopStyle style;
        private readonly IReadOnlyList<CastleRules.Offer> offers;
        private readonly List<Button> cards=new List<Button>();
        private readonly List<Image> thumbnails=new List<Image>();
        private readonly List<Text> names=new List<Text>(), prices=new List<Text>();
        private readonly EquipmentItemPreviewCache thumbnailsCache=new EquipmentItemPreviewCache(80);
        private readonly UiItemModelPreview preview=new UiItemModelPreview();
        private readonly Image confirmationThumbnail;
        private int selected, confirmationOpenedFrame=-1;
        private bool confirming, pending;
        private ushort pendingItem;
        private double pendingAt;
        private string cache;
        public event Action ExitRequested;

        // Kept as a narrow adapter for existing review tools.
        public sealed class NetworkEquipmentView
        {
            private readonly NetworkEquipment equipment;
            public NetworkEquipmentView(NetworkEquipment value){equipment=value;}
            public EquipmentSnapshot Snapshot=>equipment.Snapshot;
            public EquipmentCatalog Catalog=>equipment.Catalog;
            public bool Ready=>equipment.Ready;
        }

        public OrbShopMenu(CastleTutorialController controller,NetworkEquipment equipment,ulong localId)
        {
            this.controller=controller;this.equipment=equipment;this.localId=localId;
            visuals=equipment.GetComponent<EquipmentVisuals>();offers=controller.Rules.Offers;
            if(offers.Count>7)throw new InvalidOperationException("Add a shared offer layout before increasing the shop catalog.");
            MenuUi.EnsureEventSystem();var canvas=MenuUi.Canvas("Necromancer orb",null,200);root=canvas.gameObject;
            UiLayout.Stretch(UiPrefabLibrary.Instantiate("Shop/Backdrop",canvas.transform));
            window=UiPrefabLibrary.Instantiate("Shop/Window",canvas.transform);style=window.GetComponent<UiShopStyle>();
            UiPrefabLibrary.Require<Text>(window,"Title").text=T("Дар Некроманта","Gift from Necromancer");
            balance=UiPrefabLibrary.Require<Text>(window,"Balance/Value");itemName=UiPrefabLibrary.Require<Text>(window,"Item");
            itemSlot=UiPrefabLibrary.Require<Text>(window,"Slot");effects=UiPrefabLibrary.Require<Text>(window,"Effects");
            status=UiPrefabLibrary.Require<Text>(window,"Status");receipt=UiPrefabLibrary.Require<Text>(window,"Receipt");
            modelHint=UiPrefabLibrary.Require<Text>(window,"Model hint");model=UiPrefabLibrary.Require<RawImage>(window,"Model");
            buy=UiPrefabLibrary.Require<Button>(window,"Buy");buyLabel=UiPrefabLibrary.Require<Text>(buy.transform,"Label");buy.onClick.AddListener(BeginPurchase);
            leave=UiPrefabLibrary.Require<Button>(window,"Leave");UiPrefabLibrary.Require<Text>(leave.transform,"Label").text=T("Выйти","Leave")+" ["+Bindings.Name(Bindings.Back)+"]";
            leave.onClick.AddListener(()=>{if(!HandleBack())ExitRequested?.Invoke();});
            for(int i=0;i<7;i++)
            {
                var card=UiPrefabLibrary.Require<Button>(window,"Offer "+i);card.gameObject.SetActive(i<offers.Count);if(i>=offers.Count)continue;
                int index=i;card.onClick.AddListener(()=>{Select(index);EventSystem.current?.SetSelectedGameObject(null);});card.navigation=new Navigation{mode=Navigation.Mode.None};cards.Add(card);
                names.Add(UiPrefabLibrary.Require<Text>(card.transform,"Name"));prices.Add(UiPrefabLibrary.Require<Text>(card.transform,"Price/Value"));
                var image=UiPrefabLibrary.Require<Image>(card.transform,"Thumbnail");thumbnails.Add(image);
                var definition=equipment.Catalog?.Item(offers[i].ItemId);image.sprite=thumbnailsCache.Get(EquipmentItemPreviewCache.ModelFor(definition,visuals));image.enabled=image.sprite!=null;
            }
            modal=UiPrefabLibrary.Instantiate("Shop/Confirmation",canvas.transform);UiLayout.Stretch(modal);
            UiPrefabLibrary.Require<Text>(modal,"Panel/Title").text=T("Подтвердить покупку","Confirm purchase");
            confirmationThumbnail=UiPrefabLibrary.Require<Image>(modal,"Panel/Thumbnail");
            confirmItem=UiPrefabLibrary.Require<Text>(modal,"Panel/Item");confirmTerms=UiPrefabLibrary.Require<Text>(modal,"Panel/Terms");
            confirm=UiPrefabLibrary.Require<Button>(modal,"Panel/Confirm");cancel=UiPrefabLibrary.Require<Button>(modal,"Panel/Cancel");
            confirmLabel=UiPrefabLibrary.Require<Text>(confirm.transform,"Label");cancelLabel=UiPrefabLibrary.Require<Text>(cancel.transform,"Label");
            confirm.onClick.AddListener(ConfirmPurchase);cancel.onClick.AddListener(()=>HandleBack());
            modal.gameObject.SetActive(false);
            for(int i=0;i<offers.Count;i++)if(!equipment.Snapshot.Owns(offers[i].ItemId)){selected=i;break;}
            controller.PurchaseResultReceived+=OnResult;Refresh();
            UiAudio.Play(UiCue.Open, .45f);
        }
        private static string T(string ru,string en)=>UiLanguage.Text(ru,en);
        private CastleItemText.Info Describe(ushort id)=>CastleItemText.Describe(equipment.Catalog?.Item(id),id);
        private static string ShortName(string name){int colon=(name??string.Empty).IndexOf(':');return colon>0?name.Substring(0,colon).Trim():name;}
        private bool CanBuy(CastleRules.Offer offer)=>equipment.Ready&&controller.IsSpawned&&equipment.Catalog?.Item(offer.ItemId)!=null
            &&!equipment.Snapshot.Owns(offer.ItemId)&&controller.Balance(localId)>=offer.Price;
        private void Select(int index)
        {
            if(pending||confirming||offers.Count==0)return;
            index=Mathf.Clamp(index,0,offers.Count-1);if(index==selected)return;
            selected=index;cache=null;Refresh();
            UiAudio.Play(UiCue.Select, .18f);
        }
        private void BeginPurchase()
        {
            if(pending||offers.Count==0||!CanBuy(offers[selected]))return;
            UiAudio.Play(UiCue.Confirm, .24f);
            confirmationOpenedFrame=Time.frameCount;confirming=true;modal.gameObject.SetActive(true);Refresh();
            EventSystem.current?.SetSelectedGameObject(confirm.gameObject);
        }
        private void ConfirmPurchase()
        {
            if(!confirming||pending||Time.frameCount==confirmationOpenedFrame||!CanBuy(offers[selected]))return;
            pending=true;pendingItem=offers[selected].ItemId;pendingAt=Time.unscaledTimeAsDouble;
            Refresh();controller.RequestPurchase(pendingItem);
        }
        /// <summary>A confirmation consumes Back; a sent purchase waits for its authoritative receipt.</summary>
        public bool HandleBack()
        {
            if(pending)return true;
            if(!confirming)return false;
            confirming=false;modal.gameObject.SetActive(false);cache=null;Refresh();
            UiAudio.Play(UiCue.Back, .2f);
            EventSystem.current?.SetSelectedGameObject(buy.gameObject);return true;
        }
        private void OnResult(PurchaseStatus result,ushort itemId,int newBalance)
        {
            if(!pending||itemId!=pendingItem)return;
            pending=false;confirming=false;modal.gameObject.SetActive(false);
            receipt.text=CastleText.Purchase(result)+"\n"+T("Остаток: ","Balance: ")+newBalance;
            UiAudio.Play(result == PurchaseStatus.Ok ? UiCue.Purchase : UiCue.Denied, .32f);
            receipt.color=result==PurchaseStatus.Ok?AshenUi.Moss:AshenUi.Rust;cache=null;Refresh();
        }
        public void Tick()
        {
            if(WindowRouter.HasOpenWindows || WindowRouter.BackConsumedThisFrame)return;
            var kb=Keyboard.current;
            if(kb!=null&&!AdaptiveMainMenu.IsOpen)
            {
                if(confirming){if(Bindings.ConfirmPressed(kb)&&!UiOwnsSubmit())ConfirmPurchase();}
                else
                {
                    if(kb[Bindings.MenuNext].wasPressedThisFrame||kb[Bindings.KeyFor(Bindings.Action.ShopNext,Key.RightArrow)].wasPressedThisFrame)Select((selected+1)%Math.Max(1,offers.Count));
                    if(kb[Bindings.MenuPrevious].wasPressedThisFrame||kb[Bindings.KeyFor(Bindings.Action.ShopPrevious,Key.LeftArrow)].wasPressedThisFrame)Select((selected+offers.Count-1)%Math.Max(1,offers.Count));
                    if(Bindings.ConfirmPressed(kb)&&!UiOwnsSubmit())BeginPurchase();
                    float x=(kb[Bindings.KeyFor(Bindings.Action.Right,Key.D)].isPressed?1:0)-(kb[Bindings.KeyFor(Bindings.Action.Left,Key.A)].isPressed?1:0);
                    float y=(kb[Bindings.KeyFor(Bindings.Action.Forward,Key.W)].isPressed?1:0)-(kb[Bindings.KeyFor(Bindings.Action.Backward,Key.S)].isPressed?1:0);
                    if(x!=0||y!=0)preview.Rotate(new Vector2(x,y)*Time.unscaledDeltaTime*100);
                }
            }
            var mouse=Mouse.current;
            if(mouse!=null&&!confirming&&!AdaptiveMainMenu.IsOpen&&RectTransformUtility.RectangleContainsScreenPoint(model.rectTransform,mouse.position.ReadValue()))
            {
                int rotate=Bindings.MouseFor(Bindings.Action.InspectRotate,0);
                bool held=rotate==0?mouse.leftButton.isPressed:rotate==1?mouse.rightButton.isPressed:mouse.middleButton.isPressed;
                if(held&&mouse.delta.ReadValue().sqrMagnitude>0)preview.Rotate(mouse.delta.ReadValue());
                float scroll=mouse.scroll.ReadValue().y;if(scroll!=0)preview.Zoom(scroll);
            }
            if(pending&&Time.unscaledTimeAsDouble-pendingAt>8)confirmTerms.text=T("Ожидаем ответ сервера…","Waiting for the server…");
            string key=controller.StateVersion+":"+equipment.Snapshot.Owned+":"+controller.Balance(localId)+":"+selected+":"+equipment.Ready
                +":"+Bindings.Back+":"+Bindings.MenuConfirm+":"+Bindings.KeyFor(Bindings.Action.ShopPrevious,Key.LeftArrow)
                +":"+Bindings.KeyFor(Bindings.Action.ShopNext,Key.RightArrow)+":"+Bindings.MouseFor(Bindings.Action.InspectRotate,0);
            if(key!=cache){cache=key;Refresh();}
        }
        private bool UiOwnsSubmit()
        {
            var selectedObject=EventSystem.current?.currentSelectedGameObject;
            return selectedObject!=null&&selectedObject.activeInHierarchy&&selectedObject.transform.IsChildOf(root.transform)
                &&selectedObject.GetComponent<Selectable>()!=null;
        }
        private void Refresh()
        {
            UiPrefabLibrary.Require<Text>(leave.transform,"Label").text=T("Выйти","Leave")+" ["+Bindings.Name(Bindings.Back)+"]";
            leave.interactable=!confirming&&!pending;
            int have=controller.Balance(localId);balance.text=have+" "+controller.CurrencyName;
            for(int i=0;i<cards.Count;i++)
            {
                var offer=offers[i];bool owned=equipment.Snapshot.Owns(offer.ItemId);
                names[i].text=ShortName(Describe(offer.ItemId).Name);names[i].color=style.Rarity(offer.ItemId);
                prices[i].text=owned?T("Получено","Owned"):offer.Price.ToString();
                cards[i].transform.Find("Price/Currency").gameObject.SetActive(!owned);
                prices[i].color=owned?AshenUi.Moss:have<offer.Price?AshenUi.Rust:AshenUi.Bone;
                var states=cards[i].GetComponent<UiWidgetStates>();states.SetContentTints(style.Rarity(offer.ItemId),prices[i].color);
                states.Apply(i==selected?UiWidgetState.Selected:UiWidgetState.Normal);
                // The rarity tint belongs to the item, independently of focus.
                names[i].color=style.Rarity(offer.ItemId);cards[i].interactable=!confirming&&!pending;
            }
            if(offers.Count==0){buy.interactable=false;return;}
            var current=offers[selected];var info=Describe(current.ItemId);
            itemName.text=ShortName(info.Name);itemName.color=style.Rarity(current.ItemId);itemSlot.text=info.Slot.ToUpperInvariant();effects.text=info.Effects;
            status.text=equipment.Snapshot.Owns(current.ItemId)?T("Этот предмет уже у вас.","You already own this item.")
                :have<current.Price?T("Не хватает: ","Short by: ")+(current.Price-have):controller.HasFirstPick(localId)?string.Empty:T("Выберите дар.","Choose a gift.");
            buyLabel.text=T("Купить","Buy")+" · "+current.Price+" ["+Bindings.Name(Bindings.MenuConfirm)+"]";buy.interactable=!pending&&!confirming&&CanBuy(current);
            modelHint.text=Bindings.Name(Bindings.KeyFor(Bindings.Action.ShopPrevious,Key.LeftArrow))+" "+Bindings.Name(Bindings.KeyFor(Bindings.Action.ShopNext,Key.RightArrow))+T(" · предмет   "," · item   ")+Bindings.MouseName(Bindings.MouseFor(Bindings.Action.InspectRotate,0))+T(" · вращать   Колесо · масштаб"," · rotate   Wheel · zoom");
            preview.Set(EquipmentItemPreviewCache.ModelFor(equipment.Catalog?.Item(current.ItemId),visuals));model.texture=preview.Texture;
            model.enabled=model.texture!=null;
            var thumbnail=thumbnails[selected].rectTransform;
            model.rectTransform.pivot=Vector2.one*.5f;
            model.rectTransform.sizeDelta=thumbnail.rect.size*style.SelectedScale;
            model.rectTransform.position=thumbnail.TransformPoint(thumbnail.rect.center)+thumbnail.TransformVector(Vector3.up*thumbnail.rect.height*style.SelectedLift);
            for(int i=0;i<thumbnails.Count;i++)thumbnails[i].enabled=thumbnails[i].sprite!=null&&(i!=selected||model.texture==null);
            if(confirming)
            {
                confirmationThumbnail.sprite=thumbnails[selected].sprite;confirmItem.text=itemName.text;confirmItem.color=itemName.color;
                confirmTerms.text=pending?T("Покупка…","Purchasing…"):current.Price+" "+controller.CurrencyName+"\n"+T("Остаток: ","Balance after: ")+(have-current.Price);
                confirmLabel.text=pending?T("Ожидание…","Waiting…"):T("Купить","Confirm")+" ["+Bindings.Name(Bindings.MenuConfirm)+"]";
                cancelLabel.text=T("Отмена","Cancel")+" ["+Bindings.Name(Bindings.Back)+"]";
                confirm.interactable=!pending&&CanBuy(current);cancel.interactable=!pending;
            }
        }
        public void Dispose(){controller.PurchaseResultReceived-=OnResult;preview.Dispose();thumbnailsCache.Dispose();if(root!=null)UnityEngine.Object.Destroy(root);}
    }
}
