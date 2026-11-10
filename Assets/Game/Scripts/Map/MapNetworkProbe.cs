using System;
using System.Collections;
using System.IO;
using DarkFantasy.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.Map
{
    // Only runs in explicitly requested standalone verification processes.
    public sealed class MapNetworkProbe : MonoBehaviour
    {
        private string role, report;
        private bool gotPing;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args,"--map-probe");
            if (index < 0 || index + 2 >= args.Length) return;
            int campaign = Array.IndexOf(args, "--map-campaign");
            var session = FindFirstObjectByType<MapSession>();
            if (session && campaign >= 0 && campaign + 1 < args.Length) session.ConfigureCampaign(args[campaign + 1]);
            var probe = new GameObject("Map Network Probe").AddComponent<MapNetworkProbe>();
            probe.role = args[index+1]; probe.report = args[index+2];
            probe.StartCoroutine(probe.Run());
        }
        private IEnumerator Run()
        {
            yield return null;
            var manager = NetworkManager.Singleton;
            var session = FindFirstObjectByType<MapSession>();
            if (manager == null || session == null) { Finish(false,"Missing lab"); yield break; }
            session.PingReceived += OnPing;
            manager.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1",7796,"0.0.0.0");
            bool started = role == "host" ? manager.StartHost() : manager.StartClient();
            if (!started) { Finish(false,"Start failed"); yield break; }
            double until = Time.realtimeSinceStartupAsDouble + 25;
            while (NetPlayer.Local == null && Time.realtimeSinceStartupAsDouble < until) yield return null;
            if (NetPlayer.Local == null) { Finish(false,"No local player"); yield break; }
            var player = NetPlayer.Local;
            var controller = player.GetComponent<FirstPersonController>(); if (controller) controller.enabled = false;
            var capsule = player.GetComponent<CharacterController>(); if (capsule) capsule.enabled = false;
            player.transform.position = role == "host" ? new Vector3(-10,1,-10) : new Vector3(10,1,10);
            double finish = Time.realtimeSinceStartupAsDouble + (role == "host" ? 30 : 17);
            double next = 0;
            while (Time.realtimeSinceStartupAsDouble < finish)
            {
                if (role != "host" && Time.realtimeSinceStartupAsDouble > next)
                { next = Time.realtimeSinceStartupAsDouble + 1; session.RequestPing(1,new Vector2(12,-12)); }
                yield return null;
            }
            bool union = session.Exploration != null && session.Exploration.IsRevealed(0,new Vector2(-10,-10))
                && session.Exploration.IsRevealed(0,new Vector2(10,10));
            bool hidden = session.Exploration != null && !session.Exploration.IsRevealed(1,new Vector2(12,-12));
            bool circles = false;
            if (session.Exploration != null)
            {
                bool first = false, second = false;
                foreach (var circle in session.Exploration.Circles)
                {
                    if ((int)circle.w != 0) continue;
                    first |= MapExploration.InCircle(new Vector2(-10,-10),new Vector2(circle.x,circle.y),circle.z);
                    second |= MapExploration.InCircle(new Vector2(10,10),new Vector2(circle.x,circle.y),circle.z);
                }
                circles = first && second;
            }
            Finish(union && hidden && gotPing && circles,"circles="+circles+" "+"union="+union+" hidden="+hidden+" ping="+gotPing+" clients="+NetPlayer.All.Count);
        }
        private void OnPing(MapSession.Ping ping) { gotPing = true; }
        private void Finish(bool passed, string detail)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            File.WriteAllText(report,(passed ? "PASS " : "FAIL ")+role+" "+detail);
            Debug.Log("[MapProbe] "+(passed ? "PASS " : "FAIL ")+detail);
            Application.Quit(passed ? 0 : 2);
        }
    }
}
