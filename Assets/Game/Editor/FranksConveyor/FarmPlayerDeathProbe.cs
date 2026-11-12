using System;
using System.Reflection;
using DarkFantasy.FranksConveyor;
using DarkFantasy.Items;
using DarkFantasy.Locomotion;
using DarkFantasy.Skeleton;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DarkFantasy.EditorTools
{
    [InitializeOnLoad]
    public static class FarmPlayerDeathProbe
    {
        private const string Key = "DarkFantasy.FarmPlayerDeathProbe";
        private static ConveyorLevel level;
        private static SkeletonBody a, b;
        private static SkeletonPartView skull;
        private static Transform frank;
        private static Vector3 spawnA, spawnB;
        private static HeldItem heldA;
        private static int stage;
        private static float deadline;
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;

        static FarmPlayerDeathProbe()
        {
            if (SessionState.GetBool(Key, false)) EditorApplication.update += Tick;
        }

        public static void Run()
        {
            EditorSceneManager.OpenScene(FranksConveyorBuilder.ScenePath);
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            level = Object.FindAnyObjectByType<ConveyorLevel>();
            a = GameObject.Find("Player").GetComponent<SkeletonBody>();
            b = ((GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(FarmWatcherHeadBindingPass.PrefabPath), scene)).GetComponent<SkeletonBody>();
            b.name = "Farm revive probe companion";
            b.SetLocalControl(false);
            b.GetComponent<PlayerBodyMover>().enabled = false;
            foreach (var camera in b.GetComponentsInChildren<Camera>()) camera.enabled = false;
            foreach (var listener in b.GetComponentsInChildren<AudioListener>()) listener.enabled = false;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Temporary contact-test platform";
            floor.transform.position = new Vector3(0, 40f, .5f);
            floor.transform.localScale = new Vector3(14, 1, 14);
            spawnA = new Vector3(-1.1f, 40.55f, .5f);
            spawnB = new Vector3(1.1f, 40.55f, .5f);
            a.transform.SetPositionAndRotation(spawnA, Quaternion.identity);
            b.transform.SetPositionAndRotation(spawnB, Quaternion.identity);
            a.GetComponent<PlayerBodyMover>().Autopilot = true;
            SessionState.SetBool(Key, true);
            EditorApplication.update += Tick;
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterCompanion()
        {
            if (!SessionState.GetBool(Key, false)) return;
            var conveyor = Object.FindAnyObjectByType<ConveyorLevel>();
            var companion = GameObject.Find("Farm revive probe companion");
            if (conveyor && companion) Debug.Log("FARM_PROBE_ROSTER: " + conveyor.RegisterCheckpointMember(companion.transform));
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) return;
            try
            {
                if (stage == 0)
                {
                    level = Object.FindAnyObjectByType<ConveyorLevel>();
                    a = GameObject.Find("Player").GetComponent<SkeletonBody>();
                    b = GameObject.Find("Farm revive probe companion").GetComponent<SkeletonBody>();
                    if (!a.World || !b.World || Time.timeSinceLevelLoad < .5f) return;
                    Require(a.BodyId != b.BodyId, "Two prefab instances must have distinct offline identities.");
                    frank = ((GameObject)typeof(ConveyorLevel).GetField("frank", Fields).GetValue(level)).transform;
                    heldA = a.GetComponent<ItemHands>().Held;
                    SetPhase(ConveyorPhase.Chase);
                    frank.gameObject.SetActive(true);
                    frank.position = b.transform.position;
                    skull = a.World.Part(b.BodyId * 3);
                    deadline = Time.realtimeSinceStartup + 18f;
                    stage++;
                }
                if (Time.realtimeSinceStartup > deadline) throw new InvalidOperationException($"Farm test timed out at {stage}; phase={level.Phase}, A={a.transform.position}/{a.AshDead}, B={b.transform.position}/{b.AshDead}, Frank={frank.position}, skull={skull.transform.position}/{skull.DeathLanded}, catches={level.FrankCatchCount(b.BodyId)}.");
                if (stage == 1 && b.AshDead)
                {
                    Require(!a.AshDead && level.Phase == ConveyorPhase.Chase && level.FrankCatchCount(b.BodyId) == 1,
                        "One catch rolled back the team or failed to count.");
                    frank.position = new Vector3(25f, 40.55f, .5f);
                    stage = 11;
                }
                if (stage == 11 && skull.DeathLanded)
                {
                    a.DropOrdinaryItem();
                    a.World.Request(a.BodyId, skull.Id, skull.Revision, 0, 0);
                    Require(a.World.Carried(a.BodyId) == skull, "Could not pick up farm skull: " + a.World.LastRejection);
                    a.World.SetReviveHeld(a.BodyId, true);
                    Require(skull.ReviveStart > 0d, $"Could not begin farm revival: can interact {a.CanInteract}, position {a.transform.position}, radius {a.GetComponent<CharacterController>().radius}, forward {a.transform.forward}, health {a.Health}.");
                    stage = 2;
                }
                if (stage == 2 && !b.AshDead)
                {
                    Require(b.HasHead && a.Health == 50f && b.Health == 50f && level.Phase == ConveyorPhase.Chase,
                        "Farm revival did not return head, health and chase.");
                    typeof(ConveyorLevel).GetField("hasKey", Fields).SetValue(level, true);
                    var controller = b.GetComponent<CharacterController>();
                    controller.enabled = false;
                    b.transform.position = spawnB;
                    controller.enabled = true;
                    frank.position = b.transform.position;
                    stage++;
                }
                if (stage == 3 && b.AshDead)
                {
                    Require(!a.AshDead && level.HasKey, "First death changed the checkpoint world.");
                    frank.position = a.transform.position;
                    stage++;
                }
                if (stage == 4 && level.Phase == ConveyorPhase.Arrival)
                {
                    Require(!a.AshDead && !b.AshDead && a.HasHead && b.HasHead && a.Health == 100f && b.Health == 100f,
                        "Checkpoint did not restore bodies and health.");
                    Require(!level.HasKey && level.FrankCatchCount(b.BodyId) == 2 && level.FrankCatchCount(a.BodyId) == 1,
                        "Checkpoint did not restore the world or incorrectly rewound statistics.");
                    Require(Vector3.Distance(a.transform.position, spawnA) < .25f && Vector3.Distance(b.transform.position, spawnB) < .25f,
                        "Checkpoint did not restore both positions.");
                    if (heldA) Require(a.GetComponent<ItemHands>().Held == heldA, "Held item was not restored.");
                    Debug.Log("FARM_PLAYER_DEATH_PASS: one catch, revive, team wipe, world/body/item restore, statistics retained.");
                    Finish(0);
                }
            }
            catch (Exception e) { Debug.LogException(e); Finish(1); }
        }

        private static void SetPhase(ConveyorPhase phase) => typeof(ConveyorLevel).GetField("phase", Fields).SetValue(level, phase);

        private static void Require(bool value, string reason)
        {
            if (!value) throw new InvalidOperationException(reason);
        }

        private static void Finish(int code)
        {
            SessionState.EraseBool(Key);
            EditorApplication.update -= Tick;
            EditorApplication.Exit(code);
        }
    }
}
