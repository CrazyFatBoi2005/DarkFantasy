using System;
using System.Linq;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class PlayerAshDeathProbe
    {
        private const string Key = "DarkFantasy.PlayerAshDeathProbe";
        private static SkeletonBody player;
        private static SkeletonPartView skull;
        private static int phase;
        private static int airborneFrames;
        private static float began;
        static PlayerAshDeathProbe()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }
        public static void BuildNetworkProbe() =>
            SkeletonAssemblyLabSetup.BuildExistingPlayer("/tmp/PlayerAshDeathNetwork.app");

        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Game/Scenes/Tests/SkeletonAssemblyLab.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }
        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (phase == 0)
                {
                    var world = Object.FindAnyObjectByType<SkeletonWorld>();
                    if (world.Controls) world.Controls.enabled = false; // Use the mover’s deterministic autopilot.
                    player = Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None).Single(b => b.BodyId == 1);
                    foreach (var body in Object.FindObjectsByType<SkeletonBody>(FindObjectsSortMode.None)) world.Register(body);
                    var mover = player.GetComponent<PlayerBodyMover>();
                    mover.Autopilot = true;
                    mover.AutoMove = Vector2.up;
                    mover.AutoSprint = true;
                    began = Time.time;
                    phase++;
                }
                if (Time.time - began > 7) throw new InvalidOperationException("Death probe timed out.");
                if (phase == 1 && Time.time - began > .65f)
                {
                    Vector3 velocity = player.GetComponent<PlayerBodyMover>().WorldVelocity;
                    Require(Vector3.ProjectOnPlane(velocity, Vector3.up).magnitude > .5f, "Player never started running.");
                    skull = player.World.Part(player.BodyId * 3);
                    player.GetComponent<PlayerRagdoll>().Enter();
                    Require(player.AshDead && skull.DeathFlightPending && !skull.PhysicsBody.isKinematic, "No dynamic death skull.");
                    Require(Vector3.Distance(velocity, skull.PhysicsBody.linearVelocity) < .02f, "Skull did not inherit velocity.");
                    Require(player.Model.GetComponentsInChildren<Renderer>().All(r => !r.enabled), "Body still visible.");
                    var ash = GameObject.Find("Ash Destruction Effect");
                    Require(ash && ash.transform.Find("Ash").GetComponent<ParticleSystem>().particleCount == 700, "No body ash.");
                    Require(!player.TryDie(), "Death played twice.");
                    phase++;
                }
                if (phase != 2) return;
                if (!skull.DeathLanded)
                {
                    airborneFrames++;
                    Require(player.DeathCameraBlend == 0, "Camera pulled back before contact.");
                    if (airborneFrames > 1)
                        Require(Vector3.Distance(player.PlayerView.transform.position, skull.transform.position) < .4f,
                            "Airborne camera was not close to the skull.");
                }
                else if (player.DeathCameraBlend >= .99f)
                {
                    Require(airborneFrames > 1, "No observable airborne phase.");
                    Require(Vector3.Distance(player.PlayerView.transform.position, skull.transform.position) > .75f,
                        "Landed camera did not move away from the skull.");
                    Debug.Log($"PLAYER ASH PASS: death, 700 particles, inherited velocity, {airborneFrames} close-camera frames, contact, pullback.");
                    Finish(0);
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(1); }
        }
        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
