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
            Application.targetFrameRate = 60;
            Time.captureDeltaTime = 1f / 60f;
            PortalSessionSetup.Install();
            AdaptiveMenuReview.CaptureAll();
            AdaptiveMenuReview.CaptureReveal();
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Game/Lobby.unity");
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
                        if (SceneManager.GetActiveScene().name != PortalSessionFlow.HubScene || HubPortal.Instance == null ||
                            !HubPortal.Instance.IsSpawned || NetPlayer.Local == null || !PortalSessionFlow.Instance.HubLoaded) return;
                        Require(!AdaptiveMainMenu.IsOpen, "Connection automatically enters hub");
                        Require(NetPlayer.All.Count == 1, "One network player in hub");
                        Require(NetPlayer.Local.transform.position.x < -9f, "Hub spawn avoids closed quest gates");
                        menu.SetSessionMenu(true);
                        SessionState.SetInt(Key, 7);
                        break;
                    case 7:
                        if (!AdaptiveMainMenu.IsOpen) return;
                        Require(Find(menu, "Ready") == null && Find(menu, "Start game") == null,
                            "Session page has no manual readiness or start bypass");
                        Require(!NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>().enabled,
                            "Session page blocks movement");
                        Click(menu, "Settings");
                        Click(menu, "Back");
                        Require(Find(menu, "Resume") != null, "Settings returns to session page");
                        foreach (var label in menu.MenuCanvas.GetComponentsInChildren<TerminalText>())
                        { label.ReviewStep = int.MaxValue; label.SetVerticesDirty(); }
                        AdaptiveMenuReview.CaptureLivePortrait(menu, "hub-session-menu.png");
                        foreach (var label in menu.MenuCanvas.GetComponentsInChildren<TerminalText>())
                        { label.ReviewStep = -1; label.SetVerticesDirty(); }
                        Click(menu, "Resume");
                        Require(NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>().enabled,
                            "Resume restores movement");
                        CaptureWorld("hub-current.png");
                        LobbyState.Instance.SetLocalReady(true);
                        LobbyState.Instance.StartGame();
                        Require(!LobbyState.Instance.Started, "Legacy ready/start cannot bypass portal");
                        var walking = NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>();
                        walking.Autopilot = true;
                        walking.AutoMove = Vector2.up;
                        SessionState.SetFloat(Key + "walkDeadline", (float)EditorApplication.timeSinceStartup + 20f);
                        SessionState.SetInt(Key, 12);
                        break;
                    case 12:
                        Require(EditorApplication.timeSinceStartup < SessionState.GetFloat(Key + "walkDeadline", 0f),
                            "Walking reaches portal without teleport/jump; " + WalkDiagnostics());
                        if (NetPlayer.Local.transform.position.x > -24.3f) return;
                        var arrived = NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>();
                        arrived.AutoMove = Vector2.zero;
                        arrived.Autopilot = false;
                        Require(NetPlayer.Local.transform.position.y > 0.3f, "Walked onto raised portal platform");
                        SessionState.SetInt(Key, 2);
                        break;
                    case 2:
                        if (HubPortal.Instance.Progress < 0.25f) return;
                        CaptureWorld("portal-countdown.png", new Vector3(-21f, 1.8f, 2.8f));
                        NetPlayer.Local.Teleport(new Vector3(-22f, 0.1f, 0f), Quaternion.Euler(0f, -90f, 0f));
                        SessionState.SetInt(Key, 8);
                        break;
                    case 8:
                        if (HubPortal.Instance.Progress > 0f) return;
                        Require(!LobbyState.Instance.Started, "Leaving portal cancels countdown");
                        NetPlayer.Local.Teleport(new Vector3(-25f, 0.5f, 0f), Quaternion.Euler(0f, -90f, 0f));
                        SessionState.SetInt(Key, 3);
                        break;
                    case 3:
                        if (SceneManager.GetActiveScene().name != "Maze" || AdaptiveMainMenu.IsOpen ||
                            MazeGame.Instance == null || MazeGame.Instance.Phase != RoundPhase.Running) return;
                        Require(!menu.MenuCanvas.gameObject.activeSelf, "Menu hidden after game starts");
                        Require(!NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>().DebugOverlayVisible,
                            "Network gameplay has no movement telemetry window by default");
                        Require(!menu.Portrait.HasVisualResources, "Portrait capture resources released when menu closes");
                        CaptureWorld("expedition-current.png");
                        LobbyState.Disconnect();
                        SessionState.SetInt(Key, 9);
                        break;
                    case 9:
                        if (SceneManager.GetActiveScene().name != "Lobby" || NetworkManager.Singleton == null || !AdaptiveMainMenu.IsOpen) return;
                        Require(!NetworkManager.Singleton.IsListening, "Shutdown returns to reusable connection screen");
                        SessionState.SetFloat(Key + "deadline", (float)EditorApplication.timeSinceStartup + 90f);
                        LobbyState.StartHost(17878);
                        SessionState.SetInt(Key, 10);
                        break;
                    case 10:
                        if (SceneManager.GetActiveScene().name != PortalSessionFlow.HubScene || !PortalSessionFlow.Instance.HubLoaded) return;
                        Require(NetPlayer.All.Count == 1, "Rehosting creates exactly one fresh player");
                        LobbyState.Disconnect();
                        SessionState.SetInt(Key, 11);
                        break;
                    case 11:
                        if (SceneManager.GetActiveScene().name != "Lobby" || NetworkManager.Singleton == null || NetworkManager.Singleton.IsListening) return;
                        string previousLanguage = SessionState.GetString(Key + "language", "");
                        if (string.IsNullOrEmpty(previousLanguage)) PlayerPrefs.DeleteKey(AdaptiveMainMenu.LanguagePreference);
                        else PlayerPrefs.SetString(AdaptiveMainMenu.LanguagePreference, previousLanguage);
                        PlayerPrefs.Save();
                        Directory.CreateDirectory("output/menu-review");
                        File.WriteAllText("output/menu-review/integration.txt", "PASS: terminal runtime bootstrap, RU/EN switch and persistence, Cyrillic name and join-code retention, settings/controls/quit navigation, Direct host, cursor/input blocking, streamer password input and retained code, automatic PortalFloor entry, one body, Escape session/settings/resume, no manual start bypass, walk from spawn onto portal platform, portal enter/exit/reset, portal -> Maze running, shutdown -> Lobby, rehost -> hub -> disconnect -> Lobby. Voice disabled in this test. Relay and remote peers not tested.\n");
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

        static string WalkDiagnostics()
        {
            var player = NetPlayer.Local;
            var mover = player.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>();
            string text = $"pos={player.transform.position} yaw={player.transform.eulerAngles.y} enabled={mover.enabled} auto={mover.Autopilot}/{mover.AutoMove} speed={mover.WalkSpeed} dt={Time.deltaTime} frame={Time.frameCount}";
            foreach (var hit in Physics.SphereCastAll(player.transform.position + Vector3.up, 0.3f, Vector3.left, 2f))
                if (!hit.collider.transform.IsChildOf(player.transform)) text += $" obstacle={hit.collider.name}@{hit.distance}";
            return text;
        }

        static void CaptureWorld(string file, Vector3? reviewPosition = null)
        {
            var camera = NetPlayer.Local.GetComponentInChildren<Camera>();
            var previous = camera.targetTexture;
            var previousPosition = camera.transform.position;
            var previousRotation = camera.transform.rotation;
            var active = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1280, 720, 24);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                if (reviewPosition.HasValue)
                {
                    camera.transform.position = reviewPosition.Value;
                    camera.transform.LookAt(new Vector3(-26f, 1.9f, 0f));
                }
                camera.targetTexture = rt;
                camera.Render();
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                File.WriteAllBytes("output/menu-review/" + file, pixels.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = previous;
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(rt);
                Object.Destroy(pixels);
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
