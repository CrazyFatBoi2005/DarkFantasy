using DarkFantasy.Items;
using DarkFantasy.Knowledge;
using UnityEngine;
namespace DarkFantasy.UI
{
    public enum HudBodyState { Standing, Crawling, KnockedDown, Rising, Caught, Escaped, Dead }
    public struct GameplayHudModel
    {
        public bool Visible;
        public bool CanPickup;
        public Sprite HeldIcon;
        public HudBodyState Body;
        public string Target, Action, Held, Hands, HeldAction, Message;
        public static HudBodyState ResolveBody(bool dead, bool caught, bool escaped, bool rising, bool knocked, bool crawling)
            => dead ? HudBodyState.Dead : caught ? HudBodyState.Caught : escaped ? HudBodyState.Escaped
                : rising ? HudBodyState.Rising : knocked ? HudBodyState.KnockedDown : crawling ? HudBodyState.Crawling : HudBodyState.Standing;
        public static string SafeItemName(HeldItem item) => HeldItemPresentation.CaptionFor(item);
        public static bool CanPreview(HeldItem item)
            => item != null && (!item.TryGetComponent<ItemIdentity>(out var identity) || identity.IsKnown);
        public static string PickupAction(string key) => string.IsNullOrEmpty(key) ? "" : key + " — Взять";
        public static string BodyLabel(HudBodyState state)
        {
            switch (state)
            {
                case HudBodyState.Crawling: return "Ползёте";
                case HudBodyState.KnockedDown: return "Сбиты с ног";
                case HudBodyState.Rising: return "Поднимаетесь";
                case HudBodyState.Caught: return "Пойманы";
                case HudBodyState.Escaped: return "Выбрались";
                case HudBodyState.Dead: return "Без движения";
                default: return "На ногах";
            }
        }
    }
}
