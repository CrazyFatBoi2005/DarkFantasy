#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.IO;
using DarkFantasy.Net;
using DarkFantasy.Voice;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.Tests
{
    /// <summary>Explicit command-line local two-process proof, absent from release builds.</summary>
    public sealed class PortalSessionProbe : MonoBehaviour
    {
        bool host, started, sawHub, sawProgress, sawRunning;
        int step;
        float since, deadline;
        string destination;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, "-portal-proof");
            if (flag < 0 || flag + 2 >= args.Length) return;
            var go = new GameObject("Portal session proof");
            DontDestroyOnLoad(go);
            var probe = go.AddComponent<PortalSessionProbe>();
            probe.host = args[flag + 1] == "host";
            probe.destination = args[flag + 2];
            probe.deadline = Time.realtimeSinceStartup + 90f;
        }
        void Update()
        {
            try { Tick(); }
            catch (Exception error) { Finish("FAIL: " + error, 1); }
        }
        void Tick()
        {
            var voice = FindAnyObjectByType<VoiceRuntime>();
            if (voice != null) voice.enabled = false;
            if (Time.realtimeSinceStartup > deadline) throw new TimeoutException("step " + step + " scene " + SceneManager.GetActiveScene().name);
            var manager = NetworkManager.Singleton;
            if (manager == null || LobbyState.Instance == null) return;
            if (!started)
            {
                // Give the ordinary bootstrap time to bind approval and lifecycle callbacks.
                if (Time.realtimeSinceStartup < (host ? 2f : 4f)) return;
                started = true;
                if (host) LobbyState.StartHost(17877);
                else LobbyState.StartClient("127.0.0.1", 17877);
                return;
            }
            var portal = HubPortal.Instance;
            if (!host)
            {
                sawHub |= SceneManager.GetActiveScene().name == PortalSessionFlow.HubScene && NetPlayer.All.Count == 2;
                sawProgress |= portal != null && portal.Progress > 0.1f;
                sawRunning |= MazeGame.Instance != null && MazeGame.Instance.Phase == RoundPhase.Running && NetPlayer.All.Count == 2;
                if (sawRunning && SceneManager.GetActiveScene().name == "Lobby" && !manager.IsListening)
                {
                    Require(sawHub && sawProgress, "Client sees hub peers and replicated countdown");
                    Finish("PASS: client synchronized into host hub, saw both bodies and portal progress, entered running Maze, recovered to Lobby on host disconnect.", 0);
                }
                return;
            }
            if (step == 0)
            {
                if (portal == null || !portal.IsSpawned || NetPlayer.All.Count != 2 || !PortalSessionFlow.Instance.HubLoaded) return;
                foreach (ulong id in manager.ConnectedClientsIds)
                    if (!PortalSessionFlow.Instance.IsSynchronized(id)) return;
                // Let HubPortal place the new body before applying proof teleports.
                since = Time.realtimeSinceStartup;
                step = 1;
            }
            else if (step == 1)
            {
                if (Time.realtimeSinceStartup - since < 0.5f) return;
                NetPlayer.Local.Teleport(new Vector3(-25f, 0.5f, -0.8f), Quaternion.identity);
                since = Time.realtimeSinceStartup;
                step = 2;
            }
            else if (step == 2)
            {
                if (Time.realtimeSinceStartup - since < 1f) return;
                Require(portal.Progress == 0f && portal.Present == 1 && portal.Total == 2, "One body outside blocks launch");
                Remote(manager).Teleport(new Vector3(-25f, 0.5f, 0.8f), Quaternion.identity);
                step = 3;
            }
            else if (step == 3)
            {
                if (portal.Progress < 0.3f) return;
                Remote(manager).Teleport(new Vector3(-22f, 0.1f, 0f), Quaternion.identity);
                step = 4;
            }
            else if (step == 4)
            {
                if (portal.Progress != 0f) return;
                Require(!LobbyState.Instance.Started, "Remote owner exit cancels countdown");
                Remote(manager).Teleport(new Vector3(-25f, 0.5f, 0.8f), Quaternion.identity);
                step = 5;
            }
            else if (step == 5)
            {
                if (MazeGame.Instance == null || MazeGame.Instance.Phase != RoundPhase.Running || NetPlayer.All.Count != 2) return;
                int monsters = 0;
                foreach (var player in NetPlayer.All) if (player.IsMonster) monsters++;
                Require(monsters == 1, "One monster assigned after both clients load");
                since = Time.realtimeSinceStartup;
                step = 6;
            }
            else if (step == 6)
            {
                if (Time.realtimeSinceStartup - since < 3f) return;
                LobbyState.Disconnect();
                step = 7;
            }
            else if (step == 7 && SceneManager.GetActiveScene().name == "Lobby" && !manager.IsListening)
                Finish("PASS: two peers synchronized, missing body blocked portal, remote exit cancelled timer, both loaded Maze and roles initialized, host shutdown returned to Lobby.", 0);
        }
        static NetPlayer Remote(NetworkManager manager)
        {
            foreach (var player in NetPlayer.All) if (player.OwnerClientId != manager.LocalClientId) return player;
            throw new InvalidOperationException("Missing remote body");
        }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        void Finish(string result, int code)
        {
            enabled = false;
            File.WriteAllText(destination, result + "\n");
            Debug.Log("[PortalSessionProbe] " + result);
            Application.Quit(code);
        }
    }
}
#endif
