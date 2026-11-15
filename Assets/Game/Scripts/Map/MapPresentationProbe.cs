#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using DarkFantasy.Net;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace DarkFantasy.Map
{
    // Explicit development-only harness. Normal play never creates a probe or changes the camera.
    public sealed class MapPresentationProbe : MonoBehaviour
    {
        private string role, report, frames;
        private int capturedFrames, visibleFrames;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, "--map-reading-probe");
            if (index < 0 || index + 2 >= args.Length) return;
            var session = FindAnyObjectByType<MapSession>();
            if (session) session.ConfigureCampaign("map-reading-" + DateTime.UtcNow.ToString("yyyyMMdd"));
            var probe = new GameObject("Map presentation verification").AddComponent<MapPresentationProbe>();
            probe.role = args[index + 1]; probe.report = Path.GetFullPath(args[index + 2]);
            probe.frames = Path.Combine(Path.GetDirectoryName(probe.report), probe.role + "-frames");
            Directory.CreateDirectory(probe.frames); Application.runInBackground = true;
            Application.targetFrameRate = 30; QualitySettings.vSyncCount = 0; Screen.SetResolution(960, 540, false);
            probe.StartCoroutine(probe.Run());
        }
        private IEnumerator Run()
        {
            yield return null;
            var session = FindAnyObjectByType<MapSession>(); var network = NetworkManager.Singleton;
            if (!session || !network) { Finish(false, "lab missing"); yield break; }
            if (role == "offline") { yield return Offline(session); yield break; }
            network.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", 7796, "0.0.0.0");
            bool started = role == "host" ? network.StartHost() : network.StartClient();
            if (!started) { Finish(false, "network start failed"); yield break; }
            double until = Time.realtimeSinceStartupAsDouble + 30;
            while (!NetPlayer.Local && Time.realtimeSinceStartupAsDouble < until) yield return null;
            if (!NetPlayer.Local) { Finish(false, "no local player"); yield break; }
            var player = NetPlayer.Local;
            var move = player.GetComponent<FirstPersonController>(); if (move) move.enabled = false;
            var capsule = player.GetComponent<CharacterController>(); if (capsule) capsule.enabled = false;
            player.transform.position = role == "host" ? new Vector3(-6, 0, -6) : new Vector3(-8, 0, -4);
            if (role == "host")
            {
                until = Time.realtimeSinceStartupAsDouble + 25;
                while (network.ConnectedClientsIds.Count < 2 && Time.realtimeSinceStartupAsDouble < until) yield return null;
                if (network.ConnectedClientsIds.Count < 2) { Finish(false, "second player absent"); yield break; }
                yield return new WaitForSecondsRealtime(2);
                var view = player.GetComponent<PlayerMapView>();
                if (!view) { Finish(false, "local map absent"); yield break; }
                view.Open(); yield return new WaitForSecondsRealtime(1);
                bool screenWasReady = view.IsScreenReady;
                float gripError = player.GetComponent<MapReadingPresentation>().MaximumGripError;
                bool ready = screenWasReady && gripError < .04f;
                yield return new WaitForSecondsRealtime(4);
                view.ConfigureLabView(1, 1, 0);
                yield return new WaitForSecondsRealtime(4);
                view.ConfigureLabView(0, 1, 0);
                yield return new WaitForSecondsRealtime(4);
                view.NotifyDamage(); bool cancelled = !view.IsOpen && !PlayerMapView.Blocks(view);
                yield return new WaitForSecondsRealtime(1);
                Finish(ready && cancelled, "screen=" + screenWasReady + " grip=" + gripError + " ready=" + ready + " immediateCancel=" + cancelled); yield break;
            }
            NetPlayer remote = null;
            until = Time.realtimeSinceStartupAsDouble + 25;
            while (!remote && Time.realtimeSinceStartupAsDouble < until)
            {
                remote = NetPlayer.All.Find(other => other && !other.IsOwner); yield return null;
            }
            if (!remote) { Finish(false, "remote player absent"); yield break; }
            var camera = player.GetComponentInChildren<Camera>();
            // Use a clear observer angle; rotating the normal lens backwards clips its own skull.
            camera.transform.position = remote.transform.position + new Vector3(1.8f, 1.8f, -2.2f);
            camera.transform.rotation = Quaternion.LookRotation(remote.transform.position + new Vector3(0, 1.15f, .45f) - camera.transform.position);
            bool seen = false, returned = false, sawSelectedFloor = false;
            until = Time.realtimeSinceStartupAsDouble + 22;
            while (Time.realtimeSinceStartupAsDouble < until)
            {
                var reading = remote.GetComponent<MapReadingPresentation>();
                if (reading && reading.IsReading && reading.ScreenReady && reading.HasSheet)
                {
                    if (!seen) { yield return new WaitForEndOfFrame(); Capture("remote-reading"); }
                    seen = true;
                    if (reading.SelectedFloor == 1 && !sawSelectedFloor)
                    { yield return new WaitForEndOfFrame(); Capture("remote-selected-floor"); sawSelectedFloor = true; }
                }
                if (seen && reading && !reading.IsReading && reading.Progress == 0f) { returned = true; break; }
                yield return null;
            }
            Finish(seen && returned && sawSelectedFloor, "remoteReading=" + seen + " remoteCancel=" + returned + " selectedFloor=" + sawSelectedFloor);
        }
        private IEnumerator Offline(MapSession session)
        {
            yield return new WaitForSecondsRealtime(1);
            var player = session.LocalPlayer;
            var view = player ? player.GetComponent<PlayerMapView>() : null;
            if (!view) { Finish(false, "offline map absent"); yield break; }
            // Matched lab route exposes both marker categories without revealing the upper floor.
            session.RevealAt(new Vector3(-3, 1, 1));
            // Warm the font, plan render target, mesh and first GPU readback before timing the take.
            view.Open(); yield return new WaitForSecondsRealtime(1);
            yield return new WaitForEndOfFrame(); Capture("warm-up");
            capturedFrames = visibleFrames = 0;
            view.NotifyDamage(); yield return new WaitForSecondsRealtime(.2f);
            view.Open(); bool immediate = view.IsOpen && PlayerMapView.Blocks(view) && !view.IsScreenReady;
            yield return Record("first-person-open", 1.2f);
            bool screenWasReady = view.IsScreenReady;
            float gripError = player.GetComponent<MapReadingPresentation>().MaximumGripError;
            bool ready = screenWasReady && gripError < .04f;
            var controls = FindAnyObjectByType<MapLabControls>();
            view.ConfigureLabView(0, 1, 0); yield return new WaitForEndOfFrame(); Capture("atlas-wide");
            view.ConfigureLabView(0, 3, 0); yield return new WaitForEndOfFrame(); Capture("atlas-detail");
            view.ConfigureLabView(1, 1, 0); yield return new WaitForEndOfFrame(); Capture("hidden-floor");
            for (int style = 0; style < 3; style++)
            {
                view.ConfigureLabView(0, 1, style);
                session.RequestPing(0, new Vector2(-4, -4));
                yield return new WaitForEndOfFrame(); Capture("ping-single-" + style);
                yield return Record("ping-single-motion-" + style, .7f);
                session.RequestPing(0, new Vector2(-2, -3)); yield return new WaitForSecondsRealtime(.12f);
                session.RequestPing(0, new Vector2(-1, -1)); yield return new WaitForSecondsRealtime(.12f);
                yield return new WaitForEndOfFrame(); Capture("ping-" + style);
                yield return Record("ping-series-motion-" + style, .7f);
                yield return new WaitForSecondsRealtime(session.PingLifetime);
            }
            controls.SetReadingPreview(true); view.Close(); yield return Record("side-close", .5f);
            view.Open(); yield return Record("side-open", 1.3f);
            view.NotifyDamage(); bool cancel = !view.IsOpen && !PlayerMapView.Blocks(view) && player.GetComponent<MapReadingPresentation>().Progress == 0;
            yield return new WaitForEndOfFrame(); Capture("damage-interrupt");
            controls.SetReadingPreview(false);
            Finish(immediate && ready && cancel, "logicalImmediate=" + immediate + " screen=" + screenWasReady + " grip=" + gripError + " ready=" + ready + " damage=" + cancel);
        }
        private IEnumerator Record(string label, float seconds)
        {
            double end = Time.realtimeSinceStartupAsDouble + seconds; int frame = 0;
            while (Time.realtimeSinceStartupAsDouble < end)
            {
                yield return new WaitForEndOfFrame(); Capture(label + "-" + (frame++).ToString("D3"));
                yield return new WaitForSecondsRealtime(.05f);
            }
        }
        private void Capture(string label)
        {
            var texture = ScreenCapture.CaptureScreenshotAsTexture();
            if (!texture) return;
            capturedFrames++;
            bool visible = false;
            for (int y = 1; y <= 3 && !visible; y++)
                for (int x = 1; x <= 3; x++)
                {
                    var pixel = texture.GetPixel(texture.width * x / 4, texture.height * y / 4);
                    if (pixel.r + pixel.g + pixel.b > .02f) { visible = true; break; }
                }
            if (visible) visibleFrames++;
            File.WriteAllBytes(Path.Combine(frames, label + ".png"), texture.EncodeToPNG()); Destroy(texture);
        }
        private void Finish(bool success, string detail)
        {
            if (role != "host") success &= capturedFrames > 0 && visibleFrames == capturedFrames;
            detail += " frames=" + capturedFrames + " visible=" + visibleFrames;
            Directory.CreateDirectory(Path.GetDirectoryName(report)); File.WriteAllText(report, (success ? "PASS " : "FAIL ") + role + " " + detail);
            Debug.Log("[MapPresentationProbe] " + detail); Application.Quit(success ? 0 : 2);
        }
    }
}
#endif
