using System.Collections;
using DarkFantasy.EditorTools;
using DarkFantasy.Locomotion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DarkFantasy.EditorTests
{
    /// <summary>
    /// The real Watcher in WatcherTerrainLab, in Play mode, driven the way the keyboard drives it (the mover's autopilot
    /// for WASD/Shift/Space, StealthTarget's intent for Ctrl). Positions are expressed in the frame of a lab station
    /// (x right, z along the walking direction of the station) so the tests do not depend on where a station stands.
    /// </summary>
    public sealed class WatcherTerrainLabRun
    {
        public WatcherCrawlRun Run { get; } = new WatcherCrawlRun();
        public Transform Station { get; private set; }
        public WatcherTraversal Traversal => Run.Uhpa.Traversal;
        public PlayerZombieMover Mover => Run.Mover;

        // The play-mode switch itself must be yielded by the test method (the runner only handles it at the top level):
        //   Open(); yield return new EnterPlayMode(); if (!Application.isPlaying) yield return new EnterPlayMode();
        public static void Open() => WatcherCrawlRun.OpenScene(WatcherTerrainLabSetup.ScenePath);

        public static IEnumerator Frames(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds * 60f); i++) yield return null;
        }

        /// <summary>Binds the player (empty hands), then stands it at station-local (x, z) facing the station's +Z.</summary>
        public IEnumerator Start(string stationOf, float x, float z, bool emptyHands = true, float settleSeconds = 1.5f)
        {
            yield return Run.Bind(emptyHands);
            Time.captureFramerate = 60;
            var box = GameObject.Find(stationOf);
            Station = box != null ? box.transform.parent : null;
            if (Station == null)
                foreach (var t in GameObject.Find("Terrain Lab").GetComponentsInChildren<Transform>())
                    if (t.parent != null && t.parent.name == "Terrain Lab" && t.name.StartsWith(stationOf)) Station = t;
            Place(x, z);
            yield return Frames(settleSeconds);
        }

        public void Place(float x, float z) => Run.Teleport(World(x, .05f, z), Station.eulerAngles.y);

        public Vector3 World(float x, float y, float z) => Station.TransformPoint(new Vector3(x, y, z));
        public Vector3 Local => Station.InverseTransformPoint(Run.Player.transform.position);

        /// <summary>Centre and size of a lab box in its station's frame.</summary>
        public static void Box(string name, out Vector3 center, out Vector3 size)
        {
            var box = GameObject.Find(name);
            Assert.NotNull(box, "lab geometry " + name);
            center = box.transform.localPosition;
            size = box.transform.localScale;
        }

        /// <summary>One key press of the context action (Space), seen by the mover on its next Update.</summary>
        public void Press() => Run.Mover.AutoJump = true;

        public void Release() => Time.captureFramerate = 0;
        public static void CloseScene() => WatcherCrawlRun.CloseScene();
    }
}
