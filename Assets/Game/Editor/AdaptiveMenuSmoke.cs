using System;
using System.IO;
using DarkFantasy.Net;
using DarkFantasy.UI;
using DarkFantasy.Voice;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    /// <summary>Batch-only integration smoke check; uses local Direct IP, never Relay or microphones.</summary>
    [InitializeOnLoad]
    public static class AdaptiveMenuSmoke
    {
        const string Key = "DarkFantasy.MenuSmokeStep";
        static AdaptiveMenuSmoke() { EditorApplication.update += Tick; }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run this check in batch mode.");
            AdaptiveMenuReview.CaptureAll();
            AdaptiveMenuReview.CaptureReveal();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Lobby.unity");
            SessionState.SetInt(Key, 5);
            SessionState.SetFloat(Key + "deadline", (float)EditorApplication.timeSinceStartup + 90f);
            EditorApplication.isPlaying = true;
        }

        static void Tick()
        {
            int step = SessionState.GetInt(Key, -1);
            if (step < 0) return;
            try
            {
                if (EditorApplication.timeSinceStartup > SessionState.GetFloat(Key + "deadline", 0f))
                    throw new TimeoutException("Menu integration smoke timed out at step " + step);
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling) return;
                var menu = Object.FindAnyObjectByType<AdaptiveMainMenu>();
                if (menu == null || menu.MenuCanvas == null) return;
                var voice = Object.FindAnyObjectByType<VoiceRuntime>();
                if (voice != null) voice.enabled = false;
                switch (step)
                {
                    case 5:
                        if (!AdaptiveMainMenu.IsOpen) return;
                        SessionState.SetFloat(Key + "revealEnd", Time.unscaledTime + 2.65f);
                        SessionState.SetInt(Key, 6);
                        break;
                    case 6:
                        if (Time.unscaledTime < SessionState.GetFloat(Key + "revealEnd", 0f)) return;
                        foreach (var label in menu.MenuCanvas.GetComponentsInChildren<TerminalText>())
                            Require(!label.IsRevealing, "Entire menu finishes within 2.65 seconds");
                        SessionState.SetInt(Key, 0);
                        break;
                    case 0:
                        if (!AdaptiveMainMenu.IsOpen) return;
                        foreach (var label in menu.MenuCanvas.GetComponentsInChildren<TerminalText>())
                            Require(label.text != null, "Logical text survives animated rendering");
                        string originalLanguage = PlayerPrefs.GetString(AdaptiveMainMenu.LanguagePreference, "");
                        SessionState.SetString(Key + "language", originalLanguage);
                        Click(menu, "Language ru");
                        Require(menu.Language == "ru" && PlayerPrefs.GetString(AdaptiveMainMenu.LanguagePreference) == "ru", "Russian language preference");
                        Click(menu, "Settings");
                        Require(menu.MenuCanvas.transform.Find("Safe area/Design frame 1460x820/Page Settings") != null, "Settings page");
                        Click(menu, "Back");
                        Click(menu, "Controls");
                        Click(menu, "Back");
                        Click(menu, "Quit");
                        Click(menu, "Cancel quit");
                        Click(menu, "Play");
                        menu.MenuCanvas.GetComponentInChildren<InputField>().text = "Ёжик";
                        Click(menu, "Language en");
                        Require(menu.Language == "en" && menu.MenuCanvas.GetComponentInChildren<InputField>().text == "Ёжик", "Name survives language switch");
                        var target = FindInput(menu, "Connection target");
                        target.text = "ABC123";
                        Click(menu, "Language ru");
                        Require(FindInput(menu, "Connection target").text == "ABC123", "Join code survives language switch");
                        bool previousPrivacy = RoomPrivacy.Enabled;
                        try
                        {
                            RoomPrivacy.Enabled = true;
                            menu.SetLanguage("en", false);
                            var hiddenTarget = FindInput(menu, "Connection target");
                            hiddenTarget.ForceLabelUpdate();
                            Require(hiddenTarget.text == "ABC123" && hiddenTarget.contentType == InputField.ContentType.Password,
                                "Streamer mode keeps usable code behind password input");
                            Require(!hiddenTarget.textComponent.text.Contains("ABC123"), "Input label cannot reveal room code");
                            Require(menu.MenuCanvas.transform.Find("Safe area/Design frame 1460x820/Streamer privacy") != null,
                                "Privacy control available before hosting");
                            var reviewLabels = menu.MenuCanvas.GetComponentsInChildren<TerminalText>();
                            try
                            {
                                foreach (var label in reviewLabels) { label.ReviewStep = int.MaxValue; label.SetVerticesDirty(); }
                                foreach (var character in menu.MenuCanvas.GetComponentsInChildren<MenuCharacterArt>())
                                    character.RenderReviewFrame(0f, character.name == "Host room", true);
                                AdaptiveMenuReview.CaptureLivePortrait(menu, "streamer-join.png");
                                Directory.CreateDirectory("output/menu-review/lowpoly-choice-motion");
                                for (int artFrame = 0; artFrame < 48; artFrame++)
                                {
                                    string activeChoice = artFrame < 24 ? "Host room" : "Join room";
                                    UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(Find(menu, activeChoice).gameObject);
                                    foreach (var character in menu.MenuCanvas.GetComponentsInChildren<MenuCharacterArt>())
                                        character.RenderReviewFrame(artFrame / 12f, character.name == activeChoice);
                                    AdaptiveMenuReview.CaptureLivePortrait(menu, $"lowpoly-choice-motion/{artFrame:D3}.png", 960, 540);
                                }

                            }
                            finally
                            {
                                foreach (var label in reviewLabels) { label.ReviewStep = -1; label.SetVerticesDirty(); }
                            }
                        }
                        finally
                        {
                            RoomPrivacy.Enabled = previousPrivacy;
                            menu.SetLanguage("ru", false);
                        }
                        Click(menu, "Transport");
                        Click(menu, "Host room");
                        SessionState.SetInt(Key, 1);
                        break;
                    case 1:
                        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient) return;
                        if (menu.MenuCanvas.GetComponentInChildren<Button>() == null) return;
                        var ready = Find(menu, "Ready");
                        if (ready == null) return;
                        foreach (var roomLabel in menu.MenuCanvas.GetComponentsInChildren<TerminalText>())
                            if (roomLabel.IsRevealing) return;
                        AdaptiveMenuReview.CaptureLivePortrait(menu, "room-current.png");
                        menu.Show(AdaptiveMainMenu.Page.Main);
                        SessionState.SetInt(Key, 7);
                        break;
                    case 7:
                        if (menu.Portrait.Source != NetPlayer.Local.transform || menu.Portrait.RevealAge < 2.65f) return;
                        Require(menu.Portrait.LastGlyphCount > 40, "Animated player portrait is nonempty: " + menu.Portrait.Diagnostics);
                        Require(NetPlayer.All.Count == 1, "Portrait does not clone network players");
                        var headHide = NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.HeadSelfHide>();
                        Require(headHide.HeadBone.localScale.sqrMagnitude < 0.001f, "Portrait preserves hidden source head");
                        menu.Portrait.CaptureReviewFrame(0f);
                        AdaptiveMenuReview.CaptureLivePortrait(menu);
                        System.IO.Directory.CreateDirectory("output/menu-review/portrait-motion");
                        for (int frame = 0; frame < 48; frame++)
                        {
                            menu.Portrait.CaptureReviewFrame(frame / 12f);
                            AdaptiveMenuReview.CaptureLivePortrait(menu, $"portrait-motion/{frame:D3}.png", 960, 540);
                        }
                        Require(Cursor.lockState == CursorLockMode.None, "Menu retains pointer");
                        if (NetPlayer.Local != null)
                            Require(!NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>().enabled, "Gameplay input blocked behind menu");
                        menu.Show(AdaptiveMainMenu.Page.Room);
                        Find(menu, "Ready").onClick.Invoke();
                        SessionState.SetInt(Key, 2);
                        break;
                    case 2:
                        if (!LobbyState.Instance.LocalReady) return;
                        Require(Find(menu, "Start game").interactable, "Host can start once ready");
                        Click(menu, "Choose scene");
                        Require(LobbyState.Instance.gameScene == "Playground", "Scene selection");
                        Click(menu, "Choose scene");
                        Click(menu, "Start game");
                        SessionState.SetInt(Key, 3);
                        break;
                    case 3:
                        if (SceneManager.GetActiveScene().name != "Maze" || AdaptiveMainMenu.IsOpen) return;
                        Require(!menu.MenuCanvas.gameObject.activeSelf, "Menu hidden after game starts");
                        Require(!NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>().DebugOverlayVisible,
                            "Network gameplay has no movement telemetry window by default");
                        Require(!menu.Portrait.HasVisualResources, "Portrait capture resources released when menu closes");
                        LobbyState.Disconnect();
                        string previousLanguage = SessionState.GetString(Key + "language", "");
                        if (string.IsNullOrEmpty(previousLanguage)) PlayerPrefs.DeleteKey(AdaptiveMainMenu.LanguagePreference);
                        else PlayerPrefs.SetString(AdaptiveMainMenu.LanguagePreference, previousLanguage);
                        PlayerPrefs.Save();
                        Directory.CreateDirectory("output/menu-review");
                        File.WriteAllText("output/menu-review/integration.txt", "PASS: terminal runtime bootstrap, RU/EN switch and persistence, Cyrillic name and join-code retention, settings/controls/quit navigation, Direct host, cursor/input blocking, ready, scene choice, streamer password input and retained code, dim animated player portrait, no duplicate NetPlayer, original head hidden, Start -> Maze, menu hides and portrait resources release, disconnect. Voice disabled in this test. Relay and remote peers not tested.\n");
                        SessionState.SetInt(Key, -1);
                        Debug.Log("[AdaptiveMenuSmoke] PASS");
                        EditorApplication.Exit(0);
                        break;
                }
            }
            catch (Exception error)
            {
                SessionState.SetInt(Key, -1);
                Directory.CreateDirectory("output/menu-review");
                File.WriteAllText("output/menu-review/integration.txt", "FAIL: " + error);
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        static InputField FindInput(AdaptiveMainMenu menu, string name)
        {
            foreach (var input in menu.MenuCanvas.GetComponentsInChildren<InputField>())
                if (input.name == name) return input;
            throw new InvalidOperationException("Missing input " + name);
        }

        static Button Find(AdaptiveMainMenu menu, string name)
        {
            foreach (var button in menu.MenuCanvas.GetComponentsInChildren<Button>())
                if (button.name == name) return button;
            return null;
        }
        static void Click(AdaptiveMainMenu menu, string name)
        {
            var button = Find(menu, name);
            Require(button != null && button.interactable, "Enabled button " + name);
            button.onClick.Invoke();
        }
        static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
