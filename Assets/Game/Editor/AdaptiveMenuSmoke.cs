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
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Lobby.unity");
            SessionState.SetInt(Key, 0);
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
                    case 0:
                        if (!AdaptiveMainMenu.IsOpen) return;
                        Click(menu, "Settings");
                        Require(menu.MenuCanvas.transform.Find("Safe area/Design frame 1460x820/Page Settings") != null, "Settings page");
                        Click(menu, "Back");
                        Click(menu, "Controls");
                        Click(menu, "Back");
                        Click(menu, "Quit");
                        Click(menu, "Cancel quit");
                        Click(menu, "Play");
                        Click(menu, "Transport");
                        Click(menu, "Host room");
                        SessionState.SetInt(Key, 1);
                        break;
                    case 1:
                        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsConnectedClient) return;
                        if (menu.MenuCanvas.GetComponentInChildren<Button>() == null) return;
                        var ready = Find(menu, "Ready");
                        if (ready == null) return;
                        Require(Cursor.lockState == CursorLockMode.None, "Menu retains pointer");
                        if (NetPlayer.Local != null)
                            Require(!NetPlayer.Local.GetComponent<DarkFantasy.Locomotion.PlayerZombieMover>().enabled, "Gameplay input blocked behind menu");
                        ready.onClick.Invoke();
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
                        LobbyState.Disconnect();
                        Directory.CreateDirectory("output/menu-review");
                        File.WriteAllText("output/menu-review/integration.txt", "PASS: runtime bootstrap, settings/controls/quit navigation, Direct host, ready, scene choice, Start -> Maze, menu hides, disconnect. Voice disabled in this test. Relay and remote peers not tested.\n");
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
