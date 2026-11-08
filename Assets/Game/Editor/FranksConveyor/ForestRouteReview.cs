using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DarkFantasy.EventFocus;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Locomotion;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class ForestRouteReview
    {
        const string Output = "output/forest-route";
        const float TimeoutSeconds = 90f;
        static readonly float[] RouteZ = { -89.36f, -80, -66, -52, -42, -34 };
        static readonly float[] RouteX = { 0, -4, 2, 9, 1, -5.64f };
        static PlayerZombieMover mover;
        static bool running, reverse, oldAutopilot, oldSprint, oldJump, bendCaptured;
        static Vector2 oldMove;
        static float oldTurn, gameStart;
        static double realStart;
        static int waypoint, lastFrame;
        static List<Vector3> route;
        static readonly List<string> report = new List<string>();
        static string capturePrefix;

        static ForestRouteReview()
        {
            EditorApplication.update += Tick;
            EditorApplication.playModeStateChanged += state =>
            {
                if (running && state == PlayModeStateChange.ExitingPlayMode) End(false, "Play Mode exited before route completed.");
            };
            AssemblyReloadEvents.beforeAssemblyReload += () =>
            {
                if (running) End(false, "Assembly reload interrupted route.");
            };
        }

        static void Tick()
        {
            string request = Output + "/walk.request";
            if (File.Exists(request))
            {
                File.Delete(request);
                if (running) report.Add("Ignored duplicate walk.request while this run owns autopilot.");
                else
                {
                    try { Begin(); }
                    catch (Exception e) { End(false, e.ToString()); }
                }
            }
            if (!running || lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            try { Drive(); }
            catch (Exception e) { End(false, e.ToString()); }
        }

        static void Begin()
        {
            report.Clear();
            Directory.CreateDirectory(Output);
            var scene = SceneManager.GetActiveScene();
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling || EditorApplication.isUpdating
                || scene.path != FranksConveyorBuilder.ScenePath)
                throw new InvalidOperationException("walk.request requires already-running FranksConveyor Play Mode.");
            if (SessionState.GetBool("ConveyorReview", false))
                throw new InvalidOperationException("Another conveyor autopilot review owns the player.");
            var levels = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ConveyorLevel>()).ToArray();
            var movers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<PlayerZombieMover>()).ToArray();
            if (levels.Length != 1 || movers.Length != 1) throw new InvalidOperationException("Expected one level and one active player.");
            mover = movers[0];
            if (!mover.isActiveAndEnabled || PlayerActionLocks.Blocks(mover) || Time.timeScale <= 0)
                throw new InvalidOperationException("Player unavailable, action-locked or game paused.");
            if (mover.Autopilot) throw new InvalidOperationException("Player autopilot already owned; refusing takeover.");
            oldAutopilot = mover.Autopilot; oldMove = mover.AutoMove; oldTurn = mover.AutoTurn;
            oldSprint = mover.AutoSprint; oldJump = mover.AutoJump;
            running = true;
            route = BuildRoute();
            capturePrefix = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff");
            // One setup teleport only. Every measured leg thereafter uses controller movement.
            levels[0].Teleport(new Vector3(0, .15f, -94));
            mover.transform.rotation = Quaternion.identity;
            mover.Autopilot = true; mover.AutoSprint = false; mover.AutoJump = false;
            mover.AutoMove = Vector2.zero; mover.AutoTurn = 0;
            reverse = false; waypoint = 1; lastFrame = Time.frameCount; bendCaptured = false;
            realStart = Time.realtimeSinceStartupAsDouble; gameStart = Time.time;
            report.Add("ForestRouteReview / source forest-approach-1.1 / " + DateTime.UtcNow.ToString("O"));
            report.Add("Mode: actual PlayerZombieMover walking, AutoSprint=false, no jump; controller physics and collisions enabled.");
            report.Add("Forward: portal spawn (0,0.15,-94) -> forest centreline -> house approach (0,ground,-12), endpoint horizontal tolerance 0.55m. Reverse returns to same portal spawn x/z.");
            report.Add("20–30 seconds is a desired forward-route hypothesis, not a guaranteed result. Per-leg timeout90s.");
            report.Add("Configured walk speed=" + mover.WalkSpeed.ToString("F3") + " m/s; initial timeScale=" + Time.timeScale);
            Capture("start");
            File.WriteAllText(Output + "/walk-status.txt", "RUNNING " + capturePrefix);
        }

        static List<Vector3> BuildRoute()
        {
            var result = new List<Vector3> { new Vector3(0, 0, -94), new Vector3(0, 0, RouteZ[0]) };
            for (int segment = 0; segment < RouteZ.Length - 1; segment++)
            {
                int steps = Mathf.CeilToInt((RouteZ[segment + 1] - RouteZ[segment]) / 2f);
                for (int j = 1; j <= steps; j++)
                {
                    float t = j / (float)steps;
                    result.Add(new Vector3(Mathf.Lerp(RouteX[segment], RouteX[segment + 1], t * t * (3 - 2 * t)),
                        0, Mathf.Lerp(RouteZ[segment], RouteZ[segment + 1], t)));
                }
            }
            // Remaining original Landscape trail centres: i10, i11, i12, then the requested entrance approach.
            for (int i = 10; i <= 12; i++) result.Add(new Vector3(Mathf.Sin(i * .55f) * 8, 0, -100 + i * 7));
            result.Add(new Vector3(0, 0, -12));
            return result;
        }

        static void Drive()
        {
            if (!EditorApplication.isPlaying || mover == null || !mover.isActiveAndEnabled)
            { End(false, "Player or Play state unavailable."); return; }
            if (SceneManager.GetActiveScene().path != FranksConveyorBuilder.ScenePath || PlayerActionLocks.Blocks(mover))
            { End(false, "Scene changed or player acquired an action lock."); return; }
            if (Time.timeScale <= 0) { End(false, "Game paused during measurement."); return; }
            if (Time.realtimeSinceStartupAsDouble - realStart > TimeoutSeconds)
            { End(false, "Route timeout before endpoint; no traversal time claimed."); return; }
            if (mover.transform.position.y < -2 || mover.transform.position.y > 6)
            { End(false, "Player left expected surface height band."); return; }
            Vector3 delta = route[waypoint] - mover.transform.position; delta.y = 0;
            if (delta.magnitude < .55f)
            {
                waypoint++;
                if (waypoint >= route.Count)
                {
                    mover.AutoMove = Vector2.zero; mover.AutoTurn = 0;
                    report.Add((reverse ? "REVERSE" : "FORWARD") + " reached endpoint: real=" +
                        (Time.realtimeSinceStartupAsDouble - realStart).ToString("F3") + "s; game=" +
                        (Time.time - gameStart).ToString("F3") + "s; position=" + mover.transform.position.ToString("F3"));
                    Capture(reverse ? "return" : "arrival");
                    if (reverse) { End(true, "Both physical walking legs completed."); return; }
                    reverse = true; route.Reverse(); waypoint = 1; bendCaptured = false;
                    realStart = Time.realtimeSinceStartupAsDouble; gameStart = Time.time;
                    return;
                }
                delta = route[waypoint] - mover.transform.position; delta.y = 0;
            }
            float desired = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            float angle = Mathf.DeltaAngle(mover.transform.eulerAngles.y, desired);
            mover.AutoTurn = Mathf.Clamp(angle / 25f, -1, 1);
            mover.AutoMove = Mathf.Abs(angle) < 35 ? Vector2.up : Vector2.zero;
            mover.AutoSprint = false; mover.AutoJump = false;
            if (!bendCaptured && Mathf.Abs(mover.transform.position.z + 52) < 1.5f)
            { bendCaptured = true; Capture(reverse ? "reverse-bend" : "bend"); }
        }

        static void Capture(string name)
        {
            string path = Output + "/" + capturePrefix + "-" + name + ".png";
            ScreenCapture.CaptureScreenshot(path);
            report.Add("ScreenCapture queued (verify file after frame): " + path);
        }

        static void End(bool success, string reason)
        {
            try
            {
                report.Add((success ? "PASS " : "FAILED ") + reason);
                if (running && mover != null) report.Add("Final player position=" + mover.transform.position.ToString("F3"));
                Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/walk-report.txt", string.Join("\n", report));
                File.WriteAllText(Output + "/walk-status.txt", (success ? "COMPLETED " : "FAILED ") + DateTime.UtcNow.ToString("O"));
            }
            finally
            {
                if (running && mover != null)
                {
                    mover.Autopilot = oldAutopilot; mover.AutoMove = oldMove; mover.AutoTurn = oldTurn;
                    mover.AutoSprint = oldSprint; mover.AutoJump = oldJump;
                }
                running = false; mover = null;
            }
        }
    }
}
