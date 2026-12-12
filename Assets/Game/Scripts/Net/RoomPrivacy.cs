using System;
using UnityEngine;

namespace DarkFantasy.Net
{
    /// <summary>Room credentials stay usable while their on-screen representation is hidden.</summary>
    public static class RoomPrivacy
    {
        const string Preference = "DarkFantasy.StreamerMode";
        public static bool Enabled
        {
            get => PlayerPrefs.GetInt(Preference, 0) != 0;
            set { PlayerPrefs.SetInt(Preference, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static string Display(string code, bool hidden) =>
            string.IsNullOrEmpty(code) ? "" : hidden ? "******" : code;

        // SDK failures may embed credentials, including failures recorded before privacy was enabled.
        public static string SafeStatus(string status)
        {
            switch (status)
            {
                case "": case null: return "";
                case SessionLauncher.StatusSigningIn: case SessionLauncher.StatusCreating: case SessionLauncher.StatusJoining:
                case SessionLauncher.StatusHosting: case SessionLauncher.StatusJoined: case SessionLauncher.StatusNeedCode:
                case SessionLauncher.StatusAlreadyConnected: case SessionLauncher.StatusUnavailable: case SessionLauncher.StatusMismatch:
                case SessionLauncher.StatusNotLinked: return status;
                default: return "connection unavailable";
            }
        }

        public static string Redact(string status, bool hidden, params string[] secrets)
        {
            if (string.IsNullOrEmpty(status) || !hidden) return status ?? "";
            foreach (string secret in secrets)
            {
                if (string.IsNullOrEmpty(secret)) continue;
                int start = 0;
                int index;
                while ((index = status.IndexOf(secret, start, StringComparison.OrdinalIgnoreCase)) >= 0)
                {
                    status = status.Remove(index, secret.Length).Insert(index, "******");
                    start = index + 6;
                }
            }
            return status;
        }
    }
}
