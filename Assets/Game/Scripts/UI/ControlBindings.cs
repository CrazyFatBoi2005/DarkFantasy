using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DarkFantasy.UI
{
    /// <summary>Project overrides shared by input readers and the labels that describe them.</summary>
    public static class ControlBindings
    {
        public enum Action
        {
            Map, Back, MapPan, MapPing, Take, Throw, Inspect, Equipment, SkipHint,
            Forward, Left, Backward, Right, Jump, Sprint, Crouch, AttachSkull,
            Orb, Dialogue, VoteYes, VoteNo, Microphone, MenuPrevious, MenuNext, MenuConfirm, InspectRotate, DialogueMotion, VoicePanel, ShopPrevious, ShopNext, DetachSkull, PlacementTilt, PlacementSnap, StationPrevious, StationNext
        }

        [Serializable] private sealed class Entry { public string action; public string control; }
        [Serializable] private sealed class Config { public Entry[] bindings; }
        private static Dictionary<Action, string> overrides;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => overrides = null;

        private static void LoadOverrides()
        {
            if (overrides != null) return;
            overrides = new Dictionary<Action, string>();
            var asset = Resources.Load<TextAsset>("Input/ControlBindings");
            if (asset)
            {
                try
                {
                    foreach (var entry in JsonUtility.FromJson<Config>(asset.text)?.bindings ?? Array.Empty<Entry>())
                        if (entry != null && Enum.TryParse(entry.action, true, out Action id) && !string.IsNullOrEmpty(entry.control))
                            overrides[id] = entry.control;
                }
                catch (ArgumentException)
                {
                    Debug.LogWarning("Input/ControlBindings.json is invalid. Using the project's default controls.");
                }
            }
        }

        private static string Override(Action action)
        {
            LoadOverrides();
            return overrides.TryGetValue(action, out var value) ? value : null;
        }

        // Explicit player-facing bindings take precedence over an unassigned diagnostic shortcut.
        public static bool UnboundShortcutPressed(UnityEngine.InputSystem.Controls.KeyControl key)
        {
            if (!key.wasPressedThisFrame) return false;
            LoadOverrides();
            foreach (var value in overrides.Values)
                if (Enum.TryParse(value, true, out Key assigned) && assigned == key.keyCode) return false;
            return true;
        }

        public static Key KeyFor(Action action, Key fallback)
            => Enum.TryParse(Override(action), true, out Key key) && key > Key.None && key < Key.IMESelected && Enum.IsDefined(typeof(Key), key)
                ? key : fallback;

        public static Key DialogueMotion => KeyFor(Action.DialogueMotion, Key.M);
        public static Key VoicePanel => KeyFor(Action.VoicePanel, Key.F2);
        public static Key Back => KeyFor(Action.Back, Key.Escape);
        public static Key MenuPrevious => KeyFor(Action.MenuPrevious, Key.UpArrow);
        public static Key MenuNext => KeyFor(Action.MenuNext, Key.DownArrow);
        public static Key MenuConfirm => KeyFor(Action.MenuConfirm, Key.Enter);
        public static bool ConfirmPressed(Keyboard keyboard)
            => keyboard[MenuConfirm].wasPressedThisFrame
                || (MenuConfirm == Key.Enter && keyboard.numpadEnterKey.wasPressedThisFrame);

        public static string MenuNavigation => Name(MenuPrevious) + " " + Name(MenuNext);

        public static int MouseFor(Action action, int fallback)
        {
            switch (Override(action))
            {
                case "LeftMouse": return 0;
                case "RightMouse": return 1;
                case "MiddleMouse": return 2;
                default: return fallback;
            }
        }

        public static string MouseName(int button) => button == 0 ? "LMB" : button == 1 ? "RMB" : "MMB";

        public static string HintLabel(string token)
        {
            if (!token.StartsWith("@", StringComparison.Ordinal)) return token;
            int separator = token.IndexOf('|');
            if (separator < 2) return token;
            if (!Enum.TryParse(token.Substring(1, separator - 1), true, out Action action)
                || !Enum.TryParse(token.Substring(separator + 1), true, out Key fallback)) return token;
            return Name(KeyFor(action, fallback));
        }

        public static string Name(Key key)
        {
            switch (key)
            {
                case Key.LeftCtrl: case Key.RightCtrl: return "Ctrl";
                case Key.LeftShift: case Key.RightShift: return "Shift";
                case Key.NumpadEnter: return "Enter";
                case Key.Escape: return "Esc";
                case Key.UpArrow: return "↑";
                case Key.DownArrow: return "↓";
                case Key.LeftArrow: return "←";
                case Key.RightArrow: return "→";
                default: return key.ToString();
            }
        }
    }
}
