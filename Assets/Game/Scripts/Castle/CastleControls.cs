using DarkFantasy.Hints;
using DarkFantasy.Items;
using DarkFantasy.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using Bindings = DarkFantasy.UI.ControlBindings;

namespace DarkFantasy.Castle
{
    /// <summary>Key names as shown to the player. Plain strings so the lines table can be tested without Unity.</summary>
    public struct CastleKeyNames
    {
        public string Move, Jump, Sprint, Crouch, Take, Throw, Skeleton, Inspect, Equipment, Orb, Dialogue, VoteYes, VoteNo, Skip;

        /// <summary>Default names used by tests and as a fallback; they equal the project's bindings.</summary>
        public static CastleKeyNames Default => new CastleKeyNames
        {
            Move = "W A S D", Jump = "Space", Sprint = "Shift", Crouch = "Ctrl", Take = "E", Throw = "Q", Skeleton = "E", Inspect = "R",
            Equipment = "Tab", Orb = "F", Dialogue = "F", VoteYes = "Enter", VoteNo = "Backspace", Skip = "X",
        };

        /// <summary>Authoring tokens for world prompts resolved against active bindings when displayed.</summary>
        public static CastleKeyNames WorldText => new CastleKeyNames
        {
            Jump = "@Jump|Space", Sprint = "@Sprint|LeftShift", Crouch = "@Crouch|LeftCtrl",
            Take = "@Take|E", Throw = "@Throw|Q", Inspect = "@Inspect|R", Equipment = "@Equipment|Tab", Orb = "@Orb|F",
        };
    }

    /// <summary>
    /// Resolves the project bindings used by castle prompts, with scene and player defaults where applicable.
    /// </summary>
    public static class CastleControls
    {
        /// <summary>PlayerBodyMover: <c>keyboard.spaceKey</c>.</summary>
        public static Key JumpKey => Bindings.KeyFor(Bindings.Action.Jump, Key.Space);
        /// <summary>PlayerBodyMover: <c>keyboard.leftShiftKey</c>.</summary>
        public static Key SprintKey => Bindings.KeyFor(Bindings.Action.Sprint, Key.LeftShift);
        /// <summary>StealthTarget (the crouch/crawl and sneak): <c>keyboard.leftCtrlKey</c>.</summary>
        public static Key CrouchKey => Bindings.KeyFor(Bindings.Action.Crouch, Key.LeftCtrl);
        /// <summary>SkeletonBody.Update: <c>keys.eKey</c> (attach the loose skull to the body).</summary>
        public static Key SkeletonKey => Bindings.KeyFor(Bindings.Action.AttachSkull, Key.E);
        /// <summary>ItemInspectionInput.Update: <c>rKey</c>.</summary>
        public static Key InspectKey => Bindings.KeyFor(Bindings.Action.Inspect, Key.R);
        /// <summary>PlayerEquipmentPanel.Update: <c>tabKey</c>.</summary>
        public static Key EquipmentKey => Bindings.KeyFor(Bindings.Action.Equipment, Key.Tab);
        /// <summary>The orb (NecromancerOrb) reads this constant.</summary>
        public static Key OrbKey => Bindings.KeyFor(Bindings.Action.Orb, Key.F);
        /// <summary>DialogueInteractor.interactKey default (no public accessor exists, the field is private).</summary>
        public static Key DialogueKey => Bindings.KeyFor(Bindings.Action.Dialogue, Key.F);
        /// <summary>Hides the lab's instruction panel (lab only).</summary>
        public const Key LabHelpKey = Key.H;
        /// <summary>The return vote (CastleSessionRuntime) reads these constants.</summary>
        public static Key VoteYesKey => Bindings.KeyFor(Bindings.Action.VoteYes, Key.Enter);
        public static Key VoteNoKey => Bindings.KeyFor(Bindings.Action.VoteNo, Key.Backspace);
        /// <summary>ItemHands.takeKey default, used only when no local body exists.</summary>
        public const Key TakeFallback = Key.E;

        public static string Name(Key key) => Bindings.Name(key);

        /// <summary>The take / put down / throw key of the local body, read from its <see cref="ItemHands"/>.</summary>
        public static Key Take
        {
            get
            {
                var local = NetPlayer.Local;
                var hands = local != null ? local.GetComponent<ItemHands>() : null;
                return hands != null ? hands.InteractionKey : Bindings.KeyFor(Bindings.Action.Take, TakeFallback);
            }
        }

        /// <summary>The throw key of the local body: its separate throw key, or the take key when throwing shares it.</summary>
        public static Key Throw
        {
            get
            {
                var local = NetPlayer.Local;
                var hands = local != null ? local.GetComponent<ItemHands>() : null;
                if (hands == null) return Bindings.KeyFor(Bindings.Action.Throw, ThrowFallback);
                return hands.ThrowKey != Key.None ? hands.ThrowKey : hands.InteractionKey;
            }
        }

        /// <summary>The shared player's throw key (ItemHands.throwKey on Player.prefab), used only when no local body exists.</summary>
        public const Key ThrowFallback = Key.Q;

        public static Key Skip { get { var d = HintDirector.Instance; return d != null ? d.SkipKey : Bindings.KeyFor(Bindings.Action.SkipHint, Key.X); } }

        public static CastleKeyNames Current() => new CastleKeyNames
        {
            Move = string.Join(" ", Name(Bindings.KeyFor(Bindings.Action.Forward, Key.W)), Name(Bindings.KeyFor(Bindings.Action.Left, Key.A)),
                Name(Bindings.KeyFor(Bindings.Action.Backward, Key.S)), Name(Bindings.KeyFor(Bindings.Action.Right, Key.D))),
            Jump = Name(JumpKey), Sprint = Name(SprintKey), Crouch = Name(CrouchKey), Take = Name(Take), Throw = Name(Throw),
            Skeleton = Name(SkeletonKey), Inspect = Name(InspectKey), Equipment = Name(EquipmentKey), Orb = Name(OrbKey),
            Dialogue = Name(DialogueKey), VoteYes = Name(VoteYesKey), VoteNo = Name(VoteNoKey), Skip = Name(Skip),
        };
    }
}
