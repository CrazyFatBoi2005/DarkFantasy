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
        public string MapAction, MicrophoneAction;
        public bool MicrophoneMuted;
        public static HudBodyState ResolveBody(bool dead, bool caught, bool escaped, bool rising, bool knocked, bool crawling)
            => dead ? HudBodyState.Dead : caught ? HudBodyState.Caught : escaped ? HudBodyState.Escaped
                : rising ? HudBodyState.Rising : knocked ? HudBodyState.KnockedDown : crawling ? HudBodyState.Crawling : HudBodyState.Standing;
        public static string SafeItemName(HeldItem item) => HeldItemPresentation.CaptionFor(item);
        public static bool CanPreview(HeldItem item)
            => item != null && (!item.TryGetComponent<ItemIdentity>(out var identity) || identity.IsKnown);
        public static string PickupAction(string key) => string.IsNullOrEmpty(key) ? "" : key + " — Take";
        public static string BodyLabel(HudBodyState state)
        {
            switch (state)
            {
                case HudBodyState.Crawling: return "Crawling";
                case HudBodyState.KnockedDown: return "Knocked down";
                case HudBodyState.Rising: return "Getting up";
                case HudBodyState.Caught: return "Caught";
                case HudBodyState.Escaped: return "Escaped";
                case HudBodyState.Dead: return "Motionless";
                default: return "On your feet";
            }
        }
    }
}
