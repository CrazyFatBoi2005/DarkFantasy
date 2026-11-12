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
        private bool gotPing, visualProbe;
        private bool surfaceReceived, objectReceived;
        private double surfaceAt, objectAt;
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
            probe.visualProbe = Array.IndexOf(args,"--map-visual-probe") >= 0;
            if (probe.visualProbe) Application.runInBackground = true;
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
            if (visualProbe)
            {
                yield return RunVisualProbe(manager,session,player);
                yield break;
            }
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
        private IEnumerator RunVisualProbe(NetworkManager manager,MapSession session,NetPlayer player)
        {
            bool host = role == "host";
            player.transform.position = host ? new Vector3(-6,0,-6) : new Vector3(-9,0,-6.7f);
            var camera = player.GetComponentInChildren<Camera>();
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(-5.6f,1,-3.8f)-camera.transform.position);
            double until = Time.realtimeSinceStartupAsDouble+25;
            while (NetPlayer.All.Count < 2 && Time.realtimeSinceStartupAsDouble < until) yield return null;
            if (NetPlayer.All.Count < 2) { Finish(false,"Missing second player"); yield break; }
            yield return new WaitForSecondsRealtime(1);
            if (host)
            {
                var floorPoint = new Vector3(-4.7f,0,-3.7f);
                session.RequestWorldPing(camera.transform.position,(floorPoint-camera.transform.position).normalized);
                yield return new WaitForSecondsRealtime(1.65f);
                var crate = FindAnyObjectByType<MapPingTarget>();
                if (!crate) { Finish(false,"Missing crate"); yield break; }
                session.RequestWorldPing(camera.transform.position,(crate.transform.position-camera.transform.position).normalized);
                yield return new WaitForSecondsRealtime(2.4f);
                Finish(surfaceReceived && objectReceived,"surface="+surfaceReceived+" object="+objectReceived);
                yield break;
            }
            NetPlayer remote = NetPlayer.All.Find(other => other && !other.IsOwner);
            var animator = remote ? remote.GetComponentInChildren<Animator>() : null;
            var arm = animator && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.LeftUpperArm) : null;
            if (!arm) { Finish(false,"Remote humanoid left arm unavailable"); yield break; }
            var rest = arm.localRotation;
            float surfaceAngle = 0, objectAngle = 0;
            bool surfaceCaptured = false, objectCaptured = false;
            until = Time.realtimeSinceStartupAsDouble+12;
            while (Time.realtimeSinceStartupAsDouble < until)
            {
                yield return new WaitForEndOfFrame();
                double now = Time.realtimeSinceStartupAsDouble;
                float angle = Quaternion.Angle(rest,arm.localRotation);
                if (surfaceReceived && now-surfaceAt < .7)
                {
                    surfaceAngle = Mathf.Max(surfaceAngle,angle);
                    if (!surfaceCaptured && now-surfaceAt > .28)
                    { ScreenCapture.CaptureScreenshot(report+".surface.png"); surfaceCaptured = true; }
                }
                if (objectReceived && now-objectAt < .7)
                {
                    objectAngle = Mathf.Max(objectAngle,angle);
                    if (!objectCaptured && now-objectAt > .28)
                    { ScreenCapture.CaptureScreenshot(report+".object.png"); objectCaptured = true; }
                }
                if (objectCaptured && now-objectAt > .9) break;
            }
            bool pass = surfaceReceived && objectReceived && surfaceAngle > 12 && objectAngle > 12;
            Finish(pass,$"surface={surfaceReceived} object={objectReceived} surfaceArm={surfaceAngle:F1} objectArm={objectAngle:F1}");
        }

        private void OnPing(MapSession.Ping ping)
        {
            gotPing = true;
            if (!visualProbe || !ping.IsWorld) return;
            if (ping.IsObject && ping.Target)
            { objectReceived = true; objectAt = Time.realtimeSinceStartupAsDouble; }
            else if (!ping.IsObject)
            { surfaceReceived = true; surfaceAt = Time.realtimeSinceStartupAsDouble; }
        }
        private void Finish(bool passed, string detail)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(report));
            File.WriteAllText(report,(passed ? "PASS " : "FAIL ")+role+" "+detail);
            Debug.Log("[MapProbe] "+(passed ? "PASS " : "FAIL ")+detail);
            Application.Quit(passed ? 0 : 2);
        }
    }
}
