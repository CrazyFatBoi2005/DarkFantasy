using DarkFantasy.Hints;
using DarkFantasy.Items;
using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.Castle
{
    /// <summary>Key names as shown to the player. Plain strings so the lines table can be tested without Unity.</summary>
    public struct CastleKeyNames
    {
        public string Move, Jump, Sprint, Crouch, Take, Throw, Skeleton, Inspect, Equipment, Orb, Dialogue, VoteYes, VoteNo, Skip;

        /// <summary>Default names used by tests and as a fallback; they equal the project's bindings.</summary>
        public static CastleKeyNames Default => new CastleKeyNames
        {
            Move = "W A S D", Jump = "Пробел", Sprint = "Shift", Crouch = "Ctrl", Take = "E", Throw = "Q", Skeleton = "E", Inspect = "R",
            Equipment = "Tab", Orb = "F", Dialogue = "F", VoteYes = "Enter", VoteNo = "Backspace", Skip = "X",
        };
    }

    /// <summary>
    /// The one place that knows which key does what. This project has no input asset: every binding is a hard-coded key in the input
    /// code, so each constant below cites its source and the code that reads it uses the same constant where it is ours
    /// (orb, return vote). Bindings that ARE fields (the take key of <see cref="ItemHands"/>, the skip key of <see cref="HintDirector"/>)
    /// are read at runtime, so the text never lies after someone changes them.
    /// </summary>
    public static class CastleControls
    {
        /// <summary>PlayerBodyMover: <c>keyboard.spaceKey</c>.</summary>
        public const Key JumpKey = Key.Space;
        /// <summary>PlayerBodyMover: <c>keyboard.leftShiftKey</c>.</summary>
        public const Key SprintKey = Key.LeftShift;
        /// <summary>StealthTarget (the crouch/crawl and sneak): <c>keyboard.leftCtrlKey</c>.</summary>
        public const Key CrouchKey = Key.LeftCtrl;
        /// <summary>SkeletonBody.Update: <c>keys.eKey</c> (attach the loose skull to the body).</summary>
        public const Key SkeletonKey = Key.E;
        /// <summary>ItemInspectionInput.Update: <c>rKey</c>.</summary>
        public const Key InspectKey = Key.R;
        /// <summary>PlayerEquipmentPanel.Update: <c>tabKey</c>.</summary>
        public const Key EquipmentKey = Key.Tab;
        /// <summary>The orb (NecromancerOrb) reads this constant.</summary>
        public const Key OrbKey = Key.F;
        /// <summary>DialogueInteractor.interactKey default (no public accessor exists, the field is private).</summary>
        public const Key DialogueKey = Key.F;
        /// <summary>Hides the lab's instruction panel (lab only).</summary>
        public const Key LabHelpKey = Key.H;
        /// <summary>The return vote (CastleSessionRuntime) reads these constants.</summary>
        public const Key VoteYesKey = Key.Enter;
        public const Key VoteNoKey = Key.Backspace;
        /// <summary>ItemHands.takeKey default, used only when no local body exists.</summary>
        public const Key TakeFallback = Key.E;

        public static string Name(Key key)
        {
            switch (key)
            {
                case Key.Space: return "Пробел";
                case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
                case Key.LeftShift: case Key.RightShift: return "Shift";
                case Key.Enter: case Key.NumpadEnter: return "Enter";
                case Key.Escape: return "Esc";
                case Key.Backspace: return "Backspace";
                case Key.Tab: return "Tab";
                default: return key.ToString();
            }
        }

        /// <summary>The take / put down / throw key of the local body, read from its <see cref="ItemHands"/>.</summary>
        public static Key Take
        {
            get
            {
                var local = NetPlayer.Local;
                var hands = local != null ? local.GetComponent<ItemHands>() : null;
                return hands != null ? hands.InteractionKey : TakeFallback;
            }
        }

        /// <summary>The throw key of the local body: its separate throw key, or the take key when throwing shares it.</summary>
        public static Key Throw
        {
            get
            {
                var local = NetPlayer.Local;
                var hands = local != null ? local.GetComponent<ItemHands>() : null;
                if (hands == null) return ThrowFallback;
                return hands.ThrowKey != Key.None ? hands.ThrowKey : hands.InteractionKey;
            }
        }

        /// <summary>The shared player's throw key (ItemHands.throwKey on Player.prefab), used only when no local body exists.</summary>
        public const Key ThrowFallback = Key.Q;

        public static Key Skip { get { var d = HintDirector.Instance; return d != null ? d.SkipKey : Key.X; } }

        public static CastleKeyNames Current() => new CastleKeyNames
        {
            Move = "W A S D", Jump = Name(JumpKey), Sprint = Name(SprintKey), Crouch = Name(CrouchKey), Take = Name(Take), Throw = Name(Throw),
            Skeleton = Name(SkeletonKey), Inspect = Name(InspectKey), Equipment = Name(EquipmentKey), Orb = Name(OrbKey),
            Dialogue = Name(DialogueKey), VoteYes = Name(VoteYesKey), VoteNo = Name(VoteNoKey), Skip = Name(Skip),
        };
    }
}
